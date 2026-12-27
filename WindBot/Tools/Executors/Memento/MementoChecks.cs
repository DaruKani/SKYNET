// Compile with csc /langversion:6 /reference:WindBot.exe MementoChecks.cs beside the built bot.
// Run MementoChecks.exe <Standard cards.cdb> <AI_Memento.ydk> from the same directory.
// Synthetic offers and public moves only. No Lua execution.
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

internal sealed class MementoChecks
{
    private const int Witch = 54550967, Tatsu = 81677154, Goblin = 17943271, Blade = 18165869;
    private const int Mace = 81945676, Sheep = 50042011, Ghattic = 52918032, Aki = 54207171;
    private const int Horn = 55272555, Combined = 23288411, King = 14529511, Twin = 19181420;
    private const int Party = 80722024, Fusion = 66518509, Mictlan = 43338320, Burst = 79600447;
    private const int Breakout = 29111045, Fuwalos = 42141493, Proxy = 12450071;
    private const int Mixousia = 80843006, Aeon = 33166263, Chimera = 11321089, LittleKnight = 29301450;
    private const CardLocation Field = CardLocation.MonsterZone, Grave = CardLocation.Grave;
    private const CardLocation Hand = CardLocation.Hand, Spell = CardLocation.SpellZone;
    private static readonly List<int> MainDeck = new List<int>(), Extra = new List<int>();
    private static int _checks;

    private readonly Duel _duel = new Duel { Turn = 1, Phase = DuelPhase.Main1, IsNewRule = true, IsNewRule2020 = true };
    private readonly GameAI _ai;
    private ClientField Bot { get { return _duel.Fields[0]; } }

    private MementoChecks()
    {
        Bot.Init(MainDeck.Count, 0, 0);
        Bot.SetInitialDeck(MainDeck.Select(NamedCard.Get));
        _duel.Fields[1].Init(40, 0, 1);
        foreach (int id in Extra) Bot.ExtraDeck.Add(Card(id, CardLocation.Extra));
        _ai = new GameAI(new GameClient(new WindBotInfo { Chat = false, Deck = "Memento", Dialog = "default" }), _duel);
        _ai.Executor = new MementoExecutor(_ai, _duel);
        _ai.OnNewTurn();
        _ai.OnNewPhase();
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
        _checks++;
        Console.WriteLine("PASS " + message);
    }

    private static ClientCard Card(int id, CardLocation location = CardLocation.Deck, int player = 0)
    {
        var c = new ClientCard(id, location, 0, (int)CardPosition.FaceUpAttack) { Controller = player };
        foreach (string field in new[] { "Type", "Level", "Attack", "Defense", "Attribute", "Race" })
            typeof(ClientCard).GetProperty(field).SetValue(c, typeof(NamedCard).GetProperty(field).GetValue(c.Data));
        return c;
    }

    private ClientCard Place(int id, CardLocation location, int slot = 0)
    {
        int raw = MainDeck.Concat(Extra).First(printing => new ClientCard(printing, location, 0).Id == id);
        var c = Card(raw, location);
        c.Sequence = slot;
        if (location == Hand) Bot.Hand.Add(c);
        if (location == Field) Bot.MonsterZone[slot] = c;
        if (location == Grave) Bot.Graveyard.Add(c);
        if (location == Spell) Bot.SpellZone[slot] = c;
        var extra = Bot.ExtraDeck.FirstOrDefault(e => e.IsCode(id));
        if (extra != null) Bot.ExtraDeck.Remove(extra);
        else
        {
            typeof(ClientField).GetMethod("TrackRemoveFromDeck", BindingFlags.NonPublic | BindingFlags.Instance)
                .Invoke(Bot, new object[] { c.RawId });
            Bot.Deck.RemoveAt(Bot.Deck.Count - 1);
        }
        return c;
    }

    private void Chain(ClientCard card, int index, bool solving = false)
    {
        _ai.OnChaining(card, card.Controller);
        _duel.CurrentChain.Add(card);
        _duel.CurrentChainInfo.Add(new ChainInfo(card, card.Controller, card.Id * 16 + index));
        _duel.LastChainPlayer = card.Controller;
        if (solving) _duel.SolvingChainIndex = _duel.CurrentChain.Count;
    }

    private void End(bool negated = false)
    {
        for (int i = _duel.CurrentChain.Count; i > 0; i--)
        {
            _duel.SolvingChainIndex = i;
            if (negated && i == _duel.CurrentChain.Count) _duel.NegatedChainIndexList.Add(i);
            _ai.OnChainSolved(i);
        }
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

    private bool Use(ClientCard card, int index)
    {
        return _ai.OnSelectEffectYn(card, card.Id * 16 + index);
    }

    private bool Special(ClientCard card)
    {
        var main = new MainPhase { CanEndPhase = true };
        main.SpecialSummonableCards.Add(card);
        _duel.MainPhase = main;
        return _ai.OnSelectIdleCmd(main).Action == MainPhaseAction.MainAction.SpSummon;
    }

    private void AngwitchLine()
    {
        var witch = Place(Witch, Field);
        Check(Use(witch, 0), "accept Angwitch search");
        Chain(witch, 0);
        Chain(Card(23434538, Grave, 1), 0);
        _duel.SolvingChainIndex = 1;
        Check(Pick(HintMsg.AddToHand, Card(Goblin), Card(Tatsu)).Id == Tatsu, "resolving link outranks newest link");
        End();
        var horse = Place(Tatsu, Hand);
        Check(Use(horse, 0), "Tatsunootoshigo hand summon");
        Bot.Hand.Remove(horse);
        Bot.MonsterZone[1] = horse;
        horse.Location = Field;
        Check(Use(horse, 1), "Tatsunootoshigo field effect");
        Chain(horse, 1, true);
        Check(Pick(HintMsg.Destroy, witch, horse) == horse, "preserve Angwitch");
        var group = new[] { Card(Ghattic), Card(Goblin), Card(Sheep), Card(Mace) };
        Check(Pick(HintMsg.ToGrave, group).Id == Mace, "mill Mace first");
        Check(_ai.OnSelectCard(group.Take(3).ToArray(), 0, 1, HintMsg.ToGrave, true).Single().Id == Sheep,
            "continue optional mill for Shleepy");
        Check(_ai.OnSelectCard(new[] { group[1] }, 0, 1, HintMsg.ToGrave, true).Single().Id == Goblin, "complete level five");
        End();
        Bot.MonsterZone[1] = null;
        horse.Location = Grave;
        Bot.Graveyard.Add(horse);
        var mace = Place(Mace, Grave);
        var goblin = Place(Goblin, Grave);
        var sheep = Place(Sheep, Grave);
        Check(Use(witch, 1), "Angwitch revival");
        Chain(witch, 1);
        Check(Pick(HintMsg.SpSummon, goblin, mace) == mace, "target Mace at activation");
        _duel.SolvingChainIndex = 1;
        Check(Pick(HintMsg.Destroy, witch) == witch, "destroy Angwitch on resolution");
        End();
        Bot.MonsterZone[0] = mace;
        mace.Location = Field;
        Bot.Graveyard.Remove(mace);
        witch.Location = Grave;
        Bot.Graveyard.Add(witch);
        Check(Use(mace, 1), "Mace can search");
        Chain(mace, 1, true);
        Check(Pick(HintMsg.AddToHand, Card(Tatsu), Card(Party), Card(Fusion)).Id == Fusion, "find Fusion");
        End();
        Bot.MonsterZone[0] = null;
        mace.Location = Grave;
        Bot.Graveyard.Add(mace);
        var fusion = Place(Fusion, Hand);
        Check(Use(fusion, 0), "Fusion after self-destruction");
        Chain(fusion, 0, true);
        Check(Pick(HintMsg.SpSummon, Card(Twin, CardLocation.Extra), Card(King, CardLocation.Extra)).Id == King, "make Creation King");
        var materials = _ai.OnSelectCard(new[] { sheep, goblin, witch, horse, mace }, 3, 3, HintMsg.FusionMaterial, false);
        Check(materials.Contains(witch) && materials.Contains(horse) && materials.Contains(mace), "save Goblin and Shleepy");
        End();
        var king = Place(King, Field);
        Check(Use(king, 0), "Creation King mill");
        Chain(king, 0, true);
        var mill = _ai.OnSelectCard(new[] { Card(Combined), Card(Aki), Card(Ghattic), Card(King, CardLocation.Extra) },
            3, 3, HintMsg.ToGrave, false);
        Check(mill.Select(c => c.Id).SequenceEqual(new[] { King, Aki, Ghattic }), "send King, Akihiron and Ghattic");
        End();
        var ghattic = Place(Ghattic, Field, 1);
        Chain(ghattic, 0);
        Check(Pick(HintMsg.AddToHand, goblin, sheep) == sheep, "Ghattic retrieves Shleepy");
        End();
        Bot.Graveyard.Remove(sheep);
        Bot.Hand.Add(sheep);
        sheep.Location = Hand;
        Check(Use(sheep, 0), "Shleepy extends with Ghattic present");
        Bot.Hand.Remove(sheep);
        Bot.MonsterZone[2] = sheep;
        sheep.Location = Field;
        Chain(sheep, 1, true);
        Check(Pick(HintMsg.SpSummon, Card(King, CardLocation.Extra), Card(Twin, CardLocation.Extra)).Id == Twin,
            "Shleepy chooses Twin");
        Check(!_ai.OnSelectCard(new[] { king, ghattic, sheep }, 2, 2, HintMsg.FusionMaterial, false).Contains(king),
            "keep Creation King for disruption");
        End();
    }

    private void GoblinAndRecovery()
    {
        var starter = Place(Fuwalos, Field);
        var breakout = Place(Breakout, Hand);
        Check(Use(breakout, 0), "Grand Breakout uses spare body");
        Chain(breakout, 0);
        Check(Pick(HintMsg.Release, Card(King, Field), starter) == starter, "save King from Breakout");
        _duel.SolvingChainIndex = 1;
        Check(Pick(HintMsg.SpSummon, Card(Goblin)).Id == Goblin, "recruit Goblin");
        End();
        var goblin = Place(Goblin, Field);
        Chain(goblin, 1, true);
        var sent = _ai.OnSelectCard(new[] { Card(Sheep), Card(Fusion), Card(Ghattic) }, 1, 2, HintMsg.ToGrave, false);
        Check(sent.Count == 2 && sent.All(c => c.IsCode(Fusion, Ghattic)), "Goblin sends Fusion and Ghattic");
        End();
        Bot.MonsterZone[0] = null;
        goblin.Location = Grave;
        Bot.Graveyard.Add(goblin);
        var fusion = Place(Fusion, Grave);
        var ghattic = Place(Ghattic, Field);
        Chain(ghattic, 0);
        Check(Pick(HintMsg.AddToHand, goblin, fusion) == fusion, "Ghattic retrieves Fusion");
        End();
        Chain(Card(Fusion, Spell), 0, true);
        Check(Pick(HintMsg.SpSummon, Card(King, CardLocation.Extra), Card(Twin, CardLocation.Extra)).Id == Twin, "Goblin line makes Twin first");
        End();
        var twin = Place(Twin, Field, 1);
        Chain(twin, 0, true);
        Check(Pick(HintMsg.Destroy, ghattic, twin) == twin, "Twin destroys itself");
        var added = _ai.OnSelectCard(new[] { Card(Horn), Card(Sheep), Card(Tatsu) }, 1, 2, HintMsg.AddToHand, false);
        Check(added.Count == 2 && added.All(c => c.IsCode(Sheep, Tatsu)), "Goblin route finds Shleepy and Tatsu");
        End();
        var aki = Place(Aki, Field, 2);
        Check(Use(fusion, 1), "Fusion grave effect with Akihiron");
        Chain(fusion, 1, true);
        Check(Pick(HintMsg.Destroy, twin, aki) == aki && Pick(HintMsg.AddToHand, Card(Burst), Card(Party)).Id == Party,
            "trade Akihiron for Bone Party");
        End();
        Chain(Card(Aki, Grave), 1);
        var banished = Card(Fusion, CardLocation.Removed);
        Check(Pick(HintMsg.AddToHand, Card(Goblin, Grave), banished) == banished, "recover banished Fusion");
        End();
        var party = Place(Party, Hand);
        var sheep = Place(Sheep, Hand);
        var king = Place(King, Field, 3);
        Check(Use(party, 0), "Bone Party live with spare Shleepy");
        Chain(party, 0, true);
        Check(Pick(HintMsg.Destroy, king, sheep) == sheep, "destroy Shleepy");
        Check(Pick(HintMsg.OperateCard, Card(Witch), Card(Blade)).Id == Blade, "recruit Dark Blade");
        Check(_ai.OnSelectOption(new[] { 1190, 1152 }) == 1 && _ai.OnSelectOption(new[] { 1152, 1190 }) == 0,
            "choose Special Summon by option id");
        End();
        Chain(Card(Sheep, Grave), 2, true);
        Check(Pick(HintMsg.ToGrave, Card(Ghattic), Card(Combined)).Id == Combined, "Shleepy mills Combined Creation");
        End();
    }

    private void ExtraAndDefense()
    {
        var king = Place(King, Field);
        var witch = Place(Witch, Field, 1);
        var goblin = Place(Goblin, Field, 2);
        var horn = Place(Horn, Field, 3);
        var twin = Place(Twin, Grave);
        var proxy = Bot.ExtraDeck.First(c => c.IsCode(Proxy));
        Check(Special(proxy), "Proxy F with two spare bodies");
        var pair = _ai.OnSelectCard(new[] { king, witch, horn, goblin }, 2, 2, HintMsg.LinkMaterial, false);
        Check(pair.Contains(horn) && pair.Contains(goblin), "preserve Angwitch and King");
        Bot.MonsterZone[3] = null;
        Bot.MonsterZone[2] = proxy;
        proxy.Location = Field;
        _ai.CleanSelectMaterials();
        Check(Use(proxy, 0), "Proxy F ignition");
        Chain(proxy, 0, true);
        Check(Pick(HintMsg.SpSummon, Card(Twin, CardLocation.Extra), Card(Mixousia, CardLocation.Extra)).Id == Mixousia,
            "offer-driven Mixousia Fusion");
        Check(!_ai.OnSelectCard(new[] { king, proxy, witch }, 2, 2, HintMsg.FusionMaterial, false).Contains(king),
            "fuse Proxy and Witch");
        End();
        var mix = Place(Mixousia, Field, 1);
        Bot.MonsterZone[2] = null;
        _duel.Player = 1;
        var enemy = Card(89631139, Field, 1);
        _duel.Fields[1].MonsterZone[0] = enemy;
        Check(!Use(mix, 0) && Use(mix, 1), "skip attribute change and accept opponent-turn Fusion");
        Chain(mix, 1, true);
        Check(Pick(HintMsg.SpSummon, Card(Chimera, CardLocation.Extra), Card(Aeon, CardLocation.Extra)).Id == Aeon, "choose Aeon");
        Check(Pick(HintMsg.FusionMaterial, king, twin) == twin, "banish Twin over live King");
        Check(_ai.OnSelectCard(new[] { king }, 0, 1, HintMsg.FusionMaterial, true).Count == 0, "stop after legal pair");
        var spareKing = Place(King, Grave);
        Check(_ai.OnSelectCard(new[] { spareKing }, 0, 1, HintMsg.FusionMaterial, true).Count == 0,
            "decline a third material against one opposing card");
        _duel.Fields[1].Graveyard.Add(Card(18144506, Grave, 1));
        _duel.Fields[1].Graveyard.Add(Card(10045474, Grave, 1));
        Check(_ai.OnSelectCard(new[] { king, spareKing }, 0, 1, HintMsg.FusionMaterial, true).Single() == spareKing,
            "Aeon can answer three public cards with the spare King while keeping the live one");
        End();
        Chain(Card(Aeon, Field), 0, true);
        var set = new ClientCard(0, Spell, 0, (int)CardPosition.FaceDownDefence) { Controller = 1 };
        var wipe = _ai.OnSelectCard(new[] { king, set, enemy }, 1, 2, HintMsg.Remove, false);
        Check(wipe.Count == 2 && wipe.All(c => c.Controller == 1), "Aeon removes two opposing cards including unknown backrow");
        Check(!_ai.OnSelectYesNo(Aeon * 16 + 2), "decline optional Extra Deck inspection");
        End();
        var aki = Place(Aki, Field, 2);
        Check(Use(king, 1), "trade expendable Akihiron on defense");
        Chain(king, 1);
        Check(Pick(HintMsg.Destroy, enemy, king, aki) == aki, "trade friendly first");
        Check(Pick(HintMsg.Destroy, king, enemy) == enemy, "trade matching enemy second");
        Check(_ai.OnSelectCard(new[] { king, set }, 0, 1, HintMsg.Destroy, true).Count == 0, "finish balanced selection");
        End();
        var mace = Place(Mace, Hand);
        var fusion = Place(Fusion, Spell);
        Check(Use(fusion, 0), "spent King opens Chimera response");
        Chain(fusion, 0, true);
        Check(Pick(HintMsg.SpSummon, Card(King, CardLocation.Extra), Card(Chimera, CardLocation.Extra)).Id == Chimera, "pick Guardian Chimera");
        var selected = _ai.OnSelectCard(new[] { mix, aki, king, mace }, 3, 3, HintMsg.FusionMaterial, false);
        Check(selected.Contains(mace) && selected.Contains(king) && selected.Contains(aki), "Chimera keeps Mixousia");
        End();
        Chain(Card(LittleKnight, Field), 1);
        Check(Pick(HintMsg.Remove, king, enemy) == enemy, "S:P takes opposing second target");
        End();
    }

    private void TatsuLine()
    {
        var horse = Place(Tatsu, Field);
        Chain(horse, 1, true);
        var pool = new[] { Card(Sheep), Card(Goblin), Card(Mace), Card(Ghattic) };
        var chosen = _ai.OnSelectCard(pool, 1, 5, HintMsg.ToGrave, false);
        Check(chosen.Count == 3 && chosen.All(c => c.IsCode(Ghattic, Goblin, Mace)), "solo Tatsu sends the Ghattic group");
        End();
        var ghattic = Place(Ghattic, Field);
        var mace = Place(Mace, Field, 1);
        Chain(mace, 1, true);
        Check(Pick(HintMsg.Destroy, mace, ghattic) == ghattic, "leave Mace for the Fusion grave effect");
        End();
        var king = Place(King, Field);
        var party = Place(Party, Hand);
        var fusion = Place(Fusion, Grave);
        Chain(king, 0, true);
        var send = _ai.OnSelectCard(new[] { Card(Ghattic), Card(King, CardLocation.Extra), Card(Sheep), Card(Aki) },
            3, 3, HintMsg.ToGrave, false);
        Check(send.All(c => c.IsCode(King, Sheep, Aki)), "Tatsu King sends Shleepy and Akihiron");
        End();
        var sheep = Place(Sheep, Grave);
        var spareKing = Place(King, Grave);
        Check(!Use(spareKing, 2) && Use(fusion, 1), "with Bone Party in hand conserve spare King");
        Chain(fusion, 1, true);
        Check(Pick(HintMsg.Destroy, king, mace) == mace, "Fusion destroys Mace");
        Check(Pick(HintMsg.AddToHand, Card(Burst), Card(Mictlan)).Id == Mictlan, "Fusion gets Mictlan with Party held");
        End();
        Bot.MonsterZone[1] = null;
        mace.Location = Grave;
        Bot.Graveyard.Add(mace);
        var aki = Place(Aki, Field, 1);
        Chain(party, 0, true);
        Check(Pick(HintMsg.Destroy, king, aki) == aki && Pick(HintMsg.OperateCard, Card(Witch), Card(Blade)).Id == Blade,
            "trade Akihiron for Blade");
        End();
        var blade = Place(Blade, Field, 1);
        Chain(Place(Mictlan, Spell, 5), 0, true);
        Check(Pick(HintMsg.SpSummon, Card(Goblin, Grave), sheep) == sheep, "field spell brings back Shleepy");
        End();
        Bot.Graveyard.Remove(sheep);
        sheep.Location = Field;
        Bot.MonsterZone[2] = sheep;
        Chain(sheep, 1, true);
        Check(Pick(HintMsg.SpSummon, Card(Twin, CardLocation.Extra)).Id == Twin, "Shleepy takes Twin");
        End();
        Bot.MonsterZone[1] = Bot.MonsterZone[2] = null;
        sheep.Location = blade.Location = Grave;
        Bot.Graveyard.Add(sheep);
        Bot.Graveyard.Add(blade);
        var twin = Place(Twin, Grave);
        Chain(twin, 1, true);
        Check(Pick(HintMsg.SpSummon, sheep, blade) == blade, "Twin revives Blade");
        End();
        Place(Horn, Hand);
        var witch = Place(Witch, Field, 1);
        Chain(witch, 0, true);
        Check(Pick(HintMsg.AddToHand, Card(Goblin), Card(Sheep)).Id == Sheep, "Witch searches second Shleepy");
        End();
        var second = Place(Sheep, Hand);
        Check(Use(second, 0), "Shleepy hand summon remains live after field fusion");
        Bot.Hand.Remove(second);
        second.Location = Field;
        Bot.MonsterZone[2] = second;
        Check(Use(witch, 1), "revive spent Mace for Link material");
        Chain(witch, 1, true);
        Check(Pick(HintMsg.Destroy, witch, second) == second, "destroy second Shleepy while keeping Witch");
        End();
    }

    private void Branches()
    {
        var twin = Place(Twin, Grave);
        var ghattic = Place(Ghattic, Field);
        var sheep = Place(Sheep, Hand);
        var horse = Place(Tatsu, Hand);
        var main = _duel.MainPhase;
        main.ActivableCards.Add(horse);
        main.ActivableCards.Add(sheep);
        main.ActivableIndexes.Add(0);
        main.ActivableIndexes.Add(1);
        main.ActivableDescs.Add(Tatsu * 16);
        main.ActivableDescs.Add(Sheep * 16);
        var action = _ai.OnSelectIdleCmd(main);
        Check(action.Action == MainPhaseAction.MainAction.Activate && action.Index == 1, "preserve hand Tatsu for Shleepy");
        Chain(Card(Witch, Field), 0, true);
        Check(Pick(HintMsg.AddToHand, Card(Goblin), Card(Horn)).Id == Horn, "Angwitch after Twin takes Horn");
        End();
        var king = Place(King, Field, 1);
        var enemy = Card(89631139, Field, 1);
        _duel.Fields[1].MonsterZone[0] = enemy;
        Check(!Use(king, 1), "hold the trade while setting up");
        var field = Place(Mictlan, Spell, 5);
        var goblin = Place(Goblin, Grave);
        Check(Use(field, 0), "Mictlan accepts a revival");
        Chain(field, 0);
        Check(Pick(HintMsg.Target, goblin, twin) == twin, "target the higher destroyed level");
        _duel.SolvingChainIndex = 1;
        Check(Pick(HintMsg.SpSummon, Card(Sheep, Grave), goblin) == goblin, "leave Shleepy to Twin Dragon");
        End();
        _duel.Phase = DuelPhase.End;
        Chain(field, 1);
        Check(Pick(HintMsg.Set, Card(Fusion, Grave), Card(Party, Grave)).Id == Party, "reset Bone Party at end phase");
        End();
        _duel.Player = 1;
        _duel.Phase = DuelPhase.Main1;
        var combined = Place(Combined, Field, 2);
        var trap = Place(Burst, Spell, 1);
        Check(!Use(trap, 0), "decline Cranium Burst without an opposing effect");
        Chain(enemy, 0);
        Check(Use(trap, 0), "negate with Cranium Burst");
        Chain(trap, 0);
        Check(Pick(HintMsg.Faceup, king, combined) == combined, "reduce Combined Creation");
        End();
        var horn = Place(Horn, Grave);
        Check(!Use(horn, 1), "decline a three-card trade against one enemy");
        var other = Card(46986414, Field, 1);
        _duel.Fields[1].MonsterZone[1] = other;
        Check(Use(horn, 1), "accept Horn with a spare and two opposing targets");
        Chain(horn, 1);
        Check(Pick(HintMsg.Destroy, combined, ghattic) == ghattic, "protect Combined Creation");
        Check(_ai.OnSelectCard(new[] { enemy, king, other }, 2, 2, HintMsg.Destroy, false).All(c => c.Controller == 1),
            "take two opposing cards");
        End();
        var mace = Place(Mace, Hand);
        Check(Use(mace, 0), "Mace steal with Combined Creation active");
        Chain(mace, 0);
        Check(Pick(HintMsg.Control, other, enemy) == enemy, "take the larger monster");
        End();
        _duel.Player = 0;
        _duel.Fields[1].LifePoints = 4500;
        combined.CanDirectAttack = true;
        Check(_ai.Executor.OnSelectAttackTarget(combined, new[] { other }) != null && _ai.OnSelectBattleDirectAttack(),
            "choose lethal direct attack when offered");
        Bot.MonsterZone[0] = null;
        Bot.Hand.Clear();
        _duel.Player = 1;
        Check(!Use(Card(Fusion, Spell), 0), "do not attempt Chimera after losing a material");
    }

    private void NativePrompts()
    {
        var king = Place(King, Field);
        Check(_ai.OnSelectEffectYn(king, -1), "generic optional Creation King mill on Fusion Summon");
        Check(_ai.OnSelectChain(new[] { king }, new[] { -1 }, new[] { false }, 0) == -1,
            "an unlabeled quick effect is not the Fusion trigger");
        var field = Place(Mictlan, Spell, 5);
        Check(_ai.OnSelectEffectYn(field, -1), "generic Mictlan trigger for revival or End Phase recovery");
        var aeon = Place(Aeon, Field, 1);
        _duel.Fields[1].MonsterZone[0] = Card(89631139, Field, 1);
        Check(_ai.OnSelectEffectYn(aeon, -1), "generic Aeon trigger with a public target");
        Check(!Use(aeon, 1), "keep the optional attribute change separate");
    }

    private void FreeChainWindows()
    {
        Place(Witch, Field);
        Place(Tatsu, Hand);
        var fusion = Place(Fusion, Hand);
        var party = Place(Party, Hand);
        var sheep = Place(Sheep, Hand);
        Place(Ghattic, Field, 1);
        foreach (var card in new[] { fusion, party, sheep })
            Check(_ai.OnSelectChain(new[] { card }, new[] { card.Id * 16 }, new[] { false }, 0) == -1,
                "wait for idle command before " + card.Name);
        Chain(Card(10045474, Spell, 1), 0);
        _duel.LastChainTargets.Add(Bot.MonsterZone[0]);
        Check(_ai.OnSelectChain(new[] { party }, new[] { Party * 16 }, new[] { false }, 0) == 0,
            "a targeted monster still permits the Bone Party dodge");
    }

    private void GoblinMaterials(bool holdingTatsu)
    {
        var goblin = Place(Goblin, Grave);
        var ghattic = Place(Ghattic, Field);
        Chain(goblin, 1);
        End();
        var fusion = Place(Fusion, Hand);
        Check(Use(fusion, 0), "Fusion counts the grave Goblin and field Ghattic together");
        Bot.Graveyard.Remove(goblin);
        var twin = Place(Twin, Field, 1);
        if (holdingTatsu) Place(Tatsu, Hand);
        Chain(twin, 0, true);
        var pool = new[] { Card(Mace), Card(Horn), Card(Combined), Card(Tatsu), Card(Sheep) };
        var pair = _ai.OnSelectCard(pool, 1, 2, HintMsg.AddToHand, false);
        Check(pair.Count == 2 && pair.All(c => c.IsCode(Sheep, holdingTatsu ? Mace : Tatsu)),
            "Twin remembers the shuffled Goblin and avoids a duplicate Tatsu");
        End();
        Bot.MonsterZone[1] = null;
        twin.Location = Grave;
        Bot.Graveyard.Add(twin);
        var sheep = Place(Sheep, Field, 1);
        var horse = Bot.Hand.FirstOrDefault(c => c.IsCode(Tatsu)) ?? Place(Tatsu, Hand);
        var mace = Place(Mace, Hand);
        Chain(sheep, 1, true);
        Pick(HintMsg.SpSummon, Card(King, CardLocation.Extra));
        Check(!_ai.OnSelectCard(new[] { mace, horse, sheep, ghattic }, 3, 3, HintMsg.FusionMaterial, false).Contains(mace),
            "Goblin line preserves Mace for the opponent's turn");
    }

    private void GoblinFinish()
    {
        Place(King, Grave);
        Place(Combined, Grave);
        Place(Twin, Grave);
        Place(Ghattic, Grave);
        Place(Sheep, Grave);
        Place(Aki, Grave);
        var party = Place(Party, Hand);
        var field = Place(Mictlan, Spell, 5);
        Check(!Use(field, 0), "wait for Bone Party before Mictlan revives Shleepy");
        Bot.Hand.Remove(party);
        Check(Use(field, 0), "Mictlan can revive Shleepy as Blade arrives");
        var witch = Place(Witch, Field);
        var blade = Place(Blade, Field, 1);
        var horn = Place(Horn, Field, 2);
        Check(!Use(witch, 1), "keep Angwitch for the Goblin route's Link Summon");
        Check(!Special(Bot.ExtraDeck.First(c => c.IsCode(Proxy))), "do not spend Horn on Proxy after sacrificing King");
        Check(Special(Bot.ExtraDeck.First(c => c.IsCode(LittleKnight))), "finish the Goblin route with Little Knight");
        Check(!_ai.OnSelectCard(new[] { horn, witch, blade }, 2, 2, HintMsg.LinkMaterial, false).Contains(horn),
            "use Angwitch and Blade while keeping Horn");
    }

    private void ExtraBody()
    {
        var king = Place(King, Field);
        var witch = Place(Witch, Field, 1);
        var sheep = Place(Sheep, Field, 2);
        var goblin = Place(Goblin, Hand);
        Chain(sheep, 1, true);
        Pick(HintMsg.SpSummon, Card(Twin, CardLocation.Extra));
        var pair = _ai.OnSelectCard(new[] { king, witch, sheep, goblin }, 2, 2, HintMsg.FusionMaterial, false);
        Check(pair.Contains(goblin) && pair.Contains(sheep), "Twin uses hand Goblin and Shleepy, leaving Angwitch for Proxy");
        End();
        Place(Twin, Grave);
        var aki = Place(Aki, Field, 3);
        var fusion = Place(Fusion, Grave);
        var party = Place(Party, Hand);
        Check(!Use(fusion, 1), "do not banish Fusion when Party can trade Akihiron");
        Chain(party, 0, true);
        Check(Pick(HintMsg.Destroy, sheep, aki) == aki, "leave Shleepy for Dark Blade");
        End();
        Place(Combined, Grave);
        Chain(Card(Sheep, Grave), 2, true);
        Check(Pick(HintMsg.ToGrave, Card(Fusion), Card(Tatsu)).Id == Tatsu, "mill a fifth monster name when Combined is already live");
    }

    private void Interrupted()
    {
        var witch = Place(Witch, Field);
        var party = Place(Party, Hand);
        Chain(witch, 0);
        End(true);
        Check(!Use(witch, 1) && !_ai.HaveSelectedCards(), "negation never invents revival or pending targets");
        Check(Use(party, 0), "Bone Party recovers an interrupted search");
        Chain(party, 0, true);
        Check(Pick(HintMsg.OperateCard, Card(Mace), Card(Goblin)).Id == Goblin, "spent Angwitch pivots to Goblin");
        End();
        Chain(Card(94145021, Grave, 1), 0);
        End();
        Check(!Use(witch, 0), "Droll blocks search");
        _duel.Turn++;
        _ai.OnNewTurn();
        Check(Use(witch, 0), "next turn resets Droll");
        Chain(Card(Party, Spell), 0, true);
        Check(Pick(HintMsg.OperateCard, Card(Mace), Card(Witch), Card(Goblin)).Id == Goblin, "avoid duplicate Angwitch");
        Bot.MonsterZone[0] = null;
        Check(Pick(HintMsg.OperateCard, Card(Mace), Card(Witch), Card(Goblin)).Id == Witch, "reset spent search on new turn");
        End();
        var combined = Place(Combined, Grave);
        Place(Ghattic, Grave);
        Place(Goblin, Grave);
        Place(Sheep, Grave);
        Place(Blade, Grave);
        Check(!Special(combined), "reject four-name recycle");
        Place(Witch, Grave);
        var horn = Place(Horn, Grave);
        Check(Special(combined), "accept five-name recycle");
        var recycle = _ai.OnSelectCard(Bot.Graveyard.Where(c => c != combined).ToList(), 5, 5, HintMsg.ToDeck, true);
        Check(!recycle.Contains(horn) && recycle.Select(c => c.Id).Distinct().Count() == 5, "save Horned Dragon for revival");
        _ai.CleanSelectMaterials();
        Chain(Card(Combined, Field), 1, true);
        Check(Pick(HintMsg.SpSummon, Card(Blade, Grave), horn) == horn, "revive Horned Dragon");
        End();
    }

    public static void Main(string[] args)
    {
        NamedCardsManager.Init(Path.GetFullPath(args[0]));
        var section = MainDeck;
        foreach (var raw in File.ReadAllLines(args[1]))
        {
            if (raw.Trim() == "#extra") section = Extra;
            if (raw.Trim() == "!side") break;
            int id;
            if (int.TryParse(raw.Trim(), out id)) section.Add(id);
        }
        Check(MainDeck.Count == 40 && Extra.Count == 9 && MainDeck.Concat(Extra).All(id => NamedCard.Get(id) != null),
            "Standard card database and deck counts");
        new MementoChecks().AngwitchLine();
        new MementoChecks().GoblinAndRecovery();
        new MementoChecks().ExtraAndDefense();
        new MementoChecks().Interrupted();
        new MementoChecks().Branches();
        new MementoChecks().TatsuLine();
        new MementoChecks().NativePrompts();
        new MementoChecks().FreeChainWindows();
        new MementoChecks().GoblinMaterials(false);
        new MementoChecks().GoblinMaterials(true);
        new MementoChecks().GoblinFinish();
        new MementoChecks().ExtraBody();
        Console.WriteLine("Passed " + _checks + " synthetic checks.");
    }
}
