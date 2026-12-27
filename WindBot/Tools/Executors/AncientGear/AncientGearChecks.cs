using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using WindBot;
using WindBot.Game;
using WindBot.Game.AI;
using YGOSharp.Network;
using YGOSharp.OCGWrapper;
using YGOSharp.OCGWrapper.Enums;
using Id = WindBot.Game.AI.Decks.AncientGearExecutor.CardId;
using Action = WindBot.Game.MainPhaseAction.MainAction;

// Synthetic legal offers. Run against the Standard CDB and AI_AncientGear.ydk.
internal static class AncientGearChecks
{
    private static Deck deck;
    private static Duel duel;
    private static GameAI ai;
    private static ClientField bot;
    private static int checks;

    private static void Check(bool success, string message)
    {
        if (!success) throw new InvalidOperationException("FAIL " + message);
        Console.WriteLine("PASS " + message);
        checks++;
    }

    private static ClientCard Make(int id, CardLocation location)
    {
        return new ClientCard(id, location, 0, (int)CardPosition.FaceUpAttack) { Controller = 0 };
    }

    // Populate the same dynamic fields used by the dispatcher after a card update.
    private static void UpdateStats(ClientCard card)
    {
        NamedCard data = card.Data;
        using (var stream = new MemoryStream())
        using (var writer = new BinaryWriter(stream))
        using (var reader = new BinaryReader(stream))
        {
            writer.Write((int)(Query.Type | Query.Level | Query.Rank | Query.Race | Query.Attribute
                | Query.Attack | Query.Defence | Query.BaseAttack | Query.BaseDefence | Query.Link));
            writer.Write(data.Type);
            writer.Write(data.HasType(CardType.Xyz) || data.HasType(CardType.Link) ? 0 : data.Level);
            writer.Write(data.HasType(CardType.Xyz) ? data.Level : 0);
            writer.Write(data.Attribute);
            writer.Write(data.Race);
            writer.Write(data.Attack);
            writer.Write(data.Defense);
            writer.Write(data.Attack);
            writer.Write(data.Defense);
            writer.Write(data.HasType(CardType.Link) ? data.Level : 0);
            writer.Write(data.LinkMarker);
            stream.Position = 0;
            card.Update(reader, duel);
        }
    }

    private static ClientCard Body(int id, int slot)
    {
        ClientCard card = Make(id, CardLocation.MonsterZone);
        UpdateStats(card);
        card.Sequence = slot;
        bot.MonsterZone[slot] = card;
        return card;
    }

    private static void Start(int turn = 1, params int[] hand)
    {
        duel = new Duel { Turn = turn, Player = 0, Phase = DuelPhase.Main1, IsNewRule = true, IsNewRule2020 = true };
        bot = duel.Fields[0];
        bot.Init(deck.Cards.Count - hand.Length, 0, 0);
        var remaining = deck.Cards.ToList();
        foreach (int id in hand)
        {
            NamedCard printing = remaining.First(c => c.Id == id || NamedCard.IsAltartAlias(c.Id, c.Alias) && c.Alias == id);
            remaining.Remove(printing);
            ClientCard card = Make(printing.Id, CardLocation.Hand);
            UpdateStats(card);
            card.Sequence = bot.Hand.Count;
            bot.Hand.Add(card);
        }
        bot.SetInitialDeck(remaining);
        duel.Fields[1].Init(40, 0, 1);
        duel.Fields[1].LifePoints = bot.LifePoints = 8000;
        foreach (NamedCard card in deck.ExtraCards)
        {
            ClientCard extra = Make(card.Id, CardLocation.Extra);
            UpdateStats(extra);
            extra.Sequence = bot.ExtraDeck.Count;
            bot.ExtraDeck.Add(extra);
        }
        ai = new GameAI(new GameClient(new WindBotInfo { Chat = false, Deck = "AncientGear", Dialog = "default" }), duel);
        ai.Executor = DecksManager.Instantiate(ai, duel);
        ai.OnNewTurn();
        ai.OnNewPhase();
    }

    private static void BeginLink(ClientCard card, int desc = 0)
    {
        duel.LastChainLocation = card.Location;
        ai.OnChaining(card, card.Controller);
        duel.CurrentChain.Add(card);
        duel.CurrentChainInfo.Add(new ChainInfo(card, card.Controller, desc));
        duel.LastChainPlayer = card.Controller;
    }

    private static void FinishChain()
    {
        ai.OnChainEnd();
        duel.LastChainPlayer = -1;
        duel.LastChainLocation = 0;
        duel.CurrentChain.Clear();
        duel.CurrentChainInfo.Clear();
        duel.SolvingChainIndex = 0;
        duel.NegatedChainIndexList.Clear();
    }

    private static void NegateWithAsh(ClientCard starter, int desc)
    {
        BeginLink(starter, desc);
        ClientCard ash = Make(Id.AshBlossomJoyousSpring, CardLocation.Grave);
        ash.Controller = 1;
        duel.Fields[1].Graveyard.Add(ash);
        BeginLink(ash);
        duel.SolvingChainIndex = 2;
        duel.NegatedChainIndexList.Add(1);
        ai.OnChainSolved(2);
        duel.SolvingChainIndex = 1;
        ai.OnChainSolved(1);
        FinishChain();
    }

    private static ClientCard LeaveHand(int id, CardLocation destination, int slot = 0)
    {
        ClientCard card = bot.Hand.First(c => c.Id == id);
        bot.Hand.Remove(card);
        duel.AddCard(destination, card, 0, slot, (int)CardPosition.FaceUpAttack, card.RawId);
        ai.OnMove(card, 0, (int)CardLocation.Hand, 0, (int)destination);
        return card;
    }

    private static void OfferHandEffect(MainPhase menu, int id, int desc = 0)
    {
        menu.ActivableIndexes.Add(menu.ActivableCards.Count);
        menu.ActivableCards.Add(bot.Hand.First(c => c.Id == id));
        menu.ActivableDescs.Add(desc);
    }

    private static MainPhaseAction StarterMenu(bool advance)
    {
        var menu = duel.MainPhase = new MainPhase { CanEndPhase = true };
        foreach (int id in new[] { Id.Wyvern, Id.Statue })
        {
            ClientCard starter = bot.Hand.First(c => c.Id == id);
            starter.ActionIndex[(int)Action.Summon] = menu.SummonableCards.Count;
            menu.SummonableCards.Add(starter);
        }
        if (advance) OfferHandEffect(menu, Id.Advance);
        return ai.OnSelectIdleCmd(menu);
    }

    private static void StartAdvance()
    {
        Start(1, Id.Advance, Id.Wyvern, Id.Statue, Id.InfiniteImpermanence, Id.AshBlossomJoyousSpring);
    }

    private static ClientCard DeckCard(int id)
    {
        ClientCard card = Make(id, CardLocation.Deck);
        UpdateStats(card);
        return card;
    }

    private static ClientCard Opponent(int id, int slot, bool defense = false)
    {
        ClientCard card = Make(id, CardLocation.MonsterZone);
        UpdateStats(card);
        card.Controller = 1;
        card.Sequence = slot;
        card.Position = (int)(defense ? CardPosition.FaceUpDefence : CardPosition.FaceUpAttack);
        duel.Fields[1].MonsterZone[slot] = card;
        return card;
    }

    private static void StarterChecks()
    {
        StartAdvance();
        Check(StarterMenu(true).Action == Action.Activate && !ai.HaveSelectedCards(),
            "Use Advance before either normal summon on an empty field");
        ClientCard advance = LeaveHand(Id.Advance, CardLocation.SpellZone);
        BeginLink(advance);
        duel.SolvingChainIndex = 1;
        ClientCard catapult = DeckCard(Id.Catapult);
        var pick = ai.OnSelectCard(new[] { DeckCard(Id.Fortress), DeckCard(Id.Fusion), catapult },
            1, 1, HintMsg.AddToHand, false);
        Check(pick.Single() == catapult, "Search Catapult while Advance provides the destruction target");
        ai.OnChainSolved(1);
        FinishChain();

        StartAdvance();
        Check(StarterMenu(true).Action == Action.Activate, "Try Advance with Statue still available");
        advance = LeaveHand(Id.Advance, CardLocation.SpellZone);
        NegateWithAsh(advance, 0);
        MainPhaseAction retry = StarterMenu(false);
        Check(retry.Action == Action.Summon && retry.Index == 1 && !ai.HaveSelectedCards(),
            "After Ash negates Advance, recover with the second offered normal summon, Statue");

        Start(2, Id.Statue, Id.Wyvern, Id.InfiniteImpermanence);
        Opponent(Id.Wyvern, 0);
        var menu = duel.MainPhase = new MainPhase { CanEndPhase = true, CanBattlePhase = true };
        menu.SummonableCards.Add(bot.Hand.First(c => c.Id == Id.Wyvern));
        menu.SpecialSummonableCards.Add(bot.Hand.First(c => c.Id == Id.Statue));
        Check(ai.OnSelectIdleCmd(menu).Action == Action.SpSummon,
            "Special summon Statue before using the normal summon when the opponent controls a monster");
    }

    private static void CatapultChecks(bool set)
    {
        Start(3, Id.Catapult, Id.Town, Id.Fortress);
        ClientCard town = LeaveHand(Id.Town, CardLocation.SpellZone, 5);
        ClientCard fortress = LeaveHand(Id.Fortress, CardLocation.SpellZone, 1);
        ClientCard catapult = bot.Hand.First(c => c.Id == Id.Catapult);
        if (set)
        {
            LeaveHand(Id.Catapult, CardLocation.SpellZone);
            catapult.Position = (int)CardPosition.FaceDownDefence;
        }
        var menu = duel.MainPhase = new MainPhase { CanEndPhase = true, CanBattlePhase = true };
        menu.ActivableCards.Add(catapult);
        menu.ActivableDescs.Add(Id.Catapult * 16);
        menu.ActivableIndexes.Add(0);
        Check(ai.OnSelectIdleCmd(menu).Action == Action.Activate, set
            ? "Use a previously set Catapult with Geartown" : "Activate Catapult from hand with Geartown");
        if (!set) LeaveHand(Id.Catapult, CardLocation.SpellZone);
        catapult.Position = (int)CardPosition.FaceUpAttack;
        BeginLink(catapult, Id.Catapult * 16);
        var target = ai.OnSelectCard(new[] { fortress, town }, 1, 1, HintMsg.Destroy, false);
        Check(target.Single() == town, "Destroy Geartown for the second summon and preserve Fortress");
        duel.SolvingChainIndex = 1;
        ClientCard dark = DeckCard(Id.Dark);
        var recruit = ai.OnSelectCard(new[] { DeckCard(Id.Golem), dark }, 1, 1, HintMsg.SpSummon, false);
        Check(recruit.Single() == dark, "Recruit Dark Golem through the Catapult bypass");
        ai.OnChainSolved(1);
        FinishChain();
    }

    private static void GolemSearch(bool spent)
    {
        Start(2, Id.AshBlossomJoyousSpring, Id.AshBlossomJoyousSpring);
        Opponent(Id.Wyvern, 0);
        if (spent)
        {
            duel.LastSummonPlayer = 0;
            duel.SummoningCards.Add(Body(Id.Statue, 0));
            ai.OnSummoning();
            duel.SummoningCards.Clear();
            bot.MonsterZone[0] = null;
        }
        ClientCard dark = Body(Id.Dark, 0);
        BeginLink(dark, Id.Dark * 16);
        duel.SolvingChainIndex = 1;
        ClientCard fusion = DeckCard(Id.Fusion);
        ClientCard tanker = DeckCard(Id.Tanker);
        ClientCard fortress = DeckCard(Id.Fortress);
        var additions = ai.OnSelectCard(new[] { DeckCard(Id.Statue), fortress, tanker, fusion },
            1, 2, HintMsg.AddToHand, false);
        Check(additions.Count == 2 && additions.Contains(fusion) && additions.Contains(spent ? fortress : tanker),
            spent ? "Protect the Fusion with Fortress after using the normal summon"
            : "Find Tanker alongside Fusion when an opposing monster enables revival");
        foreach (ClientCard card in additions)
            duel.AddCard(CardLocation.Hand, card, 0, bot.Hand.Count, card.Position, card.Id);
        var discard = ai.OnSelectCard(additions.Concat(bot.Hand.Take(2)).ToArray(), 1, 1, HintMsg.Discard, false);
        Check(discard.Single().Id == Id.AshBlossomJoyousSpring, "Discard one duplicate without losing the searched pair");
        ai.OnChainSolved(1);
        FinishChain();
    }

    private static void FusionChecks()
    {
        Start(2, Id.Fusion, Id.Tanker, Id.AshBlossomJoyousSpring);
        ClientCard dark = Body(Id.Dark, 0);
        using (var stream = new MemoryStream())
        using (var writer = new BinaryWriter(stream))
        using (var reader = new BinaryReader(stream))
        {
            writer.Write((int)Query.Alias);
            writer.Write(Id.Golem);
            stream.Position = 0;
            dark.Update(reader, duel);
        }
        ClientCard tanker = bot.Hand.First(c => c.Id == Id.Tanker);
        BeginLink(LeaveHand(Id.Fusion, CardLocation.SpellZone));
        duel.SolvingChainIndex = 1;
        ClientCard giant = bot.ExtraDeck.First(c => c.Id == Id.Giant);
        var fusion = ai.OnSelectCard(new[] { bot.ExtraDeck.First(c => c.Id == Id.Megaton), giant },
            1, 1, HintMsg.SpSummon, false);
        Check(fusion.Single() == giant, "Choose Chaos Giant from legal Fusion targets");
        var first = ai.OnSelectCard(new[] { tanker, dark }, 1, 1, HintMsg.FusionMaterial, false);
        Check(first.Single() == dark && dark.CurrentCode == Id.Golem,
            "Use the on-field Golem name before any deck materials become legal");
        var remaining = new[] { tanker, DeckCard(Id.Wyvern), DeckCard(Id.Box), DeckCard(Id.Statue) }.ToList();
        for (int i = 0; i < 3; i++)
        {
            var next = ai.OnSelectCard(remaining, 1, 1, HintMsg.FusionMaterial, false);
            Check(next.Count == 1 && next[0].Location == CardLocation.Deck && remaining.Remove(next[0]),
                "Choose a fresh offered Deck material for Chaos Giant slot " + (i + 2));
        }
        Check(remaining.Single() == tanker && !ai.HaveSelectedCards(), "Keep Tanker for the post-Fusion normal summon");
        ai.OnChainSolved(1);
        FinishChain();
    }

    private static void ScheduleChecks(bool occupied)
    {
        Start(1, Id.Exceptional, Id.Urgent);
        if (occupied) Body(Id.Statue, 0);
        BeginLink(LeaveHand(Id.Exceptional, CardLocation.SpellZone), Id.Exceptional * 16);
        duel.SolvingChainIndex = 1;
        Check(ai.OnSelectYesNo(Id.Exceptional * 16 + 2) != occupied, occupied
            ? "Decline the opposing 3000 ATK token when it cannot enable Urgent Schedule"
            : "Give the opponent a token to enable Urgent Schedule on an empty field");
        ai.OnChainSolved(1);
        FinishChain();
    }

    private static void Disable(ClientCard card)
    {
        using (var stream = new MemoryStream())
        using (var writer = new BinaryWriter(stream))
        using (var reader = new BinaryReader(stream))
        {
            writer.Write((int)Query.Status);
            writer.Write(1);
            stream.Position = 0;
            card.Update(reader, duel);
        }
    }

    private static void ScheduleLinks(bool exceptional)
    {
        Start(exceptional ? 1 : 2, Id.Babel);
        if (exceptional)
            bot.Graveyard.Add(Make(Id.Exceptional, CardLocation.Grave));
        else
            Opponent(Id.Wyvern, 0);
        ClientCard statue = Body(Id.Statue, 0);
        ClientCard dark = Body(Id.Dark, 1);
        Disable(statue);
        Disable(dark);
        var menu = duel.MainPhase = new MainPhase { CanEndPhase = true, CanBattlePhase = !exceptional };
        foreach (int id in new[] { Id.Knight, Id.Ballista })
        {
            ClientCard extra = bot.ExtraDeck.First(c => c.Id == id);
            extra.ActionIndex[(int)Action.SpSummon] = menu.SpecialSummonableCards.Count;
            menu.SpecialSummonableCards.Add(extra);
        }
        MainPhaseAction move = ai.OnSelectIdleCmd(menu);
        Check(move.Action == Action.SpSummon && move.Index == (exceptional ? 0 : 1),
            exceptional ? "Recover Statue through Knight with Babeldecker drawn"
            : "Use the disabled pair for Ballista when Geartown has a visible target");
        if (exceptional)
        {
            var material = ai.OnSelectCard(new[] { statue }, 1, 1, HintMsg.LinkMaterial, false);
            Check(material.Single() == statue, "Use only the disabled Statue to make Clockwork Knight");
        }
        else
        {
            var pair = ai.OnSelectCard(new[] { dark, statue }, 2, 2, HintMsg.LinkMaterial, false);
            Check(pair.Count == 2 && pair.Contains(statue) && pair.Contains(dark),
                "Use the actual disabled Dark Golem instead of assuming Babeldecker is available");
        }
        ai.CleanSelectMaterials();
    }

    private static void CatapultWithDark(bool lastZone)
    {
        Start(1, Id.Dark, Id.Catapult);
        BeginLink(LeaveHand(Id.Catapult, CardLocation.SpellZone), Id.Catapult * 16);
        // Space can change between activation and the resolving summon prompt.
        if (lastZone)
        {
            Body(Id.Wyvern, 0);
            Body(Id.Box, 1);
            Body(Id.Hound, 2);
            Body(Id.Statue, 3);
        }
        duel.SolvingChainIndex = 1;
        ClientCard dark = DeckCard(Id.Dark);
        ClientCard tanker = DeckCard(Id.Tanker);
        var choice = ai.OnSelectCard(lastZone ? new[] { tanker, dark } : new[] { dark, tanker },
            1, 1, HintMsg.SpSummon, false);
        Check(choice.Single() == (lastZone ? dark : tanker), lastZone
            ? "Use the last available zone for Dark Golem without planning a second summon"
            : "Recruit Tanker with Catapult when Dark Golem is already in hand");
        ai.OnChainSolved(1);
        FinishChain();
    }

    private static void SearchAlternatives()
    {
        Start(1, Id.Dark);
        ClientCard statue = Body(Id.Statue, 0);
        BeginLink(statue, Id.Statue * 16);
        duel.SolvingChainIndex = 1;
        ClientCard tanker = DeckCard(Id.Tanker);
        var target = ai.OnSelectCard(new[] { DeckCard(Id.Dark), tanker }, 1, 1, HintMsg.SpSummon, false);
        Check(target.Single() == tanker, "Use Tanker from Deck to summon the Dark Golem already in hand");
        ai.OnChainSolved(1);
        FinishChain();

        Start(1);
        Body(Id.Dark, 0);
        BeginLink(Make(Id.Town, CardLocation.Grave));
        duel.SolvingChainIndex = 1;
        ClientCard wyvern = DeckCard(Id.Wyvern);
        target = ai.OnSelectCard(new[] { DeckCard(Id.Dark), wyvern }, 1, 1, HintMsg.SpSummon, false);
        Check(target.Single() == wyvern, "Choose Wyvern over a duplicate Dark Golem after Catapult destroys Geartown");
        ai.OnChainSolved(1);
        FinishChain();
    }

    private static void BattleChecks()
    {
        Start(2);
        duel.Phase = DuelPhase.BattleStep;
        duel.Fields[1].LifePoints = 2500;
        ai.OnNewPhase();
        ClientCard small = Body(Id.Wyvern, 0);
        ClientCard giant = Body(Id.Giant, 1);
        giant.ActionIndex[(int)BattlePhaseAction.BattleAction.Attack] = 1;
        var battle = duel.BattlePhase;
        battle.CanMainPhaseTwo = true;
        battle.AttackableCards.Add(small);
        battle.AttackableCards.Add(giant);
        ClientCard armored = Opponent(Id.Golem, 0, true);
        ClientCard weak = Opponent(Id.Box, 1, true);
        BattlePhaseAction attack = ai.OnSelectBattleCmd(battle);
        Check(attack.Action == BattlePhaseAction.BattleAction.Attack && attack.Index == 1,
            "Lead with Chaos Giant when its piercing damage can finish the duel");
        var target = ai.OnSelectCard(new[] { armored, weak }, 1, 1, HintMsg.AttackTarget, true);
        Check(target.Count == 1 && target[0] == weak, "Choose lethal piercing against the lower offered defense");
        Start(2);
        duel.Phase = DuelPhase.BattleStep;
        duel.Fields[1].LifePoints = 3000;
        ai.OnNewPhase();
        small = Body(Id.Wyvern, 0);
        giant = Body(Id.Giant, 1);
        small.CanDirectAttack = giant.CanDirectAttack = true;
        giant.ActionIndex[(int)BattlePhaseAction.BattleAction.Attack] = 1;
        battle = duel.BattlePhase;
        battle.CanMainPhaseTwo = true;
        battle.AttackableCards.Add(small);
        battle.AttackableCards.Add(giant);
        attack = ai.OnSelectBattleCmd(battle);
        Check(attack.Action == BattlePhaseAction.BattleAction.Attack && attack.Index == 1,
            "Take the direct finish with the second attacker");
    }

    private static void BudgetChecks()
    {
        StartAdvance();
        Type type = ai.Executor.GetType();
        const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;
        var gate = (SemaphoreSlim)type.GetField("SearchSlots", flags).GetValue(null);
        int limit = (int)type.GetField("DeadlineMs", flags).GetRawConstantValue();
        int permits = gate.CurrentCount;
        int held = 0;
        try
        {
            while (gate.Wait(0)) held++;
            var watch = Stopwatch.StartNew();
            Action fallback = StarterMenu(true).Action;
            watch.Stop();
            Check(held > 0 && watch.ElapsedMilliseconds >= limit / 2 && watch.ElapsedMilliseconds < limit + 500
                && type.GetField("choice", flags).GetValue(ai.Executor) == null && (fallback == Action.Activate || fallback == Action.Summon),
                "Saturated search returns a tactical fallback within the queue budget (" + watch.ElapsedMilliseconds + " ms)");
            Check(gate.CurrentCount == 0, "A timed out waiter releases no foreign permit");
        }
        finally
        {
            if (held > 0) gate.Release(held);
        }
        Check(StarterMenu(true).Action == Action.Activate && gate.CurrentCount == permits
            && type.GetField("choice", flags).GetValue(ai.Executor) != null,
            "An admitted search returns its permit and a real plan");

        var original = Stopwatch.StartNew();
        var offers = type.GetField("observedOffers", flags).GetValue(ai.Executor);
        var position = type.GetMethod("Observe", flags).Invoke(ai.Executor, null);
        Thread.Sleep(limit + 15);
        object expired = type.GetMethod("Search", flags).Invoke(null,
            new object[] { position, offers, original, CancellationToken.None });
        Check(expired == null, "Later search phases honor the original elapsed budget");

        // Install a real but unconnected client before the executor subscribes.
        var connection = new YGOClient();
        typeof(GameClient).GetProperty("Connection").SetValue(ai.Game, connection, null);
        ai.Executor = DecksManager.Instantiate(ai, duel);
        ai.OnNewTurn();
        Check(StarterMenu(true).Action == Action.Activate, "Plan before the connection retires");
        connection.Close();
        connection.Update();
        var cancellation = (CancellationTokenSource)type.GetField("disconnected", flags).GetValue(ai.Executor);
        Check(cancellation.IsCancellationRequested && ai.OnSelectIdleCmd(duel.MainPhase).Action == Action.ToEndPhase
            && !ai.HaveSelectedCards() && gate.CurrentCount == permits,
            "Disconnect cancels replay of the cached menu without leaking selections or permits");
        StartAdvance();
        Check(StarterMenu(true).Action == Action.Activate && gate.CurrentCount == permits,
            "A new duel plans independently of the disconnected one");
    }

    private static int Main(string[] args)
    {
        if (args.Length < 1 || args.Length > 2) return 2;
        Config.Load(new string[0]);
        NamedCardsManager.Init(args[0]);
        DecksManager.Init();
        deck = Deck.Load(args.Length == 2 ? args[1] : Path.Combine("Decks", "AI_AncientGear.ydk"));
        Check(DecksManager.HasDeck("AncientGear") && deck != null && deck.Cards.Count == 40
            && deck.ExtraCards.Count == 15, "AncientGear registration and 40/15 list");
        StarterChecks();
        CatapultChecks(false);
        CatapultChecks(true);
        GolemSearch(false);
        GolemSearch(true);
        FusionChecks();
        ScheduleChecks(false);
        ScheduleChecks(true);
        ScheduleLinks(false);
        ScheduleLinks(true);
        SearchAlternatives();
        CatapultWithDark(false);
        CatapultWithDark(true);
        BattleChecks();
        BudgetChecks();
        Console.WriteLine("Passed {0} AncientGear checks.", checks);
        return 0;
    }
}
