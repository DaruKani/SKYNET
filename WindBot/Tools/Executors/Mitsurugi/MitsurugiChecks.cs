using System;
using System.IO;
using System.Linq;
using WindBot;
using WindBot.Game;
using WindBot.Game.AI;
using WindBot.Game.AI.Decks;
using YGOSharp.OCGWrapper;
using YGOSharp.OCGWrapper.Enums;

// Compile against WindBot.exe with /langversion:6 and run beside it with
// <path-to-standard-cards.cdb> as the sole argument. Synthetic prompts only.
internal static class MitsurugiChecks
{
    private const int Habakiri = 13332685, Aramasa = 40543231, Kusanagi = 82782870, Saji = 18176525;
    private const int Futsu = 55397172, Murakumo = 19899073, Serpent = 20295753, Nibiru = 27204311;
    private const int Ritual = 81560239, Mirror = 49721684, Prayers = 45171524, Purification = 17954937;
    private const int King = 11398059, Granite = 32530043, Masquerena = 65741786, PhotonLord = 8165596;
    private static Duel duel;
    private static GameAI ai;
    private static ClientField bot;

    private static ClientCard Make(int id, CardLocation location = CardLocation.Hand, int controller = 0)
    {
        var card = new ClientCard(id, location, 0, (int)CardPosition.FaceUpAttack) { Controller = controller };
        if (id == 0)
            return card;
        var stream = new MemoryStream();
        var writer = new BinaryWriter(stream);
        writer.Write((int)(Query.Level | Query.Type | Query.Attack));
        writer.Write(card.Data.Type);
        writer.Write(card.Data.Level);
        writer.Write(card.Data.Attack);
        stream.Position = 0;
        card.Update(new BinaryReader(stream), duel);
        return card;
    }

    private static void Start()
    {
        duel = new Duel { Turn = 1, Phase = DuelPhase.Main1, IsNewRule = true, IsNewRule2020 = true };
        bot = duel.Fields[0];
        bot.Init(40, 0, 0);
        bot.LifePoints = 8000;
        duel.Fields[1].Init(40, 0, 1);
        var deck = File.ReadAllLines("Decks/AI_Mitsurugi.ydk");
        bot.SetInitialDeck(deck.SkipWhile(s => s != "#main").Skip(1).TakeWhile(s => s != "#extra")
            .Select(s => NamedCard.Get(int.Parse(s))));
        foreach (var id in deck.SkipWhile(s => s != "#extra").Skip(1).TakeWhile(s => s != "!side"))
            bot.ExtraDeck.Add(Make(int.Parse(id), CardLocation.Extra));
        ai = new GameAI(new GameClient(new WindBotInfo { Chat = false }), duel);
        ai.Executor = new MitsurugiExecutor(ai, duel);
        ai.OnNewTurn();
    }

    private static void Check(bool success, string name)
    {
        if (!success)
            throw new InvalidOperationException(name);
        Console.WriteLine("PASS " + name);
    }

    private static void Link(int id, CardLocation zone = CardLocation.SpellZone, int player = 0)
    {
        ClientCard card = Make(id, zone, player);
        ai.OnChaining(card, player);
        duel.CurrentChain.Add(card);
        duel.CurrentChainInfo.Add(new ChainInfo(card, player, id * 16));
        duel.LastChainPlayer = player;
    }

    private static void End()
    {
        ai.OnChainEnd();
        duel.SolvingChainIndex = 0;
        duel.CurrentChain.Clear();
        duel.CurrentChainInfo.Clear();
        duel.NegatedChainIndexList.Clear();
        duel.LastChainPlayer = -1;
    }

    private static void Pick(int expected, int hint, CardLocation location, params int[] ids)
    {
        var cards = ids.Select(id => Make(id, location)).ToList();
        var selected = ai.OnSelectCard(cards, 1, 1, hint, false);
        Check(selected.Count == 1 && selected[0].Id == expected && cards.Contains(selected[0]),
            NamedCard.Get(expected).Name + " for prompt " + hint);
    }

    private static void Opening(int starter, int first, int second)
    {
        Start();
        if (starter == Aramasa)
        {
            duel.LastSummonPlayer = 0;
            ai.OnSummoning();
            bot.MonsterZone[0] = Make(Aramasa, CardLocation.MonsterZone);
            Link(Aramasa, CardLocation.MonsterZone);
        }
        else if (starter == Prayers)
        {
            Link(Prayers);
            Check(!ai.OnSelectYesNo(Prayers * 16 + 1), "no tribute on Prayers opener");
        }
        if (starter != Habakiri)
        {
            duel.SolvingChainIndex = 1;
            Pick(Habakiri, HintMsg.AddToHand, CardLocation.Deck, Futsu, Habakiri);
            End();
        }
        Link(Habakiri, CardLocation.Hand);
        bot.Hand.Add(Make(Habakiri));
        duel.SolvingChainIndex = 1;
        Pick(Saji, HintMsg.SpSummon, CardLocation.Deck, Aramasa, Saji);
        Pick(Saji, HintMsg.Release, CardLocation.MonsterZone, Aramasa, Saji);
        End();
        Link(Saji, CardLocation.Grave);
        duel.SolvingChainIndex = 1;
        Pick(Ritual, HintMsg.AddToHand, CardLocation.Deck, Mirror, Prayers, Ritual);
        End();
        Link(Ritual);
        Check(ai.OnSelectOption(new[] { Ritual * 16 + 1, Ritual * 16 + 2 }) == 1, "summon from hand first");
        Link(14558127, CardLocation.Grave, 1);
        duel.NegatedChainIndexList.Add(2);
        duel.SolvingChainIndex = 1;
        Pick(Habakiri, HintMsg.SpSummon, CardLocation.Hand, Murakumo, Habakiri);
        Pick(first, HintMsg.Release, CardLocation.Deck, Kusanagi, Serpent, Aramasa, Saji);
        Pick(second, HintMsg.Release, CardLocation.Deck, first, Saji, second);
        End();
        bot.Hand.Clear();
        bot.MonsterZone[1] = Make(Habakiri, CardLocation.MonsterZone);
        bot.Graveyard.Add(Make(Ritual, CardLocation.Grave));
        if (starter != Aramasa)
        {
            Link(Aramasa, CardLocation.Grave);
            duel.SolvingChainIndex = 1;
            Pick(starter == Prayers ? Kusanagi : Futsu, HintMsg.AddToHand, CardLocation.Deck, Habakiri, Futsu, Kusanagi);
            End();
        }
        Link(Kusanagi, CardLocation.Grave);
        Pick(Ritual, HintMsg.AddToHand, CardLocation.Grave, Saji, Ritual);
        End();
        Link(Ritual);
        Check(ai.OnSelectOption(new[] { Ritual * 16 + 2, Ritual * 16 + 1 }) == 1, "summon from deck next");
        duel.SolvingChainIndex = 1;
        Pick(Murakumo, HintMsg.SpSummon, CardLocation.Deck, Futsu, Murakumo);
        Pick(Habakiri, HintMsg.Release, CardLocation.MonsterZone, Aramasa, Habakiri);
        End();
        Link(Habakiri, CardLocation.Grave);
        duel.SolvingChainIndex = 1;
        Pick(Mirror, HintMsg.AddToHand, CardLocation.Deck, Prayers, Ritual, Mirror);
        End();
        Link(Mirror);
        duel.SolvingChainIndex = 1;
        Pick(Futsu, HintMsg.SpSummon, CardLocation.Hand, Habakiri, Futsu);
        Pick(Murakumo, HintMsg.Release, CardLocation.MonsterZone, Habakiri, Murakumo);
        End();
        Link(Murakumo, CardLocation.Grave);
        duel.SolvingChainIndex = 1;
        Pick(starter == Prayers ? Purification : Prayers, HintMsg.AddToHand, CardLocation.Deck, Prayers, Purification);
        End();
    }

    private static void CheckRecoveryAndDisruption()
    {
        Start();
        Link(95492061, CardLocation.MonsterZone);
        duel.SolvingChainIndex = 1;
        Pick(Habakiri, HintMsg.AddToHand, CardLocation.Deck, Mirror, Ritual, Habakiri);
        End();
        bot.Hand.Add(Make(Mirror));
        Link(Habakiri, CardLocation.Grave);
        duel.SolvingChainIndex = 1;
        Pick(Futsu, HintMsg.AddToHand, CardLocation.Deck, Prayers, Purification, Futsu);
        End();
        Link(23434538, CardLocation.Grave, 1);
        duel.SolvingChainIndex = 1;
        ai.OnChainSolved(1);
        End();
        bot.MonsterZone[0] = Make(Murakumo, CardLocation.MonsterZone);
        Link(Habakiri, CardLocation.Grave);
        duel.SolvingChainIndex = 1;
        Pick(Purification, HintMsg.AddToHand, CardLocation.Deck, Ritual, Purification);
        Check(!ai.OnSelectYesNo(Habakiri * 16 + 3), "stop after Murakumo under Maxx C");
        End();
        Check(!ai.OnSelectEffectYn(Make(Serpent, CardLocation.Grave), -1), "decline surplus summon");
        duel.Turn++;
        duel.Player = 1;
        ai.OnNewTurn();
        Check(ai.OnSelectEffectYn(Make(Serpent, CardLocation.Grave), -1), "Serpent after Maxx C expires");
        Check(!ai.OnSelectEffectYn(bot.MonsterZone[0], Murakumo * 16), "no empty-board wipe");
        duel.Fields[1].MonsterZone[0] = Make(Aramasa, CardLocation.MonsterZone, 1);
        Check(ai.OnSelectEffectYn(bot.MonsterZone[0], Murakumo * 16), "wipe on summon");
        Link(Aramasa, CardLocation.MonsterZone, 1);
        Check(ai.OnSelectEffectYn(bot.MonsterZone[0], Murakumo * 16 + 1), "discard or negate");
        Check(ai.OnSelectEffectYn(Make(PhotonLord, CardLocation.MonsterZone), PhotonLord * 16), "Photon Lord negate");
        Link(PhotonLord, CardLocation.MonsterZone);
        Pick(Murakumo, HintMsg.RemoveXyz, CardLocation.Overlay, Habakiri, Murakumo);
        End();
        Link(Aramasa, CardLocation.MonsterZone, 1);
        Check(ai.OnSelectEffectYn(Make(Purification, CardLocation.SpellZone), -1), "Purification responds");
        Link(Purification);
        Pick(Habakiri, HintMsg.Release, CardLocation.MonsterZone, Futsu, Habakiri);
        End();
        Check(!ai.OnSelectEffectYn(Make(Nibiru), -1), "hold Nibiru against lone monster");
        duel.Fields[1].MonsterZone[1] = Make(King, CardLocation.MonsterZone, 1);
        Check(ai.OnSelectEffectYn(Make(Nibiru), -1), "Nibiru against multiple bodies");

        Start();
        Link(King, CardLocation.MonsterZone);
        Pick(Aramasa, HintMsg.RemoveXyz, CardLocation.Overlay, Serpent, Aramasa);
        duel.SolvingChainIndex = 1;
        bot.MonsterZone[0] = Make(Habakiri, CardLocation.MonsterZone);
        Pick(Futsu, HintMsg.AddToHand, CardLocation.Deck, Saji, Murakumo, Futsu);
        End();
        bot.MonsterZone[1] = Make(King, CardLocation.MonsterZone);
        bot.MonsterZone[2] = Make(Aramasa, CardLocation.MonsterZone);
        duel.Fields[1].MonsterZone[0] = Make(Murakumo, CardLocation.MonsterZone, 1);
        duel.MainPhase.CanBattlePhase = true;
        duel.MainPhase.SpecialSummonableCards.Add(Make(29301450, CardLocation.Extra));
        Check(ai.OnSelectIdleCmd(duel.MainPhase).Action == MainPhaseAction.MainAction.SpSummon, "S:P into large threat");
        var link = ai.OnSelectCard(bot.GetFaceupMonsters(), 2, 2, HintMsg.LinkMaterial, false);
        Check(link.Any(c => c.Id == King) && link.Any(c => c.Id == Aramasa), "spent rank 4 enables banish");
        ai.CleanSelectMaterials();
        Link(Aramasa, CardLocation.MonsterZone, 1);
        duel.ChainTargets.Add(bot.MonsterZone[0]);
        Link(29301450, CardLocation.MonsterZone);
        Check(ai.OnSelectCard(bot.GetFaceupMonsters(), 1, 1, HintMsg.Remove, false).Single() == bot.MonsterZone[0],
            "S:P shields a targeted ally");
    }

    private static void Main(string[] args)
    {
        Config.Load(new string[0]);
        NamedCardsManager.Init(Path.GetFullPath(args[0]));
        DecksManager.Init();
        Check(DecksManager.HasDeck("Mitsurugi"), "registration");
        CheckRecoveryAndDisruption();
        Opening(Aramasa, Serpent, Kusanagi);
        Opening(Prayers, Aramasa, Serpent);
        Opening(Habakiri, Aramasa, Kusanagi);
        bot.MonsterZone[2] = Make(Futsu, CardLocation.MonsterZone);
        bot.Graveyard.Add(Make(Kusanagi, CardLocation.Grave));
        Link(Prayers);
        bot.LifePoints = 800;
        Check(!ai.OnSelectYesNo(Prayers * 16 + 1), "avoid lethal cost");
        bot.LifePoints = 8000;
        Check(ai.OnSelectYesNo(Prayers * 16 + 1), "extender tribute");
        Pick(Futsu, HintMsg.Release, CardLocation.MonsterZone, Habakiri, Futsu);
        var costs = new[] { Make(Futsu), bot.MonsterZone[2] };
        Check(ai.OnSelectCard(costs, 1, 1, HintMsg.Release, false).Single() == costs[1], "tribute the summoned copy");
        duel.SolvingChainIndex = 1;
        Pick(Aramasa, HintMsg.AddToHand, CardLocation.Deck, Habakiri, Aramasa);
        Pick(Kusanagi, HintMsg.SpSummon, CardLocation.Grave, Saji, Kusanagi);
        End();
        Link(Futsu, CardLocation.Grave);
        Link(Mirror, CardLocation.Grave);
        duel.SolvingChainIndex = 1;
        Pick(Purification, HintMsg.AddToHand, CardLocation.Deck, Prayers, Purification);
        End();
        Link(Futsu, CardLocation.MonsterZone);
        Pick(Murakumo, HintMsg.SpSummon, CardLocation.Grave, Saji, Murakumo);
        Pick(Saji, HintMsg.SpSummon, CardLocation.Grave, Saji);
        End();
        Link(Granite, CardLocation.MonsterZone);
        Pick(Aramasa, HintMsg.RemoveXyz, CardLocation.Overlay, Kusanagi, Aramasa);
        duel.SolvingChainIndex = 1;
        Pick(Nibiru, HintMsg.AddToHand, CardLocation.Deck, Nibiru);
        End();

        Start();
        Link(Aramasa, CardLocation.MonsterZone);
        duel.NegatedChainIndexList.Add(1);
        duel.SolvingChainIndex = 1;
        ai.OnChainSolved(1);
        End();
        Check(ai.OnSelectEffectYn(Make(Prayers), Prayers * 16), "negated starter can pivot to Prayers");
        Link(94145021, CardLocation.Grave, 1);
        duel.SolvingChainIndex = 1;
        ai.OnChainSolved(1);
        End();
        Check(!ai.OnSelectEffectYn(Make(Prayers), Prayers * 16) && !ai.HaveSelectedCards(), "Droll rejects search cleanly");
        Check(!ai.OnSelectEffectYn(Make(Purification, CardLocation.SpellZone), -1), "no negate without opposing chain");
        duel.Turn++;
        ai.OnNewTurn();
        Check(ai.OnSelectEffectYn(Make(Prayers), Prayers * 16), "Droll reset");
        Link(Habakiri, CardLocation.Hand);
        bot.Hand.Add(Make(Habakiri));
        duel.NegatedChainIndexList.Add(1);
        duel.SolvingChainIndex = 1;
        ai.OnChainSolved(1);
        End();
        Check(ai.OnSelectEffectYn(Make(Prayers), Prayers * 16), "recover after negated reveal");
        Link(Prayers);
        duel.SolvingChainIndex = 1;
        Pick(Saji, HintMsg.AddToHand, CardLocation.Deck, Aramasa, Futsu, Saji);
        End();
        duel.Turn++;
        ai.OnNewTurn();
        Check(!ai.OnSelectEffectYn(Make(Habakiri), Habakiri * 16), "reveal does not reset");
        Check(!ai.OnSelectEffectYn(Make(Granite, CardLocation.MonsterZone), Granite * 16 + 1), "do not set Nibiru");

        Start();
        int[] field = { Habakiri, Murakumo, Futsu, Saji, King };
        for (int i = 0; i < field.Length; ++i)
            bot.MonsterZone[i] = Make(field[i], CardLocation.MonsterZone);
        var main = duel.MainPhase;
        main.SpecialSummonableCards.Add(Make(PhotonLord, CardLocation.Extra));
        main.SpecialSummonableCards.Add(Make(Masquerena, CardLocation.Extra));
        Check(ai.OnSelectIdleCmd(main).Action == MainPhaseAction.MainAction.SpSummon, "I:P before Photon Lord");
        var pair = ai.OnSelectCard(bot.GetFaceupMonsters(), 2, 2, HintMsg.LinkMaterial, false);
        Check(pair.Any(c => c.Id == King) && pair.Any(c => c.Id == Saji), "I:P preserves three rituals");
        ai.CleanSelectMaterials();
        bot.MonsterZone[3] = bot.MonsterZone[4] = null;
        bot.MonsterZone[5] = Make(Masquerena, CardLocation.MonsterZone);
        main.SpecialSummonableCards.RemoveAt(1);
        Check(ai.OnSelectIdleCmd(main).Action == MainPhaseAction.MainAction.SpSummon, "Photon Lord offered");
        pair = ai.OnSelectCard(bot.GetFaceupMonsters(), 2, 2, HintMsg.XyzMaterial, false);
        Check(pair.Any(c => c.Id == Murakumo) && pair.Any(c => c.Id == Habakiri), "preserve Futsu");
        ai.CleanSelectMaterials();
        duel.Player = 1;
        Check(!ai.OnSelectEffectYn(bot.MonsterZone[5], -1), "do not convert I:P on empty enemy board");
        duel.Fields[1].MonsterZone[0] = Make(0, CardLocation.MonsterZone, 1);
        Check(ai.OnSelectEffectYn(bot.MonsterZone[5], -1), "I:P against a field commitment");
        Link(Masquerena, CardLocation.MonsterZone);
        duel.SolvingChainIndex = 1;
        Pick(29301450, HintMsg.SpSummon, CardLocation.Extra, Masquerena, 29301450);
        Pick(Murakumo, HintMsg.LinkMaterial, CardLocation.MonsterZone, Futsu, Habakiri, Murakumo);
        End();
        Link(29301450, CardLocation.MonsterZone);
        var targets = new[] { bot.MonsterZone[2], duel.Fields[1].MonsterZone[0] };
        Check(ai.OnSelectCard(targets, 1, 1, HintMsg.Remove, false).Single() == targets[1], "S:P chooses opposing card");
    }
}
