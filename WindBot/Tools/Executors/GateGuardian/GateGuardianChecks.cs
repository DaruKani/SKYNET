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
    private const int Ash = 14558127, Imperm = 10045474, Duster = 18144506;
    private const int HeroLives = 8949584, Riryoku = 96661780, DoubleAttack = 60176682, Foolish = 81439173;
    private const int Ghoul = 62411811, Pot = 55144522, Called = 24224830;
    private const int Qixing = 47710198, Chixiao = 69248256, MoYe = 20001443;
    private const int Chengying = 96633955, Baxia = 83755611;
    private const int ChaosMax = 55410871, Manju = 95492061, Warwolf = 69247929, Luster = 11091375, Yubel = 78371393;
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
        Zone[] original = offered.Select(c => c.Location).ToArray();
        for (int i = 0; i < wanted.Length; i++)
        {
            ClientCard choice = Pick(hint, available.ToArray());
            Check(wanted.Contains(choice), "Use exact " + choice.Name + " instance from " + choice.Location);
            available.RemoveAll(c => c.CurrentCode == choice.CurrentCode);
        }
        Check(available.Count == 0 && original.SequenceEqual(offered.Select(c => c.Location)),
            "One distinct name per material, no cost paid by the executor");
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
        ClientCard duplicate = Move(Offer(Sanga), Zone.SpellZone);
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
        ClientCard[] choices = { first, second, thunder, water, wind, duplicate };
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
        Menu();
        Special(Hand(DarkGuardian));
        Choose(Action.SpSummon, 0, "Recycle banished pieces for Dark Guardian");
        Materials(HintMsg.ToDeck, new[] { thunder, water, wind }, duplicate, water, wind, thunder);
    }

    private static void Placement()
    {
        Start(2, Tank, Prey, Deployment);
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
        Check(ai.OnSelectPlace(Deployment, 1, 0x0500u) == 0x0400u && !ai.HaveSelectedCards(),
            "Impermanence column penalty expires at the new turn");
    }

    private static void Interaction()
    {
        Start(2);
        ClientCard boss = Move(Extra(Combined), Zone.MonsterZone, 0);
        ClientCard negate = Move(Extra(WindWater), Zone.MonsterZone, 1);
        Move(Offer(Wall), Zone.SpellZone, 5);
        duel.Player = 1;
        duel.Turn++;
        ai.OnNewTurn();
        ClientCard imperm = Opponent(Imperm, Zone.SpellZone);
        Link(imperm);
        duel.LastChainTargets.Add(boss);
        duel.ChainTargets.Add(boss);
        duel.CurrentChainInfo.Last().Targets.Add(boss);
        Check(ai.OnSelectChain(new[] { boss }, new[] { Combined * 16 }, new[] { false }) == 0,
            "Combined protects its targeted card");
        Resolve();
        Move(imperm, Zone.Grave);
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

    private static void HeroOpening(int turn, bool heldWind = false, bool heldThunder = false, bool chaos = false)
    {
        Start(turn, HeroLives, Wall, heldThunder ? Sanga : Ash, Imperm, heldWind ? Kazejin : Imperm);
        ClientCard defender = chaos ? Opponent(Manju, Zone.MonsterZone) : heldWind ? Opponent(Warwolf, Zone.MonsterZone) : null;
        ClientCard boss = chaos ? Opponent(ChaosMax, Zone.MonsterZone, 1) : null;
        Menu();
        Activate(Hand(Wall));
        Activate(Hand(HeroLives));
        Choose(Action.Activate, 1, "Use A Hero Lives while no monsters are face-up");
        ClientCard hero = Move(Hand(HeroLives), Zone.SpellZone);
        Link(hero);
        bot.LifePoints /= 2;
        duel.SolvingChainIndex = 1;
        ClientCard prisma = Offer(Prisma);
        Check(Pick(HintMsg.SpSummon, prisma) == prisma, "Special summon Prisma from the Deck");
        Move(prisma, Zone.MonsterZone);
        Resolve();
        Move(hero, Zone.Grave);

        Menu();
        Activate(Hand(Wall));
        Activate(prisma, Prisma * 16);
        Choose(Action.Activate, 1, "Set Prisma's name before using Wall");
        Link(prisma, Prisma * 16);
        Check(Pick(HintMsg.Confirm, Extra(WaterThunder), Extra(Combined)) == Extra(Combined),
            "Reveal Combined at activation");
        ClientCard wind = Offer(Kazejin);
        Check(Pick(HintMsg.ToGrave, Offer(Suijin), Offer(Sanga), wind) == wind, "Pay Kazejin before choosing the other name");
        Move(wind, Zone.Grave);
        duel.SolvingChainIndex = 1;
        Update(prisma, Query.Alias, Kazejin);
        Resolve();

        Menu();
        Activate(Hand(Wall));
        Choose(Action.Activate, 0, "Establish Wall with Prisma active");
        ClientCard wall = Move(Hand(Wall), Zone.SpellZone, 5);
        Link(wall);
        Resolve();
        Menu();
        Activate(wall, Wall * 16 + 1);
        Choose(Action.Activate, 0, "Use Wall for a second field material");
        Link(wall, Wall * 16 + 1);
        duel.SolvingChainIndex = 1;
        ClientCard water = Offer(Suijin), thunder = Offer(Sanga);
        var choices = new List<ClientCard> { water, thunder };
        if (heldWind) choices.Insert(0, Hand(Kazejin));
        else choices.Insert(0, Offer(Kazejin));
        if (heldThunder) choices.Insert(0, Hand(Sanga));
        ClientCard second = Pick(HintMsg.ToField, choices.ToArray());
        Check(second == (turn == 1 ? water : thunder), turn == 1
            ? "Going first, prefer a spell negate over a battle line"
            : "Going second at lower LP, choose Sanga for Thunder and Wind");
        Move(second, Zone.SpellZone);
        Resolve();
        ClientCard fusion = Extra(turn == 1 ? WindWater : ThunderWind);
        Menu();
        Special(fusion);
        Choose(Action.SpSummon, 0, "Accept the field pair using Prisma's current name");
        Materials(HintMsg.FusionMaterial, new[] { second, prisma }, prisma, second);
        if (turn == 1) return;
        Move(second, Zone.Removed);
        Move(prisma, Zone.Removed);
        Update(prisma, Query.Alias, 0);
        Move(fusion, Zone.MonsterZone);
        Menu();
        Activate(fusion, ThunderWind * 16);
        Choose(Action.Activate, 0, "Take the Thunder and Wind search");
        Link(fusion, ThunderWind * 16);
        duel.SolvingChainIndex = 1;
        ClientCard boost = Offer(Riryoku);
        Check(Pick(HintMsg.AddToHand, Offer(DoubleAttack), Offer(Prey), boost, Offer(Wall)) == boost,
            "Search Riryoku Guardian for lethal instead of a removal spell");
        Move(boost, Zone.Hand);
        Resolve();

        Menu();
        Activate(boost, Riryoku * 16);
        Choose(Action.Activate, 0, "Activate Riryoku Guardian before attacking");
        Link(Move(boost, Zone.SpellZone, 1), Riryoku * 16);
        Check(Pick(HintMsg.Target, fusion) == fusion, "Target the face-up Gate Guardian");
        duel.SolvingChainIndex = 1;
        duel.Fields[1].LifePoints /= 2;
        Update(fusion, Query.Attack, fusion.Attack + duel.Fields[1].LifePoints);
        Resolve();
        Move(boost, Zone.Grave);
        duel.Phase = DuelPhase.BattleStep;
        ai.OnNewPhase();
        var battle = duel.BattlePhase = new BattlePhase { CanMainPhaseTwo = true, CanEndPhase = true };
        fusion.CanDirectAttack = defender == null;
        battle.AttackableCards.Add(fusion);
        BattlePhaseAction attack = ai.OnSelectBattleCmd(battle);
        Check(attack.Action == BattlePhaseAction.BattleAction.Attack && attack.Index == 0
            && fusion.Attack == 6500 && duel.Fields[1].LifePoints == 4000,
            "Attack at 6500 ATK into 4000 LP");
        if (chaos)
            Check(Pick(HintMsg.AttackTarget, boss, defender) == defender && fusion.Attack - defender.Attack >= duel.Fields[1].LifePoints,
                "After searching the boost, end the duel through Manju despite the 4000 ATK defender");
        else if (defender != null)
            Check(Pick(HintMsg.AttackTarget, defender) == defender && fusion.Attack - defender.Attack >= duel.Fields[1].LifePoints,
                "Attack through Gene-Warped Warwolf for lethal despite an opening Kazejin");
    }

    private static void SearchAfterPayment(bool negated)
    {
        Start(2, Kazejin, Sanga);
        ClientCard prey = Move(Offer(Prey), Zone.Grave);
        ClientCard water = Move(Offer(Suijin), Zone.Removed);
        Menu();
        Activate(prey, Prey * 16 + 1);
        Choose(Action.Activate, 0, "Use Prey's graveyard search to complete the names");
        Link(prey, Prey * 16 + 1);
        Move(prey, Zone.Removed);
        if (negated)
        {
            Link(Opponent(Ash, Zone.Grave));
            duel.SolvingChainIndex = 2;
            duel.NegatedChainIndexList.Add(1);
            ai.OnChainSolved(2);
            Resolve();
            Menu();
            Choose(Action.ToEndPhase, 0, "Stop after Ash when no summon is offered");
            Check(bot.Banished.Contains(prey) && bot.Banished.Contains(water) && bot.Hand.Count == 2,
                "No refunded banish cost or fictitious Suijin");
            return;
        }
        duel.SolvingChainIndex = 1;
        Check(Pick(HintMsg.AddToHand, Offer(Sanga), Offer(Suijin), Offer(Kazejin), water) == water,
            "Recover the missing banished Suijin when no Dark Guardian needs it");
        Move(water, Zone.Hand);
        Resolve();
        Menu();
        Special(Extra(Combined));
        Choose(Action.SpSummon, 0, "The recovered piece makes Combined live");
    }

    private static void TankTarget()
    {
        Start(2, Tank);
        Move(Offer(Wall), Zone.SpellZone, 5);
        ClientCard tank = Move(Hand(Tank), Zone.MonsterZone);
        ClientCard hidden = Opponent(0, Zone.MonsterZone);
        ClientCard target = Opponent(Prisma, Zone.MonsterZone, 1);
        Link(tank, Tank * 16 + 1);
        // A later link has resolved. The first link owns the choice even though it is not the newest.
        Link(Opponent(23434538, Zone.Grave)); // Maxx "C"
        duel.SolvingChainIndex = 2;
        ai.OnChainSolved(2);
        duel.SolvingChainIndex = 1;
        ClientCard wind = Offer(Kazejin);
        Check(Pick(HintMsg.ToField, Offer(Sanga), Offer(Suijin), wind) == wind, "Tank owns its resolving link without a prior selection queue");
        Move(wind, Zone.SpellZone, 2);
        Check(ai.OnSelectYesNo(Tank * 16 + 2) && Pick(HintMsg.Destroy, hidden, target) == target,
            "Take Tank's optional destruction against a visible threat without identifying the set monster");
        Resolve();
    }

    private static void PaymentChoice()
    {
        Start(1, HeroLives, Kazejin, Sanga, Suijin, Ash);
        Menu();
        Activate(Hand(HeroLives));
        Special(Extra(Combined));
        Choose(Action.SpSummon, 0, "Keep 8000 LP when Combined is already live without an extender");
        Start(2, HeroLives, Kazejin, Sanga, Suijin, Riryoku);
        Menu();
        Activate(Hand(HeroLives));
        Special(Extra(Combined));
        Choose(Action.Activate, 0, "Use the same LP cost when it enables a held Riryoku");
        Start(1, HeroLives, Ash, Imperm, Imperm, Prey);
        Menu();
        Activate(Hand(HeroLives));
        Choose(Action.ToEndPhase, 0, "Do not halve LP just for an isolated Prisma");
    }

    private static void CompetingLethal(bool battleAvailable)
    {
        Start(2);
        bot.LifePoints = 4000;
        ClientCard prisma = Move(Offer(Prisma), Zone.MonsterZone);
        Update(prisma, Query.Alias, Kazejin);
        Move(Offer(Kazejin), Zone.Grave);
        Move(Offer(Sanga), Zone.SpellZone);
        Move(Offer(Suijin), Zone.MonsterZone, 1);
        if (!battleAvailable)
        {
            duel.Phase = DuelPhase.Main2;
            ai.OnNewPhase();
        }
        Menu().CanBattlePhase = battleAvailable;
        Special(Extra(Combined), Extra(WindWater), Extra(ThunderWind), Extra(WaterThunder));
        Choose(Action.SpSummon, battleAvailable ? 2 : 0, battleAvailable
            ? "Choose immediate Thunder and Wind lethal over bare Combined"
            : "In Main Phase 2, prefer Combined over a battle line");
    }

    private static void AttackReduction(bool defense)
    {
        Start(2, Wall, Deployment);
        ClientCard enemy = Opponent(89631139, Zone.MonsterZone);
        if (defense) enemy.Position = (int)CardPosition.FaceUpDefence;
        ClientCard wall = Move(Hand(Wall), Zone.SpellZone, 5);
        Link(wall, Wall * 16 + 1);
        duel.SolvingChainIndex = 1;
        ClientCard water = Offer(Suijin), wind = Offer(Kazejin);
        ClientCard first = Pick(HintMsg.ToField, Offer(Sanga), wind, water);
        Check(first == (defense ? wind : water), defense
            ? "Do not spend a name on ATK reduction against a defender"
            : "Start with Suijin into a targetable 3000 ATK attacker");
        Move(first, Zone.SpellZone);
        Resolve();
        Menu();
        Activate(Hand(Deployment));
        Choose(Action.Activate, 0, "Use Deployment for the second field name");
        ClientCard spell = Move(Hand(Deployment), Zone.SpellZone, 1);
        Link(spell);
        duel.SolvingChainIndex = 1;
        Check(Pick(HintMsg.Confirm, Extra(WindWater), Extra(Combined)) == Extra(Combined), "Keep every named material available");
        ClientCard thunder = Offer(Sanga);
        water = Offer(Suijin);
        ClientCard second = Pick(HintMsg.SpSummon, Offer(Kazejin), thunder, water);
        Check(second == (defense ? water : thunder), "Select the complementary field name for the opposing position");
        Move(second, Zone.MonsterZone);
        Resolve();
        Move(spell, Zone.Grave);
        ClientCard fusion = Extra(defense ? WindWater : WaterThunder);
        Menu();
        Special(fusion);
        Choose(Action.SpSummon, 0, "Use the appropriate offered pair");
        Materials(HintMsg.FusionMaterial, new[] { first, second }, first, second);
        if (defense) return;
        Move(first, Zone.Removed);
        Move(second, Zone.Removed);
        Move(fusion, Zone.MonsterZone);
        Menu();
        Activate(fusion, WaterThunder * 16);
        Choose(Action.Activate, 0, "Activate Water and Thunder to clear the attacker");
        Link(fusion, WaterThunder * 16);
        Check(Pick(HintMsg.Target, enemy) == enemy, "Target the offered 3000 ATK attacker");
        Resolve();
    }

    private static void DoubleAttackTargets()
    {
        Start(2, DoubleAttack);
        ClientCard boss = Move(Extra(Combined), Zone.MonsterZone);
        Opponent(55410871, Zone.MonsterZone); // Blue-Eyes Chaos MAX Dragon cannot be targeted.
        ClientCard spell = Hand(DoubleAttack);
        Check(ai.OnSelectChain(new[] { spell }, new[] { DoubleAttack * 16 }, new[] { false }) == -1
            && !ai.HaveSelectedCards(), "Decline Double Attack when our own Guardian is the only legal target");
        ClientCard backrow = Opponent(0, Zone.SpellZone);
        Check(ai.OnSelectChain(new[] { spell }, new[] { DoubleAttack * 16 }, new[] { false }) == 0,
            "Accept Double Attack once an opposing set card is available");
        Link(Move(spell, Zone.SpellZone), DoubleAttack * 16);
        Check(Pick(HintMsg.Destroy, boss, backrow) == backrow, "Destroy the offered opponent's set card, never our Guardian");
        Resolve();
    }

    private static void Redirect(bool shifter)
    {
        Start(2, HeroLives, Foolish, Wall, Kazejin, Sanga);
        ClientCard macro = null;
        if (shifter)
        {
            Link(Opponent(91800273, Zone.Grave)); // Dimension Shifter paid its cost.
            Resolve();
        }
        else
            macro = Opponent(30241314, Zone.SpellZone);
        Menu();
        Activate(Hand(HeroLives));
        Activate(Hand(Wall));
        Choose(Action.Activate, 1, "Use Wall instead of paying for a Prisma that cannot send to the graveyard");
        Menu();
        Activate(Hand(Foolish));
        Choose(Action.ToEndPhase, 0, "Skip Foolish Burial while its monster would be banished");
        if (shifter)
        {
            duel.Turn++;
            duel.Player = 1;
            ai.OnNewTurn();
            duel.Turn++;
            duel.Player = 0;
            ai.OnNewTurn();
        }
        else
            Update(macro, Query.Status, 1);
        Menu();
        Activate(Hand(Foolish));
        Choose(Action.Activate, 0, "Foolish Burial can supply the missing name after the redirect ends");
    }

    private static void PreserveLife()
    {
        Start(1, HeroLives, Kazejin, Sanga, Suijin, Riryoku);
        Menu();
        Activate(Hand(HeroLives));
        Special(Extra(Combined));
        Choose(Action.SpSummon, 0, "Save the Riryoku LP conversion when no Battle Phase is available");

        Start(1, HeroLives, HeroLives, Tank, Wall, Ash);
        Menu().SummonableCards.Add(Hand(Tank));
        Activate(Hand(Wall));
        Activate(Hand(HeroLives));
        Choose(Action.Activate, 1, "First Hero Lives offers a possible third name");
        ClientCard spell = Move(Hand(HeroLives), Zone.SpellZone);
        Link(spell);
        bot.LifePoints /= 2;
        Link(Opponent(Ash, Zone.Grave));
        duel.SolvingChainIndex = 2;
        duel.NegatedChainIndexList.Add(1);
        ai.OnChainSolved(2);
        Resolve();
        Move(spell, Zone.Grave);
        Menu().SummonableCards.Add(Hand(Tank));
        Activate(Hand(HeroLives));
        Activate(Hand(Wall));
        Choose(Action.Activate, 1, "After Ash, keep the remaining 4000 LP and use the Wall plus Tank fallback");
        Check(bot.LifePoints == 4000 && bot.Hand.Count(c => c.Id == HeroLives) == 1 && bot.GetMonsterCount() == 0,
            "The negated cost stays paid and no Prisma appeared");
    }

    // Moving a single hand copy preserves a same-name reserve in hand or grave.
    // Combined can spend the reserve and leave both field names for Wind and Water.
    private static void SparePiece(int source, int held, Zone other, bool reverse, bool direct = false)
    {
        bool deploy = source == Deployment;
        int missing = held == Kazejin ? Suijin : Kazejin;
        Start(other == Zone.Grave ? 3 : 1, deploy || direct ? Prisma : HeroLives, source, Sanga, held,
            other == Zone.Hand ? held : Ash);
        if (other == Zone.Grave)
        {
            Move(Offer(held), Zone.Grave);
            duel.Fields[1].LifePoints = 4000; // No Riryoku conversion on this later turn.
        }
        ClientCard prisma;
        if (deploy || direct)
        {
            Menu().SummonableCards.Add(Hand(Prisma));
            Activate(Hand(source));
            Choose(Action.Summon, 0, "Normal summon Prisma before " + Hand(source).Name);
            prisma = Move(Hand(Prisma), Zone.MonsterZone);
            Menu();
            Activate(Hand(source));
            Activate(prisma, Prisma * 16);
            Choose(Action.Activate, 1, "Establish Prisma's name first");
        }
        else
        {
            // Begin just after A Hero Lives. A graveyard reserve predates this turn.
            bot.LifePoints = 4000;
            Move(Hand(HeroLives), Zone.Grave);
            prisma = Move(Offer(Prisma), Zone.MonsterZone);
        }
        Link(prisma, Prisma * 16);
        Check(Pick(HintMsg.Confirm, Extra(WaterThunder), Extra(Combined)) == Extra(Combined), "Prisma reveals Combined");
        var costs = new List<ClientCard> { Offer(Sanga), Offer(missing), Offer(missing) };
        if (other == Zone.Deck) costs.Add(Offer(held));
        if (reverse) costs.Reverse();
        ClientCard cost = Pick(HintMsg.ToGrave, costs.ToArray());
        Check(cost.Id == missing, "Pay the missing name before choosing a field copy");
        Move(cost, Zone.Grave);
        Update(prisma, Query.Alias, missing);
        Resolve();

        ClientCard spell = Hand(source);
        if (!deploy)
        {
            Menu();
            Special(Extra(Combined));
            Activate(spell);
            Choose(Action.Activate, 0, "Use Wall before consuming the reserve");
            Link(Move(spell, Zone.SpellZone, 5));
            Resolve();
        }
        Menu();
        Activate(spell, deploy ? 0 : Wall * 16 + 1);
        Special(Extra(Combined));
        Choose(Action.Activate, 0, "Extend before committing all names to Combined");
        if (deploy) Move(spell, Zone.SpellZone);
        Link(spell, deploy ? 0 : Wall * 16 + 1);
        duel.SolvingChainIndex = 1;
        if (deploy)
            Check(Pick(HintMsg.Confirm, Extra(ThunderWind), Extra(Combined)) == Extra(Combined), "Deployment reveals Combined");
        ClientCard thunder = Hand(Sanga);
        var offers = new List<ClientCard> { Offer(Sanga), Offer(missing), thunder };
        offers.AddRange(bot.Hand.Where(c => c.Id == held));
        if (other == Zone.Deck) offers.Add(Offer(held));
        if (reverse) offers.Reverse();
        ClientCard fieldPiece = Pick(deploy ? HintMsg.SpSummon : HintMsg.ToField, offers.ToArray());
        Check(fieldPiece.Id == held && fieldPiece.Location == (other == Zone.Deck ? Zone.Deck : Zone.Hand),
            spell.Name + " selects spare " + Hand(held).Name + " with another copy in " + other
            + (reverse ? " (reversed)" : "") + ", got " + fieldPiece.Name + " from " + fieldPiece.Location);
        Move(fieldPiece, deploy ? Zone.MonsterZone : Zone.SpellZone, 2);
        Resolve();
        if (deploy) Move(spell, Zone.Grave);
        ClientCard reserved = other == Zone.Grave ? bot.Graveyard.Single(c => c.Id == held) : Hand(held);
        Menu();
        Special(Extra(WindWater), Extra(Combined));
        Choose(Action.SpSummon, 1, "Make Combined while preserving a second field-only fusion");
        Materials(HintMsg.FusionMaterial, new[] { cost, reserved, thunder }, fieldPiece, prisma, reserved, cost, thunder);
        foreach (ClientCard piece in new[] { cost, reserved, thunder }) Move(piece, Zone.Removed);
        Move(Extra(Combined), Zone.MonsterZone, 1);
        Menu();
        Special(Extra(WindWater));
        Choose(Action.SpSummon, 0, "Use the retained piece and renamed Prisma for Wind and Water");
        Materials(HintMsg.FusionMaterial, new[] { fieldPiece, prisma }, prisma, fieldPiece);
    }

    private static void NoWall()
    {
        Start(2, HeroLives, Kazejin, Sanga, Imperm, Ash, Prey);
        Opponent(69247929, Zone.MonsterZone);
        Menu();
        Activate(Hand(HeroLives));
        Choose(Action.Activate, 0, "One live Prisma can supply the last missing name");
        ClientCard spell = Move(Hand(HeroLives), Zone.SpellZone);
        Link(spell);
        bot.LifePoints /= 2;
        duel.SolvingChainIndex = 1;
        ClientCard prisma = Offer(Prisma);
        Check(Pick(HintMsg.SpSummon, prisma) == prisma, "Take the offered Prisma");
        Move(prisma, Zone.MonsterZone);
        Resolve();
        Move(spell, Zone.Grave);
        Menu();
        Activate(prisma, Prisma * 16);
        Choose(Action.Activate, 0, "Use Prisma without another placement offer");
        Link(prisma, Prisma * 16);
        Check(Pick(HintMsg.Confirm, Extra(ThunderWind), Extra(Combined)) == Extra(Combined),
            "Reveal a fusion that lists Suijin");
        ClientCard water = Offer(Suijin);
        Check(Pick(HintMsg.ToGrave, Offer(Kazejin), Offer(Sanga), water) == water,
            "With no Wall, supply Suijin instead of guessing at a future field placement");
        Move(water, Zone.Grave);
        Update(prisma, Query.Alias, Suijin);
        Resolve();
        Menu();
        Special(Extra(Combined));
        Choose(Action.SpSummon, 0, "Use the available Combined after the lone Prisma");
        Materials(HintMsg.FusionMaterial, new[] { water, Hand(Kazejin), Hand(Sanga) }, prisma, Hand(Sanga), water, Hand(Kazejin));
    }

    private static void TankCompetes()
    {
        Start(2, Prisma, Wall, Tank, Sanga, Kazejin, Ash);
        Opponent(69247929, Zone.MonsterZone);
        Menu().SummonableCards.Add(Hand(Prisma));
        Hand(Tank).ActionIndex[(int)Action.Summon] = 1;
        duel.MainPhase.SummonableCards.Add(Hand(Tank));
        Activate(Hand(Wall));
        Choose(Action.Activate, 0, "With an opposing monster, establish Wall to enable Tank's destruction");
        ClientCard wall = Move(Hand(Wall), Zone.SpellZone, 5);
        Link(wall);
        Resolve();
        Menu().SummonableCards.Add(Hand(Prisma));
        duel.MainPhase.SummonableCards.Add(Hand(Tank));
        Activate(wall, Wall * 16 + 1);
        Choose(Action.Activate, 0, "Resolve Wall's placement before committing the normal summon");
        Link(wall, Wall * 16 + 1);
        duel.SolvingChainIndex = 1;
        ClientCard water = Offer(Suijin);
        Check(Pick(HintMsg.ToField, Hand(Kazejin), Hand(Sanga), Offer(Sanga), water, Offer(Kazejin)) == water,
            "Supply the unheld name with Wall");
        Move(water, Zone.SpellZone);
        Resolve();
        Menu().SummonableCards.Add(Hand(Prisma));
        duel.MainPhase.SummonableCards.Add(Hand(Tank));
        Special(Extra(Combined));
        Choose(Action.Summon, 1, "Preserve Tank's removal when both normal summons compete");
    }

    private static void QixingHistory(string state)
    {
        ClientCard qixing = Opponent(Qixing, Zone.MonsterZone, 1);
        if (state == "disabled")
            Update(qixing, Query.Status, 1);
        if (state == "monster" || state == "new turn")
        {
            ClientCard victim = Move(Extra(WindWater), Zone.MonsterZone);
            victim.IsSpecialSummoned = true;
            Link(qixing, Qixing * 16 + 1);
            duel.SolvingChainIndex = 1;
            Move(victim, Zone.Removed);
            bot.LifePoints -= 1200;
            Resolve();
            if (state == "new turn")
            {
                duel.Turn++;
                duel.Player = 1;
                ai.OnNewTurn();
                duel.Turn++;
                duel.Player = 0;
                ai.OnNewTurn();
                ai.OnNewPhase();
            }
        }
        else if (state == "spell")
        {
            ClientCard pot = Move(Offer(Pot), Zone.SpellZone);
            Link(pot);
            Link(qixing, Qixing * 16 + 2);
            duel.SolvingChainIndex = 2;
            Move(pot, Zone.Removed);
            bot.LifePoints -= 1200;
            ai.OnChainSolved(2);
            Resolve();
        }
        else if (state == "draw")
        {
            Link(qixing, Qixing * 16);
            Resolve();
        }
    }

    // At 6800 LP in both observed going-second openings, paying half before a
    // fresh Qixing banish left 2200 LP and no face-up Prisma for its ignition.
    private static void QixingWindow(string state, bool reverse)
    {
        Start(2, DarkGuardian, Ghoul, Prisma, HeroLives, Wall);
        bot.LifePoints = 6800;
        Opponent(Chixiao, Zone.MonsterZone);
        Opponent(MoYe, Zone.Grave);
        QixingHistory(state);
        Menu().SummonableCards.Add(Hand(Prisma));
        Activate(Hand(reverse ? HeroLives : Ghoul), reverse ? 0 : Ghoul * 16);
        Activate(Hand(Wall));
        Activate(Hand(reverse ? Ghoul : HeroLives), reverse ? Ghoul * 16 : 0);
        bool safe = state == "disabled" || state == "monster";
        Choose(Action.Activate, safe == reverse ? 0 : 2, "Qixing " + state + (reverse ? " (reversed)" : "")
            + (safe ? " permits A Hero Lives" : " preserves LP and searches a second Wall with Ghoul"));
    }

    private static void QixingTank(bool reverse)
    {
        Start(2, Suijin, Tank, Prisma, HeroLives, Called);
        bot.LifePoints = 6800;
        Opponent(Chixiao, Zone.MonsterZone);
        Opponent(Qixing, Zone.MonsterZone, 1);
        Opponent(MoYe, Zone.Grave);
        Menu();
        foreach (int id in reverse ? new[] { Tank, Prisma } : new[] { Prisma, Tank })
        {
            ClientCard candidate = Hand(id);
            candidate.ActionIndex[(int)Action.Summon] = duel.MainPhase.SummonableCards.Count;
            duel.MainPhase.SummonableCards.Add(candidate);
        }
        Activate(Hand(HeroLives));
        Activate(Hand(Called));
        Choose(Action.Summon, reverse ? 0 : 1, "With Qixing live and no Wall, keep LP and normal summon Tank");
    }

    private static void GhoulBattle(string state)
    {
        Start(1, Ghoul, Wall, Tank);
        ClientCard ghoul = Move(Hand(Ghoul), Zone.Grave);
        Move(Hand(Wall), Zone.SpellZone, 5);
        ClientCard tank = Move(Hand(Tank), Zone.MonsterZone);
        ClientCard chengying = Opponent(Chengying, Zone.MonsterZone);
        ClientCard baxia = Opponent(Baxia, Zone.MonsterZone, 1);
        if (state != "empty") Opponent(MoYe, Zone.Grave);
        if (state == "disabled") Update(chengying, Query.Status, 1);
        duel.Turn++;
        duel.Player = 1;
        duel.Phase = DuelPhase.Damage;
        ai.OnNewTurn();
        ai.OnNewPhase();
        bot.LifePoints = state == "lethal" ? chengying.Attack - tank.Attack : 6800;
        bot.BattlingMonster = tank;
        duel.Fields[1].BattlingMonster = chengying;
        int choice = ai.OnSelectChain(new[] { ghoul }, new[] { 0 }, new[] { false });
        if (state != "protected")
        {
            Check(choice == 0, "Take Ghoul's destruction opportunity against Chengying (" + state + ")");
            return;
        }
        Check(choice == -1 && bot.Graveyard.Contains(ghoul) && !ai.HaveSelectedCards(),
            "Keep Ghoul when Chengying can replace destruction and the hit is survivable");
        bot.LifePoints -= chengying.Attack - tank.Attack;
        Move(tank, Zone.Grave);
        bot.BattlingMonster = null;
        duel.Fields[1].BattlingMonster = baxia;
        Check(ai.OnSelectChain(new[] { ghoul }, new[] { 0 }, new[] { false }) == 0,
            "Banish the saved Ghoul against Baxia's direct attack");
    }

    private static void QixingLead(string state, int life, bool reverse, int expected, bool tank = false, bool hero = true)
    {
        Start(4, Sanga, Suijin, hero ? HeroLives : Ash, Wall, tank ? Tank : Called, Deployment);
        QixingHistory(state);
        bot.LifePoints = life;
        Menu();
        if (tank) duel.MainPhase.SummonableCards.Add(Hand(Tank));
        int[] order = reverse ? new[] { Deployment, Wall, HeroLives } : new[] { HeroLives, Wall, Deployment };
        foreach (int id in order)
            if (hero || id != HeroLives) Activate(Hand(id));
        string initial = "Qixing " + state + " at " + life + " LP";
        if (expected == 0)
            Choose(Action.ToEndPhase, 0, initial + " leaves no safe spell line");
        else
            Choose(Action.Activate, duel.MainPhase.ActivableCards.IndexOf(Hand(expected)),
                initial + " leads with " + Hand(expected).Name + (tank ? " with Tank offered" : " without a normal summon"));
    }

    private static void QixingDamage()
    {
        foreach (bool reverse in new[] { false, true })
        {
            QixingLead("disabled", 6800, reverse, HeroLives);
            QixingLead("monster", 6800, reverse, HeroLives);
            QixingLead("live", 6800, reverse, Deployment);
            QixingLead("live", 2400, reverse, Wall);
            QixingLead("live", 1200, reverse, 0);
            QixingLead("spell", 1200, reverse, Wall);
            QixingLead("live", 6800, reverse, Wall, true, false);
            QixingLead("spell", 6800, reverse, Wall, true);
            QixingLead("live", 6800, reverse, Deployment, true);
        }
        Start(2, Sanga, Suijin, HeroLives);
        bot.LifePoints = 2400;
        QixingHistory("live");
        Menu();
        Activate(Hand(HeroLives));
        Choose(Action.ToEndPhase, 0, "Do not pay half into lethal banish damage even without an alternative");
    }

    private static void HandImperm(ClientCard target, params ClientCard[] offered)
    {
        ClientCard trap = Hand(Imperm);
        MainPhaseAction choice = ai.OnSelectIdleCmd(duel.MainPhase);
        Check(choice.Action == Action.Activate && choice.Index == duel.MainPhase.ActivableCards.IndexOf(trap),
            "Use the empty-field hand activation before committing to a starter into " + target.Name);
        Link(Move(trap, Zone.SpellZone));
        Check(Pick(HintMsg.Disable, offered) == target, "Impermanence selects the offered " + target.Name);
        duel.CurrentChainInfo.Last().Targets.Add(target);
        if (target.Id == Qixing)
        {
            // Removing a Normal Trap activated from hand does not negate its effect.
            Link(target, Qixing * 16 + 2);
            duel.SolvingChainIndex = 2;
            Move(trap, Zone.Removed);
            bot.LifePoints -= 1200;
            ai.OnChainSolved(2);
        }
        duel.SolvingChainIndex = 1;
        Update(target, Query.Status, 1);
        Resolve();
        if (trap.Location == Zone.SpellZone) Move(trap, Zone.Grave);
    }

    private static void ProtectOpening(bool combined, bool reverse)
    {
        if (combined) Start(2, Sanga, Kazejin, Suijin, DarkGuardian, DoubleAttack, Imperm);
        else Start(2, HeroLives, Tank, Wall, Called, Sanga, Imperm);
        bot.LifePoints = 6800;
        ClientCard chixiao = Opponent(Chixiao, Zone.MonsterZone);
        ClientCard qixing = Opponent(Qixing, Zone.MonsterZone, 1);
        Opponent(MoYe, Zone.Grave);
        Menu();
        if (reverse) Activate(Hand(Imperm));
        if (combined) Special(Hand(DarkGuardian), Extra(Combined));
        else
        {
            duel.MainPhase.SummonableCards.Add(Hand(Tank));
            Activate(Hand(Wall));
            Activate(Hand(HeroLives));
            Activate(Hand(Called));
        }
        if (!reverse) Activate(Hand(Imperm));
        HandImperm(qixing, reverse ? new[] { qixing, chixiao } : new[] { chixiao, qixing });
        Menu();
        if (combined)
        {
            Special(Hand(DarkGuardian), Extra(Combined));
            Choose(Action.SpSummon, 1, "After Qixing is disabled, make Combined before recycling the same names");
        }
        else
        {
            duel.MainPhase.SummonableCards.Add(Hand(Tank));
            Activate(Hand(Wall));
            Activate(Hand(HeroLives));
            Choose(Action.Activate, 1, "Reconsider A Hero Lives after the banish threat is disabled");
        }
    }

    private static void HoldImperm(string state)
    {
        if (state == "monster") Start(2, HeroLives, Sanga, Suijin, Imperm);
        else if (state == "no starter") Start(2, Imperm, Ash);
        else Start(2, HeroLives, Wall, Imperm);
        QixingHistory(state);
        Opponent(MoYe, Zone.MonsterZone);
        Menu();
        Activate(Hand(Imperm));
        if (state == "no starter")
        {
            Choose(Action.ToEndPhase, 0, "Pass an isolated hand trap with no offered starter");
            return;
        }
        Activate(Hand(HeroLives));
        if (state != "monster") Activate(Hand(Wall));
        if (state == "lethal")
        {
            bot.LifePoints = 1200;
            Choose(Action.ToEndPhase, 0, "Do not give Qixing lethal spell banish damage by leading with Impermanence");
            return;
        }
        Choose(Action.Activate, 1, "Save Impermanence when Qixing is " + state);
    }

    private static void ChixiaoWindow(int starter, int spent)
    {
        Start(2, starter, Imperm);
        ClientCard chixiao = Opponent(Chixiao, Zone.MonsterZone);
        ClientCard other = Opponent(MoYe, Zone.MonsterZone, 1);
        if (spent != -2) Opponent(MoYe, Zone.Grave);
        if (spent >= 0)
        {
            Link(chixiao, Chixiao * 16 + spent);
            if (spent == 1)
            {
                Move(Opponent(MoYe, Zone.Grave), Zone.Removed);
                duel.CurrentChainInfo.Last().Targets.Add(other);
                Update(other, Query.Status, 1);
            }
            Resolve();
        }
        Menu().SummonableCards.Add(Hand(starter));
        Activate(Hand(Imperm));
        if (spent == -1)
        {
            HandImperm(chixiao, other, chixiao);
            Menu().SummonableCards.Add(Hand(starter));
        }
        Choose(Action.Summon, 0, "Normal summon " + Hand(starter).Name + (spent == -1
            ? " after disabling Chixiao" : spent == -2 ? " with no public Chixiao cost" : " after Chixiao's shared limit was spent"));
    }

    private static ClientCard SetImperm()
    {
        Start(1, Imperm, Ash);
        ClientCard trap = Move(Hand(Imperm), Zone.SpellZone);
        trap.Position = (int)CardPosition.FaceDownDefence;
        duel.Turn++;
        duel.Player = 1;
        ai.OnNewTurn();
        ai.OnNewPhase();
        return trap;
    }

    private static void MoYeWindow(string state)
    {
        ClientCard trap = SetImperm();
        if (state != "absent")
        {
            ClientCard fusion = Move(Extra(state == "combined" ? Combined : WindWater), Zone.MonsterZone);
            if (state == "disabled") Update(fusion, Query.Status, 1);
        }
        ClientCard moye = Opponent(MoYe, Zone.MonsterZone);
        Link(moye, MoYe * 16);
        int response = ai.OnSelectChain(new[] { trap }, new[] { 0 }, new[] { false });
        if (state == "live")
        {
            Check(response == -1 && !ai.HaveSelectedCards(), "Hold set Impermanence to protect a live Wind and Water");
            return;
        }
        Check(response == 0, "Keep the normal Mo Ye token response with Wind and Water " + state);
        trap.Position = (int)CardPosition.FaceUpAttack;
        Link(trap);
        Check(Pick(HintMsg.Disable, moye) == moye, "Negate the offered Mo Ye on the field");
    }

    private static void BaxiaWindow(string state, bool reverse)
    {
        ClientCard trap = SetImperm();
        ClientCard fusion = Move(Extra(state == "direct" || state == "combined" ? Combined : WindWater), Zone.MonsterZone);
        ClientCard other = Opponent(93490856, Zone.MonsterZone, 1);
        ClientCard baxia = Opponent(Baxia, Zone.MonsterZone);
        ClientCard moye = Opponent(MoYe, Zone.Grave);
        if (state == "disabled") Update(baxia, Query.Status, 1);
        bool ignition = state == "ignition";
        ClientCard target = ignition ? other : state == "unrelated" ? Move(Offer(Tank), Zone.MonsterZone, 1) : fusion;
        Link(baxia, Baxia * 16 + (ignition ? 1 : 0));
        duel.CurrentChainInfo[0].Targets.Add(target);
        duel.ChainTargets.Add(target);
        duel.LastChainTargets.Add(target);
        if (state == "direct")
        {
            Check(ai.OnSelectChain(new[] { trap, fusion }, new[] { 0, Combined * 16 }, new[] { false, false }) == 1
                && !ai.HaveSelectedCards(), "Combined answers a direct Baxia target without spending Impermanence");
            return;
        }
        // A draw at CL2 makes Ash legal. The CL1 shuffle is still the threat.
        if (ignition)
        {
            duel.CurrentChainInfo[0].Targets.Add(moye);
            Link(Opponent(23434538, Zone.Grave)); // Maxx "C"
        }
        else Link(moye);
        ClientCard[] choices = reverse ? new[] { trap, Hand(Ash) } : new[] { Hand(Ash), trap };
        int index = ai.OnSelectChain(choices, new[] { 0, 0 }, new[] { false, false });
        if (state != "pair" && state != "combined")
        {
            Check(index == Array.IndexOf(choices, Hand(Ash)) && !ai.HaveSelectedCards(),
                "Keep the ordinary draw response when Baxia is " + state);
            return;
        }
        Check(index == Array.IndexOf(choices, trap), "Protect " + fusion.Name + " from Baxia beneath the Mo Ye draw");
        trap.Position = (int)CardPosition.FaceUpAttack;
        Link(trap);
        Check(Pick(HintMsg.Disable, reverse ? new[] { baxia, other } : new[] { other, baxia }) == baxia,
            "Target the live Baxia from the lower chain link, independent of offer order");
    }

    // The battle menu lists attackers. Recheck the defender list and current
    // positions when the server subsequently requests this attack's target.
    private static void RiryokuBattle(string state, bool reverse)
    {
        Start(2, Riryoku);
        bot.LifePoints = 4000;
        ClientCard attacker = Move(Extra(WindWater), Zone.MonsterZone);
        ClientCard second = reverse ? Move(Offer(Sanga), Zone.MonsterZone, 1) : null;
        ClientCard large = Opponent(state == "two weak" ? Warwolf : ChaosMax, Zone.MonsterZone, reverse ? 1 : 0);
        int smallId = state == "two weak" ? Luster : state == "danger" ? Yubel : state == "hidden" ? 0 : Manju;
        ClientCard small = Opponent(smallId, Zone.MonsterZone, reverse ? 0 : 1);
        if (state == "defense") small.Position = (int)CardPosition.FaceUpDefence;
        ClientCard only = null;
        if (state == "cancel" || state == "forced") only = Opponent(Yubel, Zone.MonsterZone, 2);

        Menu();
        Activate(Hand(Riryoku), Riryoku * 16);
        Choose(Action.Activate, 0, "Use held Riryoku on Wind and Water");
        ClientCard boost = Move(Hand(Riryoku), Zone.SpellZone);
        Link(boost, Riryoku * 16);
        Check(Pick(HintMsg.Target, attacker) == attacker, "Use the actual Guardian as the boost target");
        duel.SolvingChainIndex = 1;
        duel.Fields[1].LifePoints = 4000;
        Update(attacker, Query.Attack, attacker.Attack + 4000);
        Resolve();
        Move(boost, Zone.Grave);
        if (state == "exact" || state == "short")
            duel.Fields[1].LifePoints = attacker.Attack - small.Attack + (state == "short" ? 1 : 0);
        duel.Phase = DuelPhase.BattleStep;
        ai.OnNewPhase();
        var battle = duel.BattlePhase = new BattlePhase { CanMainPhaseTwo = true, CanEndPhase = true };
        if (reverse) battle.AttackableCards.Add(second);
        attacker.ActionIndex[(int)BattlePhaseAction.BattleAction.Attack] = battle.AttackableCards.Count;
        battle.AttackableCards.Add(attacker);
        BattlePhaseAction attack = ai.OnSelectBattleCmd(battle);
        Check(attack.Action == BattlePhaseAction.BattleAction.Attack && attack.Index == (reverse ? 1 : 0),
            "Use the boosted offered attacker (" + state + ")");
        if (only != null)
        {
            bool cancel = state == "cancel";
            IList<ClientCard> result = ai.OnSelectCard(new[] { only }, 1, 1, HintMsg.AttackTarget, cancel);
            Check(cancel ? result.Count == 0 : result.Count == 1 && result[0] == only,
                "Respect the " + state + " response when only Yubel is offered");
            return;
        }
        if (state == "changed") small.Position = (int)CardPosition.FaceUpDefence;
        ClientCard[] offered = reverse ? new[] { small, large } : new[] { large, small };
        ClientCard target = Pick(HintMsg.AttackTarget, state == "restricted" ? new[] { large } : offered);
        if (state == "open" || state == "exact")
        {
            Check(target == small && attacker.Attack - target.Attack >= duel.Fields[1].LifePoints,
                "Take lethal over Manju instead of leaving LP by attacking Chaos MAX");
        }
        else if (state == "two weak")
        {
            Check(target.IsAttack() && attacker.Attack - target.Attack >= duel.Fields[1].LifePoints,
                "Either offered attacker is a valid lethal target");
        }
        else
            Check(target == large, "Keep the safe ordinary target when Manju lethal is unavailable (" + state + ")");
    }

    private static void SearchBattle(string state, bool reverse)
    {
        Start(2);
        bot.LifePoints = 4000;
        ClientCard prisma = Move(Offer(Prisma), Zone.MonsterZone);
        Update(prisma, Query.Alias, Kazejin);
        Move(Offer(Kazejin), Zone.Grave);
        Move(Offer(Sanga), Zone.SpellZone);
        Move(Offer(Suijin), Zone.MonsterZone, 1);

        int first = state == "two weak" ? Luster : state == "set" ? 0 : state == "lock" ? 21887175 : ChaosMax;
        int second = state == "two weak" || state == "set" ? Warwolf : state == "danger" ? Yubel
            : state == "hidden" ? 0 : Manju;
        Opponent(first, Zone.MonsterZone, reverse ? 1 : 0);
        ClientCard victim = Opponent(second, Zone.MonsterZone, reverse ? 0 : 1);
        if (state == "defense") victim.Position = (int)CardPosition.FaceUpDefence;
        if (state == "shield") Opponent(19508728, Zone.SpellZone).SetEquipTarget(victim); // Moon Mirror Shield

        Menu();
        ClientCard[] fusions = { Extra(Combined), Extra(ThunderWind), Extra(WindWater), Extra(WaterThunder) };
        if (reverse) Array.Reverse(fusions);
        Special(fusions);
        bool lethal = state == "open" || state == "two weak" || state == "set";
        Choose(Action.SpSummon, Array.IndexOf(fusions, Extra(lethal ? ThunderWind : Combined)),
            (lethal ? "Search for a safe Riryoku lethal" : "Keep Combined without a safe attack") + " (" + state + ")");
    }

    // Deployment's Kazejin has been banished and Chixiao stopped Prisma's copy.
    // The second Kazejin remains available as a paid cost in the Graveyard.
    private static void WallAfterBattle(string state)
    {
        Start(2, Sanga, Suijin, Wall);
        ClientCard chixiao = Opponent(Chixiao, Zone.MonsterZone);
        ClientCard qixing = Opponent(Qixing, Zone.MonsterZone, 1);
        if (state != "fresh")
        {
            ClientCard deployed = Move(Offer(Kazejin), Zone.MonsterZone);
            deployed.IsSpecialSummoned = true;
            Link(qixing, Qixing * 16 + 1);
            duel.SolvingChainIndex = 1;
            Move(deployed, Zone.Removed);
            Resolve();
        }
        if (state == "spent")
        {
            ClientCard pot = Move(Offer(Pot), Zone.SpellZone);
            Link(pot);
            Link(qixing, Qixing * 16 + 2);
            duel.SolvingChainIndex = 2;
            Move(pot, Zone.Removed);
            ai.OnChainSolved(2);
            Resolve();
        }
        bot.LifePoints = 2800;
        ClientCard prisma = Move(Offer(Prisma), Zone.MonsterZone);
        Update(prisma, Query.Status, 1);
        ClientCard cost = Move(Offer(Kazejin), Zone.Grave);
        if (state == "removed") Move(qixing, Zone.Grave);
        if (state == "disabled") Update(qixing, Query.Status, 1);
        if (state == "locked") Opponent(21887175, Zone.MonsterZone, 2);
        if (state == "tie") Update(qixing, Query.Attack, Extra(Combined).Data.Attack);
        if (state == "short") Move(Hand(Sanga), Zone.Removed);
        if (state != "defense" && state != "attacked" && state != "weakened")
        {
            Menu().CanBattlePhase = state != "no battle";
            Activate(Hand(Wall));
            if (state != "short") Special(Extra(Combined));
            if (state != "open")
            {
                Choose(Action.Activate, 0, "Allow Wall when Combined cannot clear a live spell banish (" + state + ")");
                return;
            }
            Choose(Action.SpSummon, 0, "Summon Combined before exposing Wall to Qixing");
            ClientCard[] pieces = { Hand(Sanga), cost, Hand(Suijin) };
            Materials(HintMsg.FusionMaterial, pieces, pieces);
        }
        foreach (ClientCard piece in new[] { cost, Hand(Sanga), Hand(Suijin) }) Move(piece, Zone.Removed);
        ClientCard boss = Move(Extra(Combined), Zone.MonsterZone, 1);
        boss.IsSpecialSummoned = true;
        if (state == "defense") boss.Position = (int)CardPosition.FaceUpDefence;
        if (state == "attacked") boss.Attacked = true;
        if (state == "weakened") Update(boss, Query.Attack, 1000);
        Menu();
        Activate(Hand(Wall));
        if (state != "open")
        {
            Choose(Action.Activate, 0, "Release Wall when Combined cannot defeat Qixing (" + state + ")");
            return;
        }
        Choose(Action.ToBattlePhase, 0, "Keep Wall through the next idle prompt");
        duel.Phase = DuelPhase.BattleStep;
        ai.OnNewPhase();
        var battle = duel.BattlePhase = new BattlePhase { CanMainPhaseTwo = true, CanEndPhase = true };
        battle.AttackableCards.Add(boss);
        BattlePhaseAction attack = ai.OnSelectBattleCmd(battle);
        Check(attack.Action == BattlePhaseAction.BattleAction.Attack && attack.Index == 0
            && Pick(HintMsg.AttackTarget, chixiao, qixing) == qixing, "Clear Qixing with Combined before using Wall");
        boss.Attacked = true;
        Move(qixing, Zone.Grave);
        duel.Phase = DuelPhase.Main2;
        ai.OnNewPhase();
        Menu().CanBattlePhase = false;
        Activate(Hand(Wall));
        Choose(Action.Activate, 0, "Play Wall in Main Phase 2 without the 1200 burn");
    }

    // The turn-four tuned12 offer allows a normal summon and a set. With
    // 3500 LP, Prisma in attack gives up 4000 damage, while a set blocks
    // either attacker and leaves at most 2900 damage from the other.
    private static void PrismaDefense(int life, string state, bool expectSet)
    {
        Start(4, Suijin, Prisma, HeroLives, Riryoku);
        bot.LifePoints = life;
        ClientCard called = Move(Offer(Called), Zone.SpellZone, 1);
        called.Position = (int)CardPosition.FaceDownDefence;
        Move(Offer(Ash), Zone.Grave);
        Move(Offer(Tank), Zone.Grave);
        Opponent(MoYe, Zone.Grave);
        Opponent(Chixiao, Zone.MonsterZone);
        Opponent(Qixing, Zone.MonsterZone, 1);
        if (state == "GY pair") Move(Offer(Kazejin), Zone.Grave);
        if (state == "hand pair") Move(Offer(Sanga), Zone.Hand);
        if (state == "duplicate") Move(Offer(Suijin), Zone.Grave);
        if (state == "field piece") Move(Offer(Kazejin), Zone.SpellZone);
        if (state == "no HERO") Move(Hand(HeroLives), Zone.Grave);
        ClientCard prisma = Hand(Prisma);
        Menu().SummonableCards.Add(prisma);
        if (state != "no set") duel.MainPhase.MonsterSetableCards.Add(prisma);
        if (state != "no HERO")
        {
            Activate(Hand(HeroLives));
            duel.MainPhase.SpellSetableCards.Add(Hand(HeroLives));
        }
        duel.MainPhase.SpellSetableCards.Add(Hand(Riryoku));
        Activate(called);
        Choose(expectSet ? Action.SetMonster : Action.Summon, 0,
            "Choose Prisma's offered position at " + life + " LP (" + state + ")");
        if (!expectSet) return;
        Move(prisma, Zone.MonsterZone);
        prisma.Position = (int)CardPosition.FaceDownDefence;
        Menu();
        if (state != "no HERO") Activate(Hand(HeroLives));
        Activate(called);
        Choose(Action.ToEndPhase, 0, "Avoid paying for A Hero Lives after setting the blocker");
    }

    private static ClientCard FrogField(string state)
    {
        bot.LifePoints = 4000;
        Move(Extra(ThunderWind), Zone.MonsterZone);
        Move(Offer(Wall), Zone.SpellZone, 5);
        Opponent(9126351, Zone.MonsterZone); // Swap Frog
        Opponent(46239604, Zone.MonsterZone, 1); // Dupe Frog
        if (state == "absent") return null;
        ClientCard trap = Opponent(state == "hidden" ? 0 : 85742772, Zone.SpellZone); // Gravity Bind
        if (state == "disabled") Update(trap, Query.Status, 1);
        return trap;
    }

    private static void ClearGravityBind(string state, bool reverse)
    {
        Start(2, DoubleAttack);
        ClientCard trap = FrogField(state);
        ClientCard swap = duel.Fields[1].MonsterZone[0];
        ClientCard spell = Hand(DoubleAttack);
        Check(ai.OnSelectChain(new[] { spell }, new[] { DoubleAttack * 16 }, new[] { false }) == 0,
            "Double Attack is available after summoning Thunder and Wind");
        Link(Move(spell, Zone.SpellZone), DoubleAttack * 16);
        var targets = new List<ClientCard> { bot.MonsterZone[0], swap, duel.Fields[1].MonsterZone[1], bot.SpellZone[5] };
        if (trap != null && state != "not offered") targets.Add(trap);
        if (reverse) targets.Reverse();
        ClientCard target = Pick(HintMsg.Destroy, targets.ToArray());
        Check(target == (state == "active" ? trap : swap),
            "Remove Gravity Bind only when offered and active (" + state + ")");
        Resolve();
    }

    // Qixing is not the largest defender. Saving Wall through Main Phase 1
    // should influence both attack planning and the server's target prompt.
    private static void WallAttack(string state, bool reverse)
    {
        Start(4, Sanga, Suijin, Kazejin, Wall);
        QixingHistory("monster");
        ClientCard qixing = duel.Fields[1].MonsterZone[1];
        ClientCard dragon = Opponent(89631139, Zone.MonsterZone); // Blue-Eyes White Dragon
        ClientCard lethal = null;
        if (state == "lethal")
        {
            duel.Fields[1].LifePoints = 2000;
            lethal = Opponent(Manju, Zone.MonsterZone, 2);
        }
        bot.LifePoints = 3900;
        if (state == "no Wall") Move(Hand(Wall), Zone.Grave);
        Menu();
        Special(Extra(Combined));
        if (state != "no Wall") Activate(Hand(Wall));
        Choose(Action.SpSummon, 0, "Summon Combined with a larger attacker beside Qixing");
        ClientCard[] pieces = { Hand(Sanga), Hand(Suijin), Hand(Kazejin) };
        Materials(HintMsg.FusionMaterial, pieces, pieces);
        foreach (ClientCard piece in pieces) Move(piece, Zone.Removed);
        ClientCard boss = Move(Extra(Combined), Zone.MonsterZone);
        boss.IsSpecialSummoned = true;
        Menu();
        if (state != "no Wall") Activate(Hand(Wall));
        Choose(Action.ToBattlePhase, 0, "Take battle before spending Wall");
        duel.Phase = DuelPhase.BattleStep;
        ai.OnNewPhase();
        if (state == "disabled") Update(qixing, Query.Status, 1);
        if (state == "spent")
        {
            ClientCard called = Move(Offer(Called), Zone.SpellZone);
            Opponent(MoYe, Zone.Grave);
            Link(called);
            Link(qixing, Qixing * 16 + 2);
            duel.SolvingChainIndex = 2;
            Move(called, Zone.Removed);
            bot.LifePoints -= 1200;
            ai.OnChainSolved(2);
            Resolve();
        }
        var battle = duel.BattlePhase = new BattlePhase { CanMainPhaseTwo = true, CanEndPhase = true };
        battle.AttackableCards.Add(boss);
        var defenders = new List<ClientCard> { dragon, qixing };
        if (lethal != null) defenders.Add(lethal);
        if (reverse) defenders.Reverse();
        BattlePhaseAction attack = state == "plan"
            ? ai.Executor.OnBattle(battle.AttackableCards, defenders) : ai.OnSelectBattleCmd(battle);
        Check(attack != null && attack.Action == BattlePhaseAction.BattleAction.Attack && attack.Index == 0,
            "Choose Combined for battle (" + state + ")");
        if (state == "restricted") defenders.Remove(qixing);
        ClientCard target = Pick(HintMsg.AttackTarget, defenders.ToArray());
        bool ordinary = state == "restricted" || state == "no Wall" || state == "disabled" || state == "spent";
        Check(target == (lethal ?? (ordinary ? dragon : qixing)),
            "Honor lethal and the offered targets before clearing Qixing for Wall (" + state + ")");
        if (lethal != null || state == "no Wall") return;
        boss.Attacked = true;
        if (state != "prevented" && state != "spare") Move(target, Zone.Grave);
        if (state == "spare") Move(Offer(Wall), Zone.Hand);
        duel.Phase = DuelPhase.Main2;
        ai.OnNewPhase();
        Menu().CanBattlePhase = false;
        Activate(Hand(Wall));
        bool unsafeWall = state == "restricted" || state == "prevented";
        Choose(unsafeWall ? Action.ToEndPhase : Action.Activate, 0,
            "Recheck the live spell banish before Wall in Main Phase 2 (" + state + ")");
    }

    private static void SearchGravityBindOut(string state, bool reverse)
    {
        Start(2);
        ClientCard trap = FrogField(state);
        ClientCard fusion = bot.MonsterZone[0];
        if (state == "no removal") Move(Offer(DoubleAttack), Zone.Grave);
        Menu();
        Activate(fusion, ThunderWind * 16);
        Choose(Action.Activate, 0, "Take the Thunder and Wind search against the Frog board");
        Link(fusion, ThunderWind * 16);
        duel.SolvingChainIndex = 1;
        ClientCard boost = Offer(Riryoku);
        var choices = new List<ClientCard> { boost, Offer(Prey), Offer(Wall), Offer(DarkElement) };
        ClientCard removal = null;
        if (state != "no removal")
        {
            removal = Offer(DoubleAttack);
            choices.Add(removal);
        }
        if (reverse) choices.Reverse();
        ClientCard pick = Pick(HintMsg.AddToHand, choices.ToArray());
        Check(pick == (state == "active" ? removal : boost),
            "Search Double Attack before Riryoku only for a live lock and available removal (" + state + ")");
        Move(pick, Zone.Hand);
        Resolve();
        if (state != "active") return;
        Menu();
        Activate(pick, DoubleAttack * 16);
        Choose(Action.Activate, 0, "Use the searched removal to unlock battle");
        Link(Move(pick, Zone.SpellZone), DoubleAttack * 16);
        Check(Pick(HintMsg.Destroy, fusion, duel.Fields[1].MonsterZone[0], trap,
            bot.SpellZone[5], duel.Fields[1].MonsterZone[1]) == trap, "Destroy the offered lock after searching Double Attack");
        Resolve();
    }

    // The turn-six Draw Phase in tuned12. Called is legal, but letting
    // Qixing banish it for 1200 ends the duel before Maxx "C" resolves.
    private static void CalledAtLowLife(string state, int life)
    {
        Start(6, Suijin, HeroLives, Riryoku);
        ClientCard called = Move(Offer(Called), Zone.SpellZone, 1);
        called.Position = (int)CardPosition.FaceDownDefence;
        Opponent(Chixiao, Zone.MonsterZone);
        if (state != "spell" && state != "monster")
        {
            duel.Phase = DuelPhase.Draw;
            ai.OnNewPhase();
        }
        QixingHistory(state);
        bot.LifePoints = life;
        ClientCard other = Opponent(MoYe, Zone.Grave);
        bool ash = state == "Ash";
        ClientCard[] choices = ash ? new[] { called, Move(Offer(Ash), Zone.Hand) } : new[] { called };
        ClientCard maxx = Opponent(23434538, Zone.Hand);
        Link(maxx);
        Move(maxx, Zone.Grave);
        int response = ai.OnSelectChain(choices, new int[choices.Length], new bool[choices.Length]);
        bool safe = life > 1200 || state == "disabled" || state == "spell";
        Check(response == (safe ? 0 : ash ? 1 : -1), "Answer Maxx C at " + life + " LP (Qixing " + state + ")");
        if (!safe)
        {
            Check(!ai.HaveSelectedCards(), "Declining Called leaves no target queued");
            return;
        }
        called.Position = (int)CardPosition.FaceUpAttack;
        Link(called);
        Check(Pick(HintMsg.Remove, other, maxx) == maxx, "Safe Called targets the actual Maxx C in the Graveyard");
    }

    private static void QixingSpellCost(int life)
    {
        ClientCard trap = SetImperm();
        Opponent(Qixing, Zone.MonsterZone, 1);
        Link(Opponent(MoYe, Zone.MonsterZone), MoYe * 16);
        bot.LifePoints = life;
        int choice = ai.OnSelectChain(new[] { trap }, new[] { 0 }, new bool[1]);
        Check(choice == (life > 1200 ? 0 : -1) && (life > 1200 || !ai.HaveSelectedCards()),
            "Check the burn before flipping Impermanence against Mo Ye at " + life + " LP");

        Start(2, Pot);
        QixingHistory("fresh");
        bot.LifePoints = life;
        Menu();
        Activate(Hand(Pot));
        Choose(life > 1200 ? Action.Activate : Action.ToEndPhase, 0, "Check burn before Pot of Greed at " + life + " LP");

        Start(2, Riryoku);
        QixingHistory("fresh");
        bot.LifePoints = life;
        Move(Extra(Combined), Zone.MonsterZone);
        Menu();
        Activate(Hand(Riryoku), Riryoku * 16);
        Choose(life > 1200 ? Action.Activate : Action.ToBattlePhase, 0, "Check burn before Riryoku at " + life + " LP");

        Start(2, Sanga, Kazejin);
        QixingHistory("fresh");
        bot.LifePoints = life;
        ClientCard spell = Move(Offer(DoubleAttack), Zone.Grave);
        Menu();
        Activate(spell, DoubleAttack * 16 + 1);
        Choose(Action.Activate, 0, "A graveyard effect cannot expose the spell to Qixing at " + life + " LP");
    }

    // Magnamhut can remove Sanga after Prisma pays its cost. Prisma
    // still copies the stored name unless another link negates the effect.
    private static void InterruptedPrisma(int recovery, bool negate, bool reverse, bool bystial)
    {
        const int magnamhut = 33854624, crow = 24508238, droll = 94145021;
        bool search = recovery == DoubleAttack;
        Start(search || recovery == Tank ? 3 : 1, Prisma, Kazejin, Suijin);
        ClientCard followup = null;
        if (recovery == Wall) followup = Move(Offer(Wall), Zone.SpellZone, 5);
        if (recovery == Tank) followup = Move(Offer(Tank), Zone.MonsterZone, 1);
        if (search)
        {
            followup = Move(Offer(DoubleAttack), Zone.Grave);
            Move(Offer(Kazejin), Zone.Removed);
            // After Pot resolved, Droll barred searches from the Deck. A
            // banished monster may still be returned to hand.
            ClientCard pot = Move(Offer(Pot), Zone.SpellZone);
            Link(pot);
            duel.SolvingChainIndex = 1;
            Move(Offer(Ash), Zone.Hand);
            Move(Offer(Imperm), Zone.Hand);
            Resolve();
            Move(pot, Zone.Grave);
            ClientCard bird = Opponent(droll, Zone.Hand);
            Link(bird);
            Move(bird, Zone.Grave);
            Resolve();
        }
        ClientCard prisma = Move(Hand(Prisma), Zone.MonsterZone);
        Menu();
        Activate(prisma, Prisma * 16);
        Choose(Action.Activate, 0, "Use Prisma with Kazejin and Suijin in hand");
        Link(prisma, Prisma * 16);
        Check(Pick(HintMsg.Confirm, Extra(WindWater), Extra(Combined)) == Extra(Combined),
            "Reveal Combined before paying Sanga");
        ClientCard cost = Offer(Sanga);
        ClientCard[] costs = search ? new[] { Offer(Suijin), cost } : new[] { Offer(Suijin), cost, Offer(Kazejin) };
        if (reverse) Array.Reverse(costs);
        Check(Pick(HintMsg.ToGrave, costs) == cost, "Pay Sanga as Prisma's activation cost");
        Move(cost, Zone.Grave);
        ClientCard trap = null;
        if (negate)
        {
            trap = Opponent(Imperm, Zone.SpellZone);
            Link(trap);
            duel.CurrentChainInfo.Last().Targets.Add(prisma);
        }
        ClientCard removal = Opponent(bystial ? magnamhut : crow, Zone.Hand);
        Link(removal, bystial ? 0 : crow * 16);
        if (!bystial) Move(removal, Zone.Grave);
        duel.CurrentChainInfo.Last().Targets.Add(cost);
        duel.SolvingChainIndex = duel.CurrentChain.Count;
        Move(cost, Zone.Removed);
        if (bystial) Move(removal, Zone.MonsterZone).IsSpecialSummoned = true;
        ai.OnChainSolved(duel.SolvingChainIndex);
        if (negate)
        {
            duel.SolvingChainIndex = 2;
            duel.NegatedChainIndexList.Add(1);
            Update(prisma, Query.Status, 1);
            ai.OnChainSolved(2);
        }
        else Update(prisma, Query.Alias, Sanga);
        Resolve();
        if (trap != null) Move(trap, Zone.Grave);

        Menu();
        if (!negate)
        {
            Special(Extra(Combined));
            Choose(Action.SpSummon, 0, removal.Name + " alone leaves Prisma's copied Sanga live");
            Materials(HintMsg.FusionMaterial, new[] { prisma, Hand(Suijin), Hand(Kazejin) }, Hand(Kazejin), Hand(Suijin), prisma);
            return;
        }
        if (followup == null)
        {
            Choose(Action.ToEndPhase, 0, "With no recovery offered, stop after Impermanence and " + removal.Name);
            return;
        }
        Activate(followup, recovery * 16 + 1);
        Choose(Action.Activate, 0, "After Impermanence and " + removal.Name + " use " + followup.Name + " for Sanga");
        Link(followup, recovery * 16 + 1);
        if (search) Move(followup, Zone.Removed);
        duel.SolvingChainIndex = 1;
        ClientCard[] choices = search
            ? new[] { bot.Banished.First(c => c.Id == Kazejin), cost }
            : new[] { Offer(Sanga), Hand(Kazejin), Hand(Suijin), Offer(Kazejin), Offer(Suijin), cost };
        if (reverse) Array.Reverse(choices);
        Check(Pick(search ? HintMsg.AddToHand : HintMsg.ToField, choices) == cost,
            search ? "Under Droll return banished Sanga ahead of the spare Kazejin" : "Place the exact Sanga banished by " + removal.Name);
        Move(cost, search ? Zone.Hand : Zone.SpellZone);
        Resolve();
        Menu();
        Special(Extra(Combined));
        Choose(Action.SpSummon, 0, "Recovered Sanga restores the third name without using the disabled Prisma");
        Materials(HintMsg.FusionMaterial, new[] { cost, Hand(Suijin), Hand(Kazejin) }, Hand(Kazejin), Hand(Suijin), cost);
    }

    // The opposing set card has no public identity until it flips. In the
    // hold opening, three reserve names can protect Wall before it is played.
    private static void WallExposure(string state, bool reverse)
    {
        Start(2, Wall, Sanga, Kazejin, Suijin);
        if (state == "hold")
        {
            Move(Offer(DarkGuardian), Zone.Hand);
            Move(Offer(DarkElement), Zone.Hand);
        }
        ClientCard unknown = state == "clear" ? null : Opponent(0, Zone.SpellZone, reverse ? 4 : 0);
        if (state == "negated") Opponent(82732705, Zone.SpellZone, 2); // Skill Drain
        if (state == "Qixing") Opponent(Qixing, Zone.MonsterZone);
        if (state == "protected") Move(Extra(Combined), Zone.MonsterZone);
        bool duo = state == "duo" || state == "lethal";
        ClientCard wind = Hand(Kazejin);
        ClientCard prisma = null;
        if (duo)
        {
            prisma = Move(Offer(Prisma), Zone.MonsterZone);
            wind = Move(Offer(Kazejin), Zone.Grave);
            Update(prisma, Query.Alias, Kazejin);
            if (state == "duo") Move(Offer(Foolish), Zone.Hand);
            else
            {
                bot.LifePoints = 4000;
                Move(Offer(Sanga), Zone.SpellZone);
            }
        }
        if (state == "field" || state == "pair" || state == "opposing monster")
            Move(Hand(Suijin), Zone.SpellZone);
        if (state == "pair") Move(Offer(Kazejin), Zone.SpellZone, 1);
        if (state == "opposing monster") Opponent(Manju, Zone.MonsterZone);
        if (state == "short") Move(Hand(Suijin), Zone.Removed);
        Menu();
        if (state != "short" && state != "unavailable") Special(Extra(Combined));
        if (state == "pair") Special(Extra(WindWater));
        if (state == "lethal") Special(Extra(ThunderWind));
        if (state == "duo" && reverse) Activate(Hand(Foolish));
        Activate(Hand(Wall));
        if (state == "duo" && !reverse) Activate(Hand(Foolish));
        if (state == "field")
        {
            Choose(Action.SpSummon, 0, "One placed name completes Combined without breaking a field pair");
            ClientCard[] costs = { Hand(Sanga), bot.SpellZone[0], Hand(Kazejin) };
            Materials(HintMsg.FusionMaterial, costs, costs);
            return;
        }
        if (state != "hold" && state != "duo")
        {
            Choose(Action.Activate, 0, "Keep Wall first when early protection is unsuitable (" + state + ")");
            if (state == "lethal")
            {
                Move(Hand(Wall), Zone.SpellZone, 5);
                Menu();
                Special(Extra(Combined), Extra(ThunderWind));
                Choose(Action.SpSummon, 1, "Preserve the live Thunder and Wind finish");
            }
            return;
        }
        Choose(Action.SpSummon, 0, "Protect Wall with the offered Combined before revealing the set card (" + state + ")");
        ClientCard[] pieces = { Hand(Sanga), wind, Hand(Suijin) };
        var offered = pieces.ToList();
        if (duo)
        {
            offered.Add(prisma);
            offered.Add(Hand(Kazejin));
        }
        if (reverse) offered.Reverse();
        Materials(HintMsg.FusionMaterial, pieces, offered.ToArray());
        foreach (ClientCard piece in pieces) Move(piece, Zone.Removed);
        ClientCard boss = Move(Extra(Combined), Zone.MonsterZone, 1);
        boss.IsSpecialSummoned = true;
        Menu();
        if (duo) Activate(Hand(Foolish));
        else Special(Hand(DarkGuardian));
        Activate(Hand(Wall));
        Choose(Action.Activate, duo ? 1 : 0, "Commit Wall once Combined can protect it");
        ClientCard wall = Move(Hand(Wall), Zone.SpellZone, 5);
        Link(wall);
        unknown.SetId(5318639); // Mystical Space Typhoon is now public.
        unknown.Position = (int)CardPosition.FaceUpAttack;
        Update(unknown, Query.Type, unknown.Data.Type);
        Link(unknown);
        duel.CurrentChainInfo.Last().Targets.Add(wall);
        duel.ChainTargets.Add(wall);
        duel.LastChainTargets.Add(wall);
        Check(ai.OnSelectChain(new[] { boss }, new[] { Combined * 16 }, new[] { false }) == 0
            && !ai.HaveSelectedCards(), "Use Combined on the Quick-Play targeting Wall");
        Link(boss, Combined * 16);
        duel.SolvingChainIndex = 3;
        duel.NegatedChainIndexList.Add(2);
        Move(unknown, Zone.Grave);
        ai.OnChainSolved(3);
        duel.SolvingChainIndex = 2;
        ai.OnChainSolved(2);
        Resolve();
        Menu();
        Activate(wall, Wall * 16 + 1);
        Choose(Action.Activate, 0, "Wall survived and can place a piece");
        Link(wall, Wall * 16 + 1);
        duel.SolvingChainIndex = 1;
        ClientCard deckWind = duo ? null : Offer(Kazejin);
        var choices = new List<ClientCard> { Offer(Suijin), Offer(Sanga), pieces[0], pieces[1], pieces[2] };
        choices.Add(duo ? Hand(Kazejin) : deckWind);
        if (reverse) choices.Reverse();
        ClientCard placed = Pick(HintMsg.ToField, choices.ToArray());
        Check(placed == (duo ? pieces[2] : deckWind), duo ? "Recover banished Suijin for Prisma's Kazejin"
            : "Preserve the banished trio for Dark Guardian by placing the Deck copy");
        Move(placed, Zone.SpellZone);
        Resolve();
        Menu();
        Special(duo ? Extra(WindWater) : Hand(DarkGuardian));
        Choose(Action.SpSummon, 0, "Follow protected placement with the offered second Guardian");
        if (duo) Materials(HintMsg.FusionMaterial, new[] { placed, prisma }, prisma, placed);
        else Materials(HintMsg.ToDeck, pieces, pieces);
    }

    private static void RetryRemovedWall()
    {
        Start(2, Wall, Wall, Tank, Sanga, Prey, DoubleAttack);
        ClientCard set = Opponent(0, Zone.SpellZone);
        ClientCard[] walls = bot.Hand.Where(c => c.Id == Wall).ToArray();
        Menu().SummonableCards.Add(Hand(Tank));
        Activate(walls[0]);
        Activate(walls[1]);
        Choose(Action.Activate, 0, "Without Combined, start the Wall and Tank line");
        Link(Move(walls[0], Zone.SpellZone, 5));
        set.SetId(5318639);
        set.Position = (int)CardPosition.FaceUpAttack;
        Update(set, Query.Type, set.Data.Type);
        Link(set);
        duel.CurrentChainInfo.Last().Targets.Add(walls[0]);
        duel.SolvingChainIndex = 2;
        Move(walls[0], Zone.Grave);
        ai.OnChainSolved(2);
        Resolve();
        Move(set, Zone.Grave);
        Menu().SummonableCards.Add(Hand(Tank));
        Activate(walls[1]);
        Choose(Action.Activate, 0, "After Typhoon removes the first Wall, activate the second copy");
        Link(Move(walls[1], Zone.SpellZone, 5));
        Resolve();
        Menu().SummonableCards.Add(Hand(Tank));
        Activate(walls[1], Wall * 16 + 1);
        Choose(Action.Activate, 0, "The fresh Wall still owns a placement effect");
    }

    // Mirrorjade chooses the banished monster during resolution. It gives
    // Combined no targeting response, so protect the summon while Imperm is
    // still available from hand. Only public Extra Deck counts are known.
    private static void MirrorjadeOpening(string state, bool reverse)
    {
        const int mirrorjade = 44146295;
        bool normal = state == "normal" || state == "locked" || state == "Chixiao";
        if (normal) Start(2, Tank, Imperm);
        else if (state == "no summon") Start(2, Wall, Imperm);
        else Start(2, Sanga, Kazejin, Suijin, Wall, DarkGuardian, Imperm);
        ClientCard ice = Opponent(mirrorjade, Zone.MonsterZone, 1);
        ClientCard other = Opponent(state == "Qixing" ? Qixing : state == "Chixiao" ? Chixiao : Manju, Zone.MonsterZone);
        if (state == "Chixiao") Opponent(MoYe, Zone.Grave);
        if (state == "disabled") Update(ice, Query.Status, 1);
        if (state == "locked") Opponent(30459350, Zone.SpellZone); // Imperial Iron Wall
        else if (state == "set" || state == "Qixing" || state == "Chixiao") Opponent(0, Zone.SpellZone);
        if (state != "empty Extra") Opponent(0, Zone.Extra);

        bool previous = state == "previous" || state == "previous negated" || state == "expired";
        if (previous || state == "used" || state == "negated" || state == "fresh copy" || state == "returned")
        {
            if (previous)
            {
                duel.Turn = 1;
                duel.Player = 1;
                ai.OnNewTurn();
                ai.OnNewPhase();
            }
            ClientCard victim = Opponent(Warwolf, Zone.MonsterZone, 2);
            ClientCard cost = Opponent(0, Zone.Extra, 1);
            Link(ice, mirrorjade * 16);
            cost.SetId(87746184); // Albion is revealed as it is paid.
            Update(cost, Query.Type, cost.Data.Type);
            Move(cost, Zone.Grave);
            duel.SolvingChainIndex = 1;
            if (state == "negated" || state == "previous negated")
                duel.NegatedChainIndexList.Add(1);
            else Move(victim, Zone.Removed);
            Resolve();
            if (state == "fresh copy" || state == "returned")
            {
                Move(ice, Zone.Grave);
                ice = state == "returned" ? Move(ice, Zone.MonsterZone, 1) : Opponent(mirrorjade, Zone.MonsterZone, 1);
            }
            if (previous)
            {
                int stop = state == "expired" ? 4 : 2;
                while (duel.Turn < stop)
                {
                    duel.Turn++;
                    duel.Player = 1 - duel.Player;
                    ai.OnNewTurn();
                    ai.OnNewPhase();
                }
            }
        }

        Menu();
        if (reverse) Activate(Hand(Imperm));
        if (normal) duel.MainPhase.SummonableCards.Add(Hand(Tank));
        else
        {
            Activate(Hand(Wall));
            if (state != "no summon") Special(Hand(DarkGuardian), Extra(Combined));
        }
        if (!reverse) Activate(Hand(Imperm));
        bool wait = state == "set" || state == "no summon" || state == "disabled" || state == "empty Extra"
            || state == "locked" || state == "previous" || state == "used" || state == "negated";
        if (!wait)
        {
            ClientCard target = state == "Qixing" || state == "Chixiao" ? other : ice;
            HandImperm(target, reverse ? new[] { ice, other } : new[] { other, ice });
            Menu();
            if (normal) duel.MainPhase.SummonableCards.Add(Hand(Tank));
            else
            {
                Activate(Hand(Wall));
                Special(Hand(DarkGuardian), Extra(Combined));
            }
        }
        if (normal) Choose(Action.Summon, 0, "Take the normal summon after checking Mirrorjade (" + state + ")");
        else if (state == "set" || state == "Qixing")
            Choose(Action.SpSummon, 1, "Protect Wall against an unknown set response (" + state + ")");
        else Choose(Action.Activate, wait && reverse ? 1 : 0,
            "Play Wall with no opposing set card after checking Mirrorjade (" + state + ")");
    }

    // The four matched Albaz hands that regressed when the bot tried to
    // preempt Mirrorjade despite the opponent's remaining set responses.
    private static void MirrorjadeBackrow(string state, bool reverse)
    {
        if (state == "impHero") Start(2, HeroLives, Wall, Prey, Ghoul, Called, Imperm);
        else if (state == "impPair") Start(2, Wall, Tank, Ghoul, Prey, DoubleAttack, Imperm);
        else if (state == "impWall") Start(2, Sanga, Kazejin, Suijin, Wall, Wall, Imperm);
        else Start(2, Sanga, Kazejin, Suijin, Prey, DarkElement, Imperm);
        Opponent(44146295, Zone.MonsterZone);
        Opponent(0, Zone.SpellZone, reverse ? 4 : 0);
        Opponent(0, Zone.Extra);
        Opponent(36577931, Zone.Grave); // Despian Tragedy
        Menu();
        if (reverse) Activate(Hand(Imperm));
        if (state == "impHero" || state == "impPair")
        {
            if (state == "impHero")
            {
                Activate(Hand(HeroLives));
                Activate(Hand(Called));
            }
            else duel.MainPhase.SummonableCards.Add(Hand(Tank));
            Activate(Hand(Ghoul), Ghoul * 16);
        }
        else Special(Extra(Combined));
        foreach (ClientCard wall in bot.Hand.Where(c => c.Id == Wall)) Activate(wall);
        if (!reverse) Activate(Hand(Imperm));
        bool special = state == "impWall" || state == "impBare";
        Choose(special ? Action.SpSummon : Action.Activate, !special && reverse ? 1 : 0,
            "Preserve the starter instead of preempting Mirrorjade into a set response (" + state + ")");
    }

    // A second way to protect Wall is to complete the reserve with Foolish
    // Burial first. A negated spell pays no monster and grants no summon.
    private static void BurialBeforeWall(int missing, string state, bool reverse)
    {
        Start(2, Wall, Foolish, Prey, state == "dark" ? DarkElement : DoubleAttack);
        int[] names = new[] { Sanga, Kazejin, Suijin }.Where(id => id != missing).ToArray();
        ClientCard first = Move(Offer(names[0]), Zone.Hand);
        ClientCard second = Move(Offer(state == "duplicate" ? names[0] : names[1]),
            state == "grave" ? Zone.Grave : Zone.Hand);
        if (state != "clear") Opponent(0, Zone.SpellZone);
        if (state == "Qixing") Opponent(Qixing, Zone.MonsterZone);
        if (state == "field") Move(Offer(names[0]), Zone.SpellZone);
        if (state == "locked") Opponent(30459350, Zone.SpellZone, 1);
        if (state == "Macro") Opponent(30241314, Zone.SpellZone, 1);
        if (state == "no copy")
        {
            Move(Offer(missing), Zone.Removed);
            Move(Offer(missing), Zone.Removed);
        }
        ClientCard backup = state == "retry" ? Move(Offer(Foolish), Zone.Hand) : null;
        Menu();
        if (reverse) Activate(Hand(Wall));
        Activate(Hand(Foolish));
        if (backup != null) Activate(backup);
        if (!reverse) Activate(Hand(Wall));
        if (state != "open" && state != "grave" && state != "retry" && state != "Ash")
        {
            Choose(Action.Activate, reverse ? 0 : 1, "Keep Wall first when early Burial is unsuitable (" + state + ")");
            if (state != "dark") return;
            // A destroyed Wall does not invalidate the Dark Element route.
            Move(Hand(Wall), Zone.Grave);
            Menu();
            Activate(Hand(Foolish));
            Choose(Action.Activate, 0, "Enable the held Dark Element with Foolish Burial");
            Link(Move(Hand(Foolish), Zone.SpellZone));
            duel.SolvingChainIndex = 1;
            ClientCard dark = Offer(DarkGuardian);
            Check(Pick(HintMsg.ToGrave, Offer(missing), dark, Offer(names[0])) == dark,
                "Preserve the Dark Guardian dump when Dark Element is already held");
            Move(dark, Zone.Grave);
            Resolve();
            return;
        }
        Choose(Action.Activate, reverse ? 1 : 0, "Send the missing name before exposing Wall (" + state + ")");
        ClientCard spell = Move(Hand(Foolish), Zone.SpellZone, 1);
        Link(spell);
        if (state == "Ash" || state == "retry")
        {
            Link(Opponent(Ash, Zone.Grave));
            duel.SolvingChainIndex = 2;
            duel.NegatedChainIndexList.Add(1);
            ai.OnChainSolved(2);
            Resolve();
            Move(spell, Zone.Grave);
            Menu();
            Activate(Hand(Wall));
            if (backup == null)
            {
                Choose(Action.Activate, 0, "Use Wall after Ash denies the only Burial");
                return;
            }
            Activate(backup);
            Choose(Action.Activate, 1, "Retry using the remaining offered Burial after Ash");
            spell = Move(backup, Zone.SpellZone, 1);
            Link(spell);
        }
        duel.SolvingChainIndex = 1;
        ClientCard cost = Offer(missing);
        ClientCard[] choices = { Offer(DarkGuardian), Offer(names[1]), cost, Offer(names[0]) };
        if (reverse) Array.Reverse(choices);
        Check(Pick(HintMsg.ToGrave, choices) == cost, "Send the exact missing name from the offered Deck monsters");
        Move(cost, Zone.Grave);
        Resolve();
        Move(spell, Zone.Grave);
        Menu();
        Activate(Hand(Wall));
        Special(Extra(Combined));
        Choose(Action.SpSummon, 0, "After Burial resolves, protect Wall with the newly offered Combined");
        Materials(HintMsg.FusionMaterial, new[] { first, second, cost }, second, cost, first);
    }

    // Mirrorjade registers its End Phase destruction when the leave-field
    // effect resolves. Called must banish that copy while the link is live.
    private static void MirrorjadeWipe(string state, bool reverse)
    {
        const int mirrorjade = 44146295, tragedy = 36577931;
        Start(2, Called);
        bool pending = state == "float";
        ClientCard boss = null;
        if (pending)
        {
            boss = Move(Extra(Combined), Zone.MonsterZone);
            boss.IsSpecialSummoned = true;
            Move(boss, Zone.Removed);
            Check(ai.OnSelectChain(new[] { boss }, new[] { Combined * 16 + 1 }, new[] { false }) == 0,
                "Accept Combined's pending leave-field effect before the opponent's trigger");
            Link(boss, Combined * 16 + 1);
        }
        else if (state != "empty") Move(Offer(Tank), Zone.MonsterZone);

        bool protect = pending || state == "tank" || state == "covered";
        ClientCard duplicate = protect ? Opponent(mirrorjade, Zone.Grave) : null;
        ClientCard other = Opponent(tragedy, Zone.Grave);
        ClientCard ice = Opponent(mirrorjade, Zone.MonsterZone);
        if (state == "field")
        {
            Link(ice, mirrorjade * 16);
            Opponent(87746184, Zone.Grave);
        }
        else
        {
            Move(ice, state == "banished" ? Zone.Removed : Zone.Grave);
            Link(ice, mirrorjade * 16 + 1);
        }
        if (state == "late") Resolve();
        if (state == "covered") Link(other, tragedy * 16);
        if (state == "moved")
        {
            // Fairy Tail - Snow banishes seven cards, including Mirrorjade,
            // as its activation cost before the next response is requested.
            ClientCard snow = Opponent(55623480, Zone.Grave);
            Link(snow, 55623480 * 16 + 1);
            Move(ice, Zone.Removed);
            foreach (int id in new[] { Sanga, Suijin, Kazejin, Wall, Pot, Foolish })
                Move(Opponent(id, Zone.Grave), Zone.Removed);
        }
        ClientCard called = Hand(Called);
        int response = ai.OnSelectChain(new[] { called }, new[] { 0 }, new bool[1]);
        if (!protect)
        {
            Check(response == -1 && !ai.HaveSelectedCards(), "Hold Called outside the live Mirrorjade wipe window (" + state + ")");
            return;
        }
        Check(response == 0, "Answer the live Mirrorjade wipe before it resolves (" + state + ")");
        Link(Move(called, Zone.SpellZone));
        ClientCard[] targets = { duplicate, other, ice };
        if (reverse) Array.Reverse(targets);
        Check(Pick(HintMsg.Remove, targets) == ice, "Banish the actual activating Mirrorjade among duplicate copies");
        duel.CurrentChainInfo.Last().Targets.Add(ice);
        duel.SolvingChainIndex = duel.CurrentChain.Count;
        Move(ice, Zone.Removed);
        duel.NegatedChainIndexList.Add(pending ? 2 : 1);
        ai.OnChainSolved(duel.SolvingChainIndex);
        if (duel.CurrentChain.Count == 3)
        {
            duel.SolvingChainIndex = 2;
            ai.OnChainSolved(2);
        }
        if (pending)
        {
            duel.SolvingChainIndex = 1;
            ClientCard pair = Extra(WindWater);
            Check(Pick(HintMsg.SpSummon, Extra(ThunderWind), pair, Extra(WaterThunder)) == pair,
                "Combined still owns its summon after Called resolves at chain link three");
            Move(pair, Zone.MonsterZone);
        }
        Resolve();
        Move(called, Zone.Grave);
        if (!pending) return;
        ClientCard red = Opponent(82738008, Zone.SpellZone);
        Link(red);
        duel.CurrentChainInfo.Last().Targets.Add(other);
        Check(ai.OnSelectChain(new[] { bot.MonsterZone[0] }, new[] { WindWater * 16 + 1 }, new bool[1]) == 0
            && !ai.HaveSelectedCards(), "The new Wind and Water can still answer Branded in Red");
    }

    // With no opposing monster for Tank to destroy, the third name supplied
    // by Tank can pay for Combined before exposing Wall to a set response.
    private static void TankBeforeWall(int missing, string state, bool reverse)
    {
        int[] names = new[] { Sanga, Kazejin, Suijin }.Where(id => id != missing).ToArray();
        Start(2, Wall, names[0], names[1], Tank, Prey, DoubleAttack);
        if (state != "clear") Opponent(0, Zone.SpellZone, reverse ? 4 : 0);
        if (state == "monster") Opponent(Manju, Zone.MonsterZone);
        if (state == "locked") Opponent(30459350, Zone.SpellZone, 1);
        if (state == "lethal") bot.LifePoints = 4000;
        ClientCard recovered = null;
        if (state == "removed" || state == "unavailable")
        {
            recovered = Move(Offer(missing), Zone.Removed);
            Move(Offer(missing), Zone.Removed).Position = (int)CardPosition.FaceDownDefence;
            if (state == "unavailable") recovered.Position = (int)CardPosition.FaceDownDefence;
        }
        Menu();
        Activate(Hand(Wall));
        duel.MainPhase.SummonableCards.Add(Hand(Tank));
        if (state == "clear" || state == "monster" || state == "locked" || state == "unavailable" || state == "lethal")
        {
            Choose(Action.Activate, 0, "Keep Wall first for Tank when protection is unavailable or competes (" + state + ")");
            return;
        }
        Choose(Action.Summon, 0, "Use Tank to supply a third name before risking Wall (" + state + ")");
        ClientCard tank = Move(Hand(Tank), Zone.MonsterZone);
        Menu();
        if (reverse) Activate(Hand(Wall));
        Activate(tank, Tank * 16 + 1);
        if (!reverse) Activate(Hand(Wall));
        Choose(Action.Activate, reverse ? 1 : 0, "Resolve the offered Tank placement before Wall");
        Link(tank, Tank * 16 + 1);
        if (state == "Veiler")
        {
            Link(Opponent(97268402, Zone.Grave));
            duel.CurrentChainInfo.Last().Targets.Add(tank);
            duel.SolvingChainIndex = 2;
            duel.NegatedChainIndexList.Add(1);
            Update(tank, Query.Status, 1);
            ai.OnChainSolved(2);
            Resolve();
            Menu();
            Activate(Hand(Wall));
            Choose(Action.Activate, 0, "After Veiler stops Tank, take the remaining Wall placement route");
            return;
        }
        duel.SolvingChainIndex = 1;
        ClientCard piece = recovered ?? Offer(missing);
        ClientCard[] choices = { Hand(names[1]), Offer(names[0]), piece, Offer(names[1]), Hand(names[0]) };
        if (reverse) Array.Reverse(choices);
        Check(Pick(HintMsg.ToField, choices) == piece, "Tank places the exact missing name from " + piece.Location);
        Move(piece, Zone.SpellZone);
        Resolve();
        Menu();
        Activate(Hand(Wall));
        Special(Extra(Combined));
        Choose(Action.SpSummon, 0, "Pay the one Spell Zone name for Combined before Wall");
        ClientCard[] costs = { Hand(names[1]), piece, Hand(names[0]) };
        Materials(HintMsg.FusionMaterial, costs, costs);
        foreach (ClientCard cost in costs) Move(cost, Zone.Removed);
        Move(Extra(Combined), Zone.MonsterZone, 1);
        Menu();
        Activate(Hand(Wall));
        Choose(Action.Activate, 0, "Use the available Wall after the protected summon");
    }

    private static void DeploymentBeforeWall(int missing, string state, bool reverse)
    {
        int[] names = new[] { Sanga, Kazejin, Suijin }.Where(id => id != missing).ToArray();
        Start(2, Wall, names[0], names[1], Deployment, Prey, DoubleAttack);
        if (state != "clear") Opponent(0, Zone.SpellZone, reverse ? 4 : 0);
        if (state == "monster") Opponent(Manju, Zone.MonsterZone);
        if (state == "lethal") bot.LifePoints = 4000;
        if (state == "removed")
        {
            Move(Offer(missing), Zone.Removed);
            Move(Offer(missing), Zone.Removed);
        }
        if (state == "Prisma")
        {
            // The paid card was banished before Prisma copied its name.
            Move(Offer(missing), Zone.Removed);
            Update(Move(Offer(Prisma), Zone.MonsterZone), Query.Alias, missing);
        }
        Menu();
        if (state == "Tank") duel.MainPhase.SummonableCards.Add(Move(Offer(Tank), Zone.Hand));
        if (state == "Burial") Activate(Move(Offer(Foolish), Zone.Hand));
        if (state == "Prisma") Special(Extra(Combined));
        if (reverse) Activate(Hand(Wall));
        if (state != "no offer") Activate(Hand(Deployment));
        if (!reverse) Activate(Hand(Wall));
        if (state == "Tank" || state == "Burial")
        {
            Choose(state == "Tank" ? Action.Summon : Action.Activate, 0,
                "Preserve the competing " + state + " route before Deployment");
            return;
        }
        if (state != "open" && state != "Ash")
        {
            Choose(Action.Activate, reverse || state == "no offer" ? 0 : 1,
                "Keep Wall first when Deployment cannot safely supply the missing monster (" + state + ")");
            return;
        }
        Choose(Action.Activate, reverse ? 1 : 0, "Use Deployment before exposing Wall");
        ClientCard spell = Move(Hand(Deployment), Zone.SpellZone);
        Link(spell);
        if (state == "Ash")
        {
            Link(Opponent(Ash, Zone.Grave));
            duel.SolvingChainIndex = 2;
            duel.NegatedChainIndexList.Add(1);
            ai.OnChainSolved(2);
            Resolve();
            Move(spell, Zone.Grave);
            Menu();
            Activate(Hand(Wall));
            Choose(Action.Activate, 0, "Reconsider Wall when Deployment supplied no monster");
            return;
        }
        duel.SolvingChainIndex = 1;
        Check(Pick(HintMsg.Confirm, Extra(WaterThunder), Extra(Combined), Extra(ThunderWind)) == Extra(Combined),
            "Reveal the Fusion naming all three pieces");
        ClientCard piece = Offer(missing);
        ClientCard[] choices = { Hand(names[1]), Offer(names[0]), piece, Offer(names[1]), Hand(names[0]) };
        if (reverse) Array.Reverse(choices);
        Check(Pick(HintMsg.SpSummon, choices) == piece, "Deploy the third name directly from the Deck");
        Move(piece, Zone.MonsterZone);
        piece.IsSpecialSummoned = true;
        Resolve();
        Move(spell, Zone.Grave);
        Menu();
        Activate(Hand(Wall));
        Special(Extra(Combined));
        Choose(Action.SpSummon, 0, "Use the deployed monster with the two reserve names before Wall");
        ClientCard[] costs = { Hand(names[0]), piece, Hand(names[1]) };
        Materials(HintMsg.FusionMaterial, costs, costs);
        foreach (ClientCard cost in costs) Move(cost, Zone.Removed);
        Move(Extra(Combined), Zone.MonsterZone);
        Menu();
        Activate(Hand(Wall));
        Choose(Action.Activate, 0, "Commit Wall once Combined protects the activation");
    }

    // In impPair the opponent can recycle a destroyed Mirrorjade through
    // Branded in Red before a Guardian reaches play. Wait for Combined to
    // enter play and let its leave-field trigger provide Wind and Water.
    private static void TankMirrorjade(string state, bool reverse)
    {
        const int mirrorjade = 44146295;
        Start(2, Tank, DoubleAttack);
        if (state == "no spell") Move(Hand(DoubleAttack), Zone.Removed);
        ClientCard tragedy = Opponent(36577931, Zone.Grave);
        ClientCard ice = Opponent(state == "hidden" ? 0 : mirrorjade, Zone.MonsterZone);
        ice.IsSpecialSummoned = true;
        if (state != "clear") Opponent(0, Zone.SpellZone);
        if (state != "empty Extra") Opponent(0, Zone.Extra);
        if (state == "disabled") Update(ice, Query.Status, 1);
        if (state == "second") Opponent(Manju, Zone.MonsterZone, 1);
        if (state == "Gravity Bind") Opponent(85742772, Zone.SpellZone, 1);
        if (state == "locked") Opponent(30459350, Zone.SpellZone, 1);
        if (state == "spent")
        {
            ClientCard victim = Opponent(Manju, Zone.MonsterZone, 1);
            Link(ice, mirrorjade * 16);
            Opponent(87746184, Zone.Grave);
            duel.SolvingChainIndex = 1;
            Move(victim, Zone.Removed);
            Resolve();
        }
        Move(Offer(Wall), Zone.SpellZone, 5);
        ClientCard water = Move(Offer(Suijin), Zone.SpellZone);
        ClientCard thunder = state == "short" ? null : Move(Offer(Sanga), Zone.SpellZone, 1);
        ClientCard tank = Move(Hand(Tank), Zone.MonsterZone);
        Menu();
        if (state == "Prey")
        {
            Move(Offer(Kazejin), Zone.SpellZone, 2);
            ClientCard prey = Move(Offer(Prey), Zone.SpellZone, 4);
            Link(prey, Prey * 16);
            duel.SolvingChainIndex = 1;
            Move(prey, Zone.MonsterZone, 4);
            Update(prey, Query.Type, (int)(CardType.Normal | CardType.Trap | CardType.Monster));
            Check(ai.OnSelectYesNo(Prey * 16 + 2), "Preserve Prey's distinct optional column destruction");
            return;
        }
        Link(tank, Tank * 16 + 1);
        if (reverse)
        {
            Link(Opponent(23434538, Zone.Grave));
            duel.SolvingChainIndex = 2;
            ai.OnChainSolved(2);
        }
        duel.SolvingChainIndex = 1;
        ClientCard wind = Offer(Kazejin);
        ClientCard[] offered = { Offer(Sanga), wind, Offer(Suijin) };
        if (reverse) Array.Reverse(offered);
        ClientCard placed = Pick(HintMsg.ToField, offered);
        Check(thunder == null || placed == wind, "Tank places the third piece before considering optional removal");
        Move(placed, Zone.SpellZone, 2);
        bool use = state != "defer";
        Check(ai.OnSelectYesNo(Tank * 16 + 2) == use && !ai.HaveSelectedCards(),
            "Choose whether to destroy the opposing monster during Tank resolution (" + state + ")");
        Resolve();
        if (use) return;

        Menu();
        Special(Extra(WindWater), Extra(Combined), Extra(ThunderWind), Extra(WaterThunder));
        Choose(Action.SpSummon, 1, "Put Combined in play before challenging Mirrorjade");
        ClientCard[] pieces = { water, wind, thunder };
        Materials(HintMsg.FusionMaterial, pieces, pieces);
        foreach (ClientCard piece in pieces) Move(piece, Zone.Removed);
        ClientCard boss = Move(Extra(Combined), Zone.MonsterZone, 1);
        boss.IsSpecialSummoned = true;
        ClientCard spell = Hand(DoubleAttack);
        Check(ai.OnSelectChain(new[] { spell }, new[] { DoubleAttack * 16 }, new bool[1]) == 0,
            "With Combined on the board, use the offered Double Attack");
        Link(Move(spell, Zone.SpellZone), DoubleAttack * 16);
        Check(Pick(HintMsg.Destroy, boss, tank, ice, bot.SpellZone[5], duel.Fields[1].SpellZone[0]) == ice,
            "Force Mirrorjade's response with Double Attack");
        duel.CurrentChainInfo.Last().Targets.Add(ice);
        Link(ice, mirrorjade * 16);
        Opponent(87746184, Zone.Grave);
        duel.SolvingChainIndex = 2;
        Move(boss, Zone.Removed);
        ai.OnChainSolved(2);
        duel.SolvingChainIndex = 1;
        Move(ice, Zone.Grave);
        Resolve();
        Move(spell, Zone.Grave);
        Link(boss, Combined * 16 + 1);
        Link(ice, mirrorjade * 16 + 1);
        duel.SolvingChainIndex = 2;
        ai.OnChainSolved(2);
        duel.SolvingChainIndex = 1;
        ClientCard pair = Extra(WindWater);
        Check(Pick(HintMsg.SpSummon, Extra(ThunderWind), Extra(WaterThunder), pair) == pair,
            "When Mirrorjade banishes Combined, float into the spell negate");
        Move(pair, Zone.MonsterZone, 1);
        Resolve();
        ClientCard red = duel.Fields[1].SpellZone[0];
        red.SetId(82738008);
        red.Position = (int)CardPosition.FaceUpAttack;
        Update(red, Query.Type, red.Data.Type);
        Link(red);
        duel.CurrentChainInfo.Last().Targets.Add(tragedy);
        Check(ai.OnSelectChain(new[] { pair }, new[] { WindWater * 16 + 1 }, new bool[1]) == 0,
            "Stop Branded in Red before it can enable the next Fusion");
    }

    // If all three names are present but one is only on the field, an
    // extra hand copy can pay for Combined and leave an intact second pair.
    private static void ReservePair(int missing, int source, string state, bool reverse)
    {
        int held = missing == Kazejin ? Suijin : Kazejin;
        int outside = missing == Sanga ? Suijin : Sanga;
        int pair = missing == Sanga ? ThunderWind : WindWater;
        Start(3, outside, held);
        ClientCard first = Hand(outside);
        ClientCard second = Hand(held);
        if (state == "grave") Move(first, Zone.Grave);
        ClientCard duplicate = state == "single" ? null : Move(Offer(held), Zone.SpellZone);
        ClientCard required = Move(Offer(missing), Zone.SpellZone, 1);
        ClientCard spell = Move(Offer(source), Zone.Grave);
        if (state == "complete") Move(Offer(missing), Zone.Hand);
        if (state == "empty") Move(Offer(missing), Zone.Removed).Position = (int)CardPosition.FaceDownDefence;
        bool droll = state == "Droll" || state == "blocked";
        ClientCard banished = null;
        if (droll)
        {
            banished = Move(Offer(outside), Zone.Removed);
            ClientCard pot = Move(Offer(Pot), Zone.SpellZone, 2);
            Link(pot);
            duel.SolvingChainIndex = 1;
            Move(Offer(Ash), Zone.Hand);
            Move(Offer(Imperm), Zone.Hand);
            Resolve();
            Move(pot, Zone.Grave);
            Link(Opponent(94145021, Zone.Grave)); // Droll & Lock Bird
            Resolve();
        }
        ClientCard wanted = state == "Droll" || state == "removed" ? Move(Offer(missing), Zone.Removed) : null;
        Menu();
        int description = source == DarkElement ? 0 : source * 16 + 1;
        Activate(spell, description);
        if (state != "not offered") Special(Extra(Combined));
        if (duplicate != null) Special(Extra(pair));
        if (state == "chain")
        {
            Link(Opponent(23434538, Zone.Grave));
            Check(ai.OnSelectChain(new[] { spell }, new[] { description }, new bool[1]) == -1
                && !ai.HaveSelectedCards(), "A stale idle summon offer cannot start this plan during a chain");
            return;
        }
        if (state == "complete" || state == "empty" || state == "single" || state == "blocked"
            || state == "other pair" || state == "not offered")
        {
            Choose(Action.SpSummon, 0, "Keep the graveyard recovery when it cannot save a pair (" + state + ")");
            return;
        }
        Choose(Action.Activate, 0, "Recover before paying a field-only name for Combined (" + state + ")");
        Link(spell, description);
        Move(spell, Zone.Removed);
        if (state == "Ash")
        {
            Link(Opponent(Ash, Zone.Grave));
            duel.SolvingChainIndex = 2;
            duel.NegatedChainIndexList.Add(1);
            ai.OnChainSolved(2);
            Resolve();
            Menu();
            Special(Extra(Combined), Extra(pair));
            Choose(Action.SpSummon, 0, "After Ash negates recovery the field copy must still pay");
            Materials(HintMsg.FusionMaterial, new[] { first, second, required }, required, first, second, duplicate);
            return;
        }
        duel.SolvingChainIndex = 1;
        if (wanted == null) wanted = Offer(missing);
        ClientCard[] choices = { droll ? banished : Offer(outside), wanted };
        if (reverse) Array.Reverse(choices);
        Check(Pick(HintMsg.AddToHand, choices) == wanted, "Retrieve the complementary copy from " + wanted.Location);
        Move(wanted, Zone.Hand);
        Resolve();
        Menu();
        Special(Extra(pair), Extra(Combined));
        Choose(Action.SpSummon, 1, "Use three reserve names while keeping the pair");
        ClientCard[] costs = { first, second, wanted };
        Materials(HintMsg.FusionMaterial, costs, required, duplicate, first, second, wanted);
        foreach (ClientCard cost in costs) Move(cost, Zone.Removed);
        Move(Extra(Combined), Zone.MonsterZone);
        Menu();
        Special(Extra(pair));
        Choose(Action.SpSummon, 0, "A second Guardian is still offered after Combined");
        Materials(HintMsg.FusionMaterial, new[] { required, duplicate }, duplicate, required);
    }

    // Dark Guardian can recycle a duplicate instead of the final monster
    // Wind and Water could recover after an opposing card removes it.
    private static void LeaveMaterialForPair(int keep, string state, bool reverse)
    {
        Start(2, DarkGuardian);
        ClientCard pair = Move(Extra(state == "other" ? ThunderWind : WindWater), Zone.MonsterZone);
        pair.IsSpecialSummoned = state != "unconfirmed";
        int opposite = keep == Kazejin ? Suijin : Kazejin;
        ClientCard thunder = Move(Offer(Sanga), Zone.Removed);
        ClientCard saved = Move(Offer(keep), Zone.Removed);
        ClientCard other = Move(Offer(opposite), Zone.Removed);
        ClientCard spare = null;
        if (state != "none")
        {
            Zone zone = state == "spell" || state == "pair" ? Zone.SpellZone
                : state == "grave" ? Zone.Grave : state == "attacker" ? Zone.MonsterZone : Zone.Hand;
            spare = Move(Offer(keep), zone, 1);
        }
        var offered = new List<ClientCard> { thunder, saved, other };
        if (spare != null) offered.Add(spare);
        if (state == "pair") offered.Add(Move(Offer(opposite), Zone.SpellZone, 2));
        if (state == "trio")
        {
            offered.Add(Move(Offer(opposite), Zone.Hand));
            offered.Add(Move(Offer(Sanga), Zone.Hand));
        }
        ClientCard extra = null;
        if (state == "already safe")
        {
            extra = Move(Offer(opposite), Zone.Removed);
            offered.Add(extra);
        }
        if (reverse) offered.Reverse();
        Menu();
        Special(Hand(DarkGuardian));
        Choose(Action.SpSummon, 0, "Take the offered Dark Guardian summon (" + state + ")");
        bool preserve = state == "hand" || state == "spell" || state == "grave";
        // SelectSubGroup asks for three distinct names even when two
        // equivalent banished copies are present in the initial offer.
        var spend = new List<ClientCard> { thunder, reverse && extra != null ? extra : other, preserve ? spare : saved };
        Materials(HintMsg.ToDeck, spend.ToArray(), offered.ToArray());
        if (!preserve) return;
        foreach (ClientCard cost in spend)
        {
            remaining.Add(cost.Data);
            Move(cost, Zone.Deck);
            cost.SetId(0);
        }
        bot.SetInitialDeck(remaining);
        Move(Hand(DarkGuardian), Zone.MonsterZone, 1);
        Check(bot.Banished.Count == 1 && bot.Banished[0] == saved, "One recoverable " + saved.Name + " remains banished");
        // After the opponent's delayed destruction, Wind and Water's
        // leave-field prompt can use only the copy still banished.
        duel.Phase = DuelPhase.End;
        ai.OnNewPhase();
        Move(pair, Zone.Grave);
        Check(ai.OnSelectChain(new[] { pair }, new[] { WindWater * 16 + 2 }, new bool[1]) == 0,
            "Accept the leave-field trigger after Dark Guardian's shuffle");
        Link(pair, WindWater * 16 + 2);
        duel.SolvingChainIndex = 1;
        Check(Pick(HintMsg.SpSummon, saved) == saved, "Recover the exact copy left banished");
        Move(saved, Zone.MonsterZone);
        Resolve();
    }

    // floatSolo: after Kazejin moves to the Spell Zone, Suijin is Wind
    // and Water's only banished target. Double Attack can add a Deck copy.
    private static void PreserveRecoveryTarget(int keep, string state, bool reverse)
    {
        Start(2);
        int opposite = keep == Kazejin ? Suijin : Kazejin;
        ClientCard pair = null;
        if (state != "none")
        {
            pair = Move(Extra(state == "other" ? ThunderWind : WindWater), Zone.MonsterZone);
            pair.IsSpecialSummoned = state != "unconfirmed";
        }
        ClientCard saved = Move(Offer(keep), Zone.Removed);
        ClientCard thunder = Move(Offer(Sanga), Zone.Removed);
        Move(Offer(opposite), Zone.SpellZone);
        ClientCard second = null;
        if (state == "two" || state == "face down")
        {
            second = Move(Offer(opposite), Zone.Removed);
            if (state == "face down") second.Position = (int)CardPosition.FaceDownDefence;
        }
        if (state == "Droll")
        {
            ClientCard pot = Move(Offer(Pot), Zone.SpellZone, 2);
            Link(pot);
            duel.SolvingChainIndex = 1;
            Move(Offer(Imperm), Zone.Hand);
            Move(Offer(Ash), Zone.Hand);
            Resolve();
            Move(pot, Zone.Grave);
            Link(Opponent(94145021, Zone.Grave));
            Resolve();
        }
        if (state == "no Deck copy") Move(Offer(keep), Zone.Removed).Position = (int)CardPosition.FaceDownDefence;
        bool place = state == "Wall" || state == "hand";
        ClientCard held = state == "hand" ? Move(Offer(keep), Zone.Hand) : null;
        if (held != null) Move(Offer(Sanga), Zone.Hand);
        ClientCard source = place ? Move(Offer(Wall), Zone.SpellZone, 5) : Move(Offer(DoubleAttack), Zone.Grave);
        Menu();
        Activate(source, source.Id * 16 + 1);
        Choose(Action.Activate, 0, "Take the offered recovery effect (" + state + ")");
        Link(source, source.Id * 16 + 1);
        if (!place) Move(source, Zone.Removed);
        duel.SolvingChainIndex = 1;
        ClientCard deckCopy = null;
        var offered = new List<ClientCard> { thunder, saved };
        if (state == "two") offered.Add(second);
        if (state != "Droll")
        {
            offered.Add(held != null ? Hand(Sanga) : Offer(Sanga));
            if (second == null) offered.Add(Offer(opposite));
            if (held != null) offered.Add(held);
            else if (state != "no Deck copy")
            {
                deckCopy = Offer(keep);
                offered.Add(deckCopy);
            }
        }
        if (reverse) offered.Reverse();
        ClientCard picked = Pick(place ? HintMsg.ToField : HintMsg.AddToHand, offered.ToArray());
        bool preserve = state == "solo" || state == "Wall" || state == "face down";
        Check(picked == (preserve ? deckCopy : saved),
            "Preserve the final banished target only when the Deck can supply the same name (" + state + ")");
        Move(picked, place ? Zone.SpellZone : Zone.Hand, 1);
        Resolve();
        if (!preserve) return;
        duel.Phase = DuelPhase.End;
        ai.OnNewPhase();
        Move(pair, Zone.Grave);
        Check(ai.OnSelectChain(new[] { pair }, new[] { WindWater * 16 + 2 }, new bool[1]) == 0,
            "The original banished copy is still eligible after removal");
        Link(pair, WindWater * 16 + 2);
        duel.SolvingChainIndex = 1;
        Check(Pick(HintMsg.SpSummon, saved) == saved, "Use that exact copy for the leave-field summon");
        Move(saved, Zone.MonsterZone);
        Resolve();
    }

    // al12 and ty12 both lost Wall before the normal summon. Prisma pays
    // a name at activation, so negating its effect still leaves a material
    // for Combined if the separately offered Burial can supply the last one.
    private static void PrismaAfterWall(int held, string state, bool reverse)
    {
        Start(2, Prisma, Tank, held, Foolish, state == "dark" ? DarkElement : DarkGuardian);
        int[] missing = new[] { Sanga, Kazejin, Suijin }.Where(id => id != held).ToArray();
        Move(Offer(Ghoul), Zone.Grave);
        if (state != "no Wall lost") Move(Offer(Wall), Zone.Grave);
        if (state == "live Wall") Move(Offer(Wall), Zone.SpellZone, 5);
        if (state == "second Wall") Move(Offer(Wall), Zone.Hand);
        if (state == "no Burial") Move(Hand(Foolish), Zone.Grave);
        if (state == "Deployment") Move(Offer(Deployment), Zone.Hand);
        if (state == "no reserve") Move(Hand(held), Zone.Removed);
        if (state == "duplicate") Move(Offer(held), Zone.Hand);
        if (state == "two names") Move(Offer(missing[0]), Zone.Grave);
        if (state == "field pair")
        {
            Move(Offer(missing[0]), Zone.SpellZone);
            Move(Offer(missing[1]), Zone.SpellZone, 1);
        }
        if (state == "complete")
        {
            Move(Offer(missing[0]), Zone.Grave);
            Move(Offer(missing[1]), Zone.Grave);
        }
        if (state == "unavailable")
        {
            Move(Offer(missing[0]), Zone.Removed).Position = (int)CardPosition.FaceDownDefence;
            Move(Offer(missing[0]), Zone.Removed).Position = (int)CardPosition.FaceDownDefence;
        }
        if (state == "Macro") Opponent(30241314, Zone.SpellZone, 1);
        if (state == "Skill Drain") Opponent(82732705, Zone.SpellZone, 1);
        if (state == "locked") Opponent(30459350, Zone.SpellZone, 1);
        if (state == "Necrovalley") Opponent(47355498, Zone.SpellZone, 5);
        if (state != "no monster") Opponent(state == "Qixing" ? Qixing : 44146295, Zone.MonsterZone);
        ClientCard set = state == "clear" ? null : Opponent(0, Zone.SpellZone);
        Menu();
        foreach (int id in reverse ? new[] { Prisma, Tank } : new[] { Tank, Prisma })
        {
            ClientCard card = Hand(id);
            card.ActionIndex[(int)Action.Summon] = duel.MainPhase.SummonableCards.Count;
            duel.MainPhase.SummonableCards.Add(card);
        }
        duel.MainPhase.MonsterSetableCards.Add(Hand(Prisma));
        if (state != "no Burial") Activate(Hand(Foolish));
        if (state == "Deployment") Activate(Hand(Deployment));
        if (state == "field pair") Special(Extra(WindWater), Extra(Combined));
        if (state == "complete") Special(Extra(Combined));
        if (state == "second Wall")
        {
            Activate(Hand(Wall));
            Choose(Action.Activate, 1, "Use a fresh offered Wall before choosing the normal summon");
            return;
        }
        if (state != "King" && state != "open" && state != "Ash" && state != "removed")
        {
            Choose(Action.Summon, reverse ? 1 : 0, "Keep Tank when the paid Prisma route is unsuitable (" + state + ")");
            return;
        }
        Choose(Action.Summon, reverse ? 0 : 1, "After Wall is lost, normal summon Prisma ahead of Tank (" + state + ")");
        ClientCard prisma = Move(Hand(Prisma), Zone.MonsterZone);
        if (state == "removed")
        {
            // The Fallen & The Virtuous can remove a monster at summon,
            // before any ignition cost has been paid.
            set.SetId(30271097);
            set.Position = (int)CardPosition.FaceUpAttack;
            Update(set, Query.Type, set.Data.Type);
            Link(set);
            Opponent(87746184, Zone.Grave);
            duel.CurrentChainInfo.Last().Targets.Add(prisma);
            duel.SolvingChainIndex = 1;
            Move(prisma, Zone.Grave);
            Resolve();
            Move(set, Zone.Grave);
            Menu();
            Activate(Hand(Foolish));
            Choose(Action.Activate, 0, "After immediate removal use Burial without assuming a Prisma payment");
            Check(missing.All(id => bot.GetCardCountInDeck(id) == 2), "No Prisma cost paid before ignition");
            return;
        }
        Menu();
        Activate(Hand(Foolish));
        Activate(prisma, Prisma * 16);
        Choose(Action.Activate, 1, "Pay Prisma before deciding the last name for Burial");
        Link(prisma, Prisma * 16);
        Check(Pick(HintMsg.Confirm, Extra(WaterThunder), Extra(Combined), Extra(ThunderWind)) == Extra(Combined),
            "Reveal Combined at activation");
        ClientCard[] offered = { Offer(held), Offer(missing[0]), Offer(missing[1]) };
        if (reverse) Array.Reverse(offered);
        ClientCard cost = Pick(HintMsg.ToGrave, offered);
        Check(missing.Contains(cost.Id), "Pay a name distinct from the held piece");
        Move(cost, Zone.Grave);
        if (state == "King")
        {
            set.SetId(19271881); // Brightest, Blazing, Branded King
            set.Position = (int)CardPosition.FaceUpAttack;
            Update(set, Query.Type, set.Data.Type);
            Link(set, 19271881 * 16);
            duel.SolvingChainIndex = 2;
            duel.NegatedChainIndexList.Add(1);
            Update(prisma, Query.Status, 1);
            ai.OnChainSolved(2);
        }
        else Update(prisma, Query.Alias, cost.Id);
        Resolve();
        if (state == "King") Move(set, Zone.Grave);
        Menu();
        Activate(Hand(Foolish));
        Choose(Action.Activate, 0, "Follow the actual paid name with Burial");
        ClientCard burial = Move(Hand(Foolish), Zone.SpellZone);
        Link(burial);
        if (state == "Ash")
        {
            Link(Opponent(Ash, Zone.Grave));
            duel.SolvingChainIndex = 2;
            duel.NegatedChainIndexList.Add(1);
            ai.OnChainSolved(2);
            Resolve();
            Move(burial, Zone.Grave);
            Menu();
            Choose(Action.ToBattlePhase, 0, "No Combined without a third name after Ash stops Burial");
            return;
        }
        duel.SolvingChainIndex = 1;
        ClientCard third = Offer(missing.Single(id => id != cost.Id));
        Check(Pick(HintMsg.ToGrave, Offer(held), Offer(cost.Id), third) == third,
            "Burial supplies the last distinct name even when Prisma was negated");
        Move(third, Zone.Grave);
        Resolve();
        Move(burial, Zone.Grave);
        Menu();
        Special(Extra(Combined));
        Special(Hand(DarkGuardian));
        Choose(Action.SpSummon, 0, "Use the two graveyard cards and held name for Combined");
        ClientCard[] materials = { cost, third, Hand(held) };
        Materials(HintMsg.FusionMaterial, materials, state == "King" ? materials : new[] { prisma, third, cost, Hand(held) });
    }

    // The second Wall returned the banished Suijin, leaving Prisma as Sanga.
    private static void SecondGuardian(string state, bool reverse)
    {
        Start(state == "later" ? 3 : 1, Tank);
        Move(Offer(Pot), Zone.Grave);
        Move(Offer(Ghoul), Zone.Grave);
        Move(Offer(Wall), Zone.Grave);
        Move(Offer(Wall), Zone.SpellZone, 5);
        Move(Offer(Kazejin), Zone.Removed);
        Move(Offer(Sanga), Zone.Removed);
        ClientCard water = Move(Offer(Suijin), Zone.Removed);
        Move(water, Zone.SpellZone, 1);
        ClientCard wind = Move(Offer(Kazejin), Zone.SpellZone, 2);
        ClientCard prisma = Move(Offer(Prisma), Zone.MonsterZone, 2);
        Update(prisma, Query.Alias, Sanga);
        if (state != "first")
        {
            ClientCard active = Move(Extra(Combined), Zone.MonsterZone, 1);
            active.IsSpecialSummoned = true;
            if (state == "disabled") Update(active, Query.Status, 1);
        }
        if (state == "existing") Move(Extra(WindWater), Zone.MonsterZone, 3).IsSpecialSummoned = true;
        if (state == "missing pair") Move(water, Zone.Grave);
        Menu();
        ClientCard[] choices = bot.ExtraDeck.Where(c =>
            (c.Id != Combined || state != "no Combined")
            && (c.Id != WindWater || state != "no pair" && state != "missing pair")
            && (c.Id != WaterThunder || state != "missing pair")).ToArray();
        if (reverse) Array.Reverse(choices);
        Special(choices);
        bool pair = state == "King" || state == "no Combined";
        Choose(Action.SpSummon, Array.FindIndex(choices, c => c.Id == (pair ? WindWater : Combined)),
            "Second Guardian after two Walls, " + state + ", reversed " + reverse);
        if (!pair) return;
        ClientCard[] materials = { water, wind };
        if (reverse) Array.Reverse(materials);
        Materials(HintMsg.FusionMaterial, new[] { wind, water }, materials);
        Check(prisma.CurrentCode == Sanga && prisma.Location == Zone.MonsterZone,
            "The pair leaves Prisma on the field as Sanga");
    }

    // Wind and Water negates just the current effect. The activation of
    // Crimson Gaia itself does nothing, and its search is a separate link.
    private static void CrimsonGaia(string state, bool reverse)
    {
        const int gaia = 98173209, archfiend = 70902743;
        Start(1, Tank);
        ClientCard pair = Move(Extra(WindWater), Zone.MonsterZone, 2);
        pair.IsSpecialSummoned = true;
        Move(Extra(Combined), Zone.MonsterZone, 3).IsSpecialSummoned = true;
        ClientCard trap = Move(Offer(Prey), Zone.SpellZone, 1);
        trap.Position = (int)CardPosition.FaceDownDefence;
        duel.Player = 1;
        duel.Turn++;
        ai.OnNewTurn();
        ClientCard[] cards = { pair, trap };
        int[] effects = { WindWater * 16 + 1, Prey * 16 };
        if (reverse)
        {
            Array.Reverse(cards);
            Array.Reverse(effects);
        }
        int index = Array.IndexOf(cards, pair);
        if (state == "King")
        {
            ClientCard burial = Opponent(Foolish, Zone.SpellZone);
            Link(burial);
            Check(ai.OnSelectChain(cards, effects, new bool[2]) == index, "Negate Foolish Burial with raw description zero");
            Link(pair, WindWater * 16 + 1);
            duel.SolvingChainIndex = 2;
            ai.OnChainSolved(2);
            duel.NegatedChainIndexList.Add(1);
            Resolve();
            Move(burial, Zone.Grave);
        }
        ClientCard spell = Opponent(state == "unknown" ? 0 : gaia, Zone.SpellZone);
        spell.Position = (int)CardPosition.FaceUpAttack;
        if (state == "King" || state == "unknown")
        {
            Link(spell);
            int choice = ai.OnSelectChain(cards, effects, new bool[2]);
            Check(choice == (state == "King" ? -1 : index) && !ai.HaveSelectedCards(),
                "Pass only a known bare Crimson Gaia activation, " + state + ", reversed " + reverse);
            if (state == "unknown") return;
            Resolve();
        }
        int offset = 0;
        if (state == "attack")
        {
            offset = 1;
            duel.Phase = DuelPhase.Battle;
            ai.OnNewPhase();
            duel.Fields[1].BattlingMonster = Opponent(archfiend, Zone.MonsterZone);
            bot.BattlingMonster = pair;
        }
        if (state == "revive")
        {
            offset = 2;
            ClientCard dragon = Opponent(archfiend, Zone.MonsterZone);
            dragon.IsSpecialSummoned = true;
            Move(dragon, Zone.Grave);
        }
        Link(spell, gaia * 16 + offset);
        Check(ai.OnSelectChain(cards, effects, new bool[2]) == index && !ai.HaveSelectedCards(),
            "Use Wind and Water against Crimson Gaia effect " + offset + ", reversed " + reverse);
    }

    private static void Target(ClientCard card)
    {
        duel.CurrentChainInfo.Last().Targets.Add(card);
        duel.ChainTargets.Add(card);
        duel.LastChainTargets.Add(card);
    }

    private static void CalledAgainstRising(string state, bool reverse)
    {
        const int rising = 66141736, crimson = 34761841, vision = 98396890;
        Start(1);
        ClientCard called = Move(Offer(Called), Zone.SpellZone, 2);
        ClientCard prey = Move(Offer(Prey), Zone.SpellZone, 4);
        called.Position = prey.Position = (int)CardPosition.FaceDownDefence;
        duel.Player = 1;
        duel.Turn++;
        ai.OnNewTurn();
        Opponent(98173209, Zone.SpellZone, 2);
        Opponent(92936364, Zone.Grave);
        ClientCard other = Opponent(state == "covered" ? 25784595 : 56838842, Zone.Grave);
        ClientCard duplicate = state == "duplicate" || state == "moved" ? Opponent(crimson, Zone.Grave) : null;
        ClientCard tuner = Opponent(state == "Soul" ? 62991792 : crimson, Zone.Grave);
        ClientCard dragon = Opponent(rising, state == "grave" ? Zone.Grave : Zone.MonsterZone, 5);
        if (state == "grave")
        {
            Link(dragon, rising * 16 + 1);
            Move(dragon, Zone.Removed);
            Target(Opponent(77360173, Zone.Grave));
            Target(Opponent(13764881, Zone.Grave));
        }
        else
        {
            dragon.IsSpecialSummoned = true;
            Link(dragon, rising * 16);
            if (state != "unmapped") Target(tuner);
        }
        if (state == "disabled") Update(dragon, Query.Status, 1);
        if (state == "negated") duel.NegatedChainIndexList.Add(1);
        if (state == "late")
        {
            Resolve();
            Move(tuner, Zone.MonsterZone, 1);
        }
        if (state == "Imperm")
        {
            Link(Move(Offer(Imperm), Zone.SpellZone, 1));
            Target(dragon);
        }
        if (state == "moved")
        {
            Link(Opponent(55623480, Zone.Grave), 55623480 * 16 + 1);
            Move(tuner, Zone.Removed);
            foreach (int id in new[] { Sanga, Suijin, Kazejin, Wall, Pot, Foolish })
                Move(Opponent(id, Zone.Grave), Zone.Removed);
        }
        ClientCard cover = null;
        if (state == "covered")
        {
            // Vision Resonator was used as Synchro Material. Its search is
            // above the revival, which still targets the older Crimson copy.
            cover = Opponent(vision, Zone.Grave);
            Link(cover, vision * 16 + 1);
        }
        ClientCard[] cards = state == "no Called" ? new[] { prey } : new[] { called, prey };
        int[] effects = cards.Select(c => c == called ? 0 : Prey * 16).ToArray();
        if (reverse)
        {
            Array.Reverse(cards);
            Array.Reverse(effects);
        }
        int result = ai.OnSelectChain(cards, effects, new bool[cards.Length]);
        bool answer = state == "King" || state == "Soul" || state == "covered" || state == "duplicate";
        if (!answer)
        {
            Check(result == -1 && !ai.HaveSelectedCards(), "Hold Called outside the Red Rising revival, " + state);
            return;
        }
        Check(result == Array.IndexOf(cards, called), "Answer a live Red Rising revival, " + state + ", reversed " + reverse);
        called.Position = (int)CardPosition.FaceUpAttack;
        Link(called);
        ClientCard[] targets = new[] { duplicate, other, cover, tuner }.Where(c => c != null).ToArray();
        if (reverse) Array.Reverse(targets);
        Check(Pick(HintMsg.Remove, targets) == tuner, "Banish the exact Resonator targeted by Red Rising");
    }

    private static void CalledAgainstScarred(string state, bool reverse)
    {
        const int scarred = 87451661, archfiend = 70902743, vision = 98396890;
        Start(1);
        ClientCard called = Move(Offer(Called), Zone.SpellZone, 2);
        called.Position = (int)CardPosition.FaceDownDefence;
        if (state != "empty")
        {
            ClientCard monster = Move(Extra(Combined), Zone.MonsterZone, 3);
            monster.IsSpecialSummoned = true;
            if (state == "defense") monster.Position = (int)CardPosition.FaceUpDefence;
        }
        duel.Player = 1;
        duel.Turn++;
        ai.OnNewTurn();
        Opponent(0, Zone.Extra);
        bool covered = state == "covered" || state == "covered duplicate";
        bool replacement = state == "duplicate" || state == "covered duplicate";
        bool moved = state == "moved" || state == "alias only" || replacement;
        if (state != "moved") Opponent(archfiend, Zone.Grave);
        ClientCard duplicate = null;
        if (!moved || replacement)
        {
            duplicate = Opponent(scarred, Zone.Grave);
            Update(duplicate, Query.Alias, archfiend);
        }
        ClientCard material = Opponent(covered || state == "other" ? vision : 34761841, Zone.Grave);
        ClientCard dragon = Opponent(scarred, Zone.MonsterZone);
        dragon.IsSpecialSummoned = true;
        Move(dragon, Zone.Grave);
        Update(dragon, Query.Alias, archfiend);
        Opponent(27572350, Zone.MonsterZone, 6).IsSpecialSummoned = true;
        if (state == "other")
        {
            // Scarred merely being in the Graveyard does not warrant Called.
            Link(material, vision * 16 + 1);
        }
        else Link(dragon, scarred * 16);
        if (covered) Link(material, vision * 16 + 1);
        if (state == "negated") duel.NegatedChainIndexList.Add(1);
        if (state == "late") Resolve();
        if (moved)
        {
            // Snow removes the activating card as cost. Scarred's summon
            // can still resolve. Called checks the original name, so the
            // printed Red Dragon Archfiend cannot replace Scarred here.
            Link(Opponent(55623480, Zone.Grave), 55623480 * 16 + 1);
            Move(dragon, Zone.Removed);
            Update(dragon, Query.Alias, 0);
            foreach (int id in new[] { Sanga, Suijin, Kazejin, Wall, Pot, Foolish })
                Move(Opponent(id, Zone.Grave), Zone.Removed);
        }
        int result = ai.OnSelectChain(new[] { called }, new[] { 0 }, new bool[1]);
        if (state != "King" && !covered && !replacement)
        {
            Check(result == -1 && !ai.HaveSelectedCards(), "Hold Called outside the Scarred threat, " + state);
            return;
        }
        Check(result == 0, "Answer Scarred in the Graveyard with an exposed attacker, " + state);
        called.Position = (int)CardPosition.FaceUpAttack;
        Link(called);
        ClientCard[] targets = duel.Fields[1].Graveyard.Where(c => c.IsMonster()).ToArray();
        if (reverse) Array.Reverse(targets);
        Check(Pick(HintMsg.Remove, targets) == (replacement ? duplicate : dragon),
            "Prefer the activating Scarred, then a legal copy with the same original name, " + state);
    }

    private static void CalledAgainstTear(int id, string state, bool reverse)
    {
        const int scheiren = 572850, havnis = 37961969, kit = 92731385;
        Start(1, Ash);
        ClientCard called = Move(Offer(Called), Zone.SpellZone, 2);
        called.Position = (int)CardPosition.FaceDownDefence;
        duel.Player = 1;
        duel.Turn++;
        ai.OnNewTurn();
        Opponent(0, Zone.Extra);
        ClientCard duplicate = Opponent(id, Zone.Grave);
        ClientCard target = Opponent(id, state == "hand" ? Zone.Hand : Zone.Grave);
        ClientCard expected = target;
        if (state == "hand")
        {
            Link(target, id * 16);
            expected = null;
        }
        else if (state == "Kitkallos")
        {
            Link(Opponent(kit, Zone.Grave), kit * 16 + 2);
            expected = null;
        }
        else Link(target, id * 16 + 1);
        if (state == "negated")
        {
            duel.NegatedChainIndexList.Add(1);
            expected = null;
        }
        if (state == "late")
        {
            Resolve();
            expected = null;
        }
        if (state == "covered" || state == "Ash")
        {
            Link(Opponent(kit, Zone.Grave), kit * 16 + 2);
            if (state == "Ash")
            {
                // Ash can stop Kitkallos milling five. It does not answer
                // the separate Fusion trigger below Kitkallos.
                ClientCard ash = Hand(Ash);
                Link(ash);
                Move(ash, Zone.Grave);
            }
        }
        if (state == "other" || state == "moved top" || state == "negated top" || state == "shuffle top")
        {
            target = Opponent(id == scheiren ? havnis : scheiren, Zone.Grave);
            Link(target, target.Id * 16 + 1);
            if (state == "other") expected = target;
            if (state == "negated top") duel.NegatedChainIndexList.Add(2);
        }
        if (state == "moved" || state == "moved top")
        {
            Link(Opponent(55623480, Zone.Grave), 55623480 * 16 + 1);
            Move(target, Zone.Removed);
            foreach (int cost in new[] { Sanga, Suijin, Kazejin, Wall, Pot, Foolish })
                Move(Opponent(cost, Zone.Grave), Zone.Removed);
            if (state == "moved") expected = null;
        }
        if (state == "shuffle" || state == "different" || state == "shuffle top" || state == "available"
            || state == "negated shuffle")
        {
            ClientCard shuffler = Opponent(reverse ? 63542003 : 99937011, Zone.Grave);
            if (state != "available")
            {
                Link(shuffler);
                Move(shuffler, Zone.Removed);
                Target(state == "different" ? duplicate : target);
                if (state == "shuffle") expected = null;
                if (state == "negated shuffle") duel.NegatedChainIndexList.Add(2);
            }
        }
        int result = ai.OnSelectChain(new[] { called }, new[] { 0 }, new bool[1]);
        if (expected == null)
        {
            Check(result == -1 && !ai.HaveSelectedCards(), "Hold Called outside the live Tearlaments Fusion, " + state);
            return;
        }
        Check(result == 0, "Answer the live Tearlaments Fusion, " + id + ", " + state);
        called.Position = (int)CardPosition.FaceUpAttack;
        Link(called);
        ClientCard[] targets = duel.Fields[1].Graveyard.Where(c => c.IsMonster()).ToArray();
        if (reverse) Array.Reverse(targets);
        Check(Pick(HintMsg.Remove, targets) == expected, "Select the highest live Fusion trigger by exact instance");
    }

    // After Red Zone destroys Wall, two held pieces leave Prisma able to
    // complete Combined at activation, without a second Burial.
    private static void TwoAfterWall(int missing, string state, bool reverse)
    {
        int[] held = new[] { Sanga, Kazejin, Suijin }.Where(id => id != missing).ToArray();
        Start(2, Prisma, Tank, held[0], state == "same" ? held[0] : held[1]);
        bot.LifePoints = 4000;
        Move(Offer(HeroLives), Zone.Grave);
        if (state != "no Wall") Move(Offer(Wall), Zone.Grave);
        if (state == "live Wall") Move(Offer(Wall), Zone.SpellZone, 5);
        if (state == "duplicate") Move(Offer(held[0]), Zone.Grave);
        if (state == "grave") Move(Hand(held[1]), Zone.Grave);
        if (state == "unavailable")
        {
            Move(Offer(missing), Zone.Removed).Position = (int)CardPosition.FaceDownDefence;
            Move(Offer(missing), Zone.Removed).Position = (int)CardPosition.FaceDownDefence;
        }
        Opponent(state == "Qixing" ? Qixing : 30698243, Zone.MonsterZone, 6);
        // Crimson Blade Dragon is small enough for a boosted Thunder and Wind
        // to win. Neither held name can pay for that field-only Fusion.
        if (state == "bone") Opponent(3294539, Zone.MonsterZone);
        Opponent(50056656, Zone.SpellZone, 1);
        ClientCard set = state == "clear" ? null : Opponent(0, Zone.SpellZone);
        if (state == "Macro") Opponent(30241314, Zone.SpellZone, 2);
        if (state == "locked") Opponent(30459350, Zone.SpellZone, 2);
        Menu();
        foreach (int id in reverse ? new[] { Prisma, Tank } : new[] { Tank, Prisma })
        {
            ClientCard card = Hand(id);
            card.ActionIndex[(int)Action.Summon] = duel.MainPhase.SummonableCards.Count;
            duel.MainPhase.SummonableCards.Add(card);
        }
        if (state == "Burial") Activate(Move(Offer(Foolish), Zone.Hand));
        if (state == "Deployment") Activate(Move(Offer(Deployment), Zone.Hand));
        if (state != "bone" && state != "open" && state != "removed")
        {
            Choose(Action.Summon, reverse ? 1 : 0, "Keep Tank outside the two-piece Prisma route, " + state);
            return;
        }
        Choose(Action.Summon, reverse ? 0 : 1, "After Red Zone, summon Prisma with two held names, " + state);
        ClientCard prisma = Move(Hand(Prisma), Zone.MonsterZone, 2);
        if (state == "removed")
        {
            set.SetId(94192409); // Compulsory Evacuation Device at the summon window.
            set.Position = (int)CardPosition.FaceUpAttack;
            Update(set, Query.Type, set.Data.Type);
            Link(set);
            Target(prisma);
            Move(prisma, Zone.Hand);
            Resolve();
            Move(set, Zone.Grave);
            Menu();
            Choose(Action.ToEndPhase, 0, "Removal before ignition leaves neither a third name nor an attacker");
            return;
        }
        Menu();
        Activate(prisma, Prisma * 16);
        Choose(Action.Activate, 0, "Pay the missing name at Prisma activation");
        Link(prisma, Prisma * 16);
        Check(Pick(HintMsg.Confirm, Extra(WaterThunder), Extra(Combined), Extra(ThunderWind)) == Extra(Combined),
            "Reveal Combined for the independent third name");
        ClientCard cost = Offer(missing);
        ClientCard[] offered = { Offer(held[0]), Offer(held[1]), cost };
        if (reverse) Array.Reverse(offered);
        Check(Pick(HintMsg.ToGrave, offered) == cost, "Send the one name missing from hand");
        Move(cost, Zone.Grave);
        if (state == "bone")
        {
            set.SetId(Imperm);
            set.Position = (int)CardPosition.FaceUpAttack;
            Update(set, Query.Type, set.Data.Type);
            Link(set);
            Target(prisma);
            duel.SolvingChainIndex = 2;
            duel.NegatedChainIndexList.Add(1);
            Update(prisma, Query.Status, 1);
            ai.OnChainSolved(2);
        }
        else Update(prisma, Query.Alias, missing);
        Resolve();
        if (state == "bone") Move(set, Zone.Grave);
        Menu();
        Special(Extra(Combined));
        Choose(Action.SpSummon, 0, "Combined is legal even when Imperm negates Prisma");
        ClientCard[] materials = { cost, Hand(held[0]), Hand(held[1]) };
        Materials(HintMsg.FusionMaterial, materials, state == "bone" ? materials : materials.Concat(new[] { prisma }).ToArray());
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
            TankTarget();
            SearchAfterPayment(false);
            SearchAfterPayment(true);
            HeroOpening(2);
            PaymentChoice();
            HeroOpening(1);
            CompetingLethal(true);
            CompetingLethal(false);
            AttackReduction(true);
            AttackReduction(false);
            DoubleAttackTargets();
            HeroOpening(2, true);
            Redirect(true);
            Redirect(false);
            PreserveLife();
            foreach (bool reverse in new[] { false, true })
            {
                foreach (int name in new[] { Kazejin, Suijin })
                {
                    foreach (Zone other in new[] { Zone.Deck, Zone.Hand, Zone.Grave })
                    {
                        SparePiece(Wall, name, other, reverse);
                        SparePiece(Deployment, name, other, reverse);
                    }
                }
            }
            NoWall();
            TankCompetes();
            HeroOpening(2, true, true);
            foreach (bool reverse in new[] { false, true })
            {
                foreach (int name in new[] { Kazejin, Suijin })
                {
                    SparePiece(Wall, name, Zone.Hand, reverse, true);
                    SparePiece(Wall, name, Zone.Deck, reverse, true);
                }
            }
            foreach (bool reverse in new[] { false, true })
            {
                foreach (string state in new[] { "disabled", "monster", "live", "spell", "draw", "new turn" })
                    QixingWindow(state, reverse);
                QixingTank(reverse);
            }
            foreach (string state in new[] { "empty", "disabled", "lethal", "protected" })
                GhoulBattle(state);
            QixingDamage();
            foreach (string state in new[] { "disabled", "monster", "no starter", "lethal" })
                HoldImperm(state);
            foreach (bool reverse in new[] { false, true })
            {
                ProtectOpening(false, reverse);
                ProtectOpening(true, reverse);
            }
            foreach (int starter in new[] { Tank, Prisma })
                foreach (int spent in new[] { -2, 0, 1, -1 })
                    ChixiaoWindow(starter, spent);
            foreach (string state in new[] { "absent", "disabled", "combined", "live" })
                MoYeWindow(state);
            foreach (string state in new[] { "direct", "disabled", "unrelated", "ignition", "pair", "combined" })
            {
                BaxiaWindow(state, false);
                if (state == "pair" || state == "combined") BaxiaWindow(state, true);
            }
            foreach (string state in new[] { "defense", "hidden", "danger", "short", "restricted",
                "open", "exact", "two weak", "changed", "cancel", "forced" })
            {
                RiryokuBattle(state, false);
                RiryokuBattle(state, true);
            }
            foreach (string state in new[] { "defense", "hidden", "danger", "shield", "lock", "open", "two weak", "set" })
            {
                SearchBattle(state, false);
                SearchBattle(state, true);
            }
            HeroOpening(2, chaos: true);
            foreach (string state in new[] { "fresh", "spent", "disabled", "removed", "locked", "tie",
                "short", "no battle", "defense", "attacked", "weakened", "open" })
                WallAfterBattle(state);
            PrismaDefense(2900, "set still loses", false);
            PrismaDefense(4001, "summon survives", false);
            foreach (string state in new[] { "no set", "GY pair", "hand pair", "field piece" })
                PrismaDefense(3500, state, false);
            PrismaDefense(3500, "tuned12", true);
            PrismaDefense(3500, "no HERO", true);
            PrismaDefense(2901, "one LP survives", true);
            PrismaDefense(4000, "summon loses exactly", true);
            PrismaDefense(3500, "duplicate", true);
            foreach (string state in new[] { "disabled", "hidden", "absent", "not offered", "active" })
            {
                ClearGravityBind(state, false);
                ClearGravityBind(state, true);
            }
            foreach (string state in new[] { "no Wall", "disabled", "spent", "lethal", "larger", "plan",
                "restricted", "prevented", "spare" })
            {
                WallAttack(state, false);
                WallAttack(state, true);
            }
            foreach (string state in new[] { "disabled", "hidden", "absent", "no removal", "active" })
            {
                SearchGravityBindOut(state, false);
                SearchGravityBindOut(state, true);
            }
            CalledAtLowLife("disabled", 700);
            CalledAtLowLife("spell", 700);
            CalledAtLowLife("fresh", 1201);
            CalledAtLowLife("fresh", 700);
            CalledAtLowLife("fresh", 1200);
            CalledAtLowLife("monster", 700);
            CalledAtLowLife("Ash", 700);
            QixingSpellCost(1201);
            QixingSpellCost(1200);
            foreach (bool bystial in new[] { true, false })
            {
                InterruptedPrisma(0, false, false, bystial);
                InterruptedPrisma(0, true, true, bystial);
                foreach (int recovery in new[] { Wall, Tank, DoubleAttack })
                {
                    InterruptedPrisma(recovery, true, false, bystial);
                    InterruptedPrisma(recovery, true, true, bystial);
                }
            }
            RetryRemovedWall();
            foreach (string state in new[] { "clear", "negated", "Qixing", "protected", "pair", "opposing monster", "field", "short",
                "unavailable", "lethal", "hold", "duo" })
            {
                WallExposure(state, false);
                WallExposure(state, true);
            }
            foreach (string state in new[] { "disabled", "empty Extra", "locked", "no summon", "used", "negated",
                "previous", "fresh", "normal", "fresh copy", "returned", "previous negated", "expired", "Qixing", "Chixiao", "set" })
            {
                MirrorjadeOpening(state, false);
                MirrorjadeOpening(state, true);
            }
            foreach (string state in new[] { "clear", "duplicate", "field", "locked", "Macro", "no copy",
                "Qixing", "dark", "open", "grave", "Ash", "retry" })
            {
                BurialBeforeWall(Suijin, state, false);
                BurialBeforeWall(Suijin, state, true);
            }
            BurialBeforeWall(Sanga, "open", true);
            BurialBeforeWall(Kazejin, "open", false);
            foreach (string state in new[] { "impHero", "impPair", "impWall", "impBare" })
            {
                MirrorjadeBackrow(state, false);
                MirrorjadeBackrow(state, true);
            }
            foreach (string state in new[] { "field", "banished", "moved", "late", "empty", "tank", "float", "covered" })
            {
                MirrorjadeWipe(state, false);
                MirrorjadeWipe(state, true);
            }
            foreach (string state in new[] { "clear", "monster", "locked", "lethal", "unavailable", "open", "removed", "Veiler" })
            {
                TankBeforeWall(Suijin, state, false);
                TankBeforeWall(Suijin, state, true);
            }
            TankBeforeWall(Sanga, "open", true);
            TankBeforeWall(Kazejin, "open", false);
            foreach (string state in new[] { "clear", "monster", "lethal", "removed", "no offer", "Tank",
                "Burial", "Prisma", "open", "Ash" })
            {
                DeploymentBeforeWall(Suijin, state, false);
                DeploymentBeforeWall(Suijin, state, true);
            }
            DeploymentBeforeWall(Kazejin, "open", true);
            DeploymentBeforeWall(Sanga, "open", false);
            foreach (string state in new[] { "Prey", "clear", "disabled", "hidden", "locked", "spent", "no spell",
                "short", "second", "Gravity Bind", "empty Extra", "defer" })
            {
                TankMirrorjade(state, false);
                TankMirrorjade(state, true);
            }
            ReservePair(Sanga, Prey, "other pair", false);
            foreach (string state in new[] { "complete", "empty", "single", "blocked", "not offered", "chain",
                "Deck", "grave", "removed", "Droll", "Ash" })
            {
                ReservePair(Suijin, Prey, state, false);
                ReservePair(Kazejin, Prey, state, true);
            }
            foreach (int source in new[] { DoubleAttack, Riryoku, DarkElement })
            {
                ReservePair(Suijin, source, "Deck", true);
                ReservePair(Kazejin, source, "Droll", false);
            }
            foreach (string state in new[] { "other", "unconfirmed", "none", "already safe", "attacker",
                "trio", "pair", "spell", "hand", "grave" })
            {
                LeaveMaterialForPair(Suijin, state, false);
                LeaveMaterialForPair(Suijin, state, true);
                LeaveMaterialForPair(Kazejin, state, false);
                LeaveMaterialForPair(Kazejin, state, true);
            }
            foreach (string state in new[] { "none", "other", "unconfirmed", "two", "Droll", "no Deck copy",
                "hand", "solo", "face down", "Wall" })
            {
                PreserveRecoveryTarget(Suijin, state, false);
                PreserveRecoveryTarget(Suijin, state, true);
                PreserveRecoveryTarget(Kazejin, state, false);
                PreserveRecoveryTarget(Kazejin, state, true);
            }
            foreach (string state in new[] { "no Wall lost", "live Wall", "second Wall", "clear", "no monster",
                "Qixing", "no Burial", "Deployment", "no reserve", "duplicate", "two names", "field pair", "complete",
                "unavailable", "dark", "Macro", "Skill Drain", "locked", "Necrovalley", "King", "open", "Ash", "removed" })
            {
                PrismaAfterWall(Sanga, state, false);
                PrismaAfterWall(Sanga, state, true);
            }
            PrismaAfterWall(Kazejin, "King", true);
            PrismaAfterWall(Suijin, "King", false);
            foreach (string state in new[] { "first", "disabled", "existing", "later", "no pair",
                "missing pair", "no Combined", "King" })
            {
                SecondGuardian(state, false);
                SecondGuardian(state, true);
            }
            foreach (string state in new[] { "unknown", "attack", "revive", "search", "King" })
            {
                CrimsonGaia(state, false);
                CrimsonGaia(state, true);
            }
            foreach (string state in new[] { "grave", "unmapped", "disabled", "negated", "late", "Imperm",
                "moved", "no Called", "King", "Soul", "covered", "duplicate" })
            {
                CalledAgainstRising(state, false);
                CalledAgainstRising(state, true);
            }
            foreach (string state in new[] { "empty", "defense", "other", "negated", "late", "moved", "King", "covered" })
            {
                CalledAgainstScarred(state, false);
                CalledAgainstScarred(state, true);
            }
            foreach (string state in new[] { "hand", "Kitkallos", "negated", "late", "moved", "shuffle",
                "Fusion", "covered", "Ash", "available", "different", "other", "negated top", "moved top", "shuffle top",
                "negated shuffle" })
            {
                CalledAgainstTear(572850, state, false);
                CalledAgainstTear(572850, state, true);
            }
            foreach (int id in new[] { 37961969, 74078255 })
            {
                CalledAgainstTear(id, "Fusion", false);
                CalledAgainstTear(id, "Fusion", true);
                CalledAgainstTear(id, "other", true);
            }
            foreach (string state in new[] { "no Wall", "live Wall", "same", "grave", "duplicate", "unavailable", "clear",
                "Qixing", "Macro", "locked", "Burial", "Deployment", "bone", "open", "removed" })
            {
                TwoAfterWall(Kazejin, state, false);
                TwoAfterWall(Kazejin, state, true);
            }
            TwoAfterWall(Sanga, "bone", true);
            TwoAfterWall(Suijin, "bone", false);
            foreach (string state in new[] { "alias only", "duplicate", "covered duplicate" })
            {
                CalledAgainstScarred(state, false);
                CalledAgainstScarred(state, true);
            }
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
