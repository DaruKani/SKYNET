// Compile with csc /langversion:6 /reference:WindBot.exe UmiChecks.cs in an isolated
// WindBot output directory. Run UmiChecks.exe <standard/cards.cdb> <AI_Umi.ydk>.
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

internal sealed class UmiChecks
{
    private const int Ocean = 295517, Stealth = 19089195, SeaII = 58203736, Reef = 95602345;
    private const int Dragon = 23931679, Jelly = 95824983, Giga = 43793530, Whale = 96546575;
    private const int Penguin = 12975671, Sonar = 22819092, Tachyon = 7477101, Kraken = 69436288;
    private const int Ark = 48739166, DarkArk = 12744567, Brionac = 50321796;
    private const int Veiler = 97268402, Droll = 94145021, Ash = 14558127, MaxxC = 23434538;
    private static readonly List<int> MainDeck = new List<int>();
    private static readonly List<int> Extra = new List<int>();
    private static int _passed;
    private readonly Duel _duel = new Duel { Turn = 1, Phase = DuelPhase.Main1, IsNewRule = true, IsNewRule2020 = true };
    private readonly GameAI _ai;
    private ClientField Bot { get { return _duel.Fields[0]; } }

    private UmiChecks()
    {
        Bot.Init(MainDeck.Count, 0, 0);
        Bot.SetInitialDeck(MainDeck.Select(NamedCard.Get));
        _duel.Fields[1].Init(40, 0, 1);
        foreach (int id in Extra)
            Bot.ExtraDeck.Add(Card(id, CardLocation.Extra));
        _ai = new GameAI(new GameClient(new WindBotInfo { Chat = false, Deck = "Umi", Dialog = "default" }), _duel);
        _ai.Executor = new UmiExecutor(_ai, _duel);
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
        new UmiChecks().JellyfishOpening();
        new UmiChecks().Interruption();
        new UmiChecks().Searches();
        new UmiChecks().StealthReef();
        new UmiChecks().Battle();
        new UmiChecks().BattleEscape();
        new UmiChecks().BattleStartRevival();
        new UmiChecks().SetReef();
        new UmiChecks().NumberAfterRemoval();
        new UmiChecks().DefensiveChoices();
        Console.WriteLine("Passed " + _passed + " synthetic checks.");
    }
}
