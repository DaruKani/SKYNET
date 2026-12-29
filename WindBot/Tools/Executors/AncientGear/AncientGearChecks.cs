using System;
using System.Collections.Generic;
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

    private static void SpentWyvern()
    {
        ClientCard wyvern = LeaveHand(Id.Wyvern, CardLocation.MonsterZone);
        duel.LastSummonPlayer = 0;
        duel.SummoningCards.Add(wyvern);
        ai.OnSummoning();
        duel.SummoningCards.Clear();
        bot.MonsterZone[0] = null;
        duel.AddCard(CardLocation.Grave, wyvern, 0, bot.Graveyard.Count, (int)CardPosition.FaceUpAttack, wyvern.RawId);
        ai.OnMove(wyvern, 0, (int)CardLocation.MonsterZone, 0, (int)CardLocation.Grave);
    }

    private static void CatapultAfterDraw(string condition, bool finish, bool schedule = false)
    {
        // The draw from Advance is now known. Wyvern has used the normal summon.
        if (schedule) Start(2, Id.Wyvern, Id.Advance, Id.Fortress, Id.Urgent, Id.Catapult);
        else Start(2, Id.Wyvern, Id.Advance, Id.Fortress, Id.Statue, Id.Catapult,
                condition == "Fusion held" ? Id.Fusion : Id.Catapult);
        ClientCard fortress = LeaveHand(Id.Fortress, condition == "no Fortress" ? CardLocation.Grave : CardLocation.SpellZone);
        ClientCard advance = condition == "sole Fortress" ? LeaveHand(Id.Advance, CardLocation.Grave)
            : LeaveHand(Id.Advance, CardLocation.SpellZone, 1);
        if (condition != "normal available") SpentWyvern();
        if (condition == "Macro Cosmos")
            duel.AddCard(CardLocation.SpellZone, 30241314, 1, 0, (int)CardPosition.FaceUpAttack);
        if (condition == "Giant unavailable")
        {
            foreach (ClientCard giant in bot.ExtraDeck.Where(c => c.Id == Id.Giant).ToList()) bot.ExtraDeck.Remove(giant);
        }
        if (condition == "already lethal") duel.Fields[1].LifePoints = 3200;
        if (condition == "insufficient") duel.Fields[1].LifePoints = 8701;
        if (condition == "unboosted") duel.Fields[1].LifePoints = 7500;
        if (condition == "boost limit") duel.Fields[1].LifePoints = 8700;
        if (condition == "Ballista exact") duel.Fields[1].LifePoints = 7700;
        if (condition == "Ballista short") duel.Fields[1].LifePoints = 7701;
        if (schedule && condition != "Macro Cosmos")
            duel.AddCard(CardLocation.SpellZone, 0, 1, 0, (int)CardPosition.FaceDownDefence);
        Disable(Opponent(69248256, 0));
        if (condition != "one defender") Opponent(84815190, 1);
        var menu = duel.MainPhase = new MainPhase { CanEndPhase = true, CanBattlePhase = true };
        if (!schedule && condition != "no Statue offer") menu.SpecialSummonableCards.Add(bot.Hand.Single(c => c.Id == Id.Statue));
        if (schedule && condition != "linked" && condition != "no Urgent offer") OfferHandEffect(menu, Id.Urgent, Id.Urgent * 16);
        OfferHandEffect(menu, Id.Catapult, Id.Catapult * 16);
        ClientCard catapult = menu.ActivableCards.Last();
        if (schedule && condition == "linked") OfferHandEffect(menu, Id.Urgent, Id.Urgent * 16);
        MainPhaseAction move = ai.OnSelectIdleCmd(menu);
        if (!finish)
        {
            // Catapult may still be selected for an unrelated route by the ordinary planner.
            FieldInfo bound = ai.Executor.GetType().GetField("finishingSource", BindingFlags.Instance | BindingFlags.NonPublic);
            Check(bound != null && bound.GetValue(ai.Executor) == null, "Do not reserve Catapult for a finish with " + condition);
            return;
        }
        Check(move.Action == Action.Activate && menu.ActivableCards[move.Index] == catapult,
            "Use Catapult before " + (schedule ? "Urgent Schedule" : "the drawn Statue") + " with " + condition);
        LeaveHand(Id.Catapult, CardLocation.SpellZone, 2);
        bool linked = condition == "linked";
        if (linked) BeginLink(catapult, Id.Catapult * 16);
        var fuel = linked ? new[] { advance, fortress } : new[] { fortress, advance };
        Check(ai.OnSelectCard(fuel, 1, 1, HintMsg.Destroy, false).Single() == advance,
            "Spend Advance while preserving Fortress for Tanker with " + condition);
        if (!linked) BeginLink(catapult, Id.Catapult * 16);
        duel.SolvingChainIndex = 1;
        bot.SpellZone[1] = null;
        duel.AddCard(CardLocation.Grave, advance, 0, bot.Graveyard.Count, (int)CardPosition.FaceUpAttack, advance.RawId);
        ai.OnMove(advance, 0, (int)CardLocation.SpellZone, 0, (int)CardLocation.Grave);
        ClientCard dark = DeckCard(Id.Dark);
        Check(ai.OnSelectCard(new[] { DeckCard(Id.Tanker), dark }, 1, 1, HintMsg.SpSummon, false).Single() == dark,
            "Catapult recruits Dark before Giant with " + condition);
        duel.AddCard(CardLocation.MonsterZone, dark, 0, 0, (int)CardPosition.FaceUpAttack, dark.RawId);
        ai.OnMove(dark, 0, (int)CardLocation.Deck, 0, (int)CardLocation.MonsterZone);
        UpdateValue(dark, Query.Alias, Id.Golem);
        ai.OnChainSolved(1);
        FinishChain();
        if (condition == "Fusion held" || schedule) return;
        BeginLink(dark, Id.Dark * 16);
        duel.SolvingChainIndex = 1;
        ClientCard fusion = DeckCard(Id.Fusion);
        var additions = ai.OnSelectCard(new[] { DeckCard(Id.Advance), DeckCard(Id.Tanker), fusion },
            1, 2, HintMsg.AddToHand, false);
        Check(additions.Contains(fusion), "Dark searches Fusion before using Statue");
        foreach (ClientCard card in additions)
            duel.AddCard(CardLocation.Hand, card, 0, bot.Hand.Count, card.Position, card.RawId);
        ClientCard spare = bot.Hand.Single(c => c.Id == Id.Catapult);
        Check(ai.OnSelectCard(bot.Hand.ToArray(), 1, 1, HintMsg.Discard, false).Single() == spare,
            "Discard spent Catapult over the last Statue with " + condition);
    }

    private static void DrawnSchedule(string condition, bool defer)
    {
        bool noCatapult = condition == "no Catapult";
        Start(2, Id.Wyvern, Id.Advance, Id.Fortress, noCatapult ? Id.Golem : Id.Catapult,
            noCatapult ? Id.AshBlossomJoyousSpring : Id.Catapult, Id.Urgent);
        ClientCard drawn = bot.Hand.Single(c => c.Id == Id.Urgent);
        bot.Hand.Remove(drawn);
        Disable(Opponent(69248256, 0));
        Opponent(84815190, 1);
        duel.AddCard(CardLocation.SpellZone, 0, 1, 0, (int)CardPosition.FaceDownDefence);
        if (condition == "Ballista exact") duel.Fields[1].LifePoints = 7700;
        if (condition == "insufficient") duel.Fields[1].LifePoints = 8701;
        ClientCard fortress = LeaveHand(Id.Fortress, CardLocation.SpellZone);
        if (condition == "no Fortress") FieldToGrave(fortress);
        ClientCard advance = LeaveHand(Id.Advance, CardLocation.SpellZone, 1);
        ClientCard wyvern = LeaveHand(Id.Wyvern, CardLocation.MonsterZone);
        if (condition != "normal available")
        {
            duel.LastSummonPlayer = 0;
            duel.SummoningCards.Add(wyvern);
            ai.OnSummoning();
            duel.SummoningCards.Clear();
        }
        // After paying the tribute the last idle menu still contains only Advance.
        MainPhase prior = Ignition(advance, 0);
        if (condition != "no ignition")
            Check(ai.OnSelectIdleCmd(prior).Action == Action.Activate, "Advance releases Wyvern before the draw");
        FieldToGrave(wyvern);
        if (condition != "no ignition")
        {
            BeginLink(advance, Id.Advance * 16);
            duel.SolvingChainIndex = 1;
        }
        duel.AddCard(CardLocation.Hand, drawn, 0, -1, 0, drawn.RawId);
        ai.OnDraw(0);
        if (condition != "no ignition")
        {
            ai.OnChainSolved(1);
            FinishChain();
        }
        if (condition == "Main2")
        {
            duel.Phase = DuelPhase.Main2;
            ai.OnNewPhase();
        }
        if (condition == "response")
        {
            ClientCard droll = Make(94145021, CardLocation.Grave);
            droll.Controller = 1;
            BeginLink(droll, droll.Id * 16);
        }
        // Native draw prompt combines TIMING_TOHAND, TIMING_DRAW and TIMING_CHAIN_END.
        int timing = condition == "chain end only" ? 0x8000 : condition == "draw only" ? 0x10000
            : condition == "draw and chain end" ? 0x18000 : 0x218000;
        int answer = ai.OnSelectChain(new[] { drawn }, new[] { Id.Urgent * 16 }, new[] { false }, timing);
        Check(answer == (defer ? -1 : 0) && !ai.HaveSelectedCards(), "Handle the Urgent draw window with " + condition);
        if (!defer) return;
        var menu = duel.MainPhase = new MainPhase { CanEndPhase = true, CanBattlePhase = true };
        OfferHandEffect(menu, Id.Urgent, Id.Urgent * 16);
        if (condition != "no Catapult offer") OfferHandEffect(menu, Id.Catapult, Id.Catapult * 16);
        MainPhaseAction move = ai.OnSelectIdleCmd(menu);
        Check(move.Action == Action.Activate && move.Index == (condition == "no Catapult offer" ? 0 : 1),
            "Recheck the idle offers after declining the Quick-Play prompt with " + condition);
    }

    private static void FieldToGrave(ClientCard card)
    {
        CardLocation from = card.Location;
        if (from == CardLocation.MonsterZone) bot.MonsterZone[card.Sequence] = null;
        else bot.SpellZone[card.Sequence] = null;
        duel.AddCard(CardLocation.Grave, card, 0, bot.Graveyard.Count, (int)CardPosition.FaceUpAttack, card.RawId);
        ai.OnMove(card, 0, (int)from, 0, (int)CardLocation.Grave);
    }

    private static void TankerBeforeGiant(string condition, bool recruit)
    {
        bool held = condition == "Fusion held" || condition == "Golem competing";
        int extra = held ? Id.Fusion : condition == "Called By" || condition == "spent Tanker"
            || condition == "spent boost" ? Id.Tanker : condition == "spent Statue" ? Id.Statue : Id.Catapult;
        Start(2, Id.Wyvern, Id.Advance, Id.Fortress, Id.Statue, Id.Catapult, extra);
        Opponent(20001443, 0); // Mo Ye at 1700. Giant deals 2800, Tanker and the revived Dark add 5500.
        if (condition == "exact") duel.Fields[1].LifePoints = 8300;
        if (condition == "short") duel.Fields[1].LifePoints = 8301;
        if (condition == "backrow") duel.AddCard(CardLocation.SpellZone, 0, 1, 0, (int)CardPosition.FaceDownDefence);
        if (condition == "Necrovalley") duel.AddCard(CardLocation.SpellZone, 47355498, 1, 5, (int)CardPosition.FaceUpAttack);
        if (condition == "Macro Cosmos") duel.AddCard(CardLocation.SpellZone, 30241314, 1, 0, (int)CardPosition.FaceUpAttack);
        if (condition == "Called By") BanishTanker();
        if (condition == "spent Tanker" || condition == "spent boost")
        {
            ClientCard prior = LeaveHand(Id.Tanker, CardLocation.MonsterZone);
            BeginLink(prior, Id.Tanker * 16 + (condition == "spent boost" ? 1 : 0));
            duel.SolvingChainIndex = 1;
            ai.OnChainSolved(1);
            FinishChain();
            FieldToGrave(prior);
        }
        if (condition == "spent Statue")
        {
            ClientCard prior = LeaveHand(Id.Statue, CardLocation.MonsterZone);
            TributeStatue(prior);
            NegateWithAsh(prior, Id.Statue * 16);
        }
        if (condition != "normal available") SpentWyvern();
        if (condition == "Golem competing")
            duel.AddCard(CardLocation.Grave, Id.Golem, 0, bot.Graveyard.Count, (int)CardPosition.FaceUpAttack);
        if (condition == "no Dark")
        {
            var remaining = new[] { Id.Golem, Id.Tanker, Id.Wyvern, Id.Box, Id.Statue, Id.Fusion };
            bot.SetInitialDeck(remaining.Select(id => NamedCard.Get(id)));
            while (bot.Deck.Count > remaining.Length) bot.Deck.RemoveAt(bot.Deck.Count - 1);
        }
        ClientCard fortress = LeaveHand(Id.Fortress, CardLocation.SpellZone);
        if (condition == "disabled Fortress") Disable(fortress);
        ClientCard advance = LeaveHand(Id.Advance, CardLocation.SpellZone, 1);
        ClientCard statue = bot.Hand.Single(c => c.Id == Id.Statue);
        var menu = duel.MainPhase = new MainPhase { CanEndPhase = true, CanBattlePhase = true };
        menu.SpecialSummonableCards.Add(statue);
        OfferHandEffect(menu, Id.Catapult, Id.Catapult * 16);
        if (recruit || condition == "defender gone")
            Check(ai.OnSelectIdleCmd(menu).Action == Action.Activate, "Lead with Catapult into Mo Ye with " + condition);
        ClientCard catapult = LeaveHand(Id.Catapult, CardLocation.SpellZone, 2);
        BeginLink(catapult, Id.Catapult * 16);
        Check(ai.OnSelectCard(new[] { fortress, advance }, 1, 1, HintMsg.Destroy, false).Single() == advance,
            "Leave Fortress for Tanker with " + condition);
        duel.SolvingChainIndex = 1;
        if (condition == "Macro Cosmos")
        {
            bot.SpellZone[advance.Sequence] = null;
            duel.AddCard(CardLocation.Removed, advance, 0, 0, (int)CardPosition.FaceUpAttack, advance.RawId);
            ai.OnMove(advance, 0, (int)CardLocation.SpellZone, 0, (int)CardLocation.Removed);
        }
        else FieldToGrave(advance);
        if (condition == "defender gone") duel.Fields[1].MonsterZone[0] = null;
        ClientCard tanker = DeckCard(Id.Tanker);
        ClientCard dark = DeckCard(condition == "no Dark" ? Id.Golem : Id.Dark);
        var options = condition == "exact" ? new[] { tanker, dark } : new[] { dark, tanker };
        if (condition == "no Tanker offer") options = new[] { dark };
        Check(ai.OnSelectCard(options, 1, 1, HintMsg.SpSummon, false).Single() == (recruit ? tanker : dark),
            "Recheck the Catapult summon against one defender with " + condition);
        if (!recruit) return;
        duel.AddCard(CardLocation.MonsterZone, tanker, 0, 0, (int)CardPosition.FaceUpAttack, tanker.RawId);
        ai.OnMove(tanker, 0, (int)CardLocation.Deck, 0, (int)CardLocation.MonsterZone);
        ai.OnChainSolved(1);
        FieldToGrave(catapult);
        FinishChain();
        Check(ai.OnSelectChain(new[] { tanker }, new[] { Id.Tanker * 16 }, new[] { false }) == 0,
            "Accept Tanker before Giant");
        BeginLink(tanker, Id.Tanker * 16);
        duel.SolvingChainIndex = 1;
        ClientCard wyvern = bot.Graveyard.Single(c => c.Id == Id.Wyvern);
        Check(ai.OnSelectCard(new[] { wyvern, statue }, 1, 1, HintMsg.SpSummon, false).Single() == statue,
            "Keep the spent Wyvern in the graveyard and summon the held Statue");
        LeaveHand(Id.Statue, CardLocation.MonsterZone, 1);
        ai.OnChainSolved(1);
        FinishChain();
        Check(ai.OnSelectIdleCmd(Ignition(statue, 0)).Action == Action.Activate, "Activate Statue beside Tanker");
        TributeStatue(statue);
        BeginLink(statue, Id.Statue * 16);
        duel.SolvingChainIndex = 1;
        Check(ai.OnSelectCard(new[] { DeckCard(Id.Golem), dark }, 1, 1, HintMsg.SpSummon, false).Single() == dark,
            "Recruit Dark while preserving Tanker");
        duel.AddCard(CardLocation.MonsterZone, dark, 0, 1, (int)CardPosition.FaceUpAttack, dark.RawId);
        ai.OnMove(dark, 0, (int)CardLocation.Deck, 0, (int)CardLocation.MonsterZone);
        UpdateValue(dark, Query.Alias, Id.Golem);
        ai.OnChainSolved(1);
        FinishChain();
        if (held) return;
        BeginLink(dark, Id.Dark * 16);
        duel.SolvingChainIndex = 1;
        ClientCard fusion = DeckCard(Id.Fusion);
        var additions = ai.OnSelectCard(new[] { DeckCard(Id.Tanker), fusion, DeckCard(Id.Advance) },
            1, 2, HintMsg.AddToHand, false);
        Check(additions.Contains(fusion), "Dark searches Fusion beside Tanker");
        foreach (ClientCard card in additions)
            duel.AddCard(CardLocation.Hand, card, 0, bot.Hand.Count, card.Position, card.RawId);
        Check(ai.OnSelectCard(bot.Hand.ToArray(), 1, 1, HintMsg.Discard, false).Single().Id == Id.Catapult,
            "Discard spent Catapult for the one-defender finish");
        LeaveHand(Id.Catapult, CardLocation.Grave, bot.Graveyard.Count);
        ai.OnChainSolved(1);
        FinishChain();
        BeginLink(LeaveHand(Id.Fusion, CardLocation.SpellZone, 1));
        duel.SolvingChainIndex = 1;
        ClientCard giant = bot.ExtraDeck.First(c => c.Id == Id.Giant);
        Check(ai.OnSelectCard(new[] { bot.ExtraDeck.First(c => c.Id == Id.Megaton), giant }, 1, 1,
            HintMsg.SpSummon, false).Single() == giant, "Giant clears Mo Ye before the direct attacks");
        Check(ai.OnSelectCard(new[] { tanker, dark }, 1, 1, HintMsg.FusionMaterial, false).Single() == dark,
            "Spend Dark as the field Golem");
        var rest = ai.OnSelectCard(new[] { tanker, DeckCard(Id.Box), DeckCard(Id.Statue), DeckCard(Id.Wyvern) },
            3, 3, HintMsg.FusionMaterial, false);
        Check(rest.Count == 3 && !rest.Contains(tanker), "Preserve the live Tanker through Fusion");
        FieldToGrave(dark);
        bot.ExtraDeck.Remove(giant);
        duel.AddCard(CardLocation.MonsterZone, giant, 0, 1, (int)CardPosition.FaceUpAttack, giant.RawId);
        ai.OnChainSolved(1);
        FieldToGrave(fusion);
        FinishChain();
        Check(ai.OnSelectIdleCmd(Ignition(tanker, 1)).Action == Action.Activate, "Use Tanker before battle to revive Dark");
        bool linked = condition == "exact";
        if (linked) BeginLink(tanker, Id.Tanker * 16 + 1);
        Check(ai.OnSelectCard(new[] { tanker, giant, fortress }, 1, 1, HintMsg.Destroy, false).Single() == fortress,
            "Destroy Fortress with the live Tanker after Fusion");
        if (!linked) BeginLink(tanker, Id.Tanker * 16 + 1);
        duel.SolvingChainIndex = 1;
        FieldToGrave(fortress);
        UpdateValue(tanker, Query.Attack, 1900);
        ai.OnChainSolved(1);
        FinishChain();
        Check(ai.OnSelectEffectYn(fortress, Id.Fortress * 16), "Tanker and Giant alone still need the Fortress revival");
        BeginLink(fortress, Id.Fortress * 16);
        duel.SolvingChainIndex = 1;
        Check(ai.OnSelectCard(new[] { statue, wyvern, dark }, 1, 1, HintMsg.SpSummon, false).Single() == dark,
            "Revive the actual Dark spent for Giant");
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

    private static void SearchStatueAfterDark(string condition, bool finish)
    {
        int spare = condition == "Fusion held" ? Id.Fusion : condition == "Called By" ? Id.Tanker
            : condition == "spent Statue" ? Id.Statue : Id.Urgent;
        Start(2, Id.Wyvern, Id.Fortress, Id.Dark, spare, Id.Catapult);
        if (condition != "normal available") SpentWyvern();
        if (condition == "Called By") BanishTanker();
        if (condition == "spent Statue")
        {
            ClientCard spent = LeaveHand(Id.Statue, CardLocation.MonsterZone);
            TributeStatue(spent);
            NegateWithAsh(spent, Id.Statue * 16);
        }
        LeaveHand(Id.Fortress, condition == "no Fortress" ? CardLocation.Grave : CardLocation.SpellZone);
        if (spare == Id.Urgent) LeaveHand(Id.Catapult, CardLocation.Grave, bot.Graveyard.Count);
        if (condition == "no discard") LeaveHand(Id.Urgent, CardLocation.Grave, bot.Graveyard.Count);
        Disable(Opponent(69248256, 0));
        if (condition != "one defender") Opponent(84815190, 1);
        if (condition == "insufficient") duel.Fields[1].LifePoints = 8701;
        if (condition == "second body") Body(Id.Ballista, 5);
        if (condition == "Macro Cosmos")
            duel.AddCard(CardLocation.SpellZone, 30241314, 1, 0, (int)CardPosition.FaceUpAttack);
        ClientCard dark = LeaveHand(Id.Dark, CardLocation.MonsterZone);
        if (condition != "no alias") UpdateValue(dark, Query.Alias, Id.Golem);
        duel.MainPhase = new MainPhase { CanEndPhase = true, CanBattlePhase = true };
        BeginLink(dark, Id.Dark * 16);
        duel.SolvingChainIndex = 1;
        ClientCard fusion = DeckCard(Id.Fusion);
        ClientCard statue = DeckCard(Id.Statue);
        ClientCard box = DeckCard(Id.Box);
        var offers = new List<ClientCard> { DeckCard(Id.Tanker), box, DeckCard(Id.Advance) };
        if (condition != "no Statue offer") offers.Add(statue);
        if (condition != "no Fusion offer") offers.Add(fusion);
        if (condition == "reversed") offers.Reverse();
        var additions = ai.OnSelectCard(offers, 1, 2, HintMsg.AddToHand, false);
        Check(additions.Count == 2 && additions.Distinct().Count() == 2 && additions.All(offers.Contains)
            && additions.Contains(statue) == finish && (condition == "no Fusion offer" || condition == "Fusion held"
                || additions.Contains(fusion)), "Choose the live pair from Dark's two-card search with " + condition);
        if (condition == "Fusion held") Check(additions.Contains(box), "Keep Box when Fusion was already in hand");
        if (!finish) return;
        ClientCard urgent = bot.Hand.Single();
        foreach (ClientCard card in additions)
            duel.AddCard(CardLocation.Hand, card, 0, bot.Hand.Count, card.Position, card.RawId);
        Check(ai.OnSelectCard(new[] { statue, fusion, urgent }, 1, 1, HintMsg.Discard, false).Single() == urgent
            && !ai.HaveSelectedCards(), "Keep both searched cards over spare Urgent Schedule with " + condition);
    }

    private static void FusionChecks()
    {
        Start(2, Id.Fusion, Id.Tanker, Id.AshBlossomJoyousSpring);
        ClientCard dark = Body(Id.Dark, 0);
        UpdateValue(dark, Query.Alias, Id.Golem);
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

    private static void GiantMaterials(string condition)
    {
        bool twin = condition == "two Dark Golems";
        bool restricted = condition == "restricted offer";
        Start(1, Id.Fusion, Id.Dark, twin ? Id.Dark : Id.Golem, Id.Tanker, Id.Statue);
        ClientCard dark = LeaveHand(Id.Dark, CardLocation.MonsterZone);
        UpdateValue(dark, Query.Alias, Id.Golem);
        ClientCard other = LeaveHand(twin ? Id.Dark : Id.Golem, CardLocation.MonsterZone, 1);
        if (twin) UpdateValue(other, Query.Alias, Id.Golem);
        ClientCard tanker = LeaveHand(Id.Tanker, CardLocation.MonsterZone, 2);
        var menu = duel.MainPhase = new MainPhase { CanEndPhase = true };
        OfferHandEffect(menu, Id.Fusion);
        Check(ai.OnSelectIdleCmd(menu).Action == Action.Activate, "Fuse with both Golem names on field, " + condition);
        BeginLink(LeaveHand(Id.Fusion, CardLocation.SpellZone));
        duel.SolvingChainIndex = 1;
        ClientCard giant = bot.ExtraDeck.First(c => c.Id == Id.Giant);
        Check(ai.OnSelectCard(new[] { bot.ExtraDeck.First(c => c.Id == Id.Megaton), giant }, 1, 1,
            HintMsg.SpSummon, false).Single() == giant, "Select Giant before spending materials");
        var offers = new[] { other, DeckCard(Id.Box), dark, DeckCard(Id.Wyvern) }.ToList();
        if (!restricted) offers.AddRange(new[] { tanker, DeckCard(Id.Statue) });
        if (condition == "reversed") offers.Reverse();
        int batch = condition == "together" || restricted ? 4 : 1;
        int field = 0;
        for (int count = 0; count < 4; count += batch)
        {
            var picks = ai.OnSelectCard(offers, batch, batch, HintMsg.FusionMaterial, false);
            Check(picks.Count == batch && picks.All(c => offers.Remove(c)), "Pay with distinct offered materials");
            field += picks.Count(c => c.Location == CardLocation.MonsterZone);
            Check(field == (restricted ? 2 : 1), "Use only the necessary field Golem names, " + condition);
        }
        Check(!ai.HaveSelectedCards() && (restricted || offers.Contains(tanker) && (twin || offers.Contains(other))),
            "Preserve Tanker and the piercing original Golem when the Deck covers the balance");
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

    private static void ScheduleRevival(int lowId, string condition)
    {
        // Late-game snapshot after Urgent Schedule. One Dark is banished and
        // the other is disabled. None is left in the hand or Deck for Statue.
        Start(4, Id.Babel, Id.Dark);
        LeaveHand(Id.Dark, CardLocation.Removed);
        bot.SetInitialDeck(new[] { NamedCard.Get(Id.Town), NamedCard.Get(Id.Fusion), NamedCard.Get(Id.Wyvern) });
        while (bot.Deck.Count > 3) bot.Deck.RemoveAt(bot.Deck.Count - 1);
        if (condition == "hidden")
            duel.AddCard(CardLocation.MonsterZone, 0, 1, 0, (int)CardPosition.FaceDownDefence);
        else Opponent(69248256, 0);
        if (condition == "Macro Cosmos" || condition == "Fissure" || condition == "Necrovalley")
        {
            int id = condition == "Macro Cosmos" ? 30241314 : condition == "Fissure" ? 81674782 : 47355498;
            duel.AddCard(CardLocation.SpellZone, id, 1, condition == "Necrovalley" ? 5 : 0, (int)CardPosition.FaceUpAttack);
        }
        ClientCard low = Body(lowId, 0);
        ClientCard dark = Body(Id.Dark, 1);
        low.Position = dark.Position = (int)CardPosition.FaceUpDefence;
        Disable(low);
        Disable(dark);
        var menu = duel.MainPhase = new MainPhase { CanEndPhase = true, CanBattlePhase = true };
        if (low.BaseAttack <= 1000)
            menu.SpecialSummonableCards.Add(bot.ExtraDeck.First(c => c.Id == Id.Knight));
        ClientCard ballista = bot.ExtraDeck.First(c => c.Id == Id.Ballista);
        ballista.ActionIndex[(int)Action.SpSummon] = menu.SpecialSummonableCards.Count;
        menu.SpecialSummonableCards.Add(ballista);
        MainPhaseAction move = ai.OnSelectIdleCmd(menu);
        bool link = move.Action == Action.SpSummon && menu.SpecialSummonableCards[move.Index] == ballista;
        Check(link == (condition == "open"), "Test Ballista's Geartown revival with " + low.Name + " and " + condition);
        if (!link) return;
        var pair = ai.OnSelectCard(new[] { dark, low }, 2, 2, HintMsg.LinkMaterial, false);
        Check(pair.Count == 2 && pair.Contains(low) && pair.Contains(dark), "Use both disabled Earth Machines");
        ai.CleanSelectMaterials();
        foreach (ClientCard material in pair)
        {
            bot.MonsterZone[material.Sequence] = null;
            duel.AddCard(CardLocation.Grave, material, 0, bot.Graveyard.Count, (int)CardPosition.FaceUpAttack, material.RawId);
            UpdateValue(material, Query.Status, 0);
            ai.OnMove(material, 0, (int)CardLocation.MonsterZone, 0, (int)CardLocation.Grave);
        }
        bot.ExtraDeck.Remove(ballista);
        duel.AddCard(CardLocation.MonsterZone, ballista, 0, 5, (int)CardPosition.FaceUpAttack, ballista.RawId);
        BeginLink(ballista, Id.Ballista * 16);
        duel.SolvingChainIndex = 1;
        ClientCard town = DeckCard(Id.Town);
        Check(ai.OnSelectCard(new[] { DeckCard(Id.Wyvern), town }, 1, 1, HintMsg.AddToHand, false).Single() == town,
            "Search Geartown for the spent Dark Golem");
        ai.OnChainSolved(1);
        FinishChain();
        duel.AddCard(CardLocation.Grave, town, 0, bot.Graveyard.Count, (int)CardPosition.FaceUpAttack, town.RawId);
        BeginLink(town, Id.Town * 16);
        duel.SolvingChainIndex = 1;
        Check(ai.OnSelectCard(new[] { low, DeckCard(Id.Wyvern), dark }, 1, 1, HintMsg.SpSummon, false).Single() == dark,
            "Geartown revives the same Dark Golem spent on Ballista");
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

    private static void BanishTanker()
    {
        ClientCard prior = LeaveHand(Id.Tanker, CardLocation.Grave);
        ClientCard called = Make(Id.CalledByTheGrave, CardLocation.SpellZone);
        called.Controller = 1;
        BeginLink(called);
        duel.SolvingChainIndex = 1;
        bot.Graveyard.Remove(prior);
        duel.AddCard(CardLocation.Removed, prior, 0, 0, (int)CardPosition.FaceUpAttack, prior.RawId);
        ai.OnMove(prior, 0, (int)CardLocation.Grave, 0, (int)CardLocation.Removed);
        ai.OnChainSolved(1);
        FinishChain();
    }

    private static void CalledTanker(int source, int turns)
    {
        Start(4 - turns, Id.Dark, Id.Tanker, source, Id.Advance);
        duel.Player = duel.Turn % 2;
        BanishTanker();
        while (duel.Turn < 4)
        {
            duel.Turn++;
            duel.Player = duel.Turn % 2;
            ai.OnNewTurn();
        }
        bool statue = source == Id.Statue;
        ClientCard advance = statue ? null : LeaveHand(Id.Advance, CardLocation.SpellZone, 1);
        ClientCard card = LeaveHand(source, statue ? CardLocation.MonsterZone : CardLocation.SpellZone);
        if (statue) TributeStatue(card);
        BeginLink(card, source * 16);
        if (!statue)
            Check(ai.OnSelectCard(new[] { advance }, 1, 1, HintMsg.Destroy, false).Single() == advance,
                "Target Advance before the Catapult summon");
        duel.SolvingChainIndex = 1;
        if (!statue)
        {
            bot.SpellZone[1] = null;
            duel.AddCard(CardLocation.Grave, advance, 0, 0, (int)CardPosition.FaceUpAttack, advance.RawId);
            ai.OnMove(advance, 0, (int)CardLocation.SpellZone, 0, (int)CardLocation.Grave);
        }
        ClientCard dark = statue ? bot.Hand.Single(c => c.Id == Id.Dark) : DeckCard(Id.Dark);
        ClientCard tanker = DeckCard(Id.Tanker);
        var offers = turns == 1 ? new[] { dark, tanker } : new[] { tanker, dark };
        Check(ai.OnSelectCard(offers, 1, 1, HintMsg.SpSummon, false).Single() == (turns < 2 ? dark : tanker)
            && !ai.HaveSelectedCards(), card.Name + " rechecks Tanker " + turns + " turns after Called by the Grave");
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

    private static void TankerStatue(string condition)
    {
        bool spent = condition == "Ash" || condition == "new turn";
        bool missing = condition == "both Dark Golems banished";
        Start(2, Id.Tanker, Id.Wyvern, Id.Statue, Id.AshBlossomJoyousSpring,
            missing || condition == "Dark in hand" ? Id.Dark : Id.InfiniteImpermanence,
            missing ? Id.Dark : Id.AshBlossomJoyousSpring);
        if (missing)
        {
            LeaveHand(Id.Dark, CardLocation.Removed);
            LeaveHand(Id.Dark, CardLocation.Removed, 1);
        }
        ClientCard statue = bot.Hand.Single(c => c.Id == Id.Statue);
        if (spent)
        {
            Opponent(69248256, 0); // Chixiao enables Statue and a later Tanker revival.
            LeaveHand(Id.Statue, CardLocation.MonsterZone);
            Check(ai.OnSelectIdleCmd(Ignition(statue, 0)).Action == Action.Activate, "Try Statue before Ash");
            TributeStatue(statue);
            NegateWithAsh(statue, Id.Statue * 16);
            Check(bot.Graveyard.Contains(statue) && !ai.HaveSelectedCards(), "Ash leaves the tribute paid");
            if (condition == "new turn")
            {
                duel.Turn += 2;
                ai.OnNewTurn();
                ai.OnNewPhase();
            }
        }
        ClientCard tanker = LeaveHand(Id.Tanker, CardLocation.MonsterZone);
        duel.LastSummonPlayer = 0;
        duel.SummoningCards.Add(tanker);
        ai.OnSummoning();
        duel.SummoningCards.Clear();
        Check(ai.OnSelectChain(new[] { tanker }, new[] { Id.Tanker * 16 }, new[] { false }) == 0,
            "Accept Tanker's summon trigger with " + condition);
        BeginLink(tanker, Id.Tanker * 16);
        duel.SolvingChainIndex = 1;
        ClientCard wyvern = bot.Hand.Single(c => c.Id == Id.Wyvern);
        var offers = condition == "reversed" ? new[] { statue, wyvern }.ToList() : new[] { wyvern, statue }.ToList();
        ClientCard dark = bot.Hand.FirstOrDefault(c => c.Id == Id.Dark);
        if (dark != null) offers.Add(dark);
        ClientCard expected = dark ?? (missing || condition == "Ash" ? wyvern : statue);
        Check(ai.OnSelectCard(offers, 1, 1, HintMsg.SpSummon, false).Single() == expected && !ai.HaveSelectedCards(),
            "Tanker selects " + expected.Name + " with " + condition);
        if (expected != statue || spent) return;
        LeaveHand(Id.Statue, CardLocation.MonsterZone, 1);
        ai.OnChainSolved(1);
        FinishChain();
        Check(ai.OnSelectIdleCmd(Ignition(statue, 0)).Action == Action.Activate, "Use Statue beside Tanker");
        TributeStatue(statue);
        BeginLink(statue, Id.Statue * 16);
        duel.SolvingChainIndex = 1;
        dark = DeckCard(Id.Dark);
        Check(ai.OnSelectCard(new[] { DeckCard(Id.Golem), dark }, 1, 1, HintMsg.SpSummon, false).Single() == dark
            && bot.Graveyard.Contains(statue) && bot.MonsterZone[0] == tanker, "Keep Tanker and recruit Dark Golem");
    }

    private static void TankerAlternatives(string condition, int expected)
    {
        bool town = condition == "Geartown" || condition == "spent boost" || condition == "Macro Cosmos"
            || condition == "Crossout" || condition == "reversed";
        Start(condition == "Geartown" || condition == "reversed" ? 1 : 2, Id.Tanker, Id.Wyvern, Id.Statue,
            town ? Id.Town : Id.Golem, condition == "Fusion drawn" ? Id.Fusion : Id.AshBlossomJoyousSpring);
        if (town) LeaveHand(Id.Town, CardLocation.SpellZone, 5);
        if (condition == "Macro Cosmos")
            duel.AddCard(CardLocation.SpellZone, 30241314, 1, 0, (int)CardPosition.FaceUpAttack);
        if (condition == "spent boost")
        {
            BeginLink(Body(Id.Tanker, 0), Id.Tanker * 16 + 1);
            duel.SolvingChainIndex = 1;
            ai.OnChainSolved(1);
            FinishChain();
        }
        if (condition == "Crossout")
        {
            ClientCard crossout = Make(65681983, CardLocation.SpellZone);
            crossout.Controller = 1;
            BeginLink(crossout);
            duel.SolvingChainIndex = 1;
            duel.AddCard(CardLocation.Removed, Id.Town, 1, 0, (int)CardPosition.FaceUpAttack);
            ai.OnMove(duel.Fields[1].Banished.Single(), 1, (int)CardLocation.Deck, 1, (int)CardLocation.Removed);
            ai.OnChainSolved(1);
            FinishChain();
        }
        if (condition == "Droll") ResolveSearchLock(94145021, false);
        if (condition == "spent Dark") NegateWithAsh(Make(Id.Dark, CardLocation.MonsterZone), Id.Dark * 16);
        ClientCard tanker = LeaveHand(Id.Tanker, CardLocation.MonsterZone, 1);
        BeginLink(tanker, Id.Tanker * 16);
        duel.SolvingChainIndex = 1;
        var offers = bot.Hand.Where(c => c.IsCode(Id.Golem, Id.Statue, Id.Wyvern)).ToList();
        if (condition == "reversed") offers.Reverse();
        ClientCard choice = offers.Single(c => c.Id == expected);
        Check(ai.OnSelectCard(offers, 1, 1, HintMsg.SpSummon, false).Single() == choice && !ai.HaveSelectedCards(),
            "Tanker keeps the route through " + choice.Name + " with " + condition);
    }

    private static void TributeStatue(ClientCard statue)
    {
        bot.MonsterZone[statue.Sequence] = null;
        duel.AddCard(CardLocation.Grave, statue, 0, bot.Graveyard.Count, (int)CardPosition.FaceUpAttack, statue.RawId);
        ai.OnMove(statue, 0, (int)CardLocation.MonsterZone, 0, (int)CardLocation.Grave);
    }

    private static void StatueAfterGiant(string condition, bool recruit)
    {
        bool held = condition == "Dark held";
        bool depleted = condition == "last Golems spent";
        Start(2, Id.Statue, Id.Dark, depleted ? Id.Dark : Id.Wyvern, depleted ? Id.Golem : Id.Fusion,
            condition == "Called By" || condition == "spent Tanker" ? Id.Tanker : Id.Catapult);
        if (condition == "Called By") BanishTanker();
        if (condition == "spent Tanker")
        {
            BeginLink(LeaveHand(Id.Tanker, CardLocation.MonsterZone, 2), Id.Tanker * 16);
            duel.SolvingChainIndex = 1;
            ai.OnChainSolved(1);
            FinishChain();
        }
        ClientCard dark = held ? bot.Hand.Single(c => c.Id == Id.Dark)
            : LeaveHand(Id.Dark, condition == "Dark banished" ? CardLocation.Removed : CardLocation.Grave);
        if (depleted)
        {
            LeaveHand(Id.Dark, CardLocation.Removed);
            LeaveHand(Id.Golem, CardLocation.Removed, 1);
        }
        if (condition == "Necrovalley")
            duel.AddCard(CardLocation.SpellZone, 47355498, 1, 5, (int)CardPosition.FaceUpAttack);
        Opponent(69248256, 0);
        Opponent(84815190, 1);
        ClientCard giant = Body(Id.Giant, 0);
        if (condition == "disabled Giant") Disable(giant);
        if (condition == "open")
        {
            var menu = duel.MainPhase = new MainPhase { CanEndPhase = true, CanBattlePhase = true };
            menu.SpecialSummonableCards.Add(bot.Hand.Single(c => c.Id == Id.Statue));
            Check(ai.OnSelectIdleCmd(menu).Action == Action.SpSummon, "Two defenders still allow Statue beside Giant");
        }
        ClientCard statue = LeaveHand(Id.Statue, CardLocation.MonsterZone, 1);
        duel.LastSummonPlayer = 0;
        duel.LastSummonedCards.Add(statue);
        ai.OnSpSummoned();
        duel.LastSummonedCards.Clear();
        Check(ai.OnSelectIdleCmd(Ignition(statue, 0)).Action == Action.Activate, "Use Statue after Giant with " + condition);
        TributeStatue(statue);
        BeginLink(statue, Id.Statue * 16);
        // Recheck the board at resolution. Statue's own special summon required both defenders.
        if (condition == "one left" || condition == "none left" || held) duel.Fields[1].MonsterZone[1] = null;
        if (condition == "none left" || held) duel.Fields[1].MonsterZone[0] = null;
        if (condition == "one zone")
        {
            Body(Id.Box, 2);
            Body(Id.Hound, 3);
            Body(Id.Wyvern, 4);
        }
        duel.SolvingChainIndex = 1;
        ClientCard tanker = DeckCard(Id.Tanker);
        ClientCard second = DeckCard(Id.Dark);
        var offers = new List<ClientCard>();
        if (!depleted) offers.Add(second);
        if (held) offers.Add(dark);
        if (condition != "no Tanker offer") offers.Add(tanker);
        if (condition == "reversed") offers.Reverse();
        Check(ai.OnSelectCard(offers, 1, 1, HintMsg.SpSummon, false).Single() == (recruit ? tanker : second)
            && !ai.HaveSelectedCards(), "Select the live Statue follow-up after Giant with " + condition);
        if (!recruit) return;
        duel.AddCard(CardLocation.MonsterZone, tanker, 0, 1, (int)CardPosition.FaceUpAttack, tanker.RawId);
        ai.OnMove(tanker, 0, (int)CardLocation.Deck, 0, (int)CardLocation.MonsterZone);
        ai.OnChainSolved(1);
        FinishChain();
        Check(ai.OnSelectChain(new[] { tanker }, new[] { Id.Tanker * 16 }, new[] { false }) == 0,
            "Tanker accepts the available Dark Golem with " + condition);
        BeginLink(tanker, Id.Tanker * 16);
        duel.SolvingChainIndex = 1;
        var partners = held ? new[] { bot.Hand.Single(c => c.Id == Id.Wyvern), dark } : new[] { statue, dark };
        Check(ai.OnSelectCard(partners, 1, 1, HintMsg.SpSummon, false).Single() == dark,
            "Tanker summons the original Dark Golem with " + condition);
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

    private static void UpdateValue(ClientCard card, Query query, int value)
    {
        using (var stream = new MemoryStream())
        using (var writer = new BinaryWriter(stream))
        using (var reader = new BinaryReader(stream))
        {
            writer.Write((int)query);
            writer.Write(value);
            stream.Position = 0;
            card.Update(reader, duel);
        }
    }

    private enum MegatonBoard
    {
        ZeroAttack,
        ExactDamage,
        ShortByOne,
        FullPower,
        FaceDown,
        Defense,
        MissingGolem,
        ShortDeck,
        Backrow,
        ReducedAttack,
        MachineLock,
        ProtectedColossus,
        SoulResonator
    }

    private static void MegatonChecks(MegatonBoard board, string direct = null)
    {
        bool missing = board == MegatonBoard.MissingGolem;
        bool shortDeck = board == MegatonBoard.ShortDeck;
        bool resonator = board == MegatonBoard.SoulResonator;
        bool lethal = board == MegatonBoard.ZeroAttack || board == MegatonBoard.ExactDamage || resonator;
        Start(2, Id.Fusion, Id.Dark, Id.Fortress, missing ? Id.Golem : Id.Hound);
        if (missing) LeaveHand(Id.Golem, CardLocation.Grave);
        if (board == MegatonBoard.MachineLock)
        {
            BeginLink(Make(Id.Urgent, CardLocation.SpellZone));
            duel.SolvingChainIndex = 1;
            ai.OnChainSolved(1);
            FinishChain();
        }
        LeaveHand(Id.Fortress, CardLocation.SpellZone);
        ClientCard dark = LeaveHand(Id.Dark, CardLocation.MonsterZone);
        UpdateValue(dark, Query.Alias, Id.Golem);
        ClientCard spare;
        if (resonator)
        {
            spare = Body(Id.Tanker, 1);
            Body(Id.Wyvern, 2);
            if (direct == null)
            {
                BeginLink(spare, Id.Tanker * 16 + 1);
                duel.SolvingChainIndex = 1;
                UpdateValue(spare, Query.Attack, 1900);
                UpdateValue(dark, Query.Attack, 3600);
                ai.OnChainSolved(1);
                FinishChain();
            }
        }
        else if (shortDeck)
        {
            // With just the original Golem in the Deck, at least one attacker must be spent.
            bot.SetInitialDeck(new[] { NamedCard.Get(Id.Golem) });
            spare = LeaveHand(Id.Hound, CardLocation.MonsterZone, 1);
            Body(Id.Hound, 2);
        }
        else
        {
            bot.ExtraDeck.Remove(bot.ExtraDeck.First(c => c.Id == Id.Ballista));
            spare = Body(Id.Ballista, 5);
            if (board == MegatonBoard.ReducedAttack) UpdateValue(spare, Query.Attack, 1000);
            if (board == MegatonBoard.MachineLock) UpdateValue(spare, Query.Race, (int)CardRace.Zombie);
        }
        ClientCard target = null;
        if (resonator)
        {
            if (direct == null) target = Opponent(62991792, 0); // Soul Resonator
        }
        else if (board == MegatonBoard.ProtectedColossus)
        {
            target = Opponent(15291624, 0); // Thunder Dragon Colossus
            ClientCard thunder = Make(31786629, CardLocation.Grave);
            thunder.Controller = 1;
            UpdateStats(thunder);
            duel.Fields[1].Graveyard.Add(thunder);
            duel.Fields[1].LifePoints = 5500;
        }
        else if (board == MegatonBoard.FaceDown)
            duel.AddCard(CardLocation.MonsterZone, 0, 1, 0, (int)CardPosition.FaceDownDefence);
        else
        {
            target = Opponent(69248256, 0, board == MegatonBoard.Defense); // Swordsoul Grandmaster - Chixiao
            int attack = board == MegatonBoard.ExactDamage ? 100 : board == MegatonBoard.ShortByOne ? 101 : 0;
            if (board != MegatonBoard.FullPower)
            {
                UpdateValue(target, Query.Attack, attack);
                UpdateValue(target, Query.Defence, 0);
            }
        }
        if (board == MegatonBoard.Backrow)
            duel.AddCard(CardLocation.SpellZone, 0, 1, 1, (int)CardPosition.FaceDownDefence);
        var menu = duel.MainPhase = new MainPhase { CanEndPhase = true, CanBattlePhase = true };
        OfferHandEffect(menu, Id.Fusion);
        Check(ai.OnSelectIdleCmd(menu).Action == Action.Activate, "Activate Ancient Gear Fusion for " + board);
        BeginLink(LeaveHand(Id.Fusion, CardLocation.SpellZone, 1));
        duel.SolvingChainIndex = 1;
        ClientCard megaton = bot.ExtraDeck.First(c => c.Id == Id.Megaton);
        ClientCard giant = bot.ExtraDeck.First(c => c.Id == Id.Giant);
        var fusion = ai.OnSelectCard(new[] { giant, megaton }, 1, 1, HintMsg.SpSummon, false);
        Check(fusion.Single() == (lethal ? megaton : giant), "Evaluate Megaton's two attacks for " + board);
        if (!lethal) return;

        ClientCard hound = bot.Hand.Single(c => c.Id == Id.Hound);
        var first = ai.OnSelectCard(new[] { hound, spare, dark }, 1, 1, HintMsg.FusionMaterial, false);
        Check(first.Single() == dark && dark.CurrentCode == Id.Golem, "Use the field name to unlock Deck materials");
        ClientCard golem = DeckCard(Id.Golem);
        ClientCard box = DeckCard(Id.Box);
        ClientCard secondDark = DeckCard(Id.Dark);
        var second = ai.OnSelectCard(new[] { hound, secondDark, box, golem, spare }, 1, 1, HintMsg.FusionMaterial, false);
        Check(second.Single() == golem && secondDark.CurrentCode != Id.Golem,
            "The original Golem in the Deck enables a second attack");
        var third = ai.OnSelectCard(new[] { spare, hound, secondDark, box }, 1, 1, HintMsg.FusionMaterial, false);
        Check(third.Single() == box, "Pay the remaining cost from the Deck and keep the other attackers");
        bot.MonsterZone[dark.Sequence] = null;
        foreach (ClientCard material in new[] { dark, golem, box })
        {
            int from = (int)material.Location;
            duel.AddCard(CardLocation.Grave, material, 0, bot.Graveyard.Count, (int)CardPosition.FaceUpAttack, material.RawId);
            // Withhold one observation to test incomplete evidence without inventing a summon.
            if (direct != "missing movement" || material != box)
                ai.OnMove(material, 0, from, 0, (int)CardLocation.Grave);
        }
        bot.ExtraDeck.Remove(megaton);
        duel.AddCard(CardLocation.MonsterZone, megaton, 0, 0, (int)CardPosition.FaceUpAttack, megaton.RawId);
        ai.OnMove(megaton, 0, (int)CardLocation.Extra, 0, (int)CardLocation.MonsterZone);
        duel.LastSummonPlayer = 0;
        duel.LastSummonedCards.Add(megaton);
        ai.OnSpSummoned();
        duel.LastSummonedCards.Clear();
        ai.OnChainSolved(1);
        FinishChain();
        menu = duel.MainPhase = new MainPhase { CanEndPhase = true, CanBattlePhase = true };
        if (direct != null)
        {
            DirectMegaton(direct, megaton, menu);
            return;
        }
        Check(ObservedAttacker() == megaton, "Bind both attacks to the summoned Megaton instance");
        if (resonator)
        {
            menu.SpecialSummonableCards.Add(bot.ExtraDeck.First(c => c.Id == Id.Gigant));
            Check(ai.OnSelectIdleCmd(menu).Action == Action.ToBattlePhase && !ai.HaveSelectedCards(),
                "Keep Tanker and Wyvern for lethal after both Golem materials reached the graveyard");
            bot.MonsterZone[megaton.Sequence] = null;
            duel.AddCard(CardLocation.Grave, megaton, 0, bot.Graveyard.Count, (int)CardPosition.FaceUpAttack, megaton.RawId);
            ai.OnMove(megaton, 0, (int)CardLocation.MonsterZone, 0, (int)CardLocation.Grave);
            Check(ObservedAttacker() == null, "Leaving the field retires the observed attacker");
            return;
        }
        Check(ai.OnSelectIdleCmd(menu).Action == Action.ToBattlePhase, "Enter battle with both attackers");
        MegatonBattle(megaton, spare, target);
        duel.Turn++;
        duel.Player = 1;
        ai.OnNewTurn();
        Check(ObservedAttacker() == null, "A new turn retires the previous damage prediction");
    }

    private static ClientCard ObservedAttacker()
    {
        FieldInfo field = ai.Executor.GetType().GetField("doubleAttacker", BindingFlags.Instance | BindingFlags.NonPublic);
        return field == null ? null : (ClientCard)field.GetValue(ai.Executor);
    }

    private static void SingleAttack()
    {
        Start(2);
        // No qualifying Fusion was observed. This Megaton has only one known attack.
        bot.ExtraDeck.Remove(bot.ExtraDeck.First(c => c.Id == Id.Megaton));
        Body(Id.Megaton, 0);
        ClientCard tanker = Body(Id.Tanker, 1);
        UpdateValue(tanker, Query.Attack, 1900);
        ClientCard wyvern = Body(Id.Wyvern, 2);
        Opponent(62991792, 0);
        var menu = duel.MainPhase = new MainPhase { CanEndPhase = true, CanBattlePhase = true };
        menu.SpecialSummonableCards.Add(bot.ExtraDeck.First(c => c.Id == Id.Gigant));
        Check(ai.OnSelectIdleCmd(menu).Action == Action.SpSummon,
            "Do not grant a second attack without observing both Golem materials");
        var pair = ai.OnSelectCard(new[] { tanker, wyvern }, 2, 2, HintMsg.XyzMaterial, false);
        Check(pair.Count == 2 && pair.Contains(tanker) && pair.Contains(wyvern),
            "Use the two offered Level 4 Machines for Gigant when the lethal attack is unavailable");
    }

    private static void MegatonBattle(ClientCard megaton, ClientCard spare, ClientCard target)
    {
        // A dispatcher test can replay repeated legal attack offers. Only the core grants the extra attack.
        duel.Phase = DuelPhase.BattleStep;
        ai.OnNewPhase();
        BattlePhase battle = duel.BattlePhase;
        battle.CanMainPhaseTwo = true;
        int hits = 0;
        for (int i = 0; i < 3; i++)
        {
            battle.AttackableCards.Clear();
            if (!spare.Attacked) battle.AttackableCards.Add(spare);
            if (hits < 2) battle.AttackableCards.Add(megaton);
            for (int j = 0; j < battle.AttackableCards.Count; j++)
            {
                ClientCard attacker = battle.AttackableCards[j];
                attacker.ActionIndex[(int)BattlePhaseAction.BattleAction.Attack] = j;
                attacker.CanDirectAttack = i > 0;
            }
            BattlePhaseAction attack = ai.OnSelectBattleCmd(battle);
            Check(attack.Action == BattlePhaseAction.BattleAction.Attack && attack.Index >= 0
                && attack.Index < battle.AttackableCards.Count, "Accept the offered attack " + (i + 1));
            ClientCard chosen = battle.AttackableCards[attack.Index];
            int damage = chosen.Attack;
            if (i == 0)
            {
                var selected = ai.OnSelectCard(new[] { target }, 1, 1, HintMsg.AttackTarget, true);
                Check(selected.Single() == target, "Clear Chixiao on the first attack");
                damage -= target.Attack;
                duel.Fields[1].MonsterZone[0] = null;
            }
            if (chosen == megaton) hits++;
            chosen.Attacked = true;
            duel.Fields[1].LifePoints -= damage;
        }
        Check(hits == 2 && spare.Attacked && duel.Fields[1].LifePoints <= 0,
            "Both Megaton attacks and Ballista reach lethal");
    }

    private static void ResolveSearchLock(int id, bool negated)
    {
        bool monster = id == 94145021; // Droll & Lock Bird
        ClientCard card = Make(id, monster ? CardLocation.Grave : CardLocation.SpellZone);
        card.Controller = 1;
        UpdateStats(card);
        if (monster) duel.Fields[1].Graveyard.Add(card);
        else duel.Fields[1].SpellZone[0] = card;
        BeginLink(card);
        duel.SolvingChainIndex = 1;
        if (negated) duel.NegatedChainIndexList.Add(1);
        ai.OnChainSolved(1);
        FinishChain();
        if (monster) return;
        duel.Fields[1].SpellZone[0] = null;
        card.Location = CardLocation.Grave;
        duel.Fields[1].Graveyard.Add(card);
    }

    private static void SearchLock(string condition, bool spend)
    {
        const int colossus = 15291624;
        bool statue = condition == "Statue" || condition == "no Dark Golem";
        int starter = statue ? Id.Statue : condition == "no search" ? Id.Hound : Id.Wyvern;
        Start(2, Id.Box, Id.Town, Id.Catapult, starter, Id.Advance, Id.InfiniteImpermanence);
        if (condition == "Droll") ResolveSearchLock(94145021, false);
        if (condition == "Arrest" || condition == "negated Arrest")
            ResolveSearchLock(4227096, condition == "negated Arrest");
        if (condition == "no Dark Golem" || condition == "no Gear spell")
        {
            bot.SetInitialDeck(new[] { NamedCard.Get(statue ? Id.Fusion : Id.Statue) });
            while (bot.Deck.Count > 1) bot.Deck.RemoveAt(bot.Deck.Count - 1);
        }
        ClientCard target = Opponent(colossus, 0);
        if (condition == "disabled") Disable(target);
        if (condition == "hidden")
        {
            duel.Fields[1].MonsterZone[0] = null;
            duel.AddCard(CardLocation.MonsterZone, 0, 1, 0, (int)CardPosition.FaceDownDefence);
        }
        if (condition == "two active") Opponent(colossus, 1);
        if (condition == "another lock") Opponent(71564252, 1); // Thunder King Rai-Oh
        ClientCard other = Opponent(62991792, 2); // Soul Resonator
        var menu = duel.MainPhase = new MainPhase { CanEndPhase = true, CanBattlePhase = true };
        OfferHandEffect(menu, Id.Town);
        if (condition != "no Impermanence offer") OfferHandEffect(menu, Id.InfiniteImpermanence);
        ClientCard body = bot.Hand.Single(c => c.Id == starter);
        if (condition != "no starter offer") menu.SummonableCards.Add(body);
        if (statue) menu.SpecialSummonableCards.Add(body);

        MainPhaseAction move = ai.OnSelectIdleCmd(menu);
        bool chosen = move.Action == Action.Activate && move.Index == 1;
        Check(chosen == spend, "Check hand Impermanence before committing a starter under " + condition);
        if (!chosen || !spend) return;
        Check(!ai.HaveSelectedCards(), "Wait for the actual negation prompt under " + condition);
        ClientCard trap = LeaveHand(Id.InfiniteImpermanence, CardLocation.SpellZone);
        if (condition == "linked") BeginLink(trap);
        ClientCard[] offered = condition == "unavailable target" ? new[] { other } : new[] { other, target };
        var chosenTarget = ai.OnSelectCard(offered, 1, 1, HintMsg.Disable, false);
        Check(chosenTarget.Single() == (offered.Length == 1 ? other : target) && !ai.HaveSelectedCards(),
            "Use the offered live Colossus or respect the remaining legal target under " + condition);
    }

    private static void ImpermanenceChecks()
    {
        foreach (string condition in new[] { "Wyvern", "linked", "Statue", "unavailable target", "negated Arrest" })
            SearchLock(condition, true);
        foreach (string condition in new[] { "disabled", "hidden", "two active", "another lock", "Droll",
            "Arrest", "no search", "no Dark Golem", "no Gear spell", "no starter offer", "no Impermanence offer" })
            SearchLock(condition, false);
    }

    private static void ChixiaoChecks(string condition, bool spend, bool town = false)
    {
        // The Swordsoul trace reached Main Phase 1 after Baronne negated Called by the Grave.
        int starter = condition == "Statue" ? Id.Statue : Id.Wyvern;
        Start(2, starter, Id.Catapult, condition == "Fortress" ? Id.Fortress : town ? Id.Town : Id.Catapult,
            Id.CalledByTheGrave, Id.HarpiesFeatherDuster, Id.InfiniteImpermanence);
        LeaveHand(Id.CalledByTheGrave, CardLocation.Grave);
        bot.LifePoints = 6800;
        ClientCard chixiao = Opponent(69248256, 0);
        ClientCard baronne = Opponent(84815190, 1);
        duel.AddCard(CardLocation.SpellZone, 0, 1, 0, (int)CardPosition.FaceDownDefence);
        if (condition == "disabled") Disable(chixiao);
        ClientCard colossus = condition == "Colossus" ? Opponent(15291624, 2) : null;
        ClientCard cost = Make(condition == "no public cost" ? 23434538 : 20001443, CardLocation.Grave); // Maxx C or Mo Ye
        cost.Controller = 1;
        UpdateStats(cost);
        duel.Fields[1].Graveyard.Add(cost);
        if (condition == "spent" || condition == "new turn")
        {
            // Both effects share one use. A negated activation still consumes it.
            BeginLink(chixiao, chixiao.Id * 16);
            duel.SolvingChainIndex = 1;
            duel.NegatedChainIndexList.Add(1);
            ai.OnChainSolved(1);
            FinishChain();
            if (condition == "new turn")
            {
                duel.Turn += 2;
                ai.OnNewTurn();
                ai.OnNewPhase();
            }
        }
        var menu = duel.MainPhase = new MainPhase { CanEndPhase = true, CanBattlePhase = true };
        OfferHandEffect(menu, Id.HarpiesFeatherDuster);
        OfferHandEffect(menu, Id.InfiniteImpermanence);
        if (condition == "Fortress") OfferHandEffect(menu, Id.Fortress);
        ClientCard body = bot.Hand.Single(c => c.Id == starter);
        if (condition != "no starter") menu.SummonableCards.Add(body);
        if (starter == Id.Statue) menu.SpecialSummonableCards.Add(body);
        MainPhaseAction move = ai.OnSelectIdleCmd(menu);
        Check((move.Action == Action.Activate && move.Index == 1) == spend && !ai.HaveSelectedCards(),
            "Decide on hand Impermanence before committing to Chixiao with " + condition);
        if (condition == "Fortress")
            Check(move.Action == Action.Activate && move.Index == 2, "Use Fortress to protect the starter instead");
        if (!spend) return;
        ClientCard trap = LeaveHand(Id.InfiniteImpermanence, CardLocation.SpellZone);
        if (condition == "linked") BeginLink(trap);
        var targets = new[] { baronne, chixiao }.ToList();
        if (colossus != null) targets.Add(colossus);
        if (condition == "unavailable") targets.Remove(chixiao);
        if (condition == "reversed") targets.Reverse();
        ClientCard expected = condition == "unavailable" ? baronne : colossus ?? chixiao;
        Check(ai.OnSelectCard(targets, 1, 1, HintMsg.Disable, false).Single() == expected && !ai.HaveSelectedCards(),
            "Disable the offered " + expected.Name + " with " + condition);
    }

    private static void EarlyDuster(string condition, bool clear)
    {
        bool town = condition == "Town first" || condition == "Town last";
        bool statue = condition == "Statue";
        ChixiaoChecks(statue ? "Statue" : "Wyvern", true, town);
        ClientCard trap = bot.SpellZone[0];
        BeginLink(trap);
        duel.SolvingChainIndex = 1;
        Disable(duel.Fields[1].MonsterZone[0]);
        ai.OnChainSolved(1);
        FinishChain();
        bot.SpellZone[0] = null;
        duel.AddCard(CardLocation.Grave, trap, 0, bot.Graveyard.Count, (int)CardPosition.FaceUpAttack, trap.RawId);
        ai.OnMove(trap, 0, (int)CardLocation.SpellZone, 0, (int)CardLocation.Grave);
        if (condition == "no Wyrm") duel.Fields[1].MonsterZone[0] = null;
        if (condition == "face up")
            duel.AddCard(CardLocation.SpellZone, Id.Fortress, 1, 0, (int)CardPosition.FaceUpAttack);
        if (condition == "negated Duster") NegateDuster();
        if (condition == "Droll") ResolveSearchLock(94145021, false);

        // A disabled Chixiao is still a Wyrm. With our field empty, Duster
        // itself cannot supply both targets needed to activate Blackout.
        var menu = duel.MainPhase = new MainPhase { CanEndPhase = true, CanBattlePhase = true };
        if (condition == "Town first") OfferHandEffect(menu, Id.Town);
        if (condition != "no Duster offer") OfferHandEffect(menu, Id.HarpiesFeatherDuster);
        if (condition == "Town last") OfferHandEffect(menu, Id.Town);
        ClientCard starter = bot.Hand.Single(c => c.Id == (statue ? Id.Statue : Id.Wyvern));
        if (condition != "no starter") menu.SummonableCards.Add(starter);
        if (statue) menu.SpecialSummonableCards.Add(starter);
        MainPhaseAction move = ai.OnSelectIdleCmd(menu);
        bool duster = move.Action == Action.Activate && menu.ActivableCards[move.Index].Id == Id.HarpiesFeatherDuster;
        Check(duster == clear && !ai.HaveSelectedCards(), "Check Duster before exposing a second card with " + condition);
        if (!clear || town) return;
        ClientCard spell = LeaveHand(Id.HarpiesFeatherDuster, CardLocation.SpellZone);
        BeginLink(spell);
        duel.SolvingChainIndex = 1;
        duel.Fields[1].SpellZone[0] = null;
        ai.OnChainSolved(1);
        FinishChain();
        bot.SpellZone[0] = null;
        duel.AddCard(CardLocation.Grave, spell, 0, bot.Graveyard.Count, (int)CardPosition.FaceUpAttack, spell.RawId);
        ai.OnMove(spell, 0, (int)CardLocation.SpellZone, 0, (int)CardLocation.Grave);
        menu = duel.MainPhase = new MainPhase { CanEndPhase = true, CanBattlePhase = true };
        menu.SummonableCards.Add(starter);
        if (statue) menu.SpecialSummonableCards.Add(starter);
        Check(ai.OnSelectIdleCmd(menu).Action == (statue ? Action.SpSummon : Action.Summon),
            "Resume the offered starter after Duster clears the set card");
    }

    private static void ChixiaoRecovery(string condition)
    {
        Start(2, condition == "no Tanker" ? Id.Catapult : Id.Tanker, Id.Statue,
            condition == "no Wyvern" ? Id.Catapult : Id.Wyvern, Id.CalledByTheGrave,
            Id.HarpiesFeatherDuster, Id.InfiniteImpermanence);
        LeaveHand(Id.CalledByTheGrave, CardLocation.Grave);
        ClientCard chixiao = Opponent(69248256, 0);
        ClientCard baronne = Opponent(84815190, 1);
        duel.AddCard(CardLocation.SpellZone, 0, 1, 0, (int)CardPosition.FaceDownDefence);
        ClientCard taia = Make(56495147, CardLocation.Grave);
        taia.Controller = 1;
        UpdateStats(taia);
        duel.Fields[1].Graveyard.Add(taia);
        ClientCard maxx = Make(23434538, CardLocation.Grave);
        maxx.Controller = 1;
        duel.Fields[1].Graveyard.Add(maxx);
        BeginLink(maxx);
        duel.SolvingChainIndex = 1;
        ai.OnChainSolved(1);
        FinishChain();
        if (condition == "no Ballista")
            foreach (var copy in bot.ExtraDeck.Where(c => c.Id == Id.Ballista).ToList()) bot.ExtraDeck.Remove(copy);
        if (condition == "no target")
            foreach (ClientCard target in new[] { chixiao, baronne })
            {
                UpdateValue(target, Query.Attack, 0);
                UpdateValue(target, Query.Defence, 0);
            }
        bool recover = condition == "open" || condition == "reversed";
        var menu = duel.MainPhase = new MainPhase { CanEndPhase = true, CanBattlePhase = true };
        OfferHandEffect(menu, Id.HarpiesFeatherDuster);
        OfferHandEffect(menu, Id.InfiniteImpermanence);
        var summons = bot.Hand.Where(c => c.IsCode(Id.Statue, Id.Wyvern, Id.Tanker)).ToList();
        if (condition == "reversed") summons.Reverse();
        foreach (ClientCard body in summons)
        {
            body.ActionIndex[(int)Action.Summon] = menu.SummonableCards.Count;
            menu.SummonableCards.Add(body);
            if (body.Id == Id.Statue && condition != "normal only") menu.SpecialSummonableCards.Add(body);
        }
        MainPhaseAction move = ai.OnSelectIdleCmd(menu);
        Check(recover ? move.Action == Action.SpSummon : move.Action == Action.Activate && move.Index == 1,
            "Bypass Chixiao with the extra Statue summon only if recovery is live, " + condition);
        if (!recover) return;
        ClientCard statue = LeaveHand(Id.Statue, CardLocation.MonsterZone);
        duel.LastSummonPlayer = 0;
        duel.LastSummonedCards.Add(statue);
        ai.OnSpSummoned();
        duel.LastSummonedCards.Clear();
        BeginLink(chixiao, chixiao.Id * 16 + 1);
        duel.Fields[1].Graveyard.Remove(taia);
        duel.AddCard(CardLocation.Removed, taia, 1, 0, (int)CardPosition.FaceUpAttack, taia.RawId);
        ai.OnMove(taia, 1, (int)CardLocation.Grave, 1, (int)CardLocation.Removed);
        duel.SolvingChainIndex = 1;
        Disable(statue);
        ai.OnChainSolved(1);
        FinishChain();
        menu = duel.MainPhase = new MainPhase { CanEndPhase = true, CanBattlePhase = true };
        OfferHandEffect(menu, Id.HarpiesFeatherDuster);
        foreach (ClientCard body in summons.Where(c => c != statue))
        {
            body.ActionIndex[(int)Action.Summon] = menu.SummonableCards.Count;
            menu.SummonableCards.Add(body);
        }
        move = ai.OnSelectIdleCmd(menu);
        Check(move.Action == Action.Summon && menu.SummonableCards[move.Index].Id == Id.Tanker
            && bot.HasInHand(Id.InfiniteImpermanence), "Normal Summon Tanker after Chixiao disables Statue");
    }

    private static MainPhase Ignition(ClientCard card, int offset)
    {
        var menu = duel.MainPhase = new MainPhase { CanEndPhase = true, CanBattlePhase = true };
        menu.ActivableCards.Add(card);
        menu.ActivableDescs.Add(card.Id * 16 + offset);
        menu.ActivableIndexes.Add(0);
        return menu;
    }

    private static void ClearStatue(string condition)
    {
        bool recover = condition == "open" || condition == "Maxx C";
        Start(2, Id.Advance, Id.Statue, condition == "no Catapult" ? Id.Box : Id.Catapult);
        if (condition == "Droll") ResolveSearchLock(94145021, false);
        if (condition == "Maxx C")
        {
            ClientCard maxx = Make(23434538, CardLocation.Grave);
            maxx.Controller = 1;
            duel.Fields[1].Graveyard.Add(maxx);
            BeginLink(maxx);
            duel.SolvingChainIndex = 1;
            ai.OnChainSolved(1);
            FinishChain();
        }
        ClientCard advance = LeaveHand(Id.Advance, CardLocation.SpellZone);
        if (condition == "spent")
        {
            ClientCard prior = Make(Id.Catapult, CardLocation.SpellZone);
            bot.SpellZone[1] = prior;
            NegateWithAsh(prior, Id.Catapult * 16);
            bot.SpellZone[1] = null;
            prior.Location = CardLocation.Grave;
            bot.Graveyard.Add(prior);
        }
        ClientCard statue = LeaveHand(Id.Statue, CardLocation.MonsterZone);
        if (condition != "live Statue") Disable(statue);
        if (condition == "disabled Advance") Disable(advance);
        if (condition == "second body") Body(Id.Box, 1);
        if (condition == "no Dark")
        {
            bot.SetInitialDeck(new[] { NamedCard.Get(Id.Fusion), NamedCard.Get(Id.Tanker) });
            while (bot.Deck.Count > 2) bot.Deck.RemoveAt(bot.Deck.Count - 1);
        }
        MainPhaseAction move = ai.OnSelectIdleCmd(Ignition(advance, 0));
        Check((move.Action == Action.Activate) == recover && !ai.HaveSelectedCards(),
            "Use Advance to clear a sole disabled Statue with " + condition);
        if (!recover) return;

        BeginLink(advance, Id.Advance * 16);
        Check(ai.OnSelectCard(new[] { statue }, 1, 1, HintMsg.Release, false).Single() == statue,
            "Release the actual disabled Statue");
        bot.MonsterZone[statue.Sequence] = null;
        duel.AddCard(CardLocation.Grave, statue, 0, bot.Graveyard.Count, (int)CardPosition.FaceUpAttack, statue.RawId);
        ai.OnMove(statue, 0, (int)CardLocation.MonsterZone, 0, (int)CardLocation.Grave);
        duel.SolvingChainIndex = 1;
        ai.OnChainSolved(1);
        FinishChain();

        var menu = duel.MainPhase = new MainPhase { CanEndPhase = true, CanBattlePhase = true };
        OfferHandEffect(menu, Id.Catapult, Id.Catapult * 16);
        Check(ai.OnSelectIdleCmd(menu).Action == Action.Activate, "Recheck the Catapult offer after release");
        BeginLink(LeaveHand(Id.Catapult, CardLocation.SpellZone, 1), Id.Catapult * 16);
        Check(ai.OnSelectCard(new[] { advance }, 1, 1, HintMsg.Destroy, false).Single() == advance,
            "Use the remaining Advance as Catapult's destruction target");
        duel.SolvingChainIndex = 1;
        ClientCard dark = DeckCard(Id.Dark);
        Check(ai.OnSelectCard(new[] { DeckCard(Id.Tanker), dark }, 1, 1, HintMsg.SpSummon, false).Single() == dark,
            "Recover Dark Golem through the new offer");
    }

    private static void HoundWithGiant(string condition)
    {
        bool extra = condition == "four others";
        bool burn = condition == "burn";
        Start(2, Id.Hound, Id.Box, Id.Wyvern, extra ? Id.Tanker : Id.AshBlossomJoyousSpring);
        bot.ExtraDeck.Remove(bot.ExtraDeck.First(c => c.Id == Id.Giant));
        ClientCard giant = Body(Id.Giant, 0);
        ClientCard hound = LeaveHand(Id.Hound, CardLocation.MonsterZone, 1);
        ClientCard tanker = null;
        if (extra)
        {
            tanker = LeaveHand(Id.Tanker, CardLocation.MonsterZone, 2);
            tanker.Position = (int)CardPosition.FaceDownDefence;
        }
        if (condition == "disabled Giant") Disable(giant);
        if (burn)
        {
            duel.Fields[1].LifePoints = 1000;
            Opponent(99267150, 0); // Five-Headed Dragon
            duel.AddCard(CardLocation.SpellZone, 0, 1, 1, (int)CardPosition.FaceDownDefence);
        }
        if (condition == "three others")
            Check(ai.OnSelectChain(new[] { hound }, new[] { Id.Hound * 16 }, new[] { true }) == 0,
                "Preserve Hunting Hound's mandatory burn");
        MainPhaseAction action = ai.OnSelectIdleCmd(Ignition(hound, 1));
        Check((action.Action == Action.Activate) == (condition != "three others"),
            "Recheck Hunting Hound's Fusion while controlling Giant with " + condition);
        if (!extra && !burn) return;
        BeginLink(hound, Id.Hound * 16 + 1);
        duel.SolvingChainIndex = 1;
        ClientCard fresh = bot.ExtraDeck.First(c => c.Id == Id.Giant);
        ClientCard howitzer = bot.ExtraDeck.First(c => c.Id == Id.Howitzer);
        Check(ai.OnSelectCard(new[] { fresh, howitzer }, 1, 1, HintMsg.SpSummon, false).Single() == (burn ? howitzer : fresh),
            "Use Howitzer for burn or another Giant with four independent materials");
        if (!extra) return;
        var offered = new[] { giant, hound, tanker, bot.Hand.Single(c => c.Id == Id.Box),
            bot.Hand.Single(c => c.Id == Id.Wyvern) }.ToList();
        for (int i = 0; i < 4; i++)
        {
            var picked = ai.OnSelectCard(offered, 1, 1, HintMsg.FusionMaterial, false).Single();
            Check(picked != giant && offered.Remove(picked), "Keep Giant while selecting offered Hound material " + (i + 1));
        }
        Check(offered.Single() == giant, "The face-down Tanker paid for the new Giant");
    }

    private static void RecoveryChecks()
    {
        foreach (string condition in new[] { "open", "Maxx C", "Droll", "disabled Advance", "no Catapult",
            "spent", "no Dark", "second body", "live Statue" }) ClearStatue(condition);
        foreach (string condition in new[] { "three others", "four others", "disabled Giant", "burn" })
            HoundWithGiant(condition);
    }

    private static void DirectMegaton(string condition, ClientCard megaton, MainPhase menu)
    {
        if (condition == "disabled") Disable(megaton);
        if (condition == "spent") megaton.Attacked = true;
        if (condition == "backrow")
            duel.AddCard(CardLocation.SpellZone, 0, 1, 0, (int)CardPosition.FaceDownDefence);
        if (condition == "reset")
        {
            int attack = (int)CardPosition.FaceUpAttack;
            int set = (int)CardPosition.FaceDownDefence;
            megaton.Position = set;
            ai.OnPosChange(megaton, attack, set);
            megaton.Position = attack;
            ai.OnPosChange(megaton, set, attack);
        }
        menu.SpecialSummonableCards.Add(bot.ExtraDeck.First(c => c.Id == Id.Gigant));
        MainPhaseAction move = ai.OnSelectIdleCmd(menu);
        Check(move.Action == (condition == "paid" ? Action.ToBattlePhase : Action.SpSummon),
            "Check spare attackers before replacing both with Gigant against an empty field, " + condition);
        if (condition != "paid") return;

        duel.Phase = DuelPhase.BattleStep;
        ai.OnNewPhase();
        BattlePhase battle = duel.BattlePhase;
        battle.CanMainPhaseTwo = true;
        battle.CanEndPhase = true;
        int attacks = 0;
        for (int turn = 0; turn < 4 && duel.Fields[1].LifePoints > 0; turn++)
        {
            battle.AttackableCards.Clear();
            foreach (var card in bot.GetFaceupMonsters().Where(c => !c.Attacked || c == megaton && attacks < 2))
            {
                card.CanDirectAttack = true;
                card.ActionIndex[1] = battle.AttackableCards.Count;
                battle.AttackableCards.Add(card);
                card.Attacked = false;
            }
            BattlePhaseAction attack = ai.OnSelectBattleCmd(battle);
            Check(attack.Action == BattlePhaseAction.BattleAction.Attack && attack.Index >= 0
                && attack.Index < battle.AttackableCards.Count, "Accept the new direct attack offer");
            ClientCard chosen = battle.AttackableCards[attack.Index];
            chosen.Attacked = true;
            if (chosen == megaton) attacks++;
            duel.Fields[1].LifePoints -= chosen.Attack;
        }
        Check(attacks == 2 && duel.Fields[1].LifePoints <= 0, "Take both offered Megaton strikes with enough support");
    }

    private static void GiantThroughProtection(string condition)
    {
        Start(2, Id.Town);
        ClientCard town = LeaveHand(Id.Town, CardLocation.SpellZone, 5);
        foreach (int id in new[] { Id.Giant, Id.Ballista })
            bot.ExtraDeck.Remove(bot.ExtraDeck.First(c => c.Id == id));
        ClientCard giant = Body(Id.Giant, 0);
        ClientCard ballista = Body(Id.Ballista, 5);
        bool piercing = condition == "piercing alone";
        bool protectedTarget = condition == "Thunder available";
        // Chengying only replaces effect destruction. Colossus also replaces battle destruction.
        ClientCard target = Opponent(condition == "Chengying" ? 96633955 : 15291624, 0, piercing);
        if (condition == "disabled") Disable(target);
        ClientCard grave = Make(condition == "no Thunder" ? Id.AshBlossomJoyousSpring : 31786629, CardLocation.Grave);
        grave.Controller = 1;
        UpdateStats(grave);
        duel.Fields[1].Graveyard.Add(grave);
        duel.Fields[1].LifePoints = giant.Attack - target.GetDefensePower() + (piercing ? 0 : ballista.Attack);
        MainPhaseAction move = ai.OnSelectIdleCmd(Ignition(ballista, 1));
        Check(move.Action == (protectedTarget ? Action.Activate : Action.ToBattlePhase),
            "Count Ballista's direct damage only after Giant can clear the field with " + condition);
        if (!protectedTarget) return;
        BeginLink(ballista, Id.Ballista * 16 + 1);
        Check(ai.OnSelectCard(new[] { town }, 1, 1, 0, false).Single() == town
            && ai.OnSelectCard(new[] { target }, 1, 1, 0, false).Single() == target,
            "Use Geartown and the offered Colossus to set up Giant's attack");
    }

    private static void GiantBattleTrigger(string condition, bool attack)
    {
        Start(2);
        duel.Phase = DuelPhase.BattleStep;
        ai.OnNewPhase();
        int id = condition == "Yubel" ? 78371393 : condition == "Mikanko" ? 81260679
            : condition == "Construct" ? 20366274 : 63845230; // Eater of Millions
        ClientCard defender = Opponent(id, 0, condition == "Construct");
        if (id == 63845230)
        {
            int power = condition == "stronger" ? 4600 : condition == "equal" ? 4500 : 500;
            UpdateValue(defender, Query.Attack, power);
            UpdateValue(defender, Query.Defence, power);
        }
        if (condition == "Moon Mirror Shield")
        {
            duel.AddCard(CardLocation.SpellZone, 19508728, 1, 0, (int)CardPosition.FaceUpAttack);
            defender.EquipCards.Add(duel.Fields[1].SpellZone[0]);
        }
        ClientCard giant = Body(Id.Giant, 0);
        giant.IsSpecialSummoned = true;
        giant.Attacked = condition == "another attack";
        if (condition == "disabled") Disable(giant);
        BattlePhase battle = duel.BattlePhase;
        battle.CanMainPhaseTwo = true;
        battle.AttackableCards.Add(giant);
        BattlePhaseAction move = ai.OnSelectBattleCmd(battle);
        Check(move.Action == (attack ? BattlePhaseAction.BattleAction.Attack : BattlePhaseAction.BattleAction.ToMainPhaseTwo),
            "Check Giant's battle lock against " + defender.Name + " with " + condition);
        if (!attack) return;
        bool cancel = condition == "lost lock";
        if (cancel || condition == "mandatory") Disable(giant);
        var target = ai.OnSelectCard(new[] { defender }, 1, 1, HintMsg.AttackTarget, condition != "mandatory");
        Check(cancel ? target.Count == 0 : target.Single() == defender,
            "Recheck the offered target and cancellation after " + condition);
        if (cancel)
            Check(ai.OnSelectBattleCmd(battle).Action == BattlePhaseAction.BattleAction.ToMainPhaseTwo,
                "Do not repeat a cancelled attack after Giant loses its effect");
    }

    private static void ProtectedDirect(int attacker, string condition)
    {
        Start(2);
        duel.Phase = DuelPhase.BattleStep;
        ai.OnNewPhase();
        if (condition != "open field")
            duel.AddCard(CardLocation.SpellZone, 0, 1, 0, (int)CardPosition.FaceDownDefence);
        ClientCard lead = Body(attacker, 0);
        ClientCard giant = Body(Id.Giant, 1);
        ClientCard tanker = Body(Id.Tanker, 2);
        if (condition == "disabled") Disable(lead);
        duel.Fields[1].LifePoints = condition == "both lethal" ? lead.Attack : condition == "Giant only" ? 4500 : 8000;
        BattlePhase battle = duel.BattlePhase;
        battle.CanMainPhaseTwo = true;
        var offers = condition == "reversed" ? new[] { lead, tanker, giant } : new[] { giant, tanker, lead };
        foreach (ClientCard card in offers)
        {
            card.CanDirectAttack = card != lead || condition != "no direct attack";
            card.ActionIndex[(int)BattlePhaseAction.BattleAction.Attack] = battle.AttackableCards.Count;
            battle.AttackableCards.Add(card);
        }
        ClientCard expected = condition == "Giant only" ? giant
            : condition == "disabled" || condition == "no direct attack" || condition == "open field" ? tanker : lead;
        BattlePhaseAction move = ai.OnSelectBattleCmd(battle);
        Check(move.Action == BattlePhaseAction.BattleAction.Attack && offers[move.Index] == expected,
            "Choose " + expected.Name + " for a direct attack with " + lead.Name + " and " + condition);
    }

    private static void DirectOffer()
    {
        Start(2);
        duel.Phase = DuelPhase.BattleStep;
        duel.Fields[1].LifePoints = 3000;
        ai.OnNewPhase();
        BattlePhase battle = duel.BattlePhase;
        battle.CanMainPhaseTwo = true;
        ClientCard first = Body(Id.Wyvern, 0);
        ClientCard second = Body(Id.Giant, 1);
        second.ActionIndex[1] = 1;
        battle.AttackableCards.Add(first);
        battle.AttackableCards.Add(second);
        first.CanDirectAttack = true;
        second.CanDirectAttack = false;
        BattlePhaseAction action = ai.OnSelectBattleCmd(battle);
        Check(action.Action == BattlePhaseAction.BattleAction.Attack && action.Index == 0,
            "Do not use a larger monster without a direct attack offer");
        first.CanDirectAttack = false;
        Check(ai.OnSelectBattleCmd(battle).Action == BattlePhaseAction.BattleAction.ToMainPhaseTwo,
            "Enter Main Phase 2 if neither attacker has a direct attack");
        battle.CanMainPhaseTwo = false;
        battle.CanEndPhase = true;
        Check(ai.OnSelectBattleCmd(battle).Action == BattlePhaseAction.BattleAction.ToEndPhase,
            "Use End Phase when that is the only remaining command");
    }

    private static void TankerAfterGiant(string condition)
    {
        Start(2, Id.Hound, Id.Statue, Id.Tanker, Id.Catapult, Id.Dark);
        ClientCard dark = LeaveHand(Id.Dark, condition == "no revival" ? CardLocation.Removed : CardLocation.Grave);
        bot.ExtraDeck.Remove(bot.ExtraDeck.First(c => c.Id == Id.Giant));
        Body(Id.Giant, 0);
        ClientCard core = Opponent(23893227, 0); // Cyber Dragon Core
        if (condition == "too little damage") UpdateValue(core, Query.Attack, 801);
        if (condition == "backrow")
            duel.AddCard(CardLocation.SpellZone, 0, 1, 0, (int)CardPosition.FaceDownDefence);
        var menu = duel.MainPhase = new MainPhase { CanEndPhase = true, CanBattlePhase = true };
        foreach (int id in new[] { Id.Hound, Id.Statue, Id.Tanker })
        {
            var next = bot.Hand.Single(c => c.Id == id);
            next.ActionIndex[(int)Action.Summon] = menu.SummonableCards.Count;
            menu.SummonableCards.Add(next);
        }
        ClientCard tanker = menu.SummonableCards[2];
        if (condition != "open")
        {
            // Other legal lines can still begin with Tanker. Isolate the finish condition.
            ai.Executor.SetCard(ExecutorType.Summon, tanker, 0);
            MethodInfo finish = ai.Executor.GetType().GetMethod("TankerAfterGiant", BindingFlags.Instance | BindingFlags.NonPublic);
            Check(finish != null && !(bool)finish.Invoke(ai.Executor, null), "Do not predict the Tanker finish with " + condition);
            return;
        }
        MainPhaseAction move = ai.OnSelectIdleCmd(menu);
        Check(move.Action == Action.Summon && move.Index == 2, "Prefer Tanker beside Giant against Core");
        LeaveHand(Id.Tanker, CardLocation.MonsterZone, 1);
        duel.SummoningCards.Add(tanker);
        duel.LastSummonPlayer = 0;
        ai.OnSummoning();
        duel.SummoningCards.Clear();
        Check(ai.OnSelectChain(new[] { tanker }, new[] { Id.Tanker * 16 }, new[] { false }) == 0,
            "Accept Tanker to restore the missing attack");
        BeginLink(tanker, Id.Tanker * 16);
        duel.SolvingChainIndex = 1;
        Check(ai.OnSelectCard(new[] { bot.Hand.Single(c => c.Id == Id.Hound), dark }, 1, 1,
            HintMsg.SpSummon, false).Single() == dark, "Revive the actual Dark Golem over hand Hound");
    }

    private static void NegateDuster()
    {
        ClientCard crossout = Make(65681983, CardLocation.SpellZone);
        crossout.Controller = 1;
        BeginLink(crossout);
        duel.SolvingChainIndex = 1;
        duel.AddCard(CardLocation.Removed, Id.HarpiesFeatherDuster, 1, 0, (int)CardPosition.FaceUpAttack);
        ai.OnMove(duel.Fields[1].Banished.Single(), 1, (int)CardLocation.Deck, 1, (int)CardLocation.Removed);
        ai.OnChainSolved(1);
        FinishChain();
    }

    private static void DusterBeforeBoost(ClientCard tanker, string condition, bool clear)
    {
        if (condition == "negated Duster") NegateDuster();
        var menu = duel.MainPhase = new MainPhase { CanEndPhase = true, CanBattlePhase = true };
        if (condition == "reversed") OfferHandEffect(menu, Id.HarpiesFeatherDuster);
        if (condition != "no boost offer")
        {
            menu.ActivableIndexes.Add(menu.ActivableCards.Count);
            menu.ActivableCards.Add(tanker);
            menu.ActivableDescs.Add(Id.Tanker * 16 + 1);
        }
        if (condition != "reversed") OfferHandEffect(menu, Id.HarpiesFeatherDuster);
        if (condition == "set Duster")
            LeaveHand(Id.HarpiesFeatherDuster, CardLocation.SpellZone, 2).Position = (int)CardPosition.FaceDownDefence;
        MainPhaseAction move = ai.OnSelectIdleCmd(menu);
        ClientCard selected = move.Action == Action.Activate ? menu.ActivableCards[move.Index] : null;
        Check((selected != null && selected.Id == Id.HarpiesFeatherDuster) == clear && !ai.HaveSelectedCards(),
            "Check Duster before giving up Fortress against one unknown set with " + condition);
        if (!clear)
        {
            if (condition == "set Duster" || condition == "negated Duster" || condition == "spare Advance")
                Check(selected == tanker, "Keep Tanker's live boost with " + condition);
            return;
        }
        BeginLink(LeaveHand(Id.HarpiesFeatherDuster, CardLocation.SpellZone, 2));
        duel.SolvingChainIndex = 1;
        duel.Fields[1].SpellZone[0] = null;
        ai.OnChainSolved(1);
        FinishChain();
        bot.SpellZone[2] = null;
        duel.AddCard(CardLocation.Grave, selected, 0, bot.Graveyard.Count, (int)CardPosition.FaceUpAttack, selected.RawId);
        ai.OnMove(selected, 0, (int)CardLocation.SpellZone, 0, (int)CardLocation.Grave);
        Check(ai.OnSelectIdleCmd(Ignition(tanker, 1)).Action == Action.Activate,
            "Recheck the offered Tanker boost after the set card leaves");
    }

    private static void TankerBoost(string condition, bool activate, bool duster = false)
    {
        bool spare = condition == "spare Advance" || condition == "Advance unavailable";
        var resources = new[] { Id.Fortress, Id.Statue, Id.Tanker, Id.Dark }.ToList();
        if (spare) resources.Add(Id.Advance);
        if (duster) resources.Add(Id.HarpiesFeatherDuster);
        Start(2, resources.ToArray());
        LeaveHand(Id.Statue, CardLocation.Grave);
        ClientCard fortress = LeaveHand(Id.Fortress, CardLocation.SpellZone);
        ClientCard advance = spare ? LeaveHand(Id.Advance, CardLocation.SpellZone, 1) : null;
        ClientCard giant = Body(Id.Giant, 0);
        ClientCard tanker = LeaveHand(Id.Tanker, CardLocation.MonsterZone, 1);
        ClientCard dark = LeaveHand(Id.Dark, CardLocation.MonsterZone, 2);
        UpdateValue(dark, Query.Alias, Id.Golem);
        if (condition == "disabled Giant") Disable(giant);
        Opponent(69248256, 0);
        Opponent(84815190, 1);
        if (condition == "hidden")
        {
            duel.Fields[1].MonsterZone[0] = null;
            duel.AddCard(CardLocation.MonsterZone, 0, 1, 0, (int)CardPosition.FaceDownDefence);
        }
        if (condition == "protected")
        {
            Opponent(15291624, 0);
            ClientCard thunder = Make(31786629, CardLocation.Grave);
            thunder.Controller = 1;
            UpdateStats(thunder);
            duel.Fields[1].Graveyard.Add(thunder);
        }
        duel.AddCard(CardLocation.SpellZone, 0, 1, 0, (int)CardPosition.FaceDownDefence);
        if (condition == "two sets") duel.AddCard(CardLocation.SpellZone, 0, 1, 1, (int)CardPosition.FaceDownDefence);
        // Giant deals 1700 + 1500. Dark and Tanker add 4300, or 5500 after the boost.
        duel.Fields[1].LifePoints = condition == "already lethal" ? 7500 : condition == "one short" ? 8701
            : condition == "exact" ? 8700 : 8000;
        if (duster)
        {
            DusterBeforeBoost(tanker, condition, activate);
            return;
        }
        MainPhaseAction move = ai.OnSelectIdleCmd(Ignition(tanker, 1));
        Check((move.Action == Action.Activate) == activate, "Check Tanker's attack boost with " + condition);
        if (!activate) return;
        bool linked = condition == "exact";
        if (linked) BeginLink(tanker, Id.Tanker * 16 + 1);
        if (condition == "Advance unavailable")
        {
            bot.SpellZone[advance.Sequence] = null;
            duel.AddCard(CardLocation.Removed, advance, 0, 0, (int)CardPosition.FaceUpAttack, advance.RawId);
            ai.OnMove(advance, 0, (int)CardLocation.SpellZone, 0, (int)CardLocation.Removed);
        }
        var offers = new[] { tanker, dark, giant, fortress }.ToList();
        if (advance != null && advance.Location == CardLocation.SpellZone) offers.Add(advance);
        if (linked) offers.Reverse();
        ClientCard target = ai.OnSelectCard(offers, 1, 1, HintMsg.Destroy, false).Single();
        Check(target == (condition == "spare Advance" ? advance : fortress) && !ai.HaveSelectedCards(),
            "Destroy the offered Spell to boost both attackers");
        if (!linked) BeginLink(tanker, Id.Tanker * 16 + 1);
        duel.SolvingChainIndex = 1;
        bot.SpellZone[target.Sequence] = null;
        duel.AddCard(CardLocation.Grave, target, 0, bot.Graveyard.Count, (int)CardPosition.FaceUpAttack, target.RawId);
        ai.OnMove(target, 0, (int)CardLocation.SpellZone, 0, (int)CardLocation.Grave);
        if (condition != "missing update")
        {
            UpdateValue(tanker, Query.Attack, 1900);
            UpdateValue(dark, Query.Attack, 3600);
        }
        ai.OnChainSolved(1);
        FinishChain();
        if (target == fortress)
            Check(ai.OnSelectEffectYn(fortress, Id.Fortress * 16) == (condition == "missing update"),
                "Skip optional Fortress revival only with observed lethal, " + condition);
    }

    private static void TwoSetBoost(string condition, bool boost)
    {
        bool duster = condition == "Duster" || condition == "negated Duster";
        Start(2, Id.Fortress, Id.Tanker, Id.Dark, duster ? Id.HarpiesFeatherDuster : Id.Statue);
        if (!duster) LeaveHand(Id.Statue, CardLocation.Grave);
        if (condition == "negated Duster") NegateDuster();
        ClientCard fortress = LeaveHand(Id.Fortress, CardLocation.SpellZone);
        ClientCard giant = Body(Id.Giant, 0);
        ClientCard tanker = LeaveHand(Id.Tanker, CardLocation.MonsterZone, 1);
        ClientCard dark = LeaveHand(Id.Dark, CardLocation.MonsterZone, 2);
        UpdateValue(dark, Query.Alias, Id.Golem);
        if (condition == "disabled Giant") Disable(giant);
        if (condition == "hidden") duel.AddCard(CardLocation.MonsterZone, 0, 1, 0, (int)CardPosition.FaceDownDefence);
        else
        {
            ClientCard moYe = Opponent(20001443, 0);
            if (condition == "disabled Mo Ye") Disable(moYe);
        }
        for (int i = 0; i < (condition == "three sets" ? 3 : 2); i++)
            duel.AddCard(CardLocation.SpellZone, 0, 1, i, (int)CardPosition.FaceDownDefence);
        if (condition == "face-up spell")
            duel.AddCard(CardLocation.SpellZone, 47355498, 1, 5, (int)CardPosition.FaceUpAttack);
        // The earlier Impermanence expired. Giant deals 2800 over Mo Ye, then the two direct attacks add 4300 or 5500.
        duel.Fields[1].LifePoints = condition == "already lethal" ? 7100 : condition == "exact" ? 8300
            : condition == "one short" ? 8301 : 8000;
        var menu = Ignition(tanker, 1);
        if (duster) OfferHandEffect(menu, Id.HarpiesFeatherDuster);
        MainPhaseAction move = ai.OnSelectIdleCmd(menu);
        ClientCard selected = move.Action == Action.Activate ? menu.ActivableCards[move.Index] : null;
        Check((selected == tanker) == boost && (condition != "Duster" || selected == bot.Hand.Single()),
            "Recheck the Tanker boost against Mo Ye and two sets with " + condition);
        if (boost)
            Check(ai.OnSelectCard(new[] { tanker, giant, dark, fortress }, 1, 1, HintMsg.Destroy, false).Single() == fortress,
                "Spend Fortress for the two direct attacks with " + condition);
    }

    private static void FinishChecks()
    {
        foreach (string condition in new[] { "paid", "missing movement", "disabled", "spent", "backrow", "reset" })
            MegatonChecks(MegatonBoard.SoulResonator, condition);
        foreach (string condition in new[] { "no Thunder", "disabled", "Chengying", "piercing alone", "Thunder available" })
            GiantThroughProtection(condition);
        DirectOffer();
        foreach (string condition in new[] { "disabled", "Yubel", "Mikanko", "stronger", "equal", "Moon Mirror Shield" })
            GiantBattleTrigger(condition, false);
        foreach (string condition in new[] { "Eater", "Construct", "another attack", "lost lock", "mandatory" })
            GiantBattleTrigger(condition, true);
        foreach (string condition in new[] { "disabled", "no direct attack", "open field", "Giant only", "set backrow", "reversed" })
            ProtectedDirect(Id.Dark, condition);
        foreach (int id in new[] { Id.Dark, Id.Golem, Id.Ultimate, Id.Megaton, Id.Hound })
            ProtectedDirect(id, "both lethal");
        foreach (string condition in new[] { "open", "no revival", "too little damage", "backrow" })
            TankerAfterGiant(condition);
        foreach (string condition in new[] { "already lethal", "one short", "disabled Giant", "hidden", "protected", "two sets" })
            TankerBoost(condition, false);
        foreach (string condition in new[] { "Swordsoul", "exact", "spare Advance", "Advance unavailable", "missing update" })
            TankerBoost(condition, true);
        foreach (string condition in new[] { "one short", "disabled Giant", "set Duster", "negated Duster", "spare Advance", "no boost offer" })
            TankerBoost(condition, false, true);
        TankerBoost("Swordsoul", true, true);
        TankerBoost("reversed", true, true);
        foreach (string condition in new[] { "already lethal", "one short", "disabled Giant", "hidden", "three sets",
            "face-up spell", "Duster" })
            TwoSetBoost(condition, false);
        foreach (string condition in new[] { "open", "exact", "disabled Mo Ye", "negated Duster" })
            TwoSetBoost(condition, true);
    }

    private static void FortressFallback(string condition)
    {
        int extra = condition == "Geartown" ? Id.Town : condition == "Advance" ? Id.Advance
            : condition == "spent Statue" ? Id.Statue : Id.HarpiesFeatherDuster;
        Start(2, Id.Statue, Id.Fortress, Id.Catapult, Id.CalledByTheGrave, extra, Id.InfiniteImpermanence);
        LeaveHand(Id.CalledByTheGrave, CardLocation.Grave);
        ClientCard chixiao = Opponent(69248256, 0);
        Opponent(84815190, 1);
        duel.AddCard(CardLocation.SpellZone, 0, 1, 0, (int)CardPosition.FaceDownDefence);
        ClientCard taia = Make(56495147, CardLocation.Grave);
        taia.Controller = 1;
        UpdateStats(taia);
        duel.Fields[1].Graveyard.Add(taia);
        if (condition == "disabled Chixiao") Disable(chixiao);
        if (condition == "spent Chixiao")
        {
            BeginLink(chixiao, chixiao.Id * 16);
            duel.SolvingChainIndex = 1;
            ai.OnChainSolved(1);
            FinishChain();
        }
        if (extra == Id.Statue)
        {
            ClientCard first = LeaveHand(Id.Statue, CardLocation.MonsterZone);
            TributeStatue(first);
            NegateWithAsh(first, Id.Statue * 16);
        }
        if (condition == "no Dark")
        {
            bot.SetInitialDeck(new[] { NamedCard.Get(Id.Fusion), NamedCard.Get(Id.Wyvern) });
            while (bot.Deck.Count > 2) bot.Deck.RemoveAt(bot.Deck.Count - 1);
        }
        ClientCard fortress = LeaveHand(Id.Fortress, CardLocation.SpellZone);
        if (condition == "disabled Fortress") Disable(fortress);
        ClientCard fuel = extra == Id.Town || extra == Id.Advance
            ? LeaveHand(extra, CardLocation.SpellZone, extra == Id.Town ? 5 : 1) : null;
        var menu = duel.MainPhase = new MainPhase { CanEndPhase = true, CanBattlePhase = true };
        if (extra == Id.HarpiesFeatherDuster && condition != "reversed") OfferHandEffect(menu, extra);
        int index = menu.ActivableCards.Count;
        OfferHandEffect(menu, Id.Catapult, Id.Catapult * 16);
        if (condition == "reversed") OfferHandEffect(menu, extra);
        ClientCard statue = bot.Hand.Single(c => c.Id == Id.Statue);
        if (extra != Id.Statue) menu.SummonableCards.Add(statue);
        if (condition != "no special offer") menu.SpecialSummonableCards.Add(statue);
        bool protect = condition == "live" || condition == "reversed";
        MainPhaseAction move = ai.OnSelectIdleCmd(menu);
        Check(protect ? move.Action == Action.SpSummon && move.Index == 0 : move.Action == Action.Activate && move.Index == index,
            "Preserve the sole live Fortress for Statue under queue pressure with " + condition);
        if (fuel == null) return;
        BeginLink(LeaveHand(Id.Catapult, CardLocation.SpellZone, 2), Id.Catapult * 16);
        Check(ai.OnSelectCard(new[] { fortress, fuel }, 1, 1, HintMsg.Destroy, false).Single() == fuel,
            "Catapult uses " + fuel.Name + " instead of Fortress");
    }

    private static void ProtectedMoYe(string condition, bool protect)
    {
        Start(2, Id.Statue, Id.InfiniteImpermanence, Id.Fortress, Id.Catapult, Id.CalledByTheGrave,
            condition == "spent normal" ? Id.Wyvern : condition == "other fuel" ? Id.Advance : Id.Catapult);
        LeaveHand(Id.InfiniteImpermanence, CardLocation.Grave);
        if (condition == "hidden") duel.AddCard(CardLocation.MonsterZone, 0, 1, 0, (int)CardPosition.FaceDownDefence);
        else Opponent(20001443, 0);
        int sets = condition == "one set" ? 1 : condition == "three sets" ? 3 : 2;
        for (int i = 0; i < sets; i++)
            duel.AddCard(CardLocation.SpellZone, 0, 1, i, (int)CardPosition.FaceDownDefence);
        duel.AddCard(CardLocation.Removed, 23434538, 1, 0, (int)CardPosition.FaceUpAttack);
        LeaveHand(Id.CalledByTheGrave, CardLocation.Grave, 1);
        ClientCard fortress = LeaveHand(Id.Fortress, CardLocation.SpellZone);
        BeginLink(fortress);
        duel.SolvingChainIndex = 1;
        ai.OnChainSolved(1);
        FinishChain();
        if (condition == "disabled Fortress") Disable(fortress);
        if (condition == "other fuel") LeaveHand(Id.Advance, CardLocation.SpellZone, 1);
        if (condition == "spent normal") SpentWyvern();
        if (condition == "one Catapult") LeaveHand(Id.Catapult, CardLocation.Grave, bot.Graveyard.Count);
        if (condition == "no Tanker")
        {
            var remaining = new[] { Id.Dark, Id.Wyvern, Id.Box, Id.Statue, Id.Fusion, Id.Hound };
            bot.SetInitialDeck(remaining.Select(id => NamedCard.Get(id)));
            while (bot.Deck.Count > remaining.Length) bot.Deck.RemoveAt(bot.Deck.Count - 1);
        }
        duel.Fields[1].LifePoints = condition == "exact" ? 8300 : condition == "short" ? 8301
            : condition == "unboosted" ? 7100 : 8000;
        var menu = duel.MainPhase = new MainPhase { CanEndPhase = true, CanBattlePhase = true };
        ClientCard statue = bot.Hand.Single(c => c.Id == Id.Statue);
        if (condition != "no special offer") menu.SpecialSummonableCards.Add(statue);
        if (condition != "no normal offer" && condition != "spent normal")
        {
            menu.SummonableCards.Add(statue);
            menu.MonsterSetableCards.Add(statue);
        }
        foreach (ClientCard catapult in bot.Hand.Where(c => c.Id == Id.Catapult))
        {
            menu.ActivableIndexes.Add(menu.ActivableCards.Count);
            menu.ActivableCards.Add(catapult);
            menu.ActivableDescs.Add(Id.Catapult * 16);
            menu.SpellSetableCards.Add(catapult);
        }
        MainPhaseAction move = ai.OnSelectIdleCmd(menu);
        Check(protect ? move.Action == Action.SpSummon && menu.SpecialSummonableCards[move.Index] == statue
            : move.Action == Action.Activate && menu.ActivableCards[move.Index].Id == Id.Catapult,
            "Preserve the normal summon for Tanker against Mo Ye with " + condition);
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
            Check(held > 0 && gate.CurrentCount == 0, "Hold every search slot during the Mo Ye fallback");
            foreach (string condition in new[] { "two sets", "exact", "one Catapult" })
                ProtectedMoYe(condition, true);
            foreach (string condition in new[] { "short", "unboosted", "hidden", "one set", "three sets",
                "no normal offer", "no special offer", "spent normal", "other fuel", "disabled Fortress", "no Tanker" })
                ProtectedMoYe(condition, false);
            foreach (string condition in new[] { "no special offer", "spent Statue", "disabled Fortress", "disabled Chixiao",
                "spent Chixiao", "no Dark", "Geartown", "Advance", "live", "reversed" })
                FortressFallback(condition);
            StartAdvance();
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
        foreach (string condition in new[] { "open", "linked", "Fusion held", "unboosted", "boost limit" })
            CatapultAfterDraw(condition, true);
        foreach (string condition in new[] { "one defender", "no Fortress", "sole Fortress", "no Statue offer",
            "normal available", "Macro Cosmos", "Giant unavailable", "already lethal", "insufficient" })
            CatapultAfterDraw(condition, false);
        GolemSearch(false);
        GolemSearch(true);
        foreach (string condition in new[] { "one defender", "no Fortress", "no discard", "Fusion held", "second body",
            "Called By", "spent Statue", "normal available", "Macro Cosmos", "no alias", "no Statue offer",
            "no Fusion offer", "insufficient" })
            SearchStatueAfterDark(condition, false);
        SearchStatueAfterDark("open", true);
        SearchStatueAfterDark("reversed", true);
        foreach (string condition in new[] { "Ballista exact", "insufficient", "no Urgent offer", "one defender",
            "no Fortress", "sole Fortress", "normal available", "Macro Cosmos" })
            CatapultAfterDraw(condition, false, true);
        foreach (string condition in new[] { "open", "linked", "Ballista short" })
            CatapultAfterDraw(condition, true, true);
        foreach (string condition in new[] { "short", "backrow", "Necrovalley", "Macro Cosmos", "Called By", "spent Tanker",
            "spent boost", "spent Statue", "normal available", "Golem competing", "disabled Fortress", "no Dark",
            "no Tanker offer", "defender gone" })
            TankerBeforeGiant(condition, false);
        foreach (string condition in new[] { "open", "exact", "Fusion held" })
            TankerBeforeGiant(condition, true);
        foreach (string condition in new[] { "chain end only", "draw only", "response", "no ignition", "Main2",
            "Ballista exact", "insufficient", "no Catapult", "normal available", "no Fortress" })
            DrawnSchedule(condition, false);
        foreach (string condition in new[] { "native timing", "draw and chain end", "no Catapult offer" })
            DrawnSchedule(condition, true);
        FusionChecks();
        foreach (string condition in new[] { "restricted offer", "repeated", "reversed", "together", "two Dark Golems" })
            GiantMaterials(condition);
        ScheduleChecks(false);
        ScheduleChecks(true);
        ScheduleLinks(false);
        ScheduleLinks(true);
        foreach (string condition in new[] { "hidden", "Macro Cosmos", "Fissure", "Necrovalley" })
            ScheduleRevival(Id.Statue, condition);
        foreach (int id in new[] { Id.Statue, Id.Wyvern, Id.Tanker, Id.Box, Id.Hound })
            ScheduleRevival(id, "open");
        SearchAlternatives();
        CatapultWithDark(false);
        CatapultWithDark(true);
        foreach (int turns in new[] { 2, 0, 1 })
        {
            CalledTanker(Id.Statue, turns);
            CalledTanker(Id.Catapult, turns);
        }
        foreach (string condition in new[] { "Dark in hand", "both Dark Golems banished", "Ash", "open", "reversed", "new turn" })
            TankerStatue(condition);
        foreach (string condition in new[] { "Fusion drawn", "Droll", "spent Dark" })
            TankerAlternatives(condition, Id.Golem);
        foreach (string condition in new[] { "spent boost", "Macro Cosmos", "Crossout", "original Golem" })
            TankerAlternatives(condition, Id.Statue);
        TankerAlternatives("Geartown", Id.Wyvern);
        TankerAlternatives("reversed", Id.Wyvern);
        foreach (string condition in new[] { "none left", "Dark banished", "Called By", "spent Tanker",
            "Necrovalley", "one zone", "disabled Giant", "no Tanker offer" })
            StatueAfterGiant(condition, false);
        foreach (string condition in new[] { "Dark held", "open", "reversed", "one left", "last Golems spent" })
            StatueAfterGiant(condition, true);
        BattleChecks();
        foreach (MegatonBoard board in Enum.GetValues(typeof(MegatonBoard)))
            MegatonChecks(board);
        SingleAttack();
        ImpermanenceChecks();
        foreach (string condition in new[] { "disabled", "spent", "no public cost", "no starter", "Fortress" })
            ChixiaoChecks(condition, false);
        foreach (string condition in new[] { "Colossus", "Wyvern", "Statue", "reversed", "linked", "unavailable", "new turn" })
            ChixiaoChecks(condition, true);
        foreach (string condition in new[] { "no Tanker", "no Wyvern", "normal only", "no Ballista", "no target", "open", "reversed" })
            ChixiaoRecovery(condition);
        foreach (string condition in new[] { "no Wyrm", "face up", "negated Duster", "Droll", "no starter", "no Duster offer" })
            EarlyDuster(condition, false);
        foreach (string condition in new[] { "Wyvern", "Statue", "Town first", "Town last" })
            EarlyDuster(condition, true);
        RecoveryChecks();
        FinishChecks();
        BudgetChecks();
        ProtectedMoYe("ordinary search", true);
        Console.WriteLine("Passed {0} AncientGear checks.", checks);
        return 0;
    }
}
