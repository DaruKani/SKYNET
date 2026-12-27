using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using WindBot;
using WindBot.Game;
using WindBot.Game.AI;
using WindBot.Game.AI.Decks;
using YGOSharp.OCGWrapper;
using YGOSharp.OCGWrapper.Enums;
using static WindBot.Game.AI.Decks.FireKingExecutor.CardId;

// Compile against WindBot.exe and pass the Standard cards.cdb and AI_FireKing.ydk.
// These are observed-state prompt fixtures. They do not execute Lua.
internal static class FireKingChecks
{
    private const int Ash = 14558127, MaxxC = 23434538, Droll = 94145021;
    private static readonly List<NamedCard> MainDeck = new List<NamedCard>();
    private static readonly List<int> Extra = new List<int>();
    private static int _checks;

    private static void Check(bool success, string label)
    {
        if (!success)
            throw new InvalidOperationException(label);
        Console.WriteLine("PASS " + label);
        _checks++;
    }

    private static ClientCard Make(int id, CardLocation location = CardLocation.Deck, int zone = 0)
    {
        ClientCard c = new ClientCard(id, location, zone, (int)CardPosition.FaceUpAttack);
        if (id == 0)
            return c;
        foreach (string field in new[] { "Type", "Level", "Attack", "Defense", "Attribute", "Race" })
            typeof(ClientCard).GetProperty(field).SetValue(c, typeof(NamedCard).GetProperty(field).GetValue(c.Data));
        if (c.HasType(CardType.Link))
        {
            typeof(ClientCard).GetProperty("LinkCount").SetValue(c, c.Data.Level);
            typeof(ClientCard).GetProperty("LinkMarker").SetValue(c, c.Data.LinkMarker);
        }
        return c;
    }

    private sealed class Fixture
    {
        public readonly Duel Duel = new Duel { Player = 0, Turn = 1, Phase = DuelPhase.Main1, IsNewRule = true, IsNewRule2020 = true };
        public readonly GameAI AI;
        public readonly FireKingExecutor Bot;

        public Fixture()
        {
            for (int p = 0; p < 2; p++)
            {
                Duel.Fields[p].Init(MainDeck.Count, 0, p);
                Duel.Fields[p].LifePoints = 8000;
            }
            Duel.Fields[0].SetInitialDeck(MainDeck);
            foreach (int id in Extra)
                Duel.Fields[0].ExtraDeck.Add(Make(id, CardLocation.Extra));
            AI = new GameAI(new GameClient(new WindBotInfo { Name = "FireKingQA", Dialog = "default", Chat = false }), Duel);
            Bot = new FireKingExecutor(AI, Duel);
            AI.Executor = Bot;
            AI.OnNewPhase();
        }

        public ClientCard Put(int id, CardLocation location, int zone = 0, int player = 0)
        {
            ClientCard c = Make(id, location, zone);
            ClientField field = Duel.Fields[player];
            c.Controller = player;
            if (location == CardLocation.Hand) field.Hand.Add(c);
            if (location == CardLocation.MonsterZone) field.MonsterZone[zone] = c;
            if (location == CardLocation.SpellZone) field.SpellZone[zone] = c;
            if (location == CardLocation.Grave) field.Graveyard.Add(c);
            if (player == 0 && MainDeck.Any(x => x.Id == id))
                typeof(ClientField).GetMethod("TrackRemoveFromDeck", BindingFlags.Instance | BindingFlags.NonPublic)
                    .Invoke(field, new object[] { id });
            return c;
        }

        public void Chain(ClientCard c, bool solving = true)
        {
            End();
            Bot.OnChaining(c.Controller, c);
            Duel.CurrentChain.Add(c);
            Duel.CurrentChainInfo.Add(new ChainInfo(c, c.Controller, -1));
            Duel.LastChainPlayer = c.Controller;
            Duel.SolvingChainIndex = solving ? 1 : 0;
        }

        public void End()
        {
            Bot.OnChainEnd();
            Duel.CurrentChain.Clear();
            Duel.CurrentChainInfo.Clear();
            Duel.ChainTargets.Clear();
            Duel.ChainTargetOnly.Clear();
            Duel.LastChainPlayer = -1;
            Duel.SolvingChainIndex = 0;
        }

        public bool Summon(int id)
        {
            MainPhase main = new MainPhase { CanEndPhase = true };
            main.SpecialSummonableCards.Add(Make(id, CardLocation.Extra));
            return AI.OnSelectIdleCmd(main).Action == MainPhaseAction.MainAction.SpSummon;
        }

        public int Pick(int hint, params ClientCard[] cards)
        {
            return AI.OnSelectCard(cards, 1, 1, hint, false).Single().Id;
        }
    }

    private static void Opening()
    {
        Fixture f = new Fixture();
        ClientCard ponix = f.Put(Ponix, CardLocation.MonsterZone);
        f.Chain(ponix);
        ClientCard ash = Make(Ash, CardLocation.Grave);
        ash.Controller = 1;
        f.Duel.CurrentChain.Add(ash);
        f.Duel.CurrentChainInfo.Add(new ChainInfo(ash));
        Check(f.Pick(HintMsg.AddToHand, Make(SkyBurn), Make(Sanctuary)) == Sanctuary,
            "Ponix uses the resolving snapshot below a later link");
        ClientCard sanctuary = f.Put(Sanctuary, CardLocation.SpellZone);
        f.Chain(sanctuary);
        Check(f.AI.OnSelectYesNo(Sanctuary * 16), "place Island");
        ClientCard island = f.Put(Island, CardLocation.SpellZone, 5);
        Check(!f.AI.OnSelectYesNo(Sanctuary * 16), "do not replace an existing Island");
        f.Chain(island);
        Check(f.Pick(HintMsg.Destroy, Make(MaxxC, CardLocation.Hand), ponix) == Ponix,
            "one-card Ponix spends the FIRE body");
        Check(f.Pick(HintMsg.AddToHand, Make(Barong), Make(Sacred)) == Sacred, "Island finds Sacred");
        f.Duel.Fields[0].MonsterZone[0] = null;
        ClientCard sacred = f.Put(Sacred, CardLocation.MonsterZone, 1);
        f.Chain(sacred);
        Check(f.Pick(HintMsg.Destroy, Make(Kirin), Make(Barong), Make(Ulcanix)) == Ulcanix, "recruit High Garunix");
        f.End();
        ClientCard high = f.Put(HighGarunix, CardLocation.MonsterZone, 2);
        Check(!f.Summon(Eternity) && !f.Summon(Wolf), "hold the pair against an empty board");
        f.Duel.Player = 1;
        f.Bot.OnNewTurn();
        f.Put(0, CardLocation.MonsterZone, 0, 1);
        Check(f.AI.OnSelectEffectYn(sanctuary, -1), "Sanctuary responds to a Special Summon");
        f.Chain(sanctuary);
        Check(f.Pick(HintMsg.SpSummon, Make(Eternity, CardLocation.Extra)) == Eternity,
            "choose Eternity from the offered Extra Deck");
        Check(f.AI.OnSelectCard(new[] { high, sacred }, 2, 2, HintMsg.XyzMaterial, false).Distinct().Count() == 2,
            "two distinct Fire King materials");
        f.End();
        f.Duel.Fields[0].MonsterZone[2] = null;
        Check(!f.AI.OnSelectEffectYn(sanctuary, -1) && !f.AI.HaveSelectedCards(), "lost material rejects Sanctuary cleanly");
    }

    private static void Extensions()
    {
        Fixture f = new Fixture();
        ClientCard ponix = f.Put(Ponix, CardLocation.MonsterZone);
        f.Chain(ponix);
        f.Put(Sanctuary, CardLocation.SpellZone);
        ClientCard island = f.Put(Island, CardLocation.SpellZone, 5);
        f.Chain(island);
        Check(f.Pick(HintMsg.Destroy, ponix, Make(Ash, CardLocation.Hand)) == Ash,
            "available FIRE preserves Ponix for Linkuriboh");
        ClientCard sacred = f.Put(Sacred, CardLocation.MonsterZone, 1);
        ClientCard ulcanix = f.Put(Ulcanix, CardLocation.Grave);
        f.Chain(ulcanix);
        f.End();
        ClientCard high = f.Put(HighGarunix, CardLocation.MonsterZone, 2);
        Check(f.Summon(Wolf), "Ponix branch uses Sunlight Wolf");
        Check(f.AI.OnSelectCard(new[] { ponix, sacred, high }, 2, 2, HintMsg.LinkMaterial, false)
            .SequenceEqual(new[] { sacred, high }), "Wolf consumes the two Garunix monsters");
        f.AI.CleanSelectMaterials();
        f.Duel.Fields[0].MonsterZone[1] = f.Duel.Fields[0].MonsterZone[2] = null;
        ClientCard wolf = f.Put(Wolf, CardLocation.MonsterZone, 5);
        Check(f.Summon(Linkuriboh), "use Ponix under Wolf");
        Check(f.Bot.OnSelectPlace(Linkuriboh, 0, CardLocation.MonsterZone, Zones.z1 | Zones.z3) == Zones.z1,
            "place in Wolf's arrow");
        f.AI.CleanSelectMaterials();
        f.Duel.Fields[0].MonsterZone[0] = null;
        f.Put(Linkuriboh, CardLocation.MonsterZone, 1);
        f.Chain(wolf);
        Check(f.Pick(HintMsg.AddToHand, ulcanix, Make(Ponix, CardLocation.Grave)) == Ponix, "Wolf returns Ponix");
        f.End();
        Check(f.Summon(Princess), "link into Princess");
        f.AI.CleanSelectMaterials();
        ClientCard princess = f.Put(Princess, CardLocation.MonsterZone, 5);
        f.Chain(princess);
        Check(f.Pick(HintMsg.SpSummon, Make(Sacred, CardLocation.Grave), ulcanix) == Ulcanix,
            "Princess revives unspent Ulcanix");
        f.Chain(Make(Ulcanix, CardLocation.MonsterZone));
        Check(f.Pick(HintMsg.Destroy, Make(Ponix, CardLocation.Hand), princess) == Princess &&
            f.Pick(HintMsg.AddToHand, Make(Sacred), Make(Kirin)) == Kirin, "destroy Princess to bank Kirin");
        f = new Fixture();
        ulcanix = f.Put(Ulcanix, CardLocation.MonsterZone);
        f.Chain(ulcanix);
        Check(f.Pick(HintMsg.AddToHand, Make(Kirin), Make(Ponix)) == Ponix, "Ulcanix starts with Ponix");
        f.Put(Sanctuary, CardLocation.SpellZone);
        ponix = f.Put(Ponix, CardLocation.MonsterZone, 1);
        f.Chain(f.Put(Island, CardLocation.SpellZone, 5));
        Check(f.Pick(HintMsg.Destroy, ponix, ulcanix) == Ulcanix, "Ulcanix start recruits High before Sacred destroys");
        f.Duel.Fields[0].MonsterZone[0] = null;
        f.Chain(f.Put(Ulcanix, CardLocation.Grave));
        f.Put(HighGarunix, CardLocation.MonsterZone, 2);
        f.Chain(f.Put(Sacred, CardLocation.MonsterZone, 3));
        Check(f.Pick(HintMsg.Destroy, Make(Barong), Make(Arvata), Make(Kirin)) == Arvata,
            "Arvata revival branch");
        f.Chain(f.Put(Arvata, CardLocation.Grave), false);
        Check(f.Pick(HintMsg.SpSummon, Make(Ponix, CardLocation.Grave), Make(Ulcanix, CardLocation.Grave)) == Ulcanix,
            "Arvata targets Ulcanix at activation");
    }

    private static void AlternateRoutes()
    {
        Fixture f = new Fixture();
        f.Put(Sanctuary, CardLocation.SpellZone);
        f.Chain(f.Put(Ulcanix, CardLocation.MonsterZone));
        f.Put(Arvata, CardLocation.Grave);
        f.Put(Ponix, CardLocation.MonsterZone, 1);
        ClientCard high = f.Put(HighGarunix, CardLocation.MonsterZone, 2);
        f.Duel.Fields[0].MonsterZone[0] = null;
        ClientCard ulcanix = f.Put(Ulcanix, CardLocation.Grave);
        f.Chain(ulcanix);
        ClientCard sacred = f.Put(Sacred, CardLocation.MonsterZone, 3);
        f.Chain(sacred);
        Check(f.Pick(HintMsg.Destroy, Make(Arvata), Make(Kirin)) == Kirin, "Kirin branch when Arvata is spent");
        ClientCard kirin = f.Put(Kirin, CardLocation.Grave);
        f.Chain(kirin);
        Check(f.Pick(HintMsg.SpSummon, Make(Arvata, CardLocation.Grave), ulcanix) == Ulcanix, "Kirin revives Ulcanix");
        f.End();
        f.Put(Ulcanix, CardLocation.MonsterZone);
        Check(f.Summon(Wolf), "Kirin branch links Sacred with Ulcanix");
        Check(f.AI.OnSelectCard(f.Duel.Fields[0].GetFaceupMonsters(), 2, 2, HintMsg.LinkMaterial, false)
            .Select(c => c.Id).SequenceEqual(new[] { Sacred, Ulcanix }), "preserve High Garunix");
        f.AI.CleanSelectMaterials();
        f.Duel.Fields[0].MonsterZone[0] = f.Duel.Fields[0].MonsterZone[3] = null;
        ClientCard wolf = f.Put(Wolf, CardLocation.MonsterZone, 5);
        ClientCard link = f.Put(Linkuriboh, CardLocation.MonsterZone, 1);
        f.Chain(wolf);
        Check(f.Pick(HintMsg.AddToHand, Make(Ponix, CardLocation.Grave), kirin) == Kirin, "Wolf banks Kirin for next turn");
        f.End();
        Check(f.Summon(Princess) && f.AI.OnSelectCard(new[] { wolf, link, high }, 2, 2, HintMsg.LinkMaterial, false)
            .SequenceEqual(new[] { wolf, high }), "leave Linkuriboh for Heatsoul");
        f.AI.CleanSelectMaterials();
        f.Duel.Fields[0].MonsterZone[2] = null;
        ClientCard princess = f.Put(Princess, CardLocation.MonsterZone, 5);
        f.Chain(princess);
        wolf = f.Put(Wolf, CardLocation.Grave);
        Check(f.Pick(HintMsg.SpSummon, ulcanix, wolf) == Wolf, "revive Wolf to link with DARK Cyberse");
        f.End();
        f.Put(Wolf, CardLocation.MonsterZone, 0);
        Check(f.Summon(Heatsoul), "legal Cyberse pair into Heatsoul");
        f.AI.CleanSelectMaterials();
        f.Duel.Fields[0].MonsterZone[0] = null;
        ClientCard heatsoul = f.Put(Heatsoul, CardLocation.MonsterZone, 1);
        Check(f.AI.OnSelectEffectYn(heatsoul, Heatsoul * 16), "Heatsoul draws at safe LP");
        f.Duel.Fields[0].LifePoints = 1000;
        Check(!f.AI.OnSelectEffectYn(heatsoul, Heatsoul * 16), "decline unsafe draw");
        Check(f.Summon(Amblowhale), "Heatsoul and Princess make Amblowhale");

        f = new Fixture();
        ClientCard poplar = f.Put(Poplar, CardLocation.MonsterZone);
        f.Chain(poplar);
        Check(f.Pick(HintMsg.AddToHand, Make(Original)) == Original, "Poplar searches Original Sinful Spoils");
        f.End();
        Check(!f.Summon(Linkuriboh), "interrupted search preserves Poplar");
        ClientCard spoils = f.Put(Original, CardLocation.Hand);
        Check(!f.AI.OnSelectEffectYn(spoils, Original * 16) && f.Summon(Linkuriboh), "link before paying Spoils cost");
        f.AI.CleanSelectMaterials();
        f.Duel.Fields[0].MonsterZone[0] = null;
        link = f.Put(Linkuriboh, CardLocation.MonsterZone, 5);
        poplar.Location = CardLocation.Grave;
        f.Duel.Fields[0].Graveyard.Add(poplar);
        f.Chain(poplar, false);
        Check(f.Pick(HintMsg.Target, Make(Sacred, CardLocation.Grave), poplar) == Poplar, "Poplar targets itself");
        f.End();
        f.Duel.Fields[0].Graveyard.Remove(poplar);
        poplar.Location = CardLocation.SpellZone;
        f.Duel.Fields[0].SpellZone[0] = poplar;
        Check(f.AI.OnSelectEffectYn(spoils, Original * 16), "activate after Poplar placement");
        f.Chain(spoils, false);
        Check(f.Pick(HintMsg.ToGrave, link, poplar) == Poplar, "send Poplar, keep Linkuriboh");
        f.Duel.SolvingChainIndex = 1;
        Check(f.Pick(HintMsg.SpSummon, Make(Poplar), Make(Ponix)) == Ponix, "Spoils summons Ponix");
        f.Duel.Fields[0].SpellZone[0] = null;
        poplar.Location = CardLocation.Grave;
        f.Duel.Fields[0].Graveyard.Add(poplar);
        f.Put(Sanctuary, CardLocation.SpellZone);
        f.Put(Ponix, CardLocation.Grave);
        sacred = f.Put(Sacred, CardLocation.MonsterZone);
        f.Chain(sacred);
        Check(f.Pick(HintMsg.Destroy, Make(Ulcanix), Make(Arvata)) == Arvata, "Sacred selects Arvata for the Poplar line");
        f.Chain(f.Put(Arvata, CardLocation.Grave), false);
        Check(f.Pick(HintMsg.SpSummon, Make(Ulcanix, CardLocation.Grave), Make(Ponix, CardLocation.Grave)) == Ponix,
            "Arvata revives Ponix for the third material");
        f.End();
        f.Put(Ponix, CardLocation.MonsterZone, 1);
        Check(f.Summon(Princess), "Poplar route uses three materials");
        f.AI.CleanSelectMaterials();
        f.Duel.Fields[0].MonsterZone[0] = f.Duel.Fields[0].MonsterZone[1] = null;
        f.Chain(f.Put(Princess, CardLocation.MonsterZone, 5));
        Check(f.Pick(HintMsg.SpSummon, Make(Ponix, CardLocation.Grave), Make(Arvata, CardLocation.Grave)) == Arvata,
            "Princess restores Arvata");
        f.End();
        f.Put(Arvata, CardLocation.MonsterZone);
        Check(f.Summon(Amblowhale), "Poplar finish puts Princess in the GY");
    }

    private static void Interruptions()
    {
        Fixture f = new Fixture();
        ClientCard island = f.Put(Island, CardLocation.SpellZone, 5);
        ClientCard ponix = f.Put(Ponix, CardLocation.MonsterZone);
        ClientCard sanctuary = f.Put(Sanctuary, CardLocation.SpellZone);
        f.Chain(f.Put(Droll, CardLocation.Grave, 0, 1));
        f.Bot.OnChainSolved(1);
        f.End();
        Check(!f.AI.OnSelectEffectYn(island, Island * 16), "Droll blocks the Island search");
        Check(!f.AI.OnSelectEffectYn(ponix, Ponix * 16 + 1), "Droll blocks Ponix");
        f.Bot.OnNewTurn();
        Check(f.AI.OnSelectEffectYn(island, Island * 16), "search restriction expires");
        f.Chain(f.Put(MaxxC, CardLocation.Grave, 0, 1));
        f.Bot.OnChainSolved(1);
        f.Chain(f.Put(Sacred, CardLocation.MonsterZone, 1));
        Check(f.Pick(HintMsg.Destroy, Make(Ulcanix), Make(Barong)) == Barong, "limit summons under Maxx C");
        f.Chain(f.Put(Barong, CardLocation.Grave));
        Check(f.Pick(HintMsg.AddToHand, Make(Ulcanix), Make(Kirin)) == Kirin, "mandatory Barong finds Kirin");
        f.Chain(f.Put(0, CardLocation.SpellZone, 1, 1));
        Check(f.AI.OnSelectEffectYn(sanctuary, 96) && f.Pick(HintMsg.DestroyReplace, ponix, Make(Barong, CardLocation.Hand)) == Barong,
            "Sanctuary replaces enemy removal during the opponent's resolution");
        f.End();
        ClientCard arvata = f.Put(Arvata, CardLocation.MonsterZone, 2);
        f.Chain(ponix, false);
        Check(!f.AI.OnSelectEffectYn(arvata, Arvata * 16), "do not negate our own effect");
        f.Chain(f.Put(Ash, CardLocation.Grave, 0, 1), false);
        Check(f.AI.OnSelectEffectYn(arvata, Arvata * 16), "Arvata responds to enemy Ash");
        f.Duel.ChainTargetOnly.Add(ponix);
        f.Duel.ChainTargets.Add(ponix);
        ClientCard kirin = f.Put(Kirin, CardLocation.Hand);
        Check(f.AI.OnSelectEffectYn(kirin, Kirin * 16), "Kirin can dodge a targeted interruption");
        f.Chain(Make(Kirin, CardLocation.Grave));
        Check(f.AI.OnSelectYesNo(Kirin * 16 + 2), "Kirin may destroy an opposing card");
        f.Duel.Fields[1].SpellZone[1] = null;
        Check(!f.AI.OnSelectYesNo(Kirin * 16 + 2), "Kirin declines optional friendly destruction");
        f.End();
        ClientCard burn = f.Put(SkyBurn, CardLocation.SpellZone, 1);
        ClientCard unknown = f.Put(0, CardLocation.MonsterZone, 0, 1);
        f.Chain(burn, false);
        Check(f.Pick(HintMsg.Destroy, unknown, arvata, ponix) == Ponix, "Sky Burn starts with a replaceable king");
        Check(f.AI.OnSelectCard(new[] { arvata, unknown }, 1, 1, HintMsg.Destroy, false).Single() == unknown,
            "Sky Burn balances one enemy card, even when unknown");
        Check(f.AI.OnSelectCard(new[] { arvata }, 0, 1, HintMsg.Destroy, true).Count == 0,
            "finish at a legal equal count");
        f.Chain(burn, false);
        Check(f.Pick(HintMsg.Destroy, unknown, arvata, ponix) == Ponix, "new chain resets Sky Burn");
    }

    private static void Recovery()
    {
        Fixture f = new Fixture();
        ClientCard sacred = f.Put(Sacred, CardLocation.Hand);
        ClientCard island = f.Put(Island, CardLocation.SpellZone, 5);
        Check(!f.AI.OnSelectEffectYn(island, Island * 16) && f.AI.OnSelectEffectYn(island, Island * 16 + 1),
            "special summon a lone Sacred instead of destroying it");
        f.Chain(Make(OneForOne, CardLocation.SpellZone), false);
        Check(f.Pick(HintMsg.ToGrave, Make(Ash, CardLocation.Hand), sacred) == Sacred,
            "One for One can put Sacred in the GY before a destruction");
        f.Chain(Make(Onslaught, CardLocation.SpellZone));
        Check(f.Pick(HintMsg.SpSummon, Make(Ponix), Make(HighGarunix)) == HighGarunix, "Onslaught avoids spending a live starter");
        f.Chain(Make(Circle, CardLocation.SpellZone), false);
        Check(f.Pick(HintMsg.Destroy, Make(Sacred, CardLocation.MonsterZone), Make(Barong, CardLocation.MonsterZone)) == Barong
            && f.Pick(HintMsg.SpSummon, Make(HighGarunix, CardLocation.Grave), Make(Ponix, CardLocation.Grave)) == Ponix,
            "Circle pairs a replaceable king with a live starter");
        ClientCard rangbali = f.Put(Rangbali, CardLocation.MonsterZone);
        f.Chain(island, false);
        Check(!f.AI.OnSelectEffectYn(rangbali, Rangbali * 16 + 1), "Rangbali preserves our own spell");
        ClientCard opposing = f.Put(10045474, CardLocation.SpellZone, 0, 1);
        f.Chain(opposing, false);
        Check(f.AI.OnSelectEffectYn(rangbali, Rangbali * 16 + 1), "Rangbali negates opposing spell or trap");
        f.Chain(Make(Amblowhale, CardLocation.Grave), false);
        Check(f.Pick(HintMsg.SpSummon, Make(Linkuriboh, CardLocation.Grave), Make(Princess, CardLocation.Grave)) == Princess,
            "Amblowhale targets Princess");
        ClientCard eternity = f.Put(Eternity, CardLocation.MonsterZone, 1);
        eternity.RawOverlays.Add(Sacred);
        eternity.RawOverlays.Add(HighGarunix);
        f.End();
        Check(f.AI.OnSelectEffectYn(eternity, Eternity * 16 + 1), "Eternity can clear opposing backrow");
        f.Chain(eternity, false);
        Check(f.Pick(HintMsg.RemoveXyz, Make(HighGarunix, CardLocation.Overlay), Make(Sacred, CardLocation.Overlay)) == Sacred
            && f.AI.OnSelectCard(new[] { island, opposing }, 1, 1, HintMsg.Destroy, false).Single() == opposing,
            "Eternity detaches Sacred and spares Island");
        f.End();
        f.Duel.Fields[1].SpellZone[0] = null;
        Check(!f.AI.OnSelectEffectYn(eternity, Eternity * 16 + 1), "reject detachment when only Island remains");
        f.Chain(Make(Eternity, CardLocation.Grave));
        IList<ClientCard> revive = f.AI.OnSelectCard(new[] {
            Make(Ponix, CardLocation.Grave), Make(Sacred, CardLocation.Grave), Make(Arvata, CardLocation.Grave)
        }, 1, 2, HintMsg.SpSummon, false);
        Check(revive.Select(c => c.Id).SequenceEqual(new[] { Sacred, Arvata }), "Eternity rebuilds up to its prior material count");
    }

    private static void WolfPlacement()
    {
        foreach (int ponixZone in new[] { 1, 3 })
        {
            Fixture f = new Fixture();
            f.Chain(f.Put(Arvata, CardLocation.Grave));
            f.End();
            f.Put(Ponix, CardLocation.MonsterZone, ponixZone);
            f.Put(HighGarunix, CardLocation.MonsterZone, 4 - ponixZone);
            f.Put(Sacred, CardLocation.MonsterZone, 2);
            f.Put(Ulcanix, CardLocation.MonsterZone, 0);
            int extra = ponixZone == 1 ? 5 : 6;
            f.Put(0, CardLocation.MonsterZone, 11 - extra, 1);
            Check(!f.Summon(Wolf), "skip Wolf when the opponent blocks the only usable arrow " + extra);
            f.Duel.Fields[1].MonsterZone[11 - extra] = null;
            Check(f.Summon(Wolf) && f.AI.OnSelectPlace(Wolf, 1, Zones.ExtraMonsterZones) == (1u << extra),
                "Wolf points at Ponix instead of the surviving High Garunix " + extra);
            f.AI.CleanSelectMaterials();
            f.Duel.Fields[0].MonsterZone[0] = f.Duel.Fields[0].MonsterZone[2] = null;
            f.Put(Wolf, CardLocation.MonsterZone, extra);
            Check(f.Summon(Linkuriboh), "Ponix vacates the arrow as Linkuriboh material " + extra);
        }
    }

    private static void OpponentTurn()
    {
        Fixture f = new Fixture();
        f.Duel.Player = 1;
        f.Put(Sanctuary, CardLocation.SpellZone);
        f.Put(Sacred, CardLocation.Grave);
        ClientCard whale = f.Put(Amblowhale, CardLocation.MonsterZone, 5);
        ClientCard kirin = f.Put(Kirin, CardLocation.Hand);
        Check(f.AI.OnSelectEffectYn(kirin, Kirin * 16), "Kirin can break Amblowhale to trigger Sacred");
        ClientCard arvata = f.Put(Arvata, CardLocation.MonsterZone, 0);
        f.Chain(f.Put(Princess, CardLocation.Grave), false);
        Check(f.Pick(HintMsg.Destroy, arvata, whale) == Amblowhale,
            "Princess should destroy Amblowhale and preserve Arvata's negate");
        f.End();
        f.Duel.Fields[0].MonsterZone[5] = null;
        f.Put(Princess, CardLocation.MonsterZone, 1);
        f.Put(Wolf, CardLocation.MonsterZone, 2);
        ClientCard high = f.Put(HighGarunix, CardLocation.Grave);
        f.Chain(f.Put(Sacred, CardLocation.MonsterZone, 3));
        Check(f.Pick(HintMsg.Destroy, Make(Barong), Make(Kirin)) == Kirin,
            "Sacred starts the Rank 8 recovery even after Princess cleared the enemy monster");
        f.Chain(f.Put(Kirin, CardLocation.Grave));
        Check(!f.AI.OnSelectEffectYn(Make(Ponix, CardLocation.Hand), Ponix * 16),
            "reserve the final zone for High Garunix");
        Check(f.Pick(HintMsg.SpSummon, Make(Ulcanix, CardLocation.Grave), high) == HighGarunix,
            "Kirin restores the second Level 8 for Sanctuary");
    }

    private static MainPhase Menu(Fixture f)
    {
        return f.Duel.MainPhase = new MainPhase { CanEndPhase = true, CanBattlePhase = f.Duel.Turn > 1 };
    }

    private static void Offer(MainPhase menu, ClientCard card, int index, int desc = 0)
    {
        menu.ActivableIndexes.Add(index);
        menu.ActivableCards.Add(card);
        menu.ActivableDescs.Add(desc);
    }

    private static void Move(Fixture f, ClientCard card, CardLocation destination, int slot = 0)
    {
        var field = f.Duel.Fields[card.Controller];
        var from = card.Location;
        if (from == CardLocation.Hand) field.Hand.Remove(card);
        if (from == CardLocation.SpellZone) field.SpellZone[card.Sequence] = null;
        if (from == CardLocation.MonsterZone) field.MonsterZone[card.Sequence] = null;
        card.LastLocation = from;
        card.Location = destination;
        card.Sequence = slot;
        if (destination == CardLocation.MonsterZone) field.MonsterZone[slot] = card;
        if (destination == CardLocation.SpellZone) field.SpellZone[slot] = card;
        if (destination == CardLocation.Grave) field.Graveyard.Add(card);
        if (destination == CardLocation.Removed) field.Banished.Add(card);
        f.AI.OnMove(card, card.Controller, (int)from, card.Controller, (int)destination);
    }

    private static void Link(Fixture f, ClientCard card, int desc = 0)
    {
        f.Duel.LastChainLocation = card.Location;
        f.AI.OnChaining(card, card.Controller);
        f.Duel.CurrentChain.Add(card);
        f.Duel.CurrentChainInfo.Add(new ChainInfo(card, card.Controller, desc));
        f.Duel.LastChainPlayer = card.Controller;
    }

    private static void Resolve(Fixture f, bool negated = false)
    {
        if (negated) f.Duel.NegatedChainIndexList.Add(1);
        for (int i = f.Duel.CurrentChain.Count; i > 0; i--)
        {
            f.Duel.SolvingChainIndex = i;
            f.AI.OnChainSolved(i);
        }
        f.End();
        f.Duel.NegatedChainIndexList.Clear();
    }

    private static void OriginalAccess(string mode)
    {
        var f = new Fixture();
        f.AI.OnNewTurn();
        f.Put(Sacred, CardLocation.Hand);
        var original = f.Put(Original, CardLocation.Hand);
        f.Put(Ash, CardLocation.Hand);
        if (mode != "last Ash")
        {
            f.Put(Ash, CardLocation.Hand);
            f.Put(Ash, CardLocation.Hand);
        }
        if (mode == "Ponix") f.Put(Ponix, CardLocation.Hand);
        if (mode == "Colossus") f.Put(15291624, CardLocation.MonsterZone, 0, 1);
        if (mode == "banish") f.Put(30241314, CardLocation.SpellZone, 0, 1);
        if (mode == "special lock") f.Put(42009836, CardLocation.MonsterZone, 0, 1);
        if (mode == "no Ponix")
            for (int i = 0; i < 3; i++) f.Put(Ponix, CardLocation.Grave);
        if (mode == "full")
            for (int i = 0; i < 5; i++)
                f.Put(i < 3 ? InfiniteImpermanence : CalledByTheGrave, CardLocation.SpellZone, i).Position =
                    (int)CardPosition.FaceDownDefence;
        if (mode == "tax" || mode == "Droll")
        {
            Link(f, f.Put(mode == "tax" ? MaxxC : Droll, CardLocation.Hand, 0, 1));
            Resolve(f);
        }
        var menu = Menu(f);
        foreach (var card in f.Duel.Fields[0].Hand.Where(c => c.IsCode(Ash, Ponix)))
        {
            card.ActionIndex[0] = menu.SummonableCards.Count;
            menu.SummonableCards.Add(card);
        }
        var action = f.AI.OnSelectIdleCmd(menu);
        if (mode == "Ponix")
        {
            Check(action.Action == MainPhaseAction.MainAction.Summon && menu.SummonableCards[action.Index].Id == Ponix,
                "Preserve the direct Ponix starter over spending a spare Ash");
            return;
        }
        if (mode != "live" && mode != "negated")
        {
            Check(action.Action != MainPhaseAction.MainAction.Summon && !f.AI.HaveSelectedCards(),
                "Preserve Ash with " + mode);
            return;
        }
        Check(action.Action == MainPhaseAction.MainAction.Summon && menu.SummonableCards[action.Index].Id == Ash,
            "Put an expendable Ash on the field for Original");
        var fuel = menu.SummonableCards[action.Index];
        Move(f, fuel, CardLocation.MonsterZone);
        f.Duel.LastSummonPlayer = 0;
        f.Duel.SummoningCards.Add(fuel);
        f.AI.OnSummoning();
        f.Duel.SummoningCards.Clear();
        menu = Menu(f);
        Offer(menu, original, 3, Original * 16);
        action = f.AI.OnSelectIdleCmd(menu);
        Check(action.Action == MainPhaseAction.MainAction.Activate && action.Index == 3,
            "Take the offered Original after the normal summon");
        Move(f, original, CardLocation.SpellZone);
        Link(f, original, Original * 16);
        Check(f.Pick(HintMsg.ToGrave, fuel) == Ash, "Pay the same face-up Ash for Original");
        Move(f, fuel, CardLocation.Grave);
        if (mode == "negated")
        {
            Link(f, f.Put(Ash, CardLocation.Hand, 0, 1));
            Resolve(f, true);
            Move(f, original, CardLocation.Grave);
            Check(!f.AI.HaveSelectedCards() && f.Duel.Fields[0].GetMonsterCount() == 0
                && f.Duel.Fields[0].Graveyard.Contains(fuel) && f.Duel.Fields[0].GetCardCountInDeck(Ponix) == 3,
                "A negated Original keeps its paid cost and leaves no pending summon");
            return;
        }
        f.Duel.SolvingChainIndex = 1;
        Check(f.Pick(HintMsg.SpSummon, Make(Poplar), Make(Ponix)) == Ponix,
            "Original takes Ponix ahead of the other offered Level 1");
        var ponix = f.Put(Ponix, CardLocation.MonsterZone);
        Resolve(f);
        Move(f, original, CardLocation.Grave);
        Check(f.Duel.Fields[0].Hand.Count(c => c.Id == Ash) == 2 && f.AI.OnSelectEffectYn(ponix, Ponix * 16 + 1),
            "Ponix can search and the unused copies of Ash remain in hand");
        Link(f, ponix, Ponix * 16 + 1);
        f.Duel.SolvingChainIndex = 1;
        Check(f.Pick(HintMsg.AddToHand, Make(SkyBurn), Make(Island), Make(Sanctuary)) == Sanctuary,
            "Resume the Sanctuary line after paying Ash");
        Resolve(f);
    }

    private static void EmergencyAccess(string mode)
    {
        var f = new Fixture();
        f.Duel.Turn = 2;
        f.AI.OnNewTurn();
        var sacred = f.Put(mode == "no Sacred" ? Ash : Sacred, CardLocation.Hand);
        var one = f.Put(OneForOne, CardLocation.Hand);
        var other = f.Put(OneForOne, CardLocation.Hand);
        var enemy = f.Put(7894706, CardLocation.MonsterZone, 0, 1);
        if (mode == "spent search" || mode == "Qixing" || mode == "spent Sacred")
        {
            var ponix = f.Put(Ponix, CardLocation.MonsterZone);
            Link(f, ponix, Ponix * 16 + 1);
            Resolve(f);
            Move(f, ponix, CardLocation.Grave);
            f.Put(mode == "Qixing" ? 47710198 : 89631139, CardLocation.MonsterZone, 1, 1);
            if (mode == "Qixing") f.Duel.Fields[0].LifePoints = 300;
            if (mode == "spent Sacred")
            {
                Link(f, sacred, Sacred * 16);
                Resolve(f, true);
            }
        }
        else
        {
            var sanctuary = f.Put(Sanctuary, CardLocation.SpellZone);
            Move(f, sanctuary, CardLocation.Removed);
            f.Put(15291624, CardLocation.MonsterZone, 1, 1);
            f.Put(29301450, CardLocation.MonsterZone, 5, 1);
            f.Put(59138498, CardLocation.MonsterZone, 2, 1);
            f.Put(59138498, CardLocation.MonsterZone, 3, 1);
            if (mode == "below lethal") enemy.Position = (int)CardPosition.FaceUpDefence;
        }
        var menu = Menu(f);
        Offer(menu, one, 3);
        Offer(menu, other, 6);
        var action = f.AI.OnSelectIdleCmd(menu);
        if (mode != "Colossus" && mode != "spent search")
        {
            Check(action.Action != MainPhaseAction.MainAction.Activate && !f.AI.HaveSelectedCards(),
                "Hold the emergency One for One with " + mode);
            return;
        }
        Check(action.Action == MainPhaseAction.MainAction.Activate && (action.Index == 3 || action.Index == 6),
            "Deploy Ponix under visible lethal after " + mode);
        var spell = action.Index == 3 ? one : other;
        Move(f, spell, CardLocation.SpellZone);
        Link(f, spell);
        Check(f.Pick(HintMsg.ToGrave, sacred) == Sacred, "Send Sacred before recruiting the blocker");
        Move(f, sacred, CardLocation.Grave);
        f.Duel.SolvingChainIndex = 1;
        Check(f.Pick(HintMsg.SpSummon, Make(Poplar), Make(Ponix)) == Ponix,
            "Choose Ponix to enable the Sacred battle recovery");
        var position = f.AI.OnSelectPosition(Ponix, new[] { CardPosition.FaceUpAttack, CardPosition.FaceUpDefence });
        Check(position == CardPosition.FaceUpDefence, "Use defense so Ponix can absorb the attack");
        var blocker = f.Put(Ponix, CardLocation.MonsterZone);
        blocker.Position = (int)position;
        Resolve(f);
        Move(f, spell, CardLocation.Grave);
        if (mode == "Colossus")
            Check(!f.AI.OnSelectEffectYn(blocker, Ponix * 16 + 1), "Do not search into Colossus");
        menu = Menu(f);
        var link = f.Duel.Fields[0].ExtraDeck.First(c => c.Id == Linkuriboh);
        menu.SpecialSummonableCards.Add(link);
        Check(f.AI.OnSelectIdleCmd(menu).Action != MainPhaseAction.MainAction.SpSummon,
            "Preserve the FIRE body for Sacred instead of converting it to Linkuriboh");
    }

    private static void PreserveNormal(int normal, int copies)
    {
        var f = new Fixture();
        f.AI.OnNewTurn();
        var spell = f.Put(OneForOne, CardLocation.Hand);
        var body = f.Put(normal, CardLocation.Hand);
        var cost = new List<ClientCard> { body };
        for (int i = 0; i < copies; i++) cost.Add(f.Put(MaxxC, CardLocation.Hand));
        var menu = Menu(f);
        menu.SummonableCards.Add(body);
        Offer(menu, spell, 2);
        var action = f.AI.OnSelectIdleCmd(menu);
        Check(action.Action == MainPhaseAction.MainAction.Activate && action.Index == 2,
            "One for One can still recruit Ponix before the normal summon");
        Move(f, spell, CardLocation.SpellZone);
        Link(f, spell);
        var paid = f.AI.OnSelectCard(cost, 1, 1, HintMsg.ToGrave, false).Single();
        Check(cost.Contains(paid) && paid.Id == (copies == 1 ? normal : MaxxC),
            "Preserve the only Maxx C but pay a duplicate ahead of " + body.Name);
        Move(f, paid, CardLocation.Grave);
        Link(f, f.Put(Ash, CardLocation.Hand, 0, 1));
        Resolve(f, true);
        Move(f, spell, CardLocation.Grave);
        Check(f.Duel.Fields[0].Hand.Count(c => c.Id == MaxxC) == 1 && !f.AI.HaveSelectedCards(),
            "After Ash the chosen cost stays paid and no recruit is pending");
        if (copies == 1) return;
        menu = Menu(f);
        menu.SummonableCards.Add(body);
        action = f.AI.OnSelectIdleCmd(menu);
        Check(action.Action == MainPhaseAction.MainAction.Summon && menu.SummonableCards[action.Index] == body,
            "Use the retained normal summon after the paid spell failed");
    }


    private static void LevelOneAccess()
    {
        foreach (var mode in new[] { "last Ash", "Ponix", "no Ponix", "Colossus", "banish", "special lock", "tax",
            "Droll", "full", "live", "negated" })
            OriginalAccess(mode);
        foreach (var mode in new[] { "below lethal", "Qixing", "no Sacred", "spent Sacred", "Colossus", "spent search" })
            EmergencyAccess(mode);
    }


    public static int Main(string[] args)
    {
        if (args.Length != 2)
            throw new ArgumentException("FireKingChecks cards.cdb AI_FireKing.ydk");
        NamedCardsManager.Init(Path.GetFullPath(args[0]));
        bool extra = false;
        foreach (string line in File.ReadAllLines(args[1]))
        {
            if (line == "#extra") extra = true;
            if (line == "!side") break;
            int id;
            if (!int.TryParse(line, out id)) continue;
            if (NamedCard.Get(id) == null)
                throw new InvalidOperationException("Unknown card " + id);
            int canonical = Make(id).Id;
            if (extra) Extra.Add(canonical);
            else MainDeck.Add(NamedCard.Get(canonical));
        }
        Check(MainDeck.Count == 40 && Extra.Count == 15, "40 Main and 15 Extra");
        LevelOneAccess();
        PreserveNormal(Arvata, 2);
        PreserveNormal(Rangbali, 2);
        PreserveNormal(Arvata, 1);
        Opening();
        Extensions();
        AlternateRoutes();
        Interruptions();
        Recovery();
        WolfPlacement();
        OpponentTurn();
        Console.WriteLine(_checks + " Fire King synthetic checks passed");
        return 0;
    }
}
