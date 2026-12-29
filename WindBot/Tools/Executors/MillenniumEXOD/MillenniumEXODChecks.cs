using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using WindBot;
using WindBot.Game;
using WindBot.Game.AI;
using YGOSharp.OCGWrapper;
using YGOSharp.OCGWrapper.Enums;
using Command = WindBot.Game.MainPhaseAction.MainAction;

// Synthetic offers and observed transitions, independent of the native tests in openings.json.
// Keep IDs local so this harness can also check an archive predating the registration.
internal static class MillenniumEXODChecks
{
    private const int Heart = 54475145, Golem = 74169516, Shield = 1164211, Sengenjin = 38775407;
    private const int Gaia = 73129314, Temple = 63017368, Ankh = 37613663, Incarnate = 83257450;
    private const int Fires = 23617756, Blaze = 402416, Ash = 14558127, Imperm = 10045474;
    private const int Arm = 7902349, BlueEyes = 89631139;
    private static readonly int[] Pieces = { Arm, 8124921, 44519536, 70903634, 33396948 };
    private static Deck deck;
    private static List<NamedCard> remaining;
    private static Duel duel;
    private static GameAI ai;
    private static ClientField bot;
    private static int passed;

    private static void Check(bool success, string message)
    {
        if (!success) throw new InvalidOperationException("FAIL " + message);
        Console.WriteLine("PASS " + message);
        ++passed;
    }

    private static int Code(NamedCard card)
    {
        return NamedCard.IsAltartAlias(card.Id, card.Alias) ? card.Alias : card.Id;
    }

    private static int Desc(int id, int offset)
    {
        return ai.Executor.Util.GetStringId(id, offset);
    }

    private static void Update(ClientCard card, bool disabled = false)
    {
        var data = card.Data;
        bool placed = card.Location == CardLocation.SpellZone && data.HasType(CardType.Monster);
        using (var stream = new MemoryStream())
        using (var writer = new BinaryWriter(stream))
        using (var reader = new BinaryReader(stream))
        {
            writer.Write((int)(Query.Type | Query.Level | Query.Attack | Query.Defence | Query.Status));
            writer.Write(placed ? (int)(CardType.Spell | CardType.Continuous) : data.Type);
            writer.Write(placed ? 0 : data.Level);
            writer.Write(Math.Max(0, data.Attack));
            writer.Write(Math.Max(0, data.Defense));
            writer.Write(disabled ? 1 : 0);
            stream.Position = 0;
            card.Update(reader, duel);
        }
    }

    private static ClientCard Make(int id, CardLocation location, int slot = 0, int player = 0)
    {
        var card = new ClientCard(id, location, slot, (int)CardPosition.FaceUpAttack) { Controller = player };
        Update(card);
        if (location != CardLocation.Deck)
            duel.AddCard(location, card, player, slot, card.Position, id);
        return card;
    }

    private static ClientCard Move(ClientCard card, CardLocation location, int slot = 0)
    {
        CardLocation old = card.Location;
        duel.RemoveCard(old, card, 0, card.Sequence);
        duel.AddCard(location, card, 0, slot, (int)CardPosition.FaceUpAttack, card.RawId);
        Update(card);
        ai.OnMove(card, 0, (int)old, 0, (int)location);
        return card;
    }

    private static void Start(int turn, params int[] hand)
    {
        StartWithGrave(turn, new int[0], hand);
    }

    private static void StartWithGrave(int turn, int[] grave, params int[] hand)
    {
        duel = new Duel { Turn = turn, Player = 0, Phase = DuelPhase.Main1, IsNewRule = true, IsNewRule2020 = true };
        bot = duel.Fields[0];
        bot.Init(deck.Cards.Count - hand.Length - grave.Length, 0, 0);
        duel.Fields[1].Init(40, 0, 1);
        duel.Fields[1].LifePoints = bot.LifePoints = 8000;
        remaining = deck.Cards.ToList();
        foreach (int id in hand.Concat(grave))
        {
            var printing = remaining.First(card => Code(card) == id);
            remaining.Remove(printing);
            Make(printing.Id, bot.Hand.Count < hand.Length ? CardLocation.Hand : CardLocation.Grave);
        }
        bot.SetInitialDeck(remaining);
        foreach (var printing in deck.ExtraCards)
            Make(printing.Id, CardLocation.Extra, bot.ExtraDeck.Count);
        ai = new GameAI(new GameClient(new WindBotInfo
        {
            Chat = false, Deck = "MillenniumEXOD", Dialog = "default"
        }), duel);
        ai.Executor = DecksManager.Instantiate(ai, duel);
        ai.OnNewTurn();
        ai.OnNewPhase();
    }

    private static ClientCard InHand(int id)
    {
        return bot.Hand.First(c => c.Id == id);
    }

    private static void Link(ClientCard card, int desc = 0)
    {
        duel.LastChainLocation = card.Location;
        ai.OnChaining(card, card.Controller);
        duel.ChainTargetOnly.Clear();
        duel.CurrentChain.Add(card);
        duel.CurrentChainInfo.Add(new ChainInfo(card, card.Controller, desc));
        duel.LastChainPlayer = card.Controller;
    }

    private static void EndChain()
    {
        duel.SolvingChainIndex = 1;
        ai.OnChainSolved(1);
        ai.OnChainEnd();
        duel.LastChainPlayer = -1;
        duel.LastChainLocation = 0;
        duel.CurrentChain.Clear();
        duel.CurrentChainInfo.Clear();
        duel.ChainTargets.Clear();
        duel.LastChainTargets.Clear();
        duel.ChainTargetOnly.Clear();
        duel.NegatedChainIndexList.Clear();
        duel.SolvingChainIndex = 0;
    }

    private static void AshFirstLink()
    {
        Link(Make(Ash, CardLocation.Grave, 0, 1));
        duel.SolvingChainIndex = 2;
        duel.NegatedChainIndexList.Add(1);
        ai.OnChainSolved(2);
        EndChain();
    }

    private static MainPhaseAction Menu(params ClientCard[] cards)
    {
        var menu = duel.MainPhase = new MainPhase { CanEndPhase = true, CanBattlePhase = duel.Turn > 1 };
        foreach (ClientCard card in cards)
        {
            menu.ActivableIndexes.Add(menu.ActivableCards.Count);
            menu.ActivableCards.Add(card);
            int desc = card.Id == Ankh || card.Id == Blaze || card.Location == CardLocation.Hand && card.IsSpell()
                ? 0 : Desc(card.Id, card.Location == CardLocation.SpellZone && card.Id != Temple ? 1 : 0);
            menu.ActivableDescs.Add(desc);
        }
        return ai.OnSelectIdleCmd(menu);
    }

    private static bool Picks(ClientCard expected, params ClientCard[] cards)
    {
        var action = Menu(cards);
        return action.Action == Command.Activate && cards[action.Index] == expected;
    }

    private static bool Offer(ClientCard card, int offset)
    {
        return ai.OnSelectChain(new[] { card }, new[] { Desc(card.Id, offset) }, new[] { false }) == 0;
    }

    private static void HeartOpening(bool reverse)
    {
        Start(1, Heart, Shield, Golem, Ash, Imperm);
        var heart = InHand(Heart);
        var shield = InHand(Shield);
        var offers = new[] { shield, InHand(Golem), heart };
        if (reverse) Array.Reverse(offers);
        Check(Picks(heart, offers) && !ai.HaveSelectedCards(), "Search Ankh without paying LP, reverse=" + reverse);
        Link(heart, Desc(Heart, 0));
        Move(heart, CardLocation.Grave);
        AshFirstLink();
        Check(Picks(shield, InHand(Golem), shield) && bot.Graveyard.Contains(heart),
            "After Ash, keep the discard spent and take Shield over the longer Golem route");
        Link(shield, Desc(Shield, 0));
        duel.SolvingChainIndex = 1;
        Move(shield, CardLocation.SpellZone);
        EndChain();
        Check(Picks(shield, InHand(Golem), shield) && bot.LifePoints == 8000,
            "The live Shield payment wins without predicting a change to observed LP");
        Link(shield, Desc(Shield, 1));
        bot.LifePoints -= 2000;
        duel.SolvingChainIndex = 1;
        Move(shield, CardLocation.MonsterZone);
        Check(ai.OnSelectYesNo(Desc(Shield, 3)) && bot.LifePoints == 6000,
            "Accept Shield's Ankh search after its paid summon");
        EndChain();
    }

    private static void Payment()
    {
        Start(1, Shield, Heart);
        var shield = Move(InHand(Shield), CardLocation.SpellZone);
        Check(Picks(InHand(Heart), shield, InHand(Heart)), "Even a placed Shield waits for Heart");
        Start(1, Shield);
        shield = Move(InHand(Shield), CardLocation.SpellZone);
        bot.LifePoints = 3000;
        Check(Menu(shield).Action == Command.ToEndPhase && !ai.HaveSelectedCards(),
            "Do not pay down to the next mandatory 1000 LP loss on turn one");
        Start(1, Shield, Heart);
        shield = Move(InHand(Shield), CardLocation.SpellZone);
        Link(shield, Desc(Shield, 1));
        bot.LifePoints -= 2000;
        AshFirstLink();
        Check(Picks(InHand(Heart), InHand(Heart)) && bot.LifePoints == 6000 && bot.SpellZone[0] == shield,
            "A negated paid summon leaves Shield in back row and keeps the cost spent");
        Start(1, Golem, Ankh);
        var golem = Move(InHand(Golem), CardLocation.SpellZone);
        var ankh = InHand(Ankh);
        Check(Picks(golem, ankh, golem), "Summon the free protection before Ankh locks summons");
        Link(golem, Desc(Golem, 1));
        Check(ai.OnSelectYesNo(Desc(Golem, 2)) &&
            ai.OnSelectCard(new[] { ankh }, 1, 1, HintMsg.Confirm, false).Single() == ankh &&
            !ai.HaveSelectedCards(), "Reveal Ankh instead of paying and consume the correct hand prompt");
    }

    private static ClientCard FromDeck(int id)
    {
        return Make(id, CardLocation.Deck);
    }

    private static void Searches(bool reverse)
    {
        Start(1, Temple, Arm, Ash);
        var temple = Move(InHand(Temple), CardLocation.SpellZone, 5);
        Link(temple, Desc(Temple, 0));
        duel.SolvingChainIndex = 1;
        var arm = InHand(Arm);
        var options = new[] { InHand(Ash), arm };
        if (reverse) Array.Reverse(options);
        Check(ai.OnSelectCard(options, 1, 1, HintMsg.ToField, false).Single() == arm,
            "Temple keeps Ash and places the drawn limb, reverse=" + reverse);
        Move(arm, CardLocation.SpellZone);
        var shield = FromDeck(Shield);
        options = new[] { FromDeck(Golem), FromDeck(Sengenjin), shield };
        if (reverse) Array.Reverse(options);
        Check(ai.OnSelectCard(options, 1, 1, HintMsg.ToField, false).Single() == shield &&
            !ai.HaveSelectedCards(), "Temple places Shield directly from deck, reverse=" + reverse);
        EndChain();

        Start(1, Sengenjin);
        var sengenjin = Move(InHand(Sengenjin), CardLocation.SpellZone);
        Link(sengenjin, Desc(Sengenjin, 1));
        bot.LifePoints -= 2000;
        // A second link finishes before the lower link searches. Use the activation snapshot.
        Link(Make(23434538, CardLocation.Grave, 0, 1));
        duel.SolvingChainIndex = 2;
        ai.OnChainSolved(2);
        duel.SolvingChainIndex = 1;
        Move(sengenjin, CardLocation.MonsterZone);
        var heart = FromDeck(Heart);
        options = new[] { FromDeck(Shield), FromDeck(Gaia), heart };
        if (reverse) Array.Reverse(options);
        Check(ai.OnSelectYesNo(Desc(Sengenjin, 3)) &&
            ai.OnSelectCard(options, 1, 1, HintMsg.AddToHand, false).Single() == heart,
            "After the opponent's Maxx C resolves, Sengenjin searches Heart to save 2000 LP, reverse=" + reverse);
        EndChain();
    }

    private static void Fusion()
    {
        Start(2, Arm, Ankh);
        var ankh = InHand(Ankh);
        Check(Picks(ankh, ankh), "Ankh is live when a piece was drawn");
        Move(ankh, CardLocation.SpellZone);
        Link(ankh);
        duel.SolvingChainIndex = 1;
        var shown = Pieces.Select(id => id == Arm ? InHand(Arm) : FromDeck(id)).Reverse().ToArray();
        var reveal = ai.OnSelectCard(shown, 5, 5, HintMsg.Confirm, false);
        Check(reveal.Count == 5 && shown.All(reveal.Contains), "Reveal all five offered pieces across hand and deck");
        var extra = bot.ExtraDeck.Reverse().ToArray();
        var body = ai.OnSelectCard(extra, 1, 1, HintMsg.SpSummon, false).Single();
        Check(extra.Contains(body) && body.Id == Incarnate && !ai.HaveSelectedCards(),
            "Choose exactly one of three offered copies for Ankh without a stale selection");
        Check(ai.OnSelectPosition(Incarnate, new[] { CardPosition.FaceUpDefence, CardPosition.FaceUpAttack })
            == CardPosition.FaceUpAttack, "Place Incarnate in attack despite its printed zero");
        Move(body, CardLocation.MonsterZone);
        EndChain();
        duel.Phase = DuelPhase.End;
        ai.OnNewPhase();
        Check(Offer(body, 2), "Use Incarnate's End Phase Set");
        Link(body, Desc(Incarnate, 2));
        duel.SolvingChainIndex = 1;
        var trap = FromDeck(Fires);
        Check(ai.OnSelectCard(new[] { FromDeck(Blaze), trap }, 1, 1, HintMsg.Set, false).Single() == trap,
            "Set Fires before Blaze on an unprotected field");
        EndChain();
    }

    private static void Negation()
    {
        Start(2, Blaze);
        var body = Move(bot.ExtraDeck[0], CardLocation.MonsterZone);
        Link(Move(InHand(Blaze), CardLocation.SpellZone));
        Check(!Offer(body, 1) && !ai.HaveSelectedCards(), "Decline the offer to negate our own Blaze");
        EndChain();
        duel.Turn++;
        duel.Player = 1;
        ai.OnNewTurn();
        ai.OnNewPhase();
        var trap = Make(Imperm, CardLocation.SpellZone, 0, 1);
        Link(trap);
        duel.ChainTargets.Add(body);
        Check(Offer(body, 1), "Negate the opponent's Impermanence after chain and turn reset");
    }

    private static void Battle(bool disabled)
    {
        Start(2);
        var body = Move(bot.ExtraDeck[0], CardLocation.MonsterZone);
        Update(body, disabled);
        var target = Make(BlueEyes, CardLocation.MonsterZone, 0, 1);
        duel.Phase = DuelPhase.BattleStep;
        ai.OnNewPhase();
        var battle = duel.BattlePhase = new BattlePhase { CanMainPhaseTwo = true, CanEndPhase = true };
        battle.AttackableCards.Add(body);
        var command = ai.OnSelectBattleCmd(battle);
        if (disabled)
        {
            Check(command.Action != BattlePhaseAction.BattleAction.Attack,
                "A disabled 0 ATK Incarnate does not attack a 3000 ATK monster");
            return;
        }
        Check(command.Action == BattlePhaseAction.BattleAction.Attack && body.Attack == 0 &&
            ai.OnSelectCard(new[] { target }, 1, 1, HintMsg.AttackTarget, true).Single() == target,
            "Attack through a 3000 ATK monster without mutating observed attack");
        duel.Phase = DuelPhase.DamageCal;
        bot.BattlingMonster = body;
        duel.Fields[1].BattlingMonster = target;
        Check(Offer(body, 0), "Use the LP boost while attacking");
        Start(2);
        duel.Player = 1;
        duel.Phase = DuelPhase.DamageCal;
        body = Move(bot.ExtraDeck[0], CardLocation.MonsterZone);
        bot.BattlingMonster = body;
        bot.UnderAttack = true;
        duel.Fields[1].BattlingMonster = Make(BlueEyes, CardLocation.MonsterZone, 0, 1);
        Check(Offer(body, 0), "Use the same boost on defense in a fresh duel");
    }

    private static void FiresRecovery(bool reverse)
    {
        StartWithGrave(4, new[] { Fires, Arm }, Pieces[1]);
        var trap = bot.Graveyard.Single(c => c.Id == Fires);
        var arm = bot.Graveyard.Single(c => c.Id == Arm);
        var leg = Move(InHand(Pieces[1]), CardLocation.Removed);
        Check(ai.OnSelectEffectYn(trap, 0), "Use Fires in the GY with two stranded pieces");
        Link(trap);
        Move(trap, CardLocation.Removed);
        var options = new[] { Desc(Fires, 1), Desc(Fires, 2) };
        if (reverse) Array.Reverse(options);
        Check(options[ai.OnSelectOption(options)] == Desc(Fires, 2),
            "Recover both pieces even if the add option comes first, reverse=" + reverse);
        duel.SolvingChainIndex = 1;
        var chosen = ai.OnSelectCard(new[] { leg, arm }, 1, 5, HintMsg.ToDeck, false);
        Check(chosen.Count == 2 && chosen.Contains(arm) && chosen.Contains(leg),
            "Recover all offered pieces from the GY and face-up banishment");
        EndChain();

        StartWithGrave(4, new[] { Fires, Pieces[4] }, Pieces.Take(4).ToArray());
        var head = bot.Graveyard.Single(c => c.Id == Pieces[4]);
        trap = bot.Graveyard.Single(c => c.Id == Fires);
        Check(ai.OnSelectEffectYn(trap, 0), "Activate Fires with an obtainable fifth piece");
        Link(trap);
        Move(trap, CardLocation.Removed);
        Check(options[ai.OnSelectOption(options)] == Desc(Fires, 1),
            "With four pieces in hand, add the final piece from the GY for an immediate win, reverse=" + reverse);
        duel.SolvingChainIndex = 1;
        Check(ai.OnSelectCard(new[] { head }, 1, 1, HintMsg.AddToHand, false).Single() == head,
            "Add the exact offered head");
    }

    // In a native challenge Ash chained to Golem's summon. Paying Gaia
    // with that Golem loses the summon and the search even if Ash is negated.
    private static void ProtectGolem(int spareId, bool reverse)
    {
        Start(spareId == 0 ? 1 : 3, Ankh, Gaia, Golem, spareId == 0 ? Imperm : spareId);
        var golem = Move(InHand(Golem), CardLocation.SpellZone);
        var gaia = Move(InHand(Gaia), CardLocation.MonsterZone);
        var spare = spareId == 0 ? null : Move(InHand(spareId), CardLocation.MonsterZone, 1);
        Link(golem, Desc(Golem, 1));
        Link(Make(Ash, CardLocation.Grave, 0, 1));
        if (spare == null)
        {
            Check(!Offer(gaia, 2) && !ai.HaveSelectedCards(),
                "Decline Gaia when paying its cost would remove the resolving Golem");
            return;
        }
        Check(Offer(gaia, 2), "Gaia protects Golem when an alternative cost is available");
        Link(gaia, Desc(Gaia, 2));
        var offers = new[] { golem, spare };
        if (reverse) Array.Reverse(offers);
        var cost = ai.OnSelectCard(offers, 1, 1, HintMsg.ToGrave, false);
        Check(cost.Single() == spare && !ai.HaveSelectedCards(),
            "Keep the exact Golem resolving beneath Ash and send " + spare.Name + ", reverse=" + reverse);
    }

    private static void GaiaResponse(bool spare)
    {
        Start(3, Gaia, Shield);
        var gaia = Move(InHand(Gaia), CardLocation.MonsterZone, 0);
        var fusion = Move(bot.ExtraDeck[0], CardLocation.MonsterZone, 1);
        var shield = spare ? Move(InHand(Shield), CardLocation.SpellZone) : null;
        Link(Make(97268402, CardLocation.Grave, 0, 1)); // Effect Veiler
        duel.ChainTargets.Add(fusion);
        if (!spare)
        {
            Check(!Offer(gaia, 2) && !ai.HaveSelectedCards(),
                "Do not send Incarnate as Gaia's only cost to protect it");
            return;
        }
        Check(Offer(gaia, 2), "Gaia may pay with a Level 5 monster card placed as a spell");
        Link(gaia, Desc(Gaia, 2));
        var selected = ai.OnSelectCard(new[] { fusion, shield }, 1, 1, HintMsg.ToGrave, false);
        Check(selected.Single() == shield && !ai.HaveSelectedCards(),
            "Gaia sends the exact placed Shield instead of the threatened fusion");
    }

    // Resolve only the cards already offered by the synthetic search.
    private static void TakeFromDeck(ClientCard card, CardLocation destination, int slot = 0)
    {
        remaining.Remove(remaining.First(c => Code(c) == card.Id));
        bot.Deck.RemoveAt(bot.Deck.Count - 1);
        bot.SetInitialDeck(remaining);
        duel.AddCard(destination, card, 0, slot, (int)CardPosition.FaceUpAttack, card.RawId);
        Update(card);
        ai.OnMove(card, 0, (int)CardLocation.Deck, 0, (int)destination);
    }

    private static void ShieldRecovery(bool viaGolem, bool lowLife)
    {
        Start(1, Shield, viaGolem ? Golem : Temple, Arm, Ash, Imperm);
        var shield = Move(InHand(Shield), CardLocation.SpellZone);
        if (lowLife) bot.LifePoints = viaGolem ? 7000 : 5000;
        Link(shield, Desc(Shield, 1));
        bot.LifePoints -= 2000;
        AshFirstLink();
        if (viaGolem)
        {
            var golem = InHand(Golem);
            if (lowLife)
            {
                Check(Menu(golem).Action == Command.ToEndPhase && !ai.HaveSelectedCards(),
                    "At 5000 LP skip Golem when the spent Shield forces two more payments");
                return;
            }
            Check(Picks(golem, golem), "After Shield is stopped, Golem can still reach Temple");
            Link(golem, Desc(Golem, 0));
            duel.SolvingChainIndex = 1;
            Move(golem, CardLocation.SpellZone, 1);
            EndChain();
            Check(Picks(golem, golem) && bot.LifePoints == 6000, "Take the funded Golem summon");
            Link(golem, Desc(Golem, 1));
            bot.LifePoints -= 2000;
            duel.SolvingChainIndex = 1;
            Move(golem, CardLocation.MonsterZone);
            Check(ai.OnSelectYesNo(Desc(Golem, 3)), "Accept Golem's Temple search");
            TakeFromDeck(FromDeck(Temple), CardLocation.Hand);
            EndChain();
        }

        var temple = InHand(Temple);
        Check(Picks(temple, temple), "Activate Temple after the paid Shield was negated");
        Move(temple, CardLocation.SpellZone, 5);
        Link(temple);
        EndChain();
        if (lowLife)
        {
            Check(Menu(temple).Action == Command.ToEndPhase && !ai.HaveSelectedCards(),
                "At 3000 LP skip the stranded Temple and Sengenjin route");
            return;
        }
        Check(Picks(temple, temple), "Use Temple to reach Sengenjin after Ash, via Golem=" + viaGolem);
        Link(temple, Desc(Temple, 0));
        duel.SolvingChainIndex = 1;
        var arm = InHand(Arm);
        var hand = new[] { InHand(Ash), arm };
        Check(ai.OnSelectCard(hand, 1, 1, HintMsg.ToField, false).Single() == arm,
            "Place the limb and keep Ash available");
        Move(arm, CardLocation.SpellZone, 1);
        var sengenjin = FromDeck(Sengenjin);
        var ids = new[] { FromDeck(Shield), FromDeck(Golem), sengenjin };
        Check(ai.OnSelectCard(ids, 1, 1, HintMsg.ToField, false).Single() == sengenjin,
            "Select Sengenjin rather than a second unusable Shield");
        TakeFromDeck(sengenjin, CardLocation.SpellZone, 2);
        EndChain();
        Check(Picks(sengenjin, sengenjin), "Commit the last safe LP payment");
        Link(sengenjin, Desc(Sengenjin, 1));
        bot.LifePoints -= 2000;
        duel.SolvingChainIndex = 1;
        Move(sengenjin, CardLocation.MonsterZone, 1);
        var heart = FromDeck(Heart);
        Check(ai.OnSelectYesNo(Desc(Sengenjin, 3)) &&
            ai.OnSelectCard(new[] { FromDeck(Shield), heart }, 1, 1, HintMsg.AddToHand, false).Single() == heart,
            "Search Heart for the live Ankh route");
        TakeFromDeck(heart, CardLocation.Hand);
        EndChain();
        Check(Picks(heart, heart), "Use Heart after the paid recovery");
        Link(heart, Desc(Heart, 0));
        Move(heart, CardLocation.Grave);
        duel.SolvingChainIndex = 1;
        var ankh = FromDeck(Ankh);
        TakeFromDeck(ankh, CardLocation.Hand);
        EndChain();
        Check(Picks(ankh, ankh) && bot.LifePoints == (viaGolem ? 2000 : 4000) && bot.SpellZone[0] == shield,
            "Reach Ankh without refunding Shield, via Golem=" + viaGolem);
    }

    private static void PieceAvailability(CardLocation zone, bool faceDown)
    {
        if (zone == CardLocation.Deck) Start(3, Shield);
        else Start(3, Shield, Arm);
        var shield = Move(InHand(Shield), CardLocation.SpellZone, 3);
        if (zone != CardLocation.Deck && zone != CardLocation.Hand)
        {
            var arm = Move(InHand(Arm), zone);
            if (faceDown) arm.Position = (int)CardPosition.FaceDownDefence;
        }
        bot.LifePoints = 3001;
        bool usable = zone == CardLocation.Deck || zone == CardLocation.Hand ||
            zone == CardLocation.MonsterZone || zone == CardLocation.SpellZone;
        var decision = Menu(shield);
        Check((usable ? decision.Action == Command.Activate && decision.Index == 0 :
            decision.Action == Command.ToEndPhase) && bot.LifePoints == 3001 && !ai.HaveSelectedCards(),
            (usable ? "Allow" : "Decline") + " the 2000 LP Shield route with the Left Arm in " +
            zone + (faceDown ? " face-down" : ""));
    }

    private static void PlacedPiece()
    {
        Start(3, Ankh, Arm, Pieces[1]);
        var placed = Move(InHand(Arm), CardLocation.SpellZone, 1);
        var ankh = InHand(Ankh);
        Check(Picks(ankh, ankh), "Ankh may show a face-up limb placed by Temple");
        Link(Move(ankh, CardLocation.SpellZone));
        duel.SolvingChainIndex = 1;
        var offered = new[] { FromDeck(Pieces[4]), InHand(Pieces[1]), FromDeck(Pieces[3]), placed, FromDeck(Pieces[2]) };
        var chosen = ai.OnSelectCard(offered, 5, 5, HintMsg.Confirm, false);
        Check(chosen.Count == 5 && offered.All(chosen.Contains) && !ai.HaveSelectedCards(),
            "Show the five offered pieces across Spell Zone, hand and deck");
    }

    private static void Target(ClientCard card)
    {
        duel.CurrentChainInfo.Last().Targets.Add(card);
        duel.ChainTargets.Add(card);
        duel.LastChainTargets.Clear();
        duel.LastChainTargets.Add(card);
        duel.ChainTargetOnly.Add(card);
    }

    private static bool ChainFires(ClientCard trap)
    {
        return ai.OnSelectChain(new[] { trap }, new[] { 0 }, new[] { false }) == 0;
    }

    // Mo Ye still summons its Token if Fires removes Imperm's target first.
    private static void FiresTiming(bool reverse, bool threatened, bool battle)
    {
        Start(2, Imperm, Fires);
        duel.Player = 1;
        Move(bot.ExtraDeck[0], CardLocation.MonsterZone);
        var imperm = Move(InHand(Imperm), CardLocation.SpellZone);
        var fires = Move(InHand(Fires), CardLocation.SpellZone, 1);
        imperm.Position = fires.Position = (int)CardPosition.FaceDownDefence;
        var ashuna = Make(87052196, CardLocation.MonsterZone, 0, 1);
        var moYe = Make(20001443, CardLocation.MonsterZone, 1, 1);
        Link(moYe, Desc(moYe.Id, 0));
        var offers = new[] { fires, imperm };
        if (reverse) Array.Reverse(offers);
        int index = ai.OnSelectChain(offers, new[] { 0, 0 }, new[] { false, false });
        Check(index == Array.IndexOf(offers, imperm), "Imperm answers Mo Ye first, reverse=" + reverse);
        imperm.Position = (int)CardPosition.FaceUpAttack;
        Link(imperm);
        var target = ai.OnSelectCard(new[] { ashuna, moYe }, 1, 1, HintMsg.Disable, false);
        Check(target.Single() == moYe && !ai.HaveSelectedCards(), "Imperm targets the exact Mo Ye on chain");
        Target(moYe);
        if (threatened)
        {
            Link(Make(8267140, CardLocation.SpellZone, 0, 1)); // Cosmic Cyclone
            duel.Fields[1].LifePoints -= 1000;
            Target(fires);
            Check(ChainFires(fires), "Use Fires before Cosmic Cyclone banishes it");
            return;
        }
        Check(!ChainFires(fires) && !ai.HaveSelectedCards(),
            "Keep Mo Ye on the field for Imperm to negate before wiping");
        duel.SolvingChainIndex = 2;
        duel.NegatedChainIndexList.Add(1);
        Update(moYe, true);
        ai.OnHintZone(0, 0x100);
        ai.OnChainSolved(2);
        Move(imperm, CardLocation.Grave);
        EndChain();
        Check(!ChainFires(fires), "Keep Fires for an extension against Ashuna and a disabled Mo Ye");
        if (battle)
        {
            duel.Phase = DuelPhase.BattleStart;
            ai.OnNewPhase();
            Check(ChainFires(fires), "Wipe the two remaining bodies before attacks");
        }
        else
        {
            Make(93490856, CardLocation.MonsterZone, 2, 1); // Swordsoul Strategist Longyuan
            Check(ChainFires(fires), "Wipe the third body after Imperm resolved in another column");
        }
    }

    private static void UncontestedFires(bool enemyImperm)
    {
        Start(2, Fires);
        duel.Player = 1;
        Move(bot.ExtraDeck[0], CardLocation.MonsterZone);
        var trap = Move(InHand(Fires), CardLocation.SpellZone);
        trap.Position = (int)CardPosition.FaceDownDefence;
        Make(87052196, CardLocation.MonsterZone, 0, 1);
        Make(20001443, CardLocation.MonsterZone, 1, 1);
        if (enemyImperm)
        {
            Link(Make(Imperm, CardLocation.SpellZone, 0, 1));
            Target(bot.MonsterZone[0]);
        }
        Check(ChainFires(trap), "Wipe two live bodies without a pending friendly negate, enemy Imperm=" + enemyImperm);
    }

    private static void NextOwnTurn()
    {
        for (int player = 1; player >= 0; --player)
        {
            duel.Turn++;
            duel.Player = player;
            duel.Phase = DuelPhase.Main1;
            ai.OnNewTurn();
            ai.OnNewPhase();
        }
    }

    // The native host reports the hand link before the discard. Also exercise a
    // cost-first observation with the same unambiguous hand effect description.
    private static void HeartCost(bool costFirst, int life)
    {
        Start(3, Heart, Sengenjin, Ash);
        bot.LifePoints = life;
        var body = Move(InHand(Sengenjin), CardLocation.SpellZone);
        var heart = InHand(Heart);
        Check(Picks(heart, body, heart), "Choose Heart over paid Sengenjin at " + life);
        if (costFirst) Move(heart, CardLocation.Grave);
        Link(heart, Desc(Heart, 0));
        if (!costFirst) Move(heart, CardLocation.Grave);
        AshFirstLink();
        bool pay = Picks(body, body);
        Check(pay == (life > 5000) && !ai.HaveSelectedCards() && bot.LifePoints == life,
            "Budget for two payments after Heart is spent, LP=" + life + ", cost first=" + costFirst);
        if (pay)
        {
            Link(body, Desc(Sengenjin, 1));
            bot.LifePoints -= 2000;
            duel.SolvingChainIndex = 1;
            Move(body, CardLocation.MonsterZone);
            var shield = FromDeck(Shield);
            var offered = new[] { FromDeck(Heart), FromDeck(Gaia), shield };
            if (!costFirst) Array.Reverse(offered);
            Check(ai.OnSelectCard(offered, 1, 1, HintMsg.AddToHand, false).Single() == shield,
                "Search Shield instead of a spent Heart, cost first=" + costFirst);
            EndChain();
        }
        NextOwnTurn();
        var copy = FromDeck(Heart);
        TakeFromDeck(copy, CardLocation.Hand);
        Check(Picks(copy, copy), "Heart's discard is available on the next own turn");
    }

    private static void HeartRevival(bool known)
    {
        StartWithGrave(3, new[] { Heart }, Heart);
        var revived = bot.Graveyard.Single();
        var monster = Make(BlueEyes, CardLocation.MonsterZone, 0, 1);
        duel.LastSummonPlayer = 1;
        duel.LastSummonedCards.Add(monster);
        Link(revived, known ? Desc(Heart, 1) : -1);
        Target(monster);
        duel.SolvingChainIndex = 1;
        duel.RemoveCard(CardLocation.MonsterZone, monster, 1, 0);
        duel.AddCard(CardLocation.Grave, monster, 1, 0, (int)CardPosition.FaceUpAttack, monster.RawId);
        Move(revived, CardLocation.MonsterZone);
        EndChain();
        Check(Picks(InHand(Heart), InHand(Heart)), "Revival from the GY did not consume the discard, known=" + known);
    }

    private static void TempleInterruption(bool placement, bool negate)
    {
        Start(3, Temple, Golem, Arm);
        bot.LifePoints = 5001;
        var golem = Move(InHand(Golem), CardLocation.SpellZone, 2);
        var temple = Move(InHand(Temple), CardLocation.SpellZone, 5);
        Link(temple);
        if (placement)
        {
            EndChain();
            Check(Picks(temple, temple), "Temple's placement is available after field activation");
            Link(temple, Desc(Temple, 0));
        }
        if (negate)
        {
            var baronne = Make(84815190, CardLocation.MonsterZone, 0, 1);
            Link(baronne, Desc(baronne.Id, 1));
            duel.NegatedChainIndexList.Add(1);
        }
        else
        {
            Link(Make(5318639, CardLocation.SpellZone, 0, 1)); // Mystical Space Typhoon
            Target(temple);
        }
        duel.SolvingChainIndex = 2;
        Move(temple, CardLocation.Grave);
        ai.OnChainSolved(2);
        EndChain();
        Check(Picks(golem, golem) == !placement && !ai.HaveSelectedCards() && bot.LifePoints == 5001,
            "Budget for Golem only if the placement was unspent, placement=" + placement + ", negate=" + negate);
        if (!placement) return;
        NextOwnTurn();
        Check(Picks(golem, golem), "Golem may search a fresh Temple after the turn reset, negate=" + negate);
    }

    // Incarnate loses 1000 per copy at our next Standby. A Set during
    // the opponent's End Phase is usable before the next Battle Phase.
    private static void EndPhaseSet(int life, string board, int expected)
    {
        bool own = board == "our turn";
        Start(own ? 3 : 4, Shield, Golem, Sengenjin, Temple, Arm);
        duel.Player = own ? 0 : 1;
        duel.Phase = DuelPhase.End;
        ai.OnNewPhase();
        bot.LifePoints = life;
        var body = Move(bot.ExtraDeck[0], CardLocation.MonsterZone);
        Move(InHand(Temple), CardLocation.SpellZone, 5);
        if (board == "field spell only") Move(InHand(Shield), CardLocation.Grave);
        else Move(InHand(Shield), CardLocation.SpellZone);
        if (board == "missing limb") Move(InHand(Arm), CardLocation.Grave);
        if (board == "placed limb") Move(InHand(Arm), CardLocation.SpellZone, 1);
        if (board == "two copies")
        {
            Move(bot.ExtraDeck[0], CardLocation.MonsterZone, 1);
        }
        else
        {
            Move(InHand(Golem), CardLocation.MonsterZone, 1);
            Move(InHand(Sengenjin), CardLocation.MonsterZone, 2);
        }
        if (board == "already lethal") duel.Fields[1].LifePoints = 5000;
        Link(body, Desc(Incarnate, 2));
        duel.SolvingChainIndex = 1;
        var options = new[] { FromDeck(Fires), FromDeck(Blaze) };
        if (expected == Fires) Array.Reverse(options);
        Check(ai.OnSelectCard(options, 1, 1, HintMsg.Set, false).Single() == options[1] &&
            !ai.HaveSelectedCards(), "Set " + options[1].Name + " at " + life + " LP, " + board);
    }

    private static void AnkhLock(bool negated)
    {
        Start(negated ? 3 : 1, Ankh, Ankh, Golem);
        var ankh = Move(InHand(Ankh), CardLocation.SpellZone);
        Link(ankh);
        if (negated)
        {
            Link(Make(41420027, CardLocation.SpellZone, 0, 1)); // Solemn Judgment
            duel.Fields[1].LifePoints /= 2;
            duel.SolvingChainIndex = 2;
            duel.NegatedChainIndexList.Add(1);
            ai.OnChainSolved(2);
            Move(ankh, CardLocation.Grave);
        }
        else
        {
            duel.SolvingChainIndex = 1;
            Move(bot.ExtraDeck[0], CardLocation.MonsterZone);
            duel.RemoveCard(CardLocation.SpellZone, ankh, 0, 0);
            remaining.Add(ankh.Data);
            bot.SetInitialDeck(remaining);
            duel.AddCard(CardLocation.Deck, 0, 0, 0, (int)CardPosition.FaceDownDefence);
        }
        EndChain();
        // Placing a Golem from hand is a legal offer even during the summon lock.
        var golem = InHand(Golem);
        if (negated)
        {
            Check(Picks(InHand(Ankh), InHand(Ankh)), "A negated Ankh did not impose the summon lock on the second copy");
            return;
        }
        Check(Menu(golem).Action == Command.ToEndPhase && !ai.HaveSelectedCards(),
            "Skip a stranded Golem placement after Ankh resolves");
        NextOwnTurn();
        Check(Picks(golem, golem), "Reconsider Golem after the Ankh lock expires");
    }

    private static void BlazeTiming()
    {
        Start(2, Blaze, Imperm, Arm);
        var body = Move(bot.ExtraDeck[0], CardLocation.MonsterZone);
        var blaze = InHand(Blaze);
        bot.LifePoints = 6000;
        var defender = Make(BlueEyes, CardLocation.MonsterZone, 0, 1);
        Check(Picks(blaze, blaze), "Blaze is live when the LP boost alone cannot close");
        Link(Move(blaze, CardLocation.SpellZone));
        duel.SolvingChainIndex = 1;
        Check(ai.OnSelectCard(new[] { body }, 1, 1, HintMsg.Faceup, false).Single() == body,
            "Grant the effect to the offered Incarnate");
        Move(blaze, CardLocation.Grave);
        EndChain();
        var menu = duel.MainPhase = new MainPhase { CanBattlePhase = true, CanEndPhase = true };
        var fuel = InHand(Imperm);
        menu.SpellSetableCards.Add(fuel);
        Check(ai.OnSelectIdleCmd(menu).Action == Command.SetSpell,
            "When both back rows are empty, give Blaze a card to destroy");
        Move(fuel, CardLocation.SpellZone).Position = (int)CardPosition.FaceDownDefence;
        menu = duel.MainPhase = new MainPhase { CanBattlePhase = true, CanEndPhase = true };
        menu.ActivableIndexes.Add(0);
        menu.ActivableCards.Add(body);
        menu.ActivableDescs.Add(Desc(Blaze, 1));
        Check(ai.OnSelectIdleCmd(menu).Action == Command.Activate && bot.LifePoints == 6000,
            "Use the granted ignition on Incarnate with the spell description");
        Link(body, Desc(Blaze, 1));
        bot.LifePoints -= bot.LifePoints / 2;
        duel.SolvingChainIndex = 1;
        Move(fuel, CardLocation.Grave);
        var pieces = Pieces.Select(id => id == Arm ? InHand(Arm) : FromDeck(id)).ToArray();
        var equip = ai.OnSelectCard(pieces, 5, 5, 0, false);
        Check(equip.Count == 5 && pieces.All(equip.Contains) && !ai.HaveSelectedCards(),
            "Use all five offered pieces for the equipment prompt with no explicit hint");
        EndChain();
        duel.Phase = DuelPhase.DamageCal;
        bot.BattlingMonster = body;
        duel.Fields[1].BattlingMonster = defender;
        Check(Offer(body, 0), "Blaze still permits the same Incarnate's damage-calculation effect");
    }

    private static void LethalChecks()
    {
        Start(2, Blaze, Imperm);
        var body = Move(bot.ExtraDeck[0], CardLocation.MonsterZone);
        Check(Menu(InHand(Blaze)).Action == Command.ToBattlePhase && !ai.HaveSelectedCards(),
            "Keep Blaze and all LP when a direct attack already wins");
        Start(2);
        body = Move(bot.ExtraDeck[0], CardLocation.MonsterZone);
        duel.Phase = DuelPhase.BattleStep;
        ai.OnNewPhase();
        var battle = duel.BattlePhase = new BattlePhase { CanMainPhaseTwo = true, CanEndPhase = true };
        battle.AttackableCards.Add(body);
        Make(88033975, CardLocation.MonsterZone, 0, 1); // Armades, Keeper of Boundaries
        Check(ai.OnSelectBattleCmd(battle).Action != BattlePhaseAction.BattleAction.Attack,
            "Do not count on the damage-calculation boost against Armades");

        Start(2);
        body = Move(bot.ExtraDeck[0], CardLocation.MonsterZone);
        var blueEyes = Make(BlueEyes, CardLocation.MonsterZone, 0, 1);
        var weaker = Make(Golem, CardLocation.MonsterZone, 1, 1);
        duel.Fields[1].LifePoints = 6000;
        duel.Phase = DuelPhase.BattleStep;
        ai.OnNewPhase();
        battle = duel.BattlePhase = new BattlePhase { CanMainPhaseTwo = true, CanEndPhase = true };
        battle.AttackableCards.Add(body);
        Check(ai.OnSelectBattleCmd(battle).Action == BattlePhaseAction.BattleAction.Attack &&
            ai.OnSelectCard(new[] { blueEyes, weaker }, 1, 1, HintMsg.AttackTarget, true).Single() == weaker,
            "Take exact lethal through the 2000 ATK target ahead of the stronger monster");
    }

    private static void BlazeFuel(int spareId, bool reverse, CardLocation armZone)
    {
        Start(3, Temple, Temple, Blaze, Arm, spareId == 0 ? Ash : spareId);
        bot.LifePoints = 6000;
        var body = Move(bot.ExtraDeck[0], CardLocation.MonsterZone);
        Move(InHand(Temple), CardLocation.SpellZone, 5);
        var secondTemple = InHand(Temple);
        if (armZone != CardLocation.Hand)
        {
            Move(InHand(Arm), armZone, 1);
            var wall = Make(BlueEyes, CardLocation.MonsterZone, 0, 1);
            wall.Position = (int)CardPosition.FaceUpDefence;
            Check(Picks(InHand(Blaze), InHand(Blaze)), "Blaze can grant piercing without all five pieces");
        }
        var blaze = Move(InHand(Blaze), CardLocation.SpellZone);
        Link(blaze);
        duel.SolvingChainIndex = 1;
        ai.OnSelectCard(new[] { body }, 1, 1, HintMsg.Faceup, false);
        Move(blaze, CardLocation.Grave);
        EndChain();

        var menu = duel.MainPhase = new MainPhase { CanBattlePhase = true, CanEndPhase = true };
        var offers = new List<ClientCard> { secondTemple };
        if (spareId != 0) offers.Add(InHand(spareId));
        if (reverse) offers.Reverse();
        foreach (ClientCard card in offers)
        {
            card.ActionIndex[(int)Command.SetSpell] = menu.SpellSetableCards.Count;
            menu.SpellSetableCards.Add(card);
        }
        var decision = ai.OnSelectIdleCmd(menu);
        if (spareId == 0 || armZone != CardLocation.Hand)
        {
            Check(decision.Action == Command.ToBattlePhase && !ai.HaveSelectedCards(),
                "Keep the active Temple and skip an unusable Set, Arm in " + armZone + ", spare=" + spareId);
            return;
        }
        Check(decision.Action == Command.SetSpell && offers[decision.Index] == InHand(spareId) &&
            !ai.HaveSelectedCards(), "Set " + InHand(spareId).Name + " instead of a second Temple, reverse=" + reverse);
    }

    // With no other monster left in hand, placing Shield by itself can
    // strand Temple after Ash. Temple can instead prepare both summons.
    private static void LoneStarter(int starterId, bool reverse)
    {
        Start(1, starterId, Temple, Imperm, Blaze, Fires);
        var starter = InHand(starterId);
        var temple = InHand(Temple);
        var pair = new[] { starter, temple };
        if (reverse) Array.Reverse(pair);
        Check(Picks(temple, pair) && !ai.HaveSelectedCards(),
            "Use Temple before placing the lone " + starter.Name + ", reverse=" + reverse);
        Link(Move(temple, CardLocation.SpellZone, 5));
        EndChain();
        Check(Picks(temple, pair), "Use Temple's placement while the only monster is still in hand");
        Link(temple, Desc(Temple, 0));
        duel.SolvingChainIndex = 1;
        Check(ai.OnSelectCard(new[] { starter }, 1, 1, HintMsg.ToField, false).Single() == starter,
            "Place the offered starter from hand");
        Move(starter, CardLocation.SpellZone);
        var backup = FromDeck(starterId == Shield ? Sengenjin : Shield);
        var options = new[] { FromDeck(starterId), FromDeck(Golem), backup };
        if (reverse) Array.Reverse(options);
        Check(ai.OnSelectCard(options, 1, 1, HintMsg.ToField, false).Single() == backup && !ai.HaveSelectedCards(),
            "Place the complementary starter rather than a duplicate");
        TakeFromDeck(backup, CardLocation.SpellZone, 1);
        EndChain();
        var shield = starterId == Shield ? starter : backup;
        var sengenjin = starterId == Shield ? backup : starter;
        pair = new[] { sengenjin, shield };
        if (reverse) Array.Reverse(pair);
        Check(Picks(shield, pair), "Make Shield's direct search the first paid summon");
        Link(shield, Desc(Shield, 1));
        bot.LifePoints -= 2000;
        if (reverse)
        {
            duel.SolvingChainIndex = 1;
            Move(shield, CardLocation.MonsterZone);
            var ankh = FromDeck(Ankh);
            TakeFromDeck(ankh, CardLocation.Hand);
            EndChain();
            Check(Picks(sengenjin, ankh, sengenjin), "When Shield resolves, summon Sengenjin before Ankh");
            Link(sengenjin, Desc(Sengenjin, 1));
            Check(ai.OnSelectYesNo(Desc(Sengenjin, 2)) && bot.LifePoints == 6000 &&
                ai.OnSelectCard(new[] { ankh }, 1, 1, HintMsg.Confirm, false).Single() == ankh,
                "Reveal the searched Ankh instead of paying a second time");
            return;
        }

        AshFirstLink();
        Check(Picks(sengenjin, sengenjin) && bot.LifePoints == 6000 && shield.Location == CardLocation.SpellZone,
            "Use the placed backup after Ash negates Shield without refunding the cost");
        Link(sengenjin, Desc(Sengenjin, 1));
        bot.LifePoints -= 2000;
        duel.SolvingChainIndex = 1;
        Move(sengenjin, CardLocation.MonsterZone);
        var heart = FromDeck(Heart);
        Check(ai.OnSelectCard(new[] { FromDeck(Shield), heart }, 1, 1, HintMsg.AddToHand, false).Single() == heart,
            "Search Heart from the surviving Sengenjin");
        TakeFromDeck(heart, CardLocation.Hand);
        EndChain();
        Check(Picks(heart, heart), "Use Heart to find Ankh");
        Link(heart, Desc(Heart, 0));
        Move(heart, CardLocation.Grave);
        duel.SolvingChainIndex = 1;
        TakeFromDeck(FromDeck(Ankh), CardLocation.Hand);
        EndChain();
        Check(Picks(InHand(Ankh), InHand(Ankh)) && bot.LifePoints == 4000,
            "Reach Ankh with both payments accounted for");
    }

    private static void TemplePriorityControls()
    {
        Start(1, Shield, Temple, Ash, Imperm, Fires);
        Check(Picks(InHand(Shield), InHand(Temple), InHand(Shield)),
            "Shield can open normally when a second monster keeps Temple available");
        Start(3, Shield, Temple, Imperm, Fires, Blaze);
        bot.LifePoints = 5000;
        Check(Picks(InHand(Shield), InHand(Temple), InHand(Shield)),
            "At 5000 LP the second paid search cannot safely survive the Standby loss");
        Start(3, Shield, Temple, Fires, Imperm, Blaze, 24224830);
        int slot = 0;
        foreach (int id in new[] { Fires, Imperm, Blaze, 24224830 })
            Move(InHand(id), CardLocation.SpellZone, slot++).Position = (int)CardPosition.FaceDownDefence;
        Check(Picks(InHand(Shield), InHand(Temple), InHand(Shield)),
            "Only one free Spell/Trap Zone cannot support Temple's two placements");
        Start(3, Shield, Temple, Temple);
        var temple = Move(InHand(Temple), CardLocation.SpellZone, 5);
        Link(temple, Desc(Temple, 0));
        Link(Make(5318639, CardLocation.SpellZone, 0, 1));
        Target(temple);
        duel.SolvingChainIndex = 2;
        Move(temple, CardLocation.Grave);
        ai.OnChainSolved(2);
        EndChain();
        Check(Picks(InHand(Shield), InHand(Temple), InHand(Shield)),
            "After Temple's ignition was spent, do not prioritize a replacement Field Spell");
    }

    // One active Incarnate and a face-up Shield to destroy. The opposing
    // continuous Trap is public, and its controller can afford Order's upkeep.
    private static void EndPhaseDisruption(int life, int floodgate, bool disabled, bool reverse)
    {
        const int order = 61740673, decree = 51452091;
        Start(4, Shield);
        duel.Player = 1;
        duel.Phase = DuelPhase.End;
        ai.OnNewPhase();
        bot.LifePoints = life;
        var body = Move(bot.ExtraDeck[0], CardLocation.MonsterZone);
        Move(InHand(Shield), CardLocation.SpellZone);
        if (floodgate != 0) Update(Make(floodgate, CardLocation.SpellZone, 0, 1), disabled);
        Link(body, Desc(Incarnate, 2));
        duel.SolvingChainIndex = 1;
        var choices = new[] { FromDeck(Fires), FromDeck(Blaze) };
        if (reverse) Array.Reverse(choices);

        bool spellNegated = floodgate == order && !disabled;
        bool trapNegated = floodgate == decree && !disabled;
        int expected = life > 1000 && !spellNegated && (life <= 2000 || trapNegated) ? Blaze : Fires;
        var result = ai.OnSelectCard(choices, 1, 1, HintMsg.Set, false);
        string gate = floodgate == 0 ? "no disruption" : NamedCard.Get(floodgate).Name + (disabled ? " disabled" : " active");
        Check(result.Single() == choices.Single(c => c.Id == expected) && !ai.HaveSelectedCards(),
            "Choose " + NamedCard.Get(expected).Name + " at " + life + " LP with " + gate + ", reverse=" + reverse);
    }

    // Fires may recover a single piece straight into the hand. With no
    // other monster this is also the card that makes Temple's ignition live.
    private static void FiresForTemple(bool faceUpTemple, bool allInDeck, bool reverse)
    {
        StartWithGrave(3, allInDeck ? new[] { Fires } : new[] { Fires, Arm }, Temple);
        var temple = InHand(Temple);
        if (faceUpTemple) Move(temple, CardLocation.SpellZone, 5);
        var trap = bot.Graveyard.Single(c => c.Id == Fires);
        Check(ai.OnSelectEffectYn(trap, 0), "Use Fires to supply the missing monster for Temple, all in deck=" + allInDeck);
        Link(trap);
        Move(trap, CardLocation.Removed);
        var options = allInDeck ? new[] { Desc(Fires, 1) } : new[] { Desc(Fires, 2), Desc(Fires, 1) };
        if (reverse) Array.Reverse(options);
        Check(options[ai.OnSelectOption(options)] == Desc(Fires, 1),
            "Take the add option for a live Temple, face up=" + faceUpTemple + ", reverse=" + reverse);
        duel.SolvingChainIndex = 1;
        var offers = Pieces.Select(id => !allInDeck && id == Arm
            ? bot.Graveyard.Single(c => c.Id == Arm) : FromDeck(id)).ToArray();
        if (reverse) Array.Reverse(offers);
        var piece = ai.OnSelectCard(offers, 1, 1, HintMsg.AddToHand, false).Single();
        Check(offers.Contains(piece) && (allInDeck || piece.Location == CardLocation.Grave && piece.Id == Arm),
            "Restore the sole lost limb first or take one offered piece from deck");
        if (allInDeck) TakeFromDeck(piece, CardLocation.Hand);
        else Move(piece, CardLocation.Hand);
        EndChain();
        if (!faceUpTemple)
        {
            Check(Picks(temple, temple), "Activate Temple after recovering its hand material");
            Link(Move(temple, CardLocation.SpellZone, 5));
            EndChain();
        }
        Check(Picks(temple, temple), "Temple's ignition is live after Fires resolves");
        Link(temple, Desc(Temple, 0));
        duel.SolvingChainIndex = 1;
        Check(ai.OnSelectCard(new[] { piece }, 1, 1, HintMsg.ToField, false).Single() == piece,
            "Place the piece recovered by Fires");
        Move(piece, CardLocation.SpellZone);
        var shield = FromDeck(Shield);
        Check(ai.OnSelectCard(new[] { FromDeck(Golem), shield }, 1, 1, HintMsg.ToField, false).Single() == shield,
            "Reach Shield from Temple using the recovered piece");
        TakeFromDeck(shield, CardLocation.SpellZone, 1);
        EndChain();
        Check(Picks(shield, shield) && !ai.HaveSelectedCards(), "The restored piece now counts toward Ankh");
    }

    private static void FiresShuffle(string reason)
    {
        int count = reason == "four lost" ? 4 : 1;
        int[] grave = Pieces.Take(count).Concat(new[] { Fires }).ToArray();
        int[] hand = reason == "no Temple" ? new int[0] :
            reason == "spare monster" ? new[] { Temple, Ash } : new[] { Temple };
        StartWithGrave(3, grave, hand);
        var lost = bot.Graveyard.Where(c => c.Id != Fires).ToArray();
        if (reason == "banished") Move(lost[0], CardLocation.Removed);
        if (reason == "low LP") bot.LifePoints = 3000;
        if (reason == "Droll")
        {
            Link(Make(94145021, CardLocation.Grave, 0, 1));
            EndChain();
        }
        var trap = bot.Graveyard.Single(c => c.Id == Fires);
        Link(trap);
        Move(trap, CardLocation.Removed);
        // Droll still permits the GY add, but it shuts off Shield's later Deck search.
        var options = new[] { Desc(Fires, 1), Desc(Fires, 2) };
        Check(options[ai.OnSelectOption(options)] == Desc(Fires, 2),
            "Keep the shuffle route when Temple does not need or cannot use the add, " + reason);
        duel.SolvingChainIndex = 1;
        var returned = ai.OnSelectCard(lost, 1, 5, HintMsg.ToDeck, false);
        Check(returned.Count == count && lost.All(returned.Contains), "Return all offered pieces, " + reason);
    }

    private static MainPhaseAction GrantedBlaze(ClientCard body)
    {
        var menu = duel.MainPhase = new MainPhase { CanBattlePhase = true, CanEndPhase = true };
        menu.ActivableIndexes.Add(0);
        menu.ActivableCards.Add(body);
        menu.ActivableDescs.Add(Desc(Blaze, 1));
        return ai.OnSelectIdleCmd(menu);
    }

    private static void CombinedDamage(bool defending, bool attacked)
    {
        Start(3, Sengenjin, Blaze, Imperm);
        bot.LifePoints = 6000;
        var body = Move(bot.ExtraDeck[0], CardLocation.MonsterZone);
        var ally = Move(InHand(Sengenjin), CardLocation.MonsterZone, 1);
        if (defending) ally.Position = (int)CardPosition.FaceUpDefence;
        ally.Attacked = attacked;
        var blaze = InHand(Blaze);
        bool lethal = !defending && !attacked;
        Check(Menu(blaze).Action == (lethal ? Command.ToBattlePhase : Command.Activate),
            "Count Sengenjin toward direct lethal only if it can attack, defense=" + defending + ", attacked=" + attacked);

        // A grant can persist from an earlier turn. Check the subsequent
        // Set and ignition offers separately, even if a fresh grant would be skipped.
        Link(Move(blaze, CardLocation.SpellZone));
        duel.SolvingChainIndex = 1;
        ai.OnSelectCard(new[] { body }, 1, 1, HintMsg.Faceup, false);
        Move(blaze, CardLocation.Grave);
        EndChain();
        var menu = duel.MainPhase = new MainPhase { CanBattlePhase = true, CanEndPhase = true };
        menu.SpellSetableCards.Add(InHand(Imperm));
        Check(ai.OnSelectIdleCmd(menu).Action == (lethal ? Command.ToBattlePhase : Command.SetSpell),
            "Avoid spending Imperm for Blaze when the attackers can already close, lethal=" + lethal);
        Move(InHand(Imperm), CardLocation.SpellZone).Position = (int)CardPosition.FaceDownDefence;
        Check(GrantedBlaze(body).Action == (lethal ? Command.ToBattlePhase : Command.Activate)
            && bot.LifePoints == 6000 && !ai.HaveSelectedCards(),
            "Use the same damage check before paying half LP for the granted effect, lethal=" + lethal);
    }

    private static void BattleLock(bool disabled)
    {
        Start(3, Blaze, Imperm);
        Move(bot.ExtraDeck[0], CardLocation.MonsterZone);
        duel.Fields[1].LifePoints = 3000;
        var armades = Make(88033975, CardLocation.MonsterZone, 0, 1);
        Update(armades, disabled);
        Check(Menu(InHand(Blaze)).Action == (disabled ? Command.ToBattlePhase : Command.Activate),
            "Use Blaze before attacking only when Armades can block the damage-step boost, disabled=" + disabled);
    }

    // A previous-turn Set and a hand copy can both be legal Quick-Play
    // activations. The grant's later wipe would also destroy an unused Set.
    private static void ConcurrentBlazes(bool reverse, bool negate)
    {
        Start(3, Blaze, Blaze, Shield, Sengenjin, Fires);
        bot.LifePoints = 3000;
        var body = Move(bot.ExtraDeck[0], CardLocation.MonsterZone);
        Move(InHand(Sengenjin), CardLocation.MonsterZone, 1);
        Move(InHand(Shield), CardLocation.SpellZone);
        Move(InHand(Fires), CardLocation.SpellZone, 1).Position = (int)CardPosition.FaceDownDefence;
        var set = Move(InHand(Blaze), CardLocation.SpellZone, 3);
        set.Position = (int)CardPosition.FaceDownDefence;
        var held = InHand(Blaze);
        var baronne = negate ? Make(84815190, CardLocation.MonsterZone, 0, 1) : null;
        var offers = new[] { held, set };
        if (reverse) Array.Reverse(offers);
        Check(Picks(set, offers), "Use the older Set before the hand copy, reverse=" + reverse);
        set.Position = (int)CardPosition.FaceUpAttack;
        Link(set);
        if (negate) Link(baronne, Desc(baronne.Id, 1));
        Check(ai.OnSelectChain(new[] { held }, new[] { 0 }, new[] { false }) == -1 && !ai.HaveSelectedCards(),
            "Do not chain a second Blaze onto the same pending grant");
        if (negate)
        {
            duel.SolvingChainIndex = 2;
            duel.NegatedChainIndexList.Add(1);
            Move(set, CardLocation.Grave);
            ai.OnChainSolved(2);
            EndChain();
            Check(Picks(held, held), "After Baronne negates the first activation the hand copy can recover");
            return;
        }
        duel.SolvingChainIndex = 1;
        Check(ai.OnSelectCard(new[] { body }, 1, 1, HintMsg.Faceup, false).Single() == body,
            "The original Blaze still grants its effect to the offered boss");
        Move(set, CardLocation.Grave);
        EndChain();
        Check(GrantedBlaze(body).Action == Command.Activate && bot.Hand.Contains(held),
            "Use the granted ignition with the hand copy preserved");
    }

    private static void MirrorBlaze(bool twoBosses)
    {
        Start(3, Blaze, Blaze, Shield);
        bot.LifePoints = 3000;
        var body = Move(bot.ExtraDeck[0], CardLocation.MonsterZone);
        var other = twoBosses ? Move(bot.ExtraDeck[0], CardLocation.MonsterZone, 1) : null;
        var enemy = Make(Incarnate, CardLocation.MonsterZone, 0, 1);
        Move(InHand(Shield), CardLocation.SpellZone);
        var set = Move(InHand(Blaze), CardLocation.SpellZone, 3);
        set.Position = (int)CardPosition.FaceDownDefence;
        var held = InHand(Blaze);
        Check(Picks(held, held), "A Set that is absent from the offer cannot block the hand copy");
        Link(Move(held, CardLocation.SpellZone, 1));
        Check(ai.OnSelectChain(new[] { set }, new[] { 0 }, new[] { false }) == -1,
            "Wait for the first grant before committing another Blaze, two bosses=" + twoBosses);
        duel.SolvingChainIndex = 1;
        var choices = twoBosses ? new[] { enemy, body, other } : new[] { enemy, body };
        var first = ai.OnSelectCard(choices, 1, 1, HintMsg.Faceup, false).Single();
        Check(first.Controller == 0 && choices.Contains(first), "Grant Blaze to our Incarnate ahead of the mirror target");
        Move(held, CardLocation.Grave);
        EndChain();
        if (!twoBosses)
        {
            Check(!Picks(set, set) && !ai.HaveSelectedCards(), "Decline Blaze when only the opposing fusion is unmarked");
            return;
        }

        Check(Picks(set, set), "A second own Incarnate is eligible in the next window");
        set.Position = (int)CardPosition.FaceUpAttack;
        Link(set);
        duel.SolvingChainIndex = 1;
        var remainingBoss = first == body ? other : body;
        Check(ai.OnSelectCard(new[] { enemy, remainingBoss }, 1, 1, HintMsg.Faceup, false).Single() == remainingBoss,
            "Use the unmarked friendly copy rather than the opposing fusion");
    }

    // After using Called by on Maxx "C", another copy can still answer
    // Veiler. A Quick-Play Spell set as fuel is unavailable that turn.
    private static void KeepCalledBy(int expected, bool reverse, params int[] offered)
    {
        const int calledBy = 24224830, veilerId = 97268402;
        StartWithGrave(2, new[] { calledBy, calledBy }, Blaze, Fires, Imperm, calledBy, Temple, Ankh);
        bot.LifePoints = 6000;
        var body = Move(bot.ExtraDeck[0], CardLocation.MonsterZone);
        var blaze = Move(InHand(Blaze), CardLocation.SpellZone);
        Link(blaze);
        duel.SolvingChainIndex = 1;
        ai.OnSelectCard(new[] { body }, 1, 1, HintMsg.Faceup, false);
        Move(blaze, CardLocation.Grave);
        EndChain();

        var menu = duel.MainPhase = new MainPhase { CanBattlePhase = true, CanEndPhase = true };
        var options = offered.Select(InHand).ToArray();
        if (reverse) Array.Reverse(options);
        foreach (var card in options)
        {
            card.ActionIndex[(int)Command.SetSpell] = menu.SpellSetableCards.Count;
            menu.SpellSetableCards.Add(card);
        }
        var choice = ai.OnSelectIdleCmd(menu);
        Check(choice.Action == Command.SetSpell && options[choice.Index].Id == expected,
            "Set offered fuel in preference order Fires, Imperm, Called by, expected=" + expected + ", reverse=" + reverse);
        Move(options[choice.Index], CardLocation.SpellZone).Position = (int)CardPosition.FaceDownDefence;
        Check(GrantedBlaze(body).Action == Command.Activate && !ai.HaveSelectedCards(),
            "Use the granted ignition with the selected fuel");
        if (expected == calledBy) return;

        Link(body, Desc(Blaze, 1));
        bot.LifePoints /= 2;
        var other = Make(Ash, CardLocation.Grave, 0, 1);
        var veiler = Make(veilerId, CardLocation.Grave, 1, 1);
        Link(veiler, Desc(veilerId, 0));
        Target(body);
        var reply = InHand(calledBy);
        Check(ai.OnSelectChain(new[] { reply }, new[] { 0 }, new[] { false }) == 0,
            "Keep the hand Quick-Play live when Veiler targets Incarnate");
        Move(reply, CardLocation.SpellZone, 1);
        Check(ai.OnSelectCard(new[] { other, veiler }, 1, 1, HintMsg.Remove, false).Single() == veiler &&
            !ai.HaveSelectedCards(), "Target the public Veiler used as cost ahead of unrelated graveyard monsters");
    }

    // With only Golem, the spare monster must be available before
    // committing to both payments. Golem frees its S/T slot on summon.
    private static void FiresForGolem(bool placed, int lost, string blocked = null)
    {
        var grave = Pieces.Take(lost).Concat(new[] { Fires }).ToArray();
        var hand = new List<int> { Golem, Gaia, Sengenjin, Blaze, Imperm, 24224830 };
        if (blocked == "spare monster" || blocked == "two free MZ") hand.Add(Ash);
        if (blocked == "one free S/T") hand.Add(Imperm);
        if (blocked == "spent Temple") hand.Add(Temple);
        StartWithGrave(5, grave, hand.ToArray());
        var golem = InHand(Golem);
        Move(InHand(Gaia), CardLocation.MonsterZone, 0);
        Move(InHand(Sengenjin), CardLocation.MonsterZone, 1);
        int slot = 0;
        foreach (int id in new[] { Blaze, Imperm, 24224830 })
            Move(InHand(id), CardLocation.SpellZone, slot++).Position = (int)CardPosition.FaceDownDefence;
        if (placed) Move(golem, CardLocation.SpellZone, 4);
        bot.LifePoints = blocked == "5000 LP" ? 5000 : 5001;
        if (blocked == "two free MZ") Move(InHand(Ash), CardLocation.MonsterZone, 2);
        if (blocked == "one free S/T")
            Move(InHand(Imperm), CardLocation.SpellZone, 3).Position = (int)CardPosition.FaceDownDefence;
        if (blocked == "spent Golem")
        {
            bot.LifePoints = 7001;
            Link(golem, Desc(Golem, 1));
            bot.LifePoints -= 2000;
            AshFirstLink();
        }
        if (blocked == "spent Temple")
        {
            var temple = Move(InHand(Temple), CardLocation.SpellZone, 5);
            Link(temple, Desc(Temple, 0));
            Link(Make(5318639, CardLocation.SpellZone, 0, 1));
            Target(temple);
            duel.SolvingChainIndex = 2;
            Move(temple, CardLocation.Grave);
            ai.OnChainSolved(2);
            EndChain();
        }
        if (blocked == "Droll")
        {
            Link(Make(94145021, CardLocation.Grave, 0, 1));
            EndChain();
        }

        string label = (placed ? "placed" : "hand") + " Golem, lost=" + lost + ", " + (blocked ?? "live");
        var trap = bot.Graveyard.Single(c => c.Id == Fires);
        bool needed = blocked == null || lost > 0;
        Check(ai.OnSelectEffectYn(trap, 0) == needed, "Use Fires only for a live route or lost pieces, " + label);
        if (!needed) return;
        Link(trap);
        Move(trap, CardLocation.Removed);
        var options = lost == 0 ? new[] { Desc(Fires, 1) } : new[] { Desc(Fires, 2), Desc(Fires, 1) };
        if (placed) Array.Reverse(options);
        Check(options[ai.OnSelectOption(options)] == Desc(Fires, blocked == null ? 1 : 2),
            "Only add a piece when Golem can use it for Temple, " + label);
        if (blocked != null) return;
        duel.SolvingChainIndex = 1;
        var choices = Pieces.Reverse().Select(id => lost == 1 && id == Arm
            ? bot.Graveyard.Single(c => c.Id == Arm) : FromDeck(id)).ToArray();
        var piece = ai.OnSelectCard(choices, 1, 1, HintMsg.AddToHand, false).Single();
        Check(choices.Contains(piece) && (lost == 0 || piece.Id == Arm), "Recover the missing Temple material, " + label);
        if (lost == 0) TakeFromDeck(piece, CardLocation.Hand);
        else Move(piece, CardLocation.Hand);
        EndChain();
        FinishGolem(golem, piece);
    }

    private static void FinishGolem(ClientCard golem, ClientCard piece)
    {
        if (golem.Location == CardLocation.Hand)
        {
            Check(Picks(golem, golem), "Place the hand Golem after Fires resolves");
            Link(golem, Desc(Golem, 0));
            duel.SolvingChainIndex = 1;
            Move(golem, CardLocation.SpellZone, 4);
            EndChain();
        }
        Check(Picks(golem, golem), "Pay for Golem with exactly three monster zones open");
        Link(golem, Desc(Golem, 1));
        bot.LifePoints -= 2000;
        duel.SolvingChainIndex = 1;
        Move(golem, CardLocation.MonsterZone, 2);
        Check(ai.OnSelectYesNo(Desc(Golem, 3)), "Accept Golem's Temple at 3001 LP");
        var temple = FromDeck(Temple);
        TakeFromDeck(temple, CardLocation.Hand);
        EndChain();
        Check(Picks(temple, temple), "Activate the searched Temple");
        Link(Move(temple, CardLocation.SpellZone, 5));
        EndChain();
        Check(Picks(temple, temple), "Use both freed Spell/Trap Zones");
        Link(temple, Desc(Temple, 0));
        duel.SolvingChainIndex = 1;
        Check(ai.OnSelectCard(new[] { piece }, 1, 1, HintMsg.ToField, false).Single() == piece,
            "Place the monster supplied by Fires from hand");
        Move(piece, CardLocation.SpellZone, 3);
        var shield = FromDeck(Shield);
        Check(ai.OnSelectCard(new[] { FromDeck(Golem), shield }, 1, 1, HintMsg.ToField, false).Single() == shield,
            "Place Shield in the zone Golem vacated");
        TakeFromDeck(shield, CardLocation.SpellZone, 4);
        EndChain();
        Check(Picks(shield, shield), "Shield can pay with 3001 LP remaining");
        Link(shield, Desc(Shield, 1));
        bot.LifePoints -= 2000;
        duel.SolvingChainIndex = 1;
        Move(shield, CardLocation.MonsterZone, 3);
        Check(ai.OnSelectYesNo(Desc(Shield, 3)), "Accept Shield's Ankh search");
        var ankh = FromDeck(Ankh);
        TakeFromDeck(ankh, CardLocation.Hand);
        EndChain();
        Check(Picks(ankh, ankh) && bot.LifePoints == 1001 && !ai.HaveSelectedCards(),
            "Use Ankh with the last open main monster zone and survive one Standby");
    }

    // One existing Incarnate and 2000 LP. A second Standby payment
    // would end the duel, but two independent damage boosts can win now.
    private static void SecondAnkh(int enemyLife, bool activate, string scenario = "open")
    {
        int fourth = scenario == "shuffled" ? 23434538 : Shield;
        Start(3, Ankh, Gaia, Golem, fourth);
        bot.LifePoints = scenario == "safe upkeep" ? 2001 : 2000;
        duel.Fields[1].LifePoints = enemyLife;
        var body = Move(bot.ExtraDeck[0], CardLocation.MonsterZone);
        Move(InHand(Gaia), CardLocation.MonsterZone, 1);
        var golem = Move(InHand(Golem), CardLocation.MonsterZone, 2);
        var fourthMonster = Move(InHand(fourth), CardLocation.MonsterZone, 3);
        if (fourth == Shield) fourthMonster.Position = (int)CardPosition.FaceUpDefence;
        if (scenario == "disabled") Update(body, true);
        if (scenario == "attacked") body.Attacked = true;
        if (scenario == "backrow")
            duel.AddCard(CardLocation.SpellZone, 0, 1, 0, (int)CardPosition.FaceDownDefence);
        if (scenario == "blocker") Make(BlueEyes, CardLocation.MonsterZone, 0, 1);
        if (scenario == "Main2")
        {
            duel.Phase = DuelPhase.Main2;
            ai.OnNewPhase();
        }
        var menu = duel.MainPhase = new MainPhase
        {
            CanBattlePhase = scenario != "no battle" && duel.Phase == DuelPhase.Main1,
            CanEndPhase = true
        };
        menu.ActivableIndexes.Add(0);
        menu.ActivableCards.Add(InHand(Ankh));
        menu.ActivableDescs.Add(0);
        if (scenario == "reposition" || scenario == "defense")
            golem.Position = (int)CardPosition.FaceUpDefence;
        if (scenario == "reposition")
        {
            menu.ReposableCards.Add(golem);
            Check(ai.OnSelectIdleCmd(menu).Action == Command.Repos,
                "Reposition Golem before counting its 2000 ATK for the additional Ankh");
            menu.ReposableCards.Clear();
            int old = golem.Position;
            golem.Position = (int)CardPosition.FaceUpAttack;
            ai.OnPosChange(golem, old, golem.Position);
        }

        var decision = ai.OnSelectIdleCmd(menu);
        Check((decision.Action == Command.Activate) == activate && !ai.HaveSelectedCards(),
            "Second Ankh at " + bot.LifePoints + " vs " + enemyLife + ", " + scenario + ", activate=" + activate);
    }

    // The pending Fusion can turn a 7000 direct attack into two.
    // Wait for resolution before spending Blaze unless that Set is threatened.
    private static void BlazeDuringAnkh(bool set, string scenario)
    {
        Start(3, Ankh, Blaze, Shield);
        bot.LifePoints = 7000;
        Move(bot.ExtraDeck[0], CardLocation.MonsterZone);
        Move(InHand(Shield), CardLocation.SpellZone, 1);
        var blaze = InHand(Blaze);
        if (set) Move(blaze, CardLocation.SpellZone, 2).Position = (int)CardPosition.FaceDownDefence;
        var ankh = InHand(Ankh);
        if (scenario == "blocker")
            Make(BlueEyes, CardLocation.MonsterZone, 0, 1).Position = (int)CardPosition.FaceUpDefence;
        if (scenario != "unrelated")
        {
            Check(Picks(ankh, blaze, ankh), "Commit the offered second Ankh before Blaze, " + scenario);
            Link(Move(ankh, CardLocation.SpellZone));
        }
        if (scenario == "negated")
        {
            var baronne = Make(84815190, CardLocation.MonsterZone, 0, 1);
            Link(baronne, Desc(baronne.Id, 1));
        }
        if (scenario == "targeted")
        {
            Link(Make(5318639, CardLocation.SpellZone, 0, 1));
            Target(blaze);
        }
        if (scenario == "unrelated") Link(Make(23434538, CardLocation.Grave, 0, 1));
        bool useNow = scenario == "targeted" || scenario == "unrelated";
        Check(ai.OnSelectChain(new[] { blaze }, new[] { 0 }, new[] { false }) == (useNow ? 0 : -1)
            && !ai.HaveSelectedCards(), "Wait on a pending Ankh unless Blaze is threatened, Set=" + set + ", " + scenario);
        if (useNow) return;

        if (scenario == "negated")
        {
            duel.SolvingChainIndex = 2;
            duel.NegatedChainIndexList.Add(1);
            Move(ankh, CardLocation.Grave);
            ai.OnChainSolved(2);
        }
        else
        {
            duel.SolvingChainIndex = 1;
            Move(bot.ExtraDeck[0], CardLocation.MonsterZone, 1);
            duel.RemoveCard(CardLocation.SpellZone, ankh, 0, 0);
            remaining.Add(ankh.Data);
            bot.SetInitialDeck(remaining);
            duel.AddCard(CardLocation.Deck, 0, 0, 0, (int)CardPosition.FaceDownDefence);
        }
        EndChain();
        Check(Menu(blaze).Action == (scenario == "open" ? Command.ToBattlePhase : Command.Activate),
            "Recheck the board after Ankh resolves or is negated, Set=" + set + ", " + scenario);
    }

    // Heart must send a monster related to its trigger to the GY before
    // it can revive. Removing Alternative first loses the once-per-duel use.
    private static void HeartBeforeFires(string scenario)
    {
        StartWithGrave(2, new[] { Heart }, Fires);
        duel.Player = 1;
        Move(bot.ExtraDeck[0], CardLocation.MonsterZone);
        var fires = Move(InHand(Fires), CardLocation.SpellZone);
        fires.Position = (int)CardPosition.FaceDownDefence;
        var dragon = Make(38517737, CardLocation.MonsterZone, 0, 1);
        var heart = bot.Graveyard.Single();
        if (scenario == "no trigger")
        {
            Check(ChainFires(fires), "Without a pending Heart, wipe the opposing 3000 ATK Alternative");
            return;
        }
        Check(ai.OnSelectEffectYn(heart, Desc(Heart, 1)), "Accept the offered Heart revival, " + scenario);
        Link(heart, Desc(Heart, 1));
        Target(dragon);
        if (scenario == "threatened")
        {
            Link(Make(8267140, CardLocation.SpellZone, 0, 1));
            duel.Fields[1].LifePoints -= 1000;
            Target(fires);
            Check(ChainFires(fires), "Use Fires when Cosmic Cyclone threatens it during the revival");
            return;
        }
        if (scenario == "chained") Link(Make(23434538, CardLocation.Grave, 0, 1));
        Check(!ChainFires(fires) && !ai.HaveSelectedCards(), "Preserve Alternative for the pending revival, " + scenario);
        if (scenario == "chained")
        {
            duel.SolvingChainIndex = 2;
            ai.OnChainSolved(2);
        }
        duel.SolvingChainIndex = 1;
        duel.RemoveCard(CardLocation.MonsterZone, dragon, 1, 0);
        duel.AddCard(CardLocation.Grave, dragon, 1, 0, (int)CardPosition.FaceUpAttack, dragon.RawId);
        ai.OnMove(dragon, 1, (int)CardLocation.MonsterZone, 1, (int)CardLocation.Grave);
        Move(heart, CardLocation.MonsterZone, 1);
        EndChain();
        Make(BlueEyes, CardLocation.MonsterZone, 0, 1);
        Check(ChainFires(fires), "Answer a new 3000 ATK monster after Heart has resolved");
    }

    private static void OtherHeartLinks(bool enemy, bool costFirst)
    {
        Start(3, Fires, enemy ? Sengenjin : Heart);
        Move(bot.ExtraDeck[0], CardLocation.MonsterZone);
        var fires = Move(InHand(Fires), CardLocation.SpellZone);
        fires.Position = (int)CardPosition.FaceDownDefence;
        Make(BlueEyes, CardLocation.MonsterZone, 0, 1);
        if (enemy)
        {
            var monster = Move(InHand(Sengenjin), CardLocation.MonsterZone, 1);
            Link(Make(Heart, CardLocation.Grave, 0, 1), Desc(Heart, 1));
            Target(monster);
        }
        else
        {
            var heart = InHand(Heart);
            if (costFirst) Move(heart, CardLocation.Grave);
            Link(heart, Desc(Heart, 0));
            if (!costFirst) Move(heart, CardLocation.Grave);
        }
        Check(ChainFires(fires), "Only our revival conflicts with Fires, enemy=" + enemy + ", cost first=" + costFirst);
    }

    private static MainPhase SetOffers(params ClientCard[] cards)
    {
        var menu = duel.MainPhase = new MainPhase
        {
            CanBattlePhase = duel.Turn > 1 && duel.Phase == DuelPhase.Main1,
            CanEndPhase = true
        };
        foreach (var card in cards)
        {
            card.ActionIndex[(int)Command.SetSpell] = menu.SpellSetableCards.Count;
            menu.SpellSetableCards.Add(card);
        }
        return menu;
    }

    private static void FragranceLastZone(bool reverse)
    {
        Start(2, Fires, Fires, 24224830, Blaze, Blaze, Ankh);
        Make(58921041, CardLocation.SpellZone, 0, 1);
        int slot = 0;
        foreach (int id in new[] { Fires, Fires, 24224830, Blaze })
            Move(InHand(id), CardLocation.SpellZone, slot++).Position = (int)CardPosition.FaceDownDefence;
        var ankh = InHand(Ankh);
        var choices = new[] { InHand(Blaze), ankh };
        if (reverse) Array.Reverse(choices);
        var action = ai.OnSelectIdleCmd(SetOffers(choices));
        Check(action.Action == Command.SetSpell && choices[action.Index] == ankh && !ai.HaveSelectedCards(),
            "Use the last zone for Ankh under Anti-Spell Fragrance, reverse=" + reverse);
        Move(ankh, CardLocation.SpellZone, 4).Position = (int)CardPosition.FaceDownDefence;

        // The core offers activation only after the opposing turn has ended.
        NextOwnTurn();
        Check(Picks(ankh, ankh), "Activate the earlier Set Ankh when legally offered under Fragrance");
        ankh.Position = (int)CardPosition.FaceUpAttack;
        Link(ankh);
        duel.SolvingChainIndex = 1;
        var pieces = Pieces.Select(FromDeck).ToArray();
        var shown = ai.OnSelectCard(pieces, 5, 5, HintMsg.Confirm, false);
        var boss = ai.OnSelectCard(bot.ExtraDeck.ToArray(), 1, 1, HintMsg.SpSummon, false).Single();
        Check(shown.Count == 5 && pieces.All(shown.Contains) && boss.Id == Incarnate && bot.ExtraDeck.Contains(boss),
            "Use the five offered pieces and an offered fusion after the delayed activation");
    }

    private static void FragranceChoice(string scenario)
    {
        Start(3, Ankh, Ankh, Imperm, Arm);
        if (scenario == "unknown")
            duel.AddCard(CardLocation.SpellZone, 0, 1, 0, (int)CardPosition.FaceDownDefence);
        else
            Update(Make(58921041, CardLocation.SpellZone, 0, 1), scenario == "disabled");
        if (scenario == "already set")
            Move(InHand(Ankh), CardLocation.SpellZone).Position = (int)CardPosition.FaceDownDefence;
        if (scenario == "missing piece") Move(InHand(Arm), CardLocation.Removed);
        var imperm = InHand(Imperm);
        var menu = scenario == "not offered" ? SetOffers(imperm) : SetOffers(imperm, InHand(Ankh));
        var action = ai.OnSelectIdleCmd(menu);
        int expected = scenario == "active" ? Ankh : Imperm;
        Check(action.Action == Command.SetSpell && menu.SpellSetableCards[action.Index].Id == expected,
            "Give priority only to the first live Ankh under active Fragrance, " + scenario);
    }

    private static void FragranceReveal()
    {
        Start(2, Golem, Ankh, Imperm);
        Make(58921041, CardLocation.SpellZone, 0, 1);
        var golem = Move(InHand(Golem), CardLocation.SpellZone);
        var ankh = InHand(Ankh);
        var menu = SetOffers(InHand(Imperm), ankh);
        menu.ActivableIndexes.Add(0);
        menu.ActivableCards.Add(golem);
        menu.ActivableDescs.Add(Desc(Golem, 1));
        Check(ai.OnSelectIdleCmd(menu).Action == Command.Activate, "Keep the hand reveal for Golem before setting Ankh");
        Link(golem, Desc(Golem, 1));
        Check(ai.OnSelectYesNo(Desc(Golem, 2)) &&
            ai.OnSelectCard(new[] { ankh }, 1, 1, HintMsg.Confirm, false).Single() == ankh,
            "Fragrance does not prevent the free continuous effect");
        duel.SolvingChainIndex = 1;
        Move(golem, CardLocation.MonsterZone);
        EndChain();
        Check(ai.OnSelectIdleCmd(SetOffers(ankh)).Action == Command.ToBattlePhase,
            "Allow the live attack before Main Phase 2");
        duel.Phase = DuelPhase.Main2;
        ai.OnNewPhase();
        menu = SetOffers(InHand(Imperm), ankh);
        var action = ai.OnSelectIdleCmd(menu);
        Check(action.Action == Command.SetSpell && menu.SpellSetableCards[action.Index] == ankh,
            "Set Ankh in Main Phase 2 after the reveal and battle");
    }

    private static void OfferActivation(MainPhase menu, ClientCard card, int description)
    {
        menu.ActivableIndexes.Add(menu.ActivableCards.Count);
        menu.ActivableCards.Add(card);
        menu.ActivableDescs.Add(description);
    }

    private static void DelayedTemple(bool fragrance, bool reverse)
    {
        Start(2, Temple, Temple, Arm);
        if (fragrance) Make(58921041, CardLocation.SpellZone, 0, 1);
        var temple = Move(InHand(Temple), CardLocation.SpellZone, 5);
        temple.Position = (int)CardPosition.FaceDownDefence;
        var spare = InHand(Temple);
        NextOwnTurn();
        var menu = SetOffers(spare);
        if (!fragrance && !reverse) OfferActivation(menu, spare, 0);
        OfferActivation(menu, temple, 0);
        if (!fragrance && reverse) OfferActivation(menu, spare, 0);
        var choice = ai.OnSelectIdleCmd(menu);
        Check(choice.Action == Command.Activate && menu.ActivableCards[choice.Index] == temple && !ai.HaveSelectedCards(),
            "Activate the exact Set Temple in the Field Zone, Fragrance=" + fragrance + ", reverse=" + reverse);
        temple.Position = (int)CardPosition.FaceUpAttack;
        Link(temple);
        EndChain();
        Check(Picks(temple, temple), "Initial Temple activation leaves its placement ignition available");
        if (fragrance) FinishDelayedTemple(temple, InHand(Arm), 0);
    }

    private static void FinishDelayedTemple(ClientCard temple, ClientCard piece, int firstSlot)
    {
        Link(temple, Desc(Temple, 0));
        duel.SolvingChainIndex = 1;
        Check(ai.OnSelectCard(new[] { piece }, 1, 1, HintMsg.ToField, false).Single() == piece,
            "Place the hand material despite Fragrance");
        Move(piece, CardLocation.SpellZone, firstSlot);
        var shield = FromDeck(Shield);
        Check(ai.OnSelectCard(new[] { FromDeck(Golem), shield }, 1, 1, HintMsg.ToField, false).Single() == shield,
            "Place Shield directly from deck as the second Continuous Spell");
        TakeFromDeck(shield, CardLocation.SpellZone, firstSlot + 1);
        EndChain();
        Check(Picks(shield, shield), "Fragrance permits the placed Shield's ignition");
        Link(shield, Desc(Shield, 1));
        bot.LifePoints -= 2000;
        duel.SolvingChainIndex = 1;
        Move(shield, CardLocation.MonsterZone).Position = (int)CardPosition.FaceUpDefence;
        Check(ai.OnSelectYesNo(Desc(Shield, 3)), "Accept the search for next turn's Ankh");
        var ankh = FromDeck(Ankh);
        TakeFromDeck(ankh, CardLocation.Hand);
        EndChain();
        var menu = SetOffers(ankh);
        var action = ai.OnSelectIdleCmd(menu);
        Check(action.Action == Command.SetSpell && menu.SpellSetableCards[action.Index] == ankh,
            "Set the searched Ankh in Shield's vacated zone");
        Move(ankh, CardLocation.SpellZone, firstSlot + 1).Position = (int)CardPosition.FaceDownDefence;
        NextOwnTurn();
        Check(Picks(ankh, ankh) && bot.SpellZone[firstSlot] == piece && !ai.HaveSelectedCards(),
            "Activate Ankh on a later offer while the limb is still placed");
    }

    private static void KeepExistingTemple(bool faceUp)
    {
        Start(2, Temple, Temple);
        Make(58921041, CardLocation.SpellZone, 0, 1);
        var temple = Move(InHand(Temple), CardLocation.SpellZone, 5);
        if (!faceUp) temple.Position = (int)CardPosition.FaceDownDefence;
        Check(ai.OnSelectIdleCmd(SetOffers(InHand(Temple))).Action != Command.SetSpell,
            "Avoid replacing an existing Temple with a new Set under Fragrance, face up=" + faceUp);
    }

    // Three ordinary S/T slots filled, but Temple needs both remaining
    // slots before Shield can summon itself and free one for Ankh.
    private static void ReserveTempleZones(bool reverse)
    {
        Start(2, Temple, Fires, Fires, 24224830, Blaze, Arm);
        Make(58921041, CardLocation.SpellZone, 0, 1);
        int slot = 0;
        foreach (int id in new[] { Fires, Fires, 24224830 })
            Move(InHand(id), CardLocation.SpellZone, slot++).Position = (int)CardPosition.FaceDownDefence;
        var temple = InHand(Temple);
        var blaze = InHand(Blaze);
        var choices = new[] { blaze, temple };
        if (reverse) Array.Reverse(choices);
        var action = ai.OnSelectIdleCmd(SetOffers(choices));
        Check(action.Action == Command.SetSpell && choices[action.Index] == temple,
            "Set Temple in the Field Zone without spending either remaining S/T slot, reverse=" + reverse);
        Move(temple, CardLocation.SpellZone, 5).Position = (int)CardPosition.FaceDownDefence;
        Check(ai.OnSelectIdleCmd(SetOffers(blaze)).Action != Command.SetSpell,
            "Preserve two lanes for the already Set Temple instead of setting Blaze");
        NextOwnTurn();
        var menu = SetOffers(blaze);
        OfferActivation(menu, temple, 0);
        Check(ai.OnSelectIdleCmd(menu).Action == Command.Activate, "Activate Temple on the next legal turn");
        temple.Position = (int)CardPosition.FaceUpAttack;
        Link(temple);
        EndChain();
        Check(Picks(temple, temple), "Take the placement offer with exactly two S/T slots left");
        FinishDelayedTemple(temple, InHand(Arm), 3);
    }

    private static void TempleZoneControl(string scenario)
    {
        var hand = new List<int> { Temple, Fires, Fires, 24224830, Imperm };
        if (scenario != "no material") hand.Add(Arm);
        if (scenario == "missing piece") hand.Add(Ash);
        if (scenario == "direct Ankh") hand.Add(Ankh);
        Start(4, hand.ToArray());
        if (scenario != "no Fragrance")
            Update(Make(58921041, CardLocation.SpellZone, 0, 1), scenario == "disabled");
        var temple = InHand(Temple);
        if (scenario != "hand Temple")
            Move(temple, CardLocation.SpellZone, 5).Position = (int)CardPosition.FaceDownDefence;
        if (scenario == "missing piece") Move(InHand(Arm), CardLocation.Grave);
        if (scenario == "3000 LP") bot.LifePoints = 3000;
        if (scenario == "3001 LP") bot.LifePoints = 3001;
        if (scenario == "established") Move(bot.ExtraDeck[0], CardLocation.MonsterZone).Position =
            (int)CardPosition.FaceUpDefence;
        Move(InHand(Fires), CardLocation.SpellZone).Position = (int)CardPosition.FaceDownDefence;
        Move(InHand(24224830), CardLocation.SpellZone, 1).Position = (int)CardPosition.FaceDownDefence;
        if (scenario == "duplicate")
            Move(InHand(Imperm), CardLocation.SpellZone, 2).Position = (int)CardPosition.FaceDownDefence;
        else if (scenario != "three open")
            Move(InHand(Fires), CardLocation.SpellZone, 2).Position = (int)CardPosition.FaceDownDefence;
        var candidate = InHand(scenario == "duplicate" ? Fires : Imperm);
        bool direct = scenario == "direct Ankh";
        var menu = direct ? SetOffers(candidate, InHand(Ankh)) : SetOffers(candidate);
        var action = ai.OnSelectIdleCmd(menu);
        bool hold = scenario == "hand Temple" || scenario == "duplicate" || scenario == "3001 LP";
        Check((hold ? action.Action != Command.SetSpell : action.Action == Command.SetSpell &&
            menu.SpellSetableCards[action.Index] == (direct ? InHand(Ankh) : candidate)) && !ai.HaveSelectedCards(),
            "Reserve two slots only for a live delayed Temple, " + scenario);
    }

    private static void DelayedMaiden(bool viaGolem)
    {
        const int maidenId = 37552929;
        Start(2, viaGolem ? Golem : Temple, maidenId);
        Make(58921041, CardLocation.SpellZone, 0, 1);
        var maiden = InHand(maidenId);
        bot.LifePoints = viaGolem ? 5001 : 3001;
        if (viaGolem)
        {
            var golem = Move(InHand(Golem), CardLocation.SpellZone);
            Check(Picks(golem, maiden, golem), "Use paid Golem before committing Maiden");
            Link(golem, Desc(Golem, 1));
            bot.LifePoints -= 2000;
            duel.SolvingChainIndex = 1;
            Move(golem, CardLocation.MonsterZone).Position = (int)CardPosition.FaceUpDefence;
            Check(ai.OnSelectYesNo(Desc(Golem, 3)), "Accept Golem's delayed Temple search");
            TakeFromDeck(FromDeck(Temple), CardLocation.Hand);
            EndChain();
        }
        var temple = InHand(Temple);
        var menu = SetOffers(temple);
        OfferActivation(menu, maiden, Desc(maidenId, 0));
        Check(ai.OnSelectIdleCmd(menu).Action == Command.SetSpell,
            "Set Temple while preserving Maiden as its only material, via Golem=" + viaGolem);
        Move(temple, CardLocation.SpellZone, 5).Position = (int)CardPosition.FaceDownDefence;
        Check(!Picks(maiden, maiden), "Do not strand the newly Set Temple by placing Maiden early");
        NextOwnTurn();
        menu = SetOffers();
        OfferActivation(menu, maiden, Desc(maidenId, 0));
        OfferActivation(menu, temple, 0);
        var action = ai.OnSelectIdleCmd(menu);
        Check(action.Action == Command.Activate && menu.ActivableCards[action.Index] == temple,
            "Choose Temple first when both activation offers return");
        temple.Position = (int)CardPosition.FaceUpAttack;
        Link(temple);
        EndChain();
        Check(Picks(temple, maiden, temple), "Use Temple's placement before Maiden's own ignition");
        Link(temple, Desc(Temple, 0));
        duel.SolvingChainIndex = 1;
        Check(ai.OnSelectCard(new[] { maiden }, 1, 1, HintMsg.ToField, false).Single() == maiden,
            "Commit Maiden through Temple, keeping the deck placement");
        Move(maiden, CardLocation.SpellZone);
        var shield = FromDeck(Shield);
        Check(ai.OnSelectCard(new[] { FromDeck(Golem), shield }, 1, 1, HintMsg.ToField, false).Single() == shield,
            "Reach Shield using the only spare monster");
        TakeFromDeck(shield, CardLocation.SpellZone, 1);
        EndChain();
        Check(Picks(shield, shield) && bot.LifePoints == 3001 && !ai.HaveSelectedCards(),
            "Use the last safely funded Shield payment after preserving Maiden");
    }

    private static void MaidenControl(string scenario)
    {
        const int maidenId = 37552929;
        Start(2, Temple, maidenId, Arm, Imperm, Fires, 24224830);
        Update(Make(58921041, CardLocation.SpellZone, 0, 1), scenario == "disabled");
        Move(InHand(Temple), CardLocation.SpellZone, 5).Position = (int)CardPosition.FaceDownDefence;
        var maiden = InHand(maidenId);
        Move(InHand(Imperm), CardLocation.SpellZone).Position = (int)CardPosition.FaceDownDefence;
        Move(InHand(Fires), CardLocation.SpellZone, 1).Position = (int)CardPosition.FaceDownDefence;
        if (scenario != "three open")
            Move(InHand(24224830), CardLocation.SpellZone, 2).Position = (int)CardPosition.FaceDownDefence;
        if (scenario == "low LP") bot.LifePoints = 3000;
        if (scenario == "direct Ankh") TakeFromDeck(FromDeck(Ankh), CardLocation.Hand);
        Check(Picks(maiden, maiden) == (scenario != "two open"),
            "Allow Maiden unless a live delayed Temple needs its slot, " + scenario);
        if (scenario != "three open") return;
        Link(maiden, Desc(maidenId, 0));
        duel.SolvingChainIndex = 1;
        Move(maiden, CardLocation.SpellZone, 2);
        EndChain();
        duel.Player = 1;
        duel.Turn++;
        ai.OnNewTurn();
        ai.OnNewPhase();
        Link(Make(5318639, CardLocation.SpellZone, 1, 1));
        Target(maiden);
        Check(Offer(maiden, 1), "Accept the placed Maiden trigger against an opposing activation");
    }

    // Dragon Spirit of White will banish the targeted trap even if Fires
    // is chained. When Spirit is alone, Heart can remove it and revive.
    private static void SpiritTargetsFires(string scenario)
    {
        StartWithGrave(2, scenario == "no Heart" ? new int[0] : new[] { Heart }, Fires);
        duel.Player = 1;
        Move(bot.ExtraDeck[0], CardLocation.MonsterZone);
        var fires = Move(InHand(Fires), CardLocation.SpellZone);
        fires.Position = (int)CardPosition.FaceDownDefence;
        var spirit = Make(45467446, CardLocation.MonsterZone, 0, 1);
        if (scenario == "extra monster") Make(BlueEyes, CardLocation.MonsterZone, 1, 1);
        if (scenario == "extra Set")
            duel.AddCard(CardLocation.SpellZone, 0, 1, 0, (int)CardPosition.FaceDownDefence);
        Link(spirit);
        Target(fires);
        if (scenario == "no Heart")
        {
            Check(ChainFires(fires), "Without a revival, use the targeted trap before Spirit banishes it");
            return;
        }

        // Heart's delayed trigger does not send MSG_BECOME_TARGET for Spirit.
        // The target that is actually reported belongs to the lower link.
        var heart = bot.Graveyard.Single();
        Link(heart, Desc(Heart, 1));
        bool extra = scenario != "alone";
        Check(ChainFires(fires) == extra && !ai.HaveSelectedCards(),
            "Weigh the targeted Fires against Heart's send and revival, Spirit " + scenario);
        if (extra) return;

        duel.SolvingChainIndex = 2;
        duel.RemoveCard(CardLocation.MonsterZone, spirit, 1, 0);
        duel.AddCard(CardLocation.Grave, spirit, 1, 0, (int)CardPosition.FaceUpAttack, spirit.RawId);
        ai.OnMove(spirit, 1, (int)CardLocation.MonsterZone, 1, (int)CardLocation.Grave);
        Move(heart, CardLocation.MonsterZone, 1);
        ai.OnChainSolved(2);
        duel.SolvingChainIndex = 1;
        Move(fires, CardLocation.Removed);
        EndChain();
        duel.Turn++;
        duel.Player = 0;
        ai.OnNewTurn();
        ai.OnNewPhase();
        Check(Menu().Action == Command.ToBattlePhase && bot.MonsterZone[1] == heart && bot.Banished.Contains(fires),
            "Keep the revived attacker after Spirit removes the trap");
    }

    // With Fragrance active, a newly Set replacement cannot be activated
    // this turn. Make the decision before the opponent reveals any answer.
    private static void SpareSetAnkh(string scenario, bool reverse = false)
    {
        bool live = scenario == "Judgment" || scenario == "Macro";
        var hand = new List<int> { Ankh, Ankh, Fires, Imperm, 24224830, Blaze };
        if (scenario == "two Set") hand.Add(Ankh);
        if (scenario == "missing piece") hand.Add(Arm);
        Start(2, hand.ToArray());
        if (scenario != "no Fragrance")
            Update(Make(58921041, CardLocation.SpellZone, 0, 1), scenario == "disabled");
        if (scenario != "no backrow")
            duel.AddCard(CardLocation.SpellZone, 0, 1, 1, (int)CardPosition.FaceDownDefence);
        if (scenario == "Macro") Make(30241314, CardLocation.SpellZone, 2, 1);
        if (scenario == "missing piece") Move(InHand(Arm), CardLocation.Removed);
        var first = Move(InHand(Ankh), CardLocation.SpellZone);
        first.Position = (int)CardPosition.FaceDownDefence;
        Move(InHand(Fires), CardLocation.SpellZone, 1).Position = (int)CardPosition.FaceDownDefence;
        Move(InHand(24224830), CardLocation.SpellZone, 2).Position = (int)CardPosition.FaceDownDefence;
        bool room = scenario == "two free";
        if (!room)
            Move(InHand(scenario == "two Set" ? Ankh : Imperm), CardLocation.SpellZone, 3).Position =
                (int)CardPosition.FaceDownDefence;
        var spare = InHand(Ankh);
        var alternative = InHand(room ? Imperm : Blaze);
        var choices = new[] { alternative, spare };
        if (reverse) Array.Reverse(choices);
        var action = ai.OnSelectIdleCmd(SetOffers(choices));
        if (scenario == "disabled" || scenario == "no Fragrance")
        {
            Check(action.Action != Command.SetSpell, "Do not force a second Set without active Fragrance, " + scenario);
            return;
        }
        Check(action.Action == Command.SetSpell && choices[action.Index] == (live ? spare : alternative),
            "Use the final slot for a live spare Ankh against unknown backrow, " + scenario + ", reverse=" + reverse);
        if (!live) return;
        Move(spare, CardLocation.SpellZone, 4).Position = (int)CardPosition.FaceDownDefence;
        NextOwnTurn();
        Check(Picks(first, first, spare), "Activate the earlier Set before any interruption is public");
        first.Position = (int)CardPosition.FaceUpAttack;
        Link(first);
        var judgment = duel.Fields[1].SpellZone[1];
        judgment.SetId(41420027);
        judgment.Position = (int)CardPosition.FaceUpAttack;
        Update(judgment);
        Link(judgment);
        duel.Fields[1].LifePoints /= 2;
        duel.SolvingChainIndex = 2;
        duel.NegatedChainIndexList.Add(1);
        var destination = scenario == "Macro" ? CardLocation.Removed : CardLocation.Grave;
        Move(first, destination);
        ai.OnChainSolved(2);
        EndChain();
        duel.RemoveCard(CardLocation.SpellZone, judgment, 1, 1);
        duel.AddCard(destination, judgment, 1, 0, (int)CardPosition.FaceUpAttack, judgment.RawId);
        ai.OnMove(judgment, 1, (int)CardLocation.SpellZone, 1, (int)destination);
        Check(Picks(spare, spare) && first.Location == destination && !ai.HaveSelectedCards(),
            "Use the prior Set spare after a negated activation sends the first to " + destination);
    }

    private static void BlazeDuringHeart(bool costFirst, string scenario)
    {
        Start(3, Heart, Blaze, Fires);
        bot.LifePoints = 7000;
        Move(bot.ExtraDeck[0], CardLocation.MonsterZone);
        Move(InHand(Fires), CardLocation.SpellZone).Position = (int)CardPosition.FaceDownDefence;
        var blaze = Move(InHand(Blaze), CardLocation.SpellZone, 1);
        blaze.Position = (int)CardPosition.FaceDownDefence;
        var heart = InHand(Heart);
        if (scenario == "revival")
        {
            Move(heart, CardLocation.Grave);
            Make(BlueEyes, CardLocation.MonsterZone, 0, 1);
            Link(heart, Desc(Heart, 1));
        }
        else
        {
            Check(Picks(heart, blaze, heart), "Take the hand search before the Set Blaze");
            if (costFirst) Move(heart, CardLocation.Grave);
            Link(heart, Desc(Heart, 0));
            if (!costFirst) Move(heart, CardLocation.Grave);
        }
        if (scenario == "targeted")
        {
            Link(Make(5318639, CardLocation.SpellZone, 0, 1));
            Target(blaze);
        }
        if (scenario == "Ash") Link(Make(Ash, CardLocation.Grave, 0, 1));
        bool immediate = scenario == "targeted" || scenario == "revival";
        Check(ai.OnSelectChain(new[] { blaze }, new[] { 0 }, new[] { false }) == (immediate ? 0 : -1)
            && !ai.HaveSelectedCards(), "Wait on Heart's Ankh search, " + scenario + ", cost first=" + costFirst);
        if (immediate) return;

        if (scenario == "Ash")
        {
            duel.SolvingChainIndex = 2;
            duel.NegatedChainIndexList.Add(1);
            ai.OnChainSolved(2);
            EndChain();
            Check(Picks(blaze, blaze), "Retry Blaze after Ash prevents the second Ankh");
            return;
        }
        duel.SolvingChainIndex = 1;
        var ankh = FromDeck(Ankh);
        TakeFromDeck(ankh, CardLocation.Hand);
        EndChain();
        Check(Picks(ankh, blaze, ankh), "Prefer the newly added Ankh to the Set Blaze");
        Link(Move(ankh, CardLocation.SpellZone, 2));
        Check(ai.OnSelectChain(new[] { blaze }, new[] { 0 }, new[] { false }) == -1,
            "Continue waiting for the actual Fusion");
        duel.SolvingChainIndex = 1;
        Move(bot.ExtraDeck[0], CardLocation.MonsterZone, 1);
        duel.RemoveCard(CardLocation.SpellZone, ankh, 0, 2);
        remaining.Add(ankh.Data);
        bot.SetInitialDeck(remaining);
        duel.AddCard(CardLocation.Deck, 0, 0, 0, (int)CardPosition.FaceDownDefence);
        EndChain();
        Check(Menu(blaze).Action == Command.ToBattlePhase && bot.LifePoints == 7000 && blaze.IsFacedown(),
            "Use both direct attacks without spending Blaze and half our life");
    }

    private static void TempleWithSetAnkh(int material, bool reverse)
    {
        Start(2, Temple, Ankh, material);
        Make(58921041, CardLocation.SpellZone, 0, 1);
        var temple = Move(InHand(Temple), CardLocation.SpellZone, 5);
        var set = Move(InHand(Ankh), CardLocation.SpellZone);
        set.Position = (int)CardPosition.FaceDownDefence;
        var monster = InHand(material);
        Check(!Picks(temple, temple) && !ai.HaveSelectedCards(),
            "Keep " + monster.Name + " while the newly Set Ankh waits for its legal turn");
        NextOwnTurn();
        var offers = new[] { temple, set };
        if (reverse) Array.Reverse(offers);
        Check(Picks(set, offers) && bot.Hand.Contains(monster),
            "Use the Set Ankh before a redundant Temple placement, reverse=" + reverse);
        set.Position = (int)CardPosition.FaceUpAttack;
        Link(set);
        Link(Make(41420027, CardLocation.SpellZone, 1, 1));
        duel.Fields[1].LifePoints /= 2;
        duel.SolvingChainIndex = 2;
        duel.NegatedChainIndexList.Add(1);
        Move(set, CardLocation.Grave);
        ai.OnChainSolved(2);
        EndChain();
        Check(Picks(temple, temple) && !ai.HaveSelectedCards(),
            "Reconsider Temple once Judgment has removed the only Set Ankh");
        Link(temple, Desc(Temple, 0));
        duel.SolvingChainIndex = 1;
        Check(ai.OnSelectCard(new[] { monster }, 1, 1, HintMsg.ToField, false).Single() == monster,
            "The saved monster can now fund the recovery");
        Move(monster, CardLocation.SpellZone);
        var shield = FromDeck(Shield);
        Check(ai.OnSelectCard(new[] { FromDeck(Golem), shield }, 1, 1, HintMsg.ToField, false).Single() == shield,
            "Place a live Shield for a replacement Ankh");
    }

    private static void TempleWithReveal(int material)
    {
        Start(4, Temple, Ankh, Ankh, material);
        Make(58921041, CardLocation.SpellZone, 0, 1);
        var temple = Move(InHand(Temple), CardLocation.SpellZone, 5);
        var set = Move(InHand(Ankh), CardLocation.SpellZone);
        set.Position = (int)CardPosition.FaceDownDefence;
        NextOwnTurn();
        if (material == Ash)
        {
            Check(Picks(set, temple, set), "Even with a reveal, keep the only Ash instead of placing it");
            return;
        }
        Check(Picks(temple, set, temple), "A separate hand Ankh makes the free Temple route live");
        Link(temple, Desc(Temple, 0));
        duel.SolvingChainIndex = 1;
        var piece = InHand(material);
        Check(ai.OnSelectCard(new[] { piece }, 1, 1, HintMsg.ToField, false).Single() == piece,
            "Use the spare piece when a hand reveal is possible");
        Move(piece, CardLocation.SpellZone, 1);
        var body = FromDeck(Sengenjin);
        Check(ai.OnSelectCard(new[] { FromDeck(Shield), body }, 1, 1, HintMsg.ToField, false).Single() == body,
            "Place Sengenjin for the free summon");
        TakeFromDeck(body, CardLocation.SpellZone, 2);
        EndChain();
        Check(Picks(body, set, body), "Use the free body before Ankh locks summons");
        Link(body, Desc(Sengenjin, 1));
        var held = InHand(Ankh);
        Check(ai.OnSelectYesNo(Desc(Sengenjin, 2)) &&
            ai.OnSelectCard(new[] { held }, 1, 1, HintMsg.Confirm, false).Single() == held,
            "Reveal the offered hand Ankh while the other copy stays Set");
    }

    private static void OpposingMonsterLeaves(ClientCard card)
    {
        duel.RemoveCard(CardLocation.MonsterZone, card, 1, card.Sequence);
        duel.AddCard(CardLocation.Grave, card, 1, 0, (int)CardPosition.FaceUpAttack, card.RawId);
        ai.OnMove(card, 1, (int)CardLocation.MonsterZone, 1, (int)CardLocation.Grave);
    }

    private static void HeartAgainstPhantom(string scenario)
    {
        const int phantomId = 80453041, maxxC = 23434538, phoenix = 60461804;
        StartWithGrave(1, new[] { Heart }, Fires, maxxC);
        var heart = bot.Graveyard.Single();
        var boss = Move(bot.ExtraDeck[0], CardLocation.MonsterZone);
        var fires = InHand(Fires);
        if (scenario != "fresh" && scenario != "in hand")
            Move(fires, CardLocation.SpellZone).Position = (int)CardPosition.FaceDownDefence;
        if (scenario == "spent Fires")
        {
            var second = FromDeck(Fires);
            TakeFromDeck(second, CardLocation.SpellZone, 1);
            second.Position = (int)CardPosition.FaceDownDefence;
        }
        duel.Player = 1;
        duel.Turn++;
        ai.OnNewTurn();
        ai.OnNewPhase();
        if (scenario == "fresh")
        {
            // An observed Deck-to-field Set is not yet a live response.
            fires = FromDeck(Fires);
            TakeFromDeck(fires, CardLocation.SpellZone);
            fires.Position = (int)CardPosition.FaceDownDefence;
        }
        if (scenario == "no boss") Move(boss, CardLocation.Grave);
        if (scenario == "Decree" || scenario == "disabled Decree")
            Update(Make(51452091, CardLocation.SpellZone, 0, 1), scenario == "disabled Decree");
        if (scenario == "column")
        {
            Link(Make(Imperm, CardLocation.SpellZone, 4, 1));
            Target(boss);
            duel.SolvingChainIndex = 1;
            ai.OnHintZone(1, 0x1000);
            EndChain();
        }
        if (scenario == "spent Fires")
        {
            var old = bot.SpellZone[1];
            var previous = Make(BlueEyes, CardLocation.MonsterZone, 1, 1);
            old.Position = (int)CardPosition.FaceUpAttack;
            Link(old);
            duel.SolvingChainIndex = 1;
            OpposingMonsterLeaves(previous);
            Move(old, CardLocation.Grave);
            EndChain();
        }
        if (scenario == "spent Phantom" || scenario == "new turn")
        {
            var previous = Make(phantomId, CardLocation.MonsterZone, 0, 1);
            var draw = InHand(maxxC);
            Link(draw, Desc(maxxC, 0));
            Move(draw, CardLocation.Grave);
            Link(previous, Desc(phantomId, 0));
            OpposingMonsterLeaves(previous);
            duel.SolvingChainIndex = 2;
            ai.OnChainSolved(2);
            EndChain();
            if (scenario == "new turn")
            {
                for (int player = 0; player <= 1; ++player)
                {
                    duel.Turn++;
                    duel.Player = player;
                    ai.OnNewTurn();
                    ai.OnNewPhase();
                }
            }
        }
        if (scenario == "Almiraj") Make(60303245, CardLocation.MonsterZone, 5, 1);
        var threat = Make(scenario == "Phoenix" ? phoenix : phantomId, CardLocation.MonsterZone, 0, 1);
        if (scenario == "disabled Phantom") Update(threat, true);
        bool sweep = scenario == "alone" || scenario == "Almiraj" || scenario == "disabled Decree" || scenario == "new turn";
        Check(ai.OnSelectEffectYn(heart, Desc(Heart, 1)) == !sweep && !ai.HaveSelectedCards(),
            "Keep Heart for later only with live Fires against an unspent Phantom, " + scenario);
        if (sweep)
            Check(ChainFires(fires), "Use the offered trap in the following response window, " + scenario);
        else if (scenario == "Phoenix")
        {
            Link(heart, Desc(Heart, 1));
            Link(threat, Desc(phoenix, 0));
            Check(!ChainFires(fires), "Do not spend Fires over Heart responding to Destroyer Phoenix Enforcer");
        }
    }

    // After a search resolves, the core can offer a Quick-Play Spell with
    // no chain link before the next idle menu includes Normal Spells.
    private static void BlazeAfterSearch(int timing, string scenario)
    {
        Start(1, Heart, Blaze, Fires);
        var blaze = Move(InHand(Blaze), CardLocation.SpellZone);
        blaze.Position = (int)CardPosition.FaceDownDefence;
        Move(InHand(Fires), CardLocation.SpellZone, 1).Position = (int)CardPosition.FaceDownDefence;
        Move(bot.ExtraDeck[0], CardLocation.MonsterZone);
        NextOwnTurn();
        bot.LifePoints = 7000;
        if (scenario == "Fragrance") Make(58921041, CardLocation.SpellZone, 0, 1);
        var heart = InHand(Heart);
        Check(Picks(heart, blaze, heart), "Choose Heart from the original idle menu before the search");
        Link(heart, Desc(Heart, 0));
        Move(heart, CardLocation.Grave);
        var ankh = FromDeck(Ankh);
        if (scenario == "Ash")
            AshFirstLink();
        else
        {
            duel.SolvingChainIndex = 1;
            TakeFromDeck(ankh, CardLocation.Hand);
            EndChain();
        }
        if (scenario == "targeted")
        {
            Link(Make(5318639, CardLocation.SpellZone, 0, 1));
            Target(blaze);
        }

        bool wait = scenario == "both" || scenario == "only Blaze";
        Check(ai.OnSelectChain(new[] { blaze }, new[] { 0 }, new[] { false }, timing) == (wait ? -1 : 0)
            && !ai.HaveSelectedCards(), "Recheck the fast window after the search, " + scenario + ", timing=" + timing);
        if (!wait) return;
        if (scenario == "only Blaze")
            Check(Picks(blaze, blaze), "Accept Blaze from the new idle menu when Ankh is not offered");
        else
            Check(Picks(ankh, blaze, ankh), "Use the actual Ankh offer after passing the fast window");
    }

    private static void BlazeAfterLock()
    {
        Start(1, Ankh, Ankh, Fires, Blaze);
        var blaze = Move(InHand(Blaze), CardLocation.SpellZone);
        blaze.Position = (int)CardPosition.FaceDownDefence;
        Move(InHand(Fires), CardLocation.SpellZone, 1).Position = (int)CardPosition.FaceDownDefence;
        NextOwnTurn();
        bot.LifePoints = 7000;
        var ankh = Move(InHand(Ankh), CardLocation.SpellZone, 2);
        Link(ankh);
        duel.SolvingChainIndex = 1;
        Move(bot.ExtraDeck[0], CardLocation.MonsterZone);
        duel.RemoveCard(CardLocation.SpellZone, ankh, 0, 2);
        remaining.Add(ankh.Data);
        bot.SetInitialDeck(remaining);
        duel.AddCard(CardLocation.Deck, 0, 0, 0, (int)CardPosition.FaceDownDefence);
        EndChain();
        Check(ai.OnSelectChain(new[] { blaze }, new[] { 0 }, new[] { false }, 0) == 0,
            "The remaining hand Ankh cannot justify delaying Blaze after the summon lock");
    }

    private static void TempleBeforeBlaze(int material, bool reverse, string fuel)
    {
        bool set = fuel == "Fires";
        bool granted = fuel == "grant";
        var hand = new List<int> { Temple, Blaze, material };
        if (set) hand.Add(Fires);
        if (fuel == "hand" || granted) hand.Add(Imperm);
        Start(1, hand.ToArray());
        var temple = Move(InHand(Temple), CardLocation.SpellZone, 5);
        var boss = Move(bot.ExtraDeck[0], CardLocation.MonsterZone);
        var blaze = InHand(Blaze);
        if (set)
        {
            Move(InHand(Fires), CardLocation.SpellZone).Position = (int)CardPosition.FaceDownDefence;
            Move(blaze, CardLocation.SpellZone, 1).Position = (int)CardPosition.FaceDownDefence;
        }
        if (fuel == "backrow")
            duel.AddCard(CardLocation.SpellZone, 0, 1, 0, (int)CardPosition.FaceDownDefence);
        if (granted)
        {
            Link(Move(blaze, CardLocation.SpellZone));
            duel.SolvingChainIndex = 1;
            ai.OnSelectCard(new[] { boss }, 1, 1, HintMsg.Faceup, false);
            Move(blaze, CardLocation.Grave);
            EndChain();
        }
        NextOwnTurn();
        bot.LifePoints = 7000;
        var monster = InHand(material);
        var menu = bot.HasInHand(Imperm) ? SetOffers(InHand(Imperm)) : SetOffers();
        if (reverse && !granted) OfferActivation(menu, blaze, 0);
        OfferActivation(menu, temple, Desc(Temple, 0));
        if (!reverse && !granted) OfferActivation(menu, blaze, 0);
        var action = ai.OnSelectIdleCmd(menu);
        if (granted)
        {
            Check(action.Action == Command.SetSpell && menu.SpellSetableCards[action.Index] == InHand(Imperm),
                "Preserve the limb and Set the offered fuel for the existing grant");
        }
        else
        {
            Check(action.Action == Command.Activate && menu.ActivableCards[action.Index] == blaze,
                "Preserve " + monster.Name + " for Blaze before Temple, fuel=" + fuel + ", reverse=" + reverse);
            if (set) blaze.Position = (int)CardPosition.FaceUpAttack;
            else Move(blaze, CardLocation.SpellZone, 1);
            Link(blaze);
            duel.SolvingChainIndex = 1;
            Check(ai.OnSelectCard(new[] { boss }, 1, 1, HintMsg.Faceup, false).Single() == boss,
                "Give the offered fusion the Blaze ignition");
            Move(blaze, CardLocation.Grave);
            EndChain();
            if (bot.HasInHand(Imperm))
            {
                menu = SetOffers(InHand(Imperm));
                OfferActivation(menu, temple, Desc(Temple, 0));
                Check(ai.OnSelectIdleCmd(menu).Action == Command.SetSpell, "Set fuel after the grant resolves");
            }
        }
        if (bot.HasInHand(Imperm))
            Move(InHand(Imperm), CardLocation.SpellZone).Position = (int)CardPosition.FaceDownDefence;
        Check(GrantedBlaze(boss).Action == Command.Activate && bot.Hand.Contains(monster) && !ai.HaveSelectedCards(),
            "Use the granted ignition without spending the monster on Temple");
    }

    private static void TempleBlazeControl(string scenario)
    {
        var hand = new List<int> { Temple, scenario == "only fuel" ? Ash : Arm };
        if (scenario != "no Blaze") hand.Add(Blaze);
        if (scenario != "only fuel") hand.Add(Fires);
        if (scenario == "reveal") hand.Add(Ankh);
        Start(3, hand.ToArray());
        bot.LifePoints = 7000;
        var temple = InHand(Temple);
        if (scenario != "initial") Move(temple, CardLocation.SpellZone, 5);
        if (scenario != "no boss")
        {
            var boss = Move(bot.ExtraDeck[0], CardLocation.MonsterZone);
            if (scenario == "disabled") Update(boss, true);
        }
        if (bot.HasInHand(Fires)) Move(InHand(Fires), CardLocation.SpellZone).Position = (int)CardPosition.FaceDownDefence;
        var menu = SetOffers();
        if (scenario == "no battle") menu.CanBattlePhase = false;
        if (scenario != "unoffered" && scenario != "no boss" && scenario != "no Blaze")
            OfferActivation(menu, InHand(Blaze), 0);
        OfferActivation(menu, temple, scenario == "initial" ? 0 : Desc(Temple, 0));
        var action = ai.OnSelectIdleCmd(menu);
        Check(action.Action == Command.Activate && menu.ActivableCards[action.Index] == temple && !ai.HaveSelectedCards(),
            "Keep ordinary Temple access when the Blaze finish is not a substitute, " + scenario);
    }

    // Anti-Spell's generic Set handler must not undo the decision made
    // for Ankh, even if an unwanted copy is the only Set on this menu.
    private static void FragranceAnkhFallback(int existing, bool missing, bool backrow)
    {
        Start(3, Ankh, Ankh, Ankh, Arm, Blaze);
        Make(58921041, CardLocation.SpellZone, 0, 1);
        if (backrow) duel.AddCard(CardLocation.SpellZone, 0, 1, 1, (int)CardPosition.FaceDownDefence);
        if (missing) Move(InHand(Arm), CardLocation.Removed);
        for (int i = 0; i < existing; i++)
            Move(InHand(Ankh), CardLocation.SpellZone, i).Position = (int)CardPosition.FaceDownDefence;
        var ankh = InHand(Ankh);
        var blaze = InHand(Blaze);
        bool useful = !missing && (existing == 0 || existing == 1 && backrow);
        string label = "already Set=" + existing + ", missing limb=" + missing + ", opposing Set=" + backrow;
        var only = ai.OnSelectIdleCmd(SetOffers(ankh));
        Check((only.Action == Command.SetSpell) == useful && !ai.HaveSelectedCards(),
            "Use the sole Ankh Set offer only for a live first copy or backup, " + label);
        foreach (bool reverse in new[] { false, true })
        {
            var choices = new[] { ankh, blaze };
            if (reverse) Array.Reverse(choices);
            var choice = ai.OnSelectIdleCmd(SetOffers(choices));
            Check(choice.Action == Command.SetSpell && choices[choice.Index] == (useful ? ankh : blaze),
                "Compare Ankh and Blaze with open slots, " + label + ", reverse=" + reverse);
        }
        Check(ai.OnSelectIdleCmd(SetOffers(blaze)).Action == Command.SetSpell &&
            ai.OnSelectIdleCmd(SetOffers()).Action != Command.SetSpell && !ai.HaveSelectedCards(),
            "Do not retain a previous Ankh Set decision when it leaves the menu, " + label);
    }

    // Both graveyard triggers mill five cards from each deck. Protect the
    // pieces still in ours even when a draw or search covers the mill.
    private static void CalledByMill(int id, bool reverse, string scenario)
    {
        const int called = 24224830, agido = 62320425, kelbek = 25926710, beast = 3717252, scream = 6767771;
        Start(1, Ankh, called, called, Arm, scenario == "hand effect" ? Sengenjin : 23434538);
        string label = id + ", " + scenario + ", reverse=" + reverse;
        if (scenario == "missing piece") Move(InHand(Arm), CardLocation.Grave);
        if (scenario == "established") Move(bot.ExtraDeck[0], CardLocation.MonsterZone);
        if (scenario == "locked")
        {
            Link(Move(InHand(Ankh), CardLocation.SpellZone));
            EndChain();
        }

        var enemy = duel.Fields[1];
        var draw = Make(beast, CardLocation.Grave, 0, 1);
        var mill = Make(id, CardLocation.Grave, 1, 1);
        var search = Make(scream, CardLocation.Grave, 2, 1);
        if (scenario == "both")
        {
            var other = Make(id == agido ? kelbek : agido, CardLocation.Grave, 3, 1);
            Link(other, Desc(other.Id, 1));
            Link(search);
        }
        if (scenario == "hand effect")
        {
            // Same name already in the GY, but the public trigger is the
            // Special Summon from hand, not the graveyard mill.
            var body = Move(InHand(Sengenjin), CardLocation.MonsterZone);
            Link(Make(id, CardLocation.Hand, 0, 1), Desc(id, 0));
            if (id == kelbek) Target(body);
        }
        else
            Link(mill, Desc(id, 1));
        if (scenario == "disabled") Update(mill, true);
        if (scenario == "negated") duel.NegatedChainIndexList.Add(1);
        if (scenario == "removed")
        {
            duel.RemoveCard(CardLocation.Grave, mill, 1, mill.Sequence);
            duel.AddCard(CardLocation.Removed, mill, 1, 0, (int)CardPosition.FaceUpAttack, mill.RawId);
            ai.OnMove(mill, 1, (int)CardLocation.Grave, 1, (int)CardLocation.Removed);
            Make(BlueEyes, CardLocation.Grave, 2, 1);
        }

        ClientCard expected = draw;
        if (scenario == "Ash")
        {
            Link(Move(InHand(23434538), CardLocation.Grave));
            expected = Make(Ash, CardLocation.Grave, enemy.Graveyard.Count, 1);
            Link(expected);
        }
        else if (scenario == "pending")
        {
            var first = Move(InHand(called), CardLocation.SpellZone);
            Link(first);
            Target(mill);
            Link(Make(8267140, CardLocation.SpellZone, 0, 1)); // Cosmic Cyclone
            Target(first);
            expected = null;
        }
        else if (scenario == "reset")
        {
            EndChain();
            Link(search);
            expected = null;
        }
        else
        {
            if (scenario == "search") Link(search);
            else Link(draw, Desc(beast, 1));
            if (scenario == "both" || scenario == "search" || scenario == "draw") expected = mill;
        }

        var reply = InHand(called);
        bool activate = ai.OnSelectChain(new[] { reply }, new[] { 0 }, new[] { false }) == 0;
        Check(activate == (expected != null) && (activate || !ai.HaveSelectedCards()),
            "Called by the Grave activation against a covered mill, " + label);
        if (!activate) return;
        Move(reply, CardLocation.SpellZone);
        var offers = enemy.Graveyard.Where(c => c.IsMonster()).ToArray();
        if (reverse) Array.Reverse(offers);
        Check(ai.OnSelectCard(offers, 1, 1, HintMsg.Remove, false).Single() == expected && !ai.HaveSelectedCards(),
            "Banish the live threat from the offered graveyard monsters, " + label);
    }

    // Gaia destroying Kelbek in hand enables its graveyard mill. With Ankh
    // ready on turn one, let a sole spent starter return to hand instead.
    private static void GaiaAgainstKelbek(int starter, string scenario)
    {
        const int kelbek = 25926710;
        Start(scenario == "battle turn" ? 2 : 1, Gaia, starter, Heart, Arm, Shield);
        var gaia = Move(InHand(Gaia), CardLocation.MonsterZone);
        var body = InHand(starter);
        if (scenario != "unspent")
        {
            Move(body, CardLocation.SpellZone);
            Link(body, Desc(starter, 1));
            bot.LifePoints -= 2000;
            duel.SolvingChainIndex = 1;
            Move(body, CardLocation.MonsterZone, 1);
            EndChain();
        }
        else
            Move(body, CardLocation.MonsterZone, 1);
        var heart = InHand(Heart);
        Link(heart, Desc(Heart, 0));
        Move(heart, CardLocation.Grave);
        duel.SolvingChainIndex = 1;
        if (scenario == "no Ankh") duel.NegatedChainIndexList.Add(1);
        else TakeFromDeck(FromDeck(Ankh), CardLocation.Hand);
        EndChain();
        if (scenario == "missing piece") Move(InHand(Arm), CardLocation.Grave);
        if (scenario == "spare") Move(InHand(Shield), CardLocation.SpellZone);
        var target = scenario == "boss" ? Move(bot.ExtraDeck[0], CardLocation.MonsterZone, 2) : body;

        // OnChaining snapshots only what was public when the link started.
        // Later changes to the hand card must not reveal or erase its name.
        duel.AddCard(CardLocation.Hand, 0, 1, 0, (int)CardPosition.FaceDownDefence);
        var source = duel.Fields[1].Hand.Last();
        if (scenario != "unknown") source.SetId(kelbek);
        Link(source, scenario == "no description" ? -1 : Desc(kelbek, 0));
        if (scenario != "no target") Target(target);
        if (scenario == "masked later") source.SetId(0);
        if (scenario == "unknown") source.SetId(kelbek);
        if (scenario == "other threat")
            Link(Make(23434538, CardLocation.Grave, 0, 1));
        bool hold = scenario == "spent" || scenario == "masked later";
        string label = starter + ", " + scenario;
        Check(Offer(gaia, 2) == !hold, "Gaia checks the public Kelbek link, target and available cost, " + label);
        if (hold)
        {
            Check(!ai.HaveSelectedCards(), "Declining Gaia queues no cost, " + label);
            duel.SolvingChainIndex = 1;
            Move(body, CardLocation.Hand);
            EndChain();
            Check(Picks(InHand(Ankh), InHand(Ankh)), "Use the offered Ankh after the spent body returns, " + label);
        }
        else if (scenario == "boss")
        {
            Link(gaia, Desc(Gaia, 2));
            Check(ai.OnSelectCard(new[] { target, body }, 1, 1, HintMsg.ToGrave, false).Single() == body
                && !ai.HaveSelectedCards(), "Protect the targeted Incarnate and pay with Sengenjin");
        }
    }

    private static ClientCard ResolveBattleAnkh()
    {
        int slot = Array.IndexOf(bot.SpellZone, null);
        var ankh = Move(InHand(Ankh), CardLocation.SpellZone, slot);
        Link(ankh);
        duel.SolvingChainIndex = 1;
        var boss = Move(bot.ExtraDeck[0], CardLocation.MonsterZone, bot.GetMonsterCount());
        duel.RemoveCard(CardLocation.SpellZone, ankh, 0, slot);
        remaining.Add(ankh.Data);
        bot.SetInitialDeck(remaining);
        duel.AddCard(CardLocation.Deck, 0, 0, 0, (int)CardPosition.FaceDownDefence);
        EndChain();
        return boss;
    }

    // Cross negates during resolution without adding a link. Ankh prevents
    // more summons, but a starter can still place itself from the hand.
    private static void CrossPlacement(string scenario, bool reverse = false)
    {
        const int crossId = 6798031, duoDrive = 7511613, detonator = 34909328;
        Start(scenario == "first turn" ? 1 : 2, Ankh, Shield, Sengenjin, Golem, Heart);
        if (scenario != "absent")
        {
            var cross = Make(crossId, CardLocation.SpellZone, 5, 1);
            if (scenario == "disabled Cross") Update(cross, true);
            if (scenario == "Set Cross") cross.Position = (int)CardPosition.FaceDownDefence;
        }
        var xyz = Make(scenario == "other Xyz" ? 84013237 : scenario == "Detonator" ? detonator : duoDrive,
            CardLocation.MonsterZone, 0, 1);
        if (scenario != "no material") xyz.RawOverlays.Add(8633261);
        if (scenario == "Set Xyz") xyz.Position = (int)CardPosition.FaceDownDefence;
        if (scenario == "disabled Xyz") Update(xyz, true);
        var shield = InHand(Shield);
        var seng = InHand(Sengenjin);
        var golem = InHand(Golem);
        if (scenario == "spent Cross" || scenario == "negation only")
        {
            var heart = InHand(Heart);
            Link(heart, Desc(Heart, 0));
            Move(heart, CardLocation.Grave);
            duel.SolvingChainIndex = 1;
            if (scenario == "spent Cross")
            {
                xyz.RawOverlays.Add(35844557);
                xyz.RawOverlays.RemoveAt(0);
                var detached = Make(8633261, CardLocation.Grave, 0, 1);
                ai.OnMove(detached, 1, (int)CardLocation.Overlay, 1, (int)CardLocation.Grave);
            }
            duel.NegatedChainIndexList.Add(1);
            EndChain();
        }
        if (scenario == "Maxx C")
        {
            Link(Make(23434538, CardLocation.Grave, 0, 1));
            EndChain();
            var ankh = InHand(Ankh);
            Check(Picks(ankh, seng, shield, ankh), "Preserve the direct Ankh line under Maxx C");
        }
        var boss = ResolveBattleAnkh();
        if (scenario == "defense") boss.Position = (int)CardPosition.FaceUpDefence;
        if (scenario == "disabled boss") Update(boss, true);
        if (scenario == "attacked") boss.Attacked = true;
        if (scenario == "Main2")
        {
            duel.Phase = DuelPhase.Main2;
            ai.OnNewPhase();
        }

        var menu = duel.MainPhase = new MainPhase
        {
            CanEndPhase = true,
            CanBattlePhase = duel.Turn > 1 && duel.Phase == DuelPhase.Main1 && scenario != "no battle"
        };
        var offers = new[] { shield, seng, golem };
        if (scenario == "Sengenjin") offers = new[] { seng };
        if (scenario == "Golem") offers = new[] { golem };
        if (scenario == "no offer") offers = new ClientCard[0];
        if (reverse) Array.Reverse(offers);
        foreach (var card in offers) OfferActivation(menu, card, Desc(card.Id, 0));
        var action = ai.OnSelectIdleCmd(menu);
        bool tryOnce = scenario == "Maxx C" || scenario == "Detonator" || scenario == "negation only"
            || scenario == "Sengenjin" || scenario == "Golem" || scenario == "disabled Xyz";
        string label = scenario + ", reverse=" + reverse;
        var expected = scenario == "Sengenjin" ? seng : scenario == "Golem" ? golem : shield;
        Check((tryOnce ? action.Action == Command.Activate && offers[action.Index] == expected
            : action.Action != Command.Activate) && !ai.HaveSelectedCards(),
            "One hand placement only against live Cross before Incarnate attacks, " + label);
        if (scenario != "Maxx C") return;
        Link(shield, Desc(Shield, 0));
        duel.SolvingChainIndex = 1;
        if (reverse) duel.NegatedChainIndexList.Add(1);
        else Move(shield, CardLocation.SpellZone);
        EndChain();
        Check(Menu(seng, golem).Action == Command.ToBattlePhase && !ai.HaveSelectedCards(),
            "Move to battle after one placement attempt, negated=" + reverse);
        NextOwnTurn();
        TakeFromDeck(FromDeck(Ankh), CardLocation.Hand);
        ResolveBattleAnkh();
        Check(Picks(seng, seng), "A fresh turn permits a new placement against Cross, negated=" + reverse);
    }

    // Mirror GameBehavior's two distinct summon callbacks. Normal Summon
    // success updates LastSummonedCards without a separate AI callback.
    private static void ObserveSummon(ClientCard card, bool special)
    {
        duel.LastSummonedCards.Clear();
        duel.SummoningCards.Add(card);
        duel.LastSummonPlayer = card.Controller;
        if (special) ai.OnSpSummoning();
        else ai.OnSummoning();
        card.IsSpecialSummoned = special;
        duel.LastSummonedCards.Add(card);
        if (special) ai.OnSpSummoned();
        duel.SummoningCards.Clear();
    }

    private static void SummonPlaced(ClientCard card, int slot)
    {
        if (card.Location == CardLocation.Hand) Move(card, CardLocation.SpellZone);
        Link(card, Desc(card.Id, 1));
        if (!bot.HasInHand(Ankh)) bot.LifePoints -= 2000;
        duel.SolvingChainIndex = 1;
        Move(card, CardLocation.MonsterZone, slot);
        if (card.Id == Shield)
        {
            card.Position = (int)CardPosition.FaceUpDefence;
            TakeFromDeck(FromDeck(Ankh), CardLocation.Hand);
        }
        ObserveSummon(card, true);
        EndChain();
    }

    private static void FourthSummon(string scenario, bool reverse = false)
    {
        Start(scenario == "first turn" ? 1 : 2, Gaia, Shield, Golem, Sengenjin, Ash);
        if (scenario == "Macro" || scenario == "disabled Macro" || scenario == "new turn")
            Update(Make(30241314, CardLocation.SpellZone, 0, 1), scenario == "disabled Macro");
        else if (scenario != "protected")
        {
            Link(Make(91800273, CardLocation.Grave, 0, 1)); // Dimension Shifter
            EndChain();
        }
        var shield = Move(InHand(Shield), CardLocation.SpellZone);
        if (scenario != "two summons")
        {
            var gaia = Move(InHand(Gaia), CardLocation.MonsterZone);
            ObserveSummon(gaia, false);
            if (scenario == "removed Gaia" || scenario == "lethal")
                Move(gaia, CardLocation.Removed);
        }
        Check(Picks(shield, shield), "Do not give up paid access to Ankh, " + scenario);
        SummonPlaced(shield, 1);
        SummonPlaced(InHand(scenario == "Golem" ? Sengenjin : Golem), 2);
        if (scenario == "new turn") NextOwnTurn();
        var extra = InHand(scenario == "Golem" ? Golem : Sengenjin);
        if (scenario == "placed") Move(extra, CardLocation.SpellZone);
        var ankh = InHand(Ankh);
        // After Gaia is removed, Golem and Incarnate offer exactly 8000.
        // At 8001 opposing LP, Sengenjin is the only way to close this turn.
        if (scenario == "lethal") duel.Fields[1].LifePoints = 8001;
        var offers = scenario == "only starter" ? new[] { extra } : new[] { extra, ankh };
        if (reverse) Array.Reverse(offers);
        bool stop = scenario == "removed Gaia" || scenario == "Shifter" || scenario == "placed"
            || scenario == "Macro" || scenario == "first turn";
        Check(Picks(stop ? ankh : extra, offers) && !ai.HaveSelectedCards(),
            "Count the prospective fifth summon before adding Sengenjin, " + scenario + ", reverse=" + reverse);
    }

    private static void FourthSummonDamage(int life, bool extend, string board, bool reverse)
    {
        Start(2, Shield, Golem, Gaia, Sengenjin, Ash);
        Link(Make(91800273, CardLocation.Grave, 0, 1));
        EndChain();
        var shield = Move(InHand(Shield), CardLocation.SpellZone);
        var gaia = Move(InHand(Gaia), CardLocation.MonsterZone, 4);
        ObserveSummon(gaia, false);
        Move(gaia, CardLocation.Removed);
        SummonPlaced(shield, 0);
        var golem = InHand(Golem);
        SummonPlaced(golem, 1);
        var seng = InHand(Sengenjin);
        var ankh = InHand(Ankh);
        ClientCard defender = null;
        if (board == "unknown")
            duel.AddCard(CardLocation.MonsterZone, 0, 1, 0, (int)CardPosition.FaceDownDefence);
        else if (board != "open")
        {
            defender = Make(board == "Kuriboh" ? 40640057 : BlueEyes, CardLocation.MonsterZone, 0, 1);
            defender.Position = (int)CardPosition.FaceUpDefence;
        }
        duel.Fields[1].LifePoints = life;
        var offers = new[] { ankh, seng };
        if (reverse) Array.Reverse(offers);
        string label = board + ", opposing LP=" + life + ", reverse=" + reverse;
        Check(bot.LifePoints == 6000 && Picks(extend ? seng : ankh, offers),
            "Count the least expensive winning attack against a defender, " + label);
        if (!extend || board != "Kuriboh") return;

        Link(seng, Desc(Sengenjin, 0));
        duel.SolvingChainIndex = 1;
        Move(seng, CardLocation.SpellZone);
        EndChain();
        Check(Picks(seng, ankh, seng), "Keep the finishing line after placing Sengenjin, " + label);
        SummonPlaced(seng, 2);
        Check(Picks(ankh, ankh), "Fusion remains offered after the fourth summon, " + label);
        var boss = ResolveBattleAnkh();
        duel.Phase = DuelPhase.BattleStep;
        ai.OnNewPhase();
        var attackers = new List<ClientCard> { boss, golem, seng };
        if (reverse) attackers.Reverse();
        int direct = 0;
        while (attackers.Count > 0)
        {
            var battle = duel.BattlePhase = new BattlePhase { CanMainPhaseTwo = true, CanEndPhase = true };
            foreach (var card in attackers)
            {
                card.CanDirectAttack = defender == null;
                card.ActionIndex[(int)BattlePhaseAction.BattleAction.Attack] = battle.AttackableCards.Count;
                battle.AttackableCards.Add(card);
            }
            var command = ai.OnSelectBattleCmd(battle);
            Check(command.Action == BattlePhaseAction.BattleAction.Attack && command.Index >= 0
                && command.Index < attackers.Count, "Use a remaining legal attack, " + label);
            var attacker = attackers[command.Index];
            if (defender != null)
            {
                Check(attacker == golem && ai.OnSelectCard(new[] { defender }, 1, 1, HintMsg.AttackTarget, true)
                    .Single() == defender, "Clear Kuriboh with Golem before the direct attacks, " + label);
                duel.RemoveCard(CardLocation.MonsterZone, defender, 1, 0);
                duel.AddCard(CardLocation.Removed, defender, 1, 0, (int)CardPosition.FaceUpAttack, defender.RawId);
                ai.OnMove(defender, 1, (int)CardLocation.MonsterZone, 1, (int)CardLocation.Removed);
                defender = null;
            }
            else
            {
                if (attacker == boss)
                {
                    duel.Phase = DuelPhase.DamageCal;
                    bot.BattlingMonster = boss;
                    Check(Offer(boss, 0), "Accept the direct battle LP boost, " + label);
                    Link(boss, Desc(Incarnate, 0));
                    EndChain();
                    bot.BattlingMonster = null;
                    duel.Phase = DuelPhase.BattleStep;
                }
                int damage = attacker.Attack + (attacker == boss ? bot.LifePoints : 0);
                direct += damage;
                duel.Fields[1].LifePoints -= damage;
            }
            attacker.Attacked = true;
            attackers.Remove(attacker);
        }
        Check(direct == 8750 && duel.Fields[1].LifePoints <= 0,
            "Sengenjin and Incarnate preserve the full 8750 direct damage, " + label);
    }

    private static void ObservedAttack(ClientCard card, int value)
    {
        using (var stream = new MemoryStream())
        using (var writer = new BinaryWriter(stream))
        using (var reader = new BinaryReader(stream))
        {
            writer.Write((int)Query.Attack);
            writer.Write(value);
            stream.Position = 0;
            card.Update(reader, duel);
        }
    }

    // Cross applies on resolution. A failed or unanswered placement by
    // itself is not evidence that the once-per-turn negation was spent.
    private static void CrossBattle(string scenario)
    {
        const int crossId = 6798031, duoDrive = 7511613, detonator = 34909328;
        Start(2, Ankh, Shield);
        var cross = Make(crossId, CardLocation.SpellZone, 5, 1);
        var target = Make(scenario == "other Xyz" ? 84013237 : detonator, CardLocation.MonsterZone, 0, 1);
        if (scenario != "no material") target.RawOverlays.Add(8633261);
        if (scenario == "disabled Cross") Update(cross, true);
        if (scenario == "disabled Xyz") Update(target, true);
        if (scenario == "removed")
        {
            duel.RemoveCard(CardLocation.SpellZone, cross, 1, 5);
            duel.AddCard(CardLocation.Grave, cross, 1, 0, (int)CardPosition.FaceUpAttack, cross.RawId);
            ai.OnMove(cross, 1, (int)CardLocation.SpellZone, 1, (int)CardLocation.Grave);
        }
        var boss = ResolveBattleAnkh();
        if (scenario == "spent" || scenario == "new turn" || scenario == "negation only" || scenario == "unanswered")
        {
            var shield = InHand(Shield);
            Link(shield, Desc(Shield, 0));
            duel.SolvingChainIndex = 1;
            if (scenario == "spent" || scenario == "new turn")
            {
                target.RawOverlays.Add(35844557);
                target.RawOverlays.RemoveAt(0);
                var detached = Make(8633261, CardLocation.Grave, 0, 1);
                ai.OnMove(detached, 1, (int)CardLocation.Overlay, 1, (int)CardLocation.Grave);
            }
            if (scenario == "unanswered") Move(shield, CardLocation.SpellZone);
            else duel.NegatedChainIndexList.Add(1);
            EndChain();
            if (scenario == "new turn") NextOwnTurn();
        }
        if (scenario == "Duo Drive")
        {
            var duo = Make(duoDrive, CardLocation.MonsterZone, 1, 1);
            target.RawOverlays.Clear();
            duo.RawOverlays.Add(8633261);
            ObservedAttack(duo, 2600);
            ObservedAttack(target, 3100);
        }
        if (scenario == "natural") ObservedAttack(boss, 3001);
        if (scenario == "resolved")
        {
            bot.LifePoints = 6000;
            Link(boss, Desc(Incarnate, 0));
            ObservedAttack(boss, 6000);
            EndChain();
        }
        if (scenario == "false lethal") duel.Fields[1].LifePoints = 4000;
        if (scenario == "direct")
        {
            duel.RemoveCard(CardLocation.MonsterZone, target, 1, 0);
            boss.CanDirectAttack = true;
        }
        duel.Phase = DuelPhase.BattleStep;
        ai.OnNewPhase();
        var battle = duel.BattlePhase = new BattlePhase { CanMainPhaseTwo = true, CanEndPhase = true };
        battle.AttackableCards.Add(boss);
        if (scenario == "spare")
        {
            var spare = Move(bot.ExtraDeck[0], CardLocation.MonsterZone, 1);
            ObservedAttack(spare, 4000);
            spare.ActionIndex[(int)BattlePhaseAction.BattleAction.Attack] = 1;
            battle.AttackableCards.Add(spare);
        }
        var command = ai.OnSelectBattleCmd(battle);
        if (scenario == "direct")
        {
            Check(command.Action == BattlePhaseAction.BattleAction.Attack && command.Index == 0,
                "A lone Cross cannot prevent a direct attack");
            return;
        }
        bool attack = scenario == "spent" || scenario == "disabled Cross" || scenario == "other Xyz"
            || scenario == "no material" || scenario == "removed" || scenario == "natural"
            || scenario == "resolved" || scenario == "spare";
        Check((command.Action == BattlePhaseAction.BattleAction.Attack) == attack,
            "Do not depend on Incarnate's LP gain while Cross can negate it, " + scenario);
        if (attack)
        {
            Check(command.Index == (scenario == "spare" ? 1 : 0)
                && ai.OnSelectCard(new[] { target }, 1, 1, HintMsg.AttackTarget, true).Single() == target,
                "Attack with the enabled body and select its actual target, " + scenario);
        }
        else
            Check(boss.Attack == 0 && !ai.HaveSelectedCards(), "No invented ATK or stale target, " + scenario);
    }

    private static void HeraldStopsHandEffect(ClientCard card)
    {
        const int herald = 17266660;
        Link(card, Desc(card.Id, 0));
        if (card.Id == Heart) Move(card, CardLocation.Grave);
        Make(39552864, CardLocation.Grave, duel.Fields[1].Graveyard.Count, 1); // Fairy cost
        Link(Make(herald, CardLocation.Grave, duel.Fields[1].Graveyard.Count, 1), Desc(herald, 0));
        duel.SolvingChainIndex = 2;
        duel.NegatedChainIndexList.Add(1);
        if (card.Location == CardLocation.Hand) Move(card, CardLocation.Grave);
        ai.OnChainSolved(2);
        EndChain();
    }

    // Shield's hand placement and its summon from the S/T Zone have
    // separate limits. When only placement was stopped, Temple can still
    // put the last copy directly in the S/T Zone for its paid summon.
    private static void RecoverShieldPlacement(string scenario, bool reverse = false)
    {
        const int maiden = 37552929;
        var hand = new List<int> { Heart, Shield, Gaia, Sengenjin, Fires };
        var grave = new List<int> { Shield, Temple, Temple };
        if (scenario != "no spare" && scenario != "placed without spare") hand.Add(maiden);
        if (scenario == "placed without spare") hand.Add(Temple);
        if (scenario == "spent Temple")
        {
            grave.Remove(Temple);
            hand.Add(Temple);
        }
        if (scenario == "held Temple" || scenario == "faceup Temple") hand.Add(Temple);
        if (scenario == "no Temple") grave.Add(Temple);
        if (scenario == "no Shield") grave.Add(Shield);
        if (scenario == "no Golem") grave.AddRange(new[] { Golem, Golem, Golem });
        if (scenario == "spent Golem") hand.Add(Golem);
        StartWithGrave(2, grave.ToArray(), hand.ToArray());
        var seng = InHand(Sengenjin);
        HeraldStopsHandEffect(InHand(Heart));
        Make(BlueEyes, CardLocation.MonsterZone, 0, 1); // Public Level 8 enables Gaia's Normal Summon.
        ObserveSummon(Move(InHand(Gaia), CardLocation.MonsterZone), false);
        if (scenario == "spent Golem") HeraldStopsHandEffect(InHand(Golem));
        HeraldStopsHandEffect(InHand(Shield));
        if (scenario == "new turn")
        {
            NextOwnTurn();
            var heart = FromDeck(Heart);
            TakeFromDeck(heart, CardLocation.Hand);
            Link(heart, Desc(Heart, 0));
            Move(heart, CardLocation.Grave);
            AshFirstLink();
        }
        bot.LifePoints = scenario == "low LP" ? 7000 : scenario == "new turn" ? 5001 : 7001;
        if (scenario == "held Temple" || scenario == "faceup Temple")
        {
            var held = InHand(Temple);
            if (scenario == "faceup Temple") Move(held, CardLocation.SpellZone, 5);
            Check(Picks(held, seng, held), "Prefer direct Temple access to the three-payment route, " + scenario);
            return;
        }
        if (scenario == "spent Temple")
        {
            var field = Move(InHand(Temple), CardLocation.SpellZone, 5);
            Link(field, Desc(Temple, 0));
            Link(Make(5318639, CardLocation.SpellZone, 0, 1));
            Target(field);
            duel.SolvingChainIndex = 2;
            Move(field, CardLocation.Grave);
            ai.OnChainSolved(2);
            EndChain();
        }
        if (scenario == "three MZ") TakeFromDeck(FromDeck(Ash), CardLocation.MonsterZone, 1);
        int occupied = scenario == "one S/T" ? 4 : scenario == "two S/T" ? 3 : 0;
        for (int i = 0; i < occupied; ++i)
        {
            var set = FromDeck(i < 2 ? Imperm : 24224830);
            TakeFromDeck(set, CardLocation.SpellZone, i);
            set.Position = (int)CardPosition.FaceDownDefence;
        }
        bool live = scenario == "live" || scenario == "two S/T" || scenario == "new turn";
        string label = scenario + ", reverse=" + reverse;
        bool alreadyPlaced = scenario == "placed without spare";
        if (!alreadyPlaced) Check(Picks(seng, seng) == live, "Plan Sengenjin after Heart and Shield hand effects failed, " + label);
        // Also check a Sengenjin already placed independently of that menu.
        if (live)
        {
            Link(seng, Desc(Sengenjin, 0));
            duel.SolvingChainIndex = 1;
        }
        Move(seng, CardLocation.SpellZone, occupied);
        if (live) EndChain();
        Check(Picks(seng, seng) == (live || alreadyPlaced) && !ai.HaveSelectedCards(),
            "Recheck the payment with Sengenjin occupying its temporary S/T slot, " + label);
        if (!live && !alreadyPlaced) return;

        Link(seng, Desc(Sengenjin, 1));
        bot.LifePoints -= 2000;
        duel.SolvingChainIndex = 1;
        Move(seng, CardLocation.MonsterZone, 1);
        var golem = FromDeck(Golem);
        var shield = FromDeck(Shield);
        var choices = new[] { shield, FromDeck(Heart), golem };
        if (reverse) Array.Reverse(choices);
        var route = scenario == "new turn" || alreadyPlaced ? shield : golem;
        Check(ai.OnSelectYesNo(Desc(Sengenjin, 3))
            && ai.OnSelectCard(choices, 1, 1, HintMsg.AddToHand, false).Single() == route,
            "Search Golem when the last Shield cannot place itself, " + label);
        TakeFromDeck(route, CardLocation.Hand);
        EndChain();
        if (scenario == "new turn")
        {
            Check(Picks(shield, shield), "After turn reset the new Shield can place itself again");
            return;
        }
        if (alreadyPlaced)
        {
            var held = InHand(Temple);
            Check(Picks(held, held), "A held Temple can use the searched Shield as its own hand material");
            Link(Move(held, CardLocation.SpellZone, 5));
            EndChain();
            Check(Picks(held, held), "Use Temple to place the searched Shield without a hand placement");
            return;
        }
        Check(Picks(golem, golem), "Use the searched Golem placement, " + label);
        Link(golem, Desc(Golem, 0));
        duel.SolvingChainIndex = 1;
        Move(golem, CardLocation.SpellZone, occupied);
        EndChain();
        Check(Picks(golem, golem), "Commit the second payment for Golem, " + label);
        Link(golem, Desc(Golem, 1));
        bot.LifePoints -= 2000;
        duel.SolvingChainIndex = 1;
        Move(golem, CardLocation.MonsterZone, 2);
        Check(ai.OnSelectYesNo(Desc(Golem, 3)), "Accept Golem's last Temple at 3001 LP, " + label);
        var temple = FromDeck(Temple);
        TakeFromDeck(temple, CardLocation.Hand);
        EndChain();
        Check(Picks(temple, temple), "Activate the final Temple, " + label);
        Link(Move(temple, CardLocation.SpellZone, 5));
        EndChain();
        Check(Picks(temple, temple), "Place through Temple despite the spent Shield hand effect, " + label);
        Link(temple, Desc(Temple, 0));
        duel.SolvingChainIndex = 1;
        var spare = InHand(maiden);
        Check(ai.OnSelectCard(new[] { spare }, 1, 1, HintMsg.ToField, false).Single() == spare,
            "Use the remaining Maiden for Temple, " + label);
        Move(spare, CardLocation.SpellZone, occupied);
        var bodies = new[] { FromDeck(Golem), FromDeck(Sengenjin), shield };
        if (reverse) Array.Reverse(bodies);
        Check(ai.OnSelectCard(bodies, 1, 1, HintMsg.ToField, false).Single() == shield,
            "Place the last Shield directly from the deck, " + label);
        TakeFromDeck(shield, CardLocation.SpellZone, occupied + 1);
        EndChain();
        Check(Picks(shield, shield), "Shield's separate summon effect is live, " + label);
        Link(shield, Desc(Shield, 1));
        bot.LifePoints -= 2000;
        duel.SolvingChainIndex = 1;
        Move(shield, CardLocation.MonsterZone, 3);
        Check(ai.OnSelectYesNo(Desc(Shield, 3)), "Accept the Ankh search at 1001 LP, " + label);
        TakeFromDeck(FromDeck(Ankh), CardLocation.Hand);
        EndChain();
        Check(bot.LifePoints == 1001 && Picks(InHand(Ankh), InHand(Ankh)) && !ai.HaveSelectedCards(),
            "Use Ankh in the last monster zone with 1001 LP, " + label);
    }

    private static ClientCard DefendingShangri(string scenario)
    {
        var xyz = Make(73542331, CardLocation.MonsterZone, 0, 1);
        xyz.Position = (int)CardPosition.FaceUpDefence;
        if (scenario != "no material") xyz.RawOverlays.Add(32909498);
        if (scenario == "disabled") Update(xyz, true);
        return xyz;
    }

    // At 3000 opposing LP only Incarnate clears 3000 DEF. The extra
    // Sengenjin supplies lethal direct damage only if that attack clears.
    private static void ShangriExtension(string scenario)
    {
        Start(2, Shield, Golem, Gaia, Sengenjin, Ash);
        Link(Make(91800273, CardLocation.Grave, 0, 1));
        EndChain();
        var shield = Move(InHand(Shield), CardLocation.SpellZone);
        var gaia = Move(InHand(Gaia), CardLocation.MonsterZone, 4);
        ObserveSummon(gaia, false);
        Move(gaia, CardLocation.Removed);
        SummonPlaced(shield, 0);
        SummonPlaced(InHand(Golem), 1);
        DefendingShangri(scenario);
        duel.Fields[1].LifePoints = 3000;
        var seng = InHand(Sengenjin);
        var ankh = InHand(Ankh);
        Check(Picks(scenario == "live" ? ankh : seng, seng, ankh),
            "Count a sole defending Shangri-Ira as removable only without live replacement, " + scenario);
    }

    private static void ShangriBattle(string scenario, bool reverse)
    {
        Start(2, Shield, Heart, Blaze);
        var boss = Move(bot.ExtraDeck[0], CardLocation.MonsterZone);
        bot.LifePoints = 6000;
        Move(InHand(Shield), CardLocation.MonsterZone, 1).Position = (int)CardPosition.FaceUpDefence;
        Move(InHand(Heart), CardLocation.MonsterZone, 2).Position = (int)CardPosition.FaceUpDefence;
        Make(71832012, CardLocation.SpellZone, 5, 1);
        var xyz = DefendingShangri(scenario);
        // Wraitsoth with EARTH, LIGHT, DARK, FIRE and WIND visible.
        using (var stream = new MemoryStream())
        using (var writer = new BinaryWriter(stream))
        using (var reader = new BinaryReader(stream))
        {
            writer.Write((int)Query.Defence);
            writer.Write(3500);
            stream.Position = 0;
            xyz.Update(reader, duel);
        }
        var unicorn = Make(68304193, CardLocation.MonsterZone, 1, 1);
        ObservedAttack(unicorn, 3000);
        var offers = new List<ClientCard> { xyz, unicorn };
        var expected = unicorn;
        if (scenario == "other lethal" || scenario == "replay")
        {
            var fenrir = Make(32909498, CardLocation.MonsterZone, 2, 1);
            ObservedAttack(fenrir, 2900);
            offers.Add(fenrir);
            if (scenario == "other lethal") duel.Fields[1].LifePoints = 3100;
            else offers.Remove(unicorn);
            expected = fenrir;
        }
        if (scenario == "only defender" || scenario == "disabled" || scenario == "no material")
        {
            if (scenario == "only defender") offers.Remove(unicorn);
            expected = xyz;
        }
        if (scenario == "piercing")
        {
            var spell = Move(InHand(Blaze), CardLocation.SpellZone);
            Link(spell);
            duel.SolvingChainIndex = 1;
            Check(ai.OnSelectCard(new[] { boss }, 1, 1, HintMsg.Faceup, false).Single() == boss,
                "Grant piercing to the attacking Incarnate");
            Move(spell, CardLocation.Grave);
            EndChain();
            duel.Fields[1].LifePoints = 2500;
            expected = xyz;
        }
        if (scenario == "disabled boss") Update(boss, true);
        if (scenario == "too weak") bot.LifePoints = 2900;
        if (reverse) offers.Reverse();
        duel.Phase = DuelPhase.BattleStep;
        ai.OnNewPhase();
        var battle = duel.BattlePhase = new BattlePhase { CanMainPhaseTwo = true, CanEndPhase = true };
        battle.AttackableCards.Add(boss);
        var command = ai.OnSelectBattleCmd(battle);
        string label = scenario + ", reverse=" + reverse;
        if (scenario == "disabled boss" || scenario == "too weak")
        {
            Check(command.Action != BattlePhaseAction.BattleAction.Attack && !ai.HaveSelectedCards(),
                "Do not force a losing attack on Unicorn, " + label);
            return;
        }
        Check(command.Action == BattlePhaseAction.BattleAction.Attack && command.Index == 0,
            "Use the offered Incarnate against Kashtira, " + label);
        Check(ai.OnSelectCard(offers, 1, 1, HintMsg.AttackTarget, true).Single() == expected && !ai.HaveSelectedCards(),
            "Prefer real battle damage to attacking a protected defender, " + label);
        if (scenario != "live") return;
        duel.Phase = DuelPhase.DamageCal;
        bot.BattlingMonster = boss;
        duel.Fields[1].BattlingMonster = unicorn;
        Check(Offer(boss, 0) && bot.LifePoints - unicorn.Attack == 3000,
            "Incarnate can gain 6000 ATK for 3000 battle damage through Unicorn");
    }

    // On turn one Gaia can consume the last hand material after Sengenjin
    // is placed. Search a Shield for next turn before paying Gaia's cost.
    private static void ShieldForNextTurn(string scenario, bool reverse = false)
    {
        var hand = new List<int> { Heart, Shield, Sengenjin, Fires, scenario == "no Gaia" ? Imperm : Gaia };
        if (scenario == "spare") hand.Add(37552929);
        var grave = new List<int>();
        if (scenario == "lost limb") grave.Add(Arm);
        if (scenario == "no Shield") grave.AddRange(new[] { Shield, Shield });
        StartWithGrave(scenario == "battle turn" ? 2 : 1, grave.ToArray(), hand.ToArray());
        HeraldStopsHandEffect(InHand(Heart));
        HeraldStopsHandEffect(InHand(Shield));
        var seng = InHand(Sengenjin);
        if (scenario == "live")
            Check(Picks(seng, seng), "A live route exists while Gaia is still possible Temple material");
        Link(seng, Desc(Sengenjin, 0));
        duel.SolvingChainIndex = 1;
        Move(seng, CardLocation.SpellZone);
        EndChain();
        ClientCard gaia = null;
        if (scenario != "no Gaia")
        {
            gaia = InHand(Gaia);
            if (scenario == "live")
            {
                var menu = duel.MainPhase = new MainPhase { CanEndPhase = true };
                menu.SummonableCards.Add(gaia);
                OfferActivation(menu, seng, Desc(Sengenjin, 1));
                Check(ai.OnSelectIdleCmd(menu).Action == Command.Summon,
                    "Normal Summon Gaia using the high-level monster card in the S/T Zone");
            }
            ObserveSummon(Move(gaia, CardLocation.MonsterZone), false);
            if (scenario == "disabled") Update(gaia, true);
        }
        if (scenario == "Macro") Make(30241314, CardLocation.SpellZone, 0, 1);
        if (scenario == "Droll")
        {
            Link(Make(94145021, CardLocation.Grave, duel.Fields[1].Graveyard.Count, 1));
            EndChain();
        }
        int life = scenario == "live" ? 8000 : scenario == "low LP" ? 5000 : scenario == "spare" ? 7001 : 5001;
        bot.LifePoints = life;
        bool live = scenario == "live" || scenario == "spare" || scenario == "threshold";
        string label = scenario + ", reverse=" + reverse;
        Check(Picks(seng, seng) == live && !ai.HaveSelectedCards(),
            "Fund a delayed Shield only behind live Gaia with enough LP, " + label);
        if (!live) return;
        Link(seng, Desc(Sengenjin, 1));
        bot.LifePoints -= 2000;
        duel.SolvingChainIndex = 1;
        Move(seng, CardLocation.MonsterZone, 1);
        var shield = FromDeck(Shield);
        var golem = FromDeck(Golem);
        var choices = new[] { golem, FromDeck(Heart), shield };
        if (reverse) Array.Reverse(choices);
        var desired = scenario == "spare" ? golem : shield;
        Check(ai.OnSelectYesNo(Desc(Sengenjin, 3))
            && ai.OnSelectCard(choices, 1, 1, HintMsg.AddToHand, false).Single() == desired,
            "Use Golem with spare material, otherwise keep Shield for turn three, " + label);
        TakeFromDeck(desired, CardLocation.Hand);
        EndChain();
        if (scenario == "spare")
        {
            Check(Picks(golem, golem), "Keep immediate access to the Golem and Temple route");
            return;
        }

        duel.Turn = 2;
        duel.Player = 1;
        ai.OnNewTurn();
        ai.OnNewPhase();
        Link(Make(23434538, CardLocation.Grave, duel.Fields[1].Graveyard.Count, 1));
        Check(Offer(gaia, 2), "Gaia can still answer the next public monster effect");
        Link(gaia, Desc(Gaia, 2));
        Check(ai.OnSelectCard(new[] { seng }, 1, 1, HintMsg.ToGrave, false).Single() == seng,
            "Send the spent Sengenjin and keep Shield in hand");
        Move(seng, CardLocation.Grave);
        duel.SolvingChainIndex = 2;
        duel.NegatedChainIndexList.Add(1);
        ai.OnChainSolved(2);
        EndChain();
        duel.Turn = 3;
        duel.Player = 0;
        ai.OnNewTurn();
        ai.OnNewPhase();
        Check(Picks(shield, shield), "The saved Shield has a fresh hand placement on turn three");
        Link(shield, Desc(Shield, 0));
        duel.SolvingChainIndex = 1;
        Move(shield, CardLocation.SpellZone);
        EndChain();
        Check(Picks(shield, shield), "Pay for Shield with at least 3001 LP remaining");
        SummonPlaced(shield, 1);
        Check(bot.LifePoints == life - 4000 && Picks(InHand(Ankh), InHand(Ankh)) && !ai.HaveSelectedCards(),
            "Gaia's defense leaves the saved Shield route to Ankh open");
    }

    private static void FiresInStandby(string scenario)
    {
        Start(1, Fires, Ash);
        var boss = Move(bot.ExtraDeck[0], CardLocation.MonsterZone);
        var trap = Move(InHand(Fires), CardLocation.SpellZone);
        trap.Position = (int)CardPosition.FaceDownDefence;
        var xyz = DefendingShangri(scenario);
        Make(68304193, CardLocation.MonsterZone, 1, 1); // Unicorn would ordinarily make Fires live.
        duel.Turn = scenario == "own turn" ? 3 : 2;
        duel.Player = scenario == "own turn" ? 0 : 1;
        duel.Phase = DuelPhase.Draw;
        ai.OnNewTurn();
        ai.OnNewPhase();
        if (scenario == "full")
            for (int i = 2; i < 5; ++i) Make(32909498, CardLocation.MonsterZone, i, 1);
        if (scenario == "Phantom") Make(80453041, CardLocation.MonsterZone, 2, 1);
        if (scenario == "disabled" || scenario == "no material" || scenario == "full"
            || scenario == "Phantom" || scenario == "own turn")
        {
            Check(ChainFires(trap), "Keep the ordinary Fires response without a safe Standby delay, " + scenario);
            return;
        }
        Check(!ChainFires(trap) && !ai.HaveSelectedCards(),
            "Let the protected Shangri-Ira reach its opposing Standby window, " + scenario);
        duel.Phase = DuelPhase.Standby;
        ai.OnNewPhase();
        if (scenario == "target trap" || scenario == "target boss")
        {
            bool hitTrap = scenario == "target trap";
            Link(Make(hitTrap ? 8267140 : 94192409, CardLocation.SpellZone, 0, 1));
            Target(hitTrap ? trap : boss);
            Check(ChainFires(trap), "Do not wait while removal threatens Fires or Incarnate, " + scenario);
            return;
        }
        if (scenario == "declined")
        {
            duel.Phase = DuelPhase.Main1;
            ai.OnNewPhase();
            Check(ChainFires(trap), "Release Fires in Main Phase 1 if no Standby summon was attempted");
            return;
        }
        if (scenario == "other effect")
        {
            Link(xyz, Desc(xyz.Id, 1));
            EndChain();
            Check(!ChainFires(trap), "Shangri-Ira's zone lock does not spend the Standby summon");
        }
        Link(xyz, Desc(xyz.Id, 0));
        Check(!ChainFires(trap), "Wait while the actual Standby summon is unresolved, " + scenario);
        if (scenario == "negated")
        {
            var ash = Move(InHand(Ash), CardLocation.Grave);
            Link(ash);
            duel.SolvingChainIndex = 2;
            duel.NegatedChainIndexList.Add(1);
            ai.OnChainSolved(2);
        }
        else
        {
            duel.SolvingChainIndex = 1;
            ObserveSummon(Make(32909498, CardLocation.MonsterZone, 2, 1), true);
        }
        EndChain();
        Check(ChainFires(trap) && !ai.HaveSelectedCards(),
            "Reassess the live wipe after the summon resolves or is negated, " + scenario);
        if (scenario != "reset") return;
        // The offer alone did not start a chain. A new turn has a fresh
        // Standby effect, even when the same Xyz retained its material.
        for (int turn = 3; turn <= 4; ++turn)
        {
            duel.Turn = turn;
            duel.Player = turn == 3 ? 0 : 1;
            duel.Phase = DuelPhase.Standby;
            ai.OnNewTurn();
            ai.OnNewPhase();
        }
        Check(!ChainFires(trap), "Reset the opposing Shangri-Ira delay next turn");
    }

    private static int Main(string[] args)
    {
        if (args.Length != 1 && args.Length != 2) return 2;
        Config.Load(new string[0]);
        NamedCardsManager.Init(args[0]);
        DecksManager.Init();
        Check(DecksManager.HasDeck("MillenniumEXOD"), "MillenniumEXOD registration exists");
        deck = Deck.Load(args.Length == 2 ? args[1] : Path.Combine("Decks", "AI_MillenniumEXOD.ydk"));
        Check(deck != null && deck.Cards.Count == 40 && deck.ExtraCards.Count == 3 && deck.SideCards.Count == 0 &&
            deck.ExtraCards.All(c => Code(c) == Incarnate) && deck.Cards.GroupBy(Code).All(g => g.Count() <= 3) &&
            Pieces.All(id => deck.Cards.Count(c => Code(c) == id) == 1) &&
            deck.Cards.Count(c => Code(c) == Ankh) == 3, "40/3/0 with five distinct pieces and three Ankhs");
        HeartOpening(false);
        HeartOpening(true);
        Payment();
        Searches(false);
        Searches(true);
        Fusion();
        Negation();
        Battle(false);
        Battle(true);
        FiresRecovery(false);
        FiresRecovery(true);
        ProtectGolem(0, false);
        ProtectGolem(Sengenjin, false);
        ProtectGolem(Sengenjin, true);
        ProtectGolem(Golem, false);
        ProtectGolem(Golem, true);
        GaiaResponse(false);
        GaiaResponse(true);
        ShieldRecovery(false, false);
        ShieldRecovery(true, false);
        ShieldRecovery(false, true);
        ShieldRecovery(true, true);
        foreach (var zone in new[] { CardLocation.Grave, CardLocation.Removed, CardLocation.Deck,
            CardLocation.Hand, CardLocation.MonsterZone, CardLocation.SpellZone })
            PieceAvailability(zone, false);
        PieceAvailability(CardLocation.Removed, true);
        PlacedPiece();
        FiresTiming(false, false, false);
        FiresTiming(true, false, true);
        FiresTiming(true, true, false);
        UncontestedFires(false);
        UncontestedFires(true);
        foreach (bool costFirst in new[] { true, false })
        {
            HeartCost(costFirst, 5000);
            HeartCost(costFirst, 5001);
        }
        HeartRevival(true);
        HeartRevival(false);
        foreach (bool negate in new[] { false, true })
        {
            TempleInterruption(true, negate);
            TempleInterruption(false, negate);
        }
        EndPhaseSet(2000, "last attack", Blaze);
        EndPhaseSet(4000, "two copies", Blaze);
        EndPhaseSet(4001, "two copies", Fires);
        EndPhaseSet(2001, "safe next turn", Fires);
        EndPhaseSet(1000, "cannot survive Standby", Fires);
        EndPhaseSet(2000, "our turn", Fires);
        EndPhaseSet(2000, "already lethal", Fires);
        EndPhaseSet(2000, "missing limb", Fires);
        EndPhaseSet(2000, "placed limb", Fires);
        EndPhaseSet(2000, "field spell only", Fires);
        AnkhLock(true);
        AnkhLock(false);
        BlazeTiming();
        LethalChecks();
        foreach (bool reverse in new[] { false, true })
        {
            BlazeFuel(Imperm, reverse, CardLocation.Hand);
            BlazeFuel(24224830, reverse, CardLocation.Hand); // Called by the Grave
        }
        BlazeFuel(0, false, CardLocation.Hand);
        BlazeFuel(Imperm, false, CardLocation.Grave);
        BlazeFuel(Imperm, true, CardLocation.MonsterZone);
        foreach (int starter in new[] { Shield, Sengenjin })
        {
            LoneStarter(starter, false);
            LoneStarter(starter, true);
        }
        TemplePriorityControls();
        foreach (bool reverse in new[] { false, true })
        {
            foreach (int life in new[] { 1000, 1001, 2000, 2001 })
            {
                EndPhaseDisruption(life, 0, false, reverse);
                foreach (int gate in new[] { 61740673, 51452091 })
                {
                    EndPhaseDisruption(life, gate, false, reverse);
                    EndPhaseDisruption(life, gate, true, reverse);
                }
            }
        }
        foreach (bool reverse in new[] { false, true })
        {
            FiresForTemple(false, false, reverse);
            FiresForTemple(true, false, reverse);
            FiresForTemple(false, true, reverse);
        }
        foreach (string reason in new[] { "no Temple", "spare monster", "banished", "four lost", "low LP", "Droll" })
            FiresShuffle(reason);
        CombinedDamage(false, false);
        CombinedDamage(true, false);
        CombinedDamage(false, true);
        BattleLock(false);
        BattleLock(true);
        ConcurrentBlazes(false, false);
        ConcurrentBlazes(true, true);
        MirrorBlaze(false);
        MirrorBlaze(true);
        foreach (bool reverse in new[] { false, true })
        {
            KeepCalledBy(Fires, reverse, 24224830, Imperm, Fires);
            KeepCalledBy(Imperm, reverse, 24224830, Imperm);
            KeepCalledBy(24224830, reverse, Temple, Ankh, 24224830);
        }
        KeepCalledBy(24224830, false, 24224830);
        foreach (bool placed in new[] { false, true })
        {
            FiresForGolem(placed, 1);
            FiresForGolem(placed, 0);
            FiresForGolem(placed, 2, "two pieces lost");
            foreach (int lost in new[] { 0, 1 })
            {
                FiresForGolem(placed, lost, "5000 LP");
                FiresForGolem(placed, lost, "two free MZ");
                FiresForGolem(placed, lost, "one free S/T");
                FiresForGolem(placed, lost, "spare monster");
                FiresForGolem(placed, lost, placed ? "spent Golem" : "spent Temple");
            }
            FiresForGolem(placed, 1, "Droll");
        }
        SecondAnkh(7500, true, "reposition");
        SecondAnkh(6300, false);
        SecondAnkh(6301, true);
        SecondAnkh(8300, true);
        SecondAnkh(8301, false);
        SecondAnkh(8500, false, "shuffled"); // Maxx "C" cannot add its 500 after Ankh resolves.
        SecondAnkh(9000, true, "safe upkeep");
        foreach (string reason in new[] { "defense", "disabled", "attacked", "backrow", "blocker", "Main2", "no battle" })
            SecondAnkh(7500, false, reason);
        foreach (bool set in new[] { true, false })
        {
            BlazeDuringAnkh(set, "open");
            BlazeDuringAnkh(set, "negated");
            BlazeDuringAnkh(set, "blocker");
            BlazeDuringAnkh(set, "unrelated");
        }
        BlazeDuringAnkh(true, "targeted");
        HeartBeforeFires("revive");
        HeartBeforeFires("chained");
        HeartBeforeFires("threatened");
        HeartBeforeFires("no trigger");
        OtherHeartLinks(true, false);
        OtherHeartLinks(false, true);
        OtherHeartLinks(false, false);
        FragranceLastZone(false);
        FragranceLastZone(true);
        foreach (string scenario in new[] { "active", "disabled", "unknown", "already set", "missing piece", "not offered" })
            FragranceChoice(scenario);
        FragranceReveal();
        DelayedTemple(true, false);
        DelayedTemple(false, false);
        DelayedTemple(false, true);
        KeepExistingTemple(false);
        KeepExistingTemple(true);
        ReserveTempleZones(false);
        ReserveTempleZones(true);
        foreach (string scenario in new[] { "hand Temple", "duplicate", "3001 LP", "3000 LP", "no material",
            "missing piece", "disabled", "no Fragrance", "three open", "direct Ankh", "established" })
            TempleZoneControl(scenario);
        DelayedMaiden(false);
        DelayedMaiden(true);
        foreach (string scenario in new[] { "two open", "three open", "disabled", "low LP", "direct Ankh" })
            MaidenControl(scenario);
        foreach (string scenario in new[] { "alone", "extra monster", "extra Set", "no Heart" })
            SpiritTargetsFires(scenario);
        SpareSetAnkh("Judgment");
        SpareSetAnkh("Judgment", true);
        SpareSetAnkh("Macro");
        foreach (string scenario in new[] { "no backrow", "no Fragrance", "disabled", "two Set", "two free", "missing piece" })
            SpareSetAnkh(scenario);
        foreach (bool costFirst in new[] { false, true })
        {
            BlazeDuringHeart(costFirst, "search");
            BlazeDuringHeart(costFirst, "Ash");
        }
        BlazeDuringHeart(false, "targeted");
        BlazeDuringHeart(false, "revival");
        foreach (int material in new[] { Ash, 44519536 })
        {
            TempleWithSetAnkh(material, false);
            TempleWithSetAnkh(material, true);
            TempleWithReveal(material);
        }
        foreach (string scenario in new[] { "Almiraj", "alone", "in hand", "fresh", "no boss", "Decree",
            "disabled Decree", "column", "spent Fires", "disabled Phantom", "spent Phantom", "new turn", "Phoenix" })
            HeartAgainstPhantom(scenario);
        foreach (int timing in new[] { 0, 0x200000 })
        {
            BlazeAfterSearch(timing, "both");
            BlazeAfterSearch(timing, "only Blaze");
        }
        BlazeAfterSearch(0, "Ash");
        BlazeAfterSearch(0, "Fragrance");
        BlazeAfterSearch(0, "targeted");
        BlazeAfterLock();
        foreach (bool reverse in new[] { false, true })
        {
            TempleBeforeBlaze(Arm, reverse, "Fires");
            TempleBeforeBlaze(Ash, reverse, "Fires");
            TempleBeforeBlaze(Arm, reverse, "hand");
            TempleBeforeBlaze(Arm, reverse, "backrow");
        }
        TempleBeforeBlaze(Arm, false, "grant");
        foreach (string scenario in new[] { "only fuel", "no boss", "no Blaze", "disabled", "unoffered",
            "initial", "reveal", "no battle" })
            TempleBlazeControl(scenario);
        foreach (string scenario in new[] { "two Set", "missing piece", "no backrow", "two free", "disabled",
            "no Fragrance", "Macro" })
            SpareSetAnkh(scenario, true);
        FragranceAnkhFallback(0, false, false);
        FragranceAnkhFallback(0, true, true);
        FragranceAnkhFallback(1, false, true);
        FragranceAnkhFallback(1, false, false);
        FragranceAnkhFallback(1, true, true);
        FragranceAnkhFallback(2, false, true);
        foreach (int id in new[] { 62320425, 25926710 })
        {
            foreach (bool reverse in new[] { false, true })
            {
                CalledByMill(id, reverse, "draw");
                CalledByMill(id, reverse, "search");
                CalledByMill(id, reverse, "both");
            }
            foreach (string scenario in new[] { "Ash", "removed", "disabled", "negated", "hand effect",
                "missing piece", "established", "locked", "pending", "reset" })
                CalledByMill(id, false, scenario);
        }
        GaiaAgainstKelbek(Sengenjin, "spent");
        GaiaAgainstKelbek(Shield, "spent");
        GaiaAgainstKelbek(Golem, "protection");
        foreach (string scenario in new[] { "masked later", "unknown", "no description", "no target", "boss",
            "other threat", "unspent", "no Ankh", "missing piece", "battle turn", "spare" })
            GaiaAgainstKelbek(Sengenjin, scenario);
        CrossPlacement("Maxx C");
        CrossPlacement("Maxx C", true);
        foreach (string scenario in new[] { "Detonator", "Sengenjin", "Golem", "disabled Xyz", "negation only",
            "spent Cross", "disabled Cross", "Set Cross", "absent", "Set Xyz", "other Xyz", "no material",
            "first turn", "no battle", "Main2", "defense", "disabled boss", "attacked", "no offer" })
            CrossPlacement(scenario);
        foreach (bool reverse in new[] { false, true })
        {
            FourthSummon("Shifter", reverse);
            FourthSummon("removed Gaia", reverse);
            FourthSummon("placed", reverse);
            FourthSummon("protected", reverse);
        }
        foreach (string scenario in new[] { "lethal", "Macro", "disabled Macro", "first turn",
            "Golem", "two summons", "new turn", "only starter" })
            FourthSummon(scenario);
        foreach (bool reverse in new[] { false, true })
        {
            FourthSummonDamage(7000, true, "Kuriboh", reverse);
            FourthSummonDamage(6000, false, "Kuriboh", reverse);
            FourthSummonDamage(8750, true, "Kuriboh", reverse);
            FourthSummonDamage(8751, false, "Kuriboh", reverse);
            FourthSummonDamage(8750, false, "high defense", reverse);
            FourthSummonDamage(8750, false, "unknown", reverse);
            FourthSummonDamage(8000, false, "open", reverse);
            FourthSummonDamage(8001, true, "open", reverse);
            FourthSummonDamage(10750, true, "open", reverse);
            FourthSummonDamage(10751, false, "open", reverse);
        }
        foreach (string scenario in new[] { "live", "Duo Drive", "disabled Xyz", "disabled Cross", "spent", "new turn",
            "negation only", "unanswered", "no material", "other Xyz", "removed", "natural", "resolved", "spare",
            "false lethal", "direct" })
            CrossBattle(scenario);
        RecoverShieldPlacement("live");
        RecoverShieldPlacement("two S/T", true);
        foreach (string scenario in new[] { "no spare", "low LP", "one S/T", "three MZ", "no Golem", "no Shield",
            "no Temple", "spent Golem", "spent Temple", "held Temple", "faceup Temple", "placed without spare", "new turn" })
            RecoverShieldPlacement(scenario);
        foreach (bool reverse in new[] { false, true })
            foreach (string scenario in new[] { "live", "disabled", "no material", "other lethal", "piercing",
                "replay", "only defender", "disabled boss", "too weak" })
                ShangriBattle(scenario, reverse);
        foreach (string scenario in new[] { "live", "disabled", "no material" })
            ShangriExtension(scenario);
        foreach (bool reverse in new[] { false, true })
        {
            ShieldForNextTurn("live", reverse);
            ShieldForNextTurn("spare", reverse);
        }
        foreach (string scenario in new[] { "threshold", "low LP", "no Gaia", "disabled", "battle turn", "Droll",
            "Macro", "no Shield", "lost limb" })
            ShieldForNextTurn(scenario);
        foreach (string scenario in new[] { "resolved", "negated", "other effect", "declined", "reset",
            "target trap", "target boss", "disabled", "no material", "full", "Phantom", "own turn" })
            FiresInStandby(scenario);
        Console.WriteLine("Passed {0} MillenniumEXOD checks.", passed);
        return 0;
    }
}
