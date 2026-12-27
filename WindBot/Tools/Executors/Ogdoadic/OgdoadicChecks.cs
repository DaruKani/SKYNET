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
using L = YGOSharp.OCGWrapper.Enums.CardLocation;
using A = WindBot.Game.MainPhaseAction.MainAction;

// Run in an isolated WindBot output directory with the Standard CDB as argument.
// Offered cards and events are synthetic. The dispatcher and card metadata are real.
internal class OgdoadicChecks
{
    private const int Nunu = 36010310, Nauya = 62405028, Zohah = 35998832, Keurse = 62383431;
    private const int Aron = 34172284, NightSword = 20295753, SnakeRain = 17189677;
    private const int Lily = 24050692, Daybreak = 78789356, Token = 78789357;
    private const int Habakiri = 13332685, Murakumo = 19899073, Futsu = 55397172;
    private const int Saji = 18176525, Aramasa = 40543231, Kusanagi = 82782870;
    private const int Prayers = 45171524, Ritual = 81560239, Purification = 17954937;
    private const int King = 11398059, Spider = 98978921, Lizardose = 9763474;
    private const int Unicorn = 38342335, Bao = 4731783, Masquerena = 65741786, Knight = 29301450;
    private static int checkedCount;
    private const BindingFlags Flags = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private static readonly List<int> MainDeck = new List<int>(), Extra = new List<int>();

    private readonly Duel duel = new Duel { IsNewRule = true, IsNewRule2020 = true, Turn = 1, Phase = DuelPhase.Main1 };
    private readonly GameAI ai;
    private ClientField Bot { get { return duel.Fields[0]; } }

    private OgdoadicChecks()
    {
        Bot.Init(40, 0, 0);
        duel.Fields[1].Init(40, 0, 1);
        Bot.LifePoints = 8000;
        Bot.SetInitialDeck(MainDeck.Select(NamedCard.Get));
        foreach (int id in Extra) Bot.ExtraDeck.Add(Card(id, L.Extra));
        ai = new GameAI(new GameClient(new WindBotInfo { Chat = false, Deck = "Ogdoadic", Dialog = "default" }), duel);
        ai.Executor = DecksManager.Instantiate(ai, duel);
        if (!(ai.Executor is OgdoadicExecutor) || ai.Executor.Deck != "AI_Ogdoadic") throw new Exception("registration");
        ai.OnNewTurn();
        ai.OnNewPhase();
    }

    private static void Assert(bool passed, string label)
    {
        if (!passed) throw new Exception("FAIL " + label);
        Console.WriteLine("PASS " + label);
        checkedCount++;
    }

    private static ClientCard Card(int id, L loc, int player = 0)
    {
        var c = new ClientCard(id, loc, 0, (int)CardPosition.FaceUpAttack) { Controller = player };
        if (c.Data == null) return c;
        foreach (string field in new[] { "Type", "Level", "Attribute", "Race", "Attack", "Defense", "LinkMarker" })
            typeof(ClientCard).GetProperty(field).SetValue(c, typeof(YGOSharp.OCGWrapper.Card).GetProperty(field).GetValue(c.Data));
        if (c.HasType(CardType.Link)) typeof(ClientCard).GetProperty("LinkCount").SetValue(c, c.Data.Level);
        if (c.HasType(CardType.Xyz) || c.HasType(CardType.Link)) typeof(ClientCard).GetProperty("Level").SetValue(c, 0);
        return c;
    }

    private ClientCard Add(int id, L loc, int player = 0)
    {
        var c = Card(id, loc, player);
        var field = duel.Fields[player];
        if (loc == L.Hand) field.Hand.Add(c);
        if (loc == L.Grave) field.Graveyard.Add(c);
        if (loc == L.MonsterZone)
        {
            c.Sequence = Array.IndexOf(field.MonsterZone, null);
            field.MonsterZone[c.Sequence] = c;
        }
        if (player == 0 && MainDeck.Contains(id))
        {
            typeof(ClientField).GetMethod("TrackRemoveFromDeck", Flags).Invoke(Bot, new object[] { id });
            Bot.Deck.RemoveAt(0);
        }
        return c;
    }

    private void Chain(ClientCard c, int offset = 0)
    {
        ai.OnChaining(c, c.Controller);
        duel.CurrentChain.Add(c);
        duel.CurrentChainInfo.Add(new ChainInfo(c, c.Controller, c.Id * 16 + offset));
        duel.LastChainPlayer = c.Controller;
    }

    private void End()
    {
        ai.OnChainEnd();
        duel.CurrentChain.Clear();
        duel.CurrentChainInfo.Clear();
        duel.SolvingChainIndex = 0;
        duel.LastChainPlayer = -1;
        duel.NegatedChainIndexList.Clear();
    }

    private void Resolve(int id, bool negated = false)
    {
        Chain(Card(id, L.Hand, 1));
        duel.SolvingChainIndex = 1;
        if (negated) duel.NegatedChainIndexList.Add(1);
        ai.OnChainSolved(1);
        End();
    }

    private bool Accept(ClientCard c, int offset = 0)
    {
        return ai.OnSelectEffectYn(c, c.Id * 16 + offset);
    }

    private int Pick(int hint, params ClientCard[] cards)
    {
        return ai.OnSelectCard(cards, 1, 1, hint, false).Single().Id;
    }

    private int DeckPick(int hint, params int[] ids)
    {
        return Pick(hint, ids.Select(id => Card(id, L.Deck)).ToArray());
    }

    private A Summon(int id)
    {
        var main = new MainPhase { CanEndPhase = true };
        main.SpecialSummonableCards.Add(Card(id, L.Extra));
        duel.MainPhase = main;
        return ai.OnSelectIdleCmd(main).Action;
    }

    private static void Opening()
    {
        var f = new OgdoadicChecks();
        var nunu = f.Add(Nunu, L.Hand);
        Assert(f.Accept(nunu), "Nunu opens");
        f.Chain(nunu);
        nunu.Location = L.Grave;
        f.Chain(Card(14558127, L.Hand, 1));
        f.duel.SolvingChainIndex = 1;
        Assert(f.DeckPick(HintMsg.ToGrave, Nauya, Saji, Zohah) == Zohah, "Nunu resolution uses original link through movement and later opponent link");
        f.duel.SolvingChainIndex = 2;
        Assert(f.ai.Executor.OnSelectCard(new[] { Card(Saji, L.Deck), Card(Zohah, L.Deck) }, 1, 1, HintMsg.ToGrave, false) == null, "opponent resolution untouched");
        f.End();

        f = new OgdoadicChecks();
        f.Add(Nunu, L.Grave);
        var zohah = f.Add(Zohah, L.Grave);
        var keurse = f.Add(Keurse, L.Hand);
        var haba = f.Add(Habakiri, L.Hand);
        Assert(f.Accept(zohah, 1), "Zohah recovery");
        Assert(f.Pick(HintMsg.ToGrave, haba, keurse) == Keurse, "recover Zohah by sending stranded Keurse before chain notification");
        f.End();
        Assert(f.ai.Executor.OnSelectCard(new[] { haba, keurse }, 1, 1, HintMsg.ToGrave, false) == null, "interrupted pre-chain cost owner retired");
        f = new OgdoadicChecks();
        var nauya = f.Add(Nauya, L.Hand);
        Assert(!f.Accept(nauya) && !f.ai.HaveSelectedCards(), "lone Nauya avoids hand send");
        var main = new MainPhase { CanEndPhase = true };
        main.SummonableCards.Add(nauya);
        main.ActivableCards.Add(nauya);
        main.ActivableIndexes.Add(0);
        main.ActivableDescs.Add(Nauya * 16);
        f.duel.MainPhase = main;
        Assert(f.ai.OnSelectIdleCmd(main).Action == A.Summon, "lone Nauya takes offered normal summon");
        f.Bot.Hand.Remove(nauya);
        f.Chain(Card(Nauya, L.MonsterZone), 1);
        f.duel.SolvingChainIndex = 1;
        Assert(f.DeckPick(HintMsg.AddToHand, Daybreak, Lily) == Lily, "Nauya takes Water Lily");
        f.End();
        f.Add(Nauya, L.MonsterZone);
        f.Chain(Card(Lily, L.SpellZone));
        f.duel.SolvingChainIndex = 1;
        Assert(f.DeckPick(HintMsg.ToGrave, NightSword, Keurse, Nunu) == Nunu, "Water Lily sends Nunu");
        f.End();
        f.Chain(Card(King, L.MonsterZone));
        f.duel.SolvingChainIndex = 1;
        Assert(f.DeckPick(HintMsg.AddToHand, Nauya, Habakiri) == Habakiri, "King bridges resolved Nauya to Habakiri");
        f.End();
        f.duel.Turn = 3;
        f.ai.OnNewTurn();
        f.Chain(Card(King, L.MonsterZone));
        f.duel.SolvingChainIndex = 1;
        Assert(f.DeckPick(HintMsg.AddToHand, Habakiri, Nauya) == Nauya, "new turn clears Nauya usage");
        f.End();

        f = new OgdoadicChecks();
        var king = f.Add(King, L.MonsterZone);
        var other = f.Add(Aramasa, L.MonsterZone);
        var snake = f.Add(Nauya, L.Hand);
        Assert(f.Accept(snake), "Nauya uses King as future tribute");
        f.Chain(snake);
        f.duel.SolvingChainIndex = 1;
        Assert(f.DeckPick(HintMsg.ToGrave, Nunu, Keurse) == Keurse, "Nauya sends Keurse");
        f.End();
        var light = f.Add(Keurse, L.Grave);
        var dark = f.Add(Nauya, L.Grave);
        Assert(f.Accept(light), "Keurse offers revival");
        Assert(f.Pick(HintMsg.Release, other, king) == King, "Keurse spends King");
        f.End();
        f.Chain(Card(Keurse, L.MonsterZone), 1);
        Assert(f.Pick(HintMsg.SpSummon, Card(Nunu, L.Grave), dark) == Nauya, "Keurse targets Nauya");
        f.End();
        f.Bot.Graveyard.Remove(light);
        light.Location = L.MonsterZone;
        light.Sequence = 2;
        f.Bot.MonsterZone[2] = light;
        f.Chain(Card(Nauya, L.MonsterZone), 1);
        f.duel.SolvingChainIndex = 1;
        Assert(f.DeckPick(HintMsg.AddToHand, Lily, Daybreak) == Daybreak, "Keurse on board enables Daybreak");
    }

    private static void Tokens()
    {
        var f = new OgdoadicChecks();
        var day = f.Add(Daybreak, L.Hand);
        var nauya = f.Add(Nauya, L.MonsterZone);
        Assert(!f.Accept(day) && !f.ai.HaveSelectedCards(), "no Daybreak without valuable tribute");
        var light = f.Add(Keurse, L.MonsterZone);
        Assert(f.Accept(day), "Daybreak available after Keurse");
        Assert(f.Pick(0, nauya, light) == Keurse, "Daybreak unhinted cost");
        f.Chain(day);
        f.duel.SolvingChainIndex = 1;
        Assert(Enumerable.Range(0, 3).All(i => f.ai.OnSelectYesNo(210)), "all three additional tokens");
        f.End();

        int[] ladder = { Spider, Lizardose, Unicorn, Bao };
        for (int i = 0; i < ladder.Length; i++)
        {
            f = new OgdoadicChecks();
            var keep = f.Add(Nauya, L.MonsterZone);
            var token = f.Add(Token, L.MonsterZone);
            var previous = f.Add(i == 0 ? Token : ladder[i - 1], L.MonsterZone);
            Assert(f.Summon(ladder[i]) == A.SpSummon, "ladder accepts " + ladder[i]);
            int count = i == 0 ? 1 : 2;
            var materials = f.ai.OnSelectCard(new[] { keep, token, previous }, count, count, HintMsg.LinkMaterial, false);
            Assert(materials.Count == count && !materials.Contains(keep) && materials.Distinct().Count() == count, "ladder preserves Nauya for " + ladder[i]);
        }
        f = new OgdoadicChecks();
        f.Add(Lizardose, L.MonsterZone);
        f.Add(Nauya, L.MonsterZone);
        Assert(f.Summon(Unicorn) == A.ToEndPhase && !f.ai.HaveSelectedCards(), "missing token does not spend Nauya or queue materials");
        f.Add(Nunu, L.Grave);
        f.Add(14558127, L.Hand);
        var bao = f.Add(Bao, L.MonsterZone);
        Assert(f.Accept(bao), "Bao extends one level four");
        Assert(f.ai.OnSelectOption(new[] { Bao * 16 + 2, Bao * 16 + 3 }) == 1, "Bao chooses revival");
        f.Chain(bao);
        f.duel.SolvingChainIndex = 1;
        Assert(f.Pick(HintMsg.SpSummon, Card(Keurse, L.Grave), Card(Nunu, L.Grave)) == Nunu, "Bao revives missing level four");
    }

    private static void Mitsurugi()
    {
        var f = new OgdoadicChecks();
        var haba = f.Add(Habakiri, L.Hand);
        var prayers = f.Add(Prayers, L.Hand);
        Assert(!f.Accept(prayers), "hold Prayers when Habakiri can start");
        Assert(f.Accept(haba), "Habakiri hand opener");
        f.Chain(haba);
        f.duel.SolvingChainIndex = 1;
        Assert(f.DeckPick(HintMsg.SpSummon, Kusanagi, Aramasa, Saji) == Saji, "summon Saji");
        Assert(f.Pick(HintMsg.Release, Card(King, L.MonsterZone), Card(Saji, L.MonsterZone)) == Saji, "tribute Saji");
        f.End();
        Assert(f.Accept(prayers), "Prayers after Habakiri");
        Assert(f.ai.OnSelectYesNo(Prayers * 16 + 1), "Prayers enables both effects");
        Assert(f.Pick(HintMsg.Release, Card(Futsu, L.Hand), haba) == Habakiri, "Prayers spends revealed Habakiri");
        f.Chain(prayers);
        f.duel.SolvingChainIndex = 1;
        Assert(f.DeckPick(HintMsg.AddToHand, Futsu, Murakumo, Aramasa) == Aramasa, "Prayers adds Aramasa");
        var aramasa = f.Add(Aramasa, L.Hand);
        Assert(f.ai.OnSelectYesNo(Prayers * 16 + 3), "pay 800 with summon");
        Assert(f.Pick(HintMsg.SpSummon, Card(Saji, L.Grave), aramasa) == Aramasa, "special summon Aramasa");
        f.Bot.LifePoints = 800;
        Assert(!f.ai.OnSelectYesNo(Prayers * 16 + 3), "refuse lethal damage");
        f.End();
        f.Chain(Card(Habakiri, L.Grave), 2);
        f.duel.SolvingChainIndex = 1;
        Assert(f.DeckPick(HintMsg.AddToHand, Prayers, Ritual) == Ritual, "tribute search adds Ritual");
        f.End();
        f.duel.Turn = 3;
        f.ai.OnNewTurn();
        Assert(!f.Accept(haba), "Habakiri remains used next turn");
        f.duel.Turn = 1;
        f.ai.OnNewTurn();
        Assert(f.Accept(haba), "new duel clears Habakiri usage");

        f = new OgdoadicChecks();
        var murakumo = f.Add(Murakumo, L.Hand);
        f.Chain(Card(Saji, L.Grave));
        f.End();
        var ritual = f.Add(Ritual, L.Hand);
        Assert(f.Accept(ritual), "Ritual offered");
        Assert(f.ai.OnSelectOption(new[] { Ritual * 16 + 1, Ritual * 16 + 2 }) == 1, "Ritual from hand first");
        f.Chain(ritual);
        f.duel.SolvingChainIndex = 1;
        Assert(f.DeckPick(HintMsg.Release, Aron, NightSword, Kusanagi) == Kusanagi, "first material Kusanagi");
        Assert(f.DeckPick(HintMsg.Release, Saji, NightSword) == NightSword, "second material Night Sword");
        f.End();
        f.Chain(Card(Kusanagi, L.Grave));
        Assert(f.Pick(HintMsg.AddToHand, Card(Saji, L.Grave), Card(Ritual, L.Grave)) == Ritual, "Kusanagi recovers Ritual");
        f.End();
        f.Bot.Hand.Remove(murakumo);
        murakumo.Location = L.MonsterZone;
        f.Bot.MonsterZone[0] = murakumo;
        Assert(f.ai.OnSelectOption(new[] { Ritual * 16 + 2, Ritual * 16 + 1 }) == 1, "Ritual switches to deck when Murakumo already present");
        f.Chain(ritual);
        f.duel.SolvingChainIndex = 1;
        Assert(f.DeckPick(HintMsg.SpSummon, Habakiri, Futsu) == Futsu, "deck mode summons Futsu");
        Assert(f.Pick(HintMsg.Release, murakumo, Card(Aron, L.Hand)) == Aron, "Aron covers eight levels");
        f.End();
        var aron = f.Add(Aron, L.Grave);
        Assert(!f.Accept(aron), "missing second tribute rejects Aron");
        var futsu = f.Add(Futsu, L.MonsterZone);
        Assert(f.Accept(aron), "Aron revives with two reusable rituals");
        var group = f.ai.OnSelectCard(new[] { Card(King, L.MonsterZone), murakumo, futsu }, 2, 2, HintMsg.Release, false);
        Assert(group.Contains(murakumo) && group.Contains(futsu), "Aron selects exact ritual pair");
    }

    private static void Interruptions()
    {
        var f = new OgdoadicChecks();
        var rain = f.Add(SnakeRain, L.Hand);
        f.Add(14558127, L.Hand);
        Assert(f.Accept(rain), "Rain can pay discard");
        f.Chain(rain);
        f.duel.SolvingChainIndex = 1;
        var rainTargets = new[] { Nunu, Nunu, Aron, Zohah, Keurse, Nauya, NightSword }.Select(id => Card(id, L.Deck)).ToList();
        var picked = f.ai.OnSelectCard(rainTargets, 4, 4, HintMsg.ToGrave, false);
        Assert(picked.Select(c => c.Id).SequenceEqual(new[] { Nunu, Nauya, Keurse, Zohah }), "Rain selects four distinct names");
        f.End();
        f.Resolve(91800273);
        Assert(!f.Accept(rain) && !f.ai.HaveSelectedCards(), "Shifter blocks Rain");
        f.duel.Turn++;
        f.ai.OnNewTurn();
        Assert(!f.Accept(rain), "Shifter persists next turn");
        f.duel.Turn++;
        f.ai.OnNewTurn();
        Assert(f.Accept(rain), "Shifter expires");
        f.End();
        f = new OgdoadicChecks();
        var king = f.Add(King, L.MonsterZone);
        f.Resolve(94145021);
        Assert(!f.Accept(king) && !f.ai.HaveSelectedCards(), "Droll blocks King");
        f.duel.Turn++;
        f.ai.OnNewTurn();
        f.Resolve(94145021, true);
        Assert(f.Accept(king), "negated Droll does not block King");
        f.End();
        typeof(ClientCard).GetProperty("Disabled").SetValue(king, 1);
        Assert(!f.Accept(king), "disabled King declines");
        f.Add(Nauya, L.Grave);
        Assert(f.Accept(f.Add(Keurse, L.Grave)), "Keurse recovers through disabled King");
        f.End();
        f = new OgdoadicChecks();
        f.Add(Nauya, L.Grave);
        f.Add(King, L.MonsterZone);
        f.Chain(Card(Lily, L.SpellZone));
        f.duel.SolvingChainIndex = 1;
        Assert(f.DeckPick(HintMsg.ToGrave, Nunu, Keurse) == Keurse, "Lily recovers missing Keurse after stopped Nauya");
        f.End();
        f.Resolve(23434538);
        f.Add(Keurse, L.MonsterZone);
        Assert(!f.Accept(f.Add(Daybreak, L.Hand)), "resolved Maxx C stops token ladder");
        f = new OgdoadicChecks();
        f.duel.Player = 1;
        var trap = f.Add(Purification, L.SpellZone);
        Assert(!f.Accept(trap), "trap rejects empty chain");
        f.Chain(Card(14558127, L.Hand, 1));
        Assert(f.Accept(trap), "trap answers enemy");
        Assert(f.Pick(0, Card(Keurse, L.MonsterZone), Card(Murakumo, L.MonsterZone)) == Murakumo, "trap prefers tribute payoff");
        f.End();
        f.Chain(Card(Masquerena, L.MonsterZone));
        f.duel.SolvingChainIndex = 1;
        Assert(f.Pick(HintMsg.SpSummon, Card(Unicorn, L.Extra), Card(Knight, L.Extra)) == Knight, "I:P chooses S:P");
        f.End();
        f.Chain(Card(Knight, L.MonsterZone));
        var faceDown = new ClientCard(0, L.MonsterZone, 0, (int)CardPosition.FaceDownDefence) { Controller = 1 };
        Assert(f.Pick(HintMsg.Remove, Card(Murakumo, L.MonsterZone), faceDown) == 0, "S:P takes offered opposing unknown card without identity");
        Assert(f.ai.Executor.OnSelectPlace(King, 0, L.MonsterZone, 0x42) == 0x02, "King leaves offered extra zone clear");
    }

    private static void Recovery()
    {
        var f = new OgdoadicChecks();
        var day = f.Add(Daybreak, L.Hand);
        f.Add(Keurse, L.MonsterZone);
        f.Chain(Card(27204311, L.Hand, 1));
        Assert(f.Accept(day), "Daybreak chains before Nibiru removes Keurse");
        f.Chain(day);
        f.duel.SolvingChainIndex = 2;
        Assert(!f.ai.OnSelectYesNo(210), "no excess tokens before Nibiru");
        f.End();

        f = new OgdoadicChecks();
        var primal = f.Add(27204312, L.MonsterZone);
        var nibiru = f.Add(27204311, L.MonsterZone, 1);
        var usedDay = f.Add(Daybreak, L.Grave);
        Assert(f.Accept(usedDay, 1), "Daybreak GY extension after wipe");
        Assert(f.Pick(HintMsg.ToDeck, Card(Nunu, L.Removed), Card(NightSword, L.Removed)) == NightSword,
            "recycle banished Night Sword");
        f.Chain(usedDay, 1);
        f.duel.SolvingChainIndex = 1;
        Assert(f.DeckPick(HintMsg.ToGrave, Aron, Saji, NightSword) == NightSword, "mill Night Sword for token partner");
        f.End();
        Assert(f.Accept(Card(NightSword, L.Grave)), "Night Sword trigger");
        f.End();
        var serpent = f.Add(NightSword, L.MonsterZone);
        Assert(f.Summon(8602351) == A.SpSummon, "Echidna recovery offered");
        Assert(f.ai.OnSelectCard(new[] { primal, serpent }, 2, 2, HintMsg.LinkMaterial, false).Count == 2,
            "Echidna uses token and Reptile");
        f.ai.CleanSelectMaterials();
        var echidna = Card(8602351, L.MonsterZone);
        Assert(f.Accept(echidna), "Echidna on summon");
        Assert(f.Pick(HintMsg.Faceup, Card(NightSword, L.MonsterZone, 1), nibiru) == 27204311, "zero highest attack");
        f.End();
        Assert(!f.Accept(echidna, 1), "no search if zero attack effect interrupted");
        typeof(ClientCard).GetProperty("Attack").SetValue(nibiru, 0);
        Assert(f.Accept(echidna, 1), "Echidna search after observed attack change");
        f.Chain(echidna, 1);
        f.duel.SolvingChainIndex = 1;
        Assert(f.DeckPick(HintMsg.AddToHand, Aron, Habakiri) == Habakiri, "recover Habakiri after Nibiru");

        f = new OgdoadicChecks();
        var saji = f.Add(Saji, L.MonsterZone);
        f.Chain(saji);
        f.duel.SolvingChainIndex = 1;
        Assert(f.DeckPick(HintMsg.AddToHand, Purification, Ritual, Prayers) == Prayers, "Saji fetches Prayers");
        f.End();
        var reptile = f.Add(Aron, L.Hand);
        var prayer = f.Add(Prayers, L.Hand);
        Assert(f.Accept(prayer) && f.ai.OnSelectYesNo(Prayers * 16 + 1), "Saji plus Reptile activates both Prayers modes");
        Assert(f.Pick(HintMsg.Release, saji, reptile) == Aron, "Saji preserved as Xyz material");
        f.Chain(prayer);
        f.duel.SolvingChainIndex = 1;
        Assert(f.DeckPick(HintMsg.AddToHand, Habakiri, Aramasa) == Aramasa, "Prayers obtains a second level four");
        f.End();
        var aramasa = f.Add(Aramasa, L.MonsterZone);
        f.Chain(aramasa);
        f.duel.SolvingChainIndex = 1;
        Assert(f.DeckPick(HintMsg.AddToHand, Murakumo, Habakiri) == Habakiri, "Aramasa bridges to Habakiri");
        f.End();
        Assert(f.Summon(King) == A.SpSummon, "King on two level fours");
        Assert(f.ai.OnSelectCard(new[] { saji, aramasa }, 2, 2, HintMsg.XyzMaterial, false).Count == 2, "King material pair");
        f.ai.CleanSelectMaterials();

        f = new OgdoadicChecks();
        f.duel.Player = 1;
        var mural = f.Add(Murakumo, L.Grave);
        var setPrayer = f.Add(Prayers, L.SpellZone);
        f.Add(Nauya, L.MonsterZone, 1);
        Assert(!f.Accept(setPrayer), "no revival assumed for unsummoned ritual");
        typeof(ClientCard).GetProperty("ProcCompleted").SetValue(mural, 1);
        Assert(f.Accept(setPrayer), "opponent-turn Prayers revives properly summoned ritual");
        f.Chain(setPrayer);
        f.duel.SolvingChainIndex = 1;
        Assert(!f.ai.OnSelectYesNo(Prayers * 16 + 2), "skip exclusive search to revive");
        Assert(f.ai.OnSelectYesNo(Prayers * 16 + 4), "take revival offer");
        Assert(f.Pick(HintMsg.SpSummon, Card(Saji, L.Grave), mural) == Murakumo, "revive Murakumo on opposing field");
        f.End();
        var boss = Card(Murakumo, L.MonsterZone);
        Assert(f.Accept(boss), "Murakumo wipe");
        f.End();
        Assert(!f.Accept(boss, 1), "Murakumo ignores empty chain");
        f.Chain(Card(Nauya, L.MonsterZone, 1));
        Assert(f.Accept(boss, 1), "Murakumo discard or negate");
        f.End();
        var futsu = Card(Futsu, L.MonsterZone);
        Assert(f.Accept(futsu), "Futsu answer to opposing summon");
        Assert(f.Pick(HintMsg.SpSummon, Card(Aron, L.Grave), mural) == Murakumo, "Futsu prefers wipe");
        f.End();
        f.Chain(Card(Futsu, L.Grave), 1);
        f.duel.SolvingChainIndex = 1;
        Assert(f.DeckPick(HintMsg.AddToHand, Ritual, Purification) == Purification, "Futsu takes second backrow with Prayers set");
        Assert(f.ai.OnSelectYesNo(Futsu * 16 + 2), "Futsu revive after tribute");
        f.End();
        f.Add(King, L.MonsterZone);
        var purge = f.Add(Purification, L.Grave);
        Assert(f.Accept(purge, 1), "Purification grave revival");
        Assert(f.Pick(HintMsg.SpSummon, Card(Nauya, L.Grave), mural) == Murakumo, "Purification targets Murakumo");
        f.Chain(purge, 1);
        f.duel.SolvingChainIndex = 1;
        Assert(f.Pick(HintMsg.Release, futsu, Card(King, L.MonsterZone)) == King, "Purification releases spare monster");
    }

    private static void Responses()
    {
        var f = new OgdoadicChecks();
        var maxx = f.Add(23434538, L.Hand);
        Assert(!f.Accept(maxx), "reserve Maxx C");
        f.duel.Player = 1;
        Assert(f.Accept(maxx), "Maxx C on opponent turn");
        f.End();
        f.Chain(Card(Nauya, L.Hand, 1));
        Assert(f.Accept(f.Add(14558127, L.Hand)), "Ash opposing deck effect");
        f.End();
        var ash = f.Add(14558127, L.Grave, 1);
        f.Chain(ash);
        Assert(f.Accept(f.Add(24224830, L.Hand)), "Called by the Grave answers Ash");
        Assert(f.Pick(HintMsg.Remove, Card(94145021, L.Grave, 1), ash) == 14558127, "Called by targets correct opponent card");
        f.End();
        var opposing = f.Add(19899073, L.MonsterZone, 1);
        var own = f.Add(Murakumo, L.MonsterZone);
        var sp = f.Add(Knight, L.MonsterZone);
        f.duel.ChainTargets.Add(own);
        f.Chain(opposing);
        Assert(f.Accept(sp, 1), "S:P temporary response");
        Assert(f.Pick(HintMsg.Remove, sp, own) == Murakumo, "S:P saves targeted own ritual");
        Assert(f.ai.OnSelectCard(new[] { sp, opposing }, 1, 1, HintMsg.Remove, false).Single() == opposing,
            "S:P second target opposing face-up monster");
        f.End();
        var bao = f.Add(Bao, L.MonsterZone);
        Assert(f.Accept(bao), "Bao pop on opposing board");
        Assert(f.ai.OnSelectOption(new[] { Bao * 16 + 3, Bao * 16 + 2 }) == 1, "Bao chooses destruction index");
        f.Chain(bao);
        f.duel.SolvingChainIndex = 1;
        Assert(f.ai.OnSelectCard(new[] { own, opposing }, 1, 1, HintMsg.Destroy, false).Single() == opposing, "Bao destroys opponent only");
        f.End();
        f.duel.Player = 0;
        f.duel.Phase = DuelPhase.Standby;
        Assert(f.Accept(bao, 1), "Bao standby draw filter");
        f.Chain(bao, 1);
        f.duel.SolvingChainIndex = 1;
        var toDeck = f.ai.OnSelectCard(new[] { Card(Ritual, L.Hand), Card(NightSword, L.Hand), Card(Keurse, L.Hand) }, 2, 2, HintMsg.ToDeck, false);
        Assert(toDeck.Count == 2 && toDeck.All(c => !c.IsCode(Ritual)), "Bao returns exact count while preserving Ritual");
        f.End();
        f = new OgdoadicChecks();
        f.Add(Nunu, L.Grave);
        var liz = f.Add(Lizardose, L.MonsterZone);
        Assert(f.Accept(liz), "Lizardose draw is useful");
        Assert(f.Pick(HintMsg.Remove, Card(Nauya, L.MonsterZone), Card(Nunu, L.Grave)) == Nunu, "banish spent grave Reptile");
        Assert(f.Pick(HintMsg.Target, liz, Card(Nauya, L.MonsterZone, 1)) == Nauya, "Lizardose target stage");
        f.End();
        var unicorn = Card(Unicorn, L.MonsterZone);
        Assert(!f.Accept(unicorn), "no Unicorn self-removal");
        f.Add(14558127, L.Hand);
        opposing = f.Add(19899073, L.MonsterZone, 1);
        Assert(f.Accept(unicorn), "Unicorn removal available");
        Assert(f.Pick(HintMsg.ToDeck, liz, opposing) == Murakumo, "Unicorn targets opponent");
        f.End();
        f = new OgdoadicChecks();
        var king = f.Add(King, L.MonsterZone);
        var aron = f.Add(Aron, L.MonsterZone);
        var futsu = f.Add(Futsu, L.MonsterZone);
        Assert(f.Accept(aron, 1), "Aron reacts to opposing add");
        f.End();
        Assert(f.Accept(aron, 2), "Aron resource recovery");
        f.Chain(aron, 2);
        f.duel.SolvingChainIndex = 1;
        Assert(f.DeckPick(HintMsg.AddToHand, Nauya, Habakiri) == Habakiri, "Aron searches unused starter");
        f.End();
        Assert(f.Summon(Masquerena) == A.SpSummon, "I:P assembled with partner left");
        var pair = f.ai.OnSelectCard(new[] { king, aron, futsu }, 2, 2, HintMsg.LinkMaterial, false);
        Assert(!pair.Contains(futsu), "I:P protects Futsu");
    }

    private static void Extensions()
    {
        var f = new OgdoadicChecks();
        f.Add(Nunu, L.Grave);
        f.Add(Nauya, L.Grave);
        f.Add(Keurse, L.Grave);
        f.Add(Zohah, L.Grave);
        var lily = f.Add(Lily, L.Hand);
        Assert(f.Accept(lily), "Water Lily four-name extension");
        f.Chain(lily);
        f.duel.SolvingChainIndex = 1;
        Assert(f.DeckPick(HintMsg.ToGrave, Nunu, Nauya, Aramasa) == Aramasa, "Water Lily chooses a fifth distinct name");
        Assert(f.ai.OnSelectYesNo(Lily * 16), "accept offered Water Lily revival");
        Assert(f.Pick(HintMsg.SpSummon, Card(Zohah, L.Grave), Card(Aramasa, L.Grave)) == Aramasa, "Water Lily bridges to Mitsurugi");

        f = new OgdoadicChecks();
        f.Chain(Card(Habakiri, L.Hand));
        f.End();
        f.Add(Nauya, L.MonsterZone);
        var unicorn = f.Add(Unicorn, L.MonsterZone);
        var day = f.Add(Daybreak, L.Grave);
        Assert(f.Accept(day, 1), "three-token line extends with Daybreak");
        f.Chain(day, 1);
        f.duel.SolvingChainIndex = 1;
        Assert(f.DeckPick(HintMsg.ToGrave, Aron, NightSword, Nunu) == Nunu, "unused Nunu pairs with Nauya after third token");
        f.End();
        var king = f.Add(King, L.MonsterZone);
        Assert(f.Summon(Bao) == A.SpSummon, "Unicorn can use spent King with no fourth token");
        var materials = f.ai.OnSelectCard(new[] { f.Bot.MonsterZone[0], unicorn, king }, 2, 2, HintMsg.LinkMaterial, false);
        Assert(materials.Contains(king) && materials.Contains(unicorn), "three-token Bao materials");
        f.ai.CleanSelectMaterials();
        f = new OgdoadicChecks();
        var saji = f.Add(Saji, L.Hand);
        var haba = f.Add(Habakiri, L.Hand);
        var main = new MainPhase { CanEndPhase = true };
        main.SummonableCards.Add(saji);
        main.ActivableCards.Add(haba);
        main.ActivableIndexes.Add(0);
        main.ActivableDescs.Add(Habakiri * 16);
        f.duel.MainPhase = main;
        Assert(f.ai.OnSelectIdleCmd(main).Action == A.Summon, "drawn Saji is summoned instead of expecting a second copy");
        f = new OgdoadicChecks();
        f.Chain(Card(Ritual, L.SpellZone));
        f.duel.SolvingChainIndex = 1;
        Assert(f.DeckPick(HintMsg.Release, NightSword, Saji) == Saji, "unused Saji is tribute priority after Kusanagi");
        Assert(f.ai.OnSelectCard(new[] { Card(Saji, L.Deck) }, 0, 1, HintMsg.Release, true).Count == 0,
            "stop at a complete ritual selection");
        f.End();
        f = new OgdoadicChecks();
        var cost = f.Add(Zohah, L.Grave);
        f.Add(Nunu, L.Grave);
        f.Add(14558127, L.Hand);
        f.duel.LastSummonPlayer = 0;
        f.ai.OnSummoning();
        Assert(!f.Accept(cost, 1), "no Zohah cost after normal summon spent");
        f.duel.Turn = 3;
        f.ai.OnNewTurn();
        Assert(f.Accept(cost, 1), "normal summon restored next turn");
    }

    public static int Main(string[] args)
    {
        try
        {
            NamedCardsManager.Init(Path.GetFullPath(args[0]));
            typeof(GameAI).Assembly.GetType("WindBot.Program").GetProperty("Rand", Flags).SetValue(null, new Random(11));
            DecksManager.Init();
            bool extra = false;
            foreach (string line in File.ReadAllLines("Decks/AI_Ogdoadic.ydk"))
            {
                if (line == "#extra") extra = true;
                if (line == "!side") break;
                int id;
                if (Int32.TryParse(line, out id)) (extra ? Extra : MainDeck).Add(Card(id, L.Deck).Id);
            }
            Assert(MainDeck.Count == 40 && Extra.Count == 15 && MainDeck.Concat(Extra).All(id => NamedCard.Get(id) != null), "deck shape and metadata");
            Opening();
            Tokens();
            Mitsurugi();
            Interruptions();
            Recovery();
            Responses();
            Extensions();
            Console.WriteLine("Passed " + checkedCount + " synthetic checks.");
            return 0;
        }
        catch (Exception ex)
        {
            Console.WriteLine(ex);
            return 1;
        }
    }
}
