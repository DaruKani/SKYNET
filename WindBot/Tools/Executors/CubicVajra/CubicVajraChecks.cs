// Synthetic client offers only. Pass an English cards.cdb and the matching AI_CubicVajra.ydk.
// The optional Vajra cases run only when the supplied list contains the prerelease printing.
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
using C = WindBot.Game.AI.Decks.CubicVajraExecutor.CardId;

internal sealed class CubicVajraChecks
{
    private const int Vajra = 100275004;
    private static readonly List<int> MainDeck = new List<int>();
    private static readonly List<int> Extra = new List<int>();
    private static int _passed;
    private static int _failed;
    private readonly Duel _duel = new Duel { Turn = 1, Phase = DuelPhase.Main1, IsNewRule = true, IsNewRule2020 = true };
    private readonly GameAI _ai;
    private ClientField Bot { get { return _duel.Fields[0]; } }
    private ClientField Enemy { get { return _duel.Fields[1]; } }

    private CubicVajraChecks()
    {
        Bot.Init(MainDeck.Count, 0, 0);
        Bot.SetInitialDeck(MainDeck.Select(NamedCard.Get));
        Enemy.Init(40, 0, 1);
        Bot.LifePoints = Enemy.LifePoints = 8000;
        foreach (int id in Extra)
            Bot.ExtraDeck.Add(Card(id, CardLocation.Extra));
        _ai = new GameAI(new GameClient(new WindBotInfo { Chat = false, Deck = "CubicVajra", Dialog = "default" }), _duel);
        _ai.Executor = new CubicVajraExecutor(_ai, _duel);
        _ai.OnNewTurn();
        _ai.OnNewPhase();
    }

    private static void Check(bool success, string label)
    {
        if (!success)
        {
            Console.WriteLine("FAIL " + label);
            _failed++;
            return;
        }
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
        if (!Bot.HasInDeck(id))
            throw new InvalidOperationException("No remaining copy of " + id);
        var card = Card(id, location);
        card.Sequence = slot;
        if (location == CardLocation.Hand)
            Bot.Hand.Add(card);
        if (location == CardLocation.MonsterZone)
            Bot.MonsterZone[slot] = card;
        if (location == CardLocation.SpellZone)
            Bot.SpellZone[slot] = card;
        if (location == CardLocation.Grave)
            Bot.Graveyard.Add(card);
        typeof(ClientField).GetMethod("TrackRemoveFromDeck", BindingFlags.NonPublic | BindingFlags.Instance)
            .Invoke(Bot, new object[] { card.RawId });
        Bot.Deck.RemoveAt(Bot.Deck.Count - 1);
        return card;
    }

    private ClientCard Boss(int id, int slot)
    {
        var card = Bot.ExtraDeck.First(c => c.Id == id);
        Bot.ExtraDeck.Remove(card);
        card.Location = CardLocation.MonsterZone;
        card.IsSpecialSummoned = true;
        card.Sequence = slot;
        Bot.MonsterZone[slot] = card;
        return card;
    }

    private void Chain(ClientCard card, int offset = 0)
    {
        // GameBehavior calls OnChaining while the previous link is still the newest.
        _duel.LastChainLocation = card.Location;
        _ai.OnChaining(card, card.Controller);
        _duel.CurrentChain.Add(card);
        _duel.CurrentChainInfo.Add(new ChainInfo(card, card.Controller, card.Id * 16 + offset));
        _duel.LastChainPlayer = card.Controller;
    }

    private void End(bool negateFirst = false)
    {
        for (int i = _duel.CurrentChain.Count; i > 0; --i)
        {
            _duel.SolvingChainIndex = i;
            if (negateFirst && i == 1)
                _duel.NegatedChainIndexList.Add(i);
            _ai.OnChainSolved(i);
        }
        _ai.OnChainEnd();
        _duel.LastChainPlayer = -1;
        _duel.LastChainLocation = 0;
        _duel.CurrentChain.Clear();
        _duel.CurrentChainInfo.Clear();
        _duel.SolvingChainIndex = 0;
        _duel.NegatedChainIndexList.Clear();
    }

    private ClientCard Pick(int hint, params ClientCard[] cards)
    {
        return _ai.OnSelectCard(cards, 1, 1, hint, false).Single();
    }

    private MainPhaseAction Idle(params ClientCard[] offers)
    {
        var main = _duel.MainPhase;
        main.ActivableCards.Clear();
        main.ActivableDescs.Clear();
        main.ActivableIndexes.Clear();
        main.CanEndPhase = true;
        foreach (var card in offers)
        {
            main.ActivableCards.Add(card);
            main.ActivableDescs.Add(card.Id * 16 + (card.Location == CardLocation.Grave ? 1 : 0));
            main.ActivableIndexes.Add(3 + main.ActivableIndexes.Count);
        }
        return _ai.OnSelectIdleCmd(main);
    }

    private void StandardOpening()
    {
        var bodhi = Place(C.Bodhi, CardLocation.Hand);
        Check(Idle(bodhi).Action == MainPhaseAction.MainAction.Activate, "Bodhi can start the engine");
        Bot.Hand.Remove(bodhi);
        Bot.SpellZone[0] = bodhi;
        bodhi.Location = CardLocation.SpellZone;
        Chain(bodhi);
        _duel.SolvingChainIndex = 1;
        var karma = Card(C.Karma);
        Check(_ai.OnSelectYesNo(C.Bodhi * 16 + 3), "take the optional Bodhi mill");
        Check(Pick(HintMsg.ToGrave, Card(C.Unification), karma, Card(C.Dharma)) == karma, "mill Karma for a missing starter");
        End();
        var sent = Place(C.Karma, CardLocation.Grave);
        Chain(sent, 2);
        _duel.SolvingChainIndex = 1;
        var duza = Card(C.Duza);
        Check(Pick(HintMsg.AddToHand, Card(C.Pritima), Card(C.Vijam), duza) == duza, "Karma finds Duza");
        Check(!_ai.HaveSelectedCards(), "search callbacks leave no queued targets");
    }

    private void WaveTargets()
    {
        var wave = Place(C.Wave, CardLocation.Hand);
        var duza = Place(C.Duza, CardLocation.MonsterZone);
        var boss = Boss(C.Infinity, 5);
        Check(!_ai.OnSelectEffectYn(wave, C.Wave * 16), "save Wave without an opponent");
        _duel.Turn = 3;
        Enemy.MonsterZone[0] = Card(C.Duza, CardLocation.MonsterZone, 1);
        Check(_ai.OnSelectEffectYn(wave, C.Wave * 16), "use Wave on a live battle turn");
        Bot.Hand.Remove(wave);
        Bot.SpellZone[0] = wave;
        wave.Location = CardLocation.SpellZone;
        Chain(wave);
        Check(Pick(HintMsg.Self, duza, boss) == boss, "Wave boosts Infinity over Duza");
        Check(Pick(HintMsg.Oppo, Enemy.MonsterZone[0]) == Enemy.MonsterZone[0], "use the offered public Wave target");
    }

    private void Placement()
    {
        Check(_ai.OnSelectPlace(C.Infinity, 1, 100u) == 32u, "place Infinity in the left extra zone");
        Check(_ai.OnSelectPlace(C.Infinity, 1, 68u) == 64u, "use the available right extra zone");
        Check(_ai.OnSelectPlace(C.Infinity, 1, 4u) == 4u, "respect an offer with no extra zone");
        Check(_ai.OnSelectPlace(C.Infinity, 1, 68u << 16) == (4u << 16), "do not redirect opposing placements");
    }

    private void SearchOpening()
    {
        var dimension = Place(C.Dimension, CardLocation.Hand);
        var vajra = Place(Vajra, CardLocation.Hand);
        var action = Idle(dimension, vajra);
        Check(action.Action == MainPhaseAction.MainAction.Activate && action.Index == 4, "lead Vajra before Dimension at its offered index");
        Check(!_ai.HaveSelectedCards(), "no target is queued before the search resolves");
        Bot.Hand.Remove(vajra);
        vajra.Location = CardLocation.SpellZone;
        Bot.SpellZone[0] = vajra;
        Chain(vajra);
        Chain(Card(C.MulcharmyFuwalos, CardLocation.Grave, 1));
        _duel.SolvingChainIndex = 1;
        var bodhi = Card(C.Bodhi);
        Check(Pick(HintMsg.AddToHand, Card(C.Vijam), Card(C.Wave), bodhi, Card(C.Causality)) == bodhi,
            "resolve the correct Vajra link and find Bodhi ahead of burn");
    }

    private void Lethal()
    {
        Place(C.Vijam, CardLocation.Hand);
        Chain(Place(Vajra, CardLocation.SpellZone));
        _duel.SolvingChainIndex = 1;
        Enemy.LifePoints = 800;
        var seed = Card(C.Vijam);
        Check(Pick(HintMsg.AddToHand, Card(C.Bodhi), Card(C.Wave), seed) == seed, "800 burn is lethal even with a duplicate Vijam");
    }

    private void ReevaluateSearch()
    {
        var vajra = Place(Vajra, CardLocation.SpellZone);
        Place(C.Duza, CardLocation.Hand);
        Place(C.Bodhi, CardLocation.Hand);
        Enemy.LifePoints = 801;
        Chain(vajra);
        _duel.SolvingChainIndex = 1;
        var seed = Card(C.Vijam);
        Check(Pick(HintMsg.AddToHand, Card(C.Bodhi), Card(C.Causality), seed) == seed, "with Bodhi in hand complete Duza and Vijam");
    }

    private void MissingSearch()
    {
        Enemy.LifePoints = 700;
        Boss(C.Infinity, 5);
        Chain(Place(Vajra, CardLocation.SpellZone));
        _duel.SolvingChainIndex = 1;
        var trap = Card(C.Causality);
        Check(Pick(HintMsg.AddToHand, Card(C.Wave), trap) == trap, "when neither starter is offered take a live Causality");
    }

    private void SearchLock(bool negated)
    {
        var vajra = Place(Vajra, CardLocation.Hand);
        Chain(Card(C.DrollLockBird, CardLocation.Grave, 1));
        End(negated);
        var action = Idle(vajra);
        if (negated)
            Check(action.Action == MainPhaseAction.MainAction.Activate, "negated Droll does not shut off Vajra");
        else
            Check(action.Action == MainPhaseAction.MainAction.ToEndPhase && !_ai.HaveSelectedCards(), "respect resolved Droll without stale selections");
        _duel.Turn += 2;
        _ai.OnNewTurn();
        Check(Idle(vajra).Action == MainPhaseAction.MainAction.Activate, "clear search restrictions on the next own turn");
    }

    private void InfinityWindow(int spellId, bool persistent)
    {
        _duel.Turn = 2;
        _duel.Player = 1;
        _ai.OnNewTurn();
        var boss = Boss(C.Infinity, 5);
        var karma = Place(C.Karma, CardLocation.Grave);
        Bot.Graveyard.Remove(karma);
        karma.Location = CardLocation.Removed;
        Bot.Banished.Add(karma);
        Place(C.Bodhi, CardLocation.SpellZone);
        var spell = Card(spellId, CardLocation.SpellZone, 1);
        spell.Sequence = spell.HasType(CardType.Field) ? 5 : 0;
        Enemy.SpellZone[spell.Sequence] = spell;
        Chain(spell);
        var offers = new[] { boss };
        var effects = new[] { C.Infinity * 16 + 1 };
        var forced = new[] { false };
        int reply = _ai.OnSelectChain(offers, effects, forced);
        if (persistent)
        {
            Check(reply == 0, "interrupt the live " + spell.Name);
            return;
        }

        Check(reply == -1 && !_ai.HaveSelectedCards(), "save Infinity against the lone " + spell.Name);
        End();
        Enemy.SpellZone[spell.Sequence] = null;
        spell.Location = CardLocation.Grave;
        Enemy.Graveyard.Add(spell);
        if (spellId != 18144507)
            return;
        var core = Card(23893227, CardLocation.MonsterZone, 1);
        Enemy.MonsterZone[0] = core;
        Chain(core);
        Check(_ai.OnSelectChain(offers, effects, forced) == 0, "the interruption is still available against Cyber Dragon Core");
        Chain(boss, 1);
        _duel.SolvingChainIndex = 2;
        Check(Pick(HintMsg.Destroy, core) == core, "resolve removal on the actual opposing monster");
    }

    private void InfinityOtherTargets()
    {
        _duel.Turn = 2;
        _duel.Player = 1;
        _ai.OnNewTurn();
        var boss = Boss(C.Infinity, 5);
        var karma = Place(C.Karma, CardLocation.Grave);
        Bot.Graveyard.Remove(karma);
        karma.Location = CardLocation.Removed;
        Bot.Banished.Add(karma);
        Place(C.Bodhi, CardLocation.SpellZone);
        var spell = Card(18144507, CardLocation.SpellZone, 1);
        Enemy.SpellZone[0] = spell;
        var core = Card(23893227, CardLocation.MonsterZone, 1);
        Enemy.MonsterZone[0] = core;
        Chain(spell);
        Check(_ai.OnSelectChain(new[] { boss }, new[] { C.Infinity * 16 + 1 }, new[] { false }) == 0,
            "a live target remains alongside Feather Duster");
        Chain(boss, 1);
        _duel.SolvingChainIndex = 2;
        Check(Pick(HintMsg.Destroy, spell, core) == core, "remove the monster instead of the resolving spell");
    }

    private void StageGuards()
    {
        // Deliberately replay stale descriptions to check that the location alone is insufficient.
        var hand = Place(Vajra, CardLocation.Hand);
        Check(!_ai.OnSelectEffectYn(hand, Vajra * 16 + 1), "reject the graveyard description in hand");
        Place(C.Vijam, CardLocation.MonsterZone);
        Place(C.Duza, CardLocation.Hand);
        Place(C.Pritima, CardLocation.Hand);
        Chain(Place(Vajra, CardLocation.SpellZone));
        _duel.SolvingChainIndex = 1;
        Check(!_ai.OnSelectYesNo(Vajra * 16 + 2), "the search link does not own the optional Fusion");
        End();
        var grave = Place(Vajra, CardLocation.Grave);
        Place(C.Vijam, CardLocation.Grave);
        Check(!_ai.OnSelectEffectYn(grave, Vajra * 16), "reject the spell activation description in the graveyard");
        Pay(grave);
        Check(!_ai.OnSelectYesNo(Vajra * 16 + 2), "do not offer Fusion before resolution");
        _duel.SolvingChainIndex = 1;
        _duel.NegatedChainIndexList.Add(1);
        Check(!_ai.OnSelectYesNo(Vajra * 16 + 2), "a negated link cannot own the optional Fusion");
        Check(!_ai.HaveSelectedCards(), "rejected stages do not leave pending selections");
    }

    private void RecoveryUnderDroll(bool withDuza)
    {
        var grave = Place(Vajra, CardLocation.Grave);
        Place(C.Vijam, CardLocation.Grave);
        Place(C.Karma, CardLocation.Grave);
        if (withDuza)
            Place(C.Duza, CardLocation.Hand);
        Check(Idle(grave).Action == MainPhaseAction.MainAction.ToEndPhase, "preserve revival while a Karma search remains available");
        Chain(Card(C.DrollLockBird, CardLocation.Grave, 1));
        End();
        Check(Idle(grave).Action == MainPhaseAction.MainAction.Activate, withDuza
            ? "a locked Karma cannot prevent recovery of the contact pair"
            : "a locked Karma cannot prevent a defensive Vijam");
    }

    private void Pay(ClientCard vajra)
    {
        Chain(vajra, 1);
        Bot.Graveyard.Remove(vajra);
        vajra.LastLocation = CardLocation.Grave;
        vajra.Location = CardLocation.Removed;
        Bot.Banished.Add(vajra);
    }

    private void PaidInterruption()
    {
        var first = Place(Vajra, CardLocation.Grave);
        var second = Place(Vajra, CardLocation.Grave);
        Place(C.Vijam, CardLocation.Grave);
        Place(C.Duza, CardLocation.MonsterZone);
        Place(C.Pritima, CardLocation.Hand);
        Check(Idle(first).Action == MainPhaseAction.MainAction.Activate, "pay for a third material");
        Pay(first);
        Chain(Card(73642296, CardLocation.Grave, 1)); // Ghost Belle negates revival after payment.
        End(true);
        Check(Bot.Banished.Contains(first) && !Bot.HasInMonstersZone(C.Vijam), "no predicted revival after negation");
        Check(Idle(second).Action == MainPhaseAction.MainAction.ToEndPhase && !_ai.HaveSelectedCards(),
            "a stale second offer cannot repeat a spent graveyard effect");
        var search = Place(Vajra, CardLocation.Hand);
        Check(Idle(search).Action == MainPhaseAction.MainAction.Activate, "the search remains independent of paid revival");
        _duel.Turn += 2;
        _ai.OnNewTurn();
        Check(Idle(second).Action == MainPhaseAction.MainAction.Activate, "next turn resets the paid revival");
    }

    private void Revival(bool removeBody)
    {
        var boss = Boss(C.Infinity, 5);
        var duza = Place(C.Duza, CardLocation.MonsterZone);
        var spare = Place(C.Pritima, CardLocation.Hand);
        var seed = Place(C.Vijam, CardLocation.Grave);
        var vajra = Place(Vajra, CardLocation.Grave);
        Check(Idle(vajra).Action == MainPhaseAction.MainAction.Activate, "start revival without counting the existing boss");
        Pay(vajra);
        if (removeBody)
        {
            Bot.MonsterZone[0] = null;
            duza.Location = CardLocation.Grave;
            Bot.Graveyard.Add(duza);
        }
        _duel.SolvingChainIndex = 1;
        Check(Pick(HintMsg.SpSummon, seed) == seed, "pick the offered graveyard Vijam");
        Bot.Graveyard.Remove(seed);
        seed.Location = CardLocation.MonsterZone;
        seed.Sequence = 1;
        Bot.MonsterZone[1] = seed;
        if (removeBody)
        {
            Check(!_ai.OnSelectYesNo(Vajra * 16 + 2), "decline optional Fusion when removal leaves only two expendable bodies");
            Check(!_ai.HaveSelectedCards(), "declining Fusion leaves no material selection");
        }
        else
        {
            Check(_ai.OnSelectYesNo(Vajra * 16 + 2), "take optional Fusion after a successful revival");
            var vagrada = Bot.ExtraDeck.First(c => c.Id == C.Vagrada);
            var infinity = Bot.ExtraDeck.First(c => c.Id == C.Infinity);
            Check(Pick(HintMsg.SpSummon, infinity, vagrada) == vagrada, "prefer Vagrada to spending Infinity");
            var picks = _ai.OnSelectCard(new[] { boss, duza, seed, spare }, 3, 3, HintMsg.FusionMaterial, false);
            Check(picks.Count == 3 && picks.Contains(duza) && picks.Contains(seed) && picks.Contains(spare),
                "select three distinct offered materials without the boss");
            Check(_ai.OnSelectCard(new[] { boss }, 1, 1, HintMsg.FusionMaterial, true).Count == 0,
                "cancel optional boss-only material selection");
        }
        End();
        Check(!_ai.OnSelectYesNo(Vajra * 16 + 2), "no stale optional prompt after the chain");
    }

    private void Pressure()
    {
        var vajra = Place(Vajra, CardLocation.Grave);
        Place(C.Vijam, CardLocation.Grave);
        Place(C.Duza, CardLocation.MonsterZone);
        Place(C.Pritima, CardLocation.Hand);
        Chain(Card(C.MulcharmyFuwalos, CardLocation.Grave, 1));
        End();
        Check(Idle(vajra).Action == MainPhaseAction.MainAction.ToEndPhase, "save revival under resolved Fuwalos on an empty opposing board");
    }

    private void Mill()
    {
        Boss(C.Infinity, 5);
        Place(C.Vijam, CardLocation.Grave);
        var duza = Place(C.Duza, CardLocation.MonsterZone);
        Check(_ai.OnSelectEffectYn(duza, C.Duza * 16), "accept Duza with a live Vajra mill");
        Chain(duza);
        _duel.SolvingChainIndex = 1;
        var vajra = Card(Vajra);
        Check(Pick(HintMsg.ToGrave, Card(C.Karma), Card(C.Dharma), vajra) == vajra, "set up revival from the deck");
        End();
        Place(Vajra, CardLocation.Grave);
        Chain(Place(C.Duza, CardLocation.MonsterZone, 1));
        _duel.SolvingChainIndex = 1;
        var dharma = Card(C.Dharma);
        Check(Pick(HintMsg.ToGrave, Card(Vajra), Card(C.Karma), dharma) == dharma, "switch to Dharma once Vajra is in the graveyard");
    }

    private void Space()
    {
        var vajra = Place(Vajra, CardLocation.Grave);
        Check(Idle(vajra).Action == MainPhaseAction.MainAction.ToEndPhase, "skip a revival without Vijam");
        Place(C.Vijam, CardLocation.Grave);
        for (int i = 0; i < 5; i++)
            Place(i < 3 ? C.Duza : C.Pritima, CardLocation.MonsterZone, i);
        Check(Idle(vajra).Action == MainPhaseAction.MainAction.ToEndPhase && !_ai.HaveSelectedCards(),
            "an extra monster zone cannot hold a revived Vijam");
    }

    private void PritimaRoute(int pressure, bool negated)
    {
        if (pressure != 0)
        {
            Chain(Card(pressure, CardLocation.Grave, 1));
            End(negated);
        }

        var pritima = Place(C.Pritima, CardLocation.Hand);
        var karma = Place(C.Karma, CardLocation.Hand);
        var imperm = Place(C.InfiniteImpermanence, CardLocation.Hand);
        var ogre = Place(C.GhostOgreSnowRabbit, CardLocation.Hand);
        var fuwalos = Place(C.MulcharmyFuwalos, CardLocation.Hand);
        var main = _duel.MainPhase = new MainPhase { CanEndPhase = true };
        main.SummonableCards.Add(ogre);
        main.SummonableCards.Add(pritima);
        pritima.ActionIndex[(int)MainPhaseAction.MainAction.Summon] = 1;
        main.SpellSetableCards.Add(imperm);
        main.ActivableCards.Add(pritima);
        main.ActivableDescs.Add(C.Pritima * 16);
        main.ActivableIndexes.Add(3);

        var action = _ai.OnSelectIdleCmd(main);
        bool saveDraw = pressure == 23434538 && !negated;
        Check(saveDraw ? action.Action == MainPhaseAction.MainAction.Summon && action.Index == 1
            : action.Action == MainPhaseAction.MainAction.Activate && action.Index == 3,
            "choose Pritima deployment for " + pressure + ", negated " + negated);
        Check(Bot.Hand.Count == 5 && !_ai.HaveSelectedCards(), "the offer alone spends no card or summon");
        if (pressure != 0)
            return;

        Chain(pritima);
        Bot.Hand.Remove(pritima);
        Bot.MonsterZone[2] = pritima;
        pritima.Sequence = 2;
        pritima.LastLocation = CardLocation.Hand;
        pritima.Location = CardLocation.MonsterZone;
        pritima.IsSpecialSummoned = true;
        End();
        Check(_ai.OnSelectEffectYn(pritima, C.Pritima * 16 + 1), "accept the on-summon discard and search");
        Chain(pritima, 1);
        Check(Pick(HintMsg.Discard, ogre, fuwalos, imperm, karma) == karma, "pay with the recoverable Karma");
        Bot.Hand.Remove(karma);
        karma.LastLocation = CardLocation.Hand;
        karma.Location = CardLocation.Grave;
        Bot.Graveyard.Add(karma);
        Chain(Card(C.AshBlossomJoyousSpring, CardLocation.Grave, 1));
        End(true);
        main = _duel.MainPhase = new MainPhase { CanEndPhase = true };
        main.SpellSetableCards.Add(imperm);
        main.ActivableCards.Add(karma);
        main.ActivableDescs.Add(C.Karma * 16 + 2);
        main.ActivableIndexes.Add(4);
        action = _ai.OnSelectIdleCmd(main);
        Check(action.Action == MainPhaseAction.MainAction.Activate && action.Index == 4,
            "after Ash use paid Karma instead of relying on the negated search");
        Check(Bot.Hand.Count == 3 && !Bot.HasInHand(C.Dimension) && !Bot.HasInHand(C.Bodhi)
            && Bot.Graveyard.Contains(karma) && !_ai.HaveSelectedCards(), "negation keeps cost but gives no searched spells");
        Chain(karma, 2);
        Bot.Graveyard.Remove(karma);
        karma.LastLocation = CardLocation.Grave;
        karma.Location = CardLocation.Removed;
        Bot.Banished.Add(karma);
        _duel.SolvingChainIndex = 1;
        var duza = Card(C.Duza);
        Check(Pick(HintMsg.AddToHand, Card(C.Vijam), Card(C.Pritima), duza) == duza,
            "recover Duza for the unspent normal summon");
        End();
        var recovered = Place(C.Duza, CardLocation.Hand);
        main = _duel.MainPhase = new MainPhase { CanEndPhase = true };
        main.SummonableCards.Add(ogre);
        main.SummonableCards.Add(recovered);
        recovered.ActionIndex[(int)MainPhaseAction.MainAction.Summon] = 1;
        action = _ai.OnSelectIdleCmd(main);
        Check(action.Action == MainPhaseAction.MainAction.Summon && action.Index == 1,
            "submit the recovered normal summon from the new menu");
    }

    private void StandardChoice()
    {
        var duza = Place(C.Duza, CardLocation.Hand);
        var bodhi = Place(C.Bodhi, CardLocation.Hand);
        Place(C.Wave, CardLocation.Hand);
        Place(C.GhostOgreSnowRabbit, CardLocation.Hand);
        Place(C.AshBlossomJoyousSpring, CardLocation.Hand);
        var main = _duel.MainPhase = new MainPhase();
        main.SummonableCards.Add(duza);
        var action = Idle(bodhi);
        Check(action.Action == MainPhaseAction.MainAction.Summon && action.Index == 0,
            "lead Duza to keep both Unifications live");
        Check(!_ai.HaveSelectedCards() && Bot.GetCardCountInDeck(C.Unification) == 2,
            "a simulated mill does not consume any deck copies");
    }

    private void TwoMills()
    {
        Place(C.Duza, CardLocation.MonsterZone);
        Place(C.Vijam, CardLocation.MonsterZone, 1);
        Place(C.Pritima, CardLocation.MonsterZone, 2);
        Place(C.Pritima, CardLocation.Hand);
        Place(C.Causality, CardLocation.Hand);
        var dimension = Place(C.Dimension, CardLocation.Hand);
        var bodhi = Place(C.Bodhi, CardLocation.Hand);
        var main = _duel.MainPhase = new MainPhase { CanEndPhase = true };
        main.ActivableCards.Add(dimension);
        main.ActivableDescs.Add(0);
        main.ActivableIndexes.Add(1);
        main.ActivableCards.Add(bodhi);
        main.ActivableDescs.Add(C.Bodhi * 16);
        main.ActivableIndexes.Add(3);
        var action = _ai.OnSelectIdleCmd(main);
        Check(action.Action == MainPhaseAction.MainAction.Activate && action.Index == 3,
            "prepare the first Unification with Bodhi before searching with Dimension");
        Bot.Hand.Remove(bodhi);
        bodhi.Location = CardLocation.SpellZone;
        Bot.SpellZone[0] = bodhi;
        Chain(bodhi);
        _duel.SolvingChainIndex = 1;
        var unification = Card(C.Unification);
        Check(Pick(HintMsg.ToGrave, Card(C.Dharma), Card(C.Karma), unification) == unification,
            "send the offered trap rather than a spare search");
        End();
    }

    private void GoodsLock(bool negated)
    {
        var goods = Place(C.FoolishBurialGoods, CardLocation.Hand);
        Chain(Card(C.DrollLockBird, CardLocation.Grave, 1));
        End(negated);
        var action = Idle(goods);
        Check(negated ? action.Action == MainPhaseAction.MainAction.Activate
            : action.Action == MainPhaseAction.MainAction.ToEndPhase,
            "Goods with no live follow-up under Droll, negated " + negated);
        _duel.Turn += 2;
        _ai.OnNewTurn();
        Check(Idle(goods).Action == MainPhaseAction.MainAction.Activate && !_ai.HaveSelectedCards(),
            "a fresh turn can use Goods again");
    }

    private void FusionBudget(bool spare)
    {
        var infinity = Boss(C.Infinity, 5);
        var bodhi = Place(C.Bodhi, CardLocation.SpellZone);
        var duza = Place(C.Duza, CardLocation.MonsterZone);
        var seed = Place(C.Vijam, CardLocation.Hand);
        var pritima = spare ? Place(C.Pritima, CardLocation.Hand) : null;
        bool fuse = _ai.OnSelectEffectYn(bodhi, C.Bodhi * 16 + 2);
        Check(fuse == spare, "count expendable materials without spending Infinity, third body " + spare);
        if (!spare)
            return;

        Chain(bodhi, 2);
        _duel.SolvingChainIndex = 1;
        var vagrada = Bot.ExtraDeck.First(c => c.Id == C.Vagrada);
        Check(Pick(HintMsg.SpSummon, Bot.ExtraDeck.First(c => c.Id == C.Infinity), vagrada) == vagrada,
            "prefer Vagrada to replacing a completed Infinity");
        var picks = _ai.OnSelectCard(new[] { infinity, duza, seed, pritima }, 3, 3, HintMsg.FusionMaterial, false);
        Check(picks.Count == 3 && picks.Distinct().Count() == 3 && !picks.Contains(infinity),
            "pay three distinct materials from the offered hand and field");
        End();
    }

    private void DimensionBattle(int life, int blocker, bool available, bool active)
    {
        _duel.Turn = 6;
        _duel.Phase = DuelPhase.BattleStart;
        Enemy.LifePoints = life;
        var dimension = Place(C.Dimension, CardLocation.SpellZone, 5);
        var duza = Place(C.Duza, CardLocation.MonsterZone, 3);
        var large = Card(63941210, CardLocation.MonsterZone); // Jizukiru, the Star Destroying Kaiju
        large.Sequence = 2;
        Bot.MonsterZone[2] = large;
        var defender = Card(87116928, CardLocation.MonsterZone, 1); // Chimeratech Megafleet Dragon
        defender.Sequence = 2;
        Enemy.MonsterZone[2] = defender;
        typeof(ClientCard).GetProperty("Disabled").SetValue(defender, 1);
        typeof(ClientCard).GetProperty("Attack").SetValue(defender, blocker);
        if (!active)
            typeof(ClientCard).GetProperty("Disabled").SetValue(dimension, 1);
        var battle = _duel.BattlePhase = new BattlePhase { CanMainPhaseTwo = true };
        battle.AttackableCards.Add(large);
        if (available)
            battle.AttackableCards.Add(duza);
        duza.ActionIndex[(int)BattlePhaseAction.BattleAction.Attack] = 1;
        var action = _ai.OnSelectBattleCmd(battle);
        bool reserve = active && available && blocker < duza.Attack && life <= large.Attack;
        Check(action.Action == BattlePhaseAction.BattleAction.Attack && action.Index == (reserve ? 1 : 0),
            "Dimension attack order with LP " + life + ", blocker " + blocker + ", Duza " + available + ", active " + active);
        Check(Pick(HintMsg.AttackTarget, defender) == defender, "attack the only legal defender");
        if (!reserve)
            return;

        Enemy.MonsterZone[2] = null;
        battle.AttackableCards.Remove(duza);
        large.CanDirectAttack = true;
        action = _ai.OnSelectBattleCmd(battle);
        Check(action.Action == BattlePhaseAction.BattleAction.Attack && action.Index == 0,
            "keep the offered 3300 direct attack after the blocker leaves");
    }

    private static void StockRoutes()
    {
        new CubicVajraChecks().StandardChoice();
        new CubicVajraChecks().TwoMills();
        new CubicVajraChecks().PritimaRoute(0, false);
        new CubicVajraChecks().PritimaRoute(23434538, false); // Maxx "C"
        new CubicVajraChecks().PritimaRoute(23434538, true);
        new CubicVajraChecks().PritimaRoute(84192580, false); // Mulcharmy Purulia
        new CubicVajraChecks().GoodsLock(false);
        new CubicVajraChecks().GoodsLock(true);
        new CubicVajraChecks().FusionBudget(false);
        new CubicVajraChecks().FusionBudget(true);
        new CubicVajraChecks().DimensionBattle(3100, 0, true, true);
        new CubicVajraChecks().DimensionBattle(3300, 0, true, true);
        new CubicVajraChecks().DimensionBattle(3301, 0, true, true);
        new CubicVajraChecks().DimensionBattle(3100, 1600, true, true);
        new CubicVajraChecks().DimensionBattle(3100, 0, false, true);
        new CubicVajraChecks().DimensionBattle(3100, 0, true, false);
    }

    public static void Main(string[] args)
    {
        NamedCardsManager.Init(Path.GetFullPath(args[0]));
        var group = MainDeck;
        foreach (string line in File.ReadAllLines(args[1]))
        {
            if (line == "#extra")
                group = Extra;
            if (line == "!side")
                break;
            int id;
            if (int.TryParse(line, out id))
                group.Add(id);
        }
        Check(MainDeck.Count == 40 && Extra.Count == 15 && MainDeck.Concat(Extra).All(id => NamedCard.Get(id) != null),
            "40 main and 15 extra cards in the configured database");
        new CubicVajraChecks().StandardOpening();
        new CubicVajraChecks().WaveTargets();
        new CubicVajraChecks().Placement();
        new CubicVajraChecks().InfinityWindow(18144507, false); // Harpie's Feather Duster
        new CubicVajraChecks().InfinityWindow(C.InfiniteImpermanence, false);
        new CubicVajraChecks().InfinityWindow(98173209, true); // Crimson Gaia
        new CubicVajraChecks().InfinityWindow(45986603, true); // Snatch Steal
        new CubicVajraChecks().InfinityWindow(C.Dimension, true);
        new CubicVajraChecks().InfinityWindow(75195825, true); // Master Pendulum, the Dracoslayer
        new CubicVajraChecks().InfinityOtherTargets();
        if (MainDeck.Contains(Vajra))
        {
            Check(NamedCard.Get(Vajra).Name == "Cubic Vajra", "confirmed prerelease identity");
            new CubicVajraChecks().SearchOpening();
            new CubicVajraChecks().Lethal();
            new CubicVajraChecks().ReevaluateSearch();
            new CubicVajraChecks().MissingSearch();
            new CubicVajraChecks().SearchLock(false);
            new CubicVajraChecks().SearchLock(true);
            new CubicVajraChecks().PaidInterruption();
            new CubicVajraChecks().Revival(false);
            new CubicVajraChecks().Revival(true);
            new CubicVajraChecks().Pressure();
            new CubicVajraChecks().Mill();
            new CubicVajraChecks().Space();
            new CubicVajraChecks().StageGuards();
            new CubicVajraChecks().RecoveryUnderDroll(false);
            new CubicVajraChecks().RecoveryUnderDroll(true);
        }
        else
        {
            StockRoutes();
            Console.WriteLine("Standard list. Skipped optional Vajra printing checks.");
        }
        Console.WriteLine("Passed " + _passed + " synthetic checks.");
        if (_failed != 0)
            throw new InvalidOperationException(_failed + " synthetic checks failed.");
    }
}
