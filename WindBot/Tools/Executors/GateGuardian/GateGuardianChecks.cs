using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using WindBot;
using WindBot.Game;
using WindBot.Game.AI;
using YGOSharp.OCGWrapper;
using YGOSharp.OCGWrapper.Enums;
using Action = WindBot.Game.MainPhaseAction.MainAction;
using Zone = YGOSharp.OCGWrapper.Enums.CardLocation;

// Synthetic dispatcher checks. Run beside WindBot.exe with the Standard CDB and AI_GateGuardian.ydk.
// Keep the script IDs independent of the executor so the same check runs on a pre-registration build.
internal static class GateGuardianChecks
{
    private const int Wall = 34771947, Tank = 35026117, Deployment = 6498706, Prisma = 89312388;
    private const int Sanga = 25955164, Kazejin = 62340868, Suijin = 98434877;
    private const int Combined = 8505920, WindWater = 61398234, WaterThunder = 97783338, ThunderWind = 34904525;
    private const int DarkGuardian = 26746975, DarkElement = 53194323, Prey = 33055499;
    private const int Ash = 14558127, Imperm = 10045474, Duster = 18144507;
    private static Deck deck;
    private static List<NamedCard> remaining;
    private static Duel duel;
    private static GameAI ai;
    private static ClientField bot;
    private static int checks;

    private static void Check(bool success, string message)
    {
        if (!success) throw new InvalidOperationException(message);
        Console.WriteLine("PASS " + message);
        checks++;
    }

    private static int EffectiveId(NamedCard card)
    {
        return NamedCard.IsAltartAlias(card.Id, card.Alias) ? card.Alias : card.Id;
    }

    private static void Update(ClientCard card, Query fields, params int[] values)
    {
        using (var stream = new MemoryStream())
        using (var writer = new BinaryWriter(stream))
        using (var reader = new BinaryReader(stream))
        {
            writer.Write((int)fields);
            foreach (int value in values) writer.Write(value);
            stream.Position = 0;
            card.Update(reader, duel);
        }
    }

    private static ClientCard Make(int raw, Zone zone, int player = 0)
    {
        var card = new ClientCard(raw, zone, 0, (int)CardPosition.FaceUpAttack) { Controller = player };
        NamedCard data = card.Data;
        if (data != null)
            Update(card, Query.Type | Query.Level | Query.Attribute | Query.Race | Query.Attack | Query.Defence
                | Query.BaseAttack | Query.BaseDefence | Query.Owner, data.Type, data.Level, data.Attribute,
                data.Race, data.Attack, data.Defense, data.Attack, data.Defense, duel.IsFirst ? player : 1 - player);
        return card;
    }

    private static void Start(int turn, params int[] hand)
    {
        duel = new Duel { Turn = turn, IsFirst = turn % 2 == 1, Player = 0, Phase = DuelPhase.Main1,
            IsNewRule = true, IsNewRule2020 = true };
        bot = duel.Fields[0];
        remaining = deck.Cards.ToList();
        bot.Init(remaining.Count, 0, 0);
        bot.SetInitialDeck(remaining);
        duel.Fields[1].Init(40, 0, 1);
        duel.Fields[1].LifePoints = bot.LifePoints = 8000;
        foreach (NamedCard data in deck.ExtraCards)
            duel.AddCard(Zone.Extra, Make(data.Id, Zone.Extra), 0, bot.ExtraDeck.Count,
                (int)CardPosition.FaceDownDefence, data.Id);
        ai = new GameAI(new GameClient(new WindBotInfo { Chat = false, Deck = "GateGuardian", Dialog = "default" }), duel);
        ai.Executor = DecksManager.Instantiate(ai, duel);
        foreach (int id in hand) Move(Offer(id), Zone.Hand);
        ai.OnNewTurn();
        ai.OnNewPhase();
    }

    private static ClientCard Hand(int id)
    {
        return bot.Hand.First(c => c.Id == id);
    }

    private static ClientCard Extra(int id)
    {
        return bot.ExtraDeck.First(c => c.Id == id);
    }

    // Only the explicit offer exposes a card ID. The client's deck contains unknown slots.
    private static ClientCard Offer(int id)
    {
        return Make(remaining.First(c => EffectiveId(c) == id).Id, Zone.Deck);
    }

    private static ClientCard Move(ClientCard card, Zone destination, int slot = 0)
    {
        Zone source = card.Location;
        if (source == Zone.Deck)
        {
            remaining.Remove(remaining.First(c => c.Id == card.RawId));
            bot.SetInitialDeck(remaining);
            bot.Deck.RemoveAt(bot.Deck.Count - 1);
        }
        else
            duel.RemoveCard(source, card, card.Controller, card.Sequence);
        card.LastLocation = source;
        duel.AddCard(destination, card, card.Controller, slot, (int)CardPosition.FaceUpAttack, card.RawId);
        if (destination == Zone.SpellZone && card.Data.HasType(CardType.Monster))
            Update(card, Query.Type, (int)(CardType.Spell | CardType.Continuous));
        if (source == Zone.SpellZone)
            Update(card, Query.Type, card.Data.Type);
        ai.OnMove(card, card.Controller, (int)source, card.Controller, (int)destination);
        return card;
    }

    private static ClientCard Opponent(int id, Zone zone, int slot = 0)
    {
        ClientCard card = Make(id, zone, 1);
        duel.AddCard(zone, card, 1, slot, (int)(id == 0 ? CardPosition.FaceDownDefence : CardPosition.FaceUpAttack), id);
        return card;
    }

    private static void Link(ClientCard card, int desc = 0)
    {
        duel.LastChainLocation = card.Location;
        ai.OnChaining(card, card.Controller);
        duel.CurrentChain.Add(card);
        duel.CurrentChainInfo.Add(new ChainInfo(card, card.Controller, desc));
        duel.LastChainPlayer = card.Controller;
    }

    private static void Resolve()
    {
        duel.SolvingChainIndex = 1;
        ai.OnChainSolved(1);
        ai.OnChainEnd();
        duel.CurrentChain.Clear();
        duel.CurrentChainInfo.Clear();
        duel.ChainTargets.Clear();
        duel.LastChainTargets.Clear();
        duel.ChainTargetOnly.Clear();
        duel.NegatedChainIndexList.Clear();
        duel.SolvingChainIndex = 0;
        duel.LastChainPlayer = -1;
        duel.LastChainLocation = 0;
    }

    private static MainPhase Menu()
    {
        return duel.MainPhase = new MainPhase { CanEndPhase = true, CanBattlePhase = duel.Turn > 1 };
    }

    private static void Activate(ClientCard card, int desc = 0)
    {
        MainPhase menu = duel.MainPhase;
        menu.ActivableIndexes.Add(menu.ActivableCards.Count);
        menu.ActivableCards.Add(card);
        menu.ActivableDescs.Add(desc);
    }

    private static void Special(params ClientCard[] cards)
    {
        foreach (ClientCard card in cards)
        {
            card.ActionIndex[(int)Action.SpSummon] = duel.MainPhase.SpecialSummonableCards.Count;
            duel.MainPhase.SpecialSummonableCards.Add(card);
        }
    }

    private static void Choose(Action action, int index, string message)
    {
        MainPhaseAction result = ai.OnSelectIdleCmd(duel.MainPhase);
        Check(result.Action == action && result.Index == index && !ai.HaveSelectedCards(),
            message + " (got " + result.Action + " #" + result.Index + ")");
    }

    private static ClientCard Pick(int hint, params ClientCard[] cards)
    {
        IList<ClientCard> result = ai.OnSelectCard(cards, 1, 1, hint, false);
        if (result.Count != 1 || !cards.Contains(result[0]) || ai.HaveSelectedCards())
            throw new InvalidOperationException("Expected one offered object and no duplicate queue for hint " + hint);
        return result[0];
    }

    // procedure.lua uses SelectSubGroup. Each response advances one name, and the next offer excludes it.
    private static void Materials(int hint, ClientCard[] wanted, params ClientCard[] offered)
    {
        List<ClientCard> available = offered.ToList();
        foreach (ClientCard expected in wanted)
        {
            ClientCard choice = Pick(hint, available.ToArray());
            Check(wanted.Contains(choice), "Use exact " + choice.Name + " instance from " + choice.Location);
            available.RemoveAll(c => c.CurrentCode == choice.CurrentCode);
        }
        Check(available.Count == 0, "One distinct name per material, no cost paid by the executor");
    }

    private static void Opening(bool interrupted)
    {
        Start(1, Wall, Tank, Deployment, Ash, Imperm);
        Menu().SummonableCards.Add(Hand(Tank));
        Activate(Hand(Deployment));
        Activate(Hand(Wall));
        Choose(Action.Activate, 1, "Start with Wall before Deployment and the normal summon");
        ClientCard wall = Move(Hand(Wall), Zone.SpellZone, 5);
        Link(wall);
        Resolve();

        Menu().SummonableCards.Add(Hand(Tank));
        Activate(wall, Wall * 16 + 1);
        Activate(Hand(Deployment));
        Choose(Action.Activate, 0, "Use the field spell ignition effect");
        Link(wall, Wall * 16 + 1);
        duel.SolvingChainIndex = 1;
        ClientCard wind = Offer(Kazejin);
        ClientCard[] pieces = { Offer(Sanga), Offer(Suijin), wind };
        if (interrupted) Array.Reverse(pieces);
        Check(Pick(HintMsg.ToField, pieces) == wind, "Wall places Kazejin, independent of offer order");
        Move(wind, Zone.SpellZone, 0);
        Resolve();

        Menu().SummonableCards.Add(Hand(Tank));
        Activate(Hand(Deployment));
        Choose(Action.Summon, 0, "Normal summon Tank while retaining Deployment");
        ClientCard tank = Move(Hand(Tank), Zone.MonsterZone);
        Menu();
        Activate(Hand(Deployment));
        Activate(tank, Tank * 16 + 1);
        Choose(Action.Activate, 1, "Use Tank to establish a field-only pair");
        Link(tank, Tank * 16 + 1);
        duel.SolvingChainIndex = 1;
        ClientCard water = Offer(Suijin);
        Check(Pick(HintMsg.ToField, Offer(Kazejin), Offer(Sanga), water) == water, "Tank places the missing Suijin");
        Move(water, Zone.SpellZone, 1);
        Resolve();

        Menu();
        Special(Extra(WindWater));
        Activate(Hand(Deployment));
        Choose(Action.Activate, 0, "Try the third piece before consuming the Wind and Water pair");
        ClientCard spell = Move(Hand(Deployment), Zone.SpellZone, 2);
        Link(spell);
        if (interrupted)
        {
            Link(Opponent(Ash, Zone.Grave));
            duel.SolvingChainIndex = 2;
            duel.NegatedChainIndexList.Add(1);
            ai.OnChainSolved(2);
            Resolve();
            Move(spell, Zone.Grave);
            Menu();
            Special(Extra(WindWater));
            Choose(Action.SpSummon, 0, "After Ash negates Deployment, take the live pair without a phantom Sanga");
            Materials(HintMsg.FusionMaterial, new[] { wind, water }, water, wind);
            return;
        }
        duel.SolvingChainIndex = 1;
        Check(Pick(HintMsg.Confirm, Extra(WaterThunder), Extra(WindWater), Extra(Combined)) == Extra(Combined),
            "Reveal Combined at Deployment resolution");
        ClientCard thunder = Offer(Sanga);
        Check(Pick(HintMsg.SpSummon, Offer(Suijin), thunder, Offer(Kazejin)) == thunder, "Deploy Sanga from Deck");
        Move(thunder, Zone.MonsterZone, 1);
        Resolve();
        Move(spell, Zone.Grave);
        Menu();
        Special(Extra(ThunderWind), Extra(WindWater), Extra(WaterThunder), Extra(Combined));
        Choose(Action.SpSummon, 3, "Choose Combined over all three competing pairs");
        Materials(HintMsg.FusionMaterial, new[] { wind, water, thunder }, thunder, water, wind);
    }

    private static void Payment()
    {
        Start(1, Prisma, Kazejin, Suijin);
        ClientCard prisma = Move(Hand(Prisma), Zone.MonsterZone);
        Menu();
        Activate(prisma, Prisma * 16);
        Choose(Action.Activate, 0, "Use Prisma with the other two pieces held");
        Link(prisma, Prisma * 16);
        Check(Pick(HintMsg.Confirm, Extra(WindWater), Extra(Combined)) == Extra(Combined),
            "Reveal Combined for Prisma before resolution");
        ClientCard cost = Offer(Sanga);
        Check(Pick(HintMsg.ToGrave, Offer(Kazejin), Offer(Suijin), cost) == cost,
            "Pay Sanga as cost to complete the names");
        Move(cost, Zone.Grave);
        ClientCard imperm = Opponent(Imperm, Zone.SpellZone);
        Link(imperm);
        duel.CurrentChainInfo.Last().Targets.Add(prisma);
        duel.SolvingChainIndex = 2;
        Update(prisma, Query.Status, 1);
        duel.NegatedChainIndexList.Add(1);
        ai.OnChainSolved(2);
        Resolve();
        Move(imperm, Zone.Grave);
        Menu();
        Special(Extra(Combined));
        Choose(Action.SpSummon, 0, "Negated Prisma still supplied the paid graveyard material");
        Materials(HintMsg.FusionMaterial, new[] { cost, Hand(Kazejin), Hand(Suijin) }, Hand(Suijin), Hand(Kazejin), cost);
        Check(prisma.CurrentCode == Prisma && bot.Graveyard.Contains(cost) && bot.GetCardCountInDeck(Sanga) == 1,
            "No invented copy effect or refunded cost after Impermanence");
    }

    private static void CompetingCosts(bool reverse)
    {
        Start(1, Sanga, DarkGuardian);
        ClientCard wind = Move(Offer(Kazejin), Zone.Grave);
        ClientCard water = Move(Offer(Suijin), Zone.Grave);
        ClientCard first = Move(Offer(Prisma), Zone.MonsterZone, 0);
        ClientCard second = Move(Offer(Prisma), Zone.MonsterZone, 1);
        Update(first, Query.Alias, Kazejin);
        Update(second, Query.Alias, Suijin);
        ClientCard thunder = Hand(Sanga);
        Menu();
        Special(Hand(DarkGuardian), Extra(WindWater), Extra(Combined));
        Choose(Action.SpSummon, 2, "Make Combined before recycling the same pieces into Dark Guardian");
        ClientCard[] choices = { first, second, thunder, water, wind };
        if (reverse) Array.Reverse(choices);
        Materials(HintMsg.FusionMaterial, new[] { thunder, water, wind }, choices);
        foreach (ClientCard piece in new[] { thunder, water, wind }) Move(piece, Zone.Removed);
        Move(Extra(Combined), Zone.MonsterZone, 2);
        Menu();
        Special(Extra(WindWater));
        Choose(Action.SpSummon, 0, "Two Prisma using current names still make the field-only pair");
        Materials(HintMsg.FusionMaterial, new[] { first, second }, second, first);
        Move(first, Zone.Removed);
        Move(second, Zone.Removed);
        Update(first, Query.Alias, 0);
        Update(second, Query.Alias, 0);
        Move(Extra(WindWater), Zone.MonsterZone);
        ClientCard duplicate = Move(Offer(Sanga), Zone.MonsterZone, 1);
        Menu();
        Special(Hand(DarkGuardian));
        Choose(Action.SpSummon, 0, "Recycle banished pieces for Dark Guardian");
        Materials(HintMsg.ToDeck, new[] { thunder, water, wind }, duplicate, water, wind, thunder);
    }

    private static void Placement()
    {
        Start(2, Tank, Prey);
        Move(Offer(Prisma), Zone.MonsterZone, 0);
        Opponent(Sanga, Zone.MonsterZone, 4);
        Opponent(Kazejin, Zone.MonsterZone, 1);
        Menu().SummonableCards.Add(Hand(Tank));
        Choose(Action.Summon, 0, "Accept Tank with a potential tribute already in play");
        Check(ai.OnSelectOption(new[] { 1, Tank * 16 }) == 1 && ai.OnSelectOption(new[] { Tank * 16, 1 }) == 0,
            "Select the no-tribute option by its offered index");
        Check(ai.OnSelectPlace(Prey, 1, 0x1f00u) == 0x0800u, "Mirror the opponent's column while avoiding a blocked monster zone");
        Check(ai.OnSelectPlace(Prey, 1, 0x1000u) == 0x1000u, "Respect a restricted own Spell and Trap mask");
        Check(ai.OnSelectPlace(Prey, 1, 0x04000000u) == 0x04000000u, "Do not translate an opposing mask into an own zone");

        ClientCard imperm = Opponent(Imperm, Zone.SpellZone, 2);
        Link(imperm);
        duel.SolvingChainIndex = 1;
        ai.OnHintZone(1, 0x400);
        Resolve();
        Move(imperm, Zone.Grave);
        Check(ai.OnSelectPlace(Deployment, 1, 0x0500u) == 0x0100u, "Avoid the resolved Impermanence column");
        duel.Player = 1;
        duel.Turn++;
        ai.OnNewTurn();
        Check(!ai.HaveSelectedCards(), "No pending choices after the turn changes");
    }

    private static void Interaction()
    {
        Start(2);
        ClientCard boss = Move(Extra(Combined), Zone.MonsterZone, 0);
        ClientCard negate = Move(Extra(WindWater), Zone.MonsterZone, 1);
        duel.Player = 1;
        duel.Turn++;
        ai.OnNewTurn();
        Link(Opponent(Imperm, Zone.SpellZone));
        duel.LastChainTargets.Add(boss);
        duel.ChainTargets.Add(boss);
        duel.CurrentChainInfo.Last().Targets.Add(boss);
        Check(ai.OnSelectChain(new[] { boss }, new[] { Combined * 16 }, new[] { false }) == 0,
            "Combined protects its targeted card");
        Resolve();
        Link(Opponent(Duster, Zone.SpellZone, 1));
        Check(ai.OnSelectChain(new[] { negate }, new[] { WindWater * 16 + 1 }, new[] { false }) == 0,
            "Wind and Water answers a non-targeting field Spell");
        Resolve();
        Move(boss, Zone.Grave);
        Check(ai.OnSelectChain(new[] { boss }, new[] { Combined * 16 + 1 }, new[] { false }) == 0,
            "Accept Combined's leave-field trigger from the graveyard");
        Link(boss, Combined * 16 + 1);
        ai.Executor.SetCard(ExecutorType.Activate, negate, WindWater * 16 + 1);
        duel.SolvingChainIndex = 1;
        Check(Pick(HintMsg.SpSummon, Extra(ThunderWind), Extra(WaterThunder), Extra(WindWater)) == Extra(WindWater),
            "Combined floats into an offered spell negate on the opponent's turn");
        Resolve();
        Check(ai.Executor.OnSelectCard(new[] { Extra(WindWater), Extra(ThunderWind) }, 1, 1,
            HintMsg.SpSummon, false) == null, "A stale candidate does not own the following unrelated prompt");
    }

    private static void DarkElementRecovery()
    {
        Start(2, DarkElement);
        Move(Extra(Combined), Zone.Grave);
        Menu();
        Activate(Hand(DarkElement));
        Choose(Action.Activate, 0, "Use Dark Element with a Gate Guardian in the graveyard");
        Link(Move(Hand(DarkElement), Zone.SpellZone));
        bot.LifePoints /= 2;
        duel.SolvingChainIndex = 1;
        ClientCard guardian = Offer(DarkGuardian);
        Check(Pick(HintMsg.SpSummon, Extra(Combined), guardian) == guardian,
            "Take Dark Guardian's effect protection when summoned by Dark Element");
        Resolve();
    }

    private static int Main(string[] args)
    {
        if (args.Length != 1 && args.Length != 2) return 2;
        try
        {
            Config.Load(new string[0]);
            NamedCardsManager.Init(args[0]);
            DecksManager.Init();
            Check(DecksManager.HasDeck("GateGuardian"), "GateGuardian registration before instantiation");
            deck = Deck.Load(args.Length == 2 ? args[1] : Path.Combine("Decks", "AI_GateGuardian.ydk"));
            Check(deck != null && deck.Cards.Count == 40 && deck.ExtraCards.Count == 12 && deck.SideCards.Count == 0
                && deck.Cards.Concat(deck.ExtraCards).GroupBy(EffectiveId).All(g => g.Count() <= 3), "Tuned 40/12/0 list and copy limits");
            Start(1);
            Check(ai.Executor.Deck == "AI_GateGuardian" && ai.Executor.GetType().Name == "GateGuardianExecutor",
                "Registration selects the expected executor and deck");
            Opening(false);
            Opening(true);
            Payment();
            CompetingCosts(false);
            CompetingCosts(true);
            Placement();
            Interaction();
            DarkElementRecovery();
            Console.WriteLine("Passed {0} GateGuardian checks.", checks);
            return 0;
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine("FAIL " + exception);
            return 1;
        }
    }
}
