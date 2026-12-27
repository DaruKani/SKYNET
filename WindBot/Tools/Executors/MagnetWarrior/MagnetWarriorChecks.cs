// Run with the English Standard CDB and AI_MagnetWarrior.ydk beside a matching WindBot build.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using WindBot;
using WindBot.Game;
using WindBot.Game.AI;
using YGOSharp.OCGWrapper;
using YGOSharp.OCGWrapper.Enums;
using Id = WindBot.Game.AI.Decks.MagnetWarriorExecutor.CardId;

internal sealed class MagnetWarriorChecks
{
    private static int passed, failed;
    private static Deck stock;
    private readonly Duel duel = new Duel { Turn = 1, Player = 0, Phase = DuelPhase.Main1, IsNewRule = true, IsNewRule2020 = true };
    private readonly GameAI ai;
    private ClientField Bot { get { return duel.Fields[0]; } }
    private ClientField Enemy { get { return duel.Fields[1]; } }
    private const int Ash = Id.AshBlossomJoyousSpring, Imperm = Id.InfiniteImpermanence;

    private static void Check(bool success, string label)
    {
        Console.WriteLine((success ? "PASS " : "FAIL ") + label);
        if (success)
            ++passed;
        else
            ++failed;
    }

    private static ClientCard Card(int id, CardLocation location = CardLocation.Deck, int slot = 0, int controller = 0)
    {
        var card = new ClientCard(id, location, slot, (int)CardPosition.FaceUpAttack) { Controller = controller };
        if (card.Data != null)
        {
            typeof(ClientCard).GetProperty("Type").SetValue(card, card.Data.Type);
            typeof(ClientCard).GetProperty("Level").SetValue(card, card.Data.Level);
            typeof(ClientCard).GetProperty("Attack").SetValue(card, card.Data.Attack);
            typeof(ClientCard).GetProperty("Defense").SetValue(card, card.Data.Defense);
            if (card.HasType(CardType.Link))
                typeof(ClientCard).GetProperty("LinkMarker").SetValue(card, card.Data.LinkMarker);
        }
        return card;
    }

    private MagnetWarriorChecks(Deck list, params int[] hand)
    {
        Bot.Init(list.Cards.Count, 0, 0);
        Bot.SetInitialDeck(list.Cards);
        Enemy.Init(40, 0, 1);
        Bot.LifePoints = Enemy.LifePoints = 8000;
        foreach (var card in list.ExtraCards)
            Bot.ExtraDeck.Add(Card(card.Id, CardLocation.Extra));
        ai = new GameAI(new GameClient(new WindBotInfo { Chat = false, Deck = "MagnetWarrior", Dialog = "default" }), duel);
        ai.Executor = DecksManager.Instantiate(ai, duel);
        var remaining = list.Cards.ToList();
        foreach (int id in hand)
        {
            remaining.Remove(remaining.First(c => c.Id == id));
            Bot.Deck.RemoveAt(Bot.Deck.Count - 1);
            Bot.Hand.Add(Card(id, CardLocation.Hand, Bot.Hand.Count));
        }
        Bot.SetInitialDeck(remaining);
        ai.OnNewTurn();
        ai.OnNewPhase();
    }

    private void Chain(ClientCard card, int offset = 0)
    {
        ai.OnChaining(card, card.Controller);
        duel.CurrentChain.Add(card);
        duel.CurrentChainInfo.Add(new ChainInfo(card, card.Controller, ai.Executor.Util.GetStringId(card.Id, offset)));
        duel.LastChainPlayer = card.Controller;
        duel.LastChainLocation = card.Location;
    }

    private void Resolve(int negated = 0)
    {
        if (negated != 0)
            duel.NegatedChainIndexList.Add(negated);
        for (int i = duel.CurrentChain.Count; i > 0; --i)
        {
            duel.SolvingChainIndex = i;
            ai.OnChainSolved(i);
        }
        ai.OnChainEnd();
        duel.SolvingChainIndex = 0;
        duel.CurrentChain.Clear();
        duel.CurrentChainInfo.Clear();
        duel.NegatedChainIndexList.Clear();
        duel.LastChainPlayer = -1;
        duel.ChainTargets.Clear();
    }

    private MainPhase Offer(ClientCard normal, ClientCard special, params ClientCard[] effects)
    {
        var main = duel.MainPhase = new MainPhase { CanEndPhase = true };
        if (normal != null)
            main.SummonableCards.Add(normal);
        if (special != null)
            main.SpecialSummonableCards.Add(special);
        foreach (var effect in effects)
        {
            main.ActivableIndexes.Add(main.ActivableCards.Count);
            main.ActivableCards.Add(effect);
            main.ActivableDescs.Add(effect.Id * 16);
        }
        return main;
    }

    private ClientCard Pick(int hint, params ClientCard[] cards)
    {
        return ai.OnSelectCard(cards, 1, 1, hint, false).Single();
    }

    private ClientCard Place(int id, int zone)
    {
        var card = Bot.Hand.First(c => c.Id == id);
        Bot.Hand.Remove(card);
        if (zone < 0)
        {
            card.Location = CardLocation.Grave;
            card.Sequence = Bot.Graveyard.Count;
            Bot.Graveyard.Add(card);
        }
        else
        {
            card.Location = CardLocation.MonsterZone;
            card.Sequence = zone;
            Bot.MonsterZone[zone] = card;
        }
        ai.OnMove(card, 0, (int)CardLocation.Hand, 0, (int)card.Location);
        return card;
    }

    private void BeforeGranite(bool interrupted, bool locked)
    {
        var linear = Place(Id.Linear, 2);
        var epsilon = Place(Id.Epsilon, 1);
        var plus = Place(Id.SigmaPlus, -1);
        var omega = Place(Id.Omega, -1);
        Chain(plus);
        Resolve();
        Chain(epsilon);
        if (interrupted)
            Chain(Card(Imperm, CardLocation.Hand, 0, 1));
        Resolve(interrupted ? 1 : 0);
        if (!interrupted)
        {
            Bot.Graveyard.Remove(plus);
            plus.Location = CardLocation.MonsterZone;
            plus.Sequence = 3;
            Bot.MonsterZone[3] = plus;
            ai.OnMove(plus, 0, (int)CardLocation.Grave, 0, (int)CardLocation.MonsterZone);
        }
        if (locked)
            Enemy.MonsterZone[1] = Card(15291624, CardLocation.MonsterZone, 1, 1);
        var beta = Bot.Hand.First(c => c.Id == Id.Beta);
        var granite = Bot.ExtraDeck.First(c => c.Id == Id.Granite);
        var menu = Offer(beta, interrupted ? null : granite, linear, omega);
        var move = ai.OnSelectIdleCmd(menu);
        if (interrupted)
            Check(move.Action == MainPhaseAction.MainAction.Summon,
                "Recover with normal Beta when negated Epsilon never supplied the Granite pair");
        else if (locked)
            Check(move.Action != MainPhaseAction.MainAction.SpSummon,
                "Do not force Granite to search through active Colossus");
        else
            Check(move.Action == MainPhaseAction.MainAction.SpSummon && move.Index == 0,
                "Preserve the normal Beta by making Granite from Epsilon and Sigma Plus");
        Check(Bot.Hand.Contains(beta) && Bot.MonsterZone[1] == epsilon && Bot.MonsterZone[2] == linear,
            "The live offer spends neither the Beta nor any field materials");
    }

    private void AfterCurious()
    {
        Bot.MonsterZone[6] = Bot.ExtraDeck.First(c => c.Id == Id.Curious);
        var curious = Bot.MonsterZone[6];
        Bot.ExtraDeck.Remove(curious);
        curious.Location = CardLocation.MonsterZone;
        curious.Sequence = 6;
        duel.LastSummonPlayer = 0;
        ai.OnSummoning();
        var beta = Place(Id.Beta, 2);
        Chain(beta);
        Resolve();
        var reserve = Bot.Hand.Where(c => c.Id == Id.Beta).ToArray();
        var researcher = Bot.Hand.First(c => c.Id == Id.Researcher);
        var minus = Bot.Hand.First(c => c.Id == Id.SigmaMinus);
        var move = ai.OnSelectIdleCmd(Offer(null, null, researcher, minus));
        Check(move.Action == MainPhaseAction.MainAction.Activate && move.Index == 1,
            "After Curious and Beta, activate Sigma Minus ahead of Researcher");
        Chain(minus);
        duel.SolvingChainIndex = 1;
        var plasmas = Bot.ExtraDeck.Where(c => c.Id == Id.Plasma).ToArray();
        var plasma = Pick(HintMsg.SpSummon, plasmas);
        Check(plasmas.Contains(plasma) && Pick(HintMsg.FusionMaterial, minus) == minus,
            "Select a real Plasma copy and the resolving hand Sigma Minus");
        Check(Pick(HintMsg.FusionMaterial, reserve[0], researcher, reserve[1], beta) == beta,
            "Pay the field Beta over both hand names and Researcher");
        Resolve();
        Place(Id.SigmaMinus, -1);
        Bot.Graveyard.Add(beta);
        beta.Location = CardLocation.Grave;
        ai.OnMove(beta, 0, (int)CardLocation.MonsterZone, 0, (int)CardLocation.Grave);
        Bot.ExtraDeck.Remove(plasma);
        Bot.MonsterZone[2] = plasma;
        plasma.Location = CardLocation.MonsterZone;
        plasma.Sequence = 2;
        ai.OnMove(plasma, 0, (int)CardLocation.Extra, 0, (int)CardLocation.MonsterZone);
        Chain(plasma);
        Resolve();
        var menu = Offer(null, null, researcher, plasma);
        menu.ActivableDescs[1] = Id.Plasma * 16 + 1;
        move = ai.OnSelectIdleCmd(menu);
        Check(move.Action == MainPhaseAction.MainAction.Activate && move.Index == 1,
            "Use the live Plasma ignition before spending Researcher");
        Chain(plasma, 1);
        var tellusion = Card(Id.Tellusion);
        Check(Pick(HintMsg.ToGrave, tellusion) == tellusion, "Pay the offered Tellusion for the additional summon");
        duel.SolvingChainIndex = 1;
        Check(reserve.Contains(Pick(HintMsg.Summon, reserve)), "Use an offered Beta from hand after paying Tellusion");
        Resolve();
    }

    private static void LinearBetaChecks()
    {
        foreach (int mode in new[] { 0, 1, 2 })
        {
            var probe = new MagnetWarriorChecks(stock, Id.Linear, Id.Beta, Ash, Id.MaxxC, Imperm,
                Id.Epsilon, Id.SigmaPlus, Id.Omega);
            probe.BeforeGranite(mode == 1, mode == 2);
        }
        new MagnetWarriorChecks(stock, Id.Beta, Id.Beta, Id.Beta, Id.SigmaMinus, Id.Researcher, Id.MaxxC, Imperm, Ash)
            .AfterCurious();
    }


    private void LinearCosts()
    {
        var linear = Bot.Hand[0];
        var move = ai.OnSelectIdleCmd(Offer(null, linear));
        Check(move.Action == MainPhaseAction.MainAction.SpSummon && move.Index == 0,
            "Linear accepts its actual non-chain summon");
        var epsilon = Card(Id.Epsilon);
        var plus = Card(Id.SigmaPlus);
        Check(Pick(HintMsg.ToGrave, Bot.Hand[1], plus, epsilon) == epsilon, "Pay with the Deck Epsilon first");
        Check(Pick(HintMsg.ToGrave, Bot.Hand[2], Card(Id.Beta), plus) == plus, "Use a different offered name for the second cost");
        Check(!ai.HaveSelectedCards(), "No cost selector survives the two prompts");
        ai.OnSpSummoning();
    }

    private void RouteSelections()
    {
        Chain(Card(Id.SigmaPlus, CardLocation.Grave));
        duel.SolvingChainIndex = 1;
        var epsilon = Card(Id.Epsilon, CardLocation.Grave);
        Check(Pick(HintMsg.Target, Card(Id.Beta, CardLocation.Grave), epsilon) == epsilon,
            "Sigma Plus chooses Epsilon from the actual graveyard offer");
        Check(ai.OnSelectOption(new[] { 1190, 1152 }) == 1, "Use the offered Special Summon option");
        Resolve();
        var plus = Card(Id.SigmaPlus, CardLocation.Grave);
        Bot.Graveyard.Add(plus);
        Chain(Card(Id.Epsilon, CardLocation.MonsterZone));
        var omega = Card(Id.Omega);
        Check(Pick(HintMsg.ToGrave, Card(Id.SigmaMinus), omega) == omega, "Epsilon sends Omega with Sigma Plus ready");
        duel.SolvingChainIndex = 1;
        Check(Pick(HintMsg.SpSummon, Card(Id.Beta, CardLocation.Grave), plus) == plus, "Epsilon supplies the second Level 4");
        Resolve();
        Chain(Card(Id.Granite, CardLocation.MonsterZone));
        duel.SolvingChainIndex = 1;
        var block = Card(Id.Block);
        Check(Pick(HintMsg.AddToHand, Card(Id.Beta), block) == block, "Granite searches Block Dragon");
        Resolve();
        Chain(Card(Id.Beta, CardLocation.MonsterZone));
        duel.SolvingChainIndex = 1;
        var minus = Card(Id.SigmaMinus);
        Check(Pick(HintMsg.AddToHand, Card(Id.Omega), minus) == minus, "Beta finds the hand fusion");
        Resolve();
        Chain(Card(Id.Plasma, CardLocation.MonsterZone));
        duel.SolvingChainIndex = 1;
        Check(Pick(HintMsg.AddToHand, Card(Id.Induction), Card(Id.Bonding)).Id == Id.Bonding, "Plasma finds Bonding");
        Resolve();
        Chain(Card(Id.Curious, CardLocation.MonsterZone));
        duel.SolvingChainIndex = 1;
        Check(Pick(HintMsg.ToGrave, Card(Id.Tellusion), Card(Id.DragonsMind)).Id == Id.DragonsMind,
            "Curious sends the recovery trap");
        Resolve();
    }

    private void BlockSearch(bool plasma, bool exhausted)
    {
        if (plasma)
            Bot.MonsterZone[2] = Card(Id.Plasma, CardLocation.MonsterZone, 2);
        var beta = Card(Id.Beta);
        var second = Card(Id.Beta);
        var researcher = Card(Id.Researcher);
        var minus = Card(Id.SigmaMinus);
        var cart = Card(Id.Cartorhyn);
        var offered = new List<ClientCard> { minus, researcher, beta, cart };
        if (!exhausted)
            offered.Add(second);
        foreach (var card in offered)
            card.OpParam1 = card.Level;
        Chain(Card(Id.Block, CardLocation.Grave));
        duel.SolvingChainIndex = 1;
        var chosen = ai.OnSelectSum(offered, new ClientCard[0], 8, 1, 3, HintMsg.AddToHand, true);
        string mode = plasma ? "Plasma" : exhausted ? "one Beta" : "Linear";
        Check(chosen.All(c => offered.Contains(c)) && chosen.Distinct().Count() == chosen.Count &&
            chosen.Sum(c => c.OpParam1) == 8, "Search exactly eight offered levels for " + mode);
        if (plasma || exhausted)
            Check(chosen.Contains(minus) && chosen.Contains(researcher) && chosen.Contains(cart),
                "Choose the 4 plus 2 plus 2 package for " + mode);
        else
            Check(chosen.Contains(beta) && chosen.Contains(second) && chosen.Contains(researcher),
                "Choose two distinct Betas and Researcher for Linear");
        Resolve();
    }

    private void ArrowChecks(int emz)
    {
        Bot.MonsterZone[emz] = Card(Id.Reprodocus, CardLocation.MonsterZone, emz);
        int linked = emz == 5 ? 2 : 8;
        Check(ai.OnSelectPlace(Id.Block, 1, 31) == linked, "Place Block below Reprodocus in zone " + emz);
        Check((ai.OnSelectPlace(Id.Omega, 1, 31) & linked) == 0, "Reserve the arrow while summoning Omega in zone " + emz);
        Bot.MonsterZone[emz] = Card(Id.Curious, CardLocation.MonsterZone, emz);
        Check(ai.OnSelectPlace(Id.Beast, 1, 31) == (emz == 5 ? 1u : 16u), "Beast occupies the outer arrow in zone " + emz);
        Bot.MonsterZone[emz] = Card(Id.Sheep, CardLocation.MonsterZone, emz);
        uint available = emz == 5 ? 30u : 15u;
        Check(ai.OnSelectPlace(Id.Flux, 1, available) == 4u, "Place Flux at the remaining Cross-Sheep arrow in zone " + emz);
        Check(ai.OnSelectPlace(Id.Plasma, 1, 4) == 4, "Accept the sole center placement in zone " + emz);
    }

    private void MindChecks()
    {
        var mind = Card(Id.DragonsMind, CardLocation.Grave);
        Bot.Graveyard.Add(mind);
        Bot.MonsterZone[0] = Card(Id.Tellusion, CardLocation.MonsterZone);
        Bot.LifePoints = 2500;
        Check(!ai.OnSelectEffectYn(mind, 0), "Never pay the last 2500 LP to reset Dragon's Mind");
        Bot.LifePoints = 2501;
        Check(ai.OnSelectEffectYn(mind, 0), "Allow the live reset with enough LP");
    }

    private object State(string name)
    {
        return ai.Executor.GetType().GetField(name, System.Reflection.BindingFlags.NonPublic |
            System.Reflection.BindingFlags.Instance).GetValue(ai.Executor);
    }

    private int Step(string name)
    {
        var decision = State("_decision");
        if (decision == null)
            return 0;
        var step = decision.GetType().GetField("First").GetValue(decision);
        return (int)step.GetType().GetField(name).GetValue(step);
    }

    private void Deadline()
    {
        var prior = ai.OnSelectIdleCmd(Offer(Bot.Hand[0], null));
        Check(prior.Action == MainPhaseAction.MainAction.Summon && State("_prediction") != null &&
            State("_source") == Bot.Hand[0], "Start with a committed Beta forecast");
        var bond = Bot.Hand[1];
        Place(Id.Beta, 2);
        var offer = Offer(null, null, bond);
        var type = ai.Executor.GetType();
        var instance = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
        var choose = type.GetMethod("ChooseLine", instance);
        var gate = (System.Threading.SemaphoreSlim)type.GetField("SearchSlots",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static).GetValue(null);
        int permits = gate.CurrentCount;
        int held = 0;
        try
        {
            while (gate.Wait(0))
                held++;
            var watch = System.Diagnostics.Stopwatch.StartNew();
            var expired = choose.Invoke(ai.Executor, new object[] { offer });
            watch.Stop();
            Check(expired == null && gate.CurrentCount == 0 && watch.ElapsedMilliseconds < 1000,
                "Saturated planner respects the deadline");
            var committed = State("_committed");
            Check(State("_prediction") == null && State("_source") == null &&
                (int)committed.GetType().GetField("Source").GetValue(committed) == 0,
                "No prior forecast, source or cost survives a saturated search");
        }
        finally
        {
            if (held > 0)
                gate.Release(held);
        }
        Check(permits == 2 && gate.CurrentCount == permits, "No permit leak on expiration");
        ai.OnSelectIdleCmd(offer);
        Check(State("_prediction") != null, "A subsequent live offer can plan");
        type.GetMethod("OnDisconnected", instance).Invoke(ai.Executor, new object[] { null });
        Check(State("_prediction") == null && choose.Invoke(ai.Executor, new object[] { offer }) == null &&
            gate.CurrentCount == permits, "Disconnected client retires work and accepts no new plans");
    }

    private void ChooseStarter(bool redirected)
    {
        if (redirected)
            Enemy.SpellZone[0] = Card(30241314, CardLocation.SpellZone, 0, 1);
        var move = ai.OnSelectIdleCmd(Offer(Bot.Hand[1], Bot.Hand[0], Bot.Hand[2]));
        Check((bool)State("_stock") && !(bool)State("_variant") && State("_prediction") != null,
            "Forecast from the exact list, public banishment " + redirected);
        if (redirected)
            Check(move.Action == MainPhaseAction.MainAction.Summon && Step("Source") == Id.Beta,
                "Preserve Linear under Macro Cosmos");
        else
            Check(move.Action == MainPhaseAction.MainAction.SpSummon && Step("Source") == Id.Linear &&
                Step("Pick") == Id.Epsilon && Step("Cost") == Id.SigmaPlus,
                "Linear over a competing normal Beta and Bonding");
        Check(Bot.Hand.Count == 5 && Bot.Deck.Count == 35 && Bot.Graveyard.Count == 0,
            "The forecast consumes no live costs, public banishment " + redirected);
        ++duel.Turn;
        duel.Player = 1;
        ai.OnNewTurn();
        Check(State("_prediction") == null && State("_decision") == null,
            "New turn retires Linear forecast, public banishment " + redirected);
    }

    private void FailedSearch()
    {
        var beta = Bot.Hand[0];
        var bond = Bot.Hand[1];
        var move = ai.OnSelectIdleCmd(Offer(beta, null, bond));
        var forecast = State("_prediction");
        Check(move.Action == MainPhaseAction.MainAction.Summon && Step("Source") == Id.Beta && forecast != null,
            "Lead Beta before committing Bonding");
        duel.LastSummonPlayer = 0;
        ai.OnSummoning();
        Bot.Hand.Remove(beta);
        beta.Location = CardLocation.MonsterZone;
        Bot.MonsterZone[0] = beta;
        ai.OnMove(beta, 0, (int)CardLocation.Hand, 0, (int)CardLocation.MonsterZone);
        Check(ai.OnSelectEffectYn(beta, Id.Beta * 16), "Take the offered Beta search");
        Chain(beta);
        Chain(Card(Ash, CardLocation.Hand, 0, 1));
        Resolve(1);
        Check(State("_prediction") == null && !Bot.HasInHand(Id.SigmaMinus) &&
            (int)State("_normalCount") == 1 && !ai.HaveSelectedCards(), "Ash leaves no free Minus or extra Normal Summon");
        move = ai.OnSelectIdleCmd(Offer(null, null, bond));
        Check(move.Action == MainPhaseAction.MainAction.Activate && Step("Source") == Id.Bonding &&
            Step("Pick") == Id.Linear && State("_prediction") != null && !ReferenceEquals(forecast, State("_prediction")),
            "Replan through the actual Bonding into Linear");
        Chain(bond);
        duel.SolvingChainIndex = 1;
        var linear = Card(Id.Linear);
        Check(Pick(HintMsg.AddToHand, Card(Id.Beta), Card(Id.SigmaMinus), linear) == linear,
            "Prompt honors the recovery search when Linear is available");
        Resolve();
    }

    private void FailedFusion()
    {
        var minus = Bot.Hand[0];
        var beta = Bot.Hand[1];
        var bond = Bot.Hand[2];
        var move = ai.OnSelectIdleCmd(Offer(null, null, minus));
        Check(move.Action == MainPhaseAction.MainAction.Activate && Step("Source") == Id.SigmaMinus &&
            Step("Pick") == Id.Plasma && State("_prediction") != null, "Project the available hand fusion");
        Bot.Hand.Remove(minus);
        minus.Location = CardLocation.Grave;
        Bot.Graveyard.Add(minus);
        ai.OnMove(minus, 0, (int)CardLocation.Hand, 0, (int)CardLocation.Grave);
        Chain(minus);
        Chain(Card(40605147, CardLocation.SpellZone, 0, 1));
        Resolve(1);
        Check(State("_prediction") == null && Bot.Graveyard.Contains(minus) && Bot.Hand.Contains(beta) &&
            Bot.GetMonsterCount() == 0 && !ai.HaveSelectedCards(), "Strike leaves the discard spent without a free Plasma");
        move = ai.OnSelectIdleCmd(Offer(null, null, bond));
        Check(move.Action == MainPhaseAction.MainAction.Activate && Step("Source") == Id.Bonding &&
            State("_prediction") != null, "Start a new search after fusion negation");
    }

    private static Deck CopyList()
    {
        var copy = new Deck();
        foreach (var card in stock.Cards)
            copy.Cards.Add(card);
        foreach (var card in stock.ExtraCards)
            copy.ExtraCards.Add(card);
        return copy;
    }

    private void Unrecognized(string label)
    {
        Check(!(bool)State("_stock") && !(bool)State("_variant") && !(bool)State("_fiendsmith"), label);
    }

    private static void DroughtList()
    {
        var list = CopyList();
        const int statue = 19740112;
        list.Cards[list.Cards.ToList().FindIndex(c => c.Id == Id.Raigeki)] = NamedCard.Get(statue);
        foreach (int starter in new[] { Id.Linear, Id.Bonding, Id.Beta })
        {
            var probe = new MagnetWarriorChecks(list, starter, Ash, Ash, Imperm, Imperm);
            string expected = starter == Id.Linear ? "Linear" : starter == Id.Bonding ? "Bonding" : "Standard";
            Check(!(bool)probe.State("_stock") && (bool)probe.State("_variant") && probe.State("_path").ToString() == expected,
                "Exact Drought list recognizes the opening " + expected);
        }
        var held = new MagnetWarriorChecks(list, Id.Linear, statue, Ash, Imperm, Imperm);
        Check((bool)held.State("_variant") && held.State("_path").ToString() == "Standard",
            "A hard-drawn Statue cannot be sent from the Deck");
        list.ExtraCards[0] = NamedCard.Get(Id.Baronne);
        new MagnetWarriorChecks(list).Unrecognized("An altered Drought Extra Deck loses its gate");
    }

    private static Deck FiendsmithList()
    {
        var list = CopyList();
        foreach (int id in new[] { Id.Raigeki, Id.HarpiesFeatherDuster, Id.DragonsMind })
            list.Cards.Remove(list.Cards.First(c => c.Id == id));
        foreach (int id in new[] { Id.Reprodocus, Id.Curious, Id.Plasma, Id.Flux, Id.Sheep, Id.Dogurad, Id.Granite })
            list.ExtraCards.Remove(list.ExtraCards.First(c => c.Id == id));
        foreach (int id in new[] { 60764609, 99674361, 84636823 })
            list.Cards.Add(NamedCard.Get(id));
        foreach (int id in new[] { 71818935, 2463794, 49867899, 46640168, 79559912, 94677445, 68431965 })
            list.ExtraCards.Add(NamedCard.Get(id));
        return list;
    }

    private void LacrimaTrigger()
    {
        var lacrima = Bot.MonsterZone[0] = Card(Id.Lacrima, CardLocation.MonsterZone);
        duel.LastSummonedCards.Add(lacrima);
        Check(!ai.OnSelectEffectYn(lacrima, 0), "No Lacrima target before Engraver reaches the grave");
        var engraver = Bot.Hand[0];
        Bot.Hand.Remove(engraver);
        engraver.Location = CardLocation.Grave;
        Bot.Graveyard.Add(engraver);
        ai.OnMove(engraver, 0, (int)CardLocation.Hand, 0, (int)CardLocation.Grave);
        Check(ai.OnSelectEffectYn(lacrima, 0), "Accept the Lacrima summon trigger without a description");
        Check(Pick(HintMsg.Target, Card(Id.Sequence, CardLocation.Grave), engraver) == engraver,
            "Lacrima targets the real Engraver before the trigger enters the chain");
        Chain(lacrima);
        duel.SolvingChainIndex = 1;
        Check(ai.OnSelectOption(new[] { 1190, 1152 }) == 1, "Choose revival over returning Engraver to hand");
        Resolve();
        Check(!ai.HaveSelectedCards(), "No Lacrima target carries into the next fusion");
    }

    private void RiserTrigger(bool drawn)
    {
        var riser = Bot.MonsterZone[2] = Card(Id.Riser, CardLocation.MonsterZone, 2);
        duel.LastSummonedCards.Add(riser);
        Check(ai.OnSelectEffectYn(riser, 0) != drawn, "Riser requires Canceller still in the Deck, drawn " + drawn);
        if (drawn)
            return;
        Chain(riser);
        duel.SolvingChainIndex = 1;
        var canceller = Card(Id.Canceller);
        Check(Pick(HintMsg.ToGrave, Card(Id.Beta), canceller) == canceller,
            "Send the Level 5 Canceller to leave a Level 2 tuner");
        Resolve();
    }

    private static void FiendsmithChecks()
    {
        var list = FiendsmithList();
        new MagnetWarriorChecks(list, Id.Engraver, Id.Linear, Ash, Imperm, Imperm).LacrimaTrigger();
        new MagnetWarriorChecks(list, Id.Beta, Id.Canceller, Ash, Imperm, Imperm).RiserTrigger(true);
        new MagnetWarriorChecks(list, Id.Beta, Id.Linear, Ash, Imperm, Imperm).RiserTrigger(false);
        foreach (int starter in new[] { Id.Linear, Id.Beta })
        {
            var probe = new MagnetWarriorChecks(list, starter, Ash, Ash, Imperm, Imperm);
            Check((bool)probe.State("_fiendsmith") && !(bool)probe.State("_stock") && !(bool)probe.State("_variant"),
                "Only the exact Fiendsmith model accepts starter " + starter);
            bool linear = starter == Id.Linear;
            var hand = probe.Bot.Hand[0];
            var offer = probe.Offer(linear ? null : hand, linear ? hand : null);
            var move = probe.ai.OnSelectIdleCmd(offer);
            Check(move.Action == (linear ? MainPhaseAction.MainAction.SpSummon : MainPhaseAction.MainAction.Summon)
                && probe.Step("Source") == starter && probe.State("_prediction") != null,
                "The variant plans the actual starter " + starter);
        }
        list.Cards[list.Cards.Count - 1] = NamedCard.Get(Id.DragonsMind);
        new MagnetWarriorChecks(list).Unrecognized("Missing Spell Canceller disables the Fiendsmith model");
        list = FiendsmithList();
        list.ExtraCards[list.ExtraCards.Count - 1] = NamedCard.Get(Id.Reprodocus);
        new MagnetWarriorChecks(list).Unrecognized("Missing Shooting Riser disables the Fiendsmith model");
        list = FiendsmithList();
        list.Cards[0] = NamedCard.Get(19740112);
        new MagnetWarriorChecks(list).Unrecognized("Mixed Drought and Fiendsmith packages are outside both gates");
        Check(!(bool)new MagnetWarriorChecks(stock).State("_fiendsmith") &&
            !(bool)new MagnetWarriorChecks(stock).State("_variant"), "Stock never activates either variant");
    }

    private static void PlannerChecks()
    {
        new MagnetWarriorChecks(stock, Id.Linear, Id.Beta, Id.Bonding, Ash, Imperm).ChooseStarter(false);
        new MagnetWarriorChecks(stock, Id.Linear, Id.Beta, Id.Bonding, Ash, Imperm).ChooseStarter(true);
        new MagnetWarriorChecks(stock, Id.Beta, Id.Bonding, Ash, Ash, Imperm).FailedSearch();
        new MagnetWarriorChecks(stock, Id.SigmaMinus, Id.Beta, Id.Bonding, Ash, Imperm).FailedFusion();
        new MagnetWarriorChecks(stock, Id.Beta, Id.Bonding, Ash, Imperm, Imperm).Deadline();
        var unknown = CopyList();
        unknown.Cards[0] = NamedCard.Get(Id.Raigeki);
        new MagnetWarriorChecks(unknown).Unrecognized("One Main Deck replacement disables the stock model");
        unknown = CopyList();
        unknown.ExtraCards[0] = NamedCard.Get(Id.Baronne);
        new MagnetWarriorChecks(unknown).Unrecognized("One Extra Deck replacement disables the stock model");
        DroughtList();
        FiendsmithChecks();
    }

    private void BattleTarget(int life, bool hidden, bool defense, bool withdrawn)
    {
        duel.Turn = 3;
        duel.Player = 0;
        duel.Phase = DuelPhase.BattleStep;
        ai.OnNewTurn();
        ai.OnNewPhase();
        Enemy.LifePoints = life;
        var boss = Bot.MonsterZone[0] = Card(89631139, CardLocation.MonsterZone);
        var wall = Enemy.MonsterZone[0] = Card(46986414, CardLocation.MonsterZone, 0, 1);
        var weak = Enemy.MonsterZone[1] = Card(hidden ? 0 : 91152256, CardLocation.MonsterZone, 1, 1);
        if (hidden)
            weak.Position = (int)CardPosition.FaceDownDefence;
        else if (defense)
            weak.Position = (int)CardPosition.FaceUpDefence;
        var phase = new BattlePhase { CanMainPhaseTwo = true };
        phase.AttackableCards.Add(boss);
        var attack = ai.OnSelectBattleCmd(phase);
        string label = withdrawn ? "withdrawn target" : hidden ? "unknown defender" :
            defense ? "face-up defender" : life == 1200 ? "visible lethal" : "nonlethal control";
        Check(attack.Action == BattlePhaseAction.BattleAction.Attack && attack.Index == 0,
            "Dispatch the legal attacker for " + label);
        if (withdrawn)
            Enemy.MonsterZone[1] = null;
        var targets = withdrawn ? new[] { wall } : new[] { wall, weak };
        var chosen = ai.OnSelectCard(targets, 1, 1, HintMsg.AttackTarget, true);
        var expected = !withdrawn && !hidden && !defense && life == 1200 ? weak : wall;
        Check(chosen.Count == 1 && chosen[0] == expected && targets.Contains(expected),
            "Honor the current target list and public damage for " + label);
    }

    private static void BattleChecks()
    {
        new MagnetWarriorChecks(stock).BattleTarget(1200, false, false, false);
        new MagnetWarriorChecks(stock).BattleTarget(2600, false, false, false);
        new MagnetWarriorChecks(stock).BattleTarget(1200, true, false, false);
        new MagnetWarriorChecks(stock).BattleTarget(1200, false, true, false);
        new MagnetWarriorChecks(stock).BattleTarget(1200, false, false, true);
    }

    private static int Main(string[] args)
    {
        Config.Load(new string[0]);
        NamedCardsManager.Init(args[0]);
        DecksManager.Init();
        stock = Deck.Load(args[1]);
        var setup = new MagnetWarriorChecks(stock, Id.Linear, Id.Epsilon, Id.SigmaPlus, Ash, Imperm);
        Check(setup.ai.Executor.Deck == "AI_MagnetWarrior" && setup.Bot.Deck.Count == 35 && setup.Bot.ExtraDeck.Count == 15,
            "Use the registered deck with actual Main and Extra cards");
        setup.LinearCosts();
        new MagnetWarriorChecks(stock).RouteSelections();
        new MagnetWarriorChecks(stock).BlockSearch(false, false);
        new MagnetWarriorChecks(stock).BlockSearch(true, false);
        new MagnetWarriorChecks(stock).BlockSearch(false, true);
        new MagnetWarriorChecks(stock).ArrowChecks(5);
        new MagnetWarriorChecks(stock).ArrowChecks(6);
        new MagnetWarriorChecks(stock).MindChecks();
        BattleChecks();
        LinearBetaChecks();
        PlannerChecks();
        Console.WriteLine("{0} of {1} MagnetWarrior checks passed.", passed, passed + failed);
        return failed == 0 ? 0 : 1;
    }
}
