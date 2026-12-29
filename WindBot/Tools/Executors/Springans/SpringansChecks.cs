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
using Id = WindBot.Game.AI.Decks.SpringansExecutor.CardId;
using Action = WindBot.Game.MainPhaseAction.MainAction;

// Synthetic legal offers. Run against the Standard CDB and AI_Springans.ydk.
internal static class SpringansChecks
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
        ai = new GameAI(new GameClient(new WindBotInfo { Chat = false, Deck = "Springans", Dialog = "default" }), duel);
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

    private static MainPhase Menu()
    {
        return duel.MainPhase = new MainPhase
        {
            CanEndPhase = true,
            CanBattlePhase = duel.Turn > 1 && duel.Phase == DuelPhase.Main1
        };
    }

    private static void OfferEffect(MainPhase menu, ClientCard source, int desc)
    {
        menu.ActivableIndexes.Add(menu.ActivableCards.Count);
        menu.ActivableCards.Add(source);
        menu.ActivableDescs.Add(desc);
    }

    private static void Normal(MainPhase menu, params int[] ids)
    {
        foreach (int id in ids)
        {
            ClientCard card = bot.Hand.First(c => c.Id == id && !menu.SummonableCards.Contains(c));
            card.ActionIndex[(int)Action.Summon] = menu.SummonableCards.Count;
            menu.SummonableCards.Add(card);
        }
    }

    private static void StartWatch()
    {
        Start(1, Id.Watch, Id.Booty, Id.InfiniteImpermanence, Id.AshBlossomJoyousSpring, Id.AshBlossomJoyousSpring);
    }

    private static MainPhaseAction WatchMenu()
    {
        MainPhase menu = Menu();
        OfferHandEffect(menu, Id.Booty);
        OfferHandEffect(menu, Id.Watch);
        return ai.OnSelectIdleCmd(menu);
    }

    private static void FieldAccess()
    {
        StartWatch();
        MainPhaseAction action = WatchMenu();
        Check(action.Action == Action.Activate && action.Index == 1 && !ai.HaveSelectedCards(),
            "Use Watch before Booty with no field spell");
        BeginLink(LeaveHand(Id.Watch, CardLocation.SpellZone));
        duel.SolvingChainIndex = 1;
        ClientCard field = DeckCard(Id.Golgonda);
        var selected = ai.OnSelectCard(new[] { field }, 1, 1, HintMsg.AddToHand, false);
        Check(selected.Single() == field, "Take the offered Golgonda");
        duel.AddCard(CardLocation.Hand, field, 0, bot.Hand.Count, field.Position, field.RawId);
        ai.OnMove(field, 0, (int)CardLocation.Deck, 0, (int)CardLocation.Hand);
        ai.OnChainSolved(1);
        FinishChain();
        MainPhase menu = Menu();
        OfferHandEffect(menu, Id.Booty);
        OfferHandEffect(menu, Id.Golgonda);
        action = ai.OnSelectIdleCmd(menu);
        Check(action.Action == Action.Activate && action.Index == 1, "Preserve Booty as the Golgonda discard");

        StartWatch();
        ClientCard droll = Make(94145021, CardLocation.Grave);
        droll.Controller = 1;
        BeginLink(droll);
        duel.SolvingChainIndex = 1;
        ai.OnChainSolved(1);
        FinishChain();
        // Droll removes the search from the menu. Booty can still place the field directly.
        menu = Menu();
        OfferHandEffect(menu, Id.Booty);
        Check(ai.OnSelectIdleCmd(menu).Action == Action.Activate, "Play Booty when Droll prevents Watch");
        ClientCard booty = LeaveHand(Id.Booty, CardLocation.SpellZone);
        menu = Menu();
        OfferEffect(menu, booty, Id.Booty * 16 + 1);
        Check(ai.OnSelectIdleCmd(menu).Action == Action.Activate, "Resolve the face-up Booty effect under Droll");
        BeginLink(booty, Id.Booty * 16 + 1);
        duel.SolvingChainIndex = 1;
        field = DeckCard(Id.Golgonda);
        Check(ai.OnSelectCard(new[] { field }, 1, 1, HintMsg.ToField, false).Single() == field,
            "Place Golgonda from the Deck without adding to hand");
    }

    private static void GolgondaDiscard(bool spare)
    {
        Start(1, Id.Golgonda, Id.Tally, spare ? Id.AshBlossomJoyousSpring : Id.Tally);
        if (!spare) LeaveHand(Id.Tally, CardLocation.Grave);
        MainPhase menu = Menu();
        OfferHandEffect(menu, Id.Tally, Id.Tally * 16);
        OfferHandEffect(menu, Id.Golgonda);
        MainPhaseAction opening = ai.OnSelectIdleCmd(menu);
        if (!spare && opening.Action == Action.Activate && opening.Index == 0)
        {
            Check(!bot.HasInDeck(Id.Tally), "Search with the last Tally before Golgonda");
            return;
        }
        Check(opening.Action == Action.Activate && opening.Index == 1,
            "Activate the field before spending any cards on its effect");
        ClientCard field = LeaveHand(Id.Golgonda, CardLocation.SpellZone, 5);
        menu = Menu();
        OfferHandEffect(menu, Id.Tally, Id.Tally * 16);
        OfferEffect(menu, field, Id.Golgonda * 16);
        MainPhaseAction action = ai.OnSelectIdleCmd(menu);
        Check(action.Action == Action.Activate && action.Index == (spare ? 1 : 0),
            spare ? "Discard Tally for a second searchable copy" : "Retain the last Tally for its own effect");
        if (!spare) return;
        BeginLink(field, Id.Golgonda * 16);
        ClientCard tally = bot.Hand.First(c => c.Id == Id.Tally);
        Check(ai.OnSelectCard(new[] { tally }, 1, 1, HintMsg.Discard, false).Single() == tally,
            "Accept only the offered Springans discard");
        duel.SolvingChainIndex = 1;
        ClientCard merry = bot.ExtraDeck.First(c => c.Id == Id.Merrymaker);
        ClientCard gung = bot.ExtraDeck.First(c => c.Id == Id.GungHo);
        Check(ai.OnSelectCard(new[] { gung, merry }, 1, 1, HintMsg.SpSummon, false).Single() == merry,
            "Choose Merrymaker for the Golgonda route");
    }

    private static void ZooChecks()
    {
        Start(1, Id.Ratpier, Id.AshBlossomJoyousSpring, Id.InfiniteImpermanence);
        MainPhase menu = Menu();
        Normal(menu, Id.AshBlossomJoyousSpring, Id.Ratpier);
        MainPhaseAction action = ai.OnSelectIdleCmd(menu);
        Check(action.Action == Action.Summon && action.Index == 1, "Choose Ratpier at its offered normal index");
        ClientCard rat = LeaveHand(Id.Ratpier, CardLocation.MonsterZone);
        BeginLink(rat, Id.Ratpier * 16);
        duel.SolvingChainIndex = 1;
        ClientCard barrage = DeckCard(Id.Barrage);
        Check(ai.OnSelectCard(new[] { DeckCard(Id.Ratpier), barrage }, 1, 1, HintMsg.ToGrave, false).Single() == barrage,
            "Preserve both remaining Ratpier copies");
        ai.OnChainSolved(1);
        FinishChain();
        bot.MonsterZone[0] = null;
        ClientCard drident = Body(Id.Drident, 0);
        drident.RawOverlays.Add(Id.Ratpier);
        Opponent(Id.Fraktall, 1);
        menu = Menu();
        OfferEffect(menu, drident, Id.Drident * 16);
        OfferEffect(menu, drident, Id.Ratpier * 16 + 1);
        action = ai.OnSelectIdleCmd(menu);
        Check(action.Action == Action.Activate && action.Index == 1,
            "Prefer inherited Ratpier over a Drident pop using the same material");
    }

    private static void InterruptedDrident(string scenario)
    {
        bool drawn = scenario == "drawn" || scenario == "exhausted";
        bool onlyRat = scenario == "one material" || scenario == "reversed single" || scenario == "summon only";
        bool early = scenario == "drawn" || scenario == "Ash";
        if (drawn) Start(1, Id.Ratpier, Id.Ratpier, Id.Ratpier, Id.InfiniteImpermanence, Id.AshBlossomJoyousSpring);
        else Start(1, Id.Ratpier, Id.AshBlossomJoyousSpring, Id.InfiniteImpermanence,
            Id.AshBlossomJoyousSpring, Id.AshBlossomJoyousSpring);
        ClientCard rat = LeaveHand(Id.Ratpier, CardLocation.Overlay);
        if (scenario == "exhausted")
        {
            LeaveHand(Id.Ratpier, CardLocation.Grave);
            LeaveHand(Id.Ratpier, CardLocation.Grave);
        }
        if (scenario == "full")
            for (int i = 1; i < 5; i++) Body(i <= 2 ? Id.Nervall : Id.Kitt, i);
        ClientCard drident = bot.ExtraDeck.Single(c => c.Id == Id.Drident);
        ClientCard bull = bot.ExtraDeck.Single(c => c.Id == Id.Broadbull);
        if (!onlyRat)
        {
            // A disabled Drident could not use its inherited ignition before the rank change.
            bot.ExtraDeck.Remove(drident);
            duel.AddCard(CardLocation.MonsterZone, drident, 0, 0, (int)CardPosition.FaceUpAttack, drident.Id);
            drident.RawOverlays.Add(Id.Ratpier);
            typeof(ClientCard).GetProperty("Disabled").SetValue(drident, 1, null);
            MainPhase rank = Menu();
            OfferExtra(rank, bull);
            if (scenario != "exhausted" && scenario != "full") OfferEffect(rank, drident, Id.Ratpier * 16 + 1);
            Check(ai.OnSelectIdleCmd(rank).Action == Action.SpSummon
                && ai.OnSelectCard(new[] { drident }, 1, 1, HintMsg.XyzMaterial, false).Single() == drident,
                "Carry the unused Ratpier through the disabled Drident, " + scenario);
            drident.RawOverlays.Clear();
            drident.Location = CardLocation.Overlay;
            ai.OnMove(drident, 0, (int)CardLocation.MonsterZone, 0, (int)CardLocation.Overlay);
            bull.RawOverlays.Add(Id.Drident);
        }
        bot.ExtraDeck.Remove(bull);
        duel.AddCard(CardLocation.MonsterZone, bull, 0, 0, (int)CardPosition.FaceUpAttack, bull.Id);
        bull.RawOverlays.Add(Id.Ratpier);
        ai.OnMove(bull, 0, (int)CardLocation.Extra, 0, (int)CardLocation.MonsterZone);
        // GameBehavior retires the material selector when MSG_SPSUMMONING arrives.
        ai.CleanSelectMaterials();
        duel.LastSummonPlayer = 0;
        duel.SummoningCards.Add(bull);
        ai.OnSpSummoning();
        duel.LastSummonedCards.Add(bull);
        ai.OnSpSummoned();
        duel.SummoningCards.Clear();
        if (scenario == "disabled") typeof(ClientCard).GetProperty("Disabled").SetValue(bull, 1, null);
        if (scenario == "summon only")
        {
            ClientCard droll = Make(94145021, CardLocation.Grave);
            droll.Controller = 1;
            duel.Fields[1].Graveyard.Add(droll);
            ResolveSetup(droll, 0);
        }
        int inherited = Id.Ratpier * 16 + 1, native = Id.Broadbull * 16 + 1;
        bool nativeOnly = scenario == "exhausted" || scenario == "full";
        bool nativeLast = scenario == "drawn" || scenario == "reversed single";
        MainPhase menu = Menu();
        if (nativeLast) OfferEffect(menu, bull, inherited);
        if (scenario != "summon only") OfferEffect(menu, bull, native);
        if (!nativeOnly && !nativeLast) OfferEffect(menu, bull, inherited);
        MainPhaseAction move = ai.OnSelectIdleCmd(menu);
        if (scenario == "disabled")
        {
            Check(move.Action == Action.ToEndPhase && !ai.HaveSelectedCards(), "Both effects wait on a disabled Broadbull");
            return;
        }
        int wanted = nativeOnly || onlyRat && scenario != "summon only" ? native : inherited;
        Check(move.Action == Action.Activate && menu.ActivableDescs[move.Index] == wanted,
            "Choose " + (wanted == native ? "Broadbull search" : "inherited Ratpier") + " on Broadbull, " + scenario);
        if (nativeOnly || onlyRat) return;
        if (!early) BeginLink(bull, inherited);
        var costs = early ? new[] { drident, rat } : new[] { rat, drident };
        var paid = ai.OnSelectCard(costs, 1, 1, HintMsg.RemoveXyz, false).Single();
        Check(costs.Contains(paid) && bull.RawOverlays.Remove(paid.Id) && bull.OverlayCount == 1,
            "Spend exactly one offered material for Ratpier, " + scenario);
        duel.AddCard(CardLocation.Grave, paid, 0, bot.Graveyard.Count, paid.Position, paid.Id);
        if (scenario == "Ash") NegateWithAsh(bull, inherited);
        else
        {
            if (early) BeginLink(bull, inherited);
            duel.SolvingChainIndex = 1;
            var targets = drawn ? bot.Hand.Where(c => c.Id == Id.Ratpier).ToArray()
                : new[] { DeckCard(Id.Ratpier), DeckCard(Id.Ratpier) };
            ClientCard summoned = ai.OnSelectCard(targets, 1, 1, HintMsg.SpSummon, false).Single();
            Check(targets.Contains(summoned), "Summon an offered Ratpier from the " + (drawn ? "hand" : "Deck"));
            if (drawn) bot.Hand.Remove(summoned);
            duel.AddCard(CardLocation.MonsterZone, summoned, 0, 1, (int)CardPosition.FaceUpAttack, summoned.Id);
            ai.OnChainSolved(1);
            FinishChain();
        }
        menu = Menu();
        OfferEffect(menu, bull, native);
        ClientCard last = paid == rat ? drident : rat;
        Check(ai.OnSelectIdleCmd(menu).Action == Action.Activate && bull.Overlays.Single() == last.Id
            && ai.OnSelectCard(new[] { last }, 1, 1, HintMsg.RemoveXyz, false).Single() == last,
            "Retain the native search with the other material, " + scenario);
        bull.RawOverlays.Clear();
        duel.AddCard(CardLocation.Grave, last, 0, bot.Graveyard.Count, last.Position, last.Id);
        BeginLink(bull, native);
        duel.SolvingChainIndex = 1;
        ClientCard fraktall = DeckCard(Id.Fraktall);
        var choices = drawn ? new[] { fraktall } : new[] { DeckCard(Id.Ratpier), fraktall };
        Check(ai.OnSelectCard(choices, 1, 1, HintMsg.AddToHand, false).Single() == fraktall
            && !ai.HaveSelectedCards(), "Search Fraktall after the independent Ratpier effect, " + scenario);
    }

    private static MainPhase OpeningMenu(bool trapsFirst)
    {
        MainPhase menu = Menu();
        if (bot.HasInHand(Id.Ratpier)) Normal(menu, Id.Ratpier);
        foreach (ClientCard card in bot.Hand.OrderBy(c => c.Id == Id.InfiniteImpermanence ? (trapsFirst ? -1 : 1) : 0))
            if (card.IsCode(Id.Golgonda, Id.Booty, Id.InfiniteImpermanence)) OfferEffect(menu, card, 0);
        return menu;
    }

    private static void ProtectOpening(string scenario)
    {
        const int chixiao = 69248256, chengying = 96633955, dragite = 9464441, moYe = 20001443, taia = 56495147;
        bool rat = scenario == "Ratpier" || scenario == "reset";
        bool reverse = rat || scenario == "Spirit";
        bool use = scenario == "Golgonda" || scenario == "Spirit" || scenario == "Dragite" || rat;
        if (scenario == "Golgonda")
            Start(2, Id.Golgonda, Id.Booty, Id.Hammer, Id.Hammer, Id.Captain, Id.InfiniteImpermanence);
        else if (scenario == "no starter")
            Start(2, Id.AshBlossomJoyousSpring, Id.AshBlossomJoyousSpring, Id.AshBlossomJoyousSpring,
                Id.Hammer, Id.Hammer, Id.InfiniteImpermanence);
        else if (rat)
            Start(2, Id.Ratpier, Id.AshBlossomJoyousSpring, Id.InfiniteImpermanence, Id.AshBlossomJoyousSpring,
                Id.AshBlossomJoyousSpring, Id.InfiniteImpermanence);
        else Start(2, Id.Golgonda, Id.Booty, Id.InfiniteImpermanence, Id.AshBlossomJoyousSpring,
            Id.AshBlossomJoyousSpring, Id.InfiniteImpermanence);

        int targetId = scenario == "Spirit" ? Id.SpiritDragon
            : scenario == "Dragite" || scenario == "no WATER" ? dragite : chixiao;
        ClientCard target = Opponent(targetId, reverse ? 1 : 0);
        ClientCard other = Opponent(chengying, reverse ? 0 : 1);
        ClientField enemy = duel.Fields[1];
        if (scenario == "unknown hand") enemy.Hand.Add(new ClientCard(0, CardLocation.Hand, 0, 0) { Controller = 1 });
        else
        {
            foreach (int id in scenario == "no WATER" ? new[] { taia } : new[] { taia, moYe })
            {
                ClientCard fuel = Make(id, CardLocation.Grave);
                UpdateStats(fuel);
                fuel.Controller = 1;
                enemy.Graveyard.Add(fuel);
            }
        }
        if (scenario == "Necrovalley")
            duel.AddCard(CardLocation.SpellZone, Id.Necrovalley, 1, 5, (int)CardPosition.FaceUpAttack);
        if (scenario == "disabled") typeof(ClientCard).GetProperty("Disabled").SetValue(target, 1, null);
        if (scenario == "shared search" || scenario == "reset") ResolveSetup(target, 0);
        if (scenario == "spent negate")
        {
            ClientCard cost = enemy.Graveyard.First();
            enemy.Graveyard.Remove(cost);
            duel.AddCard(CardLocation.Removed, cost, 1, 0, cost.Position, cost.Id);
            BeginLink(target, chixiao * 16 + 1);
            duel.CurrentChainInfo.Last().Targets.Add(other);
            duel.SolvingChainIndex = 1;
            duel.NegatedChainIndexList.Add(1);
            ai.OnChainSolved(1);
            FinishChain();
        }
        if (scenario == "reset")
        {
            duel.Turn = 4;
            ai.OnNewTurn();
            ai.OnNewPhase();
        }
        MainPhase menu = OpeningMenu(reverse);
        MainPhaseAction move = ai.OnSelectIdleCmd(menu);
        bool trap = move.Action == Action.Activate && menu.ActivableCards[move.Index].Id == Id.InfiniteImpermanence;
        Check(trap == use && (use || !ai.HaveSelectedCards()),
            (use ? "Spend" : "Keep") + " hand Impermanence before committing to the board, " + scenario);
        if (!use) return;

        ClientCard imperm = menu.ActivableCards[move.Index];
        duel.RemoveCard(CardLocation.Hand, imperm, 0, imperm.Sequence);
        duel.AddCard(CardLocation.SpellZone, imperm, 0, 2, (int)CardPosition.FaceUpAttack, imperm.Id);
        ai.OnMove(imperm, 0, (int)CardLocation.Hand, 0, (int)CardLocation.SpellZone);
        var offers = reverse ? new[] { target, other } : new[] { other, target };
        Check(ai.OnSelectCard(offers, 1, 1, HintMsg.Disable, false).Single() == target && !ai.HaveSelectedCards(),
            "Target the live interruption exactly once over Chengying, " + scenario);
        BeginLink(imperm);
        duel.CurrentChainInfo.Last().Targets.Add(target);
        if (targetId == dragite)
        {
            BeginLink(target, dragite * 16 + 1);
            duel.SolvingChainIndex = 2;
            duel.NegatedChainIndexList.Add(1);
            ai.OnChainSolved(2);
        }
        else typeof(ClientCard).GetProperty("Disabled").SetValue(target, 1, null);
        duel.SolvingChainIndex = 1;
        ai.OnChainSolved(1);
        FinishChain();
        duel.RemoveCard(CardLocation.SpellZone, imperm, 0, imperm.Sequence);
        duel.AddCard(CardLocation.Grave, imperm, 0, bot.Graveyard.Count, imperm.Position, imperm.Id);
        ai.OnMove(imperm, 0, (int)CardLocation.SpellZone, 0, (int)CardLocation.Grave);
        menu = OpeningMenu(!reverse);
        move = ai.OnSelectIdleCmd(menu);
        Check(rat ? move.Action == Action.Summon && menu.SummonableCards[move.Index].Id == Id.Ratpier
            : move.Action == Action.Activate && menu.ActivableCards[move.Index].Id == Id.Golgonda,
            "Continue the actual starter without spending a second trap, " + scenario);
    }

    private static void QixingWindow(string scenario, int expected)
    {
        bool rat = scenario == "no lasting spell" || scenario == "lethal burn" || scenario == "spent spell";
        Start(2, rat ? Id.Ratpier : Id.Golgonda, rat ? Id.AshBlossomJoyousSpring : Id.Booty,
            Id.Hammer, Id.Hammer, Id.Captain, Id.InfiniteImpermanence);
        ClientCard qixing = Opponent(47710198, rat ? 0 : 1);
        ClientCard chixiao = Opponent(69248256, rat ? 1 : 0);
        if (scenario != "both spent" && scenario != "spell only" && scenario != "no lasting spell")
        {
            ClientCard moYe = Make(20001443, CardLocation.Grave);
            moYe.Controller = 1;
            UpdateStats(moYe);
            duel.Fields[1].Graveyard.Add(moYe);
        }
        if (scenario == "Lancea")
        {
            ClientCard lancea = Make(34267821, CardLocation.Grave);
            lancea.Controller = 1;
            duel.Fields[1].Graveyard.Add(lancea);
            ResolveSetup(lancea, 1);
        }
        if (scenario == "disabled") typeof(ClientCard).GetProperty("Disabled").SetValue(qixing, 1, null);
        if (scenario == "draw") ResolveSetup(qixing, 0);
        if (scenario == "spent summon" || scenario == "both spent" || scenario == "spell only"
            || scenario == "no lasting spell" || scenario == "new turn") ResolveSetup(qixing, 1);
        if (scenario == "spent spell" || scenario == "both spent") ResolveSetup(qixing, 2);
        if (scenario == "lethal burn" || scenario == "spent spell") bot.LifePoints = 1200;
        if (scenario == "survive burn") bot.LifePoints = 1201;
        if (scenario == "new turn")
        {
            duel.Turn = 4;
            ai.OnNewTurn();
            ai.OnNewPhase();
        }
        MainPhase menu = OpeningMenu(rat);
        MainPhaseAction move = ai.OnSelectIdleCmd(menu);
        bool trap = move.Action == Action.Activate && menu.ActivableCards[move.Index].Id == Id.InfiniteImpermanence;
        if (expected == 0)
        {
            Check(!trap && !ai.HaveSelectedCards(), "Hold Impermanence against Qixing, " + scenario);
            return;
        }
        var offers = rat ? new[] { qixing, chixiao } : new[] { chixiao, qixing };
        Check(trap && ai.OnSelectCard(offers, 1, 1, HintMsg.Disable, false).Single().Id == expected
            && !ai.HaveSelectedCards(), "Target " + NamedCard.Get(expected).Name + " before opening, " + scenario);
    }

    private static void QixingPriority()
    {
        const int qixing = 47710198, chixiao = 69248256;
        QixingWindow("disabled", chixiao);
        QixingWindow("spent summon", chixiao);
        QixingWindow("Lancea", 0);
        QixingWindow("both spent", 0);
        QixingWindow("no lasting spell", 0);
        QixingWindow("fresh", qixing);
        QixingWindow("draw", qixing);
        QixingWindow("spell only", qixing);
        QixingWindow("lethal burn", 0);
        QixingWindow("survive burn", qixing);
        QixingWindow("spent spell", qixing);
        QixingWindow("new turn", qixing);
    }

    private static void InterruptFraktall(bool ash, ClientCard fraktall = null)
    {
        if (fraktall == null)
        {
            fraktall = DeckCard(Id.Fraktall);
            duel.AddCard(CardLocation.Hand, fraktall, 0, bot.Hand.Count, fraktall.Position, fraktall.Id);
        }
        BeginLink(fraktall, Id.Fraktall * 16);
        LeaveHand(fraktall.Id, CardLocation.Grave);
        ClientCard response = ash ? Make(Id.AshBlossomJoyousSpring, CardLocation.Grave) : Make(24224830, CardLocation.SpellZone);
        duel.AddCard(response.Location, response, 1, 0, response.Position, response.Id);
        BeginLink(response);
        duel.SolvingChainIndex = 2;
        if (!ash)
        {
            duel.CurrentChainInfo.Last().Targets.Add(fraktall);
            duel.RemoveCard(CardLocation.Grave, fraktall, 0, fraktall.Sequence);
            duel.AddCard(CardLocation.Removed, fraktall, 0, 0, fraktall.Position, fraktall.Id);
            ai.OnMove(fraktall, 0, (int)CardLocation.Grave, 0, (int)CardLocation.Removed);
            duel.RemoveCard(CardLocation.SpellZone, response, 1, 0);
            duel.AddCard(CardLocation.Grave, response, 1, 0, response.Position, response.Id);
        }
        duel.NegatedChainIndexList.Add(1);
        ai.OnChainSolved(2);
        duel.SolvingChainIndex = 1;
        ai.OnChainSolved(1);
        FinishChain();
    }

    private static void RatpierBackup(string scenario)
    {
        // Turn two, after the last Ratpier and both spent Zoodiac Xyz.
        int starter = scenario == "direct" ? Id.Golgonda : scenario == "Watch" ? Id.Watch : Id.Booty;
        Start(2, Id.Ratpier, starter, Id.Hammer, scenario == "live Kitt" ? Id.Kitt : Id.Hammer,
            scenario == "no discard" ? Id.AshBlossomJoyousSpring : Id.Captain, Id.InfiniteImpermanence);
        LeaveHand(Id.InfiniteImpermanence, CardLocation.Grave);
        LeaveHand(Id.Ratpier, CardLocation.Grave);
        ExtraGrave(Id.Drident);
        duel.LastSummonPlayer = 0;
        ai.OnSummoning();
        ClientCard bull = Body(Id.Broadbull, 0), tiger = Body(Id.Tigermortar, 1);
        foreach (ClientCard host in new[] { bull, tiger })
        {
            bot.ExtraDeck.Remove(bot.ExtraDeck.Single(c => c.Id == host.Id));
            duel.LastSummonedCards.Add(host);
            ai.OnSpSummoned();
            duel.LastSummonedCards.Clear();
        }
        ClientCard rat = Body(Id.Ratpier, 4);
        Opponent(69248256, 0); // Chixiao
        Opponent(84815190, 1); // Baronne
        if (scenario == "loaded") tiger.RawOverlays.Add(Id.Ratpier);
        if (scenario == "no Champion") ExtraGrave(Id.Champion);
        if (scenario != "unspent") InterruptFraktall(scenario == "Ash");
        if (scenario == "Maxx C")
        {
            ClientCard tax = Make(23434538, CardLocation.Grave);
            tax.Controller = 1;
            duel.Fields[1].Graveyard.Add(tax);
            ResolveSetup(tax, 0);
        }
        MainPhase menu = Menu();
        int[] extra = { Id.Zexal, Id.Twins, Id.Ferrijit };
        if (scenario == "Ash") Array.Reverse(extra);
        foreach (int id in extra) OfferExtra(menu, bot.ExtraDeck.Single(c => c.Id == id));
        foreach (ClientCard card in bot.Hand.Where(c => c.IsSpell()))
        {
            card.ActionIndex[(int)Action.SetSpell] = menu.SpellSetableCards.Count;
            menu.SpellSetableCards.Add(card);
        }
        if (scenario != "not offered") OfferHandEffect(menu, starter);
        MainPhaseAction move = ai.OnSelectIdleCmd(menu);
        bool recover = scenario == "Called By" || scenario == "Ash" || scenario == "direct" || scenario == "Watch";
        Check(move.Action == Action.SpSummon && extra[move.Index] == (recover ? Id.Zexal : Id.Ferrijit),
            "Choose " + (recover ? "Zexal" : "Ferrijit") + " on the Ratpier board, " + scenario);
        if (!recover) return;
        var pair = ai.OnSelectCard(new[] { tiger, bull }, 2, 2, HintMsg.XyzMaterial, false);
        Check(pair.Contains(bull) && pair.Contains(tiger) && bot.MonsterZone[4] == rat,
            "Retain the third Ratpier and use both spent Rank 4 monsters");
        ai.CleanSelectMaterials();
        bot.MonsterZone[0] = bot.MonsterZone[1] = null;
        bot.ExtraDeck.Remove(bot.ExtraDeck.Single(c => c.Id == Id.Zexal));
        ClientCard zexal = Body(Id.Zexal, 0);
        zexal.RawOverlays.AddRange(new[] { Id.Broadbull, Id.Tigermortar });
        duel.LastSummonedCards.Add(zexal);
        ai.OnSpSummoned();
        duel.LastSummonedCards.Clear();
        FieldAfterFraktall(starter, scenario, zexal);
    }

    private static void FieldAfterFraktall(int starter, string scenario, ClientCard zexal)
    {
        MainPhase menu = Menu();
        OfferHandEffect(menu, starter);
        Check(ai.OnSelectIdleCmd(menu).Action == Action.Activate, "Resume the field line after Fraktall, " + scenario);
        ClientCard field;
        if (starter == Id.Booty)
        {
            ClientCard booty = LeaveHand(Id.Booty, CardLocation.SpellZone);
            BeginLink(booty);
            duel.SolvingChainIndex = 1;
            ai.OnChainSolved(1);
            FinishChain();
            menu = Menu();
            OfferEffect(menu, booty, Id.Booty * 16 + 1);
            Check(ai.OnSelectIdleCmd(menu).Action == Action.Activate, "Spend Booty to place Golgonda");
            BeginLink(booty, Id.Booty * 16 + 1);
            duel.RemoveCard(CardLocation.SpellZone, booty, 0, 0);
            duel.AddCard(CardLocation.Grave, booty, 0, bot.Graveyard.Count, booty.Position, booty.Id);
            duel.SolvingChainIndex = 1;
            field = ai.OnSelectCard(new[] { DeckCard(Id.Golgonda) }, 1, 1, HintMsg.ToField, false).Single();
            duel.AddCard(CardLocation.SpellZone, field, 0, 5, (int)CardPosition.FaceUpAttack, field.Id);
            ai.OnChainSolved(1);
            FinishChain();
        }
        else
        {
            if (starter == Id.Watch)
            {
                BeginLink(LeaveHand(Id.Watch, CardLocation.SpellZone));
                duel.SolvingChainIndex = 1;
                field = ai.OnSelectCard(new[] { DeckCard(Id.Golgonda) }, 1, 1, HintMsg.AddToHand, false).Single();
                duel.AddCard(CardLocation.Hand, field, 0, bot.Hand.Count, field.Position, field.Id);
                ai.OnChainSolved(1);
                FinishChain();
                menu = Menu();
                OfferHandEffect(menu, Id.Golgonda);
                Check(ai.OnSelectIdleCmd(menu).Action == Action.Activate, "Activate the field searched by Watch");
            }
            field = LeaveHand(Id.Golgonda, CardLocation.SpellZone, 5);
            BeginLink(field);
            duel.SolvingChainIndex = 1;
            ai.OnChainSolved(1);
            FinishChain();
        }
        menu = Menu();
        OfferEffect(menu, field, Id.Golgonda * 16);
        Check(ai.OnSelectIdleCmd(menu).Action == Action.Activate, "Take the available Golgonda summon, " + scenario);
        BeginLink(field, Id.Golgonda * 16);
        ClientCard captain = bot.Hand.Single(c => c.Id == Id.Captain);
        Check(ai.OnSelectCard(new[] { captain }, 1, 1, HintMsg.Discard, false).Single() == captain,
            "Use the reserved Captain as the only Springans discard");
        LeaveHand(Id.Captain, CardLocation.Grave);
        duel.SolvingChainIndex = 1;
        var offers = bot.ExtraDeck.Where(c => c.IsCode(Id.GungHo, Id.Merrymaker)).Reverse().ToArray();
        Check(ai.OnSelectCard(offers, 1, 1, HintMsg.SpSummon, false).Single().Id == Id.Merrymaker
            && (zexal == null || bot.MonsterZone[0] == zexal && zexal.OverlayCount == 2),
            zexal == null ? "Reach Merrymaker after the paid interruption" : "Reach Merrymaker with Zexal still armed");
    }

    private static MainPhaseAction WithoutPlanner(MainPhase menu)
    {
        var gate = (SemaphoreSlim)ai.Executor.GetType().GetField("SearchSlots",
            BindingFlags.NonPublic | BindingFlags.Static).GetValue(null);
        int held = 0;
        try
        {
            while (gate.Wait(0)) held++;
            return ai.OnSelectIdleCmd(menu);
        }
        finally
        {
            if (held > 0) gate.Release(held);
        }
    }

    private static MainPhase FraktallOpeningMenu(bool reverse, bool trapOffered = true)
    {
        MainPhase menu = Menu();
        foreach (ClientCard card in bot.Hand.Where(c => c.IsCode(Id.Fraktall, Id.Rockey, Id.Brothers)))
        {
            Normal(menu, card.Id);
            card.ActionIndex[(int)Action.SetMonster] = menu.MonsterSetableCards.Count;
            menu.MonsterSetableCards.Add(card);
        }
        foreach (ClientCard card in bot.Hand.Where(c => c.IsSpell() || c.IsTrap()))
        {
            card.ActionIndex[(int)Action.SetSpell] = menu.SpellSetableCards.Count;
            menu.SpellSetableCards.Add(card);
        }
        foreach (ClientCard card in reverse ? bot.Hand.Reverse() : bot.Hand)
        {
            if (card.IsCode(Id.Fraktall)) OfferEffect(menu, card, Id.Fraktall * 16);
            if (card.IsCode(Id.Golgonda, Id.Booty, Id.Watch, Id.Barrage)
                || trapOffered && card.IsCode(Id.InfiniteImpermanence)) OfferEffect(menu, card, 0);
        }
        return menu;
    }

    private static void SifrOpening(string scenario)
    {
        // Blue-Eyes turn two. Fraktall pays from hand before Sifr can respond.
        bool barrage = scenario == "Barrage" || scenario == "no field";
        int body = scenario == "Watch" ? Id.Rockey : scenario == "Barrage" ? Id.Brothers : Id.Captain;
        Start(2, Id.Golgonda, Id.Booty, Id.Fraktall, barrage ? Id.Barrage : Id.Watch, body,
            scenario == "no trap" ? Id.Hammer : Id.InfiniteImpermanence);
        ClientCard sifr = Opponent(scenario == "absent" ? 89631139 : Id.Sifr, 0, true);
        ClientCard ultimate = Opponent(89604813, 1, true);
        ClientCard magia = Opponent(Id.Magia, 2);
        ClientCard tyrant = Opponent(Id.Tyrant, 3);
        ClientCard white = Opponent(Id.BlueEyes, 4, true);
        duel.AddCard(CardLocation.SpellZone, 0, 1, 0, (int)CardPosition.FaceDownDefence);
        if (scenario == "disabled") typeof(ClientCard).GetProperty("Disabled").SetValue(sifr, 1, null);
        if (scenario == "spent" || scenario == "reset") ResolveSetup(sifr, 0);
        if (scenario == "other copy") ResolveSetup(Opponent(Id.Sifr, 5), 0);
        if (scenario == "reset")
        {
            duel.Turn = 4;
            ai.OnNewTurn();
            ai.OnNewPhase();
        }
        if (scenario == "no Fraktall") LeaveHand(Id.Fraktall, CardLocation.Grave);
        if (scenario == "no field" || scenario == "no discard") LeaveHand(Id.Booty, CardLocation.Grave);
        if (scenario == "no field") LeaveHand(Id.Golgonda, CardLocation.Removed);
        if (scenario == "no discard")
        {
            LeaveHand(Id.Watch, CardLocation.Grave);
            LeaveHand(body, CardLocation.Removed);
        }
        bool protect = scenario == "Watch" || scenario == "Barrage" || scenario == "reversed"
            || scenario == "admitted" || scenario == "reset" || scenario == "other copy";
        MainPhase menu = FraktallOpeningMenu(scenario == "reversed", scenario != "unoffered");
        MainPhaseAction move = scenario == "admitted" ? ai.OnSelectIdleCmd(menu) : WithoutPlanner(menu);
        int spell = barrage ? Id.Barrage : Id.Golgonda;
        Check(move.Action == Action.Activate && menu.ActivableCards[move.Index].Id == (protect ? Id.Fraktall : spell)
            && !ai.HaveSelectedCards(), (protect ? "Keep Impermanence live against Sifr" : "Keep the usual spell order")
                + ", " + scenario);
        if (scenario != "Watch" && scenario != "Barrage" && scenario != "reversed") return;
        ClientCard fraktall = menu.ActivableCards[move.Index];
        BeginLink(fraktall, Id.Fraktall * 16);
        LeaveHand(Id.Fraktall, CardLocation.Grave);
        BeginLink(sifr, Id.Sifr * 16);
        ClientCard trap = bot.Hand.Single(c => c.Id == Id.InfiniteImpermanence);
        Check(bot.IsFieldEmpty() && ai.OnSelectChain(new[] { trap }, new[] { 0 }, new[] { false }) == 0,
            "Chain hand Impermanence after paying Fraktall, " + scenario);
        LeaveHand(trap.Id, CardLocation.SpellZone);
        var offers = new[] { white, magia, tyrant, sifr, ultimate };
        if (scenario == "reversed") Array.Reverse(offers);
        Check(ai.OnSelectCard(offers, 1, 1, HintMsg.Disable, false).Single() == sifr && !ai.HaveSelectedCards(),
            "Target Sifr exactly once, " + scenario);
        BeginLink(trap);
        duel.CurrentChainInfo.Last().Targets.Add(sifr);
        BeginLink(ultimate, ultimate.Id * 16 + 1);
        duel.SolvingChainIndex = 4;
        duel.NegatedChainIndexList.Add(3);
        ai.OnChainSolved(4);
        duel.SolvingChainIndex = 2;
        duel.NegatedChainIndexList.Add(1);
        ai.OnChainSolved(2);
        duel.SolvingChainIndex = 1;
        ai.OnChainSolved(1);
        duel.RemoveCard(CardLocation.SpellZone, trap, 0, 0);
        duel.AddCard(CardLocation.Grave, trap, 0, bot.Graveyard.Count, trap.Position, trap.Id);
        FinishChain();
        menu = FraktallOpeningMenu(false);
        move = ai.OnSelectIdleCmd(menu);
        Check(move.Action == Action.Activate && menu.ActivableCards[move.Index].Id == spell
            && bot.Graveyard.Contains(fraktall) && bot.Graveyard.Contains(trap) && !ai.HaveSelectedCards(),
            "Use " + NamedCard.Get(spell).Name + " after Ultimate stops Impermanence and Sifr stops Fraktall");
    }

    private static void ProtectGolgonda(string scenario)
    {
        // The hand and simultaneous offers come from the second-turn Swordsoul opening.
        int starter = scenario == "direct" ? Id.Golgonda : Id.Booty;
        bool reverse = scenario == "Ash";
        Start(2, Id.Fraktall, starter, Id.Hammer, Id.Hammer, Id.Captain, Id.InfiniteImpermanence);
        bot.LifePoints = 6800;
        ClientCard chixiao = Opponent(Id.Chixiao, 0);
        ClientCard chengying = Opponent(scenario == "absent" ? 84815190 : 96633955, 1);
        foreach (int id in new[] { 20001443, 56495147, 93490856 })
        {
            ClientCard fuel = Make(id, CardLocation.Grave);
            UpdateStats(fuel);
            fuel.Controller = 1;
            duel.Fields[1].Graveyard.Add(fuel);
        }
        if (!reverse) duel.AddCard(CardLocation.SpellZone, 0, 1, 0, (int)CardPosition.FaceDownDefence);
        MainPhase menu = FraktallOpeningMenu(reverse);
        MainPhaseAction move = ai.OnSelectIdleCmd(menu);
        ClientCard imperm = LeaveHand(Id.InfiniteImpermanence, CardLocation.SpellZone);
        Check(move.Action == Action.Activate && menu.ActivableCards[move.Index].Id == Id.InfiniteImpermanence
            && ai.OnSelectCard(new[] { chengying, chixiao }, 1, 1, HintMsg.Disable, false).Single() == chixiao,
            "Keep the hand Impermanence window ahead of Fraktall, " + scenario);
        ResolveSetup(imperm, 0);
        duel.RemoveCard(CardLocation.SpellZone, imperm, 0, 0);
        duel.AddCard(CardLocation.Grave, imperm, 0, bot.Graveyard.Count, imperm.Position, imperm.Id);
        typeof(ClientCard).GetProperty("Disabled").SetValue(chixiao, 1, null);
        if (scenario == "disabled") typeof(ClientCard).GetProperty("Disabled").SetValue(chengying, 1, null);
        if (scenario == "spent" || scenario == "reset")
        {
            ClientCard hammer = LeaveHand(Id.Hammer, CardLocation.SpellZone);
            hammer.Position = (int)CardPosition.FaceDownDefence;
            ResolveSetup(chengying, 0);
            duel.RemoveCard(CardLocation.SpellZone, hammer, 0, 0);
            duel.AddCard(CardLocation.Removed, hammer, 0, 0, hammer.Position, hammer.Id);
            duel.RemoveCard(CardLocation.Grave, imperm, 0, 0);
            duel.AddCard(CardLocation.Removed, imperm, 0, 1, imperm.Position, imperm.Id);
        }
        if (scenario == "reset")
        {
            duel.Turn = 4;
            ai.OnNewTurn();
            ai.OnNewPhase();
        }
        if (scenario == "Lancea") ResolveSetup(new ClientCard(34267821, CardLocation.Grave, 0, 1) { Controller = 1 }, 1);
        if (scenario == "no discard") LeaveHand(Id.Captain, CardLocation.Removed);
        if (scenario == "no Merry")
        {
            ExtraGrave(Id.Merrymaker);
            ExtraGrave(Id.Merrymaker);
        }
        menu = FraktallOpeningMenu(reverse);
        move = scenario == "admitted" ? ai.OnSelectIdleCmd(menu) : WithoutPlanner(menu);
        bool protect = scenario == "Called By" || reverse || scenario == "direct" || scenario == "reset" || scenario == "admitted";
        Check(move.Action == Action.Activate && menu.ActivableCards[move.Index].Id == (protect ? Id.Fraktall : starter)
            && !ai.HaveSelectedCards(), (protect ? "Pay Fraktall before exposing Golgonda" : "Keep the usual field fallback")
                + ", " + scenario);
        if (!protect || scenario == "reset" || scenario == "admitted") return;
        ClientCard fraktall = menu.ActivableCards[move.Index];
        InterruptFraktall(reverse, fraktall);
        Check(fraktall.Location == (reverse ? CardLocation.Grave : CardLocation.Removed)
            && bot.IsFieldEmpty() && bot.HasInHand(starter) && bot.HasInHand(Id.Captain),
            "No field card for Chengying after the paid interruption, " + scenario);
        FieldAfterFraktall(starter, scenario, null);
    }

    private static void FraktallLine(bool interrupted)
    {
        Start(1, Id.Fraktall, Id.AshBlossomJoyousSpring, Id.InfiniteImpermanence, Id.AshBlossomJoyousSpring,
            interrupted ? Id.Tenki : Id.AshBlossomJoyousSpring);
        if (interrupted)
        {
            MainPhase first = Menu();
            Normal(first, Id.Fraktall);
            OfferHandEffect(first, Id.Fraktall, Id.Fraktall * 16);
            OfferHandEffect(first, Id.Tenki);
            MainPhaseAction opening = ai.OnSelectIdleCmd(first);
            Check(opening.Action == Action.Activate && opening.Index == 1, "Try Tenki before paying Fraktall");
            NegateWithAsh(LeaveHand(Id.Tenki, CardLocation.SpellZone), 0);
        }
        MainPhase menu = Menu();
        Normal(menu, Id.Fraktall);
        OfferHandEffect(menu, Id.Fraktall, Id.Fraktall * 16);
        Check(ai.OnSelectIdleCmd(menu).Action == Action.Activate && !ai.HaveSelectedCards(),
            interrupted ? "Replan through Fraktall after Tenki loses its search" : "Start the Fraktall line from hand");
        ClientCard fraktall = LeaveHand(Id.Fraktall, CardLocation.Grave);
        BeginLink(fraktall, Id.Fraktall * 16);
        duel.SolvingChainIndex = 1;
        ClientCard kitt = DeckCard(Id.Kitt);
        var pick = ai.OnSelectCard(new[] { DeckCard(Id.Nervall), kitt }, 1, 1, HintMsg.ToGrave, false);
        Check(pick.Single() == kitt, "Send Kitt before Nervall");
    }

    private static void KerassOpening()
    {
        Start(1, Id.Tally, Id.Nervall, Id.AshBlossomJoyousSpring, Id.Kerass, Id.Tally);
        MainPhase menu = Menu();
        Normal(menu, Id.Nervall, Id.AshBlossomJoyousSpring, Id.Kerass);
        foreach (ClientCard card in bot.Hand.Where(c => c.Id == Id.Tally))
        {
            card.ActionIndex[(int)Action.SetSpell] = menu.SpellSetableCards.Count;
            menu.SpellSetableCards.Add(card);
            OfferEffect(menu, card, Id.Tally * 16);
        }
        OfferHandEffect(menu, Id.Kerass, Id.Kerass * 16);
        MainPhaseAction action = ai.OnSelectIdleCmd(menu);
        Check(action.Action == Action.Activate && action.Index == 2, "Use Kerass before setting both copies of Tally");
        ClientCard nervall = bot.Hand.First(c => c.Id == Id.Nervall);
        BeginLink(bot.Hand.First(c => c.Id == Id.Kerass), Id.Kerass * 16);
        Check(ai.OnSelectCard(new[] { nervall }, 1, 1, HintMsg.Discard, false).Single() == nervall,
            "Pay Kerass with the offered Nervall");
        LeaveHand(Id.Nervall, CardLocation.Grave);
        duel.SolvingChainIndex = 1;
        LeaveHand(Id.Kerass, CardLocation.MonsterZone);
        ai.OnChainSolved(1);
        FinishChain();
        Check(ai.OnSelectEffectYn(nervall, -1), "Use the discarded Nervall trigger");
        BeginLink(nervall);
        duel.SolvingChainIndex = 1;
        ClientCard fraktall = DeckCard(Id.Fraktall);
        var search = ai.OnSelectCard(new[] { DeckCard(Id.Kitt), fraktall, DeckCard(Id.SpringKitt) },
            1, 1, HintMsg.AddToHand, false);
        Check(search.Single() == fraktall, "Search Fraktall to extend the empty-grave opener");
    }

    private static void KittSet()
    {
        Start(1, Id.Nervall, Id.Kitt, Id.Nervall, Id.Watch, Id.Hammer);
        // Watch already searched the field. There is still no Springans discard.
        LeaveHand(Id.Watch, CardLocation.Grave);
        ClientCard field = DeckCard(Id.Golgonda);
        duel.AddCard(CardLocation.SpellZone, field, 0, 5, (int)CardPosition.FaceUpAttack, field.RawId);
        ai.OnMove(field, 0, (int)CardLocation.Deck, 0, (int)CardLocation.SpellZone);
        LeaveHand(Id.Hammer, CardLocation.SpellZone).Position = (int)CardPosition.FaceDownDefence;
        MainPhase menu = Menu();
        Normal(menu, Id.Nervall, Id.Kitt, Id.Nervall);
        foreach (ClientCard card in bot.Hand)
        {
            card.ActionIndex[(int)Action.SetMonster] = menu.MonsterSetableCards.Count;
            menu.MonsterSetableCards.Add(card);
        }
        MainPhaseAction action = ai.OnSelectIdleCmd(menu);
        Check(action.Action == Action.SetMonster && action.Index == 1, "Set Kitt with Hammer when no discard remains");
    }

    private static void TallyGroup(bool proper, int spaces)
    {
        Start(1, Id.Tally, Id.SpringKitt);
        ClientCard champion = Body(Id.Champion, 0);
        champion.RawOverlays.AddRange(new[] { Id.Merrymaker, Id.Rockey });
        if (proper) champion.RawOverlays.AddRange(new[] { Id.Ratpier, Id.Fraktall });
        for (int i = 1; i < 5 - spaces; i++) Body(i == 1 ? Id.Regulus : Id.Kerass, i);
        BeginLink(LeaveHand(Id.Tally, CardLocation.SpellZone), Id.Tally * 16);
        Check(ai.OnSelectYesNo(Id.Tally * 16 + 1), "Pay materials from the Champion stack");
        ClientCard[] offered = champion.Overlays.Reverse().Select(id => Make(id, CardLocation.Overlay)).ToArray();
        int count = Math.Min(proper ? 3 : 2, spaces);
        var detached = ai.OnSelectCard(offered, 1, Math.Min(offered.Length, 3), HintMsg.RemoveXyz, false);
        Check(detached.Count == count && detached.All(offered.Contains) && detached.Any(c => c.Id == Id.Rockey)
            && detached.Any(c => c.Id == Id.Merrymaker) && (count < 3 || detached.Any(c => c.Id == Id.Fraktall)),
            "Detach exactly " + count + " from " + offered.Length + " offered materials for " + spaces + " open zones");
        foreach (ClientCard material in detached)
        {
            champion.RawOverlays.Remove(material.Id);
            material.Location = CardLocation.Grave;
            bot.Graveyard.Add(material);
        }
        duel.SolvingChainIndex = 1;
        ClientCard brothers = DeckCard(Id.Brothers);
        var target = ai.OnSelectCard(new[] { DeckCard(Id.SpringKitt), brothers }, 1, 1, HintMsg.AddToHand, false);
        Check(target.Single() == brothers, "Avoid searching a second Springans Kitt when one is already in hand");
        duel.AddCard(CardLocation.Hand, brothers, 0, bot.Hand.Count, brothers.Position, brothers.Id);
        ai.OnMove(brothers, 0, (int)CardLocation.Deck, 0, (int)CardLocation.Hand);
        Check(ai.OnSelectYesNo(Id.Tally * 16 + 2), "Use the paid Tally revival");
        var choices = bot.Hand.Concat(bot.Graveyard.Where(c => c.Id == Id.Rockey || proper && c.Id == Id.Merrymaker)).ToList();
        var group = ai.OnSelectCard(choices, count, count, 0, false);
        Check(group.Count == count && group.All(choices.Contains) && group.Any(c => c.Id == Id.SpringKitt)
            && group.Any(c => c.Id == Id.Rockey) && (count < 3 || group.Any(c => c.Id == Id.Merrymaker)),
            "Preserve the distinct Gung-Ho pair and revive a properly summoned Merrymaker only when room permits");
    }

    private static void TallyPayment(string label, int need, int flood = 0, bool disabled = false,
        bool rockey = true, int hand = 0, int zones = 4, int min = 1, int max = 3,
        bool early = false, bool proper = true)
    {
        Start(2, new[] { Id.Tally }.Concat(Enumerable.Repeat(Id.SpringKitt, hand)).ToArray());
        duel.LastSummonPlayer = 0;
        if (!proper)
        {
            BeginLink(Make(Id.Golgonda, CardLocation.SpellZone));
            duel.SolvingChainIndex = 1;
        }
        ClientCard merry = Body(Id.Merrymaker, 0);
        duel.LastSummonedCards.Add(merry);
        ai.OnSpSummoned();
        if (!proper) FinishChain();
        merry.Location = CardLocation.Overlay;
        ai.OnMove(merry, 0, (int)CardLocation.MonsterZone, 0, (int)CardLocation.Overlay);
        ClientCard champion = Body(Id.Champion, 0);
        if (proper)
            champion.RawOverlays.AddRange(new[] { Id.Ratpier, Id.Fraktall });
        else
            champion.RawOverlays.Add(Id.Fraktall);
        champion.RawOverlays.Add(Id.Merrymaker);
        if (rockey) champion.RawOverlays.Add(Id.Rockey);
        duel.LastSummonedCards.Clear();
        duel.LastSummonedCards.Add(champion);
        ai.OnSpSummoned();
        for (int i = 1; i < 5 - zones; ++i) Body(i == 1 ? Id.Regulus : Id.Kitt, i);
        ClientCard blocker = null;
        if (flood == 59822133) blocker = Opponent(flood, 0);
        if (flood == 47355498)
        {
            blocker = Make(flood, CardLocation.SpellZone);
            UpdateStats(blocker);
            blocker.Controller = 1;
            blocker.Sequence = 5;
            duel.Fields[1].SpellZone[5] = blocker;
        }
        if (disabled)
            typeof(ClientCard).GetProperty("Disabled").SetValue(blocker, 1, null);

        MainPhase menu = Menu();
        OfferHandEffect(menu, Id.Tally, Id.Tally * 16);
        MainPhaseAction action = ai.OnSelectIdleCmd(menu);
        ClientCard spell = LeaveHand(Id.Tally, CardLocation.SpellZone);
        if (!early) BeginLink(spell, Id.Tally * 16);
        bool pay = ai.OnSelectYesNo(Id.Tally * 16 + 1);
        if (need == 0)
        {
            Check(!pay && !ai.HaveSelectedCards(), label + " declines the optional detach");
            return;
        }
        Check(action.Action == Action.Activate && pay, label + " accepts Tally and its payable cost");
        var offered = champion.Overlays.Select(id => Make(id, CardLocation.Overlay)).ToList();
        var chosen = ai.OnSelectCard(offered, min, Math.Min(offered.Count, max), HintMsg.RemoveXyz, false);
        Check(chosen.Count == need && chosen.Distinct().Count() == need && chosen.All(offered.Contains),
            label + " detaches exactly " + need + " offered materials");
        if (need == 2 && proper && !rockey && (flood == 0 || disabled))
            Check(chosen.Any(c => c.Id == Id.Merrymaker), "Revive the properly summoned Merrymaker alongside the search");
    }

    private static void TallyLimits()
    {
        const int spirit = 59822133, valley = 47355498;
        TallyPayment("Unrestricted Champion", 3);
        TallyPayment("Spirit Dragon", 1, spirit);
        TallyPayment("Negated Spirit Dragon", 3, spirit, disabled: true);
        TallyPayment("Necrovalley with only the search", 1, valley);
        TallyPayment("Necrovalley and a held Kitt", 2, valley, hand: 1);
        TallyPayment("Necrovalley and two held Kitts", 3, valley, hand: 2);
        TallyPayment("Negated Necrovalley", 3, valley, disabled: true);
        TallyPayment("No Rockey among the original materials", 2, rockey: false);
        TallyPayment("Golgonda Merrymaker cannot return", 1, rockey: false, proper: false);
        TallyPayment("Only one open main zone", 1, zones: 1);
        TallyPayment("No open main zone", 0, zones: 0);
        TallyPayment("Server maximum below available bodies", 2, max: 2);
        TallyPayment("Server minimum above preferred cost", 2, spirit, min: 2);
        TallyPayment("Pre-chain unrestricted activation", 3, early: true);
        TallyPayment("Pre-chain Spirit Dragon", 1, spirit, early: true);
    }

    private static void GungHo(bool graveMachine)
    {
        Start();
        Body(Id.Champion, 0);
        ClientCard gung = Body(Id.GungHo, 1);
        gung.RawOverlays.AddRange(new[] { Id.Rockey, Id.SpringKitt });
        if (graveMachine) bot.Graveyard.Add(Make(Id.Merrymaker, CardLocation.Grave));
        else Body(Id.Merrymaker, 2);
        Check(!ai.OnSelectEffectYn(gung, Id.GungHo * 16), "Reserve Gung-Ho's shared effect instead of taking Captain");
        MainPhase menu = Menu();
        OfferEffect(menu, gung, Id.GungHo * 16 + 1);
        Check(ai.OnSelectIdleCmd(menu).Action == Action.Activate, "Commit Gung-Ho's two materials for Regulus");
        BeginLink(gung, Id.GungHo * 16 + 1);
        gung.RawOverlays.Clear();
        duel.SolvingChainIndex = 1;
        ClientCard regulus = DeckCard(Id.Regulus);
        var target = ai.OnSelectCard(new[] { DeckCard(Id.Captain), regulus }, 1, 1, HintMsg.OperateCard, false);
        Check(target.Single() == regulus, "Select Regulus from the actual deck prompt");
        int expected = graveMachine ? 1190 : 1152;
        Check(ai.OnSelectOption(new[] { 1190, 1152 }) == (expected == 1190 ? 0 : 1)
            && ai.OnSelectOption(new[] { 1152, 1190 }) == (expected == 1190 ? 1 : 0),
            graveMachine ? "Add Regulus when Merrymaker is an equip" : "Summon Regulus directly without a graveyard equip");
    }

    private static void RegulusFollowUp(string scenario)
    {
        // After the one-material Tally, Merrymaker may still be under Champion.
        // Gung-Ho pays both materials before the Deck and option prompts.
        Start(2, Id.Rockey, Id.SpringKitt, Id.Captain, Id.Rockey);
        ClientCard champion = Body(Id.Champion, 0);
        ClientCard gung = Body(Id.GungHo, 1);
        if (scenario == "negated attach") ExtraGrave(Id.Merrymaker);
        else champion.RawOverlays.Add(Id.Merrymaker);
        if (scenario == "spent Kitt") ResolveSetup(Make(Id.SpringKitt, CardLocation.Grave), 1);
        if (scenario == "one zone")
        {
            Body(Id.Fraktall, 2);
            Body(Id.Kitt, 3);
        }
        if (scenario == "Necrovalley")
            duel.AddCard(CardLocation.SpellZone, Id.Necrovalley, 1, 5, (int)CardPosition.FaceUpAttack);
        if (scenario == "Captain") LeaveHand(Id.Captain, CardLocation.Grave);
        if (scenario == "two Rockeys") LeaveHand(Id.Rockey, CardLocation.Grave);
        ClientCard rockey = LeaveHand(Id.Rockey, CardLocation.Overlay);
        ClientCard kitt = LeaveHand(Id.SpringKitt, CardLocation.Overlay);
        gung.RawOverlays.AddRange(new[] { rockey.Id, kitt.Id });
        BeginLink(gung, Id.GungHo * 16 + 1);
        gung.RawOverlays.Clear();
        foreach (ClientCard material in new[] { rockey, kitt })
        {
            duel.AddCard(CardLocation.Grave, material, 0, bot.Graveyard.Count, material.Position, material.Id);
            ai.OnMove(material, 0, (int)CardLocation.Overlay, 0, (int)CardLocation.Grave);
        }
        if (scenario == "Crow") BanishWithCrow(rockey);
        duel.SolvingChainIndex = 1;
        ClientCard take = DeckCard(scenario == "other monster" ? Id.SpringKitt : Id.Regulus);
        var choices = new[] { DeckCard(Id.Brothers), take };
        Check(ai.OnSelectCard(choices, 1, 1, HintMsg.OperateCard, false).Single() == take,
            "Use the actual Gung-Ho Deck selection, " + scenario);
        bool direct = scenario == "revive Rockey" || scenario == "Crow" || scenario == "Necrovalley";
        int[] options = scenario == "Crow" || scenario == "Captain" ? new[] { 1152, 1190 } : new[] { 1190, 1152 };
        Check(options[ai.OnSelectOption(options)] == (direct ? 1152 : 1190),
            (direct ? "Summon directly" : "Add to hand") + " after both detachments, " + scenario);
        if (scenario != "revive Rockey") return;
        duel.AddCard(CardLocation.MonsterZone, take, 0, 2, (int)CardPosition.FaceUpAttack, take.Id);
        ai.OnMove(take, 0, (int)CardLocation.Deck, 0, (int)CardLocation.MonsterZone);
        ai.OnChainSolved(1);
        FinishChain();
        Check(ChainOffer(kitt, 1), "Kitt can still revive the only Machine after Regulus arrives");
        BeginLink(kitt, Id.SpringKitt * 16 + 1);
        duel.SolvingChainIndex = 1;
        Check(ai.OnSelectCard(new[] { rockey }, 1, 1, HintMsg.SpSummon, false).Single() == rockey
            && bot.MonsterZone[2] == take, "Keep Regulus and revive Rockey separately");
    }

    private static void HammerResponse(int count)
    {
        Start(2, Id.Hammer, Id.Nervall, Id.Kitt, Id.SpringKitt, Id.Fraktall);
        duel.Player = 1;
        ai.OnNewTurn();
        ai.OnNewPhase();
        ClientCard hammer = LeaveHand(Id.Hammer, CardLocation.SpellZone);
        hammer.Position = (int)CardPosition.FaceDownDefence;
        foreach (int id in new[] { Id.Nervall, Id.Kitt, Id.SpringKitt, Id.Fraktall }.Take(count))
            LeaveHand(id, CardLocation.Grave);
        Opponent(Id.Fraktall, 1);
        int action = ai.OnSelectChain(new[] { hammer }, new[] { Id.Hammer * 16 }, new[] { false });
        Check(action == (count == 4 ? 0 : -1), count == 4 ? "Use Hammer with four Tri-Brigades for Shuraig"
            : "Save Hammer instead of summoning a Link-2 on the first opposing body");
        if (count != 4) return;
        BeginLink(hammer, Id.Hammer * 16);
        var remaining = bot.Graveyard.ToList();
        for (int i = 0; i < count; i++)
        {
            bool finishable = i == 2;
            var next = ai.OnSelectCard(remaining, finishable ? 0 : 1, 1, HintMsg.Remove, finishable);
            Check(next != null && next.Count == 1 && remaining.Remove(next.Single()),
                "Pay a distinct offered Hammer card at selection " + (i + 1));
        }
        duel.SolvingChainIndex = 1;
        ClientCard shuraig = bot.ExtraDeck.First(c => c.Id == Id.Shuraig);
        Check(ai.OnSelectCard(new[] { shuraig }, 1, 1, HintMsg.SpSummon, false).Single() == shuraig,
            "Use the Link-4 after spending all four materials");
    }

    private static void DirectLethal()
    {
        Start(3, Id.Fraktall, Id.Watch, Id.Booty);
        ClientCard attacker = Body(Id.Champion, 0);
        attacker.CanDirectAttack = true;
        duel.Fields[1].LifePoints = attacker.Attack;
        MainPhase menu = Menu();
        OfferHandEffect(menu, Id.Watch);
        OfferHandEffect(menu, Id.Fraktall, Id.Fraktall * 16);
        Check(ai.OnSelectIdleCmd(menu).Action == Action.ToBattlePhase,
            "Prioritize a lethal Champion attack over optional searches on turn three");
        duel.Phase = DuelPhase.BattleStep;
        ai.OnNewPhase();
        duel.BattlePhase.CanMainPhaseTwo = true;
        duel.BattlePhase.AttackableCards.Add(attacker);
        BattlePhaseAction attack = ai.OnSelectBattleCmd(duel.BattlePhase);
        Check(attack.Action == BattlePhaseAction.BattleAction.Attack && attack.Index == 0,
            "Use the offered direct attacker");
    }

    private static void DrawPressure(int id)
    {
        Start(1, Id.Ratpier);
        ClientCard drident = Body(Id.Drident, 0);
        drident.RawOverlays.Add(Id.Ratpier);
        ClientCard pressure = Make(id, CardLocation.Grave);
        pressure.Controller = 1;
        duel.Fields[1].Graveyard.Add(pressure);
        BeginLink(pressure);
        duel.SolvingChainIndex = 1;
        ai.OnChainSolved(1);
        FinishChain();
        MainPhase menu = Menu();
        OfferEffect(menu, drident, Id.Ratpier * 16 + 1);
        menu.SpecialSummonableCards.Add(bot.ExtraDeck.First(c => c.Id == Id.Broadbull));
        Check(ai.OnSelectIdleCmd(menu).Action == Action.ToEndPhase && !ai.HaveSelectedCards(),
            "Keep Drident interaction after a resolved hand trap " + id);
        duel.Turn = 3;
        ai.OnNewTurn();
        ai.OnNewPhase();
        menu = Menu();
        OfferEffect(menu, drident, Id.Ratpier * 16 + 1);
        Check(ai.OnSelectIdleCmd(menu).Action == Action.Activate, "Resume the inherited Ratpier effect on a fresh turn");
    }

    private static void LethalTarget()
    {
        Start(3, Id.Fraktall);
        ClientCard champion = Body(Id.Champion, 0);
        ClientCard blocker = Opponent(Id.Regulus, 1);
        ClientCard victim = Opponent(Id.Nervall, 2);
        duel.Fields[1].LifePoints = 2000;
        MainPhase menu = Menu();
        OfferHandEffect(menu, Id.Fraktall, Id.Fraktall * 16);
        Check(ai.OnSelectIdleCmd(menu).Action == Action.ToBattlePhase,
            "Take lethal through the weaker opposing monster before extending");
        duel.Phase = DuelPhase.BattleStep;
        ai.OnNewPhase();
        duel.BattlePhase.CanMainPhaseTwo = true;
        duel.BattlePhase.AttackableCards.Add(champion);
        BattlePhaseAction attack = ai.OnSelectBattleCmd(duel.BattlePhase);
        var selected = ai.OnSelectCard(new[] { blocker, victim }, 1, 1, HintMsg.AttackTarget, true);
        Check(attack.Action == BattlePhaseAction.BattleAction.Attack && selected.Single() == victim,
            "Recheck the offered attack targets for lethal");
    }

    private static void LaterElf(bool kerass)
    {
        if (kerass)
            Start(1, Id.Nervall, Id.Kerass, Id.Tally, Id.Tally, Id.AshBlossomJoyousSpring);
        else
            Start(1, Id.Fraktall, Id.Tenki, Id.InfiniteImpermanence, Id.AshBlossomJoyousSpring, Id.AshBlossomJoyousSpring);
        // Elf survived the opponent's turn. Its earlier Link line has finished.
        bot.ExtraDeck.Remove(bot.ExtraDeck.Single(c => c.Id == Id.Elf));
        ClientCard elf = Body(Id.Elf, 5);
        ai.OnMove(elf, 0, (int)CardLocation.Extra, 0, (int)CardLocation.MonsterZone);
        duel.Turn = 3;
        ai.OnNewTurn();
        ai.OnNewPhase();
        MainPhase menu = Menu();
        if (kerass)
        {
            Normal(menu, Id.Nervall, Id.Kerass);
            OfferHandEffect(menu, Id.Tally, Id.Tally * 16);
            OfferHandEffect(menu, Id.Kerass, Id.Kerass * 16);
        }
        else
        {
            Normal(menu, Id.Fraktall);
            OfferHandEffect(menu, Id.Fraktall, Id.Fraktall * 16);
            OfferHandEffect(menu, Id.Tenki);
        }
        MainPhaseAction action = ai.OnSelectIdleCmd(menu);
        object plan = ai.Executor.GetType().GetField("choice", BindingFlags.NonPublic | BindingFlags.Instance)
            .GetValue(ai.Executor);
        Check(plan != null && action.Action == Action.Activate && action.Index == 1 && !ai.HaveSelectedCards(),
            kerass ? "Replan Kerass with a surviving Elf on turn three" : "Plan Tenki before Fraktall with a surviving Elf");
        if (kerass)
        {
            ClientCard nervall = bot.Hand.First(c => c.Id == Id.Nervall);
            Check(ai.OnSelectCard(new[] { nervall }, 1, 1, HintMsg.Discard, false).Single() == nervall,
                "Pay the new Kerass cost before the chain link arrives");
        }
    }

    private static void DrawnRockey()
    {
        Start(1, Id.Golgonda, Id.Rockey, Id.Rockey, Id.InfiniteImpermanence, Id.AshBlossomJoyousSpring);
        ClientCard field = LeaveHand(Id.Golgonda, CardLocation.SpellZone, 5);
        MainPhase menu = Menu();
        Normal(menu, Id.Rockey, Id.Rockey, Id.AshBlossomJoyousSpring);
        OfferEffect(menu, field, Id.Golgonda * 16);
        Check(ai.OnSelectIdleCmd(menu).Action == Action.Activate,
            "Keep the normal summon for Fraktall when both Rockey copies are in hand");
        var offered = bot.Hand.Where(c => c.Id == Id.Rockey).ToArray();
        var payment = ai.OnSelectCard(offered, 1, 1, HintMsg.Discard, false);
        Check(payment.Count == 1 && offered.Contains(payment.Single()) && !ai.HaveSelectedCards(),
            "Use one offered Rockey for Golgonda before its chain starts");
    }

    private static void BudgetChecks()
    {
        StartWatch();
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
            Action fallback = WatchMenu().Action;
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
        Check(WatchMenu().Action == Action.Activate && gate.CurrentCount == permits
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
        Check(WatchMenu().Action == Action.Activate, "Plan before the connection retires");
        connection.Close();
        connection.Update();
        var cancellation = (CancellationTokenSource)type.GetField("disconnected", flags).GetValue(ai.Executor);
        Check(cancellation.IsCancellationRequested && ai.OnSelectIdleCmd(duel.MainPhase).Action == Action.ToEndPhase
            && !ai.HaveSelectedCards() && gate.CurrentCount == permits,
            "Disconnect cancels replay of the cached menu without leaking selections or permits");
        StartWatch();
        Check(WatchMenu().Action == Action.Activate && gate.CurrentCount == permits,
            "A new duel plans independently of the disconnected one");
    }

    private static bool ChainOffer(ClientCard card, int offset)
    {
        return ai.OnSelectChain(new[] { card }, new[] { card.Id * 16 + offset }, new[] { false }) == 0;
    }

    private static void TallySingleRevival()
    {
        Start(2, Id.Tally, Id.SpringKitt, Id.SpringKitt);
        ClientCard grave = LeaveHand(Id.SpringKitt, CardLocation.Grave);
        ClientCard hand = bot.Hand.Single(c => c.Id == Id.SpringKitt);
        ClientCard champion = Body(Id.Champion, 0);
        champion.RawOverlays.Add(Id.Ratpier);
        BeginLink(LeaveHand(Id.Tally, CardLocation.SpellZone), Id.Tally * 16);
        Check(ai.OnSelectYesNo(Id.Tally * 16 + 1), "Accept a one-material Tally payment");
        ClientCard material = Make(Id.Ratpier, CardLocation.Overlay);
        Check(ai.OnSelectCard(new[] { material }, 1, 1, HintMsg.RemoveXyz, false).Single() == material,
            "Pay exactly one material on the one-body line");
        champion.RawOverlays.Clear();
        material.Location = CardLocation.Grave;
        bot.Graveyard.Add(material);
        duel.SolvingChainIndex = 1;
        ClientCard search = ai.OnSelectCard(new[] { DeckCard(Id.Rockey), DeckCard(Id.Brothers) },
            1, 1, HintMsg.AddToHand, false).Single();
        duel.AddCard(CardLocation.Hand, search, 0, bot.Hand.Count, search.Position, search.Id);
        ai.OnMove(search, 0, (int)CardLocation.Deck, 0, (int)CardLocation.Hand);
        Check(ai.OnSelectYesNo(Id.Tally * 16 + 2), "Take the paid one-body revival");
        Check(ai.OnSelectCard(new[] { hand, grave, search }, 1, 1, 0, false).Single() == grave,
            "Keep the hand Springans Kitt when Tally can revive its graveyard copy");
    }

    private static void BanishWithCrow(ClientCard target)
    {
        ClientCard crow = Make(24508238, CardLocation.Grave);
        crow.Controller = 1;
        duel.Fields[1].Graveyard.Add(crow);
        BeginLink(crow, crow.Id * 16);
        duel.CurrentChainInfo.Last().Targets.Add(target);
        duel.SolvingChainIndex = 2;
        bot.Graveyard.Remove(target);
        duel.AddCard(CardLocation.Removed, target, 0, bot.Banished.Count, target.Position, target.Id);
        ai.OnMove(target, 0, (int)CardLocation.Grave, 0, (int)CardLocation.Removed);
        ai.OnChainSolved(2);
    }

    private static void SpiritDragonLine(string scenario)
    {
        // Route 02 after Golgonda, the Rockey attach and Champion's search.
        // The two stock discards are Booty and Springans Kitt.
        bool held = scenario == "held";
        bool spent = scenario == "spent" || scenario == "reset";
        int discard = scenario == "grave" ? Id.SpringKitt : Id.Booty;
        Start(2, Id.Golgonda, discard, Id.InfiniteImpermanence, Id.AshBlossomJoyousSpring,
            Id.AshBlossomJoyousSpring, held || spent ? Id.SpringKitt : Id.InfiniteImpermanence);
        if (spent)
        {
            ResolveSetup(bot.Hand.Single(c => c.Id == Id.SpringKitt), 0);
            LeaveHand(Id.SpringKitt, CardLocation.Removed);
            if (scenario == "reset")
            {
                duel.Turn = 4;
                ai.OnNewTurn();
                ai.OnNewPhase();
            }
        }
        ClientCard spirit = Opponent(Id.SpiritDragon, 0, true);
        ClientCard field = LeaveHand(Id.Golgonda, CardLocation.SpellZone, 5);
        LeaveHand(discard, CardLocation.Grave);
        bot.ExtraDeck.Remove(bot.ExtraDeck.First(c => c.Id == Id.Merrymaker));
        bot.ExtraDeck.Remove(bot.ExtraDeck.Single(c => c.Id == Id.Champion));
        ClientCard champion = Body(Id.Champion, 0);
        champion.RawOverlays.AddRange(new[] { Id.Merrymaker, Id.Rockey });
        duel.LastSummonPlayer = 0;
        duel.LastSummonedCards.Add(champion);
        ai.OnSpSummoned();
        duel.LastSummonedCards.Clear();
        if (scenario == "one zone")
        {
            Body(Id.Fraktall, 1);
            Body(Id.Kitt, 2);
            Body(Id.Nervall, 3);
        }
        if (scenario == "no Gung-Ho") bot.ExtraDeck.Remove(bot.ExtraDeck.Single(c => c.Id == Id.GungHo));
        if (scenario == "Hammer") ResolveSetup(Make(Id.Hammer, CardLocation.SpellZone), 0);
        ClientCard tally = DeckCard(Id.Tally);
        duel.AddCard(CardLocation.Hand, tally, 0, bot.Hand.Count, tally.Position, tally.Id);
        ai.OnMove(tally, 0, (int)CardLocation.Deck, 0, (int)CardLocation.Hand);
        MainPhase menu = Menu();
        OfferHandEffect(menu, Id.Tally, Id.Tally * 16);
        Check(ai.OnSelectIdleCmd(menu).Action == Action.Activate && ai.OnSelectYesNo(Id.Tally * 16 + 1),
            "Accept Tally's optional payment under Spirit Dragon, " + scenario);
        ClientCard rockey = Make(Id.Rockey, CardLocation.Overlay);
        UpdateStats(rockey);
        ClientCard merry = Make(Id.Merrymaker, CardLocation.Overlay);
        var costs = held ? new[] { rockey, merry } : new[] { merry, rockey };
        Check(ai.OnSelectCard(costs, 1, 2, HintMsg.RemoveXyz, false).Single() == rockey,
            "Detach only Rockey and keep the Golgonda Merrymaker, " + scenario);
        champion.RawOverlays.Remove(Id.Rockey);
        duel.AddCard(CardLocation.Grave, rockey, 0, bot.Graveyard.Count, rockey.Position, rockey.Id);
        BeginLink(LeaveHand(Id.Tally, CardLocation.SpellZone), Id.Tally * 16);
        if (scenario == "Crow") BanishWithCrow(rockey);
        duel.SolvingChainIndex = 1;
        ClientCard search = ai.OnSelectCard(new[] { DeckCard(Id.Brothers), DeckCard(Id.SpringKitt), DeckCard(Id.Rockey) },
            1, 1, HintMsg.AddToHand, false).Single();
        Check(search.Id == (held ? Id.Brothers : Id.SpringKitt), "Choose the missing hand extender, " + scenario);
        duel.AddCard(CardLocation.Hand, search, 0, bot.Hand.Count, search.Position, search.Id);
        ai.OnMove(search, 0, (int)CardLocation.Deck, 0, (int)CardLocation.Hand);
        var bodies = bot.Hand.Concat(bot.Graveyard).Where(c => c.Id == Id.Rockey
            || c.Id == Id.SpringKitt || c.Id == Id.Brothers).ToList();
        if (held) bodies.Reverse();
        bool extend = scenario == "stock" || scenario == "grave" || held || scenario == "reset";
        ClientCard kitt = bot.Hand.Single(c => c.Id == Id.SpringKitt);
        Check(ai.OnSelectYesNo(Id.Tally * 16 + 2)
            && ai.OnSelectCard(bodies, 1, 1, 0, false).Single() == (extend ? rockey : kitt)
            && !ai.HaveSelectedCards(), "Use the single revival for " + (extend ? "Rockey" : "Kitt") + ", " + scenario);
        if (!extend) return;
        bot.Graveyard.Remove(rockey);
        duel.AddCard(CardLocation.MonsterZone, rockey, 0, 1, rockey.Position, rockey.Id);
        ai.OnMove(rockey, 0, (int)CardLocation.Grave, 0, (int)CardLocation.MonsterZone);
        ai.OnChainSolved(1);
        FinishChain();
        Check(ChainOffer(champion, 2), "Use Champion's detach trigger against Spirit Dragon");
        BeginLink(champion, Id.Champion * 16 + 2);
        Check(ai.OnSelectCard(new[] { field, rockey, spirit, champion }, 1, 1, HintMsg.Target, false).Single() == spirit,
            "Keep both Springans bodies when removing Spirit Dragon");
        duel.SolvingChainIndex = 1;
        duel.RemoveCard(CardLocation.MonsterZone, spirit, 1, 0);
        duel.AddCard(CardLocation.Extra, spirit, 1, 0, (int)CardPosition.FaceDownDefence, spirit.Id);
        ai.OnMove(spirit, 1, (int)CardLocation.MonsterZone, 1, (int)CardLocation.Extra);
        ai.OnChainSolved(1);
        FinishChain();
        menu = Menu();
        Normal(menu, Id.SpringKitt);
        OfferHandEffect(menu, Id.SpringKitt, Id.SpringKitt * 16);
        Check(ai.OnSelectIdleCmd(menu).Action == Action.Activate, "Special Summon Kitt and keep the normal summon, " + scenario);
        BeginLink(kitt, Id.SpringKitt * 16);
        duel.SolvingChainIndex = 1;
        LeaveHand(Id.SpringKitt, CardLocation.MonsterZone, 2);
        ai.OnChainSolved(1);
        FinishChain();
        menu = Menu();
        OfferExtra(menu, bot.ExtraDeck.First(c => c.Id == Id.Merrymaker));
        OfferExtra(menu, bot.ExtraDeck.Single(c => c.Id == Id.GungHo));
        MainPhaseAction move = ai.OnSelectIdleCmd(menu);
        Check(move.Action == Action.SpSummon && move.Index == 1
            && ai.OnSelectCard(new[] { kitt, rockey }, 2, 2, HintMsg.XyzMaterial, false).Distinct().Count() == 2,
            "Make Gung-Ho from the two separate summons, " + scenario);
    }

    private static void CaptainPayment(string scenario)
    {
        // Chixiao stopped Merry's send. Captain attached from hand instead.
        int spare = scenario == "Regulus" ? Id.Regulus : scenario == "spent" ? Id.SpringKitt
            : scenario == "Rockey" ? Id.Rockey : Id.Hammer;
        Start(2, Id.Golgonda, Id.Booty, Id.Captain, Id.Hammer, spare, Id.InfiniteImpermanence);
        LeaveHand(Id.InfiniteImpermanence, CardLocation.Removed);
        if (scenario == "spent")
        {
            ResolveSetup(bot.Hand.Single(c => c.Id == Id.SpringKitt), 0);
            LeaveHand(Id.SpringKitt, CardLocation.Removed);
        }
        if (scenario == "Rockey") LeaveHand(Id.Rockey, CardLocation.Grave);
        if (scenario == "Maxx C") ResolveSetup(new ClientCard(23434538, CardLocation.Grave, 0, 1) { Controller = 1 }, 0);
        ClientCard chixiao = Opponent(Id.Chixiao, 0);
        ClientCard qixing = Opponent(Id.Qixing, 1);
        typeof(ClientCard).GetProperty("Disabled").SetValue(qixing, 1, null);
        ClientCard field = LeaveHand(Id.Golgonda, CardLocation.SpellZone, 5);
        LeaveHand(Id.Booty, CardLocation.Grave);
        if (scenario != "proper")
        {
            BeginLink(field, Id.Golgonda * 16);
            duel.SolvingChainIndex = 1;
        }
        bot.ExtraDeck.Remove(bot.ExtraDeck.First(c => c.Id == Id.Merrymaker));
        ClientCard merry = Body(Id.Merrymaker, 0);
        duel.LastSummonPlayer = 0;
        duel.LastSummonedCards.Add(merry);
        ai.OnSpSummoned();
        if (scenario != "proper") FinishChain();
        typeof(ClientCard).GetProperty("Disabled").SetValue(merry, 1, null);
        ClientCard captain = LeaveHand(Id.Captain, CardLocation.Overlay);
        merry.Location = CardLocation.Overlay;
        ai.OnMove(merry, 0, (int)CardLocation.MonsterZone, 0, (int)CardLocation.Overlay);
        bot.ExtraDeck.Remove(bot.ExtraDeck.Single(c => c.Id == Id.Champion));
        ClientCard champion = Body(Id.Champion, 0);
        champion.RawOverlays.AddRange(new[] { Id.Captain, Id.Merrymaker });
        captain.OwnTargets.Add(scenario == "other host" ? Make(Id.GungHo, CardLocation.MonsterZone) : champion);
        merry.OwnTargets.Add(champion);
        duel.LastSummonedCards.Clear();
        duel.LastSummonedCards.Add(champion);
        ai.OnSpSummoned();
        duel.LastSummonedCards.Clear();
        ClientCard tally = DeckCard(Id.Tally);
        duel.AddCard(CardLocation.Hand, tally, 0, bot.Hand.Count, tally.Position, tally.Id);
        ai.OnMove(tally, 0, (int)CardLocation.Deck, 0, (int)CardLocation.Hand);
        MainPhase menu = Menu();
        OfferHandEffect(menu, Id.Tally, Id.Tally * 16);
        Check(ai.OnSelectIdleCmd(menu).Action == Action.Activate && ai.OnSelectYesNo(Id.Tally * 16 + 1),
            "Use Tally after the interrupted send, " + scenario);
        var costs = scenario == "stock" ? new[] { captain, merry } : new[] { merry, captain };
        var paid = ai.OnSelectCard(costs, scenario == "minimum" ? 2 : 1, 2, HintMsg.RemoveXyz, false);
        if (scenario != "stock" && scenario != "Crow")
        {
            Check(paid.Count == 2 && paid.Contains(merry) && paid.Contains(captain),
                "Keep Tally's normal two-body payment, " + scenario);
            return;
        }
        Check(paid.Count == 1 && paid[0] == captain, "Detach only Captain and reserve Merry for the opponent's turn");
        champion.RawOverlays.Remove(Id.Captain);
        captain.OwnTargets.Clear();
        duel.AddCard(CardLocation.Grave, captain, 0, bot.Graveyard.Count, captain.Position, captain.Id);
        ClientCard kitt = ReviveSpringans(scenario, captain, champion, qixing);
        if (kitt == null) return;
        duel.Turn = 3;
        OpposingMain();
        ClientCard threat = Opponent(Id.Dragite, 1);
        Check(ChainOffer(captain, 1), "Use Captain on the opponent's turn");
        BeginLink(captain, Id.Captain * 16 + 1);
        Check(ai.OnSelectCard(new[] { merry }, 1, 1, HintMsg.RemoveXyz, false).Single() == merry
            && ai.OnSelectCard(new[] { captain, champion, field, kitt, chixiao, threat }, 1, 1, HintMsg.Destroy, false).Single() == threat,
            "Pay with the reserved Merry and destroy the stronger opposing monster");
        champion.RawOverlays.Clear();
        duel.AddCard(CardLocation.Grave, merry, 0, bot.Graveyard.Count, merry.Position, merry.Id);
        duel.SolvingChainIndex = 1;
        duel.RemoveCard(CardLocation.MonsterZone, threat, 1, 1);
        duel.AddCard(CardLocation.Grave, threat, 1, 0, threat.Position, threat.Id);
        ai.OnChainSolved(1);
        FinishChain();
        Check(ChainOffer(champion, 2), "Captain's payment triggers Champion again on the next turn");
        BeginLink(champion, Id.Champion * 16 + 2);
        Check(ai.OnSelectCard(new[] { field, champion, captain, kitt, chixiao }, 1, 1, HintMsg.Target, false).Single() == chixiao
            && ai.OnSelectOption(new[] { Id.Champion * 16 + 3, Id.Champion * 16 + 4 }) == 1,
            "Return the remaining Chixiao to the Extra Deck");
    }

    private static ClientCard ReviveSpringans(string scenario, ClientCard body, ClientCard champion, ClientCard target)
    {
        ClientCard tally = LeaveHand(Id.Tally, CardLocation.SpellZone);
        BeginLink(tally, Id.Tally * 16);
        if (scenario == "Crow") BanishWithCrow(body);
        duel.SolvingChainIndex = 1;
        int other = body.Id == Id.Brothers ? Id.Captain : Id.Brothers;
        ClientCard kitt = ai.OnSelectCard(new[] { DeckCard(Id.Rockey), DeckCard(Id.SpringKitt), DeckCard(other) },
            1, 1, HintMsg.AddToHand, false).Single();
        Check(kitt.Id == Id.SpringKitt, "Search Kitt for the separate hand summon");
        duel.AddCard(CardLocation.Hand, kitt, 0, bot.Hand.Count, kitt.Position, kitt.Id);
        ai.OnMove(kitt, 0, (int)CardLocation.Deck, 0, (int)CardLocation.Hand);
        var bodies = scenario == "Crow" ? new[] { kitt } : new[] { kitt, body };
        if (scenario == "reported") Array.Reverse(bodies);
        Check(ai.OnSelectYesNo(Id.Tally * 16 + 2)
            && ai.OnSelectCard(bodies, 1, 1, 0, false).Single() == (scenario == "Crow" ? kitt : body),
            "Use the single revival for " + body.Name + " unless banished, " + scenario);
        if (scenario == "Crow") return null;
        bot.Graveyard.Remove(body);
        duel.AddCard(CardLocation.MonsterZone, body, 0, 1, body.Position, body.Id);
        ai.OnMove(body, 0, (int)CardLocation.Grave, 0, (int)CardLocation.MonsterZone);
        ai.OnChainSolved(1);
        duel.RemoveCard(CardLocation.SpellZone, tally, 0, 0);
        duel.AddCard(CardLocation.Grave, tally, 0, bot.Graveyard.Count, tally.Position, tally.Id);
        FinishChain();
        Check(ChainOffer(champion, 2), "Trigger Champion after paying for Tally");
        BeginLink(champion, Id.Champion * 16 + 2);
        var offers = new[] { bot.SpellZone[5], body, champion }.Concat(duel.Fields[1].GetFaceupMonsters()).ToList();
        Check(ai.OnSelectCard(offers, 1, 1, HintMsg.Target, false).Single() == target,
            "Remove the strongest opposing monster while retaining both bodies");
        duel.SolvingChainIndex = 1;
        duel.RemoveCard(CardLocation.MonsterZone, target, 1, target.Sequence);
        duel.AddCard(CardLocation.Extra, target, 1, 0, (int)CardPosition.FaceDownDefence, target.Id);
        ai.OnMove(target, 1, (int)CardLocation.MonsterZone, 1, (int)CardLocation.Extra);
        ai.OnChainSolved(1);
        FinishChain();
        MainPhase menu = Menu();
        Normal(menu, Id.SpringKitt);
        OfferHandEffect(menu, Id.SpringKitt, Id.SpringKitt * 16);
        Check(ai.OnSelectIdleCmd(menu).Action == Action.Activate, "Kitt joins " + body.Name + " without spending the normal summon");
        BeginLink(kitt, Id.SpringKitt * 16);
        duel.SolvingChainIndex = 1;
        LeaveHand(Id.SpringKitt, CardLocation.MonsterZone, 2);
        ai.OnChainSolved(1);
        FinishChain();
        return kitt;
    }

    private static void GolgondaAttachment(string scenario)
    {
        // A live attachment is worth putting in the GY only when Merry needs protection.
        int spell = scenario == "early" ? Id.Watch : Id.Booty;
        Start(2, Id.Golgonda, spell, Id.Captain, Id.Rockey);
        ClientCard field = LeaveHand(Id.Golgonda, CardLocation.SpellZone, 5);
        ClientCard magia = Opponent(scenario == "absent" ? 89604813 : Id.Magia, 0);
        LeaveHand(Id.Rockey, scenario == "prior" ? CardLocation.Grave : CardLocation.Removed);
        if (scenario == "spent") ai.OnPlayerHint(1, (int)PlayerHintType.DescAdd, Id.Magia * 16 + 3);
        if (scenario == "disabled") typeof(ClientCard).GetProperty("Disabled").SetValue(magia, 1, null);
        if (scenario == "no Champion") ExtraGrave(Id.Champion);
        if (scenario == "Macro") duel.AddCard(CardLocation.SpellZone, 30241314, 1, 0, (int)CardPosition.FaceUpAttack);
        if (scenario == "Necrovalley") duel.AddCard(CardLocation.SpellZone, Id.Necrovalley, 1, 5, (int)CardPosition.FaceUpAttack);
        if (scenario == "unavailable") LeaveHand(Id.Captain, CardLocation.Removed);
        MainPhase menu = Menu();
        OfferEffect(menu, field, Id.Golgonda * 16);
        MainPhaseAction move = scenario == "fallback" ? WithoutPlanner(menu) : ai.OnSelectIdleCmd(menu);
        Check(move.Action == Action.Activate, "Commit to Golgonda's ignition, " + scenario);
        if (scenario != "early") BeginLink(field, Id.Golgonda * 16);
        int expected = scenario == "early" || scenario == "fallback" ? Id.Captain : spell;
        var offers = bot.Hand.Reverse().ToArray();
        ClientCard selected = ai.OnSelectCard(offers, 1, 1, HintMsg.Discard, false).Single();
        Check(offers.Contains(selected) && selected.Id == expected && !ai.HaveSelectedCards(),
            "Choose " + NamedCard.Get(expected).Name + " as the offered discard, " + scenario);
    }

    private static void MagiaWindow(string scenario, int material = Id.Captain)
    {
        const int magiaId = 12381100, monsterHint = magiaId * 16 + 3;
        bool discard = scenario == "discard";
        int spare = discard || material != Id.Captain && scenario == "reported" ? Id.Watch : Id.Barrage;
        int offset = material == Id.Captain ? 0 : 1;
        Start(2, Id.Golgonda, Id.Booty, Id.Fraktall, spare, material, Id.InfiniteImpermanence);
        ClientCard magia = Opponent(magiaId, 0);
        Opponent(89604813, 1); // Blue-Eyes Ultimate Spirit Dragon
        Opponent(26268488, 2); // Stardust Sifr Divine Dragon
        duel.AddCard(CardLocation.Removed, 21123811, 1, 0, (int)CardPosition.FaceUpAttack);
        LeaveHand(Id.InfiniteImpermanence, CardLocation.Grave);
        LeaveHand(Id.Fraktall, CardLocation.Grave);
        LeaveHand(spare, CardLocation.Grave);
        // Magia negated the first field spell. Its monster response has a separate player hint.
        ClientCard first = LeaveHand(Id.Golgonda, CardLocation.SpellZone, 5);
        BeginLink(first);
        BeginLink(magia, magiaId * 16 + 1);
        duel.SolvingChainIndex = 2;
        duel.NegatedChainIndexList.Add(1);
        duel.RemoveCard(CardLocation.SpellZone, first, 0, 5);
        duel.AddCard(CardLocation.Grave, first, 0, bot.Graveyard.Count, first.Position, first.Id);
        ai.OnChainSolved(2);
        duel.SolvingChainIndex = 1;
        ai.OnChainSolved(1);
        FinishChain();
        if (scenario == "spent" || scenario == "reset" || scenario == "our hint")
            ai.OnPlayerHint(scenario == "our hint" ? 0 : 1, (int)PlayerHintType.DescAdd, monsterHint);
        if (scenario == "reset")
        {
            ai.OnPlayerHint(1, (int)PlayerHintType.DescRemove, monsterHint);
            duel.Turn = 4;
            ai.OnNewTurn();
            ai.OnNewPhase();
        }
        if (scenario == "disabled") typeof(ClientCard).GetProperty("Disabled").SetValue(magia, 1, null);
        if (scenario == "no Champion") ExtraGrave(Id.Champion);
        if (scenario == "Necrovalley") duel.AddCard(CardLocation.SpellZone, Id.Necrovalley, 1, 5, (int)CardPosition.FaceUpAttack);
        if (!discard) LeaveHand(Id.Booty, CardLocation.Grave);
        ClientCard field = DeckCard(Id.Golgonda);
        duel.AddCard(CardLocation.SpellZone, field, 0, 5, (int)CardPosition.FaceUpAttack, field.Id);
        if (discard)
        {
            // Watch replaced the negated Golgonda. Booty and the monster are both legal costs.
            MainPhase opening = Menu();
            if (material != Id.Captain)
            {
                Normal(opening, material);
                opening.MonsterSetableCards.Add(opening.SummonableCards.Single());
            }
            ClientCard booty = bot.Hand.Single(c => c.Id == Id.Booty);
            opening.SpellSetableCards.Add(booty);
            OfferHandEffect(opening, Id.Booty);
            OfferEffect(opening, field, Id.Golgonda * 16);
            MainPhaseAction use = ai.OnSelectIdleCmd(opening);
            Check(use.Action == Action.Activate && opening.ActivableCards[use.Index] == field,
                "Use the replacement field before spending Booty or normal summoning");
            BeginLink(field, Id.Golgonda * 16);
            var costs = material == Id.Brothers ? bot.Hand.Reverse().ToArray() : bot.Hand.ToArray();
            Check(ai.OnSelectCard(costs, 1, 1, HintMsg.Discard, false).Single() == bot.Hand.Single(c => c.Id == material)
                && !ai.HaveSelectedCards(), "Keep Booty and discard " + NamedCard.Get(material).Name + " against Magia");
        }
        ClientCard body = LeaveHand(material, scenario == "banished" ? CardLocation.Removed : CardLocation.Grave);
        if (scenario == "spent attach") ResolveSetup(body, offset);
        if (scenario == "other effect") ResolveSetup(body, 0);
        if (scenario != "proper")
        {
            if (!discard) BeginLink(field, Id.Golgonda * 16);
            duel.SolvingChainIndex = 1;
        }
        bot.ExtraDeck.Remove(bot.ExtraDeck.First(c => c.Id == Id.Merrymaker));
        ClientCard merry = Body(Id.Merrymaker, 0);
        duel.LastSummonPlayer = 0;
        duel.LastSummonedCards.Add(merry);
        ai.OnSpSummoned();
        duel.LastSummonedCards.Clear();
        if (scenario != "proper")
        {
            ai.OnChainSolved(1);
            FinishChain();
        }
        bool skip = discard || scenario == "Veiler" || scenario == "negated" || scenario == "reported" || scenario == "attach"
            || scenario == "reset" || scenario == "our hint" || scenario == "other effect";
        bool mill = scenario == "attach" ? ChainOffer(merry, 0)
            : ai.OnSelectEffectYn(merry, scenario == "Veiler" ? -1 : Id.Merrymaker * 16);
        Check(mill != skip && !ai.HaveSelectedCards(), (skip ? "Preserve Merry against Magia" : "Take Merry's send")
            + ", " + body.Name + ", " + scenario);
        if (!skip || scenario == "reset" || scenario == "our hint" || scenario == "other effect") return;
        MainPhase menu = Menu();
        ClientCard champion = bot.ExtraDeck.Single(c => c.Id == Id.Champion);
        OfferExtra(menu, champion);
        OfferEffect(menu, body, material * 16 + offset);
        Check(ai.OnSelectIdleCmd(menu).Action == Action.Activate, "Try " + body.Name + " from the GY before ranking up");
        BeginLink(body, material * 16 + offset);
        Check(ai.OnSelectCard(new[] { merry }, 1, 1, HintMsg.Target, false).Single() == merry, "Offer the attachment to Merry");
        if (scenario == "attach")
        {
            bot.Graveyard.Remove(body);
            body.Location = CardLocation.Overlay;
            merry.RawOverlays.Add(material);
        }
        else
        {
            ai.OnPlayerHint(1, (int)PlayerHintType.DescAdd, monsterHint);
            BeginLink(magia, magiaId * 16 + 1);
            duel.SolvingChainIndex = 2;
            duel.NegatedChainIndexList.Add(1);
            ai.OnChainSolved(2);
        }
        // An activation negated by Magia can end the chain without a
        // separate solved message for the original attachment.
        if (scenario == "attach" || scenario == "reported")
        {
            duel.SolvingChainIndex = 1;
            ai.OnChainSolved(1);
        }
        FinishChain();
        menu = Menu();
        OfferExtra(menu, champion);
        Check(ai.OnSelectIdleCmd(menu).Action == Action.SpSummon
            && ai.OnSelectCard(new[] { merry }, 1, 1, HintMsg.XyzMaterial, false).Single() == merry,
            "Rank up the surviving Merry, " + scenario);
        ai.CleanSelectMaterials();
        merry.Location = CardLocation.Overlay;
        ai.OnMove(merry, 0, (int)CardLocation.MonsterZone, 0, (int)CardLocation.Overlay);
        bot.ExtraDeck.Remove(champion);
        duel.AddCard(CardLocation.MonsterZone, champion, 0, 0, (int)CardPosition.FaceUpAttack, champion.Id);
        if (scenario == "attach") champion.RawOverlays.Add(material);
        champion.RawOverlays.Add(Id.Merrymaker);
        merry.OwnTargets.Add(champion);
        duel.LastSummonedCards.Add(champion);
        ai.OnSpSummoned();
        duel.LastSummonedCards.Clear();
        menu = Menu();
        OfferEffect(menu, champion, Id.Champion * 16 + 1);
        Check(ai.OnSelectIdleCmd(menu).Action == Action.Activate, "Use Champion's search, " + scenario);
        BeginLink(champion, Id.Champion * 16 + 1);
        if (scenario == "Veiler")
        {
            ClientCard veiler = Make(97268402, CardLocation.Hand);
            veiler.Controller = 1;
            BeginLink(veiler);
            duel.AddCard(CardLocation.Grave, veiler, 1, 0, veiler.Position, veiler.Id);
            duel.CurrentChainInfo.Last().Targets.Add(champion);
            duel.SolvingChainIndex = 2;
            typeof(ClientCard).GetProperty("Disabled").SetValue(champion, 1, null);
            duel.NegatedChainIndexList.Add(1);
            ai.OnChainSolved(2);
            duel.SolvingChainIndex = 1;
            ai.OnChainSolved(1);
            FinishChain();
            Check(ai.OnSelectIdleCmd(Menu()).Action == Action.ToBattlePhase && !ai.HaveSelectedCards(),
                "Do not retain a search choice after Veiler stops Champion");
            return;
        }
        duel.SolvingChainIndex = 1;
        ClientCard tally = ai.OnSelectCard(new[] { DeckCard(Id.Regulus), DeckCard(Id.Tally), DeckCard(Id.SpringKitt) },
            1, 1, HintMsg.AddToHand, false).Single();
        Check(tally.Id == Id.Tally, "Find Tally after Magia's response");
        duel.AddCard(CardLocation.Hand, tally, 0, bot.Hand.Count, tally.Position, tally.Id);
        ai.OnMove(tally, 0, (int)CardLocation.Deck, 0, (int)CardLocation.Hand);
        ai.OnChainSolved(1);
        FinishChain();
        if (scenario == "attach") return;
        menu = Menu();
        OfferHandEffect(menu, Id.Tally, Id.Tally * 16);
        Check(ai.OnSelectIdleCmd(menu).Action == Action.Activate && ai.OnSelectYesNo(Id.Tally * 16 + 1)
            && ai.OnSelectCard(new[] { merry }, 1, 1, HintMsg.RemoveXyz, false).Single() == merry,
            "Pay Tally with the lone Merry after Magia stopped the attachment");
        champion.RawOverlays.Clear();
        duel.AddCard(CardLocation.Grave, merry, 0, bot.Graveyard.Count, merry.Position, merry.Id);
        ClientCard kitt = ReviveSpringans(scenario, body, champion, magia);
        if (discard) Check(bot.HasInHand(Id.Booty), "Retain Booty through the interrupted attachment and both summons");
        if (material == Id.Captain) return;
        menu = Menu();
        OfferExtra(menu, bot.ExtraDeck.First(c => c.Id == Id.Merrymaker));
        OfferExtra(menu, bot.ExtraDeck.Single(c => c.Id == Id.GungHo));
        MainPhaseAction move = ai.OnSelectIdleCmd(menu);
        Check(move.Action == Action.SpSummon && move.Index == 1
            && ai.OnSelectCard(new[] { kitt, body }, 2, 2, HintMsg.XyzMaterial, false).Distinct().Count() == 2,
            "Use Kitt and the revived " + body.Name + " for Gung-Ho after Magia");
    }

    private static void TyrantBattle(string scenario)
    {
        const int tyrantId = 11443677, whiteDragon = 89631139, sifrId = 26268488, majestyId = 43219114;
        Start(2);
        ClientField enemy = duel.Fields[1];
        ClientCard tyrant = Opponent(tyrantId, 0);
        ClientCard sifr = scenario == "no Sifr" ? null : Opponent(sifrId, 1, true);
        ClientCard ultimate = Opponent(89604813, 2, true);
        bool grave = scenario == "grave" || scenario == "pass";
        ClientCard safer = scenario == "pass" ? null
            : Opponent(grave || scenario == "unknown" ? Id.Dragite : whiteDragon, 3, true);
        if (grave) duel.AddCard(CardLocation.Grave, whiteDragon, 1, 0, (int)CardPosition.FaceUpAttack);
        if (scenario == "unknown") duel.AddCard(CardLocation.Hand, 0, 1, 0, 0);
        if (scenario != "no trap" && scenario != "replay")
            duel.AddCard(CardLocation.Grave, majestyId, 1, enemy.Graveyard.Count, (int)CardPosition.FaceUpAttack);
        if (scenario == "disabled") typeof(ClientCard).GetProperty("Disabled").SetValue(tyrant, 1, null);
        if (scenario == "disabled Sifr") typeof(ClientCard).GetProperty("Disabled").SetValue(sifr, 1, null);
        if (scenario == "Necrovalley") duel.AddCard(CardLocation.SpellZone, Id.Necrovalley, 1, 5, (int)CardPosition.FaceUpAttack);
        if (scenario == "full")
            for (int i = 0; i < 5; i++) duel.AddCard(CardLocation.SpellZone, 0, 1, i, (int)CardPosition.FaceDownDefence);
        if (scenario == "lethal") enemy.LifePoints = 100;
        if (scenario == "survives") enemy.LifePoints = 101;
        if (scenario == "spent" || scenario == "other copy" || scenario == "flip" || scenario == "new turn")
            ResolveSetup(scenario == "other copy" ? Opponent(tyrantId, 4) : tyrant, 0);
        if (scenario == "other copy")
        {
            ClientCard other = enemy.MonsterZone[4];
            duel.RemoveCard(CardLocation.MonsterZone, other, 1, 4);
            duel.AddCard(CardLocation.Grave, other, 1, enemy.Graveyard.Count, other.Position, other.Id);
            ai.OnMove(other, 1, (int)CardLocation.MonsterZone, 1, (int)CardLocation.Grave);
        }
        if (scenario == "flip")
        {
            int before = tyrant.Position;
            tyrant.Position = (int)CardPosition.FaceDownDefence;
            ai.OnPosChange(tyrant, before, tyrant.Position);
            tyrant.Position = before;
            ai.OnPosChange(tyrant, (int)CardPosition.FaceDownDefence, before);
        }
        if (scenario == "new turn")
        {
            duel.Turn = 4;
            ai.OnNewTurn();
        }
        duel.AddCard(CardLocation.SpellZone, Id.Golgonda, 0, 5, (int)CardPosition.FaceUpAttack);
        ClientCard gung = Body(Id.GungHo, 1);
        typeof(ClientCard).GetProperty("Attack").SetValue(gung, gung.Attack + 1000, null);
        duel.Phase = DuelPhase.BattleStep;
        ai.OnNewPhase();
        duel.BattlePhase.CanMainPhaseTwo = true;
        if (scenario == "stock" || scenario == "reversed")
        {
            duel.BattlePhase.AttackableCards.Add(Body(Id.Champion, 0));
            duel.BattlePhase.AttackableCards.Add(Body(Id.Regulus, 2));
        }
        duel.BattlePhase.AttackableCards.Add(gung);
        for (int i = 0; i < duel.BattlePhase.AttackableCards.Count; i++)
            duel.BattlePhase.AttackableCards[i].ActionIndex[(int)BattlePhaseAction.BattleAction.Attack] = i;
        BattlePhaseAction attack = ai.OnSelectBattleCmd(duel.BattlePhase);
        if (scenario == "pass")
        {
            Check(attack.Action == BattlePhaseAction.BattleAction.ToMainPhaseTwo,
                "Pass when the only winning attack would let Tyrant set Majesty");
            return;
        }
        Check(attack.Action == BattlePhaseAction.BattleAction.Attack && duel.BattlePhase.AttackableCards[attack.Index] == gung,
            "Lead with Golgonda's 3500 ATK Gung-Ho, " + scenario);
        if (scenario == "replay") duel.AddCard(CardLocation.Grave, majestyId, 1, 0, (int)CardPosition.FaceUpAttack);
        if (scenario == "cancel" || scenario == "mandatory")
        {
            var forced = ai.OnSelectCard(new[] { tyrant }, 1, 1, HintMsg.AttackTarget, scenario == "cancel");
            if (scenario == "mandatory") Check(forced.Single() == tyrant, "Respect the only mandatory attack target");
            else Check(forced.Count == 0 && ai.OnSelectBattleCmd(duel.BattlePhase).Action == BattlePhaseAction.BattleAction.ToMainPhaseTwo,
                "Cancel the newly restricted attack once without retrying it");
            return;
        }
        bool avoid = scenario == "stock" || scenario == "reversed" || scenario == "survives" || scenario == "grave"
            || scenario == "other copy" || scenario == "flip" || scenario == "new turn" || scenario == "replay";
        var offers = new[] { tyrant, ultimate, sifr, safer }.Where(c => c != null).ToList();
        if (scenario == "reversed") offers.Reverse();
        Check(ai.OnSelectCard(offers, 1, 1, HintMsg.AttackTarget, true).Single() == (avoid ? safer : tyrant),
            (avoid ? "Avoid resetting Majesty" : "Keep the winning attack on Tyrant") + ", " + scenario);
        if (scenario != "stock") return;
        duel.BattlePhase.AttackableCards.Remove(gung);
        gung.Attacked = true;
        Check(ai.OnSelectBattleCmd(duel.BattlePhase).Action == BattlePhaseAction.BattleAction.Attack
            && ai.OnSelectCard(offers, 1, 1, HintMsg.AttackTarget, true).Single() == safer,
            "Follow up on the same 2500 DEF Blue-Eyes after Sifr protected it once");
    }

    private static void GolgondaAfterZexal(string scenario)
    {
        // Zexal detached Gung-Ho, then left by effect. Champion, Gung-Ho
        // and Golgonda can all trigger on the following Draw Phase chain.
        Start(3, Id.Golgonda, Id.Fraktall);
        duel.Phase = DuelPhase.Draw;
        OpposingMain();
        ClientCard field = LeaveHand(Id.Golgonda, CardLocation.SpellZone, 5);
        ClientCard champion = Body(Id.Champion, 0);
        ClientCard gung = ExtraGrave(Id.GungHo);
        ExtraGrave(Id.Zexal);
        ExtraGrave(Id.Broadbull);
        ClientCard ultimate = Opponent(89604813, 3);
        typeof(ClientCard).GetProperty("Attack").SetValue(ultimate, 4500, null);
        ClientCard sifr = scenario == "sole" ? null : Opponent(Id.Sifr, 1);
        ClientCard tyrant = scenario == "sole" || scenario == "no Tyrant" ? null : Opponent(Id.Tyrant, 2);
        if (scenario != "no trap") duel.AddCard(CardLocation.Grave, Id.Majesty, 1, 0, (int)CardPosition.FaceUpAttack);
        if (scenario == "unknown") duel.AddCard(CardLocation.Hand, 0, 1, 0, 0);
        else duel.AddCard(CardLocation.Grave, Id.BlueEyes, 1, duel.Fields[1].Graveyard.Count, (int)CardPosition.FaceUpAttack);
        if (scenario == "spent") ResolveSetup(tyrant, 0);
        var offers = new[] { sifr, tyrant, ultimate }.Where(c => c != null).ToList();
        if (scenario == "reversed") offers.Reverse();
        if (scenario != "no removal")
        {
            Check(ChainOffer(champion, 2), "Accept Champion's pending removal, " + scenario);
            BeginLink(champion, Id.Champion * 16 + 2);
            Check(ai.OnSelectCard(offers.Concat(new[] { champion, field }).ToList(), 1, 1, HintMsg.Target, false).Single() == ultimate,
                "Reserve Champion for the boosted Ultimate Spirit Dragon");
            duel.CurrentChainInfo.Last().Targets.Add(ultimate);
            duel.ChainTargets.Add(ultimate);
        }
        Check(ChainOffer(gung, 0), "Retain the intervening Gung-Ho trigger");
        BeginLink(gung, Id.GungHo * 16);
        Check(ChainOffer(field, 1), "Accept Golgonda's attack restriction, " + scenario);
        BeginLink(field, Id.Golgonda * 16 + 1);
        ClientCard expected = scenario == "sole" || scenario == "no removal" ? ultimate
            : scenario == "stock" || scenario == "reversed" ? tyrant : sifr;
        ClientCard target = ai.OnSelectCard(offers, 1, 1, HintMsg.Faceup, false).Single();
        Check(target == expected && !ai.HaveSelectedCards(), "Use Golgonda on " + expected.Name + ", " + scenario);
        if (scenario != "stock") return;
        duel.CurrentChainInfo.Last().Targets.Add(target);
        duel.SolvingChainIndex = 3;
        ai.OnChainSolved(3);
        duel.SolvingChainIndex = 2;
        ClientCard captain = DeckCard(Id.Captain);
        Check(ai.OnSelectCard(new[] { captain }, 1, 1, HintMsg.SpSummon, false).Single() == captain,
            "Resolve Gung-Ho's Captain summon independently of both targets");
        duel.AddCard(CardLocation.MonsterZone, captain, 0, 1, captain.Position, captain.Id);
        ai.OnChainSolved(2);
        duel.SolvingChainIndex = 1;
        Check(ai.OnSelectOption(new[] { Id.Champion * 16 + 3, Id.Champion * 16 + 4 }) == 1
            && duel.CurrentChainInfo[0].Targets.Single() == ultimate && !ai.HaveSelectedCards(),
            "Keep Champion's original return-to-hand option on Ultimate");
        ai.OnChainSolved(1);
        FinishChain();
    }

    private static void TallyRecovery()
    {
        foreach (int loaded in new[] { 1, 2, 0 })
        {
            Start(3, Id.Tally);
            ClientCard spell = LeaveHand(Id.Tally, CardLocation.Grave);
            ClientCard champion = Body(Id.Champion, 0);
            ClientCard enemy = Opponent(loaded == 2 ? Id.Drident : Id.Fraktall, 1);
            if (loaded == 1) champion.RawOverlays.Add(Id.Merrymaker);
            if (loaded == 2) enemy.RawOverlays.Add(Id.Ratpier);
            if (loaded == 0)
            {
                // No legal activation in this state. Check the predicate without offering a packet.
                ai.Executor.SetCard(ExecutorType.Activate, spell, Id.Tally * 16 + 3);
                MethodInfo predicate = ai.Executor.GetType().GetMethod("TallyEffect", BindingFlags.NonPublic | BindingFlags.Instance);
                Check(!(bool)predicate.Invoke(ai.Executor, null), "Do not count a spent Champion as a Tally recovery target");
                continue;
            }
            MainPhase menu = Menu();
            OfferEffect(menu, spell, Id.Tally * 16 + 3);
            Check(ai.OnSelectIdleCmd(menu).Action == Action.Activate, loaded == 2
                ? "Recover Tally by detaching an opposing Xyz material"
                : "Recover Tally and enable the Champion detach trigger");
        }
    }

    private static void OpposingMain()
    {
        duel.Player = 1;
        ai.OnNewTurn();
        ai.OnNewPhase();
    }

    private static void PreserveZexal(int count, bool targeted)
    {
        Start(2, Id.Hammer, Id.Nervall, Id.Kitt, Id.SpringKitt, Id.Fraktall);
        OpposingMain();
        ClientCard hammer = LeaveHand(Id.Hammer, CardLocation.SpellZone);
        hammer.Position = (int)CardPosition.FaceDownDefence;
        foreach (int id in new[] { Id.Nervall, Id.Kitt, Id.SpringKitt, Id.Fraktall })
            LeaveHand(id, CardLocation.Grave);
        ClientCard zexal = Body(Id.Zexal, 0);
        zexal.RawOverlays.Add(Id.Twins);
        ClientCard captain = Body(Id.Captain, 1);
        ClientCard drident = Body(Id.Drident, 2);
        drident.RawOverlays.Add(Id.Ratpier);
        ClientCard martyr = Opponent(59138498, 0);
        if (count > 1) Opponent(Id.Fraktall, 1);
        BeginLink(martyr, martyr.Id * 16);
        zexal.RawOverlays.Clear();
        BeginLink(zexal, Id.Zexal * 16 + 1);
        if (targeted)
        {
            ClientCard removal = Make(5318639, CardLocation.SpellZone);
            UpdateStats(removal);
            removal.Controller = 1;
            duel.Fields[1].SpellZone[0] = removal;
            BeginLink(removal, 0);
            duel.ChainTargets.Add(hammer);
            duel.LastChainTargets.Add(hammer);
        }
        Check(ChainOffer(hammer, 0) == (targeted || count > 1),
            "Preserve Hammer during a Zexal steal unless targeted or another enemy remains");
        if (targeted) return;
        Check(ChainOffer(captain, 1) == (count > 1), "Captain leaves the last monster for Zexal");
        Check(ChainOffer(drident, 0) == (count > 1), "Drident leaves the last monster for Zexal");
    }

    private static void PreserveRemoval(bool championFirst, int count)
    {
        Start(2);
        OpposingMain();
        ClientCard champion = Body(Id.Champion, 0);
        ClientCard shuraig = Body(Id.Shuraig, 1);
        ClientCard backrow = Make(Id.Tenki, CardLocation.SpellZone);
        UpdateStats(backrow);
        backrow.Controller = 1;
        duel.Fields[1].SpellZone[0] = backrow;
        if (count > 1) Opponent(Id.Fraktall, 0);
        if (championFirst)
        {
            BeginLink(champion, Id.Champion * 16 + 2);
            duel.ChainTargets.Add(backrow);
            Check(ChainOffer(shuraig, 0) == (count > 1), "Shuraig avoids competing with Champion for the last opposing card");
        }
        else
        {
            BeginLink(shuraig, Id.Shuraig * 16);
            Check(ChainOffer(champion, 2) == (count > 1), "Champion leaves the last opposing card for Shuraig");
        }
    }

    private static void DridentTiming(int id, bool worthwhile)
    {
        Start(2);
        OpposingMain();
        ClientCard drident = Body(Id.Drident, 0);
        drident.RawOverlays.Add(Id.Ratpier);
        if (id == 0)
            Opponent(Id.Fraktall, 0);
        else
        {
            ClientCard spell = Make(id, CardLocation.SpellZone);
            UpdateStats(spell);
            spell.Controller = 1;
            duel.Fields[1].SpellZone[0] = spell;
            BeginLink(spell);
        }
        Check(ChainOffer(drident, 0) == worthwhile, "Drident checks whether the face-up card will stay on the field " + id);
    }

    private static void InterruptionTiming()
    {
        PreserveZexal(1, false);
        PreserveZexal(1, true);
        PreserveZexal(2, false);
        PreserveRemoval(false, 1);
        PreserveRemoval(false, 2);
        PreserveRemoval(true, 1);
        PreserveRemoval(true, 2);
        DridentTiming(56465981, false);
        DridentTiming(Id.Tenki, true);
        DridentTiming(0, true);
    }

    private static void ElfRoom(int empty, bool stealing, bool reserveHammer)
    {
        Start(2, Id.Hammer, Id.Nervall, Id.Kitt, Id.SpringKitt);
        OpposingMain();
        ClientCard elf = Body(Id.Elf, 5);
        ClientCard zexal = Body(Id.Zexal, 1);
        Body(Id.Champion, 2);
        Body(Id.Regulus, 3);
        if (empty == 1) Body(Id.Captain, 4);
        ClientCard ferrijit = Make(Id.Ferrijit, CardLocation.Grave);
        UpdateStats(ferrijit);
        bot.Graveyard.Add(ferrijit);
        if (reserveHammer)
        {
            LeaveHand(Id.Hammer, CardLocation.SpellZone).Position = (int)CardPosition.FaceDownDefence;
            foreach (int id in new[] { Id.Nervall, Id.Kitt, Id.SpringKitt })
                LeaveHand(id, CardLocation.Grave);
        }
        ClientCard martyr = Opponent(59138498, 0);
        BeginLink(martyr, martyr.Id * 16);
        if (stealing) BeginLink(zexal, Id.Zexal * 16 + 1);
        bool room = empty > (stealing ? 1 : 0) + (reserveHammer ? 1 : 0);
        Check(ChainOffer(elf, 0) == room,
            "Elf reserves main zones for pending Zexal and a live Hammer, empty " + empty
            + ", stealing " + stealing + ", Hammer " + reserveHammer);
    }

    private static void DistinctRemoval(int pending, int monsters)
    {
        Start(2);
        OpposingMain();
        ClientCard champion = Body(Id.Champion, 0);
        champion.RawOverlays.Add(Id.Merrymaker);
        ClientCard shuraig = Body(Id.Shuraig, 1);
        ClientCard captain = Body(Id.Captain, 2);
        ClientCard drident = Body(Id.Drident, 3);
        drident.RawOverlays.Add(Id.Ratpier);
        ClientCard high = Opponent(Id.Regulus, 0);
        ClientCard low = monsters == 2 ? Opponent(Id.Kitt, 1) : null;
        if (pending != Id.Champion)
            BeginLink(shuraig, Id.Shuraig * 16);
        if (pending != Id.Shuraig)
        {
            BeginLink(champion, Id.Champion * 16 + 2);
            duel.CurrentChainInfo.Last().Targets.Add(high);
            duel.ChainTargets.Add(high);
            duel.LastChainTargets.Add(high);
        }
        bool spare = monsters == 2 && pending != 0;
        Check(ChainOffer(drident, 0) == spare, "Drident counts removal already committed " + pending + " vs " + monsters);
        Check(ChainOffer(captain, 1) == spare, "Captain counts removal already committed " + pending + " vs " + monsters);
        if (!spare || pending != Id.Champion) return;
        BeginLink(captain, Id.Captain * 16 + 1);
        Check(ai.OnSelectCard(new[] { high, low }, 1, 1, HintMsg.Destroy, false).Single() == low,
            "Captain takes the other face-up monster instead of Champion's stronger target");
    }

    private static void ZexalAndBackrow()
    {
        Start(2);
        OpposingMain();
        ClientCard zexal = Body(Id.Zexal, 0);
        ClientCard drident = Body(Id.Drident, 1);
        drident.RawOverlays.Add(Id.Ratpier);
        ClientCard enemy = Opponent(59138498, 0);
        ClientCard spell = Make(Id.Tenki, CardLocation.SpellZone);
        UpdateStats(spell);
        spell.Controller = 1;
        duel.Fields[1].SpellZone[0] = spell;
        BeginLink(enemy, enemy.Id * 16);
        BeginLink(zexal, Id.Zexal * 16 + 1);
        Check(ChainOffer(drident, 0), "Allow destruction of a persistent spell during Zexal");
        BeginLink(drident, Id.Drident * 16);
        Check(ai.OnSelectCard(new[] { enemy, spell }, 1, 1, HintMsg.Destroy, false).Single() == spell,
            "Destroy the continuous spell and leave the lone monster for Zexal");
    }

    private static void ReserveInteractions()
    {
        ElfRoom(1, true, false);
        ElfRoom(1, false, false);
        ElfRoom(2, true, false);
        ElfRoom(2, true, true);
        DistinctRemoval(Id.Champion, 1);
        DistinctRemoval(Id.Shuraig, 1);
        DistinctRemoval(Id.Champion, 2);
        DistinctRemoval(0, 2);
        ZexalAndBackrow();
        BearbrummDiscard(true, false);
        BearbrummDiscard(false, true);
        BearbrummDiscard(false, false);
        BearbrummDiscard(true, true);
    }


    private static void BearbrummDiscard(bool tally, bool hammer)
    {
        int first = tally ? Id.Tally : Id.Hammer;
        int second = hammer ? Id.Hammer : Id.Tally;
        int[] hand = tally && hammer
            ? new[] { first, second, first, second, Id.AshBlossomJoyousSpring }
            : new[] { first, second, Id.InfiniteImpermanence, Id.AshBlossomJoyousSpring };
        Start(1, hand);
        ClientCard bear = Body(Id.Bearbrumm, 5);
        bot.Banished.Add(Make(Id.Fraktall, CardLocation.Removed));
        BeginLink(bear, Id.Bearbrumm * 16);
        var offered = bot.Hand.AsEnumerable().Reverse().ToArray();
        var picks = ai.OnSelectCard(offered, 2, 2, HintMsg.Discard, false);
        var expected = new[] { tally ? Id.Tally : hammer ? Id.Hammer : Id.AshBlossomJoyousSpring,
            tally && hammer ? Id.Hammer : Id.InfiniteImpermanence };
        Check(picks.Count == 2 && picks.Distinct().Count() == 2 && picks.All(offered.Contains)
            && picks.Select(c => c.Id).OrderBy(id => id).SequenceEqual(expected.OrderBy(id => id)),
            "Bearbrumm retains singletons and spends duplicate Tally " + tally + " and Hammer " + hammer);
    }

    private static void ResolveShuraig(bool lowerChampion, bool onlyTarget)
    {
        Start(2);
        OpposingMain();
        ClientCard champion = Body(Id.Champion, 0);
        ClientCard shuraig = Body(Id.Shuraig, 1);
        ClientCard high = Opponent(Id.Regulus, 0);
        ClientCard low = Opponent(Id.Kitt, 1);
        if (!lowerChampion) BeginLink(shuraig, Id.Shuraig * 16);
        BeginLink(champion, Id.Champion * 16 + 2);
        duel.CurrentChainInfo.Last().Targets.Add(high);
        duel.ChainTargets.Add(high);
        if (lowerChampion) BeginLink(shuraig, Id.Shuraig * 16);
        if (!lowerChampion) duel.NegatedChainIndexList.Add(2);
        duel.SolvingChainIndex = lowerChampion ? 2 : 1;
        if (onlyTarget) duel.Fields[1].MonsterZone[1] = null;
        var offers = onlyTarget ? new[] { high, champion, shuraig } : new[] { high, low, champion, shuraig };
        var chosen = ai.OnSelectCard(offers, 1, 1, HintMsg.Remove, false).Single();
        Check(chosen == (lowerChampion && !onlyTarget ? low : high),
            "Shuraig avoids only unresolved lower links and can still banish the last opposing card");
    }

    private static ClientCard ExtraGrave(int id)
    {
        ClientCard card = bot.ExtraDeck.First(c => c.Id == id);
        bot.ExtraDeck.Remove(card);
        card.Location = CardLocation.Grave;
        bot.Graveyard.Add(card);
        return card;
    }

    private static void FollowUpRoom(bool testElf, bool hammer, bool gung)
    {
        Start(2, Id.Hammer, Id.Nervall, Id.Kitt, Id.SpringKitt);
        OpposingMain();
        ClientCard elf = Body(Id.Elf, 5);
        ClientCard zexal = Body(Id.Zexal, 1);
        ClientCard champion = Body(Id.Champion, 2);
        ClientCard enemy = Opponent(59138498, 0);
        ClientCard twins = ExtraGrave(Id.Twins);
        ExtraGrave(Id.Ferrijit);
        ExtraGrave(Id.Merrymaker);
        ClientCard rank = ExtraGrave(Id.GungHo);
        ClientCard trap = null;
        if (hammer)
        {
            trap = LeaveHand(Id.Hammer, CardLocation.SpellZone);
            trap.Position = (int)CardPosition.FaceDownDefence;
            foreach (int id in new[] { Id.Nervall, Id.Kitt, Id.SpringKitt })
                LeaveHand(id, CardLocation.Grave);
        }
        if (testElf)
        {
            BeginLink(enemy, enemy.Id * 16);
            BeginLink(zexal, Id.Zexal * 16 + 1);
            Check(ChainOffer(elf, 0) == !hammer, "Elf accounts for Zexal and the detached Twins before taking Hammer's space");
            return;
        }
        Body(Id.Regulus, 3);
        Body(Id.Ratpier, 4);
        if (gung) BeginLink(rank, Id.GungHo * 16);
        Check(ChainOffer(twins, 1) == (!hammer && !gung), "Twins leaves one zone for Gung-Ho or a live Hammer");
        if (hammer)
        {
            FinishChain();
            BeginLink(champion, Id.Champion * 16 + 2);
            duel.CurrentChainInfo.Last().Targets.Add(enemy);
            duel.ChainTargets.Add(enemy);
            Check(!ChainOffer(trap, 0), "Hammer waits when Champion claims the only opposing card");
        }
    }

    private static void WatchBattle(string condition, int life)
    {
        Start(7, Id.Kitt, Id.Watch, Id.Golgonda, Id.Tally, Id.Hammer);
        ClientCard field = LeaveHand(Id.Golgonda, CardLocation.SpellZone, 5);
        ClientCard tally = LeaveHand(Id.Tally, CardLocation.SpellZone);
        tally.Position = (int)CardPosition.FaceDownDefence;
        LeaveHand(Id.Hammer, CardLocation.SpellZone, 1).Position = (int)CardPosition.FaceDownDefence;
        ClientCard champion = Body(Id.Champion, 0);
        ClientCard enemy = Opponent(20001443, 0, condition == "defense");
        if (condition == "hidden")
        {
            enemy = new ClientCard(0, CardLocation.MonsterZone, 0, (int)CardPosition.FaceDownDefence) { Controller = 1 };
            duel.Fields[1].MonsterZone[0] = enemy;
        }
        if (condition == "Droll")
        {
            ClientCard droll = Make(94145021, CardLocation.Grave);
            droll.Controller = 1;
            duel.Fields[1].Graveyard.Add(droll);
            BeginLink(droll);
            duel.SolvingChainIndex = 1;
            ai.OnChainSolved(1);
            FinishChain();
        }
        if (condition == "last Rockey")
        {
            bot.SetInitialDeck(new[] { NamedCard.Get(Id.Rockey), NamedCard.Get(Id.Golgonda) });
            while (bot.Deck.Count > 2) bot.Deck.RemoveAt(bot.Deck.Count - 1);
        }
        duel.Fields[1].LifePoints = life;
        var menu = Menu();
        OfferEffect(menu, field, Id.Golgonda * 16);
        OfferHandEffect(menu, Id.Watch);
        OfferEffect(menu, tally, Id.Tally * 16);
        if (condition != "spent normal") Normal(menu, Id.Kitt);
        if (condition != "lethal")
        {
            // A different nonlethal search may still be useful. Isolate the finish predicate.
            ai.Executor.SetCard(ExecutorType.Activate, bot.Hand.Single(c => c.Id == Id.Watch), 0);
            var predicate = ai.Executor.GetType().GetMethod("WatchFinish", BindingFlags.NonPublic | BindingFlags.Instance);
            Check(predicate != null && !(bool)predicate.Invoke(ai.Executor, null), "Watch does not claim lethal with " + condition);
            return;
        }
        MainPhaseAction move = ai.OnSelectIdleCmd(menu);
        Check(move.Action == Action.Activate && move.Index == 1, "Use Watch before spending the normal summon on Kitt");
        ClientCard watch = LeaveHand(Id.Watch, CardLocation.SpellZone, 2);
        BeginLink(watch);
        duel.SolvingChainIndex = 1;
        Check(ai.OnSelectYesNo(Id.Watch * 16), "Use Watch's alternate effect with Golgonda");
        ClientCard rockey = DeckCard(Id.Rockey);
        Check(ai.OnSelectCard(new[] { DeckCard(Id.Captain), rockey }, 1, 1, HintMsg.AddToHand, false).Single() == rockey,
            "Watch finds Rockey for its 1800 attack");
        duel.AddCard(CardLocation.Hand, rockey, 0, bot.Hand.Count, rockey.Position, rockey.Id);
        ai.OnMove(rockey, 0, (int)CardLocation.Deck, 0, (int)CardLocation.Hand);
        ClientCard captain = DeckCard(Id.Captain);
        Check(ai.OnSelectCard(new[] { DeckCard(Id.Brothers), captain }, 1, 1, HintMsg.ToGrave, false).Single() == captain,
            "Send Captain after adding Rockey");
        duel.AddCard(CardLocation.Grave, captain, 0, bot.Graveyard.Count, captain.Position, captain.Id);
        ai.OnMove(captain, 0, (int)CardLocation.Deck, 0, (int)CardLocation.Grave);
        ai.OnChainSolved(1);
        FinishChain();
        menu = Menu();
        Normal(menu, Id.Kitt, Id.Rockey);
        OfferEffect(menu, tally, Id.Tally * 16);
        move = ai.OnSelectIdleCmd(menu);
        Check(move.Action == Action.Summon && move.Index == 1, "Spend the normal summon on Rockey");
        rockey = LeaveHand(Id.Rockey, CardLocation.MonsterZone, 1);
        duel.SummoningCards.Add(rockey);
        duel.LastSummonPlayer = 0;
        ai.OnSummoning();
        duel.SummoningCards.Clear();
        menu = Menu();
        OfferEffect(menu, tally, Id.Tally * 16);
        Check(ai.OnSelectIdleCmd(menu).Action == Action.ToBattlePhase, "Enter battle through a lone attack-position Mo Ye");
        duel.Phase = DuelPhase.BattleStep;
        ai.OnNewPhase();
        duel.BattlePhase.CanMainPhaseTwo = true;
        champion.ActionIndex[1] = 0;
        rockey.ActionIndex[1] = 1;
        duel.BattlePhase.AttackableCards.Add(champion);
        duel.BattlePhase.AttackableCards.Add(rockey);
        BattlePhaseAction attack = ai.OnSelectBattleCmd(duel.BattlePhase);
        var target = ai.OnSelectCard(new[] { enemy }, 1, 1, HintMsg.AttackTarget, true);
        Check(attack.Action == BattlePhaseAction.BattleAction.Attack && target.Single() == enemy,
            "Use the offered blocker as the first attack target");
        ClientCard attacker = attack.Index == 0 ? champion : rockey;
        ClientCard direct = attack.Index == 0 ? rockey : champion;
        Check(attacker.Attack > enemy.Attack, "First attacker clears Mo Ye");
        duel.Fields[1].LifePoints -= attacker.Attack - enemy.Attack;
        duel.Fields[1].MonsterZone[0] = null;
        duel.BattlePhase.AttackableCards.Remove(attacker);
        direct.CanDirectAttack = true;
        direct.ActionIndex[1] = 0;
        attack = ai.OnSelectBattleCmd(duel.BattlePhase);
        Check(attack.Action == BattlePhaseAction.BattleAction.Attack && attack.Index == 0
            && direct.Attack >= duel.Fields[1].LifePoints, "Finish with the remaining direct attacker");
    }

    private static void LateDecisions()
    {
        ResolveShuraig(true, false);
        ResolveShuraig(true, true);
        ResolveShuraig(false, false);
        FollowUpRoom(true, true, false);
        FollowUpRoom(true, false, false);
        FollowUpRoom(false, true, false);
        FollowUpRoom(false, false, true);
        FollowUpRoom(false, false, false);
        WatchBattle("lethal", 1900);
        WatchBattle("lethal", 2900);
        WatchBattle("insufficient damage", 2901);
        foreach (string condition in new[] { "defense", "hidden", "Droll", "spent normal", "last Rockey" })
            WatchBattle(condition, 1900);
    }

    private static void ChampionDuringBanish(bool search)
    {
        Start(3);
        ClientCard champion = Body(Id.Champion, 0);
        champion.RawOverlays.Add(Id.Merrymaker);
        ClientCard drident = Body(Id.Drident, 1);
        drident.RawOverlays.Add(Id.Broadbull);
        ClientCard arise = Opponent(48626373, 0);
        BeginLink(champion, Id.Champion * 16 + (search ? 1 : 2));
        if (!search)
        {
            duel.CurrentChainInfo.Last().Targets.Add(arise);
            duel.ChainTargets.Add(arise);
        }
        BeginLink(arise, arise.Id * 16 + 2);
        duel.CurrentChainInfo.Last().Targets.Add(drident);
        duel.ChainTargets.Add(drident);
        duel.LastChainTargets.Add(drident);
        Check(ChainOffer(drident, 0) == search, search
            ? "Drident can destroy Arise-Heart while Champion is only searching"
            : "Champion's removal already targets the sole Arise-Heart");
        if (!search) return;
        BeginLink(drident, Id.Drident * 16);
        Check(ai.OnSelectCard(new[] { champion, drident, arise }, 1, 1, HintMsg.Destroy, false).Single() == arise,
            "Drident spends its intervention on the opposing chain link");
    }

    private static void HammerReservation(int count, int enemies)
    {
        Start(2, Id.Hammer, Id.Nervall, Id.Kitt, Id.SpringKitt, Id.Fraktall);
        OpposingMain();
        ClientCard hammer = LeaveHand(Id.Hammer, CardLocation.SpellZone);
        hammer.Position = (int)CardPosition.FaceDownDefence;
        foreach (int id in new[] { Id.Nervall, Id.Kitt, Id.SpringKitt, Id.Fraktall }.Take(count))
            LeaveHand(id, CardLocation.Grave);
        ClientCard captain = Body(Id.Captain, 0);
        ClientCard drident = Body(Id.Drident, 1);
        drident.RawOverlays.Add(Id.Ratpier);
        Opponent(Id.Fraktall, 1);
        if (enemies == 2) Opponent(Id.Nervall, 0);
        if (count < 4)
        {
            duel.Phase = DuelPhase.End;
            ai.OnNewPhase();
        }
        Check(ChainOffer(hammer, 0), "Hammer commits with the required Tri-Brigade fuel " + count);
        hammer.Position = (int)CardPosition.FaceUpAttack;
        BeginLink(hammer, Id.Hammer * 16);
        foreach (ClientCard material in bot.Graveyard.ToList())
        {
            bot.Graveyard.Remove(material);
            material.Location = CardLocation.Removed;
            bot.Banished.Add(material);
            ai.OnMove(material, 0, (int)CardLocation.Grave, 0, (int)CardLocation.Removed);
        }
        bool spare = count < 4 || enemies > 1;
        Check(ChainOffer(captain, 1) == spare, "Captain checks the paid Hammer link for a pending Shuraig");
        Check(ChainOffer(drident, 0) == spare, "Drident checks the paid Hammer link for a pending Shuraig");
        FinishChain();
        Check(ChainOffer(captain, 1), "Captain is available again after the Hammer chain ends");
    }

    private static void PendingResponses()
    {
        ChampionDuringBanish(true);
        ChampionDuringBanish(false);
        HammerReservation(4, 1);
        HammerReservation(4, 2);
        HammerReservation(2, 1);
    }

    private static void ResolveImperm(int player, int slot, bool hint, bool negated)
    {
        ClientCard spell = Make(Id.InfiniteImpermanence, CardLocation.SpellZone);
        UpdateStats(spell);
        spell.Sequence = slot;
        spell.Controller = player;
        duel.Fields[player].SpellZone[slot] = spell;
        BeginLink(spell);
        duel.CurrentChainInfo.Last().Targets.Add(duel.Fields[1 - player].MonsterZone[0]);
        duel.SolvingChainIndex = 1;
        if (negated) duel.NegatedChainIndexList.Add(1);
        if (hint) ai.OnHintZone(player, 0x100 << slot);
        ai.OnChainSolved(1);
        FinishChain();
        duel.Fields[player].SpellZone[slot] = null;
        spell.Location = CardLocation.Grave;
        duel.Fields[player].Graveyard.Add(spell);
        ai.OnMove(spell, player, (int)CardLocation.SpellZone, player, (int)CardLocation.Grave);
    }

    private static void ColumnChoices()
    {
        foreach (int side in new[] { 0, 1 })
        {
            for (int i = 0; i < 5; i++)
            {
                Start(3);
                Body(Id.Fraktall, 0);
                Opponent(Id.Fraktall, 0);
                ResolveImperm(side, i, true, false);
                int local = side == 0 ? i : 4 - i;
                int unsafeBit = 1 << local;
                int other = 1 << ((local + 1) % 5);
                uint mask = (uint)((unsafeBit | other) << 8);
                Check(ai.Executor.OnSelectPlace(Id.Tally, 0, CardLocation.SpellZone, 31) == (31 & ~unsafeBit),
                    "Translate resolved Impermanence to our spell columns " + side + " slot " + i);
                ai.SelectPlace(unsafeBit);
                Check(ai.OnSelectPlace(Id.Tally, 1, mask) == (uint)(other << 8),
                    "GameAI intersects the Tally offer with a safe spell column before a queued placement");
                Check(ai.OnSelectPlace(Id.Watch, 1, mask) == (uint)(other << 8),
                    "The same turn's second spell avoids the same blocked column");
                Check(ai.OnSelectPlace(Id.Tally, 1, (uint)(unsafeBit << 8)) == (uint)(unsafeBit << 8),
                    "A mandatory singleton placement stays inside the offered mask");
                Check(ai.OnSelectPlace(Id.Golgonda, 1, 0x2000u) == 0x2000u
                    && ai.OnSelectPlace(Id.Elf, 1, 0x60u) == 0x20u
                    && ai.OnSelectPlace(Id.Watch, 1, 0x1f000000u) == 0x04000000u,
                    "Do not change field, monster or opposing spell placements");
                duel.Turn++;
                ai.OnNewTurn();
                ai.OnNewPhase();
                Check(ai.OnSelectPlace(Id.Watch, 1, 0x1f00u) == 0x400u
                    && ai.Executor.OnSelectPlace(Id.Watch, 0, CardLocation.SpellZone, 31) == 0,
                    "Turn reset restores normal center preference without stale selection");
            }
        }
        foreach (bool negated in new[] { true, false })
        {
            Start(3);
            Body(Id.Fraktall, 0);
            Opponent(Id.Fraktall, 0);
            ResolveImperm(1, 2, false, negated);
            Check(ai.OnSelectPlace(Id.Watch, 1, 0x1f00u) == 0x400u,
                "Without a zone hint, a negated or hand-activated Impermanence marks no column");
        }
        Start(3);
        Body(Id.Fraktall, 0);
        Opponent(Id.Fraktall, 0);
        ResolveImperm(0, 2, true, false);
        ResolveImperm(1, 3, true, false);
        Check(ai.OnSelectPlace(Id.Tally, 1, 0x1f00u) == 0x800u,
            "Avoid own center and mirrored opposing slot three on the same turn");
        Check(ai.OnSelectPlace(Id.Tally, 1, 0x400u) == 0x400u
            && ai.OnSelectPlace(Id.Tally, 1, 0x1f00u) == 0x800u,
            "Forced placement consumes no later safe choice");
    }

    private static void TallyColumn(string placement)
    {
        Start(3, Id.Tally, Id.Watch, Id.Booty, Id.InfiniteImpermanence, Id.Hammer);
        Body(Id.Fraktall, 0);
        ClientCard champion = Body(Id.Champion, 1);
        champion.RawOverlays.Add(Id.Merrymaker);
        champion.RawOverlays.Add(Id.Rockey);
        ClientCard enemy = Opponent(Id.Drident, 0);
        enemy.RawOverlays.Add(Id.Ratpier);
        ClientCard tally = bot.Hand.First(c => c.Id == Id.Tally);
        if (placement == "grave") tally = LeaveHand(Id.Tally, CardLocation.Grave);
        if (placement == "set" || placement == "safe")
        {
            tally = LeaveHand(Id.Tally, CardLocation.SpellZone, placement == "set" ? 2 : 1);
            tally.Position = (int)CardPosition.FaceDownDefence;
        }
        if (placement == "trapped")
        {
            int[] slots = { 0, 1, 3, 4 };
            int i = 0;
            foreach (int id in new[] { Id.Watch, Id.Booty, Id.InfiniteImpermanence, Id.Hammer })
                LeaveHand(id, CardLocation.SpellZone, slots[i++]).Position = (int)CardPosition.FaceDownDefence;
        }
        ResolveImperm(1, 2, true, false);
        MainPhase menu = Menu();
        OfferEffect(menu, tally, Id.Tally * 16 + (placement == "grave" ? 3 : 0));
        bool expected = placement != "set" && placement != "trapped";
        Check((ai.OnSelectIdleCmd(menu).Action == Action.Activate) == expected,
            "Tally activation checks its actual location and free columns " + placement);
        if (placement == "set")
        {
            BeginLink(tally, Id.Tally * 16);
            Check(!ai.OnSelectYesNo(Id.Tally * 16 + 1), "Avoid optional Tally payment in the blocked column");
        }
    }

    private static void ColumnTiming()
    {
        ColumnChoices();
        foreach (string placement in new[] { "set", "safe", "trapped", "grave" })
            TallyColumn(placement);
    }

    private static void TallyPromptContext(bool blocked, bool chained, bool moved)
    {
        Start(3, Id.Tally, Id.Tally);
        Body(Id.Fraktall, 0);
        ClientCard champion = Body(Id.Champion, 1);
        champion.RawOverlays.Add(Id.Merrymaker);
        champion.RawOverlays.Add(Id.Rockey);
        Opponent(Id.Fraktall, 0);
        ClientCard stale = LeaveHand(Id.Tally, CardLocation.SpellZone, blocked ? 1 : 2);
        stale.Position = (int)CardPosition.FaceDownDefence;
        ResolveImperm(1, 2, true, false);
        ClientCard active = LeaveHand(Id.Tally, CardLocation.SpellZone, blocked ? 2 : 1);
        if (chained) BeginLink(active, Id.Tally * 16);
        if (moved)
        {
            // Isolate snapshot ownership when a live reference no longer has its activation sequence.
            bot.SpellZone[active.Sequence] = null;
            active.Location = CardLocation.Grave;
            active.Sequence = bot.Graveyard.Count;
            bot.Graveyard.Add(active);
        }
        ai.Executor.SetCard(ExecutorType.Activate, stale, Id.Tally * 16);
        bool pay = ai.OnSelectYesNo(Id.Tally * 16 + 1);
        Check(pay == !blocked && !ai.HaveSelectedCards(), "Tally uses its own prompt column despite a stale opposite copy"
            + ", blocked " + blocked + ", chained " + chained + ", moved " + moved);
    }

    private static void TallyPromptOwnership()
    {
        foreach (bool blocked in new[] { true, false })
        {
            TallyPromptContext(blocked, false, false);
            TallyPromptContext(blocked, true, false);
            TallyPromptContext(blocked, true, true);
        }
        Start(3, Id.Tally, Id.Tally);
        Body(Id.Fraktall, 0);
        Body(Id.Champion, 1).RawOverlays.Add(Id.Rockey);
        Opponent(Id.Fraktall, 0);
        ClientCard stale = LeaveHand(Id.Tally, CardLocation.SpellZone, 2);
        stale.Position = (int)CardPosition.FaceDownDefence;
        ResolveImperm(1, 2, true, false);
        ai.Executor.SetCard(ExecutorType.Activate, stale, Id.Tally * 16);
        Check(ai.OnSelectYesNo(Id.Tally * 16 + 1),
            "An early cost without a visible activation does not inherit a stale set Tally's column");
    }

    private static void ResolveSetup(ClientCard card, int offset)
    {
        BeginLink(card, card.Id * 16 + offset);
        duel.SolvingChainIndex = 1;
        ai.OnChainSolved(1);
        FinishChain();
    }

    private static void OfferExtra(MainPhase menu, ClientCard extra)
    {
        extra.ActionIndex[(int)Action.SpSummon] = menu.SpecialSummonableCards.Count;
        menu.SpecialSummonableCards.Add(extra);
    }

    private static void LostBroadbull(string condition, string secondTurn = null)
    {
        bool full = condition == "full";
        bool firstRegulus = condition == "Regulus first";
        bool allowed = full || firstRegulus || condition == "equipped" || condition == "deployed";
        bool defense = secondTurn == "defense";
        bool blocked = secondTurn == "attack" || defense;
        bool lethal = secondTurn == "direct lethal" || secondTurn == "battle lethal";
        if (condition == "no Regulus") Start(1, Id.Tally);
        else Start(secondTurn == null ? 1 : 2, Id.Tally, Id.Regulus);
        ClientCard tally = LeaveHand(Id.Tally, CardLocation.SpellZone);
        ResolveSetup(tally, 0);
        bot.SpellZone[0] = null;
        tally.Location = CardLocation.Grave;
        bot.Graveyard.Add(tally);
        ai.OnMove(tally, 0, (int)CardLocation.SpellZone, 0, (int)CardLocation.Grave);
        ExtraGrave(Id.Drident);
        if (condition != "live Broadbull") ExtraGrave(Id.Broadbull);
        if (condition == "no Zexal") ExtraGrave(Id.Zexal);
        ClientCard firstMerry = ExtraGrave(Id.Merrymaker);
        bot.ExtraDeck.Remove(bot.ExtraDeck.First(c => c.Id == Id.Champion));
        bot.ExtraDeck.Remove(bot.ExtraDeck.First(c => c.Id == Id.GungHo));
        ClientCard champion = Body(Id.Champion, full ? 1 : 3);
        duel.LastSummonPlayer = 0;
        duel.LastSummonedCards.Add(champion);
        ai.OnSpSummoned();
        duel.LastSummonedCards.Clear();
        ClientCard gung = Body(Id.GungHo, full ? 4 : 1);
        duel.LastSummonedCards.Add(gung);
        ai.OnSpSummoned();
        duel.LastSummonedCards.Clear();
        ResolveSetup(gung, 1);
        if (condition == "loaded Gung-Ho") gung.RawOverlays.Add(Id.Brothers);
        ClientCard rockey = Body(condition == "no Rockey" ? Id.Brothers : Id.Rockey, full ? 2 : 4);
        ClientCard kitt = Body(Id.SpringKitt, full ? 0 : 2);
        if (full) Body(Id.Ratpier, 3);
        else if (condition == "first Merry on field")
        {
            bot.Graveyard.Remove(firstMerry);
            Body(Id.Merrymaker, 0);
        }
        else if (!firstRegulus && condition != "no Regulus")
        {
            LeaveHand(Id.Regulus, CardLocation.MonsterZone, 0);
            if (condition == "equipped")
            {
                bot.Graveyard.Remove(firstMerry);
                firstMerry.Location = CardLocation.SpellZone;
                firstMerry.Sequence = 0;
                bot.SpellZone[0] = firstMerry;
            }
        }
        if (condition == "Maxx C" || condition == "Fuwalos")
        {
            ClientCard tax = Make(condition == "Maxx C" ? 23434538 : 42141493, CardLocation.Grave);
            tax.Controller = 1;
            duel.Fields[1].Graveyard.Add(tax);
            ResolveSetup(tax, 0);
        }
        if (condition == "Bear lock") ResolveSetup(ExtraGrave(Id.Bearbrumm), 1);
        if (condition == "Hammer lock") ResolveSetup(Make(Id.Hammer, CardLocation.SpellZone), 0);
        if (secondTurn != null)
        {
            allowed &= blocked || secondTurn == "Main 2";
            if (secondTurn == "Main 2")
            {
                duel.Phase = DuelPhase.Main2;
                ai.OnNewPhase();
            }
            if (blocked || secondTurn == "battle lethal")
                Opponent(defense ? Id.SpiritDragon : 89631139, 0, defense); // Blue-Eyes White Dragon
            if (secondTurn == "weak" || secondTurn == "battle lethal") Opponent(Id.Fraktall, 1);
            if (lethal) duel.Fields[1].LifePoints = 900;
        }
        ClientCard extra = bot.ExtraDeck.Single(c => c.Id == Id.Merrymaker);
        MainPhase menu = Menu();
        if (defense) OfferExtra(menu, extra);
        OfferExtra(menu, bot.ExtraDeck.Single(c => c.Id == Id.Twins));
        if (!defense) OfferExtra(menu, extra);
        if (full)
        {
            OfferExtra(menu, bot.ExtraDeck.Single(c => c.Id == Id.Ferrijit));
            OfferExtra(menu, bot.ExtraDeck.Single(c => c.Id == Id.Tigermortar));
        }
        if (condition == "Bear lock" || condition == "Hammer lock" || condition == "first Merry on field")
        {
            // Isolate the helper for locked summons or an existing Rank 4 that enables Twins instead.
            ai.Executor.SetCard(ExecutorType.SpSummon, extra, 0);
            var predicate = ai.Executor.GetType().GetMethod("RecoveryMerry", BindingFlags.NonPublic | BindingFlags.Instance);
            Check(predicate != null && !(bool)predicate.Invoke(ai.Executor, null), "Reject a second Merrymaker under " + condition);
            return;
        }
        if (firstRegulus)
        {
            OfferHandEffect(menu, Id.Regulus);
            Check(ai.OnSelectIdleCmd(menu).Action == Action.Activate, "Keep Regulus first when a main zone is available");
            ClientCard regulus = bot.Hand.Single(c => c.Id == Id.Regulus);
            ResolveSetup(regulus, 0);
            LeaveHand(Id.Regulus, CardLocation.MonsterZone, 0);
            bot.Graveyard.Remove(firstMerry);
            firstMerry.Location = CardLocation.SpellZone;
            firstMerry.Sequence = 0;
            bot.SpellZone[0] = firstMerry;
            menu = Menu();
            OfferExtra(menu, bot.ExtraDeck.Single(c => c.Id == Id.Twins));
            OfferExtra(menu, extra);
        }
        MainPhaseAction move = ai.OnSelectIdleCmd(menu);
        Check((move.Action == Action.SpSummon && move.Index == extra.ActionIndex[(int)Action.SpSummon]) == allowed
            && (!lethal || move.Action == Action.ToBattlePhase),
            "Second Merrymaker after the interrupted Broadbull line with " + condition
            + (secondTurn == null ? "" : " on turn two, " + secondTurn));
        if (!allowed || move.Action != Action.SpSummon) return;
        var level4 = bot.GetFaceupMonsters().Where(c => c.Level == 4).Reverse().ToArray();
        var pair = ai.OnSelectCard(level4, 2, 2, HintMsg.XyzMaterial, false);
        Check(pair.Count == 2 && pair.Contains(rockey) && pair.Contains(kitt), "Spare Merrymaker takes Rockey and Springans Kitt");
        foreach (var material in pair)
        {
            bot.MonsterZone[material.Sequence] = null;
            material.Location = CardLocation.Overlay;
            ai.OnMove(material, 0, (int)CardLocation.MonsterZone, 0, (int)CardLocation.Overlay);
        }
        bot.ExtraDeck.Remove(extra);
        ClientCard merry = Body(Id.Merrymaker, 2);
        merry.RawOverlays.AddRange(new[] { Id.Rockey, Id.SpringKitt });
        ai.OnMove(merry, 0, (int)CardLocation.Extra, 0, (int)CardLocation.MonsterZone);
        menu = Menu();
        ClientCard zexal = bot.ExtraDeck.Single(c => c.Id == Id.Zexal);
        OfferExtra(menu, zexal);
        if (full) OfferHandEffect(menu, Id.Regulus);
        Check(ai.OnSelectIdleCmd(menu).Action == Action.SpSummon, "Use both Rank 4 monsters for Future Zexal");
        pair = ai.OnSelectCard(new[] { merry, gung }, 2, 2, HintMsg.XyzMaterial, false);
        Check(pair.Count == 2 && pair.Contains(gung) && pair.Contains(merry), "Keep Champion outside the Zexal stack");
        if (!full) return;
        bot.MonsterZone[gung.Sequence] = bot.MonsterZone[merry.Sequence] = null;
        bot.ExtraDeck.Remove(zexal);
        Body(Id.Zexal, 2).RawOverlays.AddRange(new[] { Id.GungHo, Id.Merrymaker });
        menu = Menu();
        OfferHandEffect(menu, Id.Regulus);
        Check(ai.OnSelectIdleCmd(menu).Action == Action.Activate, "The freed zone permits Regulus after Zexal");
        BeginLink(bot.Hand.Single(c => c.Id == Id.Regulus));
        Check(ai.OnSelectCard(new[] { firstMerry }, 1, 1, HintMsg.Equip, false).Single() == firstMerry,
            "Use the first Merrymaker from the grave for Regulus");
    }

    private static void EquippedMerrymaker(string scenario)
    {
        // After Spirit Dragon negated Rockey's attach and left for Azure-Eyes,
        // Gung-Ho supplied Regulus. Kitt revived Rockey and returned to hand.
        Start(2, Id.Hammer, Id.Regulus, Id.Rockey, Id.SpringKitt, Id.Brothers, Id.Tally);
        ClientCard azure = Opponent(40908371, 0, true);
        ClientCard champion = Body(Id.Champion, 3);
        ClientCard gung = Body(Id.GungHo, 1);
        duel.AddCard(CardLocation.SpellZone, Id.Golgonda, 0, 5, (int)CardPosition.FaceUpAttack);
        typeof(ClientCard).GetProperty("Attack").SetValue(gung, gung.Attack + 1000, null);
        ClientCard rockey = LeaveHand(Id.Rockey, CardLocation.MonsterZone, 4);
        rockey.Position = (int)CardPosition.FaceUpDefence;
        ClientCard regulus = LeaveHand(Id.Regulus, CardLocation.MonsterZone, 2);
        ClientCard merry = bot.ExtraDeck.First(c => c.Id == Id.Merrymaker);
        bot.ExtraDeck.Remove(merry);
        duel.AddCard(CardLocation.SpellZone, merry, 0, 2, (int)CardPosition.FaceUpAttack, merry.Id);
        merry.SetEquipTarget(regulus);
        bot.ExtraDeck.Remove(bot.ExtraDeck.Single(c => c.Id == Id.Champion));
        bot.ExtraDeck.Remove(bot.ExtraDeck.Single(c => c.Id == Id.GungHo));
        duel.LastSummonPlayer = 0;
        duel.LastSummonedCards.Add(champion);
        ai.OnSpSummoned();
        duel.LastSummonedCards.Clear();
        duel.LastSummonedCards.Add(gung);
        ai.OnSpSummoned();
        duel.LastSummonedCards.Clear();
        ClientCard tally = LeaveHand(Id.Tally, CardLocation.SpellZone);
        ResolveSetup(tally, 0);
        duel.RemoveCard(CardLocation.SpellZone, tally, 0, 0);
        duel.AddCard(CardLocation.Grave, tally, 0, bot.Graveyard.Count, tally.Position, tally.Id);
        ClientCard kitt = bot.Hand.Single(c => c.Id == Id.SpringKitt);
        if (scenario != "unspent") ResolveSetup(kitt, 0);
        ResolveSetup(gung, 1);
        ResolveSetup(Make(Id.SpringKitt, CardLocation.Grave), 1);
        if (scenario == "only Kitt") LeaveHand(Id.Brothers, CardLocation.Removed);
        if (scenario == "only Brothers") LeaveHand(Id.SpringKitt, CardLocation.Removed);
        if (scenario == "no Zexal") ExtraGrave(Id.Zexal);
        if (scenario == "lost Gung-Ho") bot.MonsterZone[1] = null;
        if (scenario == "live Merry") Body(Id.Merrymaker, 5);
        if (scenario == "Bear lock") ResolveSetup(ExtraGrave(Id.Bearbrumm), 1);
        if (scenario == "Hammer lock") ResolveSetup(Make(Id.Hammer, CardLocation.SpellZone), 0);
        if (scenario == "Maxx C" || scenario == "Fuwalos")
        {
            ClientCard tax = Make(scenario == "Maxx C" ? 23434538 : 42141493, CardLocation.Grave);
            tax.Controller = 1;
            duel.Fields[1].Graveyard.Add(tax);
            ResolveSetup(tax, 0);
        }
        bool recover = scenario == "only Kitt" || scenario == "only Brothers" || scenario == "both";
        MainPhase menu = Menu();
        if (bot.HasInHand(Id.Brothers)) Normal(menu, Id.Brothers);
        if (bot.HasInHand(Id.SpringKitt)) Normal(menu, Id.SpringKitt);
        if (scenario == "unspent") OfferHandEffect(menu, Id.SpringKitt, Id.SpringKitt * 16);
        MainPhaseAction move = ai.OnSelectIdleCmd(menu);
        if (scenario == "unspent")
        {
            Check(move.Action == Action.Activate, "Keep Kitt's unused hand summon ahead of either normal summon");
            return;
        }
        int normal = recover && scenario != "only Brothers" ? Id.SpringKitt : Id.Brothers;
        Check(move.Action == Action.Summon && menu.SummonableCards[move.Index].Id == normal,
            "Choose the normal summon with Merrymaker equipped, " + scenario);
        if (!recover && scenario != "no Zexal" && scenario != "Fuwalos" && scenario != "Maxx C") return;
        ClientCard body = LeaveHand(normal, CardLocation.MonsterZone, 0);
        ai.OnSummoning();
        ClientCard hammer = LeaveHand(Id.Hammer, CardLocation.SpellZone, 1);
        hammer.Position = (int)CardPosition.FaceDownDefence;
        ClientCard bull = bot.ExtraDeck.Single(c => c.Id == Id.Broadbull);
        menu = Menu();
        OfferExtra(menu, bull);
        Check(ai.OnSelectIdleCmd(menu).Action == Action.ToBattlePhase && !ai.HaveSelectedCards(),
            "Keep the normal summon available to attack before Broadbull, " + scenario);
        duel.Phase = DuelPhase.BattleStep;
        ai.OnNewPhase();
        duel.BattlePhase.CanMainPhaseTwo = true;
        foreach (ClientCard attacker in new[] { body, champion, gung, regulus })
        {
            attacker.ActionIndex[(int)BattlePhaseAction.BattleAction.Attack] = duel.BattlePhase.AttackableCards.Count;
            duel.BattlePhase.AttackableCards.Add(attacker);
        }
        BattlePhaseAction attack = ai.OnSelectBattleCmd(duel.BattlePhase);
        Check(attack.Action == BattlePhaseAction.BattleAction.Attack && duel.BattlePhase.AttackableCards[attack.Index] == gung
            && ai.OnSelectCard(new[] { azure }, 1, 1, HintMsg.AttackTarget, true).Single() == azure,
            "Use Golgonda's boosted Gung-Ho to clear Azure-Eyes, " + scenario);
        // Replay the remaining direct attacks before offering the same Xyz in Main 2.
        duel.RemoveCard(CardLocation.MonsterZone, azure, 1, 0);
        body.Attacked = gung.Attacked = regulus.Attacked = champion.Attacked = true;
        duel.Fields[1].LifePoints = 8000 - body.Attack - regulus.Attack - champion.Attack;
        duel.Phase = DuelPhase.Main2;
        ai.OnNewPhase();
        menu = Menu();
        if (scenario != "only Brothers") OfferExtra(menu, bot.ExtraDeck.Single(c => c.Id == Id.Twins));
        OfferExtra(menu, bull);
        move = ai.OnSelectIdleCmd(menu);
        Check((move.Action == Action.SpSummon && move.Index == bull.ActionIndex[(int)Action.SpSummon]) == recover,
            "Recheck the equipped Merrymaker line in Main 2, " + scenario);
        if (!recover) return;
        var pair = ai.OnSelectCard(new[] { body, rockey }, 2, 2, HintMsg.XyzMaterial, false);
        Check(pair.Count == 2 && pair.Contains(body) && pair.Contains(rockey), "Use both Level 4 bodies for Broadbull");
        ai.CleanSelectMaterials();
        foreach (ClientCard card in pair)
        {
            bot.MonsterZone[card.Sequence] = null;
            card.Location = CardLocation.Overlay;
            bull.RawOverlays.Add(card.Id);
        }
        bot.ExtraDeck.Remove(bull);
        duel.AddCard(CardLocation.MonsterZone, bull, 0, 0, (int)CardPosition.FaceUpAttack, bull.Id);
        ClientCard zexal = bot.ExtraDeck.Single(c => c.Id == Id.Zexal);
        menu = Menu();
        OfferExtra(menu, zexal);
        OfferEffect(menu, bull, Id.Broadbull * 16 + 1);
        Check(ai.OnSelectIdleCmd(menu).Action == Action.Activate, "Take Broadbull's search before Future Zexal");
        BeginLink(bull, Id.Broadbull * 16 + 1);
        ClientCard paid = ai.OnSelectCard(new[] { rockey, body }, 1, 1, HintMsg.RemoveXyz, false).Single();
        Check((normal != Id.SpringKitt || paid == kitt) && bull.RawOverlays.Remove(paid.Id),
            "Detach Springans Kitt for Hammer when available, " + scenario);
        duel.AddCard(CardLocation.Grave, paid, 0, bot.Graveyard.Count, paid.Position, paid.Id);
        duel.SolvingChainIndex = 1;
        ClientCard fraktall = DeckCard(Id.Fraktall);
        Check(ai.OnSelectCard(new[] { DeckCard(Id.Ratpier), fraktall }, 1, 1, HintMsg.AddToHand, false).Single() == fraktall,
            "Find Fraktall to load the remaining Hammer cost");
        duel.AddCard(CardLocation.Hand, fraktall, 0, bot.Hand.Count, fraktall.Position, fraktall.Id);
        ai.OnChainSolved(1);
        FinishChain();
        menu = Menu();
        OfferExtra(menu, zexal);
        OfferHandEffect(menu, Id.Fraktall, Id.Fraktall * 16);
        Check(ai.OnSelectIdleCmd(menu).Action == Action.Activate, "Send Fraktall while Broadbull is still available");
        BeginLink(fraktall, Id.Fraktall * 16);
        LeaveHand(Id.Fraktall, CardLocation.Grave);
        foreach (int id in new[] { Id.Kitt, Id.Nervall })
        {
            duel.SolvingChainIndex = 1;
            ClientCard sent = DeckCard(id);
            Check(ai.OnSelectCard(new[] { DeckCard(Id.Kerass), sent }, 1, 1, HintMsg.ToGrave, false).Single() == sent,
                "Send " + sent.Name + " for Hammer");
            duel.AddCard(CardLocation.Grave, sent, 0, bot.Graveyard.Count, sent.Position, sent.Id);
            ai.OnChainSolved(1);
            FinishChain();
            if (id == Id.Kitt) BeginLink(sent, Id.Kitt * 16 + 1);
        }
        menu = Menu();
        OfferExtra(menu, zexal);
        Check(ai.OnSelectIdleCmd(menu).Action == Action.SpSummon, "Use both spent Rank 4 monsters in Main 2");
        pair = ai.OnSelectCard(new[] { bull, gung }, 2, 2, HintMsg.XyzMaterial, false);
        Check(pair.Contains(bull) && pair.Contains(gung) && merry.EquipTarget == regulus,
            "Leave Champion and Regulus with its equip outside the Zexal stack");
        ai.CleanSelectMaterials();
        bot.MonsterZone[0] = bot.MonsterZone[1] = null;
        bot.ExtraDeck.Remove(zexal);
        Body(Id.Zexal, 0).RawOverlays.AddRange(new[] { Id.Broadbull, Id.GungHo });
        duel.Turn = 3;
        OpposingMain();
        Opponent(Id.Fraktall, 0);
        Check(ChainOffer(hammer, 0) == (normal == Id.SpringKitt),
            "Only a detached Kitt supplies the fourth Tri-Brigade for Hammer, " + scenario);
    }

    private static void SpareMerrymaker()
    {
        foreach (string condition in new[] { "full", "Regulus first", "equipped", "deployed",
            "first Merry on field", "live Broadbull",
            "no Zexal", "Maxx C", "Fuwalos", "Bear lock", "Hammer lock", "no Rockey", "no Regulus", "loaded Gung-Ho" })
            LostBroadbull(condition);
        LostBroadbull("deployed", "direct lethal");
        LostBroadbull("deployed", "battle lethal");
        LostBroadbull("deployed", "weak");
        LostBroadbull("Maxx C", "attack");
        LostBroadbull("Fuwalos", "defense");
        LostBroadbull("deployed", "attack");
        LostBroadbull("full", "defense");
        LostBroadbull("equipped", "Main 2");
    }

    private static int Main(string[] args)
    {
        if (args.Length != 2) return 2;
        Config.Load(new string[0]);
        NamedCardsManager.Init(args[0]);
        DecksManager.Init();
        deck = Deck.Load(args[1]);
        Check(DecksManager.HasDeck("Springans") && deck != null && deck.Cards.Count == 40
            && deck.ExtraCards.Count == 15, "Springans registration and 40/15 list");
        ZooChecks();
        FraktallLine(false);
        FraktallLine(true);
        FieldAccess();
        GolgondaDiscard(true);
        GolgondaDiscard(false);
        KerassOpening();
        KittSet();
        TallyGroup(true, 3);
        TallyGroup(false, 4);
        TallyGroup(true, 2);
        TallyLimits();
        GungHo(true);
        GungHo(false);
        HammerResponse(3);
        HammerResponse(4);
        DirectLethal();
        DrawPressure(23434538); // Maxx "C"
        DrawPressure(94145021); // Droll & Lock Bird
        LethalTarget();
        LaterElf(false);
        LaterElf(true);
        DrawnRockey();
        BudgetChecks();
        TallySingleRevival();
        TallyRecovery();
        InterruptionTiming();
        ReserveInteractions();
        LateDecisions();
        PendingResponses();
        ColumnTiming();
        TallyPromptOwnership();
        SpareMerrymaker();
        foreach (string scenario in new[] { "one zone", "spent", "Hammer", "no Gung-Ho", "Crow",
            "stock", "held", "grave", "reset" })
            SpiritDragonLine(scenario);
        foreach (string scenario in new[] { "exhausted", "full", "disabled", "one material", "summon only",
            "drawn", "search first", "Ash", "reversed single" })
            InterruptedDrident(scenario);
        foreach (string scenario in new[] { "unknown hand", "no WATER", "Necrovalley", "disabled",
            "shared search", "spent negate", "no starter", "Golgonda", "Ratpier", "Spirit", "Dragite", "reset" })
            ProtectOpening(scenario);
        foreach (string scenario in new[] { "negated attach", "Captain", "two Rockeys", "spent Kitt", "one zone",
            "other monster", "revive Rockey", "Crow", "Necrovalley" })
            RegulusFollowUp(scenario);
        foreach (string scenario in new[] { "Maxx C", "Fuwalos", "lost Gung-Ho", "live Merry", "no Zexal",
            "Bear lock", "Hammer lock", "unspent", "only Kitt", "both", "only Brothers" })
            EquippedMerrymaker(scenario);
        QixingPriority();
        foreach (string scenario in new[] { "unspent", "live Kitt", "not offered", "no discard", "no Champion",
            "loaded", "Maxx C", "Called By", "Ash", "direct", "Watch" })
            RatpierBackup(scenario);
        foreach (string scenario in new[] { "proper", "Rockey", "spent", "Regulus", "Maxx C", "other host",
            "minimum", "stock", "Crow" })
            CaptainPayment(scenario);
        foreach (string scenario in new[] { "absent", "disabled", "spent", "Lancea", "no discard", "no Merry",
            "admitted", "Called By", "Ash", "direct", "reset" })
            ProtectGolgonda(scenario);
        foreach (string scenario in new[] { "spent", "disabled", "no Champion", "Necrovalley", "proper", "banished",
            "spent attach", "Veiler", "negated", "reported", "attach", "reset", "our hint" })
            MagiaWindow(scenario);
        foreach (int material in new[] { Id.Rockey, Id.Brothers })
            foreach (string scenario in new[] { "spent", "disabled", "banished", "spent attach", "other effect",
                "Veiler", "negated", "reported", "attach" })
                MagiaWindow(scenario, material);
        foreach (string scenario in new[] { "absent", "spent", "disabled", "prior", "Macro", "Necrovalley",
            "no Champion", "unavailable" })
            GolgondaAttachment(scenario);
        foreach (int material in new[] { Id.Captain, Id.Rockey, Id.Brothers }) MagiaWindow("discard", material);
        GolgondaAttachment("early");
        GolgondaAttachment("fallback");
        foreach (string scenario in new[] { "no Sifr", "no trap", "disabled", "disabled Sifr", "unknown", "spent", "full",
            "Necrovalley", "lethal", "stock", "reversed", "survives", "grave", "other copy", "flip", "new turn",
            "replay", "cancel", "mandatory", "pass" })
            TyrantBattle(scenario);
        foreach (string scenario in new[] { "absent", "disabled", "spent", "no trap", "unoffered", "no discard",
            "no field", "no Fraktall", "admitted", "Watch", "Barrage", "reversed", "reset", "other copy" })
            SifrOpening(scenario);
        foreach (string scenario in new[] { "no removal", "sole", "stock", "reversed", "no trap", "unknown", "spent", "no Tyrant" })
            GolgondaAfterZexal(scenario);
        Console.WriteLine("Passed {0} Springans checks.", checks);
        return 0;
    }
}
