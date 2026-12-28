// From a WindBot output directory in a Visual Studio Developer PowerShell:
// csc /langversion:6 /r:WindBot.exe /out:PhantomKnightsChecks.exe <path-to-this-file>
// .\PhantomKnightsChecks.exe <absolute-path-to-DeckWorkshop\Data\standard\cards.cdb>
// Synthetic callbacks only. The game server supplies legal offers during a duel.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using WindBot;
using WindBot.Game;
using WindBot.Game.AI;
using WindBot.Game.AI.Decks;
using YGOSharp.OCGWrapper;
using YGOSharp.OCGWrapper.Enums;
using L = YGOSharp.OCGWrapper.Enums.CardLocation;
using C = WindBot.Game.AI.Decks.PhantomKnightsExecutor.CardId;
using A = WindBot.Game.MainPhaseAction.MainAction;

internal static class PhantomKnightsChecks
{
    private static Duel _duel;
    private static GameAI _ai;
    private static List<NamedCard> _deck;
    private static int _checks;
    private static ClientField Bot { get { return _duel.Fields[0]; } }

    private static void Check(bool success, string name)
    {
        if (!success) throw new Exception(name);
        ++_checks;
        Console.WriteLine("OK " + name);
    }

    private static void Stat(ClientCard card, string name, int value)
    {
        typeof(ClientCard).GetProperty(name).SetValue(card, value);
    }

    private static ClientCard Card(int id, L zone, int player = 0)
    {
        var card = new ClientCard(id, zone, 0, (int)CardPosition.FaceUpAttack) { Controller = player };
        if (id == 0) return card;
        foreach (string key in new[] { "Type", "Level", "Attack", "Defense", "Attribute", "Race", "LinkMarker" })
            Stat(card, key, (int)card.Data.GetType().GetProperty(key).GetValue(card.Data));
        if (card.HasType(CardType.Xyz | CardType.Link))
        {
            Stat(card, card.HasType(CardType.Xyz) ? "Rank" : "LinkCount", card.Level);
            Stat(card, "Level", 0);
        }
        return card;
    }

    private static void Start(params int[] hand)
    {
        _duel = new Duel { Turn = 1, Player = 0, Phase = DuelPhase.Main1 };
        string[] lines = File.ReadAllLines("Decks/AI_PhantomKnights.ydk");
        _deck = lines.TakeWhile(x => x != "#extra").Where(x => x.Length != 0 && char.IsDigit(x[0]))
            .Select(x => NamedCard.Get(int.Parse(x))).ToList();
        var extra = lines.SkipWhile(x => x != "#extra").Skip(1).TakeWhile(x => x != "!side")
            .Select(x => NamedCard.Get(int.Parse(x))).ToList();
        if (_deck.Count != 40 || extra.Count != 15 || _deck.Concat(extra).Contains(null))
            throw new Exception("Expected a complete Phantom Knights stock list");
        Bot.Init(_deck.Count, 0, 0);
        Bot.SetInitialDeck(_deck);
        _duel.Fields[1].Init(40, 0, 1);
        Bot.LifePoints = _duel.Fields[1].LifePoints = 8000;
        foreach (var card in extra)
            _duel.AddCard(L.Extra, Card(card.Id, L.Extra), 0, Bot.ExtraDeck.Count,
                (int)CardPosition.FaceDownDefence, card.Id);
        foreach (int id in hand) Put(id, L.Hand);
        _ai = new GameAI(new GameClient(new WindBotInfo { Chat = false }), _duel);
        _ai.Executor = new PhantomKnightsExecutor(_ai, _duel);
        _ai.OnNewTurn();
        _ai.OnNewPhase();
    }

    private static ClientCard Put(int id, L zone, int slot = 0, int player = 0)
    {
        ClientCard card = Card(id, zone, player);
        if (player == 0)
        {
            if (card.Data.IsExtraCard())
            {
                card = Bot.ExtraDeck.First(c => c.IsCode(id));
                _duel.RemoveCard(L.Extra, card, 0, card.Sequence);
            }
            else
            {
                _deck.RemoveAt(_deck.FindIndex(c => c.Id == id));
                Bot.Deck.RemoveAt(Bot.Deck.Count - 1);
                Bot.SetInitialDeck(_deck);
            }
        }
        _duel.AddCard(zone, card, player, slot, (int)CardPosition.FaceUpAttack, card.RawId);
        return card;
    }

    private static void Move(ClientCard card, L zone, int slot = 0)
    {
        var from = card.Location;
        _duel.RemoveCard(from, card, 0, card.Sequence);
        card.LastLocation = from;
        _duel.AddCard(zone, card, 0, slot, (int)CardPosition.FaceUpAttack, card.RawId);
        _ai.OnMove(card, 0, (int)from, 0, (int)zone);
    }

    private static ClientCard Hand(int id)
    {
        return Bot.Hand.First(c => c.IsCode(id));
    }

    private static ClientCard Extra(int id)
    {
        return Bot.ExtraDeck.First(c => c.IsCode(id));
    }

    private static MainPhase Menu()
    {
        return _duel.MainPhase = new MainPhase { CanEndPhase = true };
    }

    private static void Offer(MainPhase menu, ClientCard card, A action, int description = 0)
    {
        if (action == A.Activate)
        {
            menu.ActivableIndexes.Add(menu.ActivableCards.Count);
            menu.ActivableCards.Add(card);
            menu.ActivableDescs.Add(description);
        }
        else
        {
            var cards = action == A.Summon ? menu.SummonableCards : menu.SpecialSummonableCards;
            card.ActionIndex[action == A.Summon ? 0 : 1] = cards.Count;
            cards.Add(card);
        }
    }

    private static void Link(ClientCard card, int offset = 0)
    {
        _duel.SolvingChainIndex = 0;
        _ai.OnChaining(card, card.Controller);
        _duel.LastChainPlayer = card.Controller;
        _duel.CurrentChain.Add(card);
        _duel.CurrentChainInfo.Add(new ChainInfo(card, card.Controller, card.Id * 16 + offset));
    }

    private static void Resolve(bool negated = false)
    {
        for (int i = _duel.CurrentChain.Count; i >= 1; --i)
        {
            _duel.SolvingChainIndex = i;
            if (i == 1 && negated) _duel.NegatedChainIndexList.Add(i);
            _ai.OnChainSolved(i);
        }
        _ai.OnChainEnd();
        _duel.SolvingChainIndex = 0;
        _duel.CurrentChain.Clear();
        _duel.CurrentChainInfo.Clear();
        _duel.NegatedChainIndexList.Clear();
        _duel.LastChainPlayer = -1;
    }

    private static ClientCard Pick(int hint, params ClientCard[] cards)
    {
        var pick = _ai.OnSelectCard(cards, 1, 1, hint, false).Single();
        if (!cards.Contains(pick)) throw new Exception("Selected an unavailable card");
        return pick;
    }

    private static void Stock()
    {
        Start(C.Decayed, C.Boots, C.Soleret, C.Fog, C.MaxxC);
        Check(Bot.DeckTrackingActive && Bot.Deck.Count == 35 && Bot.ExtraDeck.Count == 15
            && Bot.GetCardCountInDeck(C.Boots) == 1, "Track the 40/15 list without querying hidden deck slots");
        Check(Extra(C.FourDragons).RawId == 90091225 && Extra(C.FourDragons).Id == C.FourDragons,
            "Recognize the installed Four Heavenly Dragons printing");
        Check(Extra(C.Scythe).Rank == 3 && Extra(C.Scythe).Level == 0
            && Extra(C.Cherubini).LinkCount == 2, "Keep Xyz ranks separate from monster levels");
    }

    private static void RequiemResponse(bool reverse)
    {
        Start();
        _duel.Player = 1;
        var boss = Put(C.Requiem, L.MonsterZone);
        boss.RawOverlays.AddRange(new[] { C.Rebellion, C.Boots });
        var enemy = Put(95492061, L.MonsterZone, 0, 1);
        Link(enemy);
        Check(_ai.OnSelectChain(new[] { boss }, new[] { C.Requiem * 16 + 1 }, new[] { false }) == 0,
            "Use Dark Requiem against a monster activation");
        Link(boss, 1);
        var rebellion = Card(C.Rebellion, L.Overlay);
        var spare = Card(C.Boots, L.Overlay);
        Check(Pick(HintMsg.RemoveXyz, reverse ? new[] { spare, rebellion } : new[] { rebellion, spare }) == spare,
            "Keep Dark Rebellion attached for a later response");
        boss.RawOverlays.Remove(spare.Id);
        Put(spare.Id, L.Grave);
        var sword = Put(C.BreakSword, L.Grave);
        var shaman = Put(C.Shaman, L.Grave);
        _duel.SolvingChainIndex = 2;
        Check(Pick(HintMsg.SpSummon, sword, shaman) == shaman, "Recover Shaman after the negate");
        Resolve();
        Check(boss.Overlays.SequenceEqual(new[] { C.Rebellion }), "Preserve the observed remaining overlay");
    }

    private static void RankUpSelection()
    {
        Start();
        var spell = Put(C.RankUp, L.SpellZone);
        var dragon = Put(C.Rebellion, L.MonsterZone, 0);
        var scythe = Put(C.Scythe, L.MonsterZone, 2);
        var soleret = Put(C.Soleret, L.Removed);
        var boots = Put(C.Boots, L.Grave);
        Check(_ai.OnSelectEffectYn(spell, C.RankUp * 16), "Rank up the available Dark Rebellion");
        Link(spell);
        Check(Pick(HintMsg.SpSummon, boots, soleret) == soleret, "Target a face-up banished Knight before ranking up");
        _duel.SolvingChainIndex = 1;
        Move(soleret, L.MonsterZone, 1);
        Stat(soleret, "Disabled", 1);
        Check(Pick(HintMsg.XyzMaterial, scythe, dragon) == dragon, "Use Rebellion instead of Scythe for Requiem");
        Check(Pick(HintMsg.SpSummon, Extra(C.Requiem)).IsCode(C.Requiem), "Honor the offered Rank 5");
        Resolve();
    }

    private static void FogResponse(bool disabled)
    {
        Start();
        _duel.Turn = 2;
        _duel.Player = 1;
        _ai.OnNewTurn();
        var fog = Put(C.Fog, L.SpellZone);
        fog.Position = (int)CardPosition.FaceDownDefence;
        var enemy = Put(95492061, L.MonsterZone, 0, 1);
        var other = Put(10443957, L.MonsterZone, 1, 1);
        var own = Put(C.Bardiche, L.MonsterZone, 5);
        if (disabled) Stat(enemy, "Disabled", 1);
        Link(enemy);
        bool accept = _ai.OnSelectChain(new[] { fog }, new[] { 0 }, new[] { false }) == 0;
        Check(accept != disabled, "Spend Fog Blade only on a live responding monster, disabled " + disabled);
        if (accept)
        {
            fog.Position = (int)CardPosition.FaceUpAttack;
            Link(fog, -C.Fog * 16);
            Check(Pick(HintMsg.Faceup, own, other, enemy) == enemy,
                "Target the activating monster over a larger unrelated body");
        }
        Resolve();
    }

    private static void SoleretTargets(bool reverse)
    {
        Start();
        var soleret = Put(C.Soleret, L.Grave);
        var scythe = Put(C.Scythe, L.MonsterZone);
        var first = Put(C.Decayed, L.MonsterZone, 1);
        var second = Put(C.Greaves, L.MonsterZone, 2);
        Link(soleret, 2);
        Move(soleret, L.Removed);
        var offered = reverse ? new[] { second, first, scythe } : new[] { scythe, first, second };
        var chosen = _ai.OnSelectCard(offered, 1, 2, HintMsg.Target, false);
        Check(chosen.Count == 2 && chosen.Contains(first) && chosen.Contains(second),
            "Raise two Levels for Rebellion without raising Scythe's Rank");
        Resolve();
    }

    private static void TriggerAfterResponse(bool missing)
    {
        Start();
        var cloak = Put(C.Decayed, L.MonsterZone);
        Link(cloak, 1);
        Link(Put(14558127, L.Grave, 0, 1));
        Link(Put(C.CalledByTheGrave, L.SpellZone));
        _duel.NegatedChainIndexList.Add(2);
        _duel.SolvingChainIndex = 1;
        if (missing)
            Check(Pick(HintMsg.AddToHand, Card(C.Greaves, L.Deck)).Id == C.Greaves,
                "Use the remaining legal search when Boots is absent");
        else
            Check(Pick(HintMsg.AddToHand, Card(C.Greaves, L.Deck), Card(C.Boots, L.Deck)).Id == C.Boots,
                "Resolve the original Cloak search after Called by the Grave answers Ash");
        Resolve();
    }

    private static void OpeningChoice(bool reverse)
    {
        Start(C.Decayed, C.Soleret, C.AshBlossomJoyousSpring, C.MaxxC, C.InfiniteImpermanence);
        var cloak = Hand(C.Decayed);
        var soleret = Hand(C.Soleret);
        var main = Menu();
        Offer(main, reverse ? soleret : cloak, A.Summon);
        Offer(main, reverse ? cloak : soleret, A.Summon);
        Offer(main, soleret, A.SpSummon);
        Offer(main, cloak, A.Activate, C.Decayed * 16);
        var action = _ai.OnSelectIdleCmd(main);
        Check(action.Action == A.SpSummon || action.Action == A.Activate
            || action.Action == A.Summon && main.SummonableCards[action.Index] == cloak,
            "Choose a live starter from competing normal and special summons");
        Check(Bot.Hand.Count == 5 && Bot.GetMonsterCount() == 0 && Bot.Graveyard.Count == 0,
            "Compare continuations without moving cards");
        var field = typeof(PhantomKnightsExecutor).GetField("_decision",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        var plan = field == null ? null : field.GetValue(_ai.Executor);
        Check(plan != null && (int)plan.GetType().GetField("Roots").GetValue(plan) >= 2
            && (int)plan.GetType().GetField("Depth").GetValue(plan) >= 2,
            "Evaluate multiple offered roots and at least one subsequent play");
    }

    private static void SearchLock(bool negated)
    {
        Start(C.Decayed, C.AshBlossomJoyousSpring, C.MaxxC, C.CalledByTheGrave, C.InfiniteImpermanence);
        var cloak = Hand(C.Decayed);
        Move(cloak, L.MonsterZone);
        Link(cloak, 1);
        _duel.SolvingChainIndex = 1;
        Check(Pick(HintMsg.AddToHand, Card(C.Scales, L.Deck), Card(C.Boots, L.Deck)).Id == C.Boots,
            "Search Silent Boots as the second body");
        var boots = Put(C.Boots, L.Hand);
        Resolve();
        Link(Put(94145021, L.Grave, 0, 1));
        if (negated)
        {
            var called = Hand(C.CalledByTheGrave);
            Move(called, L.SpellZone);
            Link(called, -C.CalledByTheGrave * 16);
        }
        Resolve(negated);
        var main = Menu();
        Offer(main, boots, A.SpSummon);
        Check(_ai.OnSelectIdleCmd(main).Action == A.SpSummon, "Use Boots after the search window");
        Move(boots, L.MonsterZone, 1);
        main = Menu();
        Offer(main, Extra(C.Cherubini), A.SpSummon);
        Offer(main, Extra(C.Scythe), A.SpSummon);
        var action = _ai.OnSelectIdleCmd(main);
        Check(action.Action == A.SpSummon && main.SpecialSummonableCards[action.Index].Id
            == (negated ? C.Cherubini : C.Scythe),
            negated ? "Retain the Cherubini loop after negated Droll" : "Recruit directly through Scythe under Droll");
        int hint = negated ? HintMsg.LinkMaterial : HintMsg.XyzMaterial;
        var materials = _ai.OnSelectCard(new[] { boots, cloak }, 2, 2, hint, false);
        Check(materials.Count == 2 && materials.Contains(cloak) && materials.Contains(boots),
            "Use the two offered Level 3 monsters");
    }

    private static void CherubiniPayment()
    {
        Start();
        var link = Put(C.Cherubini, L.MonsterZone, 5);
        Put(C.Boots, L.Grave);
        Put(C.Decayed, L.Grave);
        Stat(link, "Disabled", 1);
        Check(!_ai.OnSelectEffectYn(link, 96), "Decline the separate destruction substitution");
        var main = Menu();
        Offer(main, link, A.Activate, C.Cherubini * 16);
        Check(_ai.OnSelectIdleCmd(main).Action == A.Activate, "Pay Cherubini's mill even while disabled");
        Link(link);
        var payment = Pick(HintMsg.ToGrave, Card(C.Ancient, L.Deck), Card(C.Scales, L.Deck));
        Check(payment.Id == C.Scales, "Mill Torn Scales when Boots can start its revival");
        Put(payment.Id, L.Grave);
        Check(Pick(HintMsg.Faceup, link) == link, "Select Cherubini after paying the cost");
        Resolve(true);
        Check(Bot.HasInGraveyard(C.Scales), "The paid mill survives effect negation");
    }

    private static void TornScalesMill(bool reverse, bool disabled, bool taxed = false)
    {
        Start(C.AshBlossomJoyousSpring, C.MaxxC, C.InfiniteImpermanence);
        var link = Put(C.Cherubini, L.MonsterZone, 5);
        var scales = Put(C.Scales, L.Grave);
        var boots = Put(C.Boots, L.Grave);
        Put(C.Ancient, L.Removed);
        if (taxed)
        {
            Link(Put(C.MaxxC, L.Grave, 0, 1));
            Resolve();
        }
        if (disabled) Stat(link, "Disabled", 1);
        var main = Menu();
        if (reverse) Offer(main, boots, A.Activate, C.Boots * 16 + 1);
        Offer(main, link, A.Activate, C.Cherubini * 16);
        if (!reverse) Offer(main, boots, A.Activate, C.Boots * 16 + 1);
        var action = _ai.OnSelectIdleCmd(main);
        Check(action.Action == A.Activate && main.ActivableCards[action.Index] == link,
            "Pay Cherubini before banishing Boots with Torn Scales in grave");
        Link(link);
        var cost = Pick(HintMsg.ToGrave, Card(C.Boots, L.Deck), Card(C.Ancient, L.Deck), Card(C.Greaves, L.Deck));
        Check(cost.Id == C.Greaves, "Load Greaves even when the boost is negated");
        Put(cost.Id, L.Grave);
        Check(Pick(HintMsg.Faceup, link) == link, "Use the offered Cherubini target after the mill");
        Resolve(disabled);
        if (taxed) return;
        main = Menu();
        Offer(main, boots, A.Activate, C.Boots * 16 + 1);
        action = _ai.OnSelectIdleCmd(main);
        Check(action.Action == A.Activate && main.ActivableCards[action.Index] == boots,
            "Spend Boots on the next offer after the Greaves payment");
        Link(boots, 1);
        Move(boots, L.Removed);
        Resolve();
        Check(_ai.OnSelectEffectYn(scales, C.Scales * 16 + 1), "Scales can revive after Boots leaves the grave");
        Move(scales, L.MonsterZone, 1);
        Move(scales, L.Grave);
        Put(C.Scythe, L.MonsterZone, 1);
        var cloak = Put(C.Decayed, L.MonsterZone, 2);
        Link(cloak, 1);
        _duel.SolvingChainIndex = 1;
        Check(Pick(HintMsg.AddToHand, Card(C.Boots, L.Deck), Card(C.Soleret, L.Deck)).Id == C.Soleret,
            "Decayed finds Soleret when Greaves is already paid");
        Resolve();
    }

    private static void PaidDetach()
    {
        Start();
        var scythe = Put(C.Scythe, L.MonsterZone);
        scythe.RawOverlays.AddRange(new[] { C.Decayed, C.Boots });
        var main = Menu();
        Offer(main, scythe, A.Activate, C.Scythe * 16);
        Check(_ai.OnSelectIdleCmd(main).Action == A.Activate, "Activate Scythe for a deck summon");
        Link(scythe);
        var payment = Pick(HintMsg.RemoveXyz, Card(C.Decayed, L.Overlay), Card(C.Boots, L.Overlay));
        Check(payment.Id == C.Boots, "Detach the searchable Boots first");
        scythe.RawOverlays.Remove(payment.Id);
        var boots = Put(payment.Id, L.Grave);
        Link(Put(14558127, L.Grave, 0, 1));
        Resolve(true);
        main = Menu();
        Offer(main, boots, A.Activate, C.Boots * 16 + 1);
        Check(_ai.OnSelectIdleCmd(main).Action == A.Activate && scythe.OverlayCount == 1
            && Bot.GetMonsterCount() == 1, "Recover through paid Boots after Ash stops the recruit");
        Link(boots, 1);
        Move(boots, L.Removed);
        _duel.SolvingChainIndex = 1;
        var target = Pick(HintMsg.AddToHand, Card(C.Fog, L.Deck), Card(C.Veil, L.Deck));
        Check(target.Id == C.Fog || target.Id == C.Veil, "Use a legal remaining trap after losing the planned body");
        Resolve();
    }

    public static void Main(string[] args)
    {
        Config.Load(new string[0]);
        NamedCardsManager.Init(args.Single());
        Stock();
        RequiemResponse(false);
        RequiemResponse(true);
        RankUpSelection();
        FogResponse(false);
        FogResponse(true);
        SoleretTargets(false);
        SoleretTargets(true);
        TriggerAfterResponse(false);
        TriggerAfterResponse(true);
        OpeningChoice(false);
        OpeningChoice(true);
        SearchLock(false);
        SearchLock(true);
        CherubiniPayment();
        TornScalesMill(true, false);
        TornScalesMill(false, true);
        TornScalesMill(true, false, taxed: true);
        PaidDetach();
        Console.WriteLine("Passed " + _checks + " Phantom Knights synthetic checks");
    }
}
