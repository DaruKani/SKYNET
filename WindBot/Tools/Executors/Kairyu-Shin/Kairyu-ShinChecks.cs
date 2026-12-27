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

    private void ChooseSupport(bool backrow)
    {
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
        Check(Pick(HintMsg.AddToHand, attack, Card(Reef), ocean, Card(SeaII)) == (backrow ? attack : ocean),
            backrow ? "delay recovery through Attack with Impermanence available" : "seek immediate Ocean without supporting backrow");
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
        Console.WriteLine("Passed " + _passed + " synthetic checks.");
    }
}
