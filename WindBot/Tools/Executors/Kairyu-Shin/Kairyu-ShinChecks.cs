// Compile with csc /langversion:6 /reference:WindBot.exe Kairyu-ShinChecks.cs in an isolated
// WindBot output directory. Run Kairyu-ShinChecks.exe <standard/cards.cdb> <AI_Kairyu-Shin.ydk>.
// These are synthetic client offers and callbacks. They do not execute Lua.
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

internal sealed class KairyuShinChecks
{
    private const int Ocean = 295517, Stealth = 19089195, SeaII = 58203736, Reef = 95602345;
    private const int Dragon = 23931679, Jelly = 95824983, Giga = 43793530, Whale = 96546575;
    private const int Penguin = 12975671, Sonar = 22819092, Tachyon = 7477101, Kraken = 69436288;
    private const int Ark = 48739166, DarkArk = 12744567, Brionac = 50321796;
    private const int Veiler = 97268402, Droll = 94145021, Ash = 14558127, MaxxC = 23434538;
    private const int Imperm = 10045474;
    private const int Shifter = 91800273, FossilDyna = 42009836, SkillDrain = 82732705, Cyclone = 8267140;
    private const int IronWall = 30459350, Lancea = 34267821;
    private static readonly List<int> MainDeck = new List<int>();
    private static readonly List<int> Extra = new List<int>();
    private static int _passed;
    private readonly Duel _duel = new Duel { Turn = 1, Phase = DuelPhase.Main1, IsNewRule = true, IsNewRule2020 = true };
    private readonly GameAI _ai;
    private ClientField Bot { get { return _duel.Fields[0]; } }

    private KairyuShinChecks()
    {
        Bot.Init(MainDeck.Count, 0, 0);
        Bot.SetInitialDeck(MainDeck.Select(NamedCard.Get));
        _duel.Fields[1].Init(40, 0, 1);
        foreach (int id in Extra)
            Bot.ExtraDeck.Add(Card(id, CardLocation.Extra));
        _ai = new GameAI(new GameClient(new WindBotInfo { Chat = false, Deck = "Kairyu-Shin", Dialog = "default" }), _duel);
        _ai.Executor = new KairyuShinExecutor(_ai, _duel);
        _ai.OnNewTurn();
        _ai.OnNewPhase();
    }

    private static void Check(bool success, string label)
    {
        if (!success) throw new InvalidOperationException(label);
        Console.WriteLine("PASS " + label);
        _passed++;
    }

    private static ClientCard Card(int id, CardLocation location = CardLocation.Deck, int player = 0)
    {
        var card = new ClientCard(id, location, 0, (int)CardPosition.FaceUpAttack) { Controller = player };
        typeof(ClientCard).GetProperty("Owner").SetValue(card, player);
        foreach (string field in new[] { "Type", "Level", "Attribute", "Attack", "Defense" })
            typeof(ClientCard).GetProperty(field).SetValue(card, typeof(NamedCard).GetProperty(field).GetValue(card.Data));
        return card;
    }

    private ClientCard Place(int id, CardLocation location, int slot = 0)
    {
        int printing = MainDeck.First(raw => new ClientCard(raw, CardLocation.Deck, 0).Id == id);
        ClientCard card = Card(printing, location);
        card.Sequence = slot;
        if (location == CardLocation.Hand) Bot.Hand.Add(card);
        if (location == CardLocation.MonsterZone) Bot.MonsterZone[slot] = card;
        if (location == CardLocation.SpellZone) Bot.SpellZone[slot] = card;
        if (location == CardLocation.Grave) Bot.Graveyard.Add(card);
        typeof(ClientField).GetMethod("TrackRemoveFromDeck", BindingFlags.NonPublic | BindingFlags.Instance)
            .Invoke(Bot, new object[] { card.RawId });
        Bot.Deck.RemoveAt(Bot.Deck.Count - 1);
        return card;
    }

    private void Chain(ClientCard card, int desc = 0)
    {
        _ai.OnChaining(card, card.Controller);
        _duel.CurrentChain.Add(card);
        _duel.CurrentChainInfo.Add(new ChainInfo(card, card.Controller, desc));
        _duel.LastChainPlayer = card.Controller;
    }

    private void End(bool negated = false)
    {
        _duel.SolvingChainIndex = 1;
        if (negated) _duel.NegatedChainIndexList.Add(1);
        _ai.OnChainSolved(1);
        _ai.OnChainEnd();
        _duel.CurrentChain.Clear();
        _duel.CurrentChainInfo.Clear();
        _duel.NegatedChainIndexList.Clear();
        _duel.LastChainPlayer = -1;
        _duel.SolvingChainIndex = 0;
    }

    private ClientCard Pick(int hint, params ClientCard[] cards)
    {
        return _ai.OnSelectCard(cards, 1, 1, hint, false).Single();
    }

    private MainPhase Menu()
    {
        return _duel.MainPhase = new MainPhase { CanEndPhase = true };
    }

    private static void Offer(MainPhase menu, ClientCard card, int index, int description = 0)
    {
        menu.ActivableCards.Add(card);
        menu.ActivableDescs.Add(description);
        menu.ActivableIndexes.Add(index);
    }

    private void Move(ClientCard card, CardLocation destination, int slot = 0)
    {
        CardLocation from = card.Location;
        if (from == CardLocation.Hand) Bot.Hand.Remove(card);
        if (from == CardLocation.SpellZone) Bot.SpellZone[card.Sequence] = null;
        if (from == CardLocation.MonsterZone) Bot.MonsterZone[card.Sequence] = null;
        card.Location = destination;
        card.Sequence = slot;
        if (destination == CardLocation.Grave) Bot.Graveyard.Add(card);
        if (destination == CardLocation.SpellZone) Bot.SpellZone[slot] = card;
        if (destination == CardLocation.MonsterZone) Bot.MonsterZone[slot] = card;
        _ai.OnMove(card, 0, (int)from, 0, (int)destination);
    }

    private void NegateFirstLink(ClientCard answer)
    {
        Chain(answer);
        _duel.SolvingChainIndex = 2;
        _duel.NegatedChainIndexList.Add(1);
        _ai.OnChainSolved(2);
        End();
    }

    private void InterruptedPenguin()
    {
        var ocean = Place(Ocean, CardLocation.Hand);
        var penguin = Place(Penguin, CardLocation.Hand);
        var sonar = Place(Sonar, CardLocation.Hand);
        var giga = Place(Giga, CardLocation.Hand);
        var ash = Place(Ash, CardLocation.Hand);
        MainPhase menu = Menu();
        penguin.ActionIndex[1] = 4;
        menu.SpecialSummonableCards.Add(penguin);
        Offer(menu, sonar, 8);
        Offer(menu, ocean, 3);
        MainPhaseAction action = _ai.OnSelectIdleCmd(menu);
        if (action.Action == MainPhaseAction.MainAction.Activate && action.Index == 3)
        {
            Move(ocean, CardLocation.SpellZone, 5);
            Chain(ocean);
            End();
            menu = Menu();
            menu.SpecialSummonableCards.Add(penguin);
            Offer(menu, sonar, 8);
            action = _ai.OnSelectIdleCmd(menu);
        }
        Check(action.Action == MainPhaseAction.MainAction.SpSummon && action.Index == 4,
            "drawn Giga favors Penguin before Sonar");
        Move(penguin, CardLocation.MonsterZone);
        penguin.Position = (int)CardPosition.FaceUpDefence;
        _duel.SummoningCards.Add(penguin);
        _ai.OnSpSummoned();
        _duel.SummoningCards.Clear();
        menu = Menu();
        Offer(menu, sonar, 1);
        if (ocean.Location == CardLocation.Hand) Offer(menu, ocean, 3);
        Offer(menu, penguin, 5, Penguin * 16 + 1);
        action = _ai.OnSelectIdleCmd(menu);
        Check(action.Action == MainPhaseAction.MainAction.Activate && action.Index == 5,
            "choose the Penguin ignition offer over the backup spell");
        Chain(penguin, Penguin * 16 + 1);
        Check(Pick(HintMsg.Discard, Bot.Hand.ToArray()) == giga, "pay Giga and preserve Sonar through interruption");
        Move(giga, CardLocation.Grave);
        var brionac = Bot.ExtraDeck.Single(c => c.Id == Brionac);
        Check(Pick(HintMsg.Confirm, brionac) == brionac, "reveal the offered Brionac");
        NegateFirstLink(Card(Ash, CardLocation.Grave, 1));
        menu = Menu();
        Offer(menu, sonar, 2);
        if (ocean.Location == CardLocation.Hand) Offer(menu, ocean, 6);
        action = _ai.OnSelectIdleCmd(menu);
        if (action.Action == MainPhaseAction.MainAction.Activate && action.Index == 6)
        {
            Move(ocean, CardLocation.SpellZone, 5);
            Chain(ocean);
            End();
            menu = Menu();
            Offer(menu, sonar, 2);
            action = _ai.OnSelectIdleCmd(menu);
        }
        Check(action.Action == MainPhaseAction.MainAction.Activate && action.Index == 2 && !_ai.HaveSelectedCards(),
            "Ash retires the expected Penguin search and admits the spare Sonar offer");
        Move(sonar, CardLocation.SpellZone);
        Chain(sonar);
        _duel.SolvingChainIndex = 1;
        var target = Card(Dragon);
        Check(Pick(HintMsg.AddToHand, Card(Jelly), target, Card(Kraken)) == target,
            "Sonar replaces the negated Dragon search instead of assuming it succeeded");
        var dragon = Place(Dragon, CardLocation.Hand);
        End();
        Move(sonar, CardLocation.Grave);
        Check(ocean.Location == CardLocation.SpellZone, "the reduced Normal Summon has an active Ocean");
        typeof(ClientCard).GetProperty("Level").SetValue(dragon, 4);
        dragon.ActionIndex[0] = 3;
        menu = Menu();
        menu.SummonableCards.Add(dragon);
        action = _ai.OnSelectIdleCmd(menu);
        Check(action.Action == MainPhaseAction.MainAction.Summon && action.Index == 3 && Bot.Graveyard.Contains(giga),
            "use the reduced Normal Summon with the original cost still paid");
    }

    private void PreserveBackupSearch()
    {
        Place(Ocean, CardLocation.SpellZone, 5);
        var penguin = Place(Penguin, CardLocation.MonsterZone);
        var tachyon = Place(Tachyon, CardLocation.Hand);
        var giga = Place(Giga, CardLocation.Hand);
        var imperm = Place(Imperm, CardLocation.Hand);
        Check(_ai.OnSelectEffectYn(penguin, Penguin * 16 + 1), "Penguin can pay Giga with a backup search in hand");
        Chain(penguin, Penguin * 16 + 1);
        Check(Pick(HintMsg.Discard, tachyon, giga, imperm) == giga,
            "discard Giga even with Seventh Tachyon listed first");
        Move(giga, CardLocation.Grave);
        Check(Pick(HintMsg.Confirm, Bot.ExtraDeck.Single(c => c.Id == Brionac)).Id == Brionac,
            "reveal Brionac after paying Giga");
        NegateFirstLink(Card(Ash, CardLocation.Grave, 1));
        MainPhase menu = Menu();
        Offer(menu, tachyon, 5);
        MainPhaseAction action = _ai.OnSelectIdleCmd(menu);
        Check(action.Action == MainPhaseAction.MainAction.Activate && action.Index == 5 && Bot.Graveyard.Contains(giga),
            "use the retained Tachyon after Ash with the discard still paid");
        Move(tachyon, CardLocation.SpellZone);
        Chain(tachyon);
        Check(Pick(HintMsg.Confirm, Bot.ExtraDeck.Where(c => c.Id != Brionac).ToArray()).Id == DarkArk,
            "choose the Rank 5 reveal after Penguin fails");
        _duel.SolvingChainIndex = 1;
        var dragon = Place(Dragon, CardLocation.Hand);
        Check(Pick(HintMsg.ToDeck, dragon, imperm) == imperm,
            "top-deck an available card without returning the only Dragon");
        End();
    }

    private void InterruptedTachyon()
    {
        var ocean = Place(Ocean, CardLocation.Hand);
        var penguin = Place(Penguin, CardLocation.Hand, 1);
        var tachyon = Place(Tachyon, CardLocation.Hand, 2);
        var giga = Place(Giga, CardLocation.Hand, 3);
        var imperm = Place(Imperm, CardLocation.Hand, 4);
        var menu = Menu();
        menu.SummonableCards.Add(penguin);
        menu.SpecialSummonableCards.Add(penguin);
        Offer(menu, ocean, 0);
        Offer(menu, tachyon, 1);
        var action = _ai.OnSelectIdleCmd(menu);
        Check(action.Action == MainPhaseAction.MainAction.Activate && action.Index == 0,
            "establish Ocean before choosing between Tachyon and Penguin");
        Move(ocean, CardLocation.SpellZone, 5);
        Chain(ocean);
        End();
        typeof(ClientCard).GetProperty("Level").SetValue(penguin, 1);
        typeof(ClientCard).GetProperty("Level").SetValue(giga, 4);
        giga.ActionIndex[0] = 1;
        menu = Menu();
        menu.SummonableCards.Add(penguin);
        menu.SummonableCards.Add(giga);
        menu.SpecialSummonableCards.Add(penguin);
        Offer(menu, tachyon, 0);
        action = _ai.OnSelectIdleCmd(menu);
        Check(action.Action == MainPhaseAction.MainAction.Activate && action.Index == 0,
            "use Seventh Tachyon before committing Penguin");
        Move(tachyon, CardLocation.SpellZone);
        Chain(tachyon);
        Check(Pick(HintMsg.Confirm, Bot.ExtraDeck.Where(c => c.Id != Brionac).ToArray()).Id == DarkArk,
            "reveal C101 for Dragon before Ash");
        NegateFirstLink(Card(Ash, CardLocation.Grave, 1));
        Move(tachyon, CardLocation.Grave);
        menu = Menu();
        menu.SummonableCards.Add(penguin);
        menu.SummonableCards.Add(giga);
        menu.SpecialSummonableCards.Add(penguin);
        action = _ai.OnSelectIdleCmd(menu);
        Check(action.Action == MainPhaseAction.MainAction.SpSummon && action.Index == 0
            && Bot.Hand.SequenceEqual(new[] { penguin, giga, imperm }) && !_ai.HaveSelectedCards(),
            "Ash skips Tachyon's add and top-deck, leaving Penguin and its discard available");
        Move(penguin, CardLocation.MonsterZone, 2);
        penguin.Position = (int)CardPosition.FaceUpDefence;
        _duel.SummoningCards.Add(penguin);
        _ai.OnSpSummoned();
        _duel.SummoningCards.Clear();
        menu = Menu();
        menu.SummonableCards.Add(giga);
        Offer(menu, penguin, 0, Penguin * 16 + 1);
        action = _ai.OnSelectIdleCmd(menu);
        Check(action.Action == MainPhaseAction.MainAction.Activate && action.Index == 0,
            "recover through Penguin instead of Normal Summoning Giga");
        Chain(penguin, Penguin * 16 + 1);
        Check(Pick(HintMsg.Discard, giga, imperm) == giga, "pay Giga only for Penguin after Tachyon fails");
        Move(giga, CardLocation.Grave);
        Check(Pick(HintMsg.Confirm, Bot.ExtraDeck.Single(c => c.Id == Brionac)).Id == Brionac,
            "reveal Brionac after the discard");
        _duel.SolvingChainIndex = 1;
        Check(Pick(HintMsg.AddToHand, Card(Dragon), Card(Dragon), Card(Dragon)).Id == Dragon,
            "obtain Dragon through the resolving Penguin");
        var dragon = Place(Dragon, CardLocation.Hand);
        typeof(ClientCard).GetProperty("Level").SetValue(dragon, 4);
        Check(_ai.OnSelectYesNo(Penguin * 16 + 2), "turn Penguin face down after the successful search");
        penguin.Position = (int)CardPosition.FaceDownDefence;
        End();
        menu = Menu();
        menu.SummonableCards.Add(dragon);
        action = _ai.OnSelectIdleCmd(menu);
        Check(action.Action == MainPhaseAction.MainAction.Summon && Bot.Graveyard.Contains(giga)
            && Bot.Hand.Contains(imperm), "Normal Summon reduced Dragon with Impermanence retained");
    }

    private void SearchLock(bool negated)
    {
        Place(Ocean, CardLocation.SpellZone, 5);
        var dragon = Place(Dragon, CardLocation.Hand);
        var sonar = Place(Sonar, CardLocation.Hand);
        typeof(ClientCard).GetProperty("Level").SetValue(dragon, 4);
        Chain(Card(Droll, CardLocation.Grave, 1));
        End(negated);
        var menu = Menu();
        Offer(menu, sonar, 7);
        dragon.ActionIndex[0] = 2;
        menu.SummonableCards.Add(dragon);
        var action = _ai.OnSelectIdleCmd(menu);
        if (negated)
            Check(action.Action == MainPhaseAction.MainAction.Activate && action.Index == 7,
                "negated Droll keeps the Sonar line above a direct Normal Summon");
        else
            Check(action.Action == MainPhaseAction.MainAction.Summon && action.Index == 2,
                "resolved Droll favors the direct Normal Summon over Sonar");
    }

    private void ResourceLimits()
    {
        var penguin = Place(Penguin, CardLocation.MonsterZone);
        Place(Ash, CardLocation.Hand);
        for (int i = 0; i < 3; ++i) Place(Dragon, CardLocation.Grave);
        Check(!_ai.OnSelectEffectYn(penguin, Penguin * 16 + 1) && !_ai.HaveSelectedCards(),
            "decline a Penguin discard after all three Dragon targets are exhausted");
    }

    private void ChooseSupport(bool backrow, bool valley = false)
    {
        // Isolate the planner's first-turn recovery bonus in a synthetic loaded position.
        if (valley) OpposingField(Valley.Active);
        var jelly = Place(Jelly, CardLocation.MonsterZone);
        var dragon = Place(Dragon, CardLocation.Hand);
        Place(Ash, CardLocation.Hand);
        Place(Ash, CardLocation.Hand);
        Place(backrow ? Imperm : Ash, CardLocation.Hand);
        var menu = Menu();
        Offer(menu, jelly, 9, Jelly * 16);
        var action = _ai.OnSelectIdleCmd(menu);
        Check(action.Action == MainPhaseAction.MainAction.Activate && action.Index == 9,
            "use the offered Jellyfish ignition effect");
        Chain(jelly, Jelly * 16);
        var cost = Card(Ocean);
        Check(Pick(HintMsg.ToGrave, cost) == cost, "choose the offered deck Ocean");
        Place(Ocean, CardLocation.Grave);
        _duel.SolvingChainIndex = 1;
        Check(Pick(HintMsg.SpSummon, dragon) == dragon, "summon the real hand Dragon");
        Move(dragon, CardLocation.MonsterZone, 1);
        End();
        menu = Menu();
        Offer(menu, dragon, 1);
        action = _ai.OnSelectIdleCmd(menu);
        Check(action.Action == MainPhaseAction.MainAction.Activate && action.Index == 1, "obtain support after the paid summon");
        Chain(dragon);
        _duel.SolvingChainIndex = 1;
        var ocean = Card(Ocean);
        var attack = Card(Stealth);
        bool delay = backrow && !valley;
        Check(Pick(HintMsg.AddToHand, attack, Card(Reef), ocean, Card(SeaII)) == (delay ? attack : ocean),
            delay ? "delay recovery through Attack with Impermanence available" : "seek immediate Ocean without live recovery and cover");
        End();
    }

    private void JellyfishOpening()
    {
        ClientCard dragon = Place(Dragon, CardLocation.Hand);
        ClientCard jelly = Place(Jelly, CardLocation.Hand);
        ClientCard ocean = Place(Ocean, CardLocation.SpellZone, 5);
        var main = _duel.MainPhase;
        jelly.ActionIndex[0] = 3;
        main.SummonableCards.Add(dragon);
        main.SummonableCards.Add(jelly);
        MainPhaseAction action = _ai.OnSelectIdleCmd(main);
        Check(action.Action == MainPhaseAction.MainAction.Summon && action.Index == 3, "Jellyfish leads over reduced Dragon");
        Bot.Hand.Remove(jelly);
        Bot.MonsterZone[0] = jelly;
        jelly.Location = CardLocation.MonsterZone;
        Check(_ai.OnSelectEffectYn(jelly, Jelly * 16), "accept Jellyfish hand summon");
        Chain(jelly, Jelly * 16);
        ClientCard cost = Card(Ocean);
        Check(Pick(HintMsg.ToGrave, ocean, cost) == cost, "send a deck Ocean and preserve the active field");
        Chain(Card(MaxxC, CardLocation.Grave, 1));
        _duel.SolvingChainIndex = 1;
        Check(Pick(HintMsg.SpSummon, Card(Whale, CardLocation.Hand), dragon) == dragon, "resolving link outranks newest link");
        End();
    }

    private enum LastUmi
    {
        NormalAvailable, DrollResolved, NoSeaII, FullBackrow, SearchSpent,
        SearchSeaII, HeldSeaIIUnderDroll, ImpermAfterCost
    }

    private void ReplaceLastUmi(int field, LastUmi scenario)
    {
        _duel.Turn = 9;
        _ai.OnNewTurn();
        _ai.OnNewPhase();
        var umi = Place(field, CardLocation.SpellZone, field == Ocean ? 5 : 0);
        while (Bot.HasInDeck(Ocean)) Place(Ocean, CardLocation.Grave);
        if (scenario == LastUmi.NoSeaII)
            while (Bot.HasInDeck(SeaII)) Place(SeaII, CardLocation.Grave);
        if (scenario == LastUmi.FullBackrow)
            for (int i = 0; i < 5; ++i)
                Place(i < 3 ? Imperm : 24224830, CardLocation.SpellZone, i).Position = (int)CardPosition.FaceDownDefence;
        if (scenario == LastUmi.SearchSpent)
        {
            var previous = Place(Dragon, CardLocation.MonsterZone, 1);
            Chain(previous);
            NegateFirstLink(Card(Ash, CardLocation.Grave, 1));
            Move(previous, CardLocation.Grave);
        }
        bool held = scenario == LastUmi.HeldSeaIIUnderDroll;
        var replacement = held ? Place(SeaII, CardLocation.Hand) : null;
        if (held || scenario == LastUmi.DrollResolved)
        {
            Chain(Card(Droll, CardLocation.Grave, 1));
            End();
        }
        var dragon = Place(Dragon, CardLocation.Hand);
        var jelly = Place(Jelly, CardLocation.MonsterZone);
        if (field == Ocean)
        {
            typeof(ClientCard).GetProperty("Level").SetValue(dragon, 4);
            typeof(ClientCard).GetProperty("Level").SetValue(jelly, 3);
            typeof(ClientCard).GetProperty("Attack").SetValue(jelly, jelly.Data.Attack + 200);
        }
        var menu = Menu();
        if (scenario == LastUmi.NormalAvailable)
        {
            dragon.ActionIndex[0] = 3;
            menu.SummonableCards.Add(dragon);
        }
        else
        {
            _duel.LastSummonPlayer = 0;
            _duel.SummoningCards.Add(jelly);
            _ai.OnSummoning();
            _duel.SummoningCards.Clear();
        }
        Offer(menu, jelly, 5, Jelly * 16);
        var action = _ai.OnSelectIdleCmd(menu);
        string label = " with " + umi.Name + " and " + scenario;
        if (scenario == LastUmi.NormalAvailable)
        {
            Check(action.Action == MainPhaseAction.MainAction.Summon && action.Index == 3 && !_ai.HaveSelectedCards(),
                "keep the field for a reduced Normal Summon" + label);
            return;
        }
        if (!held && scenario != LastUmi.SearchSeaII && scenario != LastUmi.ImpermAfterCost)
        {
            Check(action.Action == MainPhaseAction.MainAction.ToEndPhase && !_ai.HaveSelectedCards(),
                "hold the sole Umi without a live replacement" + label);
            return;
        }
        Check(action.Action == MainPhaseAction.MainAction.Activate && action.Index == 5,
            "use Jellyfish after the Normal Summon" + label);
        Chain(jelly, Jelly * 16);
        Check(Pick(HintMsg.ToGrave, umi) == umi, "send the offered face-up Umi as cost" + label);
        Move(umi, CardLocation.Grave);
        typeof(ClientCard).GetProperty("Level").SetValue(dragon, 5);
        typeof(ClientCard).GetProperty("Level").SetValue(jelly, 4);
        typeof(ClientCard).GetProperty("Attack").SetValue(jelly, jelly.Data.Attack);
        if (scenario == LastUmi.ImpermAfterCost)
        {
            var imperm = Card(Imperm, CardLocation.SpellZone, 1);
            _duel.Fields[1].SpellZone[0] = imperm;
            Chain(imperm);
            _duel.CurrentChainInfo[1].Targets.Add(jelly);
            _duel.ChainTargets.Add(jelly);
            _duel.SolvingChainIndex = 2;
            _duel.NegatedChainIndexList.Add(1);
            typeof(ClientCard).GetProperty("Disabled").SetValue(jelly, 1);
            _ai.OnChainSolved(2);
            End();
            _duel.ChainTargets.Clear();
            Check(Bot.Graveyard.Contains(umi) && Bot.Hand.Contains(dragon) && !Bot.HasInHand(SeaII)
                && !_ai.HaveSelectedCards(), "Imperm leaves the paid Umi in the graveyard and Dragon in hand");
            return;
        }
        _duel.SolvingChainIndex = 1;
        Check(Pick(HintMsg.SpSummon, dragon) == dragon, "deploy the hand Dragon" + label);
        Move(dragon, CardLocation.MonsterZone, 1);
        _duel.SummoningCards.Add(dragon);
        _ai.OnSpSummoned();
        _duel.SummoningCards.Clear();
        End();
        if (!held)
        {
            menu = Menu();
            Offer(menu, dragon, 7);
            action = _ai.OnSelectIdleCmd(menu);
            Check(action.Action == MainPhaseAction.MainAction.Activate && action.Index == 7,
                "activate the new Dragon's search" + label);
            Chain(dragon);
            _duel.SolvingChainIndex = 1;
            var sea = Card(SeaII);
            Check(Pick(HintMsg.AddToHand, Card(Stealth), Card(Reef), sea) == sea,
                "replace Umi immediately instead of taking delayed protection" + label);
            replacement = Place(SeaII, CardLocation.Hand);
            End();
        }
        menu = Menu();
        Offer(menu, replacement, 9);
        action = _ai.OnSelectIdleCmd(menu);
        Check(action.Action == MainPhaseAction.MainAction.Activate && action.Index == 9
            && Bot.Graveyard.Contains(umi) && !_ai.HaveSelectedCards(), "activate the replacement Sea Stealth II" + label);
    }

    private void NoJellyfishLine(int lockCard)
    {
        Place(Ocean, CardLocation.SpellZone, 5);
        var dragon = Place(Dragon, CardLocation.Hand);
        var jelly = Place(Jelly, CardLocation.Hand);
        typeof(ClientCard).GetProperty("Level").SetValue(dragon, 4);
        typeof(ClientCard).GetProperty("Level").SetValue(jelly, 3);
        if (lockCard == Shifter)
        {
            Chain(Card(Shifter, CardLocation.Grave, 1));
            End();
        }
        else if (lockCard == FossilDyna)
            _duel.Fields[1].MonsterZone[0] = Card(FossilDyna, CardLocation.MonsterZone, 1);
        else
            _duel.Fields[1].SpellZone[0] = Card(SkillDrain, CardLocation.SpellZone, 1);
        var menu = Menu();
        jelly.ActionIndex[0] = 4;
        dragon.ActionIndex[0] = 7;
        menu.SummonableCards.Add(jelly);
        menu.SummonableCards.Add(dragon);
        var action = _ai.OnSelectIdleCmd(menu);
        Check(action.Action == MainPhaseAction.MainAction.Summon && action.Index == 7 && !_ai.HaveSelectedCards(),
            "prefer reduced Dragon over blocked Jellyfish line under " + NamedCard.Get(lockCard).Name);
    }

    private void BreakDyna()
    {
        _duel.Turn = 3;
        Bot.LifePoints = 500;
        _duel.Fields[1].LifePoints = 8000;
        _ai.OnNewTurn();
        _ai.OnNewPhase();
        Place(Ocean, CardLocation.SpellZone, 5);
        var dyna = Card(FossilDyna, CardLocation.MonsterZone, 1);
        _duel.Fields[1].MonsterZone[0] = dyna;
        var penguin = Place(Penguin, CardLocation.Hand);
        var kraken = Place(Kraken, CardLocation.Hand);
        var ash = Place(Ash, CardLocation.Hand);
        penguin.ActionIndex[0] = 0;
        kraken.ActionIndex[0] = 1;
        ash.ActionIndex[0] = 2;
        var menu = Menu();
        menu.CanBattlePhase = true;
        menu.SummonableCards.Add(penguin);
        menu.SummonableCards.Add(kraken);
        menu.SummonableCards.Add(ash);
        var action = _ai.OnSelectIdleCmd(menu);
        Check(action.Action == MainPhaseAction.MainAction.Summon && action.Index == 1 && !_ai.HaveSelectedCards(),
            "Normal Summon Kraken over Penguin when Fossil Dyna blocks Special Summons at 500 LP");
        Move(kraken, CardLocation.MonsterZone);
        typeof(ClientCard).GetProperty("Attack").SetValue(kraken, kraken.Data.Attack + 200);
        _duel.Phase = DuelPhase.BattleStart;
        _ai.OnNewPhase();
        var attack = _ai.Executor.OnSelectAttackTarget(kraken, new[] { dyna });
        Check(kraken.Attack > dyna.Attack && attack != null && attack.Action == BattlePhaseAction.BattleAction.Attack,
            "attack the offered Fossil Dyna with the Ocean-boosted Kraken");
    }

    private void ReefRemoval()
    {
        _duel.Player = 1;
        var ocean = Place(Ocean, CardLocation.SpellZone, 5);
        var reef = Place(Reef, CardLocation.SpellZone);
        reef.Position = (int)CardPosition.FaceDownDefence;
        Chain(Card(Cyclone, CardLocation.SpellZone, 1));
        _duel.CurrentChainInfo[0].Targets.Add(ocean);
        _duel.ChainTargets.Add(ocean);
        Check(_ai.OnSelectEffectYn(reef, 0), "spend the targeted Ocean on Reef before Cosmic Cyclone can banish it");
        Chain(reef);
        Check(Pick(HintMsg.ToGrave, ocean) == ocean, "use the offered targeted field as payment");
        Move(ocean, CardLocation.Grave);
        _duel.SolvingChainIndex = 2;
        var dragon = Card(Dragon);
        var jelly = Card(Jelly);
        var group = _ai.OnSelectCard(new[] { Card(Giga), jelly, dragon }, 1, 2, HintMsg.SpSummon, false);
        Check(group.SequenceEqual(new[] { dragon, jelly }), "Reef takes the two missing names after removal");
    }

    private enum Valley { Active, Disabled, Set }

    private void OpposingField(Valley state)
    {
        var field = state == Valley.Set
            ? new ClientCard(0, CardLocation.SpellZone, 5, (int)CardPosition.FaceDownDefence) { Controller = 1 }
            : Card(47355498, CardLocation.SpellZone, 1);
        field.Sequence = 5;
        if (state == Valley.Disabled) typeof(ClientCard).GetProperty("Disabled").SetValue(field, 1);
        _duel.Fields[1].SpellZone[5] = field;
    }

    private void ReefRecovery(Valley state, int field, int hand = 0, bool both = false)
    {
        _duel.Turn = 4;
        _duel.Player = 1;
        _duel.Phase = DuelPhase.Draw;
        _ai.OnNewTurn();
        _ai.OnNewPhase();
        OpposingField(state);
        var umi = Place(field, CardLocation.SpellZone, field == Ocean ? 5 : 2);
        var ocean = both ? Place(Ocean, CardLocation.SpellZone, 5) : null;
        var held = hand == 0 ? null : Place(hand, CardLocation.Hand);
        var trap = Place(Stealth, CardLocation.SpellZone);
        var reef = Place(Reef, CardLocation.SpellZone, 1);
        trap.Position = reef.Position = (int)CardPosition.FaceDownDefence;
        string label = " with opposing field " + state + ", Umi " + umi.Name + ", hand " + hand + ", both " + both;
        Check(_ai.OnSelectChain(new[] { reef, trap }, new[] { 0, 0 }, new[] { false, false }) == 1,
            "activate Stealth before Reef" + label);
        trap.Position = (int)CardPosition.FaceUpAttack;
        Chain(trap);
        int choice = _ai.OnSelectChain(new[] { reef }, new[] { 0 }, new[] { false });
        if (state == Valley.Active && !both && hand != Ocean)
        {
            Check(choice == -1 && !_ai.HaveSelectedCards(), "keep the last Umi under Necrovalley" + label);
            return;
        }
        Check(choice == 0, "chain Reef with a surviving or restorable Umi" + label);
        reef.Position = (int)CardPosition.FaceUpAttack;
        Chain(reef);
        var offers = both ? new[] { ocean, umi } : new[] { umi };
        Check(Pick(HintMsg.ToGrave, offers) == umi, "pay the offered Umi and preserve any active Ocean" + label);
        Move(umi, CardLocation.Grave);
        _duel.SolvingChainIndex = 2;
        _ai.OnChainSolved(2);
        _duel.SolvingChainIndex = 1;
        if (!both)
        {
            var live = state == Valley.Active ? held : umi;
            Check(_ai.OnSelectYesNo(Stealth * 16) && Pick(HintMsg.ToField, live) == live,
                "restore only from an available zone" + label);
        }
        End();
    }

    private void StealthRecovery(Valley state, int grave, bool full = false, bool handOcean = false)
    {
        _duel.Turn = 5;
        _ai.OnNewTurn();
        _ai.OnNewPhase();
        OpposingField(state);
        var trap = Place(Stealth, CardLocation.SpellZone);
        trap.Position = (int)CardPosition.FaceDownDefence;
        if (full)
            for (int i = 1; i < 5; ++i)
                Place(i < 4 ? Imperm : 24224830, CardLocation.SpellZone, i).Position = (int)CardPosition.FaceDownDefence;
        Place(grave, CardLocation.Grave);
        if (handOcean) Place(Ocean, CardLocation.Hand);
        bool live = handOcean || (state != Valley.Active && (grave == Ocean || !full));
        Check(_ai.OnSelectChain(new[] { trap }, new[] { 0 }, new[] { false }) == (live ? 0 : -1)
            && !_ai.HaveSelectedCards(), "check Stealth recovery with opposing field " + state
            + ", grave " + grave + ", full backrow " + full + ", hand Ocean " + handOcean);
    }

    private void SeaIIBlocker(int id, int life, bool expected, bool covered = false,
        bool valley = false, bool graveKraken = false, bool effectPrompt = false)
    {
        _duel.Turn = 4;
        _duel.Player = 1;
        _duel.Phase = DuelPhase.BattleStart;
        Bot.LifePoints = life;
        _ai.OnNewTurn();
        _ai.OnNewPhase();
        if (valley) OpposingField(Valley.Active);
        Opponent(89631139, 0);
        var sea = Place(SeaII, CardLocation.SpellZone);
        if (covered) Place(43797906, CardLocation.MonsterZone, 1).Position = (int)CardPosition.FaceUpDefence;
        var hand = id == 0 ? null : Place(id, CardLocation.Hand);
        var kraken = graveKraken ? Place(Kraken, CardLocation.Grave) : null;
        bool accept = effectPrompt ? _ai.OnSelectEffectYn(sea, SeaII * 16)
            : _ai.OnSelectChain(new[] { sea }, new[] { SeaII * 16 }, new[] { false }, 8) == 0;
        string label = " at " + life + " LP vs 3000 ATK, hand " + id + ", covered " + covered
            + ", grave Kraken " + graveKraken + ", Valley " + valley;
        Check(accept == expected && !_ai.HaveSelectedCards(), "evaluate the Sea Stealth II blocker" + label);
        if (!expected) return;
        Chain(sea, SeaII * 16);
        _duel.SolvingChainIndex = 1;
        // The script checks Necrovalley when selecting at resolution, after the trigger offer.
        var offered = graveKraken && !valley ? new[] { hand, kraken } : new[] { hand };
        var blocker = Pick(HintMsg.SpSummon, offered);
        Check(blocker == (graveKraken && !valley ? kraken : hand), "choose the live blocker" + label);
        if (blocker.Location == CardLocation.Grave) Bot.Graveyard.Remove(blocker);
        Move(blocker, CardLocation.MonsterZone);
        blocker.Position = (int)CardPosition.FaceUpDefence;
        End();
        Check(Bot.MonsterZone[0] == blocker && !Bot.Hand.Contains(blocker) && !_ai.HaveSelectedCards(),
            "finish the revival without a queued second summon" + label);
    }

    private void KrakenRevival()
    {
        _duel.Player = 1;
        _duel.Phase = DuelPhase.BattleStart;
        var sea = Place(SeaII, CardLocation.SpellZone);
        var trap = Place(Stealth, CardLocation.SpellZone, 1);
        var kraken = Place(Kraken, CardLocation.Grave);
        var attacker = Card(89631139, CardLocation.MonsterZone, 1);
        _duel.Fields[1].MonsterZone[0] = attacker;
        Check(_ai.OnSelectEffectYn(sea, SeaII * 16), "accept battle-start revival with Kraken in the graveyard");
        Chain(sea, SeaII * 16);
        _duel.SolvingChainIndex = 1;
        Check(Pick(HintMsg.SpSummon, kraken) == kraken, "accept the offered Kraken");
        Bot.Graveyard.Remove(kraken);
        Move(kraken, CardLocation.MonsterZone);
        kraken.Position = (int)CardPosition.FaceUpDefence;
        End();
        Check(!_ai.OnSelectEffectYn(trap, Stealth * 16 + 1), "keep the lone revived Kraken until the attack");
        _duel.Fields[1].BattlingMonster = attacker;
        Bot.BattlingMonster = kraken;
        Bot.UnderAttack = true;
        Check(_ai.OnSelectEffectYn(kraken, Kraken * 16 + 1), "return the revived Kraken to negate an attack");
    }

    private void ReplayAndLethal()
    {
        _duel.Turn = 3;
        _duel.Phase = DuelPhase.BattleStart;
        var dragon = Place(Dragon, CardLocation.MonsterZone);
        var jelly = Place(Jelly, CardLocation.MonsterZone, 1);
        Place(Ocean, CardLocation.SpellZone, 5);
        var enemy = _duel.Fields[1];
        var wall = Card(89631139, CardLocation.MonsterZone, 1);
        enemy.MonsterZone[0] = wall;
        Bot.BattlingMonster = dragon;
        Check(!_ai.OnSelectBattleReplay(), "decline a losing replay against the new defender");
        Place(Stealth, CardLocation.SpellZone);
        typeof(ClientCard).GetProperty("Level").SetValue(dragon, 4);
        Check(_ai.OnSelectBattleReplay(), "replay when Stealth destroys the defender using printed Level");
        enemy.MonsterZone[0] = null;
        enemy.LifePoints = dragon.Attack;
        dragon.CanDirectAttack = jelly.CanDirectAttack = true;
        dragon.ActionIndex[1] = 5;
        jelly.ActionIndex[1] = 2;
        var battle = _ai.Executor.OnBattle(new[] { jelly, dragon }, new ClientCard[0]);
        Check(battle != null && battle.Action == BattlePhaseAction.BattleAction.Attack && battle.Index == 5,
            "take an offered lethal attack before the weaker attacker");
        Bot.MonsterZone[0] = null;
        Check(!_ai.OnSelectBattleReplay(), "cancel a stale replay after removal of the attacker");
    }

    private void LegalColumns()
    {
        _duel.Fields[1].SpellZone[3] = new ClientCard(0, CardLocation.SpellZone, 3, (int)CardPosition.FaceDownDefence)
        {
            Controller = 1
        };
        Check(_ai.Executor.OnSelectPlace(Sonar, 0, CardLocation.SpellZone, 2 | 16) == 16,
            "use an offered column away from an unknown set backrow");
        Check(_ai.Executor.OnSelectPlace(Sonar, 0, CardLocation.SpellZone, 2) == 2,
            "honor the only remaining column");
    }

    private void EscapeDrain(int obstacle)
    {
        var enemy = _duel.Fields[1];
        enemy.SpellZone[0] = Card(SkillDrain, CardLocation.SpellZone, 1);
        var dragon = Place(Dragon, CardLocation.MonsterZone);
        var giga = Place(Giga, CardLocation.MonsterZone, 1);
        var jelly = Place(Jelly, CardLocation.MonsterZone, 2);
        typeof(ClientCard).GetProperty("Disabled").SetValue(dragon, 1);
        typeof(ClientCard).GetProperty("Disabled").SetValue(jelly, 1);
        var trap = Place(Stealth, CardLocation.SpellZone);
        if (obstacle == Stealth) trap.Position = (int)CardPosition.FaceDownDefence;
        if (obstacle != Ocean) Place(Ocean, CardLocation.SpellZone, 5);
        if (obstacle == IronWall) enemy.SpellZone[1] = Card(IronWall, CardLocation.SpellZone, 1);
        if (obstacle == Lancea)
        {
            Chain(Card(Lancea, CardLocation.Grave, 1), Lancea * 16 + 1);
            End();
        }
        if (obstacle == Giga)
        {
            Chain(trap, Stealth * 16 + 1);
            Move(giga, CardLocation.Removed);
            Bot.Banished.Add(giga);
            End();
        }
        var menu = Menu();
        Offer(menu, dragon, 5);
        var action = _ai.OnSelectIdleCmd(menu);
        if (obstacle != 0)
        {
            string reason = obstacle == Ocean ? "no Umi" : obstacle == Stealth ? "Attack is set" :
                obstacle == Giga ? "Attack has already banished a monster" : NamedCard.Get(obstacle).Name;
            Check(action.Action == MainPhaseAction.MainAction.ToEndPhase && !_ai.HaveSelectedCards(),
                "decline a disabled Dragon search with " + reason);
            return;
        }
        Check(action.Action == MainPhaseAction.MainAction.Activate && action.Index == 5,
            "attempt the disabled Dragon search with an available Stealth escape");
        Chain(dragon);
        int index = _ai.OnSelectChain(new[] { trap }, new[] { Stealth * 16 + 1 }, new[] { false });
        Check(index == 0, "chain the offered Stealth banish to Dragon");
        Chain(trap, Stealth * 16 + 1);
        Check(Pick(HintMsg.Remove, giga, jelly, dragon) == dragon, "banish the exact disabled searcher as cost");
        Move(dragon, CardLocation.Removed);
        Bot.Banished.Add(dragon);
        _duel.SolvingChainIndex = 2;
        _ai.OnChainSolved(2);
        _duel.SolvingChainIndex = 1;
        var reef = Card(Reef);
        Check(Pick(HintMsg.AddToHand, Card(Ocean), reef) == reef,
            "the first link still selects a legal support card after Dragon leaves the field");
        End();
    }

    private void PreserveNormalUnderMaxx()
    {
        Place(Ocean, CardLocation.SpellZone, 5);
        var dragon = Place(Dragon, CardLocation.Hand);
        var jelly = Place(Jelly, CardLocation.Hand);
        typeof(ClientCard).GetProperty("Level").SetValue(dragon, 4);
        typeof(ClientCard).GetProperty("Level").SetValue(jelly, 3);
        Chain(Card(MaxxC, CardLocation.Grave, 1));
        End();
        var menu = Menu();
        dragon.ActionIndex[0] = 2;
        menu.SummonableCards.Add(jelly);
        menu.SummonableCards.Add(dragon);
        var action = _ai.OnSelectIdleCmd(menu);
        Check(action.Action == MainPhaseAction.MainAction.Summon && action.Index == 2,
            "establish the lock by Normal Summon without feeding a resolved Maxx C");
    }

    private void Interruption()
    {
        ClientCard dragon = Place(Dragon, CardLocation.Hand);
        ClientCard jelly = Place(Jelly, CardLocation.MonsterZone);
        Place(Ocean, CardLocation.SpellZone, 5);
        Place(Ocean, CardLocation.Grave);
        Place(Ocean, CardLocation.Grave);
        Check(!_ai.OnSelectEffectYn(jelly, Jelly * 16), "do not pay the last Umi for Jellyfish");
        typeof(ClientCard).GetProperty("Disabled").SetValue(jelly, 1);
        Place(SeaII, CardLocation.SpellZone);
        Check(!_ai.OnSelectEffectYn(jelly, Jelly * 16) && !_ai.HaveSelectedCards(), "disabled Jellyfish leaves no queued cost");
        _duel.MainPhase.SummonableCards.Add(dragon);
        Check(_ai.OnSelectIdleCmd(_duel.MainPhase).Action == MainPhaseAction.MainAction.Summon, "available normal summon recovers after interruption");
        Chain(Card(Dragon, CardLocation.MonsterZone));
        _duel.SolvingChainIndex = 1;
        Check(Pick(HintMsg.AddToHand, Card(Reef), Card(SeaII), Card(Stealth)).Id == Stealth, "prioritize protection");
    }

    private void Searches()
    {
        Place(Ocean, CardLocation.SpellZone, 5);
        ClientCard penguin = Place(Penguin, CardLocation.Hand);
        ClientCard cost = Place(Giga, CardLocation.Hand);
        _duel.MainPhase.SpecialSummonableCards.Add(penguin);
        Check(_ai.OnSelectIdleCmd(_duel.MainPhase).Action == MainPhaseAction.MainAction.SpSummon, "Penguin finds missing Dragon under Ocean");
        Bot.Hand.Remove(penguin);
        Bot.MonsterZone[0] = penguin;
        penguin.Location = CardLocation.MonsterZone;
        Check(_ai.OnSelectEffectYn(penguin, Penguin * 16 + 1), "Penguin search accepted with a discard");
        Chain(penguin, Penguin * 16 + 1);
        Check(Pick(HintMsg.Discard, Card(Stealth, CardLocation.Hand), cost) == cost, "discard the Normal Monster before protection");
        Check(Pick(HintMsg.Confirm, Bot.ExtraDeck.Single(c => c.Id == Brionac)).Id == Brionac, "reveal Brionac");
        Bot.Hand.Remove(cost);
        cost.Location = CardLocation.Grave;
        Bot.Graveyard.Add(cost);
        Chain(Card(Ash, CardLocation.Grave, 1));
        End(true);
        ClientCard tachyon = Place(Tachyon, CardLocation.Hand);
        ClientCard spare = Place(Kraken, CardLocation.Hand);
        Check(_ai.OnSelectEffectYn(tachyon, 0), "Tachyon remains available after Ash");
        Chain(tachyon);
        Check(Pick(HintMsg.Confirm, Card(Ark, CardLocation.Extra), Card(DarkArk, CardLocation.Extra)).Id == DarkArk, "rank five after failed Penguin");
        _duel.SolvingChainIndex = 1;
        Check(Pick(HintMsg.AddToHand, Card(Giga), Card(Dragon)).Id == Dragon, "choose Dragon over Normal Monster");
        ClientCard dragon = Place(Dragon, CardLocation.Hand);
        Check(Pick(HintMsg.ToDeck, dragon, spare) == spare, "retain freshly searched Dragon");
        End();
        Chain(Card(Sonar, CardLocation.SpellZone));
        _duel.SolvingChainIndex = 1;
        Check(Pick(HintMsg.AddToHand, Card(Dragon), Card(Jelly)).Id == Jelly, "Sonar finds the missing partner");
        Check(_ai.OnSelectYesNo(Sonar * 16), "accept Sonar's offered free body");
        End();
        Chain(Card(Droll, CardLocation.Grave, 1));
        End();
        ClientCard sonar = Place(Sonar, CardLocation.Hand);
        Check(!_ai.OnSelectEffectYn(sonar, 0), "resolved Droll stops extra search");
        _duel.Turn++;
        _ai.OnNewTurn();
        Check(_ai.OnSelectEffectYn(sonar, 0), "search restriction resets next turn");
    }

    private void StealthReef()
    {
        _duel.Player = 1;
        ClientCard dragon = Place(Dragon, CardLocation.MonsterZone);
        ClientCard jelly = Place(Jelly, CardLocation.MonsterZone, 1);
        ClientCard ocean = Place(Ocean, CardLocation.SpellZone, 5);
        ClientCard trap = Place(Stealth, CardLocation.SpellZone);
        ClientCard reef = Place(Reef, CardLocation.SpellZone, 1);
        trap.Position = reef.Position = (int)CardPosition.FaceDownDefence;
        Check(!_ai.OnSelectEffectYn(reef, 0) && !_ai.HaveSelectedCards(), "do not lose the lone Umi to an unpaired Reef");
        Check(_ai.OnSelectEffectYn(trap, 0), "flip Sea Stealth Attack first");
        trap.Position = (int)CardPosition.FaceUpAttack;
        Chain(trap);
        Check(_ai.OnSelectEffectYn(reef, 0), "chain Reef to the trap activation");
        Chain(reef);
        Check(Pick(HintMsg.ToGrave, ocean) == ocean, "Reef pays with the field spell");
        Bot.SpellZone[5] = null;
        ocean.Location = CardLocation.Grave;
        Bot.Graveyard.Add(ocean);
        _duel.SolvingChainIndex = 2;
        ClientCard whale = Card(Whale), kraken = Card(Kraken);
        var picks = _ai.OnSelectCard(new[] { Card(Giga), Card(Dragon), kraken, whale, whale }, 1, 2, HintMsg.SpSummon, false);
        Check(picks.SequenceEqual(new[] { whale, kraken }), "Reef extends established board with distinct names");
        Check(_ai.OnSelectCard(new[] { Card(Giga), kraken }, 0, 1, HintMsg.SpSummon, true).Single() == kraken,
            "finishable subgroup still takes second reinforcement");
        _duel.SolvingChainIndex = 1;
        Check(_ai.OnSelectYesNo(Stealth * 16) && Pick(HintMsg.ToField, Card(Ocean, CardLocation.Hand), ocean) == ocean,
            "restore Ocean from GY using original resolving link");
        End();
        ocean.Location = CardLocation.SpellZone;
        Bot.Graveyard.Remove(ocean);
        Bot.SpellZone[5] = ocean;
        Check(!_ai.OnSelectEffectYn(trap, Stealth * 16 + 1), "no blind banish");
        Chain(Card(Veiler, CardLocation.Grave, 1));
        _duel.CurrentChainInfo[0].Targets.Add(dragon);
        Check(_ai.OnSelectEffectYn(jelly, Jelly * 16 + 1), "Jellyfish responds to opposing disruption");
        Check(_ai.OnSelectEffectYn(trap, Stealth * 16 + 1), "Stealth can evade a target");
        Chain(trap, Stealth * 16 + 1);
        Check(Pick(HintMsg.Remove, jelly, dragon) == dragon, "evade with threatened Dragon");
        Check(!_ai.OnSelectEffectYn(reef, 0), "banish effect cannot restore a paid field spell");
    }

    private void Battle()
    {
        var sea = Place(SeaII, CardLocation.SpellZone);
        var trap = Place(Stealth, CardLocation.SpellZone, 1);
        var dragon = Place(Dragon, CardLocation.MonsterZone);
        var whale = Place(Whale, CardLocation.MonsterZone, 1);
        _duel.Phase = DuelPhase.BattleStart;
        Chain(sea, SeaII * 16);
        _duel.SolvingChainIndex = 1;
        _ai.OnMove(whale, 0, (int)CardLocation.Grave, 0, (int)CardLocation.MonsterZone);
        End();
        _duel.Phase = DuelPhase.Battle;
        Check(_ai.OnSelectEffectYn(trap, Stealth * 16 + 1), "preserve a temporary revival before destruction");
        Chain(trap, Stealth * 16 + 1);
        Check(Pick(HintMsg.Remove, dragon, whale) == whale, "banish the temporary monster");
        End();
        _duel.Turn++;
        _ai.OnNewTurn();
        Check(!_ai.OnSelectEffectYn(trap, Stealth * 16 + 1), "temporary revival state resets");
        typeof(ClientCard).GetProperty("Level").SetValue(dragon, 4);
        ClientCard enemy = Card(89631139, CardLocation.MonsterZone, 1);
        Check(_ai.Executor.OnSelectAttackTarget(dragon, new[] { enemy }) != null, "Stealth checks printed level against larger attacker");
        dragon.CanDirectAttack = true;
        Check(_ai.Executor.OnSelectAttackTarget(dragon, new[] { enemy }) != null && _ai.OnSelectBattleDirectAttack(),
            "Whale prioritizes an offered direct attack");
        Chain(Card(Whale, CardLocation.Grave), Whale * 16 + 2);
        _duel.SolvingChainIndex = 1;
        Check(_ai.OnSelectOption(new[] { 1190, 1152 }) == 1 && _ai.OnSelectOption(new[] { 1152, 1190 }) == 0,
            "Whale chooses the offered special summon index");
    }

    private void BattleEscape()
    {
        _duel.Player = 1;
        // The native client retains BattleStart through the attack announcement.
        _duel.Phase = DuelPhase.BattleStart;
        Place(Ocean, CardLocation.SpellZone, 5);
        var trap = Place(Stealth, CardLocation.SpellZone);
        var jelly = Place(Jelly, CardLocation.MonsterZone);
        var enemy = _duel.Fields[1];
        enemy.MonsterZone[0] = enemy.BattlingMonster = Card(69247929, CardLocation.MonsterZone, 1);
        Bot.BattlingMonster = jelly;
        Bot.UnderAttack = true;
        Bot.LifePoints = enemy.BattlingMonster.Attack;
        Check(!_ai.OnSelectEffectYn(trap, Stealth * 16 + 1), "do not offer lethal direct-attack replay");
        var dragon = Place(Dragon, CardLocation.MonsterZone, 1);
        var other = Place(Giga, CardLocation.MonsterZone, 2);
        Bot.BattlingMonster = dragon;
        Check(!_ai.OnSelectEffectYn(trap, Stealth * 16 + 1), "leave printed Level 5 Dragon to destroy attacker");
        Bot.BattlingMonster = jelly;
        Check(_ai.OnSelectEffectYn(trap, Stealth * 16 + 1), "protect an attacked Jellyfish with Dragon behind it");
        Chain(trap, Stealth * 16 + 1);
        Check(Pick(HintMsg.Remove, other, dragon, jelly) == jelly, "banish attacked defender before spare bodies");
    }

    private void BattleStartRevival()
    {
        var sea = Place(SeaII, CardLocation.SpellZone);
        var trap = Place(Stealth, CardLocation.SpellZone, 1);
        var normal = Place(Giga, CardLocation.MonsterZone);
        _duel.Player = 1;
        _duel.Phase = DuelPhase.BattleStart;
        _duel.Fields[1].MonsterZone[0] = Card(69247929, CardLocation.MonsterZone, 1);
        Chain(sea, SeaII * 16);
        _duel.SolvingChainIndex = 1;
        _ai.OnMove(normal, 0, (int)CardLocation.Grave, 0, (int)CardLocation.MonsterZone);
        End();
        Check(!_ai.OnSelectEffectYn(trap, Stealth * 16 + 1), "keep the only blocker during opponent BattleStart");
        var dragon = Place(Dragon, CardLocation.MonsterZone, 1);
        Check(_ai.OnSelectEffectYn(trap, Stealth * 16 + 1), "save Sea Stealth II revival at BattleStart with Dragon present");
        Chain(trap, Stealth * 16 + 1);
        Check(Pick(HintMsg.Remove, dragon, normal) == normal, "choose the temporary Giga");
        _ai.OnMove(normal, 0, (int)CardLocation.MonsterZone, 0, (int)CardLocation.Removed);
        End();
        Check(!_ai.OnSelectEffectYn(trap, Stealth * 16 + 1), "spent revival state clears on movement");
    }

    private void SetReef()
    {
        Place(SeaII, CardLocation.SpellZone);
        Place(Stealth, CardLocation.SpellZone, 1);
        Place(10045474, CardLocation.SpellZone, 2).Position = (int)CardPosition.FaceDownDefence;
        Place(24224830, CardLocation.SpellZone, 3).Position = (int)CardPosition.FaceDownDefence;
        var main = _duel.MainPhase;
        main.CanEndPhase = true;
        main.SpellSetableCards.Add(Place(Reef, CardLocation.Hand));
        Check(_ai.OnSelectIdleCmd(main).Action == MainPhaseAction.MainAction.SetSpell,
            "set Dark Reef in fifth zone alongside Sea Stealth II");
    }

    private void NumberAfterRemoval()
    {
        var enemy = Card(89631139, CardLocation.MonsterZone, 1);
        enemy.IsSpecialSummoned = true;
        _duel.Fields[1].MonsterZone[0] = enemy;
        var keeper = Place(Dragon, CardLocation.MonsterZone);
        var spare1 = Place(Dragon, CardLocation.MonsterZone, 1);
        var normal = Place(Giga, CardLocation.MonsterZone, 2);
        var main = _duel.MainPhase;
        main.CanEndPhase = true;
        main.SpecialSummonableCards.Add(Bot.ExtraDeck.Single(c => c.Id == DarkArk));
        Check(_ai.OnSelectIdleCmd(main).Action == MainPhaseAction.MainAction.ToEndPhase && !_ai.HaveSelectedCards(),
            "decline Rank 5 when all three bodies include the last useful Dragon");
        var spare2 = Place(Dragon, CardLocation.MonsterZone, 3);
        Check(_ai.OnSelectIdleCmd(main).Action == MainPhaseAction.MainAction.SpSummon, "Rank 5 with three surplus bodies");
        var materials = _ai.OnSelectCard(new[] { keeper, spare1, normal, spare2 }, 3, 3, HintMsg.XyzMaterial, false);
        Check(materials.Count == 3 && !materials.Contains(keeper), "retain a Dragon when choosing materials");
    }

    private void DefensiveChoices()
    {
        Place(Ocean, CardLocation.SpellZone, 5);
        var dragon = Place(Dragon, CardLocation.MonsterZone);
        var kraken = Place(Kraken, CardLocation.Hand);
        var boss = Card(89631139, CardLocation.MonsterZone, 1);
        _duel.Fields[1].MonsterZone[0] = boss;
        Check(!_ai.OnSelectEffectYn(kraken, Kraken * 16), "do not bounce the only Dragon for Kraken");
        var normal = Place(Giga, CardLocation.MonsterZone, 1);
        Check(_ai.OnSelectEffectYn(kraken, Kraken * 16), "accept Kraken with a spare Normal Monster");
        Chain(kraken, Kraken * 16);
        Check(Pick(HintMsg.ReturnToHand, dragon, normal) == normal, "Kraken preserves the lock");
        var unknown = new ClientCard(0, CardLocation.MonsterZone, 1, (int)CardPosition.FaceDownDefence) { Controller = 1 };
        Check(Pick(HintMsg.Destroy, unknown, boss) == boss, "choose public threat from offered targets");
        End();
        Chain(Card(Tachyon, CardLocation.SpellZone));
        Check(Pick(HintMsg.Confirm, Card(DarkArk, CardLocation.Extra), Card(Ark, CardLocation.Extra)).Id == Ark,
            "Rank 4 reveal with Dragon already present");
        _duel.SolvingChainIndex = 1;
        Check(Pick(HintMsg.AddToHand, Card(Kraken), Card(Jelly)).Id == Jelly, "choose the Rank 4 Jellyfish");
    }

    private ClientCard Opponent(int id, int slot, bool defense = false)
    {
        var card = Card(id, CardLocation.MonsterZone, 1);
        card.Sequence = slot;
        if (defense)
            card.Position = (int)CardPosition.FaceUpDefence;
        _duel.Fields[1].MonsterZone[slot] = card;
        return card;
    }

    private void SingleUmiReef(bool warrior, bool sea, bool negated)
    {
        _duel.Player = 1;
        _duel.Turn = warrior ? 3 : 6;
        _duel.Phase = DuelPhase.BattleStart;
        Bot.LifePoints = warrior ? 5600 : 3000;
        _ai.OnNewTurn();
        _ai.OnNewPhase();
        var umi = Place(sea ? SeaII : Ocean, CardLocation.SpellZone, sea ? 2 : 5);
        var reef = Place(Reef, CardLocation.SpellZone, 1);
        reef.Position = (int)CardPosition.FaceDownDefence;
        int choice;
        if (warrior)
        {
            var atlantis = Place(43797906, CardLocation.MonsterZone, 2);
            typeof(ClientCard).GetProperty("Attack").SetValue(atlantis, 2100);
            var called = Place(24224830, CardLocation.SpellZone, 3);
            called.Position = (int)CardPosition.FaceDownDefence;
            _duel.Fields[1].Graveyard.Add(Card(20001443, CardLocation.Grave, 1));
            Opponent(56495148, 0, true);
            Opponent(47710198, 1);
            Opponent(69248256, 2);
            Opponent(56495147, 3);
            choice = _ai.OnSelectChain(new[] { reef, called }, new[] { 0, 0 }, new[] { false, false }, 8);
        }
        else
        {
            Place(Stealth, CardLocation.SpellZone);
            Opponent(70636044, 0);
            Opponent(15291624, 1);
            Opponent(7894706, 2);
            Opponent(59138498, 3);
            Opponent(96345184, 4, true);
            choice = _ai.OnSelectChain(new[] { reef }, new[] { 0 }, new[] { false }, 8);
        }
        string label = " with " + NamedCard.Get(umi.Id).Name + (warrior ? " and Warrior" : " on an empty monster field");
        Check(choice == 0, "use the sole Umi for Reef before outnumbered defenders take damage" + label);
        reef.Position = (int)CardPosition.FaceUpAttack;
        Chain(reef);
        Check(Pick(HintMsg.ToGrave, umi) == umi, "send the offered Umi as cost" + label);
        Move(umi, CardLocation.Grave);
        if (negated)
        {
            NegateFirstLink(Card(Ash, CardLocation.Grave, 1));
            Check(Bot.Graveyard.Contains(umi) && !_ai.HaveSelectedCards(), "a stopped Reef leaves its cost paid and no queued summon");
            return;
        }
        _duel.SolvingChainIndex = 1;
        var whale = Card(Whale);
        var kraken = Card(Kraken);
        var normal = Card(Giga);
        var first = _ai.OnSelectCard(new[] { Card(Dragon), Card(Jelly), normal, kraken, whale }, 1, 1, HintMsg.SpSummon, false);
        var second = _ai.OnSelectCard(new[] { normal, Card(Dragon), kraken, Card(Jelly) }, 0, 1, HintMsg.SpSummon, true);
        Check(first.Single() == whale && second.Single() == kraken, "split Reef prompts choose Whale then Kraken" + label);
        Place(Whale, CardLocation.MonsterZone).Position = (int)CardPosition.FaceUpDefence;
        Place(Kraken, CardLocation.MonsterZone, 1).Position = (int)CardPosition.FaceUpDefence;
        Check(_ai.OnSelectYesNo(Reef * 16) && Pick(HintMsg.SpSummon, normal) == normal,
            "accept the separate offered Giga Gagagigo reinforcement" + label);
    }

    private void HoldReef(int keeper)
    {
        _duel.Player = 1;
        _duel.Turn = 4;
        _duel.Phase = DuelPhase.BattleStart;
        Bot.LifePoints = keeper != 0 ? 2000 : 6001;
        _ai.OnNewTurn();
        _ai.OnNewPhase();
        Place(Ocean, CardLocation.SpellZone, 5);
        var reef = Place(Reef, CardLocation.SpellZone, 1);
        reef.Position = (int)CardPosition.FaceDownDefence;
        if (keeper != 0)
            Place(keeper, CardLocation.MonsterZone);
        if (keeper == Giga)
            Place(Stealth, CardLocation.SpellZone);
        Opponent(89631139, 0);
        // A WATER attacker can coexist with one non-WATER under Kairyu-Shin.
        Opponent(43793530, 1);
        Check(_ai.OnSelectChain(new[] { reef }, new[] { 0 }, new[] { false }, 8) == -1 && !_ai.HaveSelectedCards(),
            "hold the sole Umi without a new emergency or with a protected defender " + keeper);
    }

    private void LastBlocker(int life, bool duplicate, bool offered)
    {
        _duel.Turn = 9;
        Bot.LifePoints = life;
        _duel.Fields[1].LifePoints = 6400;
        _ai.OnNewTurn();
        _ai.OnNewPhase();
        Opponent(93490857, 0, true);
        Opponent(56495148, 1, true);
        var boss = Opponent(96633955, 2);
        typeof(ClientCard).GetProperty("Attack").SetValue(boss, 3200);
        Place(81275309, CardLocation.Hand);
        var menu = Menu();
        menu.CanBattlePhase = true;
        for (int i = 0; i < (duplicate ? 2 : 1); ++i)
        {
            var ash = Place(Ash, CardLocation.Hand, i + 1);
            ash.ActionIndex[0] = ash.ActionIndex[3] = i;
            if (offered)
            {
                menu.SummonableCards.Add(ash);
                menu.MonsterSetableCards.Add(ash);
            }
        }
        var action = _ai.OnSelectIdleCmd(menu);
        bool needed = offered && life <= boss.Attack;
        Check((needed ? action.Action == MainPhaseAction.MainAction.SetMonster && action.Index >= 0
            && action.Index < menu.MonsterSetableCards.Count : action.Action == MainPhaseAction.MainAction.ToEndPhase)
            && !_ai.HaveSelectedCards(), "set an offered Ash only against visible lethal, LP " + life + ", offered " + offered);
    }

    private void LateReef(int timing, int life, bool direct, bool answer)
    {
        _duel.Player = 1;
        _duel.Turn = 8;
        _duel.Phase = DuelPhase.BattleStart;
        Bot.LifePoints = life;
        _ai.OnNewTurn();
        _ai.OnNewPhase();
        Place(Stealth, CardLocation.SpellZone);
        Place(Ocean, CardLocation.SpellZone, 5);
        var reef = Place(Reef, CardLocation.SpellZone, 1);
        reef.Position = (int)CardPosition.FaceDownDefence;
        var enemy = Opponent(7894706, 0);
        // Opposing monsters do not get an Attacked flag from our battle menu.
        if (direct)
        {
            Bot.UnderAttack = true;
            _duel.Fields[1].BattlingMonster = enemy;
        }
        int choice = _ai.OnSelectChain(new[] { reef }, new[] { 0 }, new[] { false }, timing);
        Check(choice == (answer ? 0 : -1) && !_ai.HaveSelectedCards(),
            "spend Ocean during battle only for a live emergency, timing " + timing + ", LP " + life);
    }

    private void StealthIdentity(bool disabled)
    {
        _duel.Turn = 3;
        _duel.Phase = DuelPhase.BattleStart;
        var dragon = Place(Dragon, CardLocation.MonsterZone);
        var sea = Place(SeaII, CardLocation.SpellZone);
        Place(Stealth, CardLocation.SpellZone, 1);
        if (disabled)
            typeof(ClientCard).GetProperty("Disabled").SetValue(sea, 1);
        Opponent(89631139, 0);
        Bot.BattlingMonster = dragon;
        Check(_ai.OnSelectBattleReplay() == !disabled,
            "only live Sea Stealth II supports the printed-Level battle effect, disabled " + disabled);
    }

    private void ChengyingBattle(bool disabled, bool grave, bool alternative, bool direct, int obstacle = 0)
    {
        _duel.Turn = 3;
        _duel.Phase = DuelPhase.BattleStart;
        Bot.LifePoints = 5250;
        var enemy = _duel.Fields[1];
        enemy.LifePoints = direct ? 1800 : 8000;
        _ai.OnNewTurn();
        _ai.OnNewPhase();
        Place(Ocean, CardLocation.SpellZone, 5);
        Place(Stealth, CardLocation.SpellZone);
        var dragon = Place(Dragon, CardLocation.MonsterZone);
        typeof(ClientCard).GetProperty("Level").SetValue(dragon, 4);
        typeof(ClientCard).GetProperty("Attack").SetValue(dragon, disabled ? 2200 : 1800);
        var boss = Opponent(96633955, 2);
        typeof(ClientCard).GetProperty("Attack").SetValue(boss, disabled ? 3200 : 3600);
        if (disabled)
            typeof(ClientCard).GetProperty("Disabled").SetValue(boss, 1);
        if (grave)
            foreach (int id in new[] { Imperm, 55273560, 56495147, 20001443, 93490856 })
                enemy.Graveyard.Add(Card(id, CardLocation.Grave, 1));
        if (obstacle == Lancea)
        {
            Chain(Card(Lancea, CardLocation.Grave, 1), Lancea * 16 + 1);
            End();
        }
        else if (obstacle != 0)
            enemy.SpellZone[obstacle == IronWall ? 0 : 5] = Card(obstacle, CardLocation.SpellZone, 1);
        string state = " with replacement cost " + grave + ", disabled " + disabled + " and lock " + obstacle;
        if (alternative)
        {
            var token = Opponent(56495148, 1, true);
            var baronne = Opponent(84815190, 3);
            var choice = _ai.Executor.OnSelectAttackTarget(dragon, new[] { boss, baronne, token });
            Check(choice != null && Pick(HintMsg.AttackTarget, token, boss, baronne) == baronne,
                "use Sea Stealth Attack on the alternative without a destruction replacement");
        }
        else if (direct)
        {
            dragon.CanDirectAttack = true;
            Check(_ai.Executor.OnSelectAttackTarget(dragon, new[] { boss }) != null && _ai.OnSelectBattleDirectAttack(),
                "take an offered direct lethal past Chengying");
        }
        else
        {
            bool attack = disabled || !grave || obstacle != 0;
            Check((_ai.Executor.OnSelectAttackTarget(dragon, new[] { boss }) != null) == attack,
                "assess Chengying before attacking" + state);
            Bot.BattlingMonster = dragon;
            Check(_ai.OnSelectBattleReplay() == attack, "recheck Chengying at replay" + state);
        }
    }

    private void KeepKraken(bool otherDefender, bool pending)
    {
        _duel.Player = 1;
        _duel.Turn = 2;
        _duel.Phase = DuelPhase.BattleStart;
        Bot.LifePoints = 8000;
        _ai.OnNewTurn();
        _ai.OnNewPhase();
        Place(Ocean, CardLocation.SpellZone, 5);
        var trap = Place(Stealth, CardLocation.SpellZone);
        var kraken = Place(Kraken, CardLocation.MonsterZone);
        var defender = otherDefender ? Place(Jelly, CardLocation.MonsterZone, 1) : kraken;
        _duel.Fields[1].BattlingMonster = Opponent(89631139, 0);
        Bot.BattlingMonster = defender;
        Bot.UnderAttack = true;
        if (pending)
        {
            Check(_ai.OnSelectEffectYn(kraken, Kraken * 16 + 1), "return Kraken to negate an opposing attack");
            Chain(kraken, Kraken * 16 + 1);
        }
        int choice = _ai.OnSelectChain(new[] { trap }, new[] { Stealth * 16 + 1 }, new[] { false }, pending ? 0 : 4096);
        if (pending)
        {
            Check(choice == -1 && !_ai.HaveSelectedCards(), "keep the defender in place until Kraken returns, other defender " + otherDefender);
            End();
        }
        else
        {
            Check(choice == 0, "protect the losing defender when no Kraken return is pending");
            Chain(trap, Stealth * 16 + 1);
            Check(Pick(HintMsg.Remove, defender) == defender, "pay with the defender offered to Sea Stealth Attack");
        }
    }

    private void ProtectedBattle(int bossId, bool disabled, bool weaken, bool alternative)
    {
        _duel.Turn = 5;
        _duel.Phase = DuelPhase.BattleStart;
        Bot.LifePoints = 5550;
        _duel.Fields[1].LifePoints = weaken ? 150 : 8000;
        _ai.OnNewTurn();
        _ai.OnNewPhase();
        Place(Ocean, CardLocation.SpellZone, 5);
        Place(Stealth, CardLocation.SpellZone);
        var attacker = Place(weaken || bossId == 55410871 ? Giga : 81275309, CardLocation.MonsterZone);
        typeof(ClientCard).GetProperty("Attack").SetValue(attacker, attacker.Attack + 200);
        typeof(ClientCard).GetProperty("Level").SetValue(attacker, attacker.Level - 1);
        var boss = Opponent(bossId, 0);
        if (disabled)
            typeof(ClientCard).GetProperty("Disabled").SetValue(boss, 1);
        if (weaken)
            typeof(ClientCard).GetProperty("Attack").SetValue(boss, 2500);
        if (alternative)
        {
            var other = Opponent(89631139, 1);
            Check(_ai.Executor.OnSelectAttackTarget(attacker, new[] { boss, other }) != null
                && Pick(HintMsg.AttackTarget, boss, other) == other,
                "prefer the unprotected defender to " + boss.Name);
            return;
        }
        bool attack = disabled || weaken;
        Check((_ai.Executor.OnSelectAttackTarget(attacker, new[] { boss }) != null) == attack,
            "compare real battle power against " + boss.Name + ", disabled " + disabled + ", weakened " + weaken);
        Bot.BattlingMonster = attacker;
        Check(_ai.OnSelectBattleReplay() == attack,
            "reassess " + boss.Name + " on replay, disabled " + disabled + ", weakened " + weaken);
    }

    private void ContestedKraken(bool targetKraken, bool otherDefender)
    {
        _duel.Player = 1;
        _duel.Turn = 4;
        _duel.Phase = DuelPhase.BattleStart;
        Bot.LifePoints = 7300;
        _ai.OnNewTurn();
        _ai.OnNewPhase();
        Place(Ocean, CardLocation.SpellZone, 5);
        var trap = Place(Stealth, CardLocation.SpellZone);
        var kraken = Place(Kraken, CardLocation.MonsterZone);
        var jelly = Place(Jelly, CardLocation.MonsterZone, 1);
        typeof(ClientCard).GetProperty("Attack").SetValue(jelly, 1600);
        var enemy = Opponent(7894706, 0);
        _duel.Fields[1].BattlingMonster = enemy;
        Bot.BattlingMonster = otherDefender ? jelly : kraken;
        Bot.UnderAttack = true;
        Chain(kraken, Kraken * 16 + 1);
        Chain(enemy, 7894706 * 16);
        var target = targetKraken ? kraken : jelly;
        _duel.CurrentChainInfo[1].Targets.Add(target);
        _duel.ChainTargets.Add(target);
        var choice = _ai.OnSelectChain(new[] { trap }, new[] { Stealth * 16 + 1 }, new[] { false }, 0);
        if (targetKraken && otherDefender)
        {
            Check(choice == 0, "protect a different losing defender if Chaotic Phantasmal targets the pending Kraken");
            Chain(trap, Stealth * 16 + 1);
            Check(Pick(HintMsg.Remove, kraken, jelly) == jelly, "banish the threatened Jellyfish instead of the returning Kraken");
        }
        else
            Check(choice == -1 && !_ai.HaveSelectedCards(), "hold Stealth without a distinct defender to save, target Kraken " + targetKraken);
    }

    private void ReefThreshold(int lp, int defenders, bool two, bool expected)
    {
        _duel.Player = 1;
        _duel.Turn = 4;
        _duel.Phase = DuelPhase.BattleStart;
        Bot.LifePoints = lp;
        _ai.OnNewTurn();
        _ai.OnNewPhase();
        Place(Ocean, CardLocation.SpellZone, 5);
        var reef = Place(Reef, CardLocation.SpellZone, 1);
        reef.Position = (int)CardPosition.FaceDownDefence;
        if (two)
            Place(SeaII, CardLocation.SpellZone, 2);
        for (int i = 0; i < defenders; i++)
        {
            var warrior = Place(43797906, CardLocation.MonsterZone, i);
            typeof(ClientCard).GetProperty("Attack").SetValue(warrior, 2100);
            typeof(ClientCard).GetProperty("Defense").SetValue(warrior, 1400);
            typeof(ClientCard).GetProperty("Level").SetValue(warrior, 3);
        }
        Opponent(89631139, 0);
        Opponent(89631139, 1);
        int choice = _ai.OnSelectChain(new[] { reef }, new[] { 0 }, new[] { false }, 8);
        string label = "LP " + lp + " Warrior count " + defenders + " two Umi " + two
            + " projected battle damage " + (6000 - defenders * 2100)
            + " Reef index " + choice + " expected " + (expected ? 0 : -1);
        Check(choice == (expected ? 0 : -1), label);
    }

    private void ThreatenBackrow(int id, ClientCard target, int slot)
    {
        var enemy = _duel.Fields[1];
        var threat = Card(id, CardLocation.SpellZone, 1);
        threat.Sequence = slot;
        enemy.SpellZone[slot] = threat;
        Chain(threat);
        if (id == Cyclone) enemy.LifePoints -= 1000;
        else enemy.Graveyard.Add(Card(Ash, CardLocation.Grave, 1));
        _duel.CurrentChainInfo.Last().Targets.Add(target);
        _duel.ChainTargets.Add(target);
    }

    private void BackrowResponse(int cycloneTarget, int breakTarget, bool reefOffered = false, bool reverse = false)
    {
        _duel.Player = 1;
        _duel.Turn = 4;
        _duel.Phase = DuelPhase.BattleStart;
        Bot.LifePoints = breakTarget == 0 ? 3000 : 8000;
        _duel.Fields[1].LifePoints = 8000;
        _ai.OnNewTurn();
        _ai.OnNewPhase();
        Opponent(89631139, 0);
        var warrior = Place(43797906, CardLocation.MonsterZone);
        typeof(ClientCard).GetProperty("Attack").SetValue(warrior, 2100);
        var ocean = Place(Ocean, CardLocation.SpellZone, 5);
        var trap = Place(Stealth, CardLocation.SpellZone);
        var offers = new List<ClientCard> { trap };
        var descs = new List<int> { Stealth * 16 + 1 };
        ClientCard reef = null, sea = null;
        if (reefOffered)
        {
            reef = Place(Reef, CardLocation.SpellZone, 1);
            reef.Position = (int)CardPosition.FaceDownDefence;
            offers.Insert(reverse ? 0 : 1, reef);
            descs.Insert(reverse ? 0 : 1, 0);
            if (reverse) sea = Place(SeaII, CardLocation.SpellZone, 2);
        }
        var destroy = breakTarget == Ocean ? ocean : trap;
        if (reverse && breakTarget != 0) ThreatenBackrow(4178474, destroy, 1);
        if (cycloneTarget != 0) ThreatenBackrow(Cyclone, cycloneTarget == Ocean ? ocean : trap, 0);
        if (!reverse && breakTarget != 0) ThreatenBackrow(4178474, destroy, 1);
        int choice = _ai.OnSelectChain(offers, descs, offers.Select(c => false).ToArray(), 0);
        string label = " with Cyclone on " + cycloneTarget + ", Break on " + breakTarget + ", reversed " + reverse;
        if (breakTarget != 0 && breakTarget != cycloneTarget)
        {
            Check(choice == offers.IndexOf(trap), "protect a distinct destruction target" + label);
            Chain(trap, Stealth * 16 + 1);
            Check(Pick(HintMsg.Remove, warrior) == warrior, "pay with the offered Warrior" + label);
        }
        else if (reefOffered)
        {
            Check(choice == offers.IndexOf(reef), "use Reef before Cyclone banishes Ocean" + label);
            reef.Position = (int)CardPosition.FaceUpAttack;
            Chain(reef);
            var payments = sea == null ? new[] { ocean } : new[] { sea, ocean };
            Check(Pick(HintMsg.ToGrave, payments) == ocean && !_ai.HaveSelectedCards(),
                "send the targeted Ocean and retain the blocker" + label);
        }
        else
            Check(choice == -1 && !_ai.HaveSelectedCards(), "hold Stealth against banishment" + label);
    }

    private void PendingSeaII(int cycloneTarget)
    {
        // The observed Turn 5 activation offered Reef and Stealth's banish.
        // Only Ocean was payable before Sea Stealth II acquired the Umi name.
        _duel.Turn = 5;
        Bot.LifePoints = 8000;
        _duel.Fields[1].LifePoints = 3150;
        _ai.OnNewTurn();
        _ai.OnNewPhase();
        Place(Penguin, CardLocation.Hand);
        Place(Penguin, CardLocation.Hand, 1);
        Place(Tachyon, CardLocation.Grave);
        var ocean = Place(Ocean, CardLocation.SpellZone, 5);
        var trap = Place(Stealth, CardLocation.SpellZone);
        Place(Imperm, CardLocation.SpellZone, 1).Position = (int)CardPosition.FaceDownDefence;
        var reef = Place(Reef, CardLocation.SpellZone, 2);
        reef.Position = (int)CardPosition.FaceDownDefence;
        var giga = Place(Giga, CardLocation.MonsterZone, 1);
        var dragon = Place(Dragon, CardLocation.MonsterZone, 2);
        foreach (var monster in new[] { giga, dragon })
        {
            typeof(ClientCard).GetProperty("Attack").SetValue(monster, monster.Data.Attack + 200);
            typeof(ClientCard).GetProperty("Level").SetValue(monster, 4);
        }
        var sea = Place(SeaII, CardLocation.Hand, 2);
        Move(sea, CardLocation.SpellZone, 3);
        Chain(sea);
        if (cycloneTarget != 0)
            ThreatenBackrow(Cyclone, cycloneTarget == Ocean ? ocean : sea, 0);
        var offers = new[] { reef, trap };
        var descs = new[] { 0, Stealth * 16 + 1 };
        var forced = new[] { false, false };
        int choice = _ai.OnSelectChain(offers, descs, forced, 0);
        if (cycloneTarget == Ocean)
        {
            Check(choice == 0, "chain Reef when Cyclone threatens the already active Ocean");
            reef.Position = (int)CardPosition.FaceUpAttack;
            Chain(reef);
            Check(Pick(HintMsg.ToGrave, ocean) == ocean, "pay with the only legal targeted Ocean");
            return;
        }
        Check(choice == -1 && !_ai.HaveSelectedCards(), "wait for Sea Stealth II to resolve before paying Reef");
        if (cycloneTarget == SeaII)
        {
            _duel.SolvingChainIndex = 2;
            Move(sea, CardLocation.Removed);
            Bot.Banished.Add(sea);
            _ai.OnChainSolved(2);
        }
        End();
        _duel.ChainTargets.Clear();
        choice = _ai.OnSelectChain(offers, descs, forced, 0);
        if (cycloneTarget == SeaII)
        {
            Check(choice == -1 && !_ai.HaveSelectedCards(), "keep the lone Ocean after Cyclone removes the pending copy");
            return;
        }
        Check(choice == 0, "accept Reef on a fresh offer after Sea Stealth II resolves");
        reef.Position = (int)CardPosition.FaceUpAttack;
        Chain(reef);
        Check(Pick(HintMsg.ToGrave, ocean, sea) == sea, "pay with resolved Sea Stealth II to retain Ocean's bonus");
    }

    private void BreakDuringKraken(int targetId, bool spare = true, bool reverse = false, bool negated = false,
        int life = 5600, bool second = false, bool covered = false)
    {
        _duel.Player = 1;
        _duel.Turn = 4;
        _duel.Phase = second ? DuelPhase.BattleStep : DuelPhase.BattleStart;
        Bot.LifePoints = life;
        _ai.OnNewTurn();
        _ai.OnNewPhase();
        var ocean = Place(Ocean, CardLocation.SpellZone, 5);
        var trap = Place(Stealth, CardLocation.SpellZone);
        var kraken = Place(Kraken, CardLocation.MonsterZone);
        var warrior = spare ? Place(43797906, CardLocation.MonsterZone, 1) : null;
        var blocker = covered ? Place(Jelly, CardLocation.MonsterZone, 2) : null;
        if (blocker != null) blocker.Position = (int)CardPosition.FaceUpDefence;
        foreach (var monster in Bot.GetFaceupMonsters())
        {
            typeof(ClientCard).GetProperty("Attack").SetValue(monster, monster.Data.Attack + 200);
            typeof(ClientCard).GetProperty("Level").SetValue(monster, monster.Data.Level - 1);
        }
        _duel.Fields[1].BattlingMonster = Opponent(89631139, 0);
        var next = second ? Opponent(89631139, 1) : null;
        Bot.BattlingMonster = warrior ?? kraken;
        Bot.UnderAttack = true;
        ClientCard target = warrior;
        if (targetId == Ocean) target = ocean;
        if (targetId == Stealth) target = trap;
        if (targetId == Imperm)
        {
            target = Place(Imperm, CardLocation.SpellZone, 1);
            target.Position = (int)CardPosition.FaceDownDefence;
        }
        if (targetId == SeaII)
        {
            target = Card(SeaII, CardLocation.SpellZone, 1);
            target.Sequence = 1;
            _duel.Fields[1].SpellZone[1] = target;
        }
        Check(_ai.OnSelectEffectYn(kraken, Kraken * 16 + 1), "offer Kraken's attack negate before Raigeki Break");
        Chain(kraken, Kraken * 16 + 1);
        var removal = Card(4178474, CardLocation.SpellZone, 1);
        _duel.Fields[1].SpellZone[0] = removal;
        Chain(removal);
        _duel.Fields[1].Graveyard.Add(Card(Ash, CardLocation.Grave, 1));
        _duel.CurrentChainInfo[1].Targets.Add(target);
        _duel.ChainTargets.Add(target);
        // A defensive snapshot check only. No mid-resolution offer is assumed.
        if (negated) _duel.NegatedChainIndexList.Add(2);
        int choice = _ai.OnSelectChain(new[] { trap }, new[] { Stealth * 16 + 1 }, new[] { false }, 0);
        string label = " against Break targeting " + target.Name + ", spare " + spare + ", negated " + negated
            + ", LP " + life + ", second attacker " + second + ", covered " + covered;
        if (!spare || negated || target.Controller != 0 || target.IsFacedown())
        {
            Check(choice == -1 && !_ai.HaveSelectedCards(), "hold Stealth and preserve the pending Kraken" + label);
            return;
        }
        if (next != null && life <= 3000 && !covered && (target == ocean || target == trap))
        {
            Check(choice == -1 && !_ai.HaveSelectedCards(), "keep the last blocker when a direct hit would be lethal" + label);
            _duel.SolvingChainIndex = 2;
            Move(target, CardLocation.Grave);
            if (target == ocean) typeof(ClientCard).GetProperty("Attack").SetValue(warrior, warrior.Data.Attack);
            _ai.OnChainSolved(2);
            _duel.SolvingChainIndex = 1;
            Move(kraken, CardLocation.Hand);
            Bot.Hand.Add(kraken);
            End();
            int remaining = life - (next.Attack - warrior.Attack);
            Check(Bot.GetMonsterCount() == 1 && Bot.MonsterZone[1] == warrior && Bot.Hand.Contains(kraken)
                && remaining == life - (target == ocean ? 1100 : 900) && remaining > 0,
                "Warrior absorbs the second attack with " + remaining + " LP left" + label);
            return;
        }
        Check(choice == 0, "protect the threatened card while Kraken negates the attack" + label);
        Chain(trap, Stealth * 16 + 1);
        var payment = covered ? new[] { blocker, kraken, warrior }
            : reverse ? new[] { warrior, kraken } : new[] { kraken, warrior };
        Check(Pick(HintMsg.Remove, payment) == warrior && !_ai.HaveSelectedCards(),
            "banish Warrior and keep Kraken for its return" + label);
    }

    private void SpecialSummoned(ClientCard monster)
    {
        _duel.SummoningCards.Add(monster);
        _ai.OnSpSummoned();
        _duel.SummoningCards.Clear();
    }

    private void FifthSummon(bool keepJelly, int partner)
    {
        _duel.Turn = 9;
        _ai.OnNewTurn();
        _ai.OnNewPhase();
        Place(Ocean, CardLocation.SpellZone, 5);
        var enemy = Opponent(Giga, 0);
        var penguin = Place(Penguin, CardLocation.MonsterZone);
        SpecialSummoned(penguin);
        var jelly = Place(Jelly, CardLocation.MonsterZone, 1);
        _duel.LastSummonPlayer = 0;
        _duel.SummoningCards.Add(jelly);
        _ai.OnSummoning();
        _duel.SummoningCards.Clear();
        var body = Place(partner, CardLocation.Hand);
        Chain(jelly, Jelly * 16);
        Place(Ocean, CardLocation.Grave);
        _duel.SolvingChainIndex = 1;
        Move(body, CardLocation.MonsterZone, 2);
        SpecialSummoned(body);
        End();
        var sonar = Place(Sonar, CardLocation.SpellZone);
        Chain(sonar);
        _duel.SolvingChainIndex = 1;
        var kraken = Place(Kraken, CardLocation.Hand);
        SpecialSummoned(Place(Giga, CardLocation.MonsterZone, 3));
        End();
        Move(sonar, CardLocation.Grave);
        // Kraken is the fifth summon. Its return and destruction finish before Nibiru can activate.
        Chain(kraken, Kraken * 16);
        _duel.SolvingChainIndex = 1;
        Move(kraken, CardLocation.MonsterZone, 4);
        SpecialSummoned(kraken);
        var returned = keepJelly ? penguin : jelly;
        Move(returned, CardLocation.Hand);
        Bot.Hand.Add(returned);
        _duel.Fields[1].MonsterZone[0] = null;
        enemy.Location = CardLocation.Grave;
        _duel.Fields[1].Graveyard.Add(enemy);
        End();
    }

    private void NibiruResponse(bool keepJelly, bool reverse, int partner = Dragon)
    {
        const int nibiru = 27204311;
        var trap = Place(Stealth, CardLocation.SpellZone, 1);
        FifthSummon(keepJelly, partner);
        var desc = Stealth * 16 + 1;
        Check(_ai.OnSelectChain(new[] { trap }, new[] { desc }, new[] { false }, 0) == -1,
            "five summons alone do not justify a Stealth payment");
        Chain(Card(nibiru, CardLocation.Hand, 1), nibiru * 16);
        if (keepJelly)
        {
            var jelly = Bot.MonsterZone[1];
            var offers = reverse ? new[] { jelly, trap } : new[] { trap, jelly };
            int choice = _ai.OnSelectChain(offers, offers.Select(c => c.Id * 16 + 1).ToArray(), new[] { false, false }, 0);
            Check(choice == Array.IndexOf(offers, jelly), "prefer the live Jellyfish negate to banishing a WATER");
            Chain(jelly, Jelly * 16 + 1);
            Check(_ai.OnSelectChain(new[] { trap }, new[] { desc }, new[] { false }, 0) == -1
                && !_ai.HaveSelectedCards(), "hold Stealth while Jellyfish answers Nibiru");
            _duel.SolvingChainIndex = 2;
            _duel.NegatedChainIndexList.Add(1);
            Check(_ai.OnSelectYesNo(Jelly * 16 + 2), "take the offered Jellyfish boost after negating Nibiru");
            _ai.OnChainSolved(2);
            End();
            Check(_ai.OnSelectChain(new[] { trap }, new[] { desc }, new[] { false }, 0) == -1,
                "retire the Nibiru response after the chain");
            return;
        }
        Check(_ai.OnSelectChain(new[] { trap }, new[] { desc }, new[] { false }, 0) == 0,
            "use Stealth to save a WATER when Jellyfish has returned to hand");
        Chain(trap, desc);
        var cards = Bot.GetFaceupMonsters().ToArray();
        if (reverse) Array.Reverse(cards);
        var saved = Pick(HintMsg.Remove, cards);
        Check(saved == Bot.MonsterZone[2] && !_ai.HaveSelectedCards(),
            "banish the threatened " + NamedCard.Get(partner).Name + " before Nibiru releases the field");
        Move(saved, CardLocation.Removed);
        Bot.Banished.Add(saved);
        _duel.SolvingChainIndex = 2;
        _ai.OnChainSolved(2);
        _duel.SolvingChainIndex = 1;
        foreach (var other in Bot.GetFaceupMonsters().ToArray()) Move(other, CardLocation.Grave);
        End();
        Check(Bot.Banished.Contains(saved) && !Bot.Graveyard.Contains(saved) && !_ai.HaveSelectedCards(),
            "the saved card stays outside Nibiru's release group");
    }

    private void DelayReefForNibiru(bool keepJelly, bool imperm = false, bool ash = false)
    {
        var sea = Place(SeaII, CardLocation.SpellZone, 1);
        var reef = Place(Reef, CardLocation.SpellZone, 2);
        reef.Position = (int)CardPosition.FaceDownDefence;
        FifthSummon(keepJelly, keepJelly ? Whale : Dragon);
        var ocean = Bot.SpellZone[5];
        var rock = Card(27204311, CardLocation.Hand, 1);
        Chain(rock, rock.Id * 16);
        if (keepJelly)
        {
            var jelly = Bot.MonsterZone[1];
            Check(_ai.OnSelectChain(new[] { reef, jelly }, new[] { 0, Jelly * 16 + 1 }, new[] { false, false }, 0) == 1,
                "use Jellyfish before committing Reef to the Nibiru chain");
            Chain(jelly, Jelly * 16 + 1);
            if (imperm)
            {
                var negate = Card(Imperm, CardLocation.SpellZone, 1);
                _duel.Fields[1].SpellZone[0] = negate;
                Chain(negate);
                _duel.CurrentChainInfo[2].Targets.Add(jelly);
                _duel.ChainTargets.Add(jelly);
            }
        }
        string label = " with Jellyfish " + keepJelly + ", Imperm " + imperm + ", Ash " + ash;
        Check(_ai.OnSelectChain(new[] { reef }, new[] { 0 }, new[] { false }, 0) == -1
            && !_ai.HaveSelectedCards(), "hold Reef until Nibiru resolves" + label);
        if (imperm)
        {
            _duel.SolvingChainIndex = 3;
            typeof(ClientCard).GetProperty("Disabled").SetValue(Bot.MonsterZone[1], 1);
            _duel.NegatedChainIndexList.Add(2);
            _ai.OnChainSolved(3);
        }
        bool stopped = keepJelly && !imperm;
        if (keepJelly)
        {
            _duel.SolvingChainIndex = 2;
            if (stopped) _duel.NegatedChainIndexList.Add(1);
            _ai.OnChainSolved(2);
        }
        if (!stopped)
        {
            _duel.SolvingChainIndex = 1;
            var released = Bot.GetFaceupMonsters().ToArray();
            foreach (var other in released) Move(other, CardLocation.Grave);
            rock.Location = CardLocation.MonsterZone;
            _duel.Fields[1].MonsterZone[0] = rock;
            var token = Card(27204312, CardLocation.MonsterZone);
            typeof(ClientCard).GetProperty("Attack").SetValue(token, released.Sum(c => c.Data.Attack));
            typeof(ClientCard).GetProperty("Defense").SetValue(token, released.Sum(c => c.Data.Defense));
            Bot.MonsterZone[0] = token;
        }
        End();
        _duel.ChainTargets.Clear();
        Check(_ai.OnSelectChain(new[] { reef }, new[] { 0 }, new[] { false }, 0) == 0,
            "accept the fresh Reef offer after the chain" + label);
        reef.Position = (int)CardPosition.FaceUpAttack;
        Chain(reef);
        Check(Pick(HintMsg.ToGrave, ocean, sea) == sea, "pay Sea Stealth II and keep Ocean" + label);
        Move(sea, CardLocation.Grave);
        if (ash)
        {
            NegateFirstLink(Card(Ash, CardLocation.Grave, 1));
            Check(Bot.Graveyard.Contains(sea) && Bot.GetMonsterCount() == 1 && !_ai.HaveSelectedCards(),
                "Ash stops delayed Reef after payment, leaving only the token");
            return;
        }
        _duel.SolvingChainIndex = 1;
        var dragon = Card(Dragon);
        var replacement = Card(Jelly);
        Check(Pick(HintMsg.SpSummon, replacement, dragon) == dragon, "restore Dragon in the first open slot" + label);
        if (!stopped)
        {
            var offers = keepJelly ? new[] { replacement } : new[] { Card(Whale), replacement };
            Check(_ai.OnSelectCard(offers, 0, 1, HintMsg.SpSummon, true).Single() == replacement,
                "add Jellyfish on the second Reef prompt" + label);
        }
    }

    private void ProtectNibiruNegate(int answer = Imperm, int graveTarget = Jelly, bool negated = false)
    {
        const int called = 24224830, crow = 24508238;
        var trap = Place(Stealth, CardLocation.SpellZone, 1);
        var reef = Place(Reef, CardLocation.SpellZone, 2);
        reef.Position = (int)CardPosition.FaceDownDefence;
        Place(SeaII, CardLocation.SpellZone, 3);
        FifthSummon(true, Dragon);
        var jelly = Bot.MonsterZone[1];
        var target = answer == Imperm ? jelly : Place(graveTarget, CardLocation.Grave);
        if (graveTarget != Jelly) Place(Jelly, CardLocation.Grave);
        Chain(Card(27204311, CardLocation.Hand, 1), 27204311 * 16);
        Chain(jelly, Jelly * 16 + 1);
        var reply = Card(answer, answer == crow ? CardLocation.Hand : CardLocation.SpellZone, 1);
        if (answer != crow) _duel.Fields[1].SpellZone[0] = reply;
        Chain(reply);
        if (answer == crow)
        {
            reply.Location = CardLocation.Grave;
            _duel.Fields[1].Graveyard.Add(reply);
        }
        _duel.CurrentChainInfo[2].Targets.Add(target);
        _duel.ChainTargets.Add(target);
        // A negated link is a snapshot control, not an offer during resolution.
        if (negated) _duel.NegatedChainIndexList.Add(3);
        int choice = _ai.OnSelectChain(new[] { reef, trap }, new[] { 0, Stealth * 16 + 1 }, new[] { false, false }, 0);
        if (negated || answer == crow || graveTarget != Jelly)
        {
            Check(choice == -1 && !_ai.HaveSelectedCards(), "keep the Jellyfish negate through " + reply.Name
                + " targeting " + target.Name + ", negated " + negated);
            return;
        }
        Check(choice == 1, "chain Stealth to " + reply.Name + " threatening the pending Jellyfish negate");
        Chain(trap, Stealth * 16 + 1);
        var dragon = Bot.MonsterZone[2];
        var saved = Pick(HintMsg.Remove, Bot.MonsterZone[3], jelly, Bot.MonsterZone[4], dragon);
        Check(saved == (answer == called ? dragon : jelly), answer == called
            ? "save Kairyu-Shin when Called by the Grave will negate Jellyfish by name"
            : "banish the targeted Jellyfish so its negate can stop Nibiru");
    }

    private void RepeatedAttack(int attackerId, int life, bool protect, bool current = false, bool disabled = false,
        int defender = 0)
    {
        _duel.Player = 1;
        _duel.Turn = 4;
        _duel.Phase = DuelPhase.BattleStep;
        Bot.LifePoints = life;
        _ai.OnNewTurn();
        _ai.OnNewPhase();
        var ocean = Place(Ocean, CardLocation.SpellZone, 5);
        var trap = Place(Stealth, CardLocation.SpellZone);
        var kraken = Place(Kraken, CardLocation.MonsterZone);
        var warrior = Place(43797906, CardLocation.MonsterZone, 1);
        typeof(ClientCard).GetProperty("Attack").SetValue(warrior, warrior.Data.Attack + 200);
        var blocker = defender == 0 ? null : Place(defender, CardLocation.MonsterZone, 2);
        if (blocker != null)
        {
            blocker.Position = (int)(defender == Jelly ? CardPosition.FaceUpDefence : CardPosition.FaceDownDefence);
            if (blocker.IsFaceup()) typeof(ClientCard).GetProperty("Defense").SetValue(blocker, blocker.Data.Defense + 200);
        }
        var repeated = Opponent(attackerId, current ? 0 : 1);
        if (disabled) typeof(ClientCard).GetProperty("Disabled").SetValue(repeated, 1);
        _duel.Fields[1].BattlingMonster = current ? repeated : Opponent(89631139, 0);
        Bot.BattlingMonster = warrior;
        Bot.UnderAttack = true;
        Chain(kraken, Kraken * 16 + 1);
        ThreatenBackrow(4178474, ocean, 0);
        int choice = _ai.OnSelectChain(new[] { trap }, new[] { Stealth * 16 + 1 }, new[] { false }, 0);
        string label = " against " + repeated.Name + " at " + life + " LP, current " + current
            + ", disabled " + disabled + ", retained defender " + defender;
        Check(choice == (protect ? 0 : -1) && !_ai.HaveSelectedCards(),
            "count remaining attacks after Kraken stops the first strike" + label);
        if (!protect) return;
        Chain(trap, Stealth * 16 + 1);
        var payments = defender == Jelly ? new[] { blocker, kraken, warrior } : new[] { kraken, warrior };
        Check(Pick(HintMsg.Remove, payments) == warrior, "protect Ocean without spending Kraken" + label);
    }

    private void OjamaTrio()
    {
        // Ojama Trio gives three LIGHT tokens. Their destruction burns the previous controller for 300.
        for (int i = 0; i < 3; ++i)
        {
            var token = Card(29843092 + i, CardLocation.MonsterZone, 1);
            token.Controller = 0;
            token.Position = (int)CardPosition.FaceUpDefence;
            token.Sequence = i + 2;
            Bot.MonsterZone[token.Sequence] = token;
        }
    }

    private void PiercingAttack(int attackerId, int life, int payment, bool disabled = false, bool current = false)
    {
        const int spear = 31553716, marauder = 40225398, darkWitch = 35565537, celticGuardian = 91152256;
        bool trio = attackerId == spear || attackerId == marauder;
        _duel.Player = 1;
        _duel.Turn = 4;
        _duel.Phase = DuelPhase.BattleStep;
        Bot.LifePoints = life;
        _ai.OnNewTurn();
        _ai.OnNewPhase();
        var ocean = Place(Ocean, CardLocation.SpellZone, 5);
        var trap = Place(Stealth, CardLocation.SpellZone);
        var kraken = Place(Kraken, CardLocation.MonsterZone);
        var warrior = Place(43797906, CardLocation.MonsterZone, 1);
        typeof(ClientCard).GetProperty("Attack").SetValue(warrior, warrior.Data.Attack + 200);
        if (trio)
            OjamaTrio();
        else
        {
            var jelly = Place(Jelly, CardLocation.MonsterZone, 2);
            jelly.Position = (int)CardPosition.FaceUpDefence;
            typeof(ClientCard).GetProperty("Defense").SetValue(jelly, jelly.Data.Defense + 200);
        }
        var next = Opponent(attackerId, current ? 0 : 1);
        var first = current ? next : Opponent(attackerId == marauder ? celticGuardian : trio ? darkWitch : 89631139, 0);
        if (disabled) typeof(ClientCard).GetProperty("Disabled").SetValue(next, 1);
        _duel.Fields[1].BattlingMonster = first;
        Bot.BattlingMonster = trio ? Bot.MonsterZone[2] : warrior;
        Bot.UnderAttack = true;
        Chain(kraken, Kraken * 16 + 1);
        ThreatenBackrow(4178474, trio ? trap : ocean, 0);
        int choice = _ai.OnSelectChain(new[] { trap }, new[] { Stealth * 16 + 1 }, new[] { false }, 0);
        string label = " against " + next.Name + " at " + life + " LP, disabled " + disabled + ", current " + current;
        Check(choice == (payment == 0 ? -1 : 0) && !_ai.HaveSelectedCards(), "assess the remaining piercing attack" + label);
        if (payment != 0)
        {
            Chain(trap, Stealth * 16 + 1);
            var offers = trio ? new[] { kraken, warrior } : new[] { warrior, Bot.MonsterZone[2], kraken };
            Check(Pick(HintMsg.Remove, offers).Id == payment, "preserve a surviving defender" + label);
            return;
        }
        if (!trio) return;
        _duel.SolvingChainIndex = 2;
        Move(trap, CardLocation.Grave);
        _ai.OnChainSolved(2);
        _duel.SolvingChainIndex = 1;
        Move(kraken, CardLocation.Hand);
        Bot.Hand.Add(kraken);
        End();
        _duel.ChainTargets.Clear();
        Bot.BattlingMonster = _duel.Fields[1].BattlingMonster = null;
        Bot.UnderAttack = false;
        Check(_ai.OnSelectEffectYn(kraken, Kraken * 16), "retain Warrior to enable Kraken's hand effect" + label);
        Chain(kraken, Kraken * 16);
        Check(Pick(HintMsg.ReturnToHand, warrior) == warrior && Pick(HintMsg.Destroy, first, next) == next,
            "return Warrior to remove " + next.Name + " before the next attack");
    }

    private enum AttackHistory { Spent, SecondCopy, NextTurn, Revived, Replay }

    private void SpentAttack(AttackHistory history)
    {
        const int wyvern = 17663375, mataza = 22609617;
        _duel.Player = 1;
        _duel.Turn = 4;
        _duel.Phase = DuelPhase.BattleStart;
        Bot.LifePoints = 600;
        _ai.OnNewTurn();
        _ai.OnNewPhase();
        var ocean = Place(Ocean, CardLocation.SpellZone, 5);
        var trap = Place(Stealth, CardLocation.SpellZone);
        var kraken = Place(Kraken, CardLocation.MonsterZone);
        var warrior = Place(43797906, CardLocation.MonsterZone, 1);
        OjamaTrio();
        var enemy = _duel.Fields[1];
        var first = Opponent(history == AttackHistory.Replay ? mataza : wyvern, 0);
        var blueEyes = Opponent(89631139, 1);
        if (history == AttackHistory.SecondCopy) Opponent(wyvern, 2);
        enemy.BattlingMonster = first;
        Bot.BattlingMonster = Bot.MonsterZone[2];
        Bot.UnderAttack = true;
        _ai.OnAttack();
        // Wyvern prevents a monster response. Only the trap is offered here.
        Check(_ai.OnSelectChain(new[] { trap }, new[] { Stealth * 16 + 1 }, new[] { false }, 4096) == -1,
            "hold Stealth while the first attacker battles an Ojama Token, " + history);
        if (history == AttackHistory.Replay)
        {
            // Compulsory Evacuation Device removes the target. Replaying into another token
            // still uses only one of Mataza's two attacks.
            var bounce = enemy.SpellZone[1] = Card(94192409, CardLocation.SpellZone, 1);
            Chain(bounce);
            _duel.CurrentChainInfo[0].Targets.Add(Bot.BattlingMonster);
            _duel.SolvingChainIndex = 1;
            Move(Bot.BattlingMonster, (CardLocation)0);
            End();
            Bot.BattlingMonster = Bot.MonsterZone[3];
            _ai.OnAttack();
            Check(_ai.OnSelectChain(new[] { trap }, new[] { Stealth * 16 + 1 }, new[] { false }, 0) == -1,
                "hold Stealth through the replay against another token");
        }
        Bot.UnderAttack = false;
        Move(Bot.BattlingMonster, (CardLocation)0);
        Bot.LifePoints -= 300;
        Bot.BattlingMonster = enemy.BattlingMonster = null;
        if (history == AttackHistory.NextTurn)
        {
            _duel.Turn += 2;
            _ai.OnNewTurn();
            _ai.OnNewPhase();
        }
        if (history == AttackHistory.Revived)
        {
            enemy.MonsterZone[0] = null;
            first.Location = CardLocation.Grave;
            enemy.Graveyard.Add(first);
            _ai.OnMove(first, 1, (int)CardLocation.MonsterZone, 1, (int)CardLocation.Grave);
            enemy.Graveyard.Remove(first);
            first.Location = CardLocation.MonsterZone;
            enemy.MonsterZone[0] = first;
            _ai.OnMove(first, 1, (int)CardLocation.Grave, 1, (int)CardLocation.MonsterZone);
        }
        enemy.BattlingMonster = blueEyes;
        Bot.BattlingMonster = Bot.MonsterZone[4];
        Bot.UnderAttack = true;
        _ai.OnAttack();
        Check(_ai.OnSelectEffectYn(kraken, Kraken * 16 + 1), "return Kraken against Blue-Eyes, " + history);
        Chain(kraken, Kraken * 16 + 1);
        ThreatenBackrow(4178474, ocean, 0);
        int choice = _ai.OnSelectChain(new[] { trap }, new[] { Stealth * 16 + 1 }, new[] { false }, 0);
        Check(choice == (history == AttackHistory.Spent ? 0 : -1) && !_ai.HaveSelectedCards(),
            "shield Ocean only when no remaining attack can burn the last 300 LP, " + history);
        if (choice != 0) return;
        Chain(trap, Stealth * 16 + 1);
        Check(Pick(HintMsg.Remove, kraken, warrior) == warrior, "save Ocean after Wyvern's only attack");
    }

    private void WarriorReplay(int threat, int life, bool save, bool disabled = false)
    {
        _duel.Player = 1;
        _duel.Turn = 4;
        _duel.Phase = DuelPhase.BattleStart;
        Bot.LifePoints = life;
        _ai.OnNewTurn();
        _ai.OnNewPhase();
        Place(Ocean, CardLocation.SpellZone, 5);
        var trap = Place(Stealth, CardLocation.SpellZone);
        var warrior = Place(43797906, CardLocation.MonsterZone);
        typeof(ClientCard).GetProperty("Attack").SetValue(warrior, warrior.Data.Attack + 200);
        if (threat == 55410871) OjamaTrio();
        var attacker = Opponent(threat, 0);
        if (disabled) typeof(ClientCard).GetProperty("Disabled").SetValue(attacker, 1);
        _duel.Fields[1].BattlingMonster = attacker;
        Bot.BattlingMonster = warrior;
        Bot.UnderAttack = true;
        _ai.OnAttack();
        int choice = _ai.OnSelectChain(new[] { trap }, new[] { Stealth * 16 + 1 }, new[] { false }, 4096);
        string label = " against " + attacker.Name + " at " + life + " LP, disabled " + disabled;
        Check(choice == (save ? 0 : -1) && !_ai.HaveSelectedCards(), "compare the Warrior hit with a replay" + label);
        if (!save) return;
        Chain(trap, Stealth * 16 + 1);
        Check(Pick(HintMsg.Remove, warrior) == warrior, "banish the threatened Warrior" + label);
    }

    private void BattleRemoval(bool whale, int life, bool removeMarauder, int firstId = 89631139,
        bool reverse = false, bool grave = false, bool omitMarauder = false)
    {
        _duel.Player = 1;
        _duel.Turn = 4;
        _duel.Phase = DuelPhase.BattleStart;
        Bot.LifePoints = life;
        _ai.OnNewTurn();
        _ai.OnNewPhase();
        Place(Ocean, CardLocation.SpellZone, 5);
        OjamaTrio();
        var enemy = _duel.Fields[1];
        var first = Opponent(firstId, 0);
        var marauder = Opponent(40225398, 1);
        if (firstId == 96633955) typeof(ClientCard).GetProperty("Attack").SetValue(first, first.Data.Attack + 200);
        if (grave) enemy.Graveyard.Add(Card(Ash, CardLocation.Grave, 1));
        if (whale)
        {
            var source = Place(Whale, CardLocation.MonsterZone);
            typeof(ClientCard).GetProperty("Attack").SetValue(source, source.Data.Attack + 200);
            Check(_ai.OnSelectChain(new[] { source }, new[] { Whale * 16 + 1 }, new[] { false }, 8) == 0,
                "use Whale before either attacker moves");
            Chain(source, Whale * 16 + 1);
        }
        else
        {
            var source = Place(Kraken, CardLocation.MonsterZone);
            var warrior = Place(43797906, CardLocation.MonsterZone, 1);
            enemy.BattlingMonster = first;
            Bot.BattlingMonster = Bot.MonsterZone[2];
            Bot.UnderAttack = true;
            _ai.OnAttack();
            Chain(source, Kraken * 16 + 1);
            _duel.SolvingChainIndex = 1;
            Move(source, CardLocation.Hand);
            Bot.Hand.Add(source);
            End();
            Bot.BattlingMonster = enemy.BattlingMonster = null;
            Bot.UnderAttack = false;
            Check(_ai.OnSelectEffectYn(source, Kraken * 16), "use Kraken from hand after stopping the first attack");
            Chain(source, Kraken * 16);
            Check(Pick(HintMsg.ReturnToHand, warrior) == warrior, "return Warrior to destroy an opposing monster");
        }
        var offers = omitMarauder ? new[] { first } : new[] { first, marauder };
        if (reverse) Array.Reverse(offers);
        Check(Pick(HintMsg.Destroy, offers) == (removeMarauder ? marauder : first),
            "choose an offered removal target with " + (whale ? "Whale" : "Kraken") + " at " + life
            + " LP, first " + first.Name + ", grave " + grave + ", reversed " + reverse + ", omitted " + omitMarauder);
    }

    private void TwinSwordBattle(int life, bool spend, int defense, int attack = 0, bool disabled = false)
    {
        _duel.Player = 1;
        _duel.Turn = 4;
        _duel.Phase = DuelPhase.BattleStart;
        Bot.LifePoints = life;
        _ai.OnNewTurn();
        _ai.OnNewPhase();
        var marauder = Opponent(40225398, 0);
        if (disabled) typeof(ClientCard).GetProperty("Disabled").SetValue(marauder, 1);
        var ocean = Place(Ocean, CardLocation.SpellZone, 5);
        var reef = Place(Reef, CardLocation.SpellZone);
        reef.Position = (int)CardPosition.FaceDownDefence;
        for (int i = 0; i < attack + defense; ++i)
        {
            var penguin = Place(Penguin, CardLocation.MonsterZone, i);
            if (i >= attack) penguin.Position = (int)CardPosition.FaceUpDefence;
            typeof(ClientCard).GetProperty("Defense").SetValue(penguin, penguin.Data.Defense + 200);
            typeof(ClientCard).GetProperty("Attack").SetValue(penguin, penguin.Data.Attack + 200);
        }
        string label = " against Twin-Sword Marauder at " + life + " LP, defense " + defense
            + ", attack " + attack + ", disabled " + disabled;
        int choice = _ai.OnSelectChain(new[] { reef }, new[] { 0 }, new[] { false }, 8);
        Check(choice == (spend ? 0 : -1) && !_ai.HaveSelectedCards(), "assess the conditional second attack" + label);
        if (!spend) return;
        reef.Position = (int)CardPosition.FaceUpAttack;
        Chain(reef);
        Check(Pick(HintMsg.ToGrave, ocean) == ocean, "pay the only Ocean for Reef" + label);
        Move(ocean, CardLocation.Grave);
        if (attack + defense != 2) return;
        // After Ocean leaves, Marauder can still deal 1500 twice through the two Penguins.
        foreach (var penguin in Bot.GetMonsters())
        {
            typeof(ClientCard).GetProperty("Defense").SetValue(penguin, penguin.Data.Defense);
            typeof(ClientCard).GetProperty("Attack").SetValue(penguin, penguin.Data.Attack);
        }
        _duel.SolvingChainIndex = 1;
        var whale = Card(Whale);
        var kraken = Card(Kraken);
        var normal = Card(Giga);
        var offers = new[] { Card(Dragon), kraken, normal, Card(Jelly), whale };
        if (attack > 0) Array.Reverse(offers);
        Check(Pick(HintMsg.SpSummon, offers) == whale, "choose Whale to stop piercing after paying Ocean" + label);
        var second = _ai.OnSelectCard(offers.Where(c => c != whale).ToArray(), 0, 1, HintMsg.SpSummon, true);
        Check(second.Single() == kraken, "take Kraken as the second Reef defender" + label);
        whale = Place(Whale, CardLocation.MonsterZone, 2);
        whale.Position = Place(Kraken, CardLocation.MonsterZone, 3).Position = (int)CardPosition.FaceUpDefence;
        Check(_ai.OnSelectYesNo(Reef * 16) && Pick(HintMsg.SpSummon, normal) == normal,
            "accept the separate normal WATER reinforcement" + label);
        Place(Giga, CardLocation.MonsterZone, 4);
        End();
        Move(reef, CardLocation.Grave);
        Check(_ai.OnSelectChain(new[] { whale }, new[] { Whale * 16 + 1 }, new[] { false }, 0) == 0,
            "use Whale before the first attack" + label);
        Chain(whale, Whale * 16 + 1);
        Check(Pick(HintMsg.Destroy, marauder) == marauder, "remove the piercing attacker" + label);
    }

    private void BattleStartPressure(int threat, int life, bool reef, bool expected, bool disabled = false, bool covered = false)
    {
        _duel.Player = 1;
        _duel.Turn = 2;
        _duel.Phase = DuelPhase.BattleStart;
        Bot.LifePoints = life;
        _ai.OnNewTurn();
        _ai.OnNewPhase();
        var attacker = Opponent(threat, 0);
        if (disabled) typeof(ClientCard).GetProperty("Disabled").SetValue(attacker, 1);
        var sea = Place(reef ? Ocean : SeaII, CardLocation.SpellZone, reef ? 5 : 0);
        var response = reef ? Place(Reef, CardLocation.SpellZone) : sea;
        if (reef) response.Position = (int)CardPosition.FaceDownDefence;
        var dragon = reef ? Card(Dragon) : Place(Dragon, CardLocation.Hand);
        if (!reef)
            for (int i = 1; i <= 3; ++i) Place(Ash, CardLocation.Hand, i);
        if (covered) Place(43797906, CardLocation.MonsterZone);
        if (threat == 1546123)
        {
            var penguin = Place(Penguin, CardLocation.MonsterZone);
            penguin.Position = (int)CardPosition.FaceUpDefence;
            typeof(ClientCard).GetProperty("Defense").SetValue(penguin, penguin.Data.Defense + 200);
        }
        int desc = reef ? 0 : SeaII * 16;
        int choice = _ai.OnSelectChain(new[] { response }, new[] { desc }, new[] { false }, 8);
        string label = " with " + response.Name + " against " + attacker.Name + " at " + life
            + " LP, disabled " + disabled + ", covered " + covered;
        Check(choice == (expected ? 0 : -1) && !_ai.HaveSelectedCards(), "evaluate lethal before the first attack" + label);
        if (!expected) return;
        response.Position = (int)CardPosition.FaceUpAttack;
        Chain(response, desc);
        if (reef)
        {
            Check(Pick(HintMsg.ToGrave, sea) == sea, "pay the lone Ocean for emergency reinforcements" + label);
            Move(sea, CardLocation.Grave);
        }
        _duel.SolvingChainIndex = 1;
        if (threat == 1546123)
            Check(Pick(HintMsg.SpSummon, dragon, Card(Kraken), Card(Whale)).Id == Whale,
                "take Whale to destroy Cyber End before it can pierce Penguin");
        else if (reef)
            Check(Pick(HintMsg.SpSummon, Card(Jelly), dragon, Card(Whale)) == dragon, "deploy a defender from the Deck" + label);
        else
            Check(Pick(HintMsg.SpSummon, dragon) == dragon, "use the offered hand Dragon to block both attacks" + label);
    }

    public static void Main(string[] args)
    {
        NamedCardsManager.Init(Path.GetFullPath(args[0]));
        var group = MainDeck;
        foreach (string line in File.ReadAllLines(args[1]))
        {
            if (line == "#extra") group = Extra;
            if (line == "!side") break;
            int id;
            if (int.TryParse(line, out id)) group.Add(id);
        }
        Check(MainDeck.Count == 40 && Extra.Count == 3 && MainDeck.Concat(Extra).All(id => NamedCard.Get(id) != null),
            "deck entries in configured Standard database");
        new KairyuShinChecks().JellyfishOpening();
        new KairyuShinChecks().Interruption();
        new KairyuShinChecks().Searches();
        new KairyuShinChecks().StealthReef();
        new KairyuShinChecks().Battle();
        new KairyuShinChecks().BattleEscape();
        new KairyuShinChecks().BattleStartRevival();
        new KairyuShinChecks().SetReef();
        new KairyuShinChecks().NumberAfterRemoval();
        new KairyuShinChecks().DefensiveChoices();
        new KairyuShinChecks().InterruptedPenguin();
        new KairyuShinChecks().PreserveBackupSearch();
        new KairyuShinChecks().InterruptedTachyon();
        new KairyuShinChecks().SearchLock(true);
        new KairyuShinChecks().SearchLock(false);
        new KairyuShinChecks().ResourceLimits();
        new KairyuShinChecks().ChooseSupport(true);
        new KairyuShinChecks().ChooseSupport(false);
        new KairyuShinChecks().NoJellyfishLine(Shifter);
        new KairyuShinChecks().NoJellyfishLine(FossilDyna);
        new KairyuShinChecks().NoJellyfishLine(SkillDrain);
        new KairyuShinChecks().ReefRemoval();
        new KairyuShinChecks().KrakenRevival();
        new KairyuShinChecks().ReplayAndLethal();
        new KairyuShinChecks().LegalColumns();
        new KairyuShinChecks().PreserveNormalUnderMaxx();
        foreach (int obstacle in new[] { IronWall, Lancea, Giga, Ocean, Stealth, 0 })
            new KairyuShinChecks().EscapeDrain(obstacle);
        new KairyuShinChecks().BreakDyna();
        new KairyuShinChecks().SingleUmiReef(false, false, false);
        new KairyuShinChecks().SingleUmiReef(true, false, false);
        new KairyuShinChecks().SingleUmiReef(false, true, true);
        foreach (int defender in new[] { 0, Dragon, Jelly, Whale, Kraken, Giga })
            new KairyuShinChecks().HoldReef(defender);
        new KairyuShinChecks().LateReef(67108864, 200, false, false);
        new KairyuShinChecks().LateReef(16, 200, false, false);
        new KairyuShinChecks().LateReef(4096, 5000, true, true);
        new KairyuShinChecks().LateReef(4096, 5001, true, false);
        new KairyuShinChecks().StealthIdentity(false);
        new KairyuShinChecks().StealthIdentity(true);
        new KairyuShinChecks().LastBlocker(1800, true, true);
        new KairyuShinChecks().LastBlocker(3200, false, true);
        new KairyuShinChecks().LastBlocker(3201, false, true);
        new KairyuShinChecks().LastBlocker(1800, true, false);
        new KairyuShinChecks().ChengyingBattle(false, true, true, false);
        new KairyuShinChecks().ChengyingBattle(false, true, false, false);
        new KairyuShinChecks().ChengyingBattle(true, true, false, false);
        new KairyuShinChecks().ChengyingBattle(false, false, false, false);
        new KairyuShinChecks().ChengyingBattle(false, true, false, true);
        foreach (int obstacle in new[] { IronWall, Lancea, 47355498 })
            new KairyuShinChecks().ChengyingBattle(false, true, false, false, obstacle);
        new KairyuShinChecks().KeepKraken(false, true);
        new KairyuShinChecks().KeepKraken(true, true);
        new KairyuShinChecks().KeepKraken(false, false);
        foreach (int bossId in new[] { 7894706, 55410871 })
        {
            new KairyuShinChecks().ProtectedBattle(bossId, false, false, false);
            new KairyuShinChecks().ProtectedBattle(bossId, false, false, true);
            new KairyuShinChecks().ProtectedBattle(bossId, true, false, false);
            new KairyuShinChecks().ProtectedBattle(bossId, false, true, false);
        }
        new KairyuShinChecks().ContestedKraken(true, true);
        new KairyuShinChecks().ContestedKraken(false, true);
        new KairyuShinChecks().ContestedKraken(true, false);
        new KairyuShinChecks().ReefThreshold(5600, 1, false, false);
        new KairyuShinChecks().ReefThreshold(3900, 1, false, true);
        new KairyuShinChecks().ReefThreshold(3901, 1, false, false);
        new KairyuShinChecks().ReefThreshold(6000, 1, false, false);
        new KairyuShinChecks().ReefThreshold(6001, 1, false, false);
        new KairyuShinChecks().ReefThreshold(5600, 0, false, true);
        new KairyuShinChecks().ReefThreshold(6000, 0, false, true);
        new KairyuShinChecks().ReefThreshold(6001, 0, false, false);
        new KairyuShinChecks().ReefThreshold(5600, 2, false, false);
        new KairyuShinChecks().ReefThreshold(1801, 2, false, false);
        new KairyuShinChecks().ReefThreshold(1800, 2, false, true);
        new KairyuShinChecks().ReefThreshold(5600, 1, true, true);
        new KairyuShinChecks().ReefThreshold(6001, 1, true, true);
        new KairyuShinChecks().BreakDuringKraken(43797906);
        new KairyuShinChecks().BreakDuringKraken(Ocean, spare: false);
        new KairyuShinChecks().BreakDuringKraken(Imperm);
        new KairyuShinChecks().BreakDuringKraken(SeaII);
        new KairyuShinChecks().BreakDuringKraken(Ocean, negated: true);
        foreach (bool reverse in new[] { false, true })
        {
            new KairyuShinChecks().BreakDuringKraken(Ocean, reverse: reverse);
            new KairyuShinChecks().BreakDuringKraken(Stealth, reverse: reverse);
        }
        new KairyuShinChecks().BreakDuringKraken(Ocean, life: 4500, second: true);
        new KairyuShinChecks().BreakDuringKraken(Ocean, life: 2500);
        new KairyuShinChecks().BreakDuringKraken(43797906, life: 2500, second: true);
        foreach (int target in new[] { Ocean, Stealth })
        {
            new KairyuShinChecks().BreakDuringKraken(target, life: 2500, second: true, covered: true);
            new KairyuShinChecks().BreakDuringKraken(target, life: 3001, second: true);
            new KairyuShinChecks().BreakDuringKraken(target, life: 2500, second: true);
            new KairyuShinChecks().BreakDuringKraken(target, life: 3000, second: true);
        }
        foreach (LastUmi scenario in Enum.GetValues(typeof(LastUmi)))
            if (scenario != LastUmi.HeldSeaIIUnderDroll)
                new KairyuShinChecks().ReplaceLastUmi(Ocean, scenario);
        new KairyuShinChecks().ReplaceLastUmi(SeaII, LastUmi.SearchSeaII);
        new KairyuShinChecks().ReplaceLastUmi(SeaII, LastUmi.HeldSeaIIUnderDroll);
        new KairyuShinChecks().ReefRecovery(Valley.Disabled, Ocean);
        new KairyuShinChecks().ReefRecovery(Valley.Set, SeaII);
        new KairyuShinChecks().ReefRecovery(Valley.Active, SeaII, both: true);
        new KairyuShinChecks().ReefRecovery(Valley.Active, Ocean, Ocean);
        new KairyuShinChecks().ReefRecovery(Valley.Active, Ocean);
        new KairyuShinChecks().ReefRecovery(Valley.Active, SeaII, SeaII);
        new KairyuShinChecks().StealthRecovery(Valley.Active, Ocean);
        new KairyuShinChecks().StealthRecovery(Valley.Active, SeaII, handOcean: true);
        new KairyuShinChecks().StealthRecovery(Valley.Disabled, SeaII);
        new KairyuShinChecks().StealthRecovery(Valley.Set, SeaII, full: true);
        new KairyuShinChecks().StealthRecovery(Valley.Set, Ocean, full: true);
        new KairyuShinChecks().ChooseSupport(true, valley: true);
        new KairyuShinChecks().SeaIIBlocker(Dragon, 3001, false);
        new KairyuShinChecks().SeaIIBlocker(Jelly, 3000, false, covered: true);
        new KairyuShinChecks().SeaIIBlocker(Dragon, 3000, true, graveKraken: true);
        new KairyuShinChecks().SeaIIBlocker(Kraken, 8000, true, effectPrompt: true);
        new KairyuShinChecks().SeaIIBlocker(Whale, 8000, true);
        new KairyuShinChecks().SeaIIBlocker(Dragon, 3000, true);
        new KairyuShinChecks().SeaIIBlocker(Jelly, 3000, true, effectPrompt: true);
        new KairyuShinChecks().SeaIIBlocker(Giga, 2500, true);
        new KairyuShinChecks().SeaIIBlocker(Giga, 2500, true, valley: true, graveKraken: true);
        new KairyuShinChecks().SeaIIBlocker(0, 2500, false, valley: true, graveKraken: true);
        new KairyuShinChecks().BackrowResponse(0, Ocean);
        new KairyuShinChecks().BackrowResponse(Ocean, Stealth);
        new KairyuShinChecks().BackrowResponse(Stealth, Ocean, reverse: true);
        new KairyuShinChecks().BackrowResponse(Ocean, 0);
        new KairyuShinChecks().BackrowResponse(Stealth, 0);
        new KairyuShinChecks().BackrowResponse(Ocean, Ocean);
        new KairyuShinChecks().BackrowResponse(Ocean, 0, reefOffered: true);
        new KairyuShinChecks().BackrowResponse(Ocean, 0, reefOffered: true, reverse: true);
        new KairyuShinChecks().PendingSeaII(Ocean);
        new KairyuShinChecks().PendingSeaII(0);
        new KairyuShinChecks().PendingSeaII(SeaII);
        new KairyuShinChecks().NibiruResponse(true, false);
        new KairyuShinChecks().NibiruResponse(true, true);
        new KairyuShinChecks().NibiruResponse(false, false);
        new KairyuShinChecks().NibiruResponse(false, true);
        new KairyuShinChecks().NibiruResponse(false, true, Whale);
        new KairyuShinChecks().ProtectNibiruNegate();
        new KairyuShinChecks().ProtectNibiruNegate(24224830, Ash);
        new KairyuShinChecks().ProtectNibiruNegate(24224830, Jelly, negated: true);
        new KairyuShinChecks().ProtectNibiruNegate(24508238);
        new KairyuShinChecks().ProtectNibiruNegate(24224830);
        new KairyuShinChecks().DelayReefForNibiru(false);
        new KairyuShinChecks().DelayReefForNibiru(true);
        new KairyuShinChecks().DelayReefForNibiru(true, imperm: true);
        new KairyuShinChecks().DelayReefForNibiru(false, ash: true);
        new KairyuShinChecks().RepeatedAttack(22609617, 2500, true, disabled: true);
        new KairyuShinChecks().RepeatedAttack(22609617, 2601, true);
        new KairyuShinChecks().RepeatedAttack(22609617, 2500, false);
        new KairyuShinChecks().RepeatedAttack(22609617, 2600, false);
        new KairyuShinChecks().RepeatedAttack(21015833, 2000, false);
        new KairyuShinChecks().RepeatedAttack(21015833, 2001, true);
        new KairyuShinChecks().RepeatedAttack(74157028, 2800, false, current: true);
        new KairyuShinChecks().RepeatedAttack(74157028, 2801, true, current: true);
        new KairyuShinChecks().RepeatedAttack(74157028, 2800, true, current: true, disabled: true);
        new KairyuShinChecks().PiercingAttack(31553716, 1201, 43797906);
        new KairyuShinChecks().PiercingAttack(31553716, 900, 43797906, disabled: true);
        new KairyuShinChecks().PiercingAttack(31553716, 900, 0);
        new KairyuShinChecks().PiercingAttack(31553716, 1200, 0);
        new KairyuShinChecks().PiercingAttack(1546123, 1900, 0);
        new KairyuShinChecks().PiercingAttack(1546123, 1901, Jelly);
        new KairyuShinChecks().PiercingAttack(1546123, 2100, Jelly);
        new KairyuShinChecks().PiercingAttack(1546123, 2101, 43797906);
        new KairyuShinChecks().PiercingAttack(1546123, 1900, 43797906, disabled: true);
        new KairyuShinChecks().PiercingAttack(55410871, 4200, Jelly);
        new KairyuShinChecks().PiercingAttack(55410871, 4201, 43797906);
        // Mataza can clear a set Penguin and attack directly. Both hits bounce off 1900 DEF.
        new KairyuShinChecks().RepeatedAttack(22609617, 1300, false, defender: Penguin);
        new KairyuShinChecks().RepeatedAttack(22609617, 1301, true, defender: Penguin);
        new KairyuShinChecks().RepeatedAttack(22609617, 1200, true, defender: Jelly);
        new KairyuShinChecks().RepeatedAttack(21015833, 1000, true, defender: Jelly);
        foreach (bool reef in new[] { false, true })
        {
            new KairyuShinChecks().BattleStartPressure(22609617, 2601, reef, false);
            new KairyuShinChecks().BattleStartPressure(22609617, 2500, reef, false, disabled: true);
            new KairyuShinChecks().BattleStartPressure(22609617, 1200, reef, false, covered: true);
            new KairyuShinChecks().BattleStartPressure(22609617, 2500, reef, true);
            new KairyuShinChecks().BattleStartPressure(22609617, 2600, reef, true);
        }
        new KairyuShinChecks().BattleStartPressure(1546123, 3700, true, true);
        new KairyuShinChecks().BattleStartPressure(1546123, 3701, true, false);
        new KairyuShinChecks().BattleStartPressure(1546123, 3700, true, false, disabled: true);
        // A second attack requires reaching the end of damage against a defense target.
        new KairyuShinChecks().TwinSwordBattle(2900, true, 1);
        new KairyuShinChecks().TwinSwordBattle(2901, false, 1);
        new KairyuShinChecks().TwinSwordBattle(1300, false, 1, disabled: true);
        new KairyuShinChecks().TwinSwordBattle(1300, true, 0, 1);
        new KairyuShinChecks().TwinSwordBattle(1301, false, 0, 1);
        new KairyuShinChecks().TwinSwordBattle(1601, false, 0);
        new KairyuShinChecks().TwinSwordBattle(2600, true, 2);
        new KairyuShinChecks().TwinSwordBattle(2601, false, 2);
        new KairyuShinChecks().TwinSwordBattle(2600, true, 1, 1);
        new KairyuShinChecks().TwinSwordBattle(2601, false, 1, 1);
        new KairyuShinChecks().PiercingAttack(40225398, 1800, 0);
        new KairyuShinChecks().PiercingAttack(40225398, 1801, 43797906);
        new KairyuShinChecks().PiercingAttack(40225398, 300, 0, disabled: true);
        new KairyuShinChecks().PiercingAttack(40225398, 301, 43797906, disabled: true);
        new KairyuShinChecks().PiercingAttack(40225398, 300, 43797906, current: true);
        foreach (AttackHistory history in Enum.GetValues(typeof(AttackHistory)))
            new KairyuShinChecks().SpentAttack(history);
        // Chaos MAX hits Warrior for 1900. A replay into a token deals 6000 plus 300 burn.
        new KairyuShinChecks().WarriorReplay(55410871, 1900, true);
        new KairyuShinChecks().WarriorReplay(55410871, 1901, false);
        new KairyuShinChecks().WarriorReplay(55410871, 6300, false);
        new KairyuShinChecks().WarriorReplay(55410871, 6301, true);
        new KairyuShinChecks().WarriorReplay(55410871, 1901, true, disabled: true);
        // Cyber Twin can replay directly and still has its second attack.
        new KairyuShinChecks().WarriorReplay(74157028, 5600, false);
        new KairyuShinChecks().WarriorReplay(74157028, 5601, true);
        new KairyuShinChecks().WarriorReplay(74157028, 5600, true, disabled: true);
        foreach (bool whale in new[] { false, true })
        {
            new KairyuShinChecks().BattleRemoval(whale, 1800, true);
            new KairyuShinChecks().BattleRemoval(whale, 1800, true, reverse: true);
            new KairyuShinChecks().BattleRemoval(whale, 1801, false);
            new KairyuShinChecks().BattleRemoval(whale, 1800, false, omitMarauder: true);
        }
        new KairyuShinChecks().BattleRemoval(false, 1800, true, 40225398);
        new KairyuShinChecks().BattleRemoval(true, 1801, true, 96633955, grave: true);
        new KairyuShinChecks().BattleRemoval(true, 1801, false, 96633955);
        new KairyuShinChecks().BattleRemoval(true, 300, false);
        Console.WriteLine("Passed " + _passed + " synthetic checks.");
    }
}
