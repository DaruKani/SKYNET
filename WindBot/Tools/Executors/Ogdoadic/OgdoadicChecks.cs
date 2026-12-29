using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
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
    private const int Raviel = 96345184, Hamon = 50251045;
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
        f.Chain(Card(10045474, L.SpellZone, 1));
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

    private MainPhase Menu()
    {
        return duel.MainPhase = new MainPhase { CanEndPhase = true };
    }

    private static void Offer(MainPhase menu, ClientCard card, int index, int desc = 0)
    {
        menu.ActivableCards.Add(card);
        menu.ActivableDescs.Add(desc);
        menu.ActivableIndexes.Add(index);
    }

    private void Move(ClientCard card, L destination, int zone = 0)
    {
        var source = card.Location;
        duel.RemoveCard(source, card, 0, card.Sequence);
        duel.AddCard(destination, card, 0, zone, card.Position, card.Id);
        ai.OnMove(card, 0, (int)source, 0, (int)destination);
    }

    private void Solve(int index, bool negated = false)
    {
        duel.SolvingChainIndex = index;
        if (negated)
            duel.NegatedChainIndexList.Add(index);
        ai.OnChainSolved(index);
        if (index == 1)
            End();
    }

    private bool CanProject(int id, L from, bool freesZone = false)
    {
        var capture = typeof(OgdoadicExecutor).GetMethod("Capture", Flags);
        var position = capture.Invoke(ai.Executor, new object[] { Menu() });
        return (bool)position.GetType().GetMethod("CanSpecial", Flags)
            .Invoke(position, new object[] { id, from, freesZone });
    }

    private static void RainAgainstAsh(bool drawTax)
    {
        var f = new OgdoadicChecks();
        f.Resolve(23434538, !drawTax);
        var rain = f.Add(SnakeRain, L.Hand);
        var habakiri = f.Add(Habakiri, L.Hand);
        f.Add(23434538, L.Hand);
        f.Add(23434538, L.Hand);
        f.Add(23434538, L.Hand);
        var menu = f.Menu();
        Offer(menu, habakiri, 7, Habakiri * 16);
        Offer(menu, rain, 2);
        var action = f.ai.OnSelectIdleCmd(menu);
        if (drawTax)
        {
            Assert(action.Action == A.Activate && action.Index == 7,
                "resolved Maxx C favors the shorter Habakiri line over Snake Rain");
            return;
        }
        Assert(action.Action == A.Activate && action.Index == 2,
            "with no draw pressure, use Snake Rain before spending Habakiri");
        f.Move(rain, L.SpellZone);
        var paid = f.ai.OnSelectCard(f.Bot.Hand, 1, 1, HintMsg.Discard, false).Single();
        Assert(paid.Id == 23434538 && f.Bot.Hand.Contains(paid),
            "Rain discards an offered duplicate, retaining the once-per-duel starter");
        f.Move(paid, L.Grave);
        f.Chain(rain);
        f.Chain(f.Add(14558127, L.Grave, 1));
        f.Solve(2);
        f.Solve(1, true);
        f.Move(rain, L.Grave);
        menu = f.Menu();
        Offer(menu, habakiri, 4, Habakiri * 16);
        action = f.ai.OnSelectIdleCmd(menu);
        Assert(action.Action == A.Activate && action.Index == 4 && !f.ai.HaveSelectedCards() &&
            f.Bot.Graveyard.SequenceEqual(new[] { paid, rain }) && f.Bot.Hand.Count == 3,
            "after Ash, keep the payment and replan to the actual Habakiri offer without four imagined mills");
        f.Chain(habakiri);
        f.duel.SolvingChainIndex = 1;
        Assert(f.DeckPick(HintMsg.SpSummon, Aramasa, Kusanagi, Saji) == Saji,
            "the first new summon prompt belongs to Habakiri");
        var saji = f.Add(Saji, L.MonsterZone);
        Assert(f.Pick(HintMsg.Release, saji) == Saji, "the recruited Saji is available for tribute");
        f.Move(saji, L.Grave);
        f.Solve(1);
        f.Chain(saji);
        f.duel.SolvingChainIndex = 1;
        Assert(f.DeckPick(HintMsg.AddToHand, Ritual, Prayers) == Prayers, "Saji bridges to Prayers after the interruption");
        f.Solve(1);
    }

    private static void RainBeforeSerpent(bool reverse)
    {
        var f = new OgdoadicChecks();
        var rain = f.Add(SnakeRain, L.Hand);
        var snake = f.Add(NightSword, L.Hand);
        var ash = f.Add(14558127, L.Hand);
        var maxx = f.Add(23434538, L.Hand);
        var called = f.Add(24224830, L.Hand);
        var menu = f.Menu();
        var normals = new[] { snake, ash, maxx };
        if (reverse) Array.Reverse(normals);
        for (int i = 0; i < normals.Length; ++i)
        {
            normals[i].ActionIndex[0] = i;
            menu.SummonableCards.Add(normals[i]);
        }
        Offer(menu, rain, 2);
        var action = f.ai.OnSelectIdleCmd(menu);
        Assert(action.Action == A.Activate && action.Index == 2,
            "activate Snake Rain before normal Night Sword, reversed " + reverse);
        f.Move(rain, L.SpellZone);
        var costs = f.Bot.Hand.ToArray();
        if (reverse) Array.Reverse(costs);
        Assert(f.ai.OnSelectCard(costs, 1, 1, HintMsg.Discard, false).Single() == snake,
            "discard the drawn Night Sword and retain both hand traps, reversed " + reverse);
        f.Move(snake, L.Grave);
        f.Chain(rain);
        if (!reverse)
        {
            f.duel.SolvingChainIndex = 1;
            var offered = new[] { Aron, Zohah, Nunu, Keurse, Saji, Nauya }.Select(id => Card(id, L.Deck)).ToArray();
            var sent = f.ai.OnSelectCard(offered, 4, 4, HintMsg.ToGrave, false);
            Assert(sent.Count == 4 && sent.All(offered.Contains)
                && new HashSet<int>(sent.Select(c => c.Id)).SetEquals(new[] { Nunu, Nauya, Keurse, Zohah }),
                "resolved Rain loads the four Ogdoadics after Night Sword was paid as cost");
            return;
        }
        // If Ash resolves, the discard stays spent and the four sends never happened.
        f.Chain(f.Add(14558127, L.Grave, 1));
        f.Solve(2);
        f.Solve(1, true);
        f.Move(rain, L.Grave);
        menu = f.Menu();
        menu.SummonableCards.Add(ash);
        menu.SummonableCards.Add(maxx);
        menu.SpellSetableCards.Add(called);
        action = f.ai.OnSelectIdleCmd(menu);
        Assert(action.Action == A.SetSpell && !f.ai.HaveSelectedCards()
            && f.Bot.Graveyard.SequenceEqual(new[] { snake, rain }) && f.Bot.Hand.SequenceEqual(new[] { ash, maxx, called }),
            "after negated Rain set Called by with no invented revival or stale send");
    }

    private static void KeepCalledBy()
    {
        var f = new OgdoadicChecks();
        var rain = f.Add(SnakeRain, L.Hand);
        var habakiri = f.Add(Habakiri, L.Hand);
        var called = f.Add(24224830, L.Hand);
        f.Add(23434538, L.Hand);
        f.Add(23434538, L.Hand);
        var menu = f.Menu();
        Offer(menu, rain, 2);
        Offer(menu, habakiri, 7, Habakiri * 16);
        var action = f.ai.OnSelectIdleCmd(menu);
        Assert(action.Action == A.Activate && action.Index == 2, "start with Snake Rain when holding protection");
        f.Move(rain, L.SpellZone);
        var paid = f.ai.OnSelectCard(f.Bot.Hand, 1, 1, HintMsg.Discard, false).Single();
        Assert(paid.Id == 23434538 && f.Bot.Hand.Contains(paid),
            "discard a duplicate Maxx C and preserve the only Called by the Grave for Ash");
        f.Move(paid, L.Grave);
        f.Chain(rain);
        var ash = f.Add(14558127, L.Grave, 1);
        f.Chain(ash);
        Assert(f.Accept(called), "protect Snake Rain after the opponent actually discards Ash");
        Assert(f.Pick(HintMsg.Remove, ash) == 14558127, "target the public Ash in the opposing graveyard");
    }

    private static void TwoRemnants()
    {
        var f = new OgdoadicChecks();
        var nunu = f.Add(Nunu, L.Hand);
        var nauya = f.Add(Nauya, L.Hand);
        f.Add(14558127, L.Hand);
        f.Add(23434538, L.Hand);
        f.Add(24224830, L.Hand);
        var menu = f.Menu();
        nunu.ActionIndex[0] = 4;
        nauya.ActionIndex[0] = 5;
        menu.SummonableCards.Add(nauya);
        menu.SummonableCards.Add(nunu);
        Offer(menu, nauya, 3, Nauya * 16);
        Offer(menu, nunu, 6, Nunu * 16);
        var action = f.ai.OnSelectIdleCmd(menu);
        Assert(action.Action == A.Activate && action.Index == 6, "with both Remnants, use Nunu before the Normal Summon");
        f.Chain(nunu);
        f.Move(nunu, L.Grave);
        f.duel.SolvingChainIndex = 1;
        Assert(f.DeckPick(HintMsg.ToGrave, Nauya, Zohah, Saji) == Zohah, "Nunu loads Zohah while Nauya is held");
        var zohah = f.Add(Zohah, L.Grave);
        f.Solve(1);
        menu = f.Menu();
        menu.SummonableCards.Add(nauya);
        Offer(menu, zohah, 1, Zohah * 16 + 1);
        Offer(menu, nunu, 7, Nunu * 16 + 1);
        Offer(menu, nauya, 3, Nauya * 16);
        action = f.ai.OnSelectIdleCmd(menu);
        Assert(action.Action == A.Activate && action.Index == 3, "Nauya puts Keurse in the graveyard before spending a discard");
        f.Chain(nauya);
        f.Move(nauya, L.Grave);
        f.duel.SolvingChainIndex = 1;
        Assert(f.DeckPick(HintMsg.ToGrave, Nunu, Keurse, Aron) == Keurse, "Nauya sends Keurse");
        var keurse = f.Add(Keurse, L.Grave);
        f.Solve(1);
        menu = f.Menu();
        Offer(menu, zohah, 1, Zohah * 16 + 1);
        Offer(menu, nunu, 7, Nunu * 16 + 1);
        action = f.ai.OnSelectIdleCmd(menu);
        Assert(action.Action == A.Activate && action.Index == 7, "bring back Nunu without an early Zohah hand cost");
        f.Chain(nunu, 1);
        f.duel.SolvingChainIndex = 1;
        f.Move(nunu, L.MonsterZone);
        f.Solve(1);
        menu = f.Menu();
        Offer(menu, zohah, 1, Zohah * 16 + 1);
        Offer(menu, keurse, 8, Keurse * 16);
        action = f.ai.OnSelectIdleCmd(menu);
        Assert(action.Action == A.Activate && action.Index == 8 && f.Pick(HintMsg.Release, nunu) == Nunu,
            "Keurse releases the self-revived Nunu");
        f.Move(nunu, L.Removed);
        f.Chain(keurse);
        f.duel.SolvingChainIndex = 1;
        f.Move(keurse, L.MonsterZone);
        f.Solve(1);
        Assert(f.Accept(keurse, 1), "Keurse accepts its revival trigger");
        f.Chain(keurse, 1);
        f.duel.SolvingChainIndex = 1;
        Assert(f.Pick(HintMsg.SpSummon, zohah, nauya) == Nauya, "Keurse chooses Nauya over Zohah");
        f.Move(nauya, L.MonsterZone, 1);
        f.Solve(1);
        Assert(f.Accept(nauya, 1), "the revived Nauya can search");
        f.Chain(nauya, 1);
        f.duel.SolvingChainIndex = 1;
        Assert(f.DeckPick(HintMsg.AddToHand, Daybreak, Lily) == Lily, "use Water Lily for the Night Sword pair");
        var lily = f.Add(Lily, L.Hand);
        f.Solve(1);
        menu = f.Menu();
        Offer(menu, lily, 3);
        Offer(menu, zohah, 1, Zohah * 16 + 1);
        action = f.ai.OnSelectIdleCmd(menu);
        Assert(action.Action == A.Activate && action.Index == 3, "use Lily before Zohah");
        f.Move(lily, L.SpellZone);
        f.Chain(lily);
        f.duel.SolvingChainIndex = 1;
        Assert(f.DeckPick(HintMsg.ToGrave, Nunu, Aramasa, NightSword) == NightSword,
            "send Night Sword by effect with fewer than five graveyard names");
        var serpent = f.Add(NightSword, L.Grave);
        f.Solve(1);
        f.Move(lily, L.Grave);
        Assert(f.Accept(serpent), "revive Night Sword after Lily sends it by effect");
        f.Chain(serpent);
        f.duel.SolvingChainIndex = 1;
        f.Move(serpent, L.MonsterZone, 2);
        f.Solve(1);
        menu = f.Menu();
        var link = f.Bot.ExtraDeck.First(c => c.Id == Masquerena);
        var xyz = f.Bot.ExtraDeck.First(c => c.Id == King);
        link.ActionIndex[1] = 2;
        xyz.ActionIndex[1] = 4;
        menu.SpecialSummonableCards.Add(link);
        menu.SpecialSummonableCards.Add(xyz);
        Offer(menu, zohah, 1, Zohah * 16 + 1);
        action = f.ai.OnSelectIdleCmd(menu);
        Assert(action.Action == A.SpSummon && action.Index == 4,
            "overlay the two level fours for King before committing either to I:P");
        var pair = f.ai.OnSelectCard(new[] { serpent, nauya }, 2, 2, HintMsg.XyzMaterial, false);
        Assert(pair.Count == 2 && pair.Contains(serpent) && pair.Contains(nauya),
            "keep Keurse and overlay Nauya with Night Sword");
    }

    // ivanryan1, Nunu + Discard, drawn Night Sword Serpent variation.
    private static void DrawnSerpent(bool ash, bool reverse)
    {
        var f = new OgdoadicChecks();
        var nunu = f.Add(Nunu, L.Hand);
        var snake = f.Add(NightSword, L.Hand);
        f.Add(14558127, L.Hand);
        f.Add(23434538, L.Hand);
        f.Add(ash ? 23434538 : 24224830, L.Hand);
        string label = ", Ash " + ash + ", reversed " + reverse;
        var menu = f.Menu();
        nunu.ActionIndex[0] = 2;
        snake.ActionIndex[0] = 5;
        menu.SummonableCards.Add(reverse ? nunu : snake);
        menu.SummonableCards.Add(reverse ? snake : nunu);
        Offer(menu, nunu, 3, Nunu * 16);
        var action = f.ai.OnSelectIdleCmd(menu);
        Assert(action.Action == A.Activate && action.Index == 3, "use Nunu before normal Night Sword" + label);
        f.Chain(nunu);
        f.Move(nunu, L.Grave);
        ClientCard zohah = null;
        if (ash)
        {
            f.Chain(Card(14558127, L.Grave, 1));
            f.Solve(2);
            f.Solve(1, true);
            Assert(f.Bot.Graveyard.Contains(nunu) && f.Bot.HasInDeck(Zohah),
                "Ash stops the send but Nunu remains paid");
        }
        else
        {
            f.duel.SolvingChainIndex = 1;
            Assert(f.DeckPick(HintMsg.ToGrave, Nauya, Zohah, Saji) == Zohah,
                "load Zohah as backup with Night Sword in hand" + label);
            zohah = f.Add(Zohah, L.Grave);
            f.Solve(1);
        }
        menu = f.Menu();
        menu.SummonableCards.Add(snake);
        if (!reverse && zohah != null) Offer(menu, zohah, 1, Zohah * 16 + 1);
        Offer(menu, nunu, 7, Nunu * 16 + 1);
        if (reverse && zohah != null) Offer(menu, zohah, 1, Zohah * 16 + 1);
        action = f.ai.OnSelectIdleCmd(menu);
        Assert(action.Action == A.Activate && action.Index == 7 && !f.ai.HaveSelectedCards(),
            "revive Nunu on an empty field without paying Zohah" + label);
        f.Chain(nunu, 1);
        f.duel.SolvingChainIndex = 1;
        f.Move(nunu, L.MonsterZone);
        f.Solve(1);
        menu = f.Menu();
        menu.SummonableCards.Add(snake);
        if (zohah != null) Offer(menu, zohah, 1, Zohah * 16 + 1);
        action = f.ai.OnSelectIdleCmd(menu);
        Assert(action.Action == A.Summon && action.Index == 5, "normal the drawn Night Sword" + label);
        f.duel.LastSummonPlayer = 0;
        f.ai.OnSummoning();
        f.Move(snake, L.MonsterZone, 1);
        menu = f.Menu();
        var king = f.Bot.ExtraDeck.First(c => c.Id == King);
        king.ActionIndex[1] = 4;
        menu.SpecialSummonableCards.Add(king);
        if (zohah != null) Offer(menu, zohah, 1, Zohah * 16 + 1);
        action = f.ai.OnSelectIdleCmd(menu);
        Assert(action.Action == A.SpSummon && action.Index == 4, "overlay for King with three cards retained" + label);
        var pair = f.ai.OnSelectCard(new[] { snake, nunu }, 2, 2, HintMsg.XyzMaterial, false);
        Assert(pair.Count == 2 && pair.Contains(nunu) && pair.Contains(snake) && f.Bot.Hand.Count == 3,
            "King uses Nunu and Night Sword" + label);
        f.ai.CleanSelectMaterials();
        foreach (var material in pair)
        {
            f.Move(material, L.Overlay);
            king.RawOverlays.Add(material.RawId);
        }
        f.Move(king, L.MonsterZone);
        f.duel.SummoningCards.Add(king);
        f.ai.OnSpSummoned();
        f.duel.SummoningCards.Clear();
        menu = f.Menu();
        Offer(menu, king, 2);
        if (zohah != null) Offer(menu, zohah, 1, Zohah * 16 + 1);
        action = f.ai.OnSelectIdleCmd(menu);
        Assert(action.Action == A.Activate && action.Index == 2, "use the first King before a discard" + label);
        Assert(f.Pick(HintMsg.RemoveXyz, snake, nunu) == Nunu, "detach spent Nunu" + label);
        king.RawOverlays.Remove(nunu.RawId);
        f.Move(nunu, L.Grave);
        f.Chain(king);
        f.duel.SolvingChainIndex = 1;
        Assert(f.DeckPick(HintMsg.AddToHand, Habakiri, Aron, Nauya) == Nauya, "King finds Nauya for Keurse" + label);
        var nauya = f.Add(Nauya, L.Hand);
        f.Solve(1);
        menu = f.Menu();
        Offer(menu, nauya, 6, Nauya * 16);
        if (zohah != null) Offer(menu, zohah, 1, Zohah * 16 + 1);
        action = f.ai.OnSelectIdleCmd(menu);
        Assert(action.Action == A.Activate && action.Index == 6, "activate the searched Nauya" + label);
        f.Chain(nauya);
        f.Move(nauya, L.Grave);
        f.duel.SolvingChainIndex = 1;
        Assert(f.DeckPick(HintMsg.ToGrave, Nunu, Aron, Keurse) == Keurse, "Nauya loads Keurse" + label);
        var keurse = f.Add(Keurse, L.Grave);
        f.Solve(1);
        Assert(f.Accept(keurse) && f.Pick(HintMsg.Release, king) == King,
            "Keurse can release the searched-out King" + label);
    }

    private static OgdoadicChecks OpenKeurseKing(bool reverse)
    {
        var f = new OgdoadicChecks();
        var nunu = f.Add(Nunu, L.Hand);
        var keurse = f.Add(Keurse, L.Hand);
        f.Add(14558127, L.Hand);
        f.Add(14558127, L.Hand);
        f.Add(23434538, L.Hand);
        var menu = f.Menu();
        menu.SummonableCards.Add(nunu);
        Offer(menu, nunu, 5, Nunu * 16);
        var action = f.ai.OnSelectIdleCmd(menu);
        Assert(action.Action == A.Activate && action.Index == 5, "open Nunu with Keurse and three hand traps");
        f.Chain(nunu);
        f.Move(nunu, L.Grave);
        f.duel.SolvingChainIndex = 1;
        Assert(f.DeckPick(HintMsg.ToGrave, Nauya, Zohah) == Zohah, "send Zohah to load the drawn Keurse");
        var zohah = f.Add(Zohah, L.Grave);
        f.Solve(1);
        menu = f.Menu();
        if (reverse) Offer(menu, nunu, 2, Nunu * 16 + 1);
        Offer(menu, zohah, 1, Zohah * 16 + 1);
        if (!reverse) Offer(menu, nunu, 2, Nunu * 16 + 1);
        action = f.ai.OnSelectIdleCmd(menu);
        var costs = f.Bot.Hand.ToArray();
        if (reverse) Array.Reverse(costs);
        Assert(action.Action == A.Activate && action.Index == 1 && f.Pick(HintMsg.ToGrave, costs) == Keurse,
            "recover Zohah by sending Keurse");
        f.Move(keurse, L.Grave);
        f.Chain(zohah, 1);
        f.duel.SolvingChainIndex = 1;
        f.Move(zohah, L.Hand);
        f.Solve(1);
        menu = f.Menu();
        zohah.ActionIndex[0] = 4;
        menu.SummonableCards.Add(zohah);
        Offer(menu, nunu, 2, Nunu * 16 + 1);
        action = f.ai.OnSelectIdleCmd(menu);
        Assert(action.Action == A.Activate && action.Index == 2, "revive Nunu while the field is empty");
        f.Chain(nunu, 1);
        f.duel.SolvingChainIndex = 1;
        f.Move(nunu, L.MonsterZone, 1);
        f.Solve(1);
        menu = f.Menu();
        menu.SummonableCards.Add(zohah);
        Offer(menu, keurse, 7, Keurse * 16);
        action = f.ai.OnSelectIdleCmd(menu);
        Assert(action.Action == A.Summon && action.Index == 4, "normal Zohah before paying Keurse");
        f.duel.LastSummonPlayer = 0;
        f.ai.OnSummoning();
        f.Move(zohah, L.MonsterZone);
        var king = f.Bot.ExtraDeck.First(c => c.Id == King);
        menu = f.Menu();
        Offer(menu, keurse, 7, Keurse * 16);
        king.ActionIndex[1] = 6;
        menu.SpecialSummonableCards.Add(king);
        action = f.ai.OnSelectIdleCmd(menu);
        Assert(action.Action == A.SpSummon && action.Index == 6, "make King before reviving Keurse");
        var pair = reverse ? new[] { nunu, zohah } : new[] { zohah, nunu };
        var materials = f.ai.OnSelectCard(pair, 2, 2, HintMsg.XyzMaterial, false);
        f.ai.CleanSelectMaterials();
        foreach (var material in materials)
        {
            f.Move(material, L.Overlay);
            king.RawOverlays.Add(material.RawId);
        }
        f.Move(king, L.MonsterZone);
        f.duel.SummoningCards.Add(king);
        f.ai.OnSpSummoned();
        f.duel.SummoningCards.Clear();
        menu = f.Menu();
        if (!reverse) Offer(menu, keurse, 7, Keurse * 16);
        Offer(menu, king, 3, King * 16);
        if (reverse) Offer(menu, keurse, 7, Keurse * 16);
        action = f.ai.OnSelectIdleCmd(menu);
        Assert(action.Action == A.Activate && action.Index == 3 && f.Pick(HintMsg.RemoveXyz, pair) == Nunu,
            "take King's search first and detach Nunu");
        king.RawOverlays.Remove(nunu.RawId);
        f.Move(nunu, L.Grave);
        f.Chain(king);
        return f;
    }

    private enum KingBranch { Search, Ash, Direct, Belle, Crow, Veiler }
    private enum AshRevival { Declined, Accepted, Droll, StopSearch }

    private static void KeurseAfterKing(KingBranch branch, bool reverse, AshRevival revival = AshRevival.Declined)
    {
        var f = OpenKeurseKing(reverse);
        var king = f.Bot.MonsterZone.First(c => c != null && c.Id == King);
        var keurse = f.Bot.Graveyard.First(c => c.Id == Keurse);
        var nunu = f.Bot.Graveyard.First(c => c.Id == Nunu);
        string label = ", " + branch + ", reversed " + reverse + ", Ash revival " + revival;
        if (branch == KingBranch.Search)
        {
            f.duel.SolvingChainIndex = 1;
            Assert(f.DeckPick(HintMsg.AddToHand, Nauya, Aron, Habakiri) == Habakiri,
                "uninterrupted King keeps the Mitsurugi line" + label);
            return;
        }
        var ash = f.Add(14558127, L.Grave, 1);
        f.Chain(ash);
        f.Solve(2);
        f.Solve(1, true);
        Assert(king.RawOverlays.SequenceEqual(new[] { Zohah }) && f.Bot.Hand.Count == 3 && !king.IsDisabled(),
            "Ash negates the search after detaching Nunu without disabling King" + label);
        if (branch == KingBranch.Direct)
            Assert(f.Accept(keurse), "accept Keurse with Zohah still under the spent King" + label);
        else
        {
            var menu = f.Menu();
            Offer(menu, keurse, 7, Keurse * 16);
            var action = f.ai.OnSelectIdleCmd(menu);
            Assert(action.Action == A.Activate && action.Index == 7, "recover through Keurse after Ash on King" + label);
        }
        Assert(f.Pick(HintMsg.Release, king) == King, "release the spent King for Keurse" + label);
        var zohah = Card(king.RawOverlays.Single(), L.Overlay);
        king.RawOverlays.Clear();
        f.Move(king, L.Grave);
        f.Move(zohah, L.Grave);
        f.Chain(keurse);
        if (branch == KingBranch.Belle)
        {
            f.Chain(f.Add(73642296, L.Grave, 1));
            f.Solve(2);
            f.Solve(1, true);
            Assert(f.ai.OnSelectIdleCmd(f.Menu()).Action == A.ToEndPhase && !f.ai.HaveSelectedCards()
                && f.Bot.GetMonsterCount() == 0 && f.Bot.Graveyard.Contains(zohah),
                "Belle stops Keurse without refunding King or inventing a revival" + label);
            return;
        }
        if (branch == KingBranch.Crow)
        {
            f.Chain(f.Add(24508238, L.Grave, 1));
            f.duel.SolvingChainIndex = 2;
            f.Move(zohah, L.Removed);
            f.Solve(2);
        }
        f.duel.SolvingChainIndex = 1;
        f.Move(keurse, L.MonsterZone);
        if (revival != AshRevival.Declined)
        {
            f.duel.RemoveCard(L.Grave, ash, 1, ash.Sequence);
            f.duel.AddCard(L.MonsterZone, ash, 1, 0, (int)CardPosition.FaceUpDefence, ash.Id);
            f.ai.OnMove(ash, 1, (int)L.Grave, 1, (int)L.MonsterZone);
            typeof(ClientCard).GetProperty("Disabled").SetValue(ash, 1);
        }
        f.Solve(1);
        Assert(f.Accept(keurse, 1), "Keurse can target after King and its material leave" + label);
        if (branch == KingBranch.Crow)
        {
            Assert(f.Pick(HintMsg.SpSummon, nunu) == Nunu, "Crow leaves only Nunu as a legal target" + label);
            return;
        }
        Assert(f.Pick(HintMsg.SpSummon, reverse ? new[] { zohah, nunu } : new[] { nunu, zohah }) == Zohah,
            "revive the detached Zohah over the spent Nunu" + label);
        f.Chain(keurse, 1);
        f.duel.SolvingChainIndex = 1;
        zohah.LastLocation = L.Grave;
        f.Move(zohah, L.MonsterZone, 1);
        f.Solve(1);
        Assert(f.Accept(zohah), "use Zohah's separate on-revival effect" + label);
        f.Chain(zohah);
        if (branch == KingBranch.Veiler)
        {
            f.Chain(f.Add(97268402, L.Grave, 1));
            f.Solve(2);
            typeof(ClientCard).GetProperty("Disabled").SetValue(zohah, 1);
            f.Solve(1, true);
            Assert(!f.ai.HaveSelectedCards() && f.Bot.Hand.Count == 3 && f.Bot.HasInDeck(Aron),
                "stopped Zohah has no send or Aron payment" + label);
            KeurseLink(f, keurse, zohah, null, reverse, false, revival, label);
            return;
        }
        f.duel.SolvingChainIndex = 1;
        f.Add(0, L.Hand, 1);
        Assert(f.DeckPick(HintMsg.AddToHand, reverse ? new[] { Aron, Nunu, Nauya } : new[] { Nauya, Nunu, Aron }) == Aron,
            "find Aron when the normal summon and both Nunu effects are spent" + label);
        var aron = f.Add(Aron, L.Hand);
        var hand = f.Bot.Hand.ToArray();
        if (reverse) Array.Reverse(hand);
        Assert(f.Pick(HintMsg.ToGrave, hand) == Aron, "send the searched Aron by effect instead of a hand trap" + label);
        f.Move(aron, L.Grave);
        f.Solve(1);
        if (revival == AshRevival.Droll)
            f.Resolve(94145021);
        if (branch == KingBranch.Direct && revival == AshRevival.Declined)
            Assert(f.Accept(aron), "take the actual Aron offer after Zohah resolves" + label);
        else if (KeurseLink(f, keurse, zohah, aron, reverse, branch == KingBranch.Direct, revival, label))
            return;
        var pair = reverse ? new[] { zohah, keurse } : new[] { keurse, zohah };
        var tribute = f.ai.OnSelectCard(pair, 2, 2, HintMsg.Release, false);
        Assert(tribute.Contains(keurse) && tribute.Contains(zohah) && f.Bot.Hand.Count == 3,
            "pay both spent monsters while keeping the hand traps" + label);
        f.Move(keurse, L.Grave);
        f.Move(zohah, L.Removed);
        f.Chain(aron);
        f.duel.SolvingChainIndex = 1;
        f.Move(aron, L.MonsterZone);
        f.Solve(1);
    }

    private static bool KeurseLink(OgdoadicChecks f, ClientCard keurse, ClientCard zohah, ClientCard aron,
        bool reverse, bool direct, AshRevival revival, string label)
    {
        const int Echidna = 8602351;
        var menu = f.Menu();
        if (direct) f.duel.MainPhase = null;
        if (aron != null) Offer(menu, aron, 9, Aron * 16);
        var links = new[] { Masquerena, Knight, Echidna };
        if (reverse) Array.Reverse(links);
        foreach (int id in links)
        {
            var link = f.Bot.ExtraDeck.First(c => c.Id == id);
            link.ActionIndex[1] = id == Echidna ? 7 : id == Knight ? 5 : 3;
            menu.SpecialSummonableCards.Add(link);
        }
        var action = f.ai.OnSelectIdleCmd(menu);
        if (revival == AshRevival.Declined || revival == AshRevival.Droll)
        {
            if (aron == null)
                Assert(action.Action == A.ToEndPhase && !f.ai.HaveSelectedCards(), "no opposing body for Echidna" + label);
            else
                Assert(action.Action == A.Activate && action.Index == 9, "keep Aron when Echidna cannot search" + label);
            return false;
        }
        Assert(action.Action == A.SpSummon && action.Index == 7, "use the revived zero ATK Ash for Echidna" + label);
        var pair = reverse ? new[] { zohah, keurse } : new[] { keurse, zohah };
        var materials = f.ai.OnSelectCard(pair, 2, 2, HintMsg.LinkMaterial, false);
        Assert(materials.Contains(keurse) && materials.Contains(zohah), "use Keurse and revived Zohah as materials" + label);
        f.ai.CleanSelectMaterials();
        f.Move(keurse, L.Grave);
        f.Move(zohah, L.Removed);
        var echidna = f.Bot.ExtraDeck.First(c => c.Id == Echidna);
        f.Move(echidna, L.MonsterZone, 5);
        f.duel.SummoningCards.Add(echidna);
        f.ai.OnSpSummoned();
        f.duel.SummoningCards.Clear();
        // Ash already has 0 ATK, so there is no on-summon attack change.
        Assert(f.Accept(echidna, 1), "search directly with Echidna" + label);
        f.Chain(echidna, 1);
        if (revival == AshRevival.StopSearch)
        {
            f.Chain(f.Add(97268402, L.Grave, 1));
            f.Solve(2);
            typeof(ClientCard).GetProperty("Disabled").SetValue(echidna, 1);
            f.Solve(1, true);
            Assert(f.CanProject(Masquerena, L.Extra) && !f.ai.HaveSelectedCards() && !f.Bot.Hand.Any(c => c.Id == Habakiri),
                "Veiler prevents both the search and the Reptile restriction" + label);
            return true;
        }
        f.duel.SolvingChainIndex = 1;
        Assert(f.DeckPick(HintMsg.AddToHand, Nauya, Saji, Habakiri) == Habakiri,
            "Echidna finds Habakiri over another Remnant" + label);
        var haba = f.Add(Habakiri, L.Hand);
        f.Solve(1);
        Assert(!f.CanProject(Masquerena, L.Extra) && f.CanProject(King, L.Extra) && f.Accept(haba),
            "continue into Mitsurugi under the Reptile restriction" + label);
        return true;
    }

    private static void DrawnKeurse()
    {
        var f = new OgdoadicChecks();
        var nunu = f.Add(Nunu, L.Hand);
        var snake = f.Add(NightSword, L.Hand);
        var keurse = f.Add(Keurse, L.Hand);
        var ash = f.Add(14558127, L.Hand);
        var maxx = f.Add(23434538, L.Hand);
        Assert(f.Accept(nunu), "Nunu opens with Night Sword and Keurse in hand");
        f.Chain(nunu);
        f.Move(nunu, L.Grave);
        f.duel.SolvingChainIndex = 1;
        Assert(f.DeckPick(HintMsg.ToGrave, Nauya, Zohah) == Zohah, "Zohah can load the drawn Keurse");
        var zohah = f.Add(Zohah, L.Grave);
        f.Solve(1);
        Assert(f.Accept(zohah, 1) && f.Pick(HintMsg.ToGrave, snake, ash, maxx, keurse) == Keurse,
            "a live Keurse payment still justifies Zohah with Night Sword drawn");
        f.Move(keurse, L.Grave);
        f.Chain(zohah, 1);
        f.duel.SolvingChainIndex = 1;
        f.Move(zohah, L.Hand);
        f.Solve(1);
        Assert(f.Bot.Graveyard.Contains(keurse) && f.Bot.Hand.Contains(snake) && !f.ai.HaveSelectedCards(),
            "Zohah keeps the drawn Night Sword and clears its cost selection");
    }

    private static void SerpentPayment(bool offered, bool reverse, bool direct)
    {
        var f = new OgdoadicChecks();
        // After the first King was tributed both materials reached the grave.
        // Only Nunu has used its own revival.
        var nunu = f.Add(Nunu, L.Grave);
        f.Chain(nunu, 1);
        f.Solve(1);
        var snake = f.Add(NightSword, L.Grave);
        var day = f.Add(Daybreak, L.Grave);
        var nauya = f.Add(Nauya, L.MonsterZone);
        var tokens = new[] { f.Add(Token, L.MonsterZone), f.Add(Token, L.MonsterZone) };
        var liz = f.Bot.ExtraDeck.First(c => c.Id == Lizardose);
        f.Move(liz, L.MonsterZone, 5);
        string label = ", Night Sword offered " + offered + ", reversed " + reverse + ", direct " + direct;
        if (direct)
            Assert(f.Accept(liz), "accept Lizardose before the cost prompt" + label);
        else
        {
            var menu = f.Menu();
            Offer(menu, liz, 6);
            var action = f.ai.OnSelectIdleCmd(menu);
            Assert(action.Action == A.Activate && action.Index == 6, "activate Lizardose on the token climb" + label);
        }
        var costs = new List<ClientCard> { nauya, nunu };
        if (offered) costs.Add(snake);
        if (reverse) costs.Reverse();
        var payment = f.ai.OnSelectCard(costs, 1, 1, HintMsg.Remove, false).Single();
        Assert(payment == (offered ? snake : nunu), "banish Night Sword for Daybreak when offered" + label);
        f.Move(payment, L.Removed);
        var targets = new[] { liz, nauya, tokens[0], tokens[1] }.Where(c => c.Attack != payment.Attack).ToArray();
        var target = f.ai.OnSelectCard(targets, 1, 1, HintMsg.Target, false).Single();
        Assert(targets.Contains(target) && !f.ai.HaveSelectedCards(), "target a different ATK after payment" + label);
        f.Chain(liz);
        if (!offered || reverse || direct) return;

        // Nibiru removes the target before the draw. Daybreak still has the
        // banished cost, as well as Nauya which was revived by Keurse.
        f.Chain(Card(27204311, L.Hand, 1));
        f.duel.SolvingChainIndex = 2;
        f.Move(liz, L.Grave);
        f.Move(nauya, L.Removed);
        foreach (var token in tokens) f.duel.RemoveCard(L.MonsterZone, token, 0, token.Sequence);
        f.Add(27204312, L.MonsterZone);
        f.Add(27204311, L.MonsterZone, 1);
        f.Solve(2);
        f.Solve(1);
        Assert(f.Bot.Banished.Contains(snake) && !f.ai.HaveSelectedCards(),
            "interrupted Lizardose keeps the cost spent and clears target state");
        var recovery = f.Menu();
        Offer(recovery, day, 3, Daybreak * 16 + 1);
        var next = f.ai.OnSelectIdleCmd(recovery);
        Assert(next.Action == A.Activate && next.Index == 3, "start Daybreak recovery after Nibiru");
        f.Move(day, L.Removed);
        Assert(f.Pick(HintMsg.ToDeck, nauya, snake) == NightSword, "return Night Sword over the banished Nauya");
        f.Chain(day, 1);
        f.duel.SolvingChainIndex = 1;
        f.Move(snake, L.Deck);
        typeof(ClientField).GetMethod("TrackAddToDeck", Flags).Invoke(f.Bot, new object[] { NightSword });
        Assert(f.ai.OnSelectYesNo(Daybreak * 16 + 2)
            && f.DeckPick(HintMsg.ToGrave, Aron, Saji, NightSword) == NightSword,
            "send the returned Night Sword by effect for the Primal Being Token");
        f.Move(snake, L.Grave);
        typeof(ClientField).GetMethod("TrackRemoveFromDeck", Flags).Invoke(f.Bot, new object[] { NightSword });
        f.Solve(1);
        Assert(f.Accept(snake), "take the live Night Sword revival after Daybreak");
    }

    // Nauya + drawn Zohah. Both Keurse effects have been spent on the
    // Daybreak line and Zohah is the only Level 4 Bao can bring back.
    private static void SaveZohah(bool direct, bool reverse, bool restricted)
    {
        var f = new OgdoadicChecks();
        var nauya = f.Add(Nauya, L.Hand);
        var zohah = f.Add(Zohah, L.Hand);
        f.Add(14558127, L.Hand);
        f.Add(23434538, L.Hand);
        f.Add(24224830, L.Hand);
        f.Chain(nauya);
        f.Move(nauya, L.Grave);
        var keurse = f.Add(Keurse, L.Grave);
        f.Solve(1);
        f.duel.LastSummonPlayer = 0;
        f.ai.OnSummoning();
        f.Move(zohah, L.MonsterZone);
        f.Chain(keurse);
        f.Move(zohah, L.Grave);
        f.duel.SolvingChainIndex = 1;
        f.Move(keurse, L.MonsterZone);
        f.Solve(1);
        f.Chain(keurse, 1);
        f.duel.SolvingChainIndex = 1;
        f.Move(nauya, L.MonsterZone, 1);
        f.Solve(1);
        f.Chain(nauya, 1);
        var day = f.Add(Daybreak, L.Hand);
        f.Solve(1);
        f.Move(day, L.SpellZone);
        f.Chain(day);
        f.Move(keurse, L.Grave);
        f.Solve(1);
        f.Move(day, L.Grave);
        var tokens = new[] { f.Add(Token, L.MonsterZone), f.Add(Token, L.MonsterZone) };
        var liz = f.Bot.ExtraDeck.First(c => c.Id == Lizardose);
        var unicorn = f.Bot.ExtraDeck.First(c => c.Id == Unicorn);
        f.Move(f.Bot.ExtraDeck.First(c => c.Id == Spider), L.Grave);
        f.Move(liz, L.MonsterZone, 5);
        string label = ", direct " + direct + ", reversed " + reverse + ", restricted " + restricted;
        if (direct)
            Assert(f.Accept(liz), "accept Lizardose with spent Keurse" + label);
        else
        {
            var menu = f.Menu();
            menu.SpecialSummonableCards.Add(unicorn);
            Offer(menu, liz, 6);
            var action = f.ai.OnSelectIdleCmd(menu);
            Assert(action.Action == A.Activate && action.Index == 6, "use Lizardose before Unicorn" + label);
        }
        var costs = new List<ClientCard> { nauya, zohah };
        if (!restricted) costs.Add(keurse);
        if (reverse) costs.Reverse();
        var paid = f.ai.OnSelectCard(costs, 1, 1, HintMsg.Remove, false).Single();
        Assert(paid == (restricted ? zohah : keurse), "preserve Zohah if spent Keurse is offered" + label);
        if (restricted || reverse || direct) return;

        f.Move(paid, L.Removed);
        var targets = new[] { tokens[1], nauya, tokens[0], liz };
        var target = f.ai.OnSelectCard(targets, 1, 1, HintMsg.Target, false).Single();
        Assert(targets.Contains(target) && target.Attack != paid.Attack, "Lizardose targets a different ATK from Keurse");
        f.Chain(liz);
        f.duel.SolvingChainIndex = 1;
        typeof(ClientCard).GetProperty("Attack").SetValue(target, paid.Attack);
        f.Add(Nunu, L.Hand); // Observed only after the draw.
        f.Solve(1);
        var bao = f.Bot.ExtraDeck.First(c => c.Id == Bao);
        f.duel.RemoveCard(L.MonsterZone, tokens[0], 0, tokens[0].Sequence);
        f.Move(liz, L.Grave);
        f.Move(unicorn, L.MonsterZone, 5);
        f.duel.RemoveCard(L.MonsterZone, tokens[1], 0, tokens[1].Sequence);
        f.Move(unicorn, L.Grave);
        f.Move(bao, L.MonsterZone, 5);
        Assert(f.Accept(bao), "Bao can revive the preserved Zohah");
        var discard = f.ai.OnSelectCard(f.Bot.Hand.ToArray(), 1, 1, HintMsg.Discard, false).Single();
        Assert(f.Bot.Hand.Contains(discard) && !discard.IsCode(Nunu), "Bao keeps the drawn Nunu available");
        f.Move(discard, L.Grave);
        Assert(f.ai.OnSelectOption(new[] { Bao * 16 + 2, Bao * 16 + 3 }) == 1, "choose Bao revival after discarding");
        f.Chain(bao);
        f.duel.SolvingChainIndex = 1;
        f.Move(bao, L.Removed);
        Assert(f.Pick(HintMsg.SpSummon, unicorn, zohah) == Zohah, "Bao revives Zohah over Knightmare Unicorn");
        f.Move(zohah, L.MonsterZone);
        f.Solve(1);
        Assert(f.Bot.GetFaceupMonsters().Contains(nauya) && f.Bot.GetFaceupMonsters().Contains(zohah)
            && f.Bot.Graveyard.Contains(day) && f.Bot.Banished.Contains(keurse),
            "Nauya and Zohah can overlay without using the Daybreak grave effect");
    }

    // Continue the Nibiru branch after Echidna reduces Nibiru to 0 ATK.
    private static void EchidnaRecovery(int life, bool negated = false, bool reset = false,
        bool restricted = false, bool direct = false)
    {
        const int Echidna = 8602351;
        var f = new OgdoadicChecks();
        f.Bot.LifePoints = life;
        f.duel.LastSummonPlayer = 0;
        f.ai.OnSummoning();
        var nibiru = f.Add(27204311, L.MonsterZone, 1);
        typeof(ClientCard).GetProperty("Attack").SetValue(nibiru, 0);
        var link = f.Bot.ExtraDeck.First(c => c.Id == Echidna);
        f.Move(link, L.MonsterZone, 5);
        string label = " at " + life + " LP, negated " + negated + ", reset " + reset
            + ", restricted " + restricted + ", direct " + direct;
        var haba = negated ? f.Add(Habakiri, L.Hand) : null;
        Assert(f.Accept(link, 1), "search with Echidna after Nibiru" + label);
        f.Chain(link, 1);
        if (negated)
        {
            f.Chain(Card(14558127, L.Grave, 1));
            f.Solve(2);
            f.Solve(1, true);
        }
        else
        {
            f.duel.SolvingChainIndex = 1;
            Assert(f.DeckPick(HintMsg.AddToHand, Aron, Saji, Habakiri) == Habakiri,
                "find Habakiri from the zero ATK search" + label);
            haba = f.Add(Habakiri, L.Hand);
            f.Solve(1);
        }
        if (reset)
        {
            f.duel.Turn = 3;
            f.ai.OnNewTurn();
            f.ai.OnNewPhase();
        }
        Assert(f.CanProject(Masquerena, L.Extra) == (negated || reset) && f.CanProject(King, L.Extra),
            "only a resolved Echidna search restricts the Extra Deck this turn" + label);
        if (direct)
            Assert(f.Accept(haba), "accept offered Habakiri" + label);
        else
        {
            var menu = f.Menu();
            Offer(menu, haba, 4, Habakiri * 16);
            var action = f.ai.OnSelectIdleCmd(menu);
            Assert(action.Action == A.Activate && action.Index == 4, "activate Habakiri after Echidna" + label);
        }
        f.Chain(haba);
        f.duel.SolvingChainIndex = 1;
        Assert(f.DeckPick(HintMsg.SpSummon, Kusanagi, Aramasa, Saji) == Saji, "recruit Saji" + label);
        var saji = f.Add(Saji, L.MonsterZone);
        var costs = restricted ? new[] { saji } : direct ? new[] { link, saji } : new[] { saji, link };
        bool keepSaji = !negated && !reset && !restricted && life > 800;
        var tribute = f.ai.OnSelectCard(costs, 1, 1, HintMsg.Release, false).Single();
        Assert(tribute == (keepSaji ? link : saji), "release spent Echidna only for a live Prayers pair" + label);
        f.Move(tribute, L.Grave);
        f.Solve(1);
        if (!keepSaji || direct) return;

        Assert(f.Accept(saji), "Saji searches while remaining on the field");
        f.Chain(saji);
        f.duel.SolvingChainIndex = 1;
        Assert(f.DeckPick(HintMsg.AddToHand, Ritual, Purification, Prayers) == Prayers, "Saji finds Prayers after Nibiru");
        var prayer = f.Add(Prayers, L.Hand);
        f.Solve(1);
        var recovery = f.Menu();
        Offer(recovery, prayer, 3);
        var next = f.ai.OnSelectIdleCmd(recovery);
        Assert(next.Action == A.Activate && next.Index == 3 && f.ai.OnSelectYesNo(Prayers * 16 + 1),
            "activate both modes of Prayers for the second Level 4");
        Assert(f.Pick(HintMsg.Release, saji, haba) == Habakiri, "tribute revealed Habakiri and retain Saji");
        f.Move(haba, L.Grave);
        f.Move(prayer, L.SpellZone);
        f.Chain(prayer);
        f.duel.SolvingChainIndex = 1;
        Assert(f.ai.OnSelectYesNo(Prayers * 16 + 2)
            && f.DeckPick(HintMsg.AddToHand, Murakumo, Futsu, Aramasa) == Aramasa, "find Aramasa for King");
        var aramasa = f.Add(Aramasa, L.Hand);
        Assert(f.ai.OnSelectYesNo(Prayers * 16 + 3), "take survivable Prayers damage");
        f.Bot.LifePoints -= 800;
        Assert(f.ai.OnSelectYesNo(Prayers * 16 + 4) && f.Pick(HintMsg.SpSummon, aramasa) == Aramasa,
            "summon the searched Aramasa after damage");
        f.Move(aramasa, L.MonsterZone, 1);
        f.Solve(1);
        Assert(f.Bot.GetFaceupMonsters().Contains(saji) && f.Bot.GetFaceupMonsters().Contains(aramasa)
            && f.CanProject(King, L.Extra) && !f.CanProject(Masquerena, L.Extra),
            "Saji and Aramasa survive for the Reptile rank four after Echidna leaves");
    }

    private static void BattleOrder()
    {
        var f = new OgdoadicChecks();
        f.duel.Turn = 3;
        f.ai.OnNewTurn();
        var strong = f.Add(Murakumo, L.MonsterZone);
        var small = f.Add(Saji, L.MonsterZone);
        strong.ActionIndex[1] = 4;
        small.ActionIndex[1] = 8;
        strong.CanDirectAttack = small.CanDirectAttack = true;
        f.duel.Phase = DuelPhase.BattleStep;
        f.ai.OnNewPhase();
        f.duel.Fields[1].LifePoints = 900;
        var battle = new BattlePhase { CanMainPhaseTwo = true };
        battle.AttackableCards.Add(small);
        battle.AttackableCards.Add(strong);
        var action = f.ai.OnSelectBattleCmd(battle);
        Assert(action.Action == BattlePhaseAction.BattleAction.Attack && action.Index == 4,
            "take direct lethal with the strongest legal attacker");

        f = new OgdoadicChecks();
        f.duel.Turn = 3;
        f.ai.OnNewTurn();
        strong = f.Add(Murakumo, L.MonsterZone);
        small = f.Add(Kusanagi, L.Grave);
        f.Chain(Card(Prayers, L.SpellZone));
        f.duel.SolvingChainIndex = 1;
        f.Move(small, L.MonsterZone, 1);
        f.Solve(1);
        strong.ActionIndex[1] = 4;
        small.ActionIndex[1] = 8;
        f.duel.Phase = DuelPhase.BattleStep;
        f.ai.OnNewPhase();
        f.duel.Fields[1].LifePoints = 3200;
        var blocker = f.Add(Saji, L.MonsterZone, 1);
        battle = new BattlePhase { CanMainPhaseTwo = true };
        battle.AttackableCards.Add(strong);
        battle.AttackableCards.Add(small);
        action = f.ai.OnSelectBattleCmd(battle);
        Assert(action.Action == BattlePhaseAction.BattleAction.Attack && action.Index == 8,
            "use the Prayers revival to clear a blocker and preserve Murakumo for direct damage");
        f.Bot.BattlingMonster = small;
        typeof(ClientCard).GetProperty("Attack").SetValue(blocker, 3000);
        Assert(!f.ai.OnSelectBattleReplay(), "decline a losing replay after the defender changes");
        f.duel.RemoveCard(L.MonsterZone, blocker, 1, blocker.Sequence);
        Assert(!f.ai.OnSelectBattleReplay(), "a Prayers revival cannot replay directly after the last blocker leaves");
    }

    private static void DamageTarget(int life, bool magician, bool limited, bool unsafeOnly, bool prayer)
    {
        var f = new OgdoadicChecks();
        f.duel.Turn = 3;
        f.ai.OnNewTurn();
        var boss = f.Add(Murakumo, prayer ? L.Grave : L.MonsterZone);
        if (prayer)
        {
            f.Chain(Card(Prayers, L.SpellZone));
            f.duel.SolvingChainIndex = 1;
            f.Move(boss, L.MonsterZone);
            f.Solve(1);
        }
        var dark = f.Add(46986414, L.MonsterZone, 1);
        var blue = f.Add(89631139, L.MonsterZone, 1);
        if (unsafeOnly)
            typeof(ClientCard).GetProperty("Attack").SetValue(blue, 4000);
        f.duel.Phase = DuelPhase.BattleStep;
        f.ai.OnNewPhase();
        f.duel.Fields[1].LifePoints = life;
        boss.ActionIndex[1] = 4;
        var battle = new BattlePhase { CanMainPhaseTwo = true };
        battle.AttackableCards.Add(boss);
        var action = f.ai.OnSelectBattleCmd(battle);
        Assert(action.Action == BattlePhaseAction.BattleAction.Attack && action.Index == 4,
            "Murakumo can attack a face-up defender at " + life + " LP");
        var offered = limited ? new[] { blue } : new[] { blue, dark };
        var chosen = f.ai.OnSelectCard(offered, 1, 1, HintMsg.AttackTarget, true);
        if (unsafeOnly)
            Assert(chosen.Count == 0, "cancel after losing the lethal target when the only legal defender wins");
        else if (limited)
            Assert(chosen.Single() == blue, "recheck the server's actual defenders when Dark Magician is absent");
        else
            Assert(chosen.Single() == (magician ? dark : blue), "choose " + (magician ? "Dark Magician for lethal" :
                "Blue-Eyes for the larger trade") + " at " + life + " LP");
        if (prayer)
            Assert(!f.ai.Executor.OnSelectBattleDirectAttack(boss, true),
                "a Prayers revival can deal lethal through a monster but cannot attack directly");
    }

    private static void RecheckDamage()
    {
        var f = new OgdoadicChecks();
        f.duel.Turn = 3;
        f.ai.OnNewTurn();
        var boss = f.Add(Murakumo, L.MonsterZone);
        var blue = f.Add(89631139, L.MonsterZone, 1);
        var dark = f.Add(46986414, L.MonsterZone, 1);
        var smaller = f.Add(Saji, L.MonsterZone, 1);
        f.duel.Phase = DuelPhase.BattleStep;
        f.ai.OnNewPhase();
        f.duel.Fields[1].LifePoints = 600;
        var battle = new BattlePhase { CanMainPhaseTwo = true };
        battle.AttackableCards.Add(boss);
        Assert(f.ai.OnSelectBattleCmd(battle).Action == BattlePhaseAction.BattleAction.Attack,
            "choose a live natural lethal with multiple defenders");
        var chosen = f.ai.OnSelectCard(new[] { blue, dark }, 1, 1, HintMsg.AttackTarget, true);
        Assert(chosen.Single() == dark && !chosen.Contains(smaller),
            "preserve lethal when only Blue-Eyes and Dark Magician are offered");
    }

    private static OgdoadicChecks LoneNauya()
    {
        var f = new OgdoadicChecks();
        var card = f.Add(Nauya, L.Hand);
        card.ActionIndex[0] = 7;
        var menu = f.Menu();
        menu.SummonableCards.Add(card);
        Offer(menu, card, 2, Nauya * 16);
        return f;
    }

    private static void ExpiredTree(bool cancelled)
    {
        var f = LoneNauya();
        var model = typeof(OgdoadicExecutor);
        var cap = (int)model.GetField("BudgetMs", Flags).GetRawConstantValue();
        var state = model.GetMethod("Capture", Flags).Invoke(f.ai.Executor, new object[] { f.duel.MainPhase });
        var search = model.GetMethod("Search", Flags);
        var expired = Stopwatch.StartNew();
        if (!cancelled)
            Thread.Sleep(cap + 1);
        object outcome = search.Invoke(null, new object[] { state, expired, new CancellationToken(cancelled) });
        Assert(!f.ai.HaveSelectedCards() && f.Bot.Hand.Single().Id == Nauya,
            "search cutoffs leave live state untouched");
        // Feed the real cutoff result back to its original menu. A second search here
        // would hide a no-action decision accepted just inside the scheduling reserve.
        model.GetField("_menu", Flags).SetValue(f.ai.Executor, f.duel.MainPhase);
        model.GetField("_decision", Flags).SetValue(f.ai.Executor, outcome);
        var action = f.ai.OnSelectIdleCmd(f.duel.MainPhase);
        Assert(action.Action == A.Summon && action.Index == 7, cancelled
            ? "a cancelled tree cannot veto the offered Nauya summon"
            : "an expired tree cannot veto the offered Nauya summon");
        Assert(outcome == null, "an interrupted tree without a settled action releases tactical fallback");
    }

    private static void BlockedNauya(bool cancel, bool closeToCutoff)
    {
        var f = LoneNauya();
        var model = typeof(OgdoadicExecutor);
        var gate = (SemaphoreSlim)model.GetField("SearchSlots", Flags).GetValue(null);
        var request = model.GetField("_request", Flags);
        int cap = (int)model.GetField("BudgetMs", Flags).GetRawConstantValue();
        int held = 0;
        Exception error = null;
        MainPhaseAction action = null;
        var worker = new Thread(() =>
        {
            try { action = f.ai.OnSelectIdleCmd(f.duel.MainPhase); }
            catch (Exception ex) { error = ex; }
        });
        worker.IsBackground = true;
        try
        {
            while (gate.Wait(0)) held++;
            worker.Start();
            Assert(SpinWait.SpinUntil(() => request.GetValue(f.ai.Executor) != null, cap + 300),
                "the live idle dispatcher entered the search queue");
            if (cancel)
            {
                var active = (CancellationTokenSource)request.GetValue(f.ai.Executor);
                active.Cancel();
            }
            if (closeToCutoff)
            {
                Thread.Sleep(Math.Max(0, cap - 17));
                gate.Release();
                held--;
            }
            Assert(worker.Join(cap + 500) && error == null && request.GetValue(f.ai.Executor) == null,
                "the blocked dispatcher returns and retires its search");
            string reason = cancel ? "cancellation" : closeToCutoff ? "a late slot" : "queue timeout";
            Assert(action != null && action.Action == A.Summon && action.Index == 7,
                "lone Nauya still takes its offered Normal Summon after " + reason);
            Assert(!f.ai.HaveSelectedCards() && f.Bot.Hand.Single().Id == Nauya,
                "fallback leaves no invented cards or stale selections");
        }
        finally
        {
            if (held > 0) gate.Release(held);
        }
    }

    private static void PaidPrayers(int life)
    {
        var f = new OgdoadicChecks();
        f.Bot.LifePoints = life;
        var saji = f.Add(Saji, L.MonsterZone);
        var aron = f.Add(Aron, L.Hand);
        var prayer = f.Add(Prayers, L.Hand);
        Assert(f.Accept(prayer) && f.ai.OnSelectYesNo(Prayers * 16 + 1),
            "activate both Prayers modes at " + life + " LP");
        Assert(f.Pick(HintMsg.Release, saji, aron) == Aron, "Prayers tributes the spare Reptile");
        f.Move(aron, L.Grave);
        f.Chain(prayer);
        f.duel.SolvingChainIndex = 1;
        Assert(f.ai.OnSelectYesNo(Prayers * 16 + 2), "search before the optional Prayers damage");
        Assert(f.DeckPick(HintMsg.AddToHand, Habakiri, Aramasa) == Aramasa,
            "Prayers obtains a legal summon before the damage prompt");
        var aramasa = f.Add(Aramasa, L.Hand);
        Assert(f.ai.OnSelectYesNo(Prayers * 16 + 3), "take the survivable 800 damage at " + life + " LP");
        f.Bot.LifePoints -= 800;
        Assert(f.ai.OnSelectYesNo(Prayers * 16 + 4),
            "Prayers has already dealt damage at " + f.Bot.LifePoints + " LP");
        Assert(f.Pick(HintMsg.SpSummon, aramasa) == Aramasa,
            "accept the offered Aramasa after paying exactly once");
        f.Move(aramasa, L.MonsterZone, 1);
        f.Solve(1);
        Assert(!f.ai.Executor.OnSelectBattleDirectAttack(aramasa, true),
            "the resolved Prayers summon retains its direct-attack restriction");
    }

    private static void PrayersAccess(int floodgate, bool proper)
    {
        var f = new OgdoadicChecks();
        f.duel.Player = 1;
        f.Bot.LifePoints = 801;
        f.Add(Nauya, L.MonsterZone, 1);
        var boss = f.Add(Murakumo, L.Grave);
        if (proper)
            typeof(ClientCard).GetProperty("ProcCompleted").SetValue(boss, 1);
        if (floodgate != 0)
        {
            int zone = floodgate == 47355498 ? 5 : 0;
            f.duel.Fields[1].SpellZone[zone] = Card(floodgate, L.SpellZone, 1);
        }
        var prayer = Card(Prayers, L.SpellZone);
        bool live = proper && floodgate == 0;
        Assert(f.Accept(prayer) == live, "revival needs a properly summoned ritual and an accessible graveyard");
        if (live)
        {
            f.Chain(prayer);
            f.duel.SolvingChainIndex = 1;
            Assert(!f.ai.OnSelectYesNo(Prayers * 16 + 2), "skip the search for an exclusive revival");
            f.Bot.LifePoints -= 800;
            Assert(f.ai.OnSelectYesNo(Prayers * 16 + 4), "revive the proper ritual at one remaining LP");
            Assert(f.Pick(HintMsg.SpSummon, boss) == Murakumo, "revive the offered Murakumo");
            return;
        }
        // A newly resolved lock after a tribute and search can strand the only
        // summonable card in the graveyard while the damage prompt remains legal.
        f.Chain(prayer);
        f.duel.SolvingChainIndex = 1;
        Assert(!f.ai.OnSelectYesNo(Prayers * 16 + 3), "do not pay for an inaccessible revival");
        f.Add(Aramasa, L.Hand);
        Assert(f.ai.OnSelectYesNo(Prayers * 16 + 3), "a legal hand summon bypasses a graveyard restriction");
    }

    private static void OptionalWipe(int life, bool prayer)
    {
        var f = new OgdoadicChecks();
        f.duel.Turn = 3;
        f.ai.OnNewTurn();
        f.duel.Fields[1].LifePoints = life;
        f.Menu().CanBattlePhase = true;
        f.Add(46986414, L.MonsterZone, 1);
        var boss = f.Add(Murakumo, prayer ? L.Grave : L.MonsterZone);
        if (prayer)
        {
            typeof(ClientCard).GetProperty("ProcCompleted").SetValue(boss, 1);
            f.Chain(Card(Prayers, L.SpellZone));
            f.duel.SolvingChainIndex = 1;
            f.Move(boss, L.MonsterZone);
            f.Solve(1);
        }
        bool clear = !prayer || life > 700;
        Assert(f.Accept(boss) == clear, clear
            ? "keep Murakumo's optional wipe when it does not remove a unique lethal target"
            : "keep the only lethal target when Prayers prevents direct damage");
    }

    private static void NegatedReveal()
    {
        var f = new OgdoadicChecks();
        var first = f.Add(Habakiri, L.Hand);
        var other = f.Add(Habakiri, L.Hand);
        var menu = f.Menu();
        Offer(menu, first, 3, Habakiri * 16);
        var action = f.ai.OnSelectIdleCmd(menu);
        Assert(action.Action == A.Activate && action.Index == 3, "take a legal Habakiri reveal");
        f.Chain(first);
        f.Chain(f.Add(14558127, L.Grave, 1));
        f.Solve(2);
        f.Solve(1, true);
        Assert(!f.Accept(other) && !f.ai.HaveSelectedCards(), "another copy cannot retry a negated once-per-duel reveal");
        f.duel.Turn = 3;
        f.ai.OnNewTurn();
        Assert(!f.Accept(other), "the negated reveal remains spent across turns");
        f.duel.Turn = 1;
        f.ai.OnNewTurn();
        Assert(f.Accept(other), "a new duel makes the reveal available again");
    }

    private static void NunuRestriction()
    {
        var f = new OgdoadicChecks();
        var nunu = f.Add(Nunu, L.Grave);
        var nauya = f.Add(Nauya, L.MonsterZone);
        f.Chain(nunu, 1);
        f.duel.SolvingChainIndex = 1;
        f.Move(nunu, L.MonsterZone, 1);
        f.Solve(1);
        Assert(f.CanProject(King, L.Extra) && !f.CanProject(Masquerena, L.Extra),
            "Nunu's self-revival permits King but blocks a non-Reptile Link");
        f.duel.RemoveCard(L.MonsterZone, nunu, 0, nunu.Sequence);
        f.duel.RemoveCard(L.MonsterZone, nauya, 0, nauya.Sequence);
        nunu.Location = nauya.Location = L.Overlay;
        f.ai.OnMove(nunu, 0, (int)L.MonsterZone, 0, (int)L.Overlay);
        f.ai.OnMove(nauya, 0, (int)L.MonsterZone, 0, (int)L.Overlay);
        var king = f.Add(King, L.MonsterZone);
        king.RawOverlays.Add(Nunu);
        king.RawOverlays.Add(Nauya);
        f.Bot.ExtraDeck.Remove(f.Bot.ExtraDeck.First(c => c.Id == King));
        Assert(f.CanProject(Masquerena, L.Extra), "Nunu beneath King no longer restricts the next Link Summon");
        f = new OgdoadicChecks();
        nunu = f.Add(Nunu, L.Grave);
        f.Chain(nunu, 1);
        f.Solve(1, true);
        Assert(f.CanProject(Masquerena, L.Extra), "negated Nunu does not impose a field restriction");
    }

    private static void OccupiedZones()
    {
        var f = new OgdoadicChecks();
        f.Add(Keurse, L.Grave);
        f.Add(Nauya, L.Grave);
        foreach (int id in new[] { Nunu, Zohah, NightSword, Aramasa, Saji })
            f.Add(id, L.MonsterZone);
        Assert(!f.CanProject(Nauya, L.Grave) && f.CanProject(Keurse, L.Grave, true),
            "Keurse can release a main-zone body where a free revival would overflow");
        f.Add(42009836, L.MonsterZone, 1);
        Assert(!f.CanProject(Keurse, L.Grave, true), "making room cannot bypass Fossil Dyna");
        f = new OgdoadicChecks();
        var valley = f.Add(47355498, L.Hand, 1);
        f.duel.RemoveCard(L.Hand, valley, 1, valley.Sequence);
        f.duel.AddCard(L.SpellZone, valley, 1, 5, valley.Position, valley.Id);
        Assert(!f.CanProject(Keurse, L.Grave, true), "Necrovalley prevents a projected graveyard revival");
        f = new OgdoadicChecks();
        f.Add(94977269, L.MonsterZone, 1);
        Assert(f.CanProject(Nunu, L.Grave), "Winda allows the first revival");
        var nunu = f.Add(Nunu, L.MonsterZone);
        f.duel.SummoningCards.Add(nunu);
        f.ai.OnSpSummoned();
        f.duel.SummoningCards.Clear();
        Assert(!f.CanProject(Keurse, L.Grave, true), "Keurse cannot bypass Winda by releasing the first summon");
    }

    private static void RitualAndKeurse()
    {
        var f = new OgdoadicChecks();
        var ritual = f.Add(Ritual, L.Hand);
        var keurse = f.Add(Keurse, L.Hand);
        var menu = f.Menu();
        Offer(menu, ritual, 3);
        var action = f.ai.OnSelectIdleCmd(menu);
        Assert(action.Action == A.Activate && action.Index == 3, "the held Keurse enables Ritual from deck");
        f.Move(ritual, L.SpellZone);
        f.Chain(ritual);
        f.duel.SolvingChainIndex = 1;
        Assert(f.DeckPick(HintMsg.SpSummon, Habakiri, Futsu, Murakumo) == Murakumo,
            "Ritual chooses Murakumo to recover after tribute");
        Assert(f.Pick(HintMsg.Release, keurse) == Keurse, "use the Level 8 Keurse as the single material");
        f.Move(keurse, L.Grave);
        var murakumo = f.Add(Murakumo, L.MonsterZone);
        typeof(ClientCard).GetProperty("ProcCompleted").SetValue(murakumo, 1);
        f.Solve(1);
        f.Move(ritual, L.Grave);
        menu = f.Menu();
        Offer(menu, keurse, 6, Keurse * 16);
        action = f.ai.OnSelectIdleCmd(menu);
        Assert(action.Action == A.Activate && action.Index == 6,
            "Keurse can release the properly summoned ritual even without a Nauya revival target");
        Assert(f.Pick(HintMsg.Release, murakumo) == Murakumo, "release Murakumo to trigger its recovery");
        f.Move(murakumo, L.Grave);
        f.Chain(keurse);
        f.duel.SolvingChainIndex = 1;
        f.Move(keurse, L.MonsterZone);
        f.Solve(1);
        Assert(f.Accept(murakumo, 2), "take the tributed Murakumo trigger");
        f.Chain(murakumo, 2);
        f.duel.SolvingChainIndex = 1;
        Assert(f.DeckPick(HintMsg.AddToHand, Ritual, Prayers, Purification) == Prayers,
            "recover Prayers for follow-up");
        Assert(f.ai.OnSelectYesNo(Murakumo * 16 + 4), "return the properly summoned Murakumo");
        f.Solve(1);
    }

    private static void KnightWipe(int effect, bool allies, bool enemy)
    {
        var f = new OgdoadicChecks();
        f.duel.Turn = 2;
        f.duel.Player = 1;
        f.ai.OnNewTurn();
        f.ai.OnNewPhase();
        var sp = f.Add(Knight, L.MonsterZone);
        var first = f.Add(Murakumo, L.MonsterZone);
        var second = sp;
        if (allies)
        {
            f.Add(Aron, L.MonsterZone);
            second = f.Add(Futsu, L.MonsterZone);
        }
        var threat = effect == Murakumo ? f.Add(Murakumo, L.MonsterZone, 1) : Card(effect, L.SpellZone, 1);
        if (enemy && effect != Murakumo)
            f.Add(46986414, L.MonsterZone, 1);
        f.Chain(threat);
        string label = " against " + effect + ", extra allies " + allies + ", opposing body " + enemy;
        Assert(f.Accept(sp, 1), "S:P responds to untargeted removal" + label);
        // The script asks for one friendly target, then any other eligible
        // face-up monster. The second offer can include friendly cards only.
        var mine = f.Bot.GetFaceupMonsters().ToList();
        var selected = f.ai.OnSelectCard(mine, 1, 1, HintMsg.Remove, false).Single();
        Assert(selected == first, "S:P saves Murakumo first" + label);
        var remaining = f.duel.Fields[1].GetFaceupMonsters().Concat(mine.Where(c => c != selected)).ToArray();
        var next = f.ai.OnSelectCard(remaining, 1, 1, HintMsg.Remove, false).Single();
        Assert(next == second && next != selected, "S:P saves a distinct second ally" + label);
    }

    private static void KnightHold(bool token, bool wipe)
    {
        var f = new OgdoadicChecks();
        f.duel.Player = 1;
        f.duel.Turn = 2;
        f.ai.OnNewTurn();
        f.ai.OnNewPhase();
        var sp = f.Add(Knight, L.MonsterZone);
        if (token)
            f.Add(Token, L.MonsterZone);
        else if (wipe)
            f.Add(46986414, L.MonsterZone, 1);
        else
            f.Add(Murakumo, L.MonsterZone);
        f.Chain(Card(wipe ? 53129443 : 55144522, L.SpellZone, 1));
        Assert(!f.Accept(sp, 1) && !f.ai.HaveSelectedCards(), "S:P avoids a wasted temporary pair, token " +
            token + ", wipe " + wipe);
    }

    private static void KnightCombat(int life)
    {
        var f = new OgdoadicChecks();
        f.duel.Turn = 3;
        f.ai.OnNewTurn();
        f.ai.OnNewPhase();
        f.duel.Fields[1].LifePoints = life;
        f.Menu().CanBattlePhase = true;
        var boss = f.Add(Murakumo, L.MonsterZone);
        var sp = f.Add(Knight, L.MonsterZone);
        var target = f.Add(28279543, L.MonsterZone, 1);
        f.duel.LastSummonedCards.Add(sp);
        bool remove = life > boss.Attack - target.Attack;
        Assert(f.Accept(sp) == remove, "S:P on-Link effect respects Murakumo's damage threshold at " + life);
        if (remove)
            Assert(f.Pick(HintMsg.Remove, sp, target) == target.Id, "S:P removes the offered defender above lethal range");
    }

    private static void KnightLock(bool negated, int life)
    {
        var f = new OgdoadicChecks();
        f.duel.Turn = 3;
        f.ai.OnNewTurn();
        f.ai.OnNewPhase();
        f.duel.Fields[1].LifePoints = life;
        f.Menu().CanBattlePhase = true;
        var sp = f.Add(Knight, L.MonsterZone);
        f.Add(46986414, L.MonsterZone, 1);
        f.Chain(sp);
        f.Solve(1, negated);
        var boss = f.Add(Murakumo, L.MonsterZone);
        f.duel.LastSummonedCards.Add(boss);
        string label = " after S:P, negated " + negated + ", " + life + " LP";
        Assert(f.ai.Executor.OnSelectBattleDirectAttack(boss, true) == negated,
            "only resolved S:P prevents direct attacks" + label);
        Assert(f.Accept(boss) == (negated || life > 700), "Murakumo preserves a lethal battle target" + label);
    }

    private static void JointResponse(int count)
    {
        var f = new OgdoadicChecks();
        f.duel.Turn = 2;
        f.duel.Player = 1;
        f.ai.OnNewTurn();
        f.ai.OnNewPhase();
        for (int i = 0; i < count; ++i)
            f.duel.Fields[1].Hand.Add(Card(0, L.Hand, 1));
        var sp = f.Add(Knight, L.MonsterZone);
        var boss = f.Add(Murakumo, L.MonsterZone);
        var other = f.Add(Futsu, L.MonsterZone);
        f.Add(Saji, L.MonsterZone);
        var prayers = f.Bot.SpellZone[0] = f.Add(Prayers, L.SpellZone);
        prayers.Position = (int)CardPosition.FaceDownDefence;
        f.Chain(Card(12580477, L.SpellZone, 1));
        var choice = f.ai.OnSelectChain(new[] { boss, prayers, sp },
            new[] { Murakumo * 16 + 1, Prayers * 16, Knight * 16 + 1 }, new[] { false, false, false });
        Assert(choice == (count == 0 ? 0 : 2), "select the best wipe response with opposing hand count " + count);
        if (count > 0)
        {
            f.Chain(sp, 1);
            Assert(f.Pick(HintMsg.Remove, sp, other, boss) == Murakumo, "combined wipe offer saves Murakumo");
            Assert(f.Pick(HintMsg.Remove, sp, other) == Futsu, "combined wipe offer saves Futsu second");
        }
    }

    private static void ChainedWipe(int effect)
    {
        var f = new OgdoadicChecks();
        f.duel.Turn = 2;
        f.duel.Player = 1;
        f.ai.OnNewTurn();
        f.ai.OnNewPhase();
        var futsu = f.Add(Futsu, L.MonsterZone);
        var saji = f.Add(Saji, L.MonsterZone);
        var sp = f.Add(Knight, L.MonsterZone);
        f.Chain(Card(effect, L.SpellZone, 1));
        Assert(f.Accept(sp, 1), "S:P answers wipe " + effect + " with two allies");
        f.Chain(sp, 1);
        Assert(f.Pick(HintMsg.Remove, sp, saji, futsu) == Futsu, "S:P at chain link two saves Futsu against " + effect);
        Assert(f.Pick(HintMsg.Remove, sp, saji) == Saji, "the second S:P prompt saves Saji against " + effect);
    }

    private static void InterveningReply()
    {
        var f = new OgdoadicChecks();
        f.duel.Player = 1;
        f.duel.Turn = 2;
        f.ai.OnNewTurn();
        f.ai.OnNewPhase();
        f.Add(Futsu, L.MonsterZone);
        var sp = f.Add(Knight, L.MonsterZone);
        f.Chain(Card(12580477, L.SpellZone, 1));
        f.Chain(Card(67723438, L.SpellZone, 1));
        Assert(!f.Accept(sp, 1) && !f.ai.HaveSelectedCards(),
            "a response to Emergency Teleport does not reuse an earlier Raigeki selector");
    }

    private static void PurificationPriority(bool set, int handCount)
    {
        var f = new OgdoadicChecks();
        f.duel.Turn = 2;
        f.duel.Player = 1;
        f.ai.OnNewTurn();
        f.ai.OnNewPhase();
        for (int i = 0; i < handCount; ++i)
            f.duel.Fields[1].Hand.Add(Card(0, L.Hand, 1));
        var sp = f.Add(Knight, L.MonsterZone);
        var boss = f.Add(Murakumo, L.MonsterZone);
        var king = f.Add(King, L.MonsterZone);
        var futsu = f.Add(Futsu, L.Grave);
        typeof(ClientCard).GetProperty("ProcCompleted").SetValue(futsu, 1);
        var trap = f.Add(Purification, set ? L.SpellZone : L.Grave);
        if (set)
        {
            f.Bot.SpellZone[0] = trap;
            trap.Position = (int)CardPosition.FaceDownDefence;
        }
        f.Chain(Card(12580477, L.SpellZone, 1));
        var choice = f.ai.OnSelectChain(new[] { trap, boss, sp },
            new[] { set ? 0 : Purification * 16 + 1, Murakumo * 16 + 1, Knight * 16 + 1 }, new[] { false, false, false });
        string label = " with Purification set " + set + " and opposing hand count " + handCount;
        Assert(choice == (set ? 0 : handCount == 0 ? 1 : 2),
            "prefer an actual negate or S:P over an exposed grave revival" + label);
        if (choice == 0)
            Assert(f.Pick(0, boss) == Murakumo, "only the Level 8 ritual can pay the set trap cost" + label);
        if (choice == 2)
        {
            f.Chain(sp, 1);
            Assert(f.Pick(HintMsg.Remove, king, sp, boss) == Murakumo, "S:P saves Murakumo before Raigeki");
            Assert(f.Pick(HintMsg.Remove, king, sp) == Knight, "S:P keeps its body over a spent King");
        }
    }

    private static void PurificationFallback(bool wipe)
    {
        var f = new OgdoadicChecks();
        f.duel.Turn = 2;
        f.duel.Player = 1;
        f.ai.OnNewTurn();
        f.ai.OnNewPhase();
        var king = f.Add(King, L.MonsterZone);
        var futsu = f.Add(Futsu, L.Grave);
        typeof(ClientCard).GetProperty("ProcCompleted").SetValue(futsu, 1);
        var trap = f.Add(Purification, L.Grave);
        trap.Sequence = 1;
        f.Chain(Card(wipe ? 12580477 : 67723438, L.SpellZone, 1));
        int choice;
        if (wipe)
            choice = f.ai.OnSelectChain(new[] { trap }, new[] { Purification * 16 + 1 }, new[] { false });
        else
        {
            var boss = f.Add(Murakumo, L.MonsterZone);
            choice = f.ai.OnSelectChain(new[] { trap, boss },
                new[] { Purification * 16 + 1, Murakumo * 16 + 1 }, new[] { false, false });
        }
        Assert(choice == 0, "grave Purification remains available without a competing wipe response, wipe " + wipe);
        f.Chain(trap, 1);
        f.Move(trap, L.Removed);
        Assert(f.Pick(HintMsg.SpSummon, futsu) == Futsu, "grave Purification pays before targeting Futsu, wipe " + wipe);
        f.duel.SolvingChainIndex = 2;
        f.Move(futsu, L.MonsterZone, 2);
        Assert(f.Pick(HintMsg.Release, king) == King, "release the spare King after Futsu returns, wipe " + wipe);
    }

    private static void PurificationChained()
    {
        var f = new OgdoadicChecks();
        f.duel.Turn = 2;
        f.duel.Player = 1;
        f.ai.OnNewTurn();
        f.ai.OnNewPhase();
        f.duel.Fields[1].Hand.Add(Card(0, L.Hand, 1));
        var sp = f.Add(Knight, L.MonsterZone);
        var boss = f.Add(Murakumo, L.MonsterZone);
        var king = f.Add(King, L.MonsterZone);
        var futsu = f.Add(Futsu, L.Grave);
        typeof(ClientCard).GetProperty("ProcCompleted").SetValue(futsu, 1);
        var trap = f.Add(Purification, L.Grave);
        trap.Sequence = 1;
        f.Chain(Card(12580477, L.SpellZone, 1));
        Assert(f.Accept(sp, 1), "S:P can cover the wipe");
        f.Chain(sp, 1);
        var first = f.ai.OnSelectCard(new[] { sp, king, boss }, 1, 1, HintMsg.Remove, false).Single();
        var second = f.ai.OnSelectCard(new[] { sp, king }, 1, 1, HintMsg.Remove, false).Single();
        Assert(first == boss && second == sp, "S:P marks Murakumo and itself");
        f.duel.ChainTargets.Add(first);
        f.duel.ChainTargets.Add(second);
        var choice = f.ai.OnSelectChain(new[] { trap }, new[] { Purification * 16 + 1 }, new[] { false });
        Assert(choice == -1, "hold grave Purification while Raigeki is pending beneath S:P");

        // Isolate chain cleanup on the same board without inferring resolution.
        f.End();
        f.duel.ChainTargets.Clear();
        Assert(f.Accept(trap, 1), "grave Purification is available again after chain cleanup");
    }

    private static void KnightOverlap(bool linked, bool alternative, bool negated)
    {
        var f = new OgdoadicChecks();
        f.duel.Turn = 2;
        f.duel.Player = 1;
        f.ai.OnNewTurn();
        f.ai.OnNewPhase();
        var sp = f.Add(Knight, L.MonsterZone);
        var boss = f.Add(7894706, L.MonsterZone, 1);
        var other = f.Add(15291624, L.MonsterZone, 1);
        f.Chain(sp);
        f.duel.CurrentChainInfo[0].Targets.Add(boss);
        if (negated) f.duel.NegatedChainIndexList.Add(1);
        f.Chain(boss);
        f.duel.ChainTargets.Add(sp);
        Assert(f.Accept(sp, 1), "Respond to the opposing monster targeting S:P");
        if (linked) f.Chain(sp, 1);
        Assert(f.Pick(HintMsg.Remove, sp) == Knight, "Protect S:P first");
        var offers = alternative ? new[] { boss, other } : new[] { boss };
        Assert(f.Pick(HintMsg.Remove, offers) == (alternative && !negated ? other.Id : boss.Id),
            "Preserve the unresolved permanent banish when a second enemy is legal");
        f.End();
    }

    private static void MasquerenaTiming(bool purification, bool reverse)
    {
        var f = new OgdoadicChecks();
        f.duel.Player = 1;
        f.duel.Turn = 2;
        f.ai.OnNewTurn();
        f.ai.OnNewPhase();
        var ip = f.Bot.ExtraDeck.First(c => c.Id == Masquerena);
        f.Move(ip, L.MonsterZone, 5);
        var futsu = f.Add(Futsu, L.MonsterZone);
        // Cyber Emergency has no later grave search. Released alone
        // does not justify spending the partner either.
        var spell = f.duel.Fields[1].SpellZone[0] = Card(purification ? 60600126 : 38776201, L.SpellZone, 1);
        string label = ", Purification " + purification + ", reversed " + reverse;
        if (purification)
        {
            var boss = f.Add(Murakumo, L.MonsterZone);
            var trap = f.Bot.SpellZone[0] = f.Add(Purification, L.SpellZone);
            trap.Position = (int)CardPosition.FaceDownDefence;
            f.Add(0, L.Hand, 1);
            f.Chain(spell);
            var offers = reverse ? new[] { ip, boss, trap } : new[] { trap, boss, ip };
            int choice = f.ai.OnSelectChain(offers,
                offers.Select(c => c == trap ? 0 : c.Id * 16 + (c == boss ? 1 : 0)).ToArray(), new bool[3]);
            Assert(choice == Array.IndexOf(offers, trap), "negate Cyber Emergency with the set trap" + label);
            trap.Position = (int)CardPosition.FaceUpAttack;
            Assert(f.Pick(0, reverse ? new[] { boss, futsu } : new[] { futsu, boss }) == Murakumo,
                "tribute Murakumo for Purification" + label);
            f.Chain(trap);
            f.Move(boss, L.Grave);
            Assert(f.ai.OnSelectChain(new[] { ip }, new[] { Masquerena * 16 }, new[] { false }) == -1
                && !f.ai.HaveSelectedCards(), "hold I:P above Purification against Cyber Emergency" + label);
            f.Solve(2);
            f.Solve(1, true);
            f.Move(trap, L.Grave);
        }
        else
        {
            f.Chain(spell);
            Assert(!f.Accept(ip) && !f.ai.HaveSelectedCards(), "hold I:P against Released alone" + label);
            f.Solve(1);
        }
        f.duel.RemoveCard(L.SpellZone, spell, 1, 0);
        f.duel.AddCard(L.Grave, spell, 1, 0, spell.Position, spell.Id);
        if (reverse)
        {
            var thunderclap = f.duel.Fields[1].SpellZone[0] = Card(1259915, L.SpellZone, 1);
            f.Chain(thunderclap);
        }
        else
            f.Chain(f.Add(Raviel, L.MonsterZone, 1), 1);
        Assert(f.Accept(ip), "I:P remains available for " + (reverse ? "Thunderclap" : "Raviel") + label);
        f.Chain(ip);
        f.duel.SolvingChainIndex = 2;
        var knight = f.Bot.ExtraDeck.First(c => c.Id == Knight);
        var unicorn = f.Bot.ExtraDeck.First(c => c.Id == Unicorn);
        Assert(f.Pick(HintMsg.SpSummon, reverse ? new[] { knight, unicorn } : new[] { unicorn, knight }) == Knight,
            "link into S:P on resolution" + label);
        var materials = f.ai.OnSelectCard(reverse ? new[] { ip, futsu } : new[] { futsu, ip }, 2, 2, HintMsg.LinkMaterial, false);
        Assert(materials.Contains(ip) && materials.Contains(futsu), "use I:P and Futsu as the two effect monsters" + label);
    }

    private static void ReleasedAfterTribute(string state, bool reverse, string followup = null)
    {
        var f = new OgdoadicChecks();
        f.duel.Player = 1;
        f.duel.Turn = 2;
        f.ai.OnNewTurn();
        f.ai.OnNewPhase();
        var ip = f.Bot.ExtraDeck.First(c => c.Id == Masquerena);
        var bao = f.Bot.ExtraDeck.First(c => c.Id == Bao);
        var knight = f.Bot.ExtraDeck.First(c => c.Id == Knight);
        f.Move(ip, L.MonsterZone, 5);
        f.Move(bao, L.MonsterZone, 3);
        f.Add(Zohah, L.Hand);
        f.Add(Lily, L.Hand);
        var prayers = f.Bot.SpellZone[2] = f.Add(Prayers, L.SpellZone);
        prayers.Sequence = 2;
        prayers.Position = (int)CardPosition.FaceDownDefence;
        var futsu = f.Add(Futsu, L.MonsterZone);
        var boss = f.Add(Murakumo, state == "old grave" || state == "spent" ? L.Grave : L.MonsterZone);
        typeof(ClientCard).GetProperty("ProcCompleted").SetValue(boss, 1);
        if (state == "spent")
        {
            f.Chain(boss, 2);
            f.duel.SolvingChainIndex = 1;
            f.Move(boss, L.MonsterZone, 1);
            f.Solve(1);
        }
        if (state == "Droll") f.Resolve(94145021);
        if (state == "no Knight")
            foreach (var copy in f.Bot.ExtraDeck.Where(c => c.Id == Knight).ToArray())
                f.Move(copy, L.Removed);
        var released = f.duel.Fields[1].SpellZone[0] = Card(38776201, L.SpellZone, 1);
        var trap = f.Bot.SpellZone[0] = f.Add(Purification, L.SpellZone);
        trap.Position = (int)CardPosition.FaceDownDefence;
        f.Add(0, L.Hand, 1);
        f.Chain(released);
        string label = ", " + state + ", reversed " + reverse;
        var offers = new List<ClientCard> { ip, trap };
        if (boss.Location == L.MonsterZone) offers.Add(boss);
        if (reverse) offers.Reverse();
        int answer = f.ai.OnSelectChain(offers, offers.Select(c => c == trap ? 0 : c.Id * 16 + (c == boss ? 1 : 0)).ToArray(),
            new bool[offers.Count]);
        Assert(answer == offers.IndexOf(trap), "Purification first against Released" + label);
        trap.Position = (int)CardPosition.FaceUpAttack;
        var costs = boss.Location == L.Grave ? new[] { futsu } : reverse ? new[] { futsu, boss } : new[] { boss, futsu };
        int cost = f.Pick(0, costs);
        Assert(cost == (state == "old grave" ? Futsu : Murakumo), "use an offered tribute" + label);
        // MSG_CHAINING precedes MSG_MOVE for the paid tribute.
        f.Chain(trap, -trap.Id * 16);
        f.Move(cost == Futsu ? futsu : boss, L.Grave);
        int response = f.ai.OnSelectChain(new[] { ip }, new[] { Masquerena * 16 }, new[] { false });
        if (state != "live")
        {
            Assert(response == -1 && !f.ai.HaveSelectedCards(), "no simultaneous search and removal" + label);
            return;
        }
        Assert(response == 0, "I:P joins Purification after Murakumo was tributed" + label);
        f.Chain(ip);
        f.duel.SolvingChainIndex = 3;
        var unicorn = f.Bot.ExtraDeck.First(c => c.Id == Unicorn);
        Assert(f.Pick(HintMsg.SpSummon, unicorn, knight) == Knight, "choose S:P over Unicorn" + label);
        Assert(f.Pick(HintMsg.LinkMaterial, bao, futsu, ip) == Masquerena
            && f.Pick(HintMsg.LinkMaterial, bao, futsu) == Futsu, "use I:P and Futsu, keep A Bao" + label);
        f.Move(ip, L.Grave);
        f.Move(futsu, L.Grave);
        f.Move(knight, L.MonsterZone, 5);
        f.Solve(3);
        f.duel.SolvingChainIndex = 2;
        f.duel.RemoveCard(L.SpellZone, released, 1, 0);
        f.duel.AddCard(L.Grave, released, 1, 0, released.Position, released.Id);
        f.Solve(2);
        f.Solve(1, true);
        f.Move(trap, L.Grave);
        var triggers = reverse ? new[] { boss, knight } : new[] { knight, boss };
        int first = f.ai.OnSelectChain(triggers, triggers.Select(c => c.Id * 16 + (c == boss ? 2 : 0)).ToArray(), new bool[2]);
        Assert(first == Array.IndexOf(triggers, boss), "start the next chain with Murakumo" + label);
        f.Chain(boss, 2);
        Assert(f.Accept(knight), "S:P can follow the tribute trigger" + label);
        f.Chain(knight);
        Assert(f.Pick(HintMsg.Remove, knight, bao, boss, futsu, ip, trap, prayers, released) == released.Id,
            "remove Released from the opposing graveyard" + label);
        f.duel.SolvingChainIndex = 2;
        f.duel.RemoveCard(L.Grave, released, 1, released.Sequence);
        f.duel.AddCard(L.Removed, released, 1, 0, released.Position, released.Id);
        f.Solve(2);
        f.duel.SolvingChainIndex = 1;
        Assert(f.DeckPick(HintMsg.AddToHand, Ritual, Prayers, Habakiri) == Ritual && f.ai.OnSelectYesNo(Murakumo * 16 + 4),
            "resolve the offered Ritual search and Murakumo revival" + label);
        var ritual = f.Add(Ritual, L.Hand);
        f.Move(boss, L.MonsterZone, 1);
        f.Solve(1);
        if (followup == null) return;

        // The set trap was used last turn. S:P returned at the End Phase.
        f.Move(prayers, L.Grave);
        f.Move(f.Bot.Hand.First(c => c.Id == Zohah), L.Grave);
        f.Move(knight, L.Removed);
        f.Move(knight, L.MonsterZone, 2);
        f.duel.Player = 0;
        f.duel.Turn = 3;
        f.ai.OnNewTurn();
        f.ai.OnNewPhase();
        f.Add(Raviel, L.MonsterZone, 1).Position = (int)CardPosition.FaceUpDefence;
        var saji = f.Add(Saji, L.Grave);
        var nauya = f.Add(Nauya, L.Hand);
        f.Add(Aramasa, L.Hand);
        typeof(ClientCard).GetProperty("ProcCompleted").SetValue(futsu, 1);
        f.Chain(bao);
        f.Move(nauya, L.Grave);
        f.duel.SolvingChainIndex = 1;
        f.Move(bao, L.Removed);
        f.Move(futsu, L.MonsterZone);
        f.Solve(1);
        f.Move(ritual, L.SpellZone);
        f.Chain(ritual);
        f.duel.SolvingChainIndex = 1;
        f.Move(boss, L.Grave);
        var haba = f.Add(Habakiri, L.MonsterZone);
        typeof(ClientCard).GetProperty("ProcCompleted").SetValue(haba, 1);
        f.Solve(1);
        f.Move(ritual, L.Grave);

        label = ", " + followup + ", reversed " + reverse;
        Assert(f.Accept(boss, 2), "search after Murakumo was tributed for Habakiri" + label);
        f.Chain(boss, 2);
        var called = f.duel.Fields[1].SpellZone[0] = Card(24224830, L.SpellZone, 1);
        f.Chain(called, -called.Id * 16);
        var target = followup == "other" ? saji : boss;
        f.duel.CurrentChainInfo.Last().Targets.Add(target);
        f.duel.ChainTargets.Add(target);
        f.duel.LastChainTargets.Add(target);
        var replies = reverse ? new[] { trap, knight } : new[] { knight, trap };
        int reply = f.ai.OnSelectChain(replies, replies.Select(c => c.Id * 16 + 1).ToArray(), new bool[2]);
        if (followup == "other")
        {
            Assert(reply == Array.IndexOf(replies, knight), "keep the normal S:P response when Called targets Saji" + label);
            return;
        }
        Assert(reply == Array.IndexOf(replies, trap), "rescue Murakumo with Purification before Called resolves" + label);
        if (!reverse)
        {
            f.Chain(trap, 1);
            f.Move(trap, L.Removed);
        }
        var choices = reverse ? new[] { boss, nauya, saji } : new[] { saji, nauya, boss };
        Assert(f.ai.OnSelectCard(choices, 1, 1, HintMsg.SpSummon, false).Single() == boss,
            "target the exact Murakumo threatened by Called" + label);
        if (reverse)
        {
            f.Chain(trap, 1);
            f.Move(trap, L.Removed);
        }
        f.duel.CurrentChainInfo.Last().Targets.Add(boss);
        if (followup == "Crow")
        {
            f.Chain(f.Add(24508238, L.Grave, 1));
            f.duel.CurrentChainInfo.Last().Targets.Add(boss);
            f.duel.SolvingChainIndex = 4;
            f.Move(boss, L.Removed);
            f.Solve(4);
            Assert(!f.ai.HaveSelectedCards(), "Crow leaves no queued release when the revival fails" + label);
        }
        else
        {
            f.duel.SolvingChainIndex = 3;
            f.Move(boss, L.MonsterZone, 3);
            var tribute = reverse ? new[] { haba, knight, futsu } : new[] { futsu, knight, haba };
            Assert(f.Pick(HintMsg.Release, tribute) == Habakiri, "release the live Habakiri after revival" + label);
            f.Move(haba, L.Grave);
        }
        f.Solve(3);
        f.Solve(2);
        // Called lost its target in both branches. The original effect can
        // still add a card but cannot summon Murakumo a second time.
        f.duel.SolvingChainIndex = 1;
        Assert(f.DeckPick(HintMsg.AddToHand, Ritual, Prayers, Kusanagi) == Prayers,
            "retain the original Murakumo search after it left the graveyard" + label);
        f.Add(Prayers, L.Hand);
        f.Solve(1);
        f.duel.ChainTargets.Clear();
        f.duel.LastChainTargets.Clear();
        Assert(trap.Location == L.Removed && knight.Location == L.MonsterZone && futsu.Location == L.MonsterZone
            && boss.Location == (followup == "Crow" ? L.Removed : L.MonsterZone)
            && haba.Location == (followup == "Crow" ? L.MonsterZone : L.Grave) && !f.ai.HaveSelectedCards(),
            "keep the paid trap spent and release only after a successful revival" + label);
    }

    private void BanishThreat(ClientCard target, bool crow)
    {
        if (crow)
        {
            var bird = Card(24508238, L.Hand, 1);
            Chain(bird);
            duel.AddCard(L.Grave, bird, 1, 0, bird.Position, bird.Id);
            ai.OnMove(bird, 1, (int)L.Hand, 1, (int)L.Grave);
        }
        else
        {
            var called = duel.Fields[1].SpellZone[0] = Card(24224830, L.SpellZone, 1);
            Chain(called, -called.Id * 16);
        }
        duel.CurrentChainInfo.Last().Targets.Add(target);
        duel.ChainTargets.Add(target);
        duel.LastChainTargets.Clear();
        duel.LastChainTargets.Add(target);
    }

    private static void OrdinaryPurification()
    {
        var f = new OgdoadicChecks();
        f.duel.Turn = 3;
        f.ai.OnNewTurn();
        f.ai.OnNewPhase();
        f.Add(Raviel, L.MonsterZone, 1);
        var spare = f.Add(Saji, L.MonsterZone);
        var boss = f.Add(Murakumo, L.Grave);
        var aron = f.Add(Aron, L.Grave);
        typeof(ClientCard).GetProperty("ProcCompleted").SetValue(boss, 1);
        var trap = f.Add(Purification, L.Grave);
        f.BanishThreat(boss, false);
        Assert(f.Accept(trap, 1), "ordinary Murakumo revival remains available without a pending search");
        f.Chain(trap, 1);
        f.Move(trap, L.Removed);
        Assert(f.Pick(HintMsg.SpSummon, aron, boss) == Murakumo, "keep the ordinary ritual target");
        f.duel.SolvingChainIndex = 2;
        f.Move(boss, L.MonsterZone, 1);
        Assert(f.Pick(HintMsg.Release, spare) == Saji, "pay the available spare after normal revival");
    }

    private static void AronRecovery(bool proactive, bool crow, bool reverse)
    {
        var f = new OgdoadicChecks();
        f.duel.Turn = 3;
        f.ai.OnNewTurn();
        f.ai.OnNewPhase();
        var trap = f.Add(Purification, L.Grave);
        var aron = f.Add(Aron, L.Grave);
        var other = f.Add(reverse && !proactive ? Murakumo : Zohah, L.Grave);
        if (other.Id == Murakumo) typeof(ClientCard).GetProperty("ProcCompleted").SetValue(other, 1);
        var haba = f.Add(Habakiri, L.MonsterZone);
        var futsu = f.Add(Futsu, L.MonsterZone);
        var saji = f.Add(Saji, L.MonsterZone);
        f.Chain(saji);
        f.Solve(1);
        f.duel.LastSummonPlayer = 0;
        f.ai.OnSummoning();
        var nauya = f.Add(Nauya, L.MonsterZone);
        f.Chain(nauya, 1);
        f.duel.SolvingChainIndex = 1;
        var day = f.Add(Daybreak, L.Hand);
        f.Solve(1);
        string label = ", proactive " + proactive + ", Crow " + crow + ", reversed " + reverse;
        if (proactive)
        {
            var menu = f.Menu();
            Offer(menu, trap, 4, Purification * 16 + 1);
            var action = f.ai.OnSelectIdleCmd(menu);
            Assert(action.Action == A.Activate && action.Index == 4, "plan the grave revival after Nauya finds Daybreak" + label);
        }
        else
        {
            f.BanishThreat(aron, crow);
            Assert(f.ai.OnSelectChain(new[] { trap }, new[] { Purification * 16 + 1 }, new[] { false }) == 0,
                "rescue Aron before the opposing banish" + label);
        }
        var targets = reverse ? new[] { other, aron } : new[] { aron, other };
        if (reverse)
            Assert(f.ai.OnSelectCard(targets, 1, 1, HintMsg.SpSummon, false).Single() == aron,
                "take the threatened Aron before chain notification" + label);
        f.Chain(trap, 1);
        f.Move(trap, L.Removed);
        if (!reverse)
            Assert(f.ai.OnSelectCard(targets, 1, 1, HintMsg.SpSummon, false).Single() == aron,
                "target Aron after paying the grave trap" + label);
        f.duel.CurrentChainInfo.Last().Targets.Add(aron);
        if (proactive)
        {
            f.BanishThreat(aron, crow);
            f.duel.SolvingChainIndex = 2;
            f.Move(aron, L.Removed);
            f.Solve(2);
            f.Solve(1);
            if (!crow)
            {
                var called = f.duel.Fields[1].SpellZone[0];
                f.duel.RemoveCard(L.SpellZone, called, 1, 0);
                f.duel.AddCard(L.Grave, called, 1, 0, called.Position, called.Id);
            }
            f.duel.ChainTargets.Clear();
            f.duel.LastChainTargets.Clear();
            Assert(!f.ai.HaveSelectedCards() && trap.Location == L.Removed && f.Bot.GetMonsterCount() == 4,
                "a banished recovery target consumes the trap without a release" + label);
            var menu = f.Menu();
            Offer(menu, day, 6, Daybreak * 16);
            var action = f.ai.OnSelectIdleCmd(menu);
            Assert(action.Action == A.Activate && action.Index == 6, "replan Daybreak from the four remaining monsters" + label);
            var bodies = reverse ? new[] { saji, haba, futsu, nauya } : new[] { nauya, futsu, haba, saji };
            var payment = f.ai.OnSelectCard(bodies, 1, 1, 0, false).Single();
            Assert(bodies.Contains(payment) && !f.ai.HaveSelectedCards(), "Daybreak takes one current field payment" + label);
            return;
        }
        f.duel.SolvingChainIndex = 2;
        f.Move(aron, L.MonsterZone, 4);
        var costs = reverse ? new[] { nauya, haba, futsu, saji } : new[] { saji, futsu, haba, nauya };
        Assert(f.Pick(HintMsg.Release, costs) == Nauya, "release the spent Nauya and leave Saji for Daybreak" + label);
        f.Move(nauya, L.Grave);
        f.Solve(2);
        f.Solve(1);
    }

    private static void BaoOrder(int[] order, bool reverse, bool direct = false, bool cheaper = false, bool full = false)
    {
        var f = new OgdoadicChecks();
        f.Chain(Card(Habakiri, L.Hand));
        f.Solve(1);
        f.duel.Turn = 3;
        f.Bot.LifePoints = 6400;
        f.duel.Fields[1].LifePoints = 8000;
        f.ai.OnNewTurn();
        f.ai.OnNewPhase();
        foreach (int id in order) f.Add(id, L.Hand);
        var ritual = f.Add(Ritual, L.Hand);
        var nauya = f.Bot.Hand.First(c => c.Id == Nauya);
        var aramasa = f.Bot.Hand.First(c => c.Id == Aramasa);
        foreach (var boss in new[] { f.Add(Murakumo, L.MonsterZone), f.Add(Futsu, L.Grave) })
            typeof(ClientCard).GetProperty("ProcCompleted").SetValue(boss, 1);
        foreach (int id in new[] { Nauya, NightSword, Saji, Habakiri, Prayers, Nunu, Aramasa,
            Ritual, 24224830, Purification, Zohah, Prayers, Lily }) f.Add(id, L.Grave);
        var keurse = f.Add(Keurse, cheaper ? L.Hand : L.Grave);
        f.Move(f.Add(Daybreak, L.Hand), L.Removed);
        f.Bot.SpellZone[2] = f.Add(24224830, L.SpellZone);
        f.Bot.SpellZone[2].Position = (int)CardPosition.FaceDownDefence;
        foreach (int id in new[] { King, Spider, Lizardose, Unicorn, Masquerena })
            f.Move(f.Bot.ExtraDeck.First(c => c.Id == id), L.Grave);
        var bao = f.Bot.ExtraDeck.First(c => c.Id == Bao);
        f.Move(bao, L.MonsterZone, 3);
        f.Move(f.Bot.ExtraDeck.First(c => c.Id == Knight), L.MonsterZone, 2);
        f.Add(Raviel, L.MonsterZone, 1).Position = (int)CardPosition.FaceUpDefence;
        f.Add(22734799, L.MonsterZone, 1).Position = (int)CardPosition.FaceUpDefence;
        f.duel.Fields[1].SpellZone[5] = Card(65861210, L.SpellZone, 1);
        string label = ", order " + String.Join(",", order) + ", reverse " + reverse + ", direct " + direct;
        if (direct)
            Assert(f.Accept(bao), "accept A Bao on the observed field" + label);
        else
        {
            var menu = f.Menu();
            menu.CanBattlePhase = true;
            Offer(menu, bao, 8, Bao * 16);
            if (full)
            {
                nauya.ActionIndex[0] = 1;
                aramasa.ActionIndex[0] = 3;
                menu.SummonableCards.Add(nauya);
                menu.SummonableCards.Add(aramasa);
                Offer(menu, nauya, 2, Nauya * 16);
                Offer(menu, f.Bot.Hand.First(c => c.Id == Lily), 4, Lily * 16);
                Offer(menu, ritual, 6, Ritual * 16);
                Offer(menu, keurse, 9, Keurse * 16);
                Offer(menu, f.Bot.Graveyard.First(c => c.Id == Purification), 7, Purification * 16 + 1);
                Offer(menu, f.Bot.Graveyard.First(c => c.Id == Zohah), 5, Zohah * 16 + 1);
                f.duel.Fields[1].SpellZone[1] = Card(0, L.SpellZone, 1);
                f.duel.Fields[1].SpellZone[1].Position = (int)CardPosition.FaceDownDefence;
                f.Add(0, L.Hand, 1);
                f.Add(0, L.Hand, 1);
            }
            var action = f.ai.OnSelectIdleCmd(menu);
            if (full && action.Action == A.Summon)
            {
                Assert(action.Index == 1, "Nauya may take the normal summon before A Bao" + label);
                return;
            }
            Assert(action.Action == A.Activate && action.Index == 8, "activate A Bao before payment" + label);
        }
        var costs = f.Bot.Hand.ToArray();
        if (reverse) Array.Reverse(costs);
        var paid = f.ai.OnSelectCard(costs, 1, 1, HintMsg.Discard, false).Single();
        Assert(paid == (cheaper ? keurse : aramasa),
            (cheaper ? "load stranded Keurse" : "pay Aramasa and preserve Nauya for Daybreak") + label);
        if (!direct || cheaper) return;
        f.Chain(bao);
        f.Move(paid, L.Grave);
        f.Chain(f.Add(97268402, L.Grave, 1));
        f.Solve(2);
        f.Solve(1, true);
        f.duel.LastSummonPlayer = 0;
        f.ai.OnSummoning();
        f.Move(nauya, L.MonsterZone, 1);
        Assert(f.Accept(nauya, 1), "Nauya still searches after Veiler stops A Bao" + label);
        f.Chain(nauya, 1);
        f.duel.SolvingChainIndex = 1;
        Assert(f.DeckPick(HintMsg.AddToHand, Daybreak) == Daybreak && f.Bot.Hand.Any(c => c.Id == Lily),
            "find the remaining Daybreak while keeping Water Lily" + label);
    }

    private static void RavielResponse(bool discard, bool reverse)
    {
        var f = new OgdoadicChecks();
        f.duel.Player = 1;
        f.duel.Turn = 2;
        f.ai.OnNewTurn();
        f.ai.OnNewPhase();
        var sp = f.Add(Knight, L.MonsterZone);
        var boss = f.Add(Murakumo, L.MonsterZone);
        if (discard) f.Add(0, L.Hand, 1);
        // The two Sacred Beasts tributed as cost have already left the field.
        var raviel = f.Add(Raviel, L.MonsterZone, 1);
        f.Chain(raviel, 1);
        var offers = reverse ? new[] { sp, boss } : new[] { boss, sp };
        var descriptions = offers.Select(c => c.Id * 16 + 1).ToArray();
        var optional = new[] { false, false };
        int choice = f.ai.OnSelectChain(offers, descriptions, optional);
        Assert(choice == Array.IndexOf(offers, discard ? sp : boss),
            "Raviel wipe uses S:P only over a discardable negate, discard " + discard + ", reversed " + reverse);
        if (discard)
        {
            f.Chain(sp, 1);
            Assert(f.Pick(HintMsg.Remove, offers) == Murakumo && f.Pick(HintMsg.Remove, raviel, sp) == Knight,
                "save both allies from nonlethal Raviel, reversed " + reverse);
            return;
        }

        f.Chain(boss, 1);
        f.Solve(2);
        f.Solve(1, true);
        f.duel.Turn = 4;
        f.ai.OnNewTurn();
        f.ai.OnNewPhase();
        f.Add(0, L.Hand, 1);
        f.Chain(Card(Raviel, L.Hand, 1));
        Assert(f.ai.OnSelectChain(offers, descriptions, optional) == Array.IndexOf(offers, boss),
            "a revealed Raviel hand search after a negated wipe does not inherit wipe priority");
    }

    private static void RavielDamage(int life, DuelPhase phase, bool split, bool reverse, int expected)
    {
        var f = new OgdoadicChecks();
        f.duel.Player = 1;
        f.duel.Turn = 2;
        f.duel.Phase = phase;
        f.Bot.LifePoints = life;
        f.ai.OnNewTurn();
        f.ai.OnNewPhase();
        var sp = f.Add(Knight, L.MonsterZone);
        var boss = f.Add(Futsu, L.MonsterZone);
        var raviel = f.Add(Raviel, L.MonsterZone, 1);
        var first = new List<ClientCard> { sp, boss };
        var second = new List<ClientCard> { sp };
        if (split)
        {
            // Both attackers count towards 8000, but only Hamon is offered.
            second.Add(f.Add(Hamon, L.MonsterZone, 1));
        }
        else
        {
            // Saving two allies leaves King to be destroyed for +1000 ATK.
            var king = f.Add(King, L.MonsterZone);
            first.Add(king);
            second.Add(king);
            second.Add(raviel);
        }
        if (reverse)
        {
            first.Reverse();
            second.Reverse();
        }
        f.Chain(raviel, 1);
        string label = " at " + life + " LP in " + phase + ", split " + split + ", reversed " + reverse;
        Assert(f.Accept(sp, 1), "respond to Raviel" + label);
        if (reverse) f.Chain(sp, 1);
        Assert(f.Pick(HintMsg.Remove, first.ToArray()) == Futsu, "save Futsu before checking damage" + label);
        Assert(f.Pick(HintMsg.Remove, second.ToArray()) == expected,
            "stop lethal or save a second ally against Raviel" + label);
    }

    private static void MasquerenaPartner(bool restricted, bool reverse)
    {
        var f = new OgdoadicChecks();
        f.duel.Player = 1;
        f.duel.Turn = 2;
        f.ai.OnNewTurn();
        f.ai.OnNewPhase();
        var ip = f.Bot.ExtraDeck.First(c => c.Id == Masquerena);
        f.Move(ip, L.MonsterZone, 5);
        var offers = new List<ClientCard> { f.Add(Futsu, L.MonsterZone), ip, f.Add(Murakumo, L.MonsterZone) };
        if (!restricted)
        {
            var lizard = f.Bot.ExtraDeck.First(c => c.Id == Lizardose);
            f.Move(lizard, L.MonsterZone, 3);
            offers.Add(lizard);
        }
        if (reverse) offers.Reverse();
        f.Chain(f.Add(Raviel, L.MonsterZone, 1), 1);
        string label = ", restricted " + restricted + ", reversed " + reverse;
        Assert(f.Accept(ip), "link before Raviel destroys the field" + label);
        f.Chain(ip);
        f.duel.SolvingChainIndex = 2;
        Assert(f.Pick(HintMsg.SpSummon, f.Bot.ExtraDeck.First(c => c.Id == Knight)) == Knight,
            "select S:P before choosing its materials" + label);
        // SelectUnselect offers one material at a time during the Link Summon.
        Assert(f.Pick(HintMsg.LinkMaterial, offers.ToArray()) == Masquerena, "use the mandatory I:P first" + label);
        offers.Remove(ip);
        Assert(f.Pick(HintMsg.LinkMaterial, offers.ToArray()) == (restricted ? Futsu : Lizardose),
            "spend Lizardose before a ritual for S:P" + label);
    }

    private static void ProtectedKnightDamage(int life, bool reverse, bool returned, int expected,
        bool lateHamon = false, bool nextTurn = false, bool tokenOnly = false)
    {
        var f = new OgdoadicChecks();
        f.duel.Player = 1;
        f.duel.Turn = 2;
        f.Bot.LifePoints = life + (lateHamon ? 0 : 1000);
        f.ai.OnNewTurn();
        f.ai.OnNewPhase();
        var ip = f.Bot.ExtraDeck.First(c => c.Id == Masquerena);
        var lizard = f.Bot.ExtraDeck.First(c => c.Id == Lizardose);
        var sp = f.Bot.ExtraDeck.First(c => c.Id == Knight);
        f.Move(ip, L.MonsterZone, 5);
        f.Move(lizard, L.MonsterZone, 1);
        var boss = f.Add(Murakumo, L.MonsterZone);
        var futsu = tokenOnly ? null : f.Add(Futsu, L.MonsterZone);
        var token = f.Add(Token, L.MonsterZone);
        var raviel = f.Add(Raviel, L.MonsterZone, 1);
        var hamon = lateHamon ? null : f.Add(Hamon, L.MonsterZone, 1);
        string label = " at " + life + " LP, reversed " + reverse + ", returned " + returned
            + ", late Hamon " + lateHamon + ", next turn " + nextTurn + ", token only " + tokenOnly;

        // Observe an actual Link Summon during I:P's resolution. A copy
        // of I:P in the graveyard alone would not prove protection.
        Assert(f.Accept(ip), "use I:P with a Sacred Beast on the field" + label);
        f.Chain(ip);
        f.duel.SolvingChainIndex = 1;
        Assert(f.Pick(HintMsg.SpSummon, sp) == Knight, "choose S:P for I:P" + label);
        f.ai.OnSelectCard(new[] { ip, lizard }, 2, 2, HintMsg.LinkMaterial, false);
        lizard.LastLocation = ip.LastLocation = L.MonsterZone;
        f.Move(lizard, L.Grave);
        f.Move(ip, L.Grave);
        sp.LastLocation = L.Extra;
        f.Move(sp, L.MonsterZone, 5);
        f.ai.CleanSelectMaterials();
        f.duel.SummoningCards.Add(sp);
        f.duel.LastSummonPlayer = 0;
        f.ai.OnSpSummoning();
        sp.IsSpecialSummoned = true;
        f.duel.LastSummonedCards.Add(sp);
        f.ai.OnSpSummoned();
        f.duel.SummoningCards.Clear();
        f.Solve(1);
        if (lateHamon)
            hamon = f.Add(Hamon, L.MonsterZone, 1);
        else
        {
            // Hamon's once-per-turn damage has already triggered on the materials.
            f.Chain(hamon, 1);
            f.Bot.LifePoints -= 1000;
            f.Solve(1);
        }
        if (nextTurn)
        {
            f.duel.Player = 0;
            f.duel.Turn = 3;
            f.ai.OnNewTurn();
            f.duel.Player = 1;
            f.duel.Turn = 4;
            f.ai.OnNewTurn();
            f.ai.OnNewPhase();
        }
        if (returned)
        {
            f.Move(sp, L.Removed);
            f.Move(sp, L.MonsterZone, 1);
        }

        f.Chain(raviel, 1);
        Assert(f.Accept(sp, 1), "respond to Raviel after I:P resolved" + label);
        if (reverse) f.Chain(sp, 1);
        var first = tokenOnly ? new[] { sp, token, boss } : new[] { sp, token, futsu, boss };
        var second = tokenOnly ? new[] { hamon, sp, token } : new[] { hamon, sp, token, futsu };
        if (reverse)
        {
            Array.Reverse(first);
            Array.Reverse(second);
        }
        Assert(f.Pick(HintMsg.Remove, first) == Murakumo, "save Murakumo before Raviel" + label);
        // The token gives Raviel 1000 ATK without reaching the graveyard.
        // A protected S:P absorbs 1600, then goes to the graveyard in battle
        // for 1000 damage if Hamon is still live. Saving S:P leaves no blocker.
        Assert(f.Pick(HintMsg.Remove, second) == expected, "account for S:P and the Daybreak token" + label);
    }

    private static void SplitAttack(int life)
    {
        var f = new OgdoadicChecks();
        f.duel.Player = 1;
        f.duel.Turn = 2;
        f.Bot.LifePoints = life;
        f.ai.OnNewTurn();
        f.ai.OnNewPhase();
        var sp = f.Add(Knight, L.MonsterZone);
        var boss = f.Add(Futsu, L.MonsterZone);
        var attacker = f.Add(46986414, L.MonsterZone, 1);
        f.Add(89631139, L.MonsterZone, 1); // visible but absent from the target list
        f.Chain(Card(12580477, L.SpellZone, 1));
        Assert(f.Accept(sp, 1), "Answer a wipe with two visible attackers");
        Assert(f.Pick(HintMsg.Remove, sp, boss) == Futsu, "Keep the first friendly target against split damage");
        Assert(f.Pick(HintMsg.Remove, sp, attacker) == (life == 5500 ? attacker.Id : Knight),
            "Count all visible attackers and choose only an offered attacker at " + life);
    }

    private static void KnightSurvival()
    {
        var f = new OgdoadicChecks();
        f.duel.Player = 1;
        f.duel.Turn = 2;
        f.Bot.LifePoints = 2000;
        f.ai.OnNewTurn();
        f.ai.OnNewPhase();
        var sp = f.Add(Knight, L.MonsterZone);
        var boss = f.Add(Futsu, L.MonsterZone);
        var attacker = f.Add(46986414, L.MonsterZone, 1);
        f.Chain(Card(12580477, L.SpellZone, 1));
        Assert(f.Accept(sp, 1), "Answer a one-sided wipe before lethal");
        Assert(f.Pick(HintMsg.Remove, sp, boss) == Futsu, "Keep the first friendly target");
        Assert(f.Pick(HintMsg.Remove, sp, attacker) == attacker.Id, "Remove the lethal attacker until the End Phase");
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
            RainAgainstAsh(false);
            RainAgainstAsh(true);
            KeepCalledBy();
            NegatedReveal();
            TwoRemnants();
            NunuRestriction();
            OccupiedZones();
            RitualAndKeurse();
            BattleOrder();
            DamageTarget(600, true, false, false, false);
            DamageTarget(700, true, false, false, false);
            DamageTarget(701, false, false, false, false);
            DamageTarget(1400, false, false, false, false);
            DamageTarget(600, false, true, false, false);
            DamageTarget(600, false, true, true, false);
            DamageTarget(600, true, false, false, true);
            RecheckDamage();
            ExpiredTree(false);
            ExpiredTree(true);
            BlockedNauya(false, false);
            BlockedNauya(false, true);
            BlockedNauya(true, false);
            PaidPrayers(801);
            PaidPrayers(1600);
            PrayersAccess(0, false);
            PrayersAccess(0, true);
            PrayersAccess(47355498, true);
            PrayersAccess(26586849, true);
            OptionalWipe(700, true);
            OptionalWipe(701, true);
            OptionalWipe(700, false);
            KnightLock(false, 700);
            KnightLock(false, 701);
            KnightLock(true, 700);
            KnightWipe(12580477, false, false);
            KnightWipe(53129443, false, true);
            KnightWipe(53129443, true, true);
            KnightWipe(Murakumo, false, true);
            KnightHold(false, true);
            KnightHold(true, true);
            KnightHold(false, false);
            KnightCombat(1200);
            KnightCombat(1201);
            JointResponse(0);
            JointResponse(1);
            ChainedWipe(12580477);
            ChainedWipe(53129443);
            InterveningReply();
            PurificationPriority(false, 0);
            PurificationPriority(false, 1);
            PurificationPriority(true, 0);
            PurificationPriority(true, 1);
            PurificationFallback(true);
            PurificationFallback(false);
            PurificationChained();
            KnightOverlap(false, true, false);
            KnightOverlap(true, true, false);
            KnightOverlap(true, false, false);
            KnightOverlap(true, true, true);
            KnightSurvival();
            SplitAttack(5500);
            SplitAttack(5501);
            RavielResponse(false, false);
            RavielResponse(true, false);
            RavielResponse(true, true);
            RavielDamage(8000, DuelPhase.Main1, true, false, Hamon);
            RavielDamage(8000, DuelPhase.Main1, true, true, Hamon);
            RavielDamage(8001, DuelPhase.Main1, true, true, Knight);
            RavielDamage(5000, DuelPhase.Main1, false, false, Raviel);
            RavielDamage(5001, DuelPhase.Main1, false, true, Knight);
            RavielDamage(5000, DuelPhase.BattleStart, false, true, Raviel);
            RavielDamage(5000, DuelPhase.BattleStep, false, false, Raviel);
            RavielDamage(5000, DuelPhase.Main2, false, true, Knight);
            DrawnSerpent(true, false);
            DrawnSerpent(false, false);
            DrawnSerpent(false, true);
            SerpentPayment(false, false, false);
            SerpentPayment(true, false, false);
            SerpentPayment(true, true, false);
            SerpentPayment(true, true, true);
            DrawnKeurse();
            EchidnaRecovery(8000);
            EchidnaRecovery(8000, negated: true);
            EchidnaRecovery(8000, reset: true);
            EchidnaRecovery(8000, restricted: true);
            EchidnaRecovery(800, direct: true);
            EchidnaRecovery(8000, direct: true);
            SaveZohah(true, false, false);
            SaveZohah(false, false, false);
            SaveZohah(false, true, false);
            SaveZohah(true, true, true);
            SaveZohah(false, false, true);
            RainBeforeSerpent(false);
            RainBeforeSerpent(true);
            MasquerenaTiming(true, false);
            MasquerenaTiming(true, true);
            MasquerenaTiming(false, false);
            MasquerenaTiming(false, true);
            ReleasedAfterTribute("old grave", false);
            ReleasedAfterTribute("spent", true);
            ReleasedAfterTribute("Droll", false);
            ReleasedAfterTribute("no Knight", true);
            ReleasedAfterTribute("live", false);
            ReleasedAfterTribute("live", true);
            ReleasedAfterTribute("live", true, "other");
            ReleasedAfterTribute("live", false, "rescue");
            ReleasedAfterTribute("live", true, "rescue");
            ReleasedAfterTribute("live", false, "Crow");
            OrdinaryPurification();
            AronRecovery(false, false, false);
            AronRecovery(false, true, true);
            AronRecovery(true, true, false);
            AronRecovery(true, false, true);
            BaoOrder(new[] { Aramasa, Nauya, Lily }, true);
            BaoOrder(new[] { Lily, Nauya, Aramasa }, false);
            BaoOrder(new[] { Nauya, Lily, Aramasa }, true);
            BaoOrder(new[] { Lily, Aramasa, Nauya }, true, direct: true);
            BaoOrder(new[] { Nauya, Aramasa, Lily }, false, direct: true, cheaper: true);
            BaoOrder(new[] { Aramasa, Lily, Nauya }, true, full: true);
            BaoOrder(new[] { Lily, Nauya, Aramasa }, false, full: true);
            ProtectedKnightDamage(8000, false, false, Futsu);
            ProtectedKnightDamage(8001, true, false, Futsu);
            ProtectedKnightDamage(7400, false, false, Hamon);
            ProtectedKnightDamage(7401, true, false, Futsu);
            ProtectedKnightDamage(8001, true, true, Hamon);
            MasquerenaPartner(true, false);
            MasquerenaPartner(false, false);
            MasquerenaPartner(false, true);
            ProtectedKnightDamage(8000, false, false, Hamon, lateHamon: true);
            ProtectedKnightDamage(8001, true, false, Hamon, lateHamon: true);
            ProtectedKnightDamage(8400, true, false, Hamon, lateHamon: true);
            ProtectedKnightDamage(8401, false, false, Futsu, lateHamon: true);
            ProtectedKnightDamage(8001, true, false, Hamon, nextTurn: true);
            ProtectedKnightDamage(9000, false, false, Hamon, lateHamon: true, tokenOnly: true);
            ProtectedKnightDamage(9001, true, false, Knight, lateHamon: true, tokenOnly: true);
            KeurseAfterKing(KingBranch.Search, false);
            KeurseAfterKing(KingBranch.Ash, false);
            KeurseAfterKing(KingBranch.Ash, true);
            KeurseAfterKing(KingBranch.Direct, true);
            KeurseAfterKing(KingBranch.Belle, false);
            KeurseAfterKing(KingBranch.Crow, true);
            KeurseAfterKing(KingBranch.Veiler, false);
            KeurseAfterKing(KingBranch.Veiler, true, AshRevival.Accepted);
            KeurseAfterKing(KingBranch.Ash, false, AshRevival.Accepted);
            KeurseAfterKing(KingBranch.Direct, true, AshRevival.Accepted);
            KeurseAfterKing(KingBranch.Ash, true, AshRevival.Droll);
            KeurseAfterKing(KingBranch.Ash, false, AshRevival.StopSearch);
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
