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
        Console.WriteLine("Passed {0} Springans checks.", checks);
        return 0;
    }
}
