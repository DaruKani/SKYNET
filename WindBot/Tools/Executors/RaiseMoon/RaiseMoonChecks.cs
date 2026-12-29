using System;
using System.IO;
using System.Linq;
using WindBot;
using WindBot.Game;
using WindBot.Game.AI;
using YGOSharp.OCGWrapper;
using YGOSharp.OCGWrapper.Enums;

// Run with the Standard CDB and AI_RaiseMoon.ydk or the matching expanded CDB and AI_RaiseMoonShowdown.ydk.
internal static class RaiseMoonChecks
{
    private const int Cielo = 75934716, Carol = 11333460, Sharna = 74212164, Kulshe = 10611873;
    private const int Lapi = 47828069, Stars = 46983930, Lights = 9362643, City = 72978038;
    private const int Bets = 73090586, Jackpot = 9484285, Sword = 45725480, Desires = 35261759;
    private const int Beast = 30397786, Droll = 94145021, MaxxC = 23434538, Purulia = 84192580;
    private const int NoMoreBets = Bets, Fallen = 30271097, Albion = 87746184, Ecclesia = 78397661;
    private const int Arise = 48626373, Ptolemy = 6195332, Number76 = 92015800, Iris = 64626565;
    private const int Photon = 28331069, Armor = 39030163, Zeus = 90448279;
    private const int BlueEyes = 89631139, Magician = 46986414, Reborn = 83764718, RunickTip = 31562086;
    private static int passed;
    private static Deck deck;
    private static Duel duel;
    private static GameAI ai;
    private static ClientField bot, enemy;
    private static Executor Executor { get { return ai.Executor; } }

    private static void Check(string name, bool ok)
    {
        if (!ok)
            throw new InvalidOperationException(name);
        Console.WriteLine("PASS " + name);
        ++passed;
    }

    private static ClientCard Card(int id, CardLocation where, int player = 0)
    {
        var card = new ClientCard(id, where, 0, (int)CardPosition.FaceUpAttack) { Controller = player };
        if (id == 0)
        {
            card.Position = (int)CardPosition.FaceDownDefence;
            return card;
        }
        var data = card.Data;
        bool xyz = data.HasType(CardType.Xyz);
        using (var buffer = new MemoryStream())
        using (var packet = new BinaryWriter(buffer))
        using (var reader = new BinaryReader(buffer))
        {
            packet.Write((int)(Query.Type | Query.Level | Query.Rank | Query.Attribute | Query.Race |
                Query.Attack | Query.Defence));
            packet.Write(data.Type);
            packet.Write(xyz ? 0 : data.Level);
            packet.Write(xyz ? data.Level : 0);
            packet.Write(data.Attribute);
            packet.Write(data.Race);
            packet.Write(data.Attack);
            packet.Write(data.Defense);
            buffer.Position = 0;
            card.Update(reader, duel);
        }
        return card;
    }

    private static void Start()
    {
        duel = new Duel { Turn = 1, Player = 0, Phase = DuelPhase.Main1, IsNewRule = true, IsNewRule2020 = true };
        bot = duel.Fields[0];
        enemy = duel.Fields[1];
        bot.Init(deck.Cards.Count, 0, 0);
        bot.SetInitialDeck(deck.Cards);
        enemy.Init(40, 0, 1);
        bot.LifePoints = enemy.LifePoints = 8000;
        foreach (NamedCard card in deck.ExtraCards)
            bot.ExtraDeck.Add(Card(card.Id, CardLocation.Extra));
        ai = new GameAI(new GameClient(new WindBotInfo { Deck = "RaiseMoon", Dialog = "default", Chat = false }), duel);
        ai.Executor = DecksManager.Instantiate(ai, duel);
        Executor.OnNewTurn();
    }

    private static void NextTurn()
    {
        duel.Turn++;
        duel.Player = 1 - duel.Player;
        duel.Phase = DuelPhase.Main1;
        Executor.OnNewTurn();
    }

    private static ClientCard Monster(int id, int index, int player = 0)
    {
        var card = Card(id, CardLocation.MonsterZone, player);
        card.Sequence = index;
        duel.Fields[player].MonsterZone[index] = card;
        return card;
    }

    private static ClientCard Extra(int id)
    {
        return bot.ExtraDeck.First(c => c.IsCode(id));
    }

    private static ClientCard Dump(int id)
    {
        var card = Extra(id);
        bot.ExtraDeck.Remove(card);
        card.Location = CardLocation.Grave;
        bot.Graveyard.Add(card);
        Executor.OnMove(card, 0, (int)CardLocation.Extra, 0, (int)CardLocation.Grave);
        return card;
    }

    private static int Desc(int id, int offset)
    {
        return Executor.Util.GetStringId(id, offset);
    }

    private static void Link(ClientCard card, int? offset, bool resolve = false)
    {
        Executor.OnChaining(card.Controller, card);
        duel.CurrentChain.Add(card);
        int description = offset.HasValue ? Desc(card.Id, offset.Value) : 0;
        duel.CurrentChainInfo.Add(new ChainInfo(card, card.Controller, description));
        duel.LastChainPlayer = card.Controller;
        duel.LastChainLocation = card.Location;
        duel.SolvingChainIndex = resolve ? duel.CurrentChain.Count : 0;
    }

    private static void Finish(bool negateLast = false, int remaining = 0)
    {
        int n = remaining == 0 ? duel.CurrentChainInfo.Count : remaining;
        if (negateLast)
            duel.NegatedChainIndexList.Add(n);
        for (int i = n; i > 0; --i)
        {
            duel.SolvingChainIndex = i;
            Executor.OnChainSolved(i);
        }
        duel.CurrentChain.Clear();
        duel.CurrentChainInfo.Clear();
        duel.NegatedChainIndexList.Clear();
        duel.ChainTargets.Clear();
        duel.SolvingChainIndex = 0;
        duel.LastChainPlayer = -1;
        duel.LastChainLocation = 0;
        ai.OnChainEnd();
    }

    private static bool Offer(ClientCard card, int offset = 0, ExecutorType type = ExecutorType.Activate)
    {
        Executor.SetCard(type, card, Desc(card.Id, offset));
        return Executor.Executors.Any(e => e.Type == type &&
            (e.CardId == card.Id || (e.CardId == -1 && type == ExecutorType.SpellSet)) &&
            (e.Func == null || e.Func()));
    }

    private static bool Summon(int id)
    {
        return Offer(Extra(id), 0, ExecutorType.SpSummon);
    }

    private static ClientCard Pick(int hint, params ClientCard[] cards)
    {
        return ai.OnSelectCard(cards, 1, 1, hint, false).Single();
    }

    private static void DrawWindows()
    {
        foreach (int id in new[] { Droll, MaxxC, Purulia })
        {
            Start();
            var pot = Card(Desires, CardLocation.Hand);
            var interruption = Card(id, CardLocation.Hand, 1);
            Link(interruption, 0, false);
            Finish(true);
            Check("Negated disruption keeps draw line " + id, Offer(pot));
            Link(interruption, 0, true);
            Finish(false);
            Check("Resolved disruption holds Desires " + id, !Offer(pot));
            if (id == Droll)
                Check("Droll stops Stars", !Offer(Card(Stars, CardLocation.Hand)));
            ++duel.Turn;
            Executor.OnNewTurn();
            Check("Draw engine resets " + id, Offer(pot));
        }
    }

    private static void StarsFallback()
    {
        foreach (string state in new[] { "seed 138", "held Cielo", "fresh Cielo", "used Cielo", "denied Cielo",
            "no Lapi", "no Lapi after Cielo", "monster", "back row", "protected Bets" })
        foreach (bool reverse in new[] { false, true })
        {
            if (state == "seed 138")
                Open(Stars, Carol, Cielo, Cielo, Cielo);
            else if (state.StartsWith("no Lapi"))
                Open(Stars, Cielo, Lapi, Lapi, Lapi);
            else
                Open(Stars, Carol, state == "fresh Cielo" ? 59438930 : Cielo, 14558127, 97268402);
            if (state == "used Cielo" || state == "denied Cielo" || state == "no Lapi after Cielo")
            {
                var cielo = bot.Hand.Single(c => c.IsCode(Cielo));
                Move(cielo, CardLocation.MonsterZone);
                bot.MonsterZone[0] = cielo;
                Link(cielo, 2, true);
                if (state != "denied Cielo")
                    ai.OnDraw(0);
                Finish(state == "denied Cielo");
            }
            if (state == "monster" || state == "back row")
            {
                duel.Turn = 2;
                if (state == "monster")
                    EnemyFieldCard(Magician, CardLocation.MonsterZone, 0);
                else
                    EnemyFieldCard(0, CardLocation.SpellZone, 0);
            }
            if (state == "protected Bets")
                Monster(Bets, 5);

            // Replay the card executor directly, without scheduling a
            // search or relying on a timeout. Stars excludes its own name.
            var stars = bot.Hand.First();
            string label = state + " reverse=" + reverse;
            Check("Activate Stars without a pending plan " + label, Offer(stars) && Prediction() == null);
            Move(stars, CardLocation.SpellZone);
            Link(stars, 0, true);
            var remaining = deck.Cards.Select(c => c.Id).ToList();
            foreach (var card in bot.Hand.Concat(bot.GetMonsters()))
                remaining.Remove(card.Id);
            var names = new[] { Sharna, Kulshe, Cielo, Carol, Lapi, 47605577, City, Lights };
            var offers = remaining.Where(names.Contains).Select(id => Card(id, CardLocation.Deck)).ToArray();
            if (reverse)
                Array.Reverse(offers);
            int expected = state == "fresh Cielo" || state == "no Lapi" ? Cielo :
                state == "no Lapi after Cielo" ? Carol : state == "monster" ? Sharna :
                state == "back row" ? Kulshe : state == "protected Bets" ? Lights : Lapi;
            var top = Pick(Desc(Stars, 2), offers);
            Check("Stack the live offered name " + label, offers.Contains(top) && top.IsCode(expected));
            Finish();
            Move(stars, CardLocation.Grave);
            if (state != "seed 138")
                continue;

            var carol = bot.Hand.Single(c => c.IsCode(Carol));
            Check("Normal Summon Carol over the prepared top " + label, Offer(carol, 0, ExecutorType.Summon));
            duel.LastSummonPlayer = 0;
            ai.OnSummoning();
            Move(carol, CardLocation.MonsterZone);
            bot.MonsterZone[0] = carol;
            Check("Draw the prepared Lapi " + label, ai.OnSelectEffectYn(carol, Desc(Carol, 2)));
            Link(carol, 2, true);
            ai.OnDraw(0);
            bot.Deck.RemoveAt(bot.Deck.Count - 1);
            Move(top, CardLocation.Hand);
            bot.Hand.Add(top);
            Finish();
            Check("Reveal the drawn Lapi " + label, ai.OnSelectChain(new[] { top },
                new[] { Desc(Lapi, 0) }, new[] { false }, 0) == 0);
            Link(top, 0);
            Move(top, CardLocation.MonsterZone);
            top.Sequence = 1;
            bot.MonsterZone[1] = top;
            duel.SummoningCards.Add(top);
            ai.OnSpSummoned();
            duel.SummoningCards.Clear();
            Finish();
            Check("Use Lapi's summon draw " + label, ai.OnSelectEffectYn(top, Desc(Lapi, 1)));
            Link(top, 1, true);
            ai.OnDraw(0);
            Finish();
            Check("Make protected Bets after Lapi " + label, Summon(Bets));
            var pair = ai.OnSelectCard(new[] { top, carol }, 2, 2, HintMsg.XyzMaterial, false);
            Check("Use Carol and Lapi without spending Cielo " + label, pair.Contains(carol) && pair.Contains(top) &&
                bot.Hand.Count(c => c.IsCode(Cielo)) == 3);
        }
    }

    private static void Stacking()
    {
        Start();
        var pot = Card(Desires, CardLocation.Hand);
        var stars = Card(Stars, CardLocation.Hand);
        var lapi = Card(Lapi, CardLocation.Deck);
        var cielo = Card(Cielo, CardLocation.Deck);
        var lights = Card(Lights, CardLocation.Deck);
        Check("Stars accepts live opener", Offer(stars));
        Link(stars, 0, false);
        Finish(true);
        Check("Negated Stars leaves no known top", Offer(pot));
        Link(stars, 0, true);
        Check("First Stars stacks Cielo", Pick(Desc(Stars, 2), lapi, cielo) == cielo);
        Finish(false);
        Check("Do not banish a prepared top", !Offer(pot));
        bot.MonsterZone[5] = Card(Bets, CardLocation.MonsterZone);
        Link(stars, 0, true);
        Check("With a boss ready stack Bright Lights", Pick(Desc(Stars, 2), lapi, lights) == lights);
        Finish(false);
        enemy.MonsterZone[0] = Card(89631139, CardLocation.MonsterZone, 1);
        Link(stars, 0, true);
        Check("Monster removal on demand", Pick(Desc(Stars, 2), lapi, Card(Sharna, CardLocation.Deck)).Id == Sharna);
        Finish(false);
        enemy.SpellZone[0] = Card(62089826, CardLocation.SpellZone, 1);
        Link(stars, 0, true);
        Check("Spell removal on demand", Pick(Desc(Stars, 2), lapi, Card(Kulshe, CardLocation.Deck)).Id == Kulshe);
        Finish(false);
        Check("Stars chooses the one-sided draw by its offered index",
            ai.OnSelectOption(new[] { Desc(Stars, 4), Desc(Stars, 3) }) == 0);
        Start();
        var city = Card(City, CardLocation.SpellZone);
        var trap = Card(14558127, CardLocation.Hand);
        var wing = Card(Lapi, CardLocation.Hand);
        bot.Hand.Add(trap);
        bot.Hand.Add(wing);
        bot.SpellZone[0] = city;
        Check("City accepts the hand loop", Offer(city));
        Link(city, 0, true);
        Check("City returns the summonable Lapi", Pick(HintMsg.ToDeck, trap, wing) == wing);
        Check("City chooses top even when second", ai.OnSelectOption(new[] { Desc(City, 5), Desc(City, 4) }) == 1);
        Finish(false);
        var burial = Card(35726888, CardLocation.Hand);
        Check("Burial accepted", Offer(burial));
        Link(burial, 0, true);
        Check("Burial sends Bright Lights", Pick(HintMsg.ToGrave, Card(Stars, CardLocation.Deck), lights) == lights);
        Finish(false);
    }

    private static void PositionsAndCosts()
    {
        Start();
        var carol = Card(Carol, CardLocation.Hand);
        Check("Normal Carol", Offer(carol, 0, ExecutorType.Summon));
        Check("Use the no-tribute procedure", ai.OnSelectOption(new[] { 0, Desc(Carol, 1) }) == 1);
        Check("Cancel a tribute offer", Executor.OnSelectTribute(new[] { carol }, 1, 1, HintMsg.Release, true).Count == 0);
        Check("Do not retry a refused summon", !Offer(carol, 0, ExecutorType.Summon));
        Check("The rejection arms no further option", Executor.OnSelectOption(new[] { 0, Desc(Carol, 1) }) == -1);
        bot.MonsterZone[0] = Card(Carol, CardLocation.MonsterZone);
        bot.MonsterZone[1] = Card(Sharna, CardLocation.MonsterZone);
        var bets = Card(Bets, CardLocation.Extra);
        bot.MonsterZone[5] = Card(Jackpot, CardLocation.MonsterZone);
        Check("Occupied Extra Monster Zone blocks No More Bets", !Offer(bets, 0, ExecutorType.SpSummon));
        bot.MonsterZone[5] = null;
        Check("Two Level 7s make No More Bets", Offer(bets, 0, ExecutorType.SpSummon));
        Check("Use the offered Extra Monster Zone",
            Executor.OnSelectPlace(Bets, 0, CardLocation.MonsterZone, 65) == 64);
        Start();
        var sword = Card(Sword, CardLocation.Hand);
        bot.Hand.Add(Card(Carol, CardLocation.Hand));
        Check("Keep the only Carol", !Offer(sword) && !ai.HaveSelectedCards());
        bot.Hand.Add(Card(Sharna, CardLocation.Hand));
        bot.Hand.Add(Card(Sharna, CardLocation.Hand));
        Check("Draw from duplicate", Offer(sword));
        Check("Pay with duplicate Sharna", Pick(HintMsg.Remove, bot.Hand.ToArray()).Id == Sharna);
        Start();
        var beast = Card(30397787, CardLocation.Hand);
        Check("Alternate printing summons", beast.Id == Beast && Offer(beast));
        beast = Card(Beast, CardLocation.MonsterZone);
        bot.MonsterZone[0] = beast;
        Check("Decline empty wipe", !Offer(beast, 1, ExecutorType.Activate));
        var target = Card(8240199, CardLocation.MonsterZone, 1);
        enemy.MonsterZone[0] = target;
        Check("Clear a blocker", Offer(beast, 1, ExecutorType.Activate));
        bot.Hand.Add(Card(Carol, CardLocation.Hand));
        bot.Hand.Add(Card(Lights, CardLocation.Hand));
        Check("Do not discard without a target", !Offer(beast, 2, ExecutorType.Activate));
        Link(Card(10045474, CardLocation.SpellZone, 1), 0, false);
        duel.ChainTargets.Add(beast);
        Check("Protect a targeted Beast", Offer(beast, 2, ExecutorType.Activate));
        Check("Discard the trap for its grave effect", Pick(HintMsg.Discard, bot.Hand.ToArray()).Id == Lights);
    }

    private static void DrawModesAndBosses()
    {
        const int squeeze = 47605577;
        Start();
        var copy = Card(squeeze, CardLocation.Hand);
        Check("Use Squeeze for the opening draw", Offer(copy));
        Check("Immediate draw can be offered first",
            ai.OnSelectOption(new[] { Desc(squeeze, 2), Desc(squeeze, 1) }) == 0);
        Link(copy, 0, true);
        Finish(false);
        Check("Keep another copy for their turn", !Offer(Card(squeeze, CardLocation.Hand)));
        Check("City returns when not controlling No More Bets",
            ai.OnSelectOption(new[] { Desc(City, 2), Desc(City, 1) }) == 1);
        var boss = Card(Bets, CardLocation.MonsterZone);
        bot.MonsterZone[5] = boss;
        Check("City prefers the free draw",
            ai.OnSelectOption(new[] { Desc(City, 2), Desc(City, 1) }) == 0);
        Check("No More Bets lacks material", !Offer(boss, 2, ExecutorType.Activate));
        boss.RawOverlays.Add(Lights);
        Check("Draw with the material", Offer(boss, 2, ExecutorType.Activate));
        Link(Card(8240199, CardLocation.MonsterZone, 1), 0, false);
        Check("Keep draw triggers outside a chain", !Offer(boss, 2, ExecutorType.Activate));
        Check("Replace a search on resolution", ai.OnSelectEffectYn(boss, Desc(Bets, 1)));
        Finish(false);
        Start();
        duel.Player = 1;
        duel.Turn = 2;
        Executor.OnNewTurn();
        var light = Card(Lights, CardLocation.SpellZone);
        bot.SpellZone[0] = light;
        var threat = Card(89631139, CardLocation.MonsterZone, 1);
        enemy.MonsterZone[0] = threat;
        var facedown = new ClientCard(0, CardLocation.MonsterZone, 1, (int)CardPosition.FaceDownDefence) { Controller = 1 };
        enemy.MonsterZone[1] = facedown;
        Check("Bright Lights answers deployment", Offer(light));
        Link(light, 0, true);
        var jackpot = Card(Jackpot, CardLocation.Extra);
        var bets = Card(Bets, CardLocation.Extra);
        Check("Summon No More Bets to the open extra zone", Pick(HintMsg.SpSummon, jackpot, bets) == bets);
        Finish(false);
        Link(light, 0, true);
        bot.MonsterZone[5] = boss;
        Check("Occupied extra zone leaves Jackpot as backup", Pick(HintMsg.SpSummon, jackpot, bets) == jackpot);
        Finish(false);
        var removal = Card(Sharna, CardLocation.MonsterZone);
        Check("Sharna activates", Offer(removal, 1, ExecutorType.Activate));
        Link(removal, 1, false);
        Check("Sharna targets a visible threat", Pick(HintMsg.ToDeck, facedown, threat) == threat);
        Finish(false);
        Start();
        duel.Player = 1;
        var fullMoon = Card(Jackpot, CardLocation.MonsterZone);
        bot.MonsterZone[0] = fullMoon;
        enemy.MonsterZone[0] = threat;
        enemy.MonsterZone[1] = facedown;
        Check("Jackpot without material holds", !Offer(fullMoon, 1, ExecutorType.Activate));
        fullMoon.RawOverlays.AddRange(new[] { Sharna, Kulshe });
        Check("Jackpot responds to a hand summon", Offer(fullMoon, 1, ExecutorType.Activate));
        Link(fullMoon, 1, false);
        var materials = new[] { Card(Sharna, CardLocation.Overlay), Card(Kulshe, CardLocation.Overlay) };
        Check("Use two offered materials against two cards",
            ai.OnSelectCard(materials, 1, 2, HintMsg.ToGrave, false).Count == 2);
        duel.SolvingChainIndex = 1;
        Check("Keep the exact mandatory return count",
            ai.OnSelectCard(new[] { facedown, threat }, 2, 2, HintMsg.ToDeck, false).Count == 2);
        Finish(false);
        var omega = Card(6195332, CardLocation.MonsterZone);
        bot.MonsterZone[0] = omega;
        omega.RawOverlays.AddRange(new[] { Sharna, Kulshe });
        Check("Ptolemy can return two monsters", Offer(omega, 1, ExecutorType.Activate));
        Link(omega, 1, false);
        Check("Ptolemy pays the offered overlay count",
            ai.OnSelectCard(materials, 1, 2, HintMsg.ToGrave, false).Count == 2);
        Check("Ptolemy retains the priority target if only one is required",
            Pick(HintMsg.ToDeck, facedown, threat) == threat);
        Finish(false);
    }

    private static void AttachBanishments()
    {
        Start();
        var arise = Card(48626373, CardLocation.MonsterZone);
        bot.MonsterZone[2] = arise;
        // The four attachment prompts from the masked Arena observation all
        // offered multiple Level 7s banished face-down by Pot of Desires.
        foreach (int latest in new[] { Stars, Kulshe, Carol, Stars })
        {
            Link(arise, 1, true);
            var choices = new[] { latest, Lights, Cielo, Sword, 30271097, Stars, 47605577,
                Kulshe, Lapi, Carol, 47605577, Lapi }.Select(id => Card(id, CardLocation.Removed)).ToList();
            foreach (var hidden in choices.Skip(2))
                hidden.Position = (int)CardPosition.FaceDownDefence;
            var unknown = new ClientCard(0, CardLocation.Removed, 0, (int)CardPosition.FaceDownDefence) { Controller = 1 };
            choices.Add(unknown);
            var result = Executor.OnSelectXyzMaterial(choices, 1, 1);
            Check("Arise-Heart attaches exactly one offered card " + latest,
                result.Count == 1 && choices.Contains(result[0]) && result[0].IsFacedown() && result[0].Controller == 0);
            Check("Arise-Heart avoids fallback through GameAI " + latest,
                Pick(HintMsg.XyzMaterial, choices.ToArray()) == result[0]);
            Finish(false);
        }
        var bodies = new[] { Card(Carol, CardLocation.MonsterZone), Card(Lapi, CardLocation.MonsterZone),
            Card(Cielo, CardLocation.MonsterZone) };
        Check("A single material offer stays single", Executor.OnSelectXyzMaterial(bodies, 1, 1).Count == 1);
        Check("Normal Rank 7 still takes two", Executor.OnSelectXyzMaterial(bodies, 2, 99).Count == 2);
    }

    private static void DrawRestrictions()
    {
        // c11333460 and c47828069 install the LIGHT Xyz restriction in drop,
        // after drawing. Neither the hand trigger nor the draw cost applies it.
        foreach (int id in new[] { Carol, Lapi })
        {
            int offset = id == Carol ? 2 : 1;
            Start();
            var hand = Card(id, CardLocation.Hand);
            Check("Hand summon offered " + id, Offer(hand));
            Link(hand, 0);
            Finish();
            Monster(id, 0);
            Monster(Sharna, 1);
            Monster(Kulshe, 2);
            Check("Summoning alone leaves Arise-Heart available " + id, Summon(Arise));

            foreach (bool negate in new[] { true, false })
            {
                Start();
                var draw = Monster(id, 0);
                Monster(Sharna, 1);
                Monster(Kulshe, 2);
                Check("Draw offer " + id + " negate=" + negate, Offer(draw, offset));
                Link(draw, offset);
                Finish(negate);
                Check("Only a resolved draw locks DARK Xyz " + id + " negate=" + negate,
                    Summon(Arise) == negate);
                if (!negate)
                {
                    Check("LIGHT Rank 7 remains available " + id, !ai.HaveSelectedCards() && Summon(NoMoreBets));
                    ai.CleanSelectMaterials();
                    NextTurn();
                    NextTurn();
                    Check("Draw restriction expires " + id, Summon(Arise));
                }
            }
        }
    }

    private static void OpponentXyz()
    {
        // Lapi's third effect offers a LIGHT Rank 7 on the opponent's turn.
        // Re-evaluate the actual summon list when the lower link resolves.
        Start();
        NextTurn();
        var lapi = Monster(Lapi, 0);
        Monster(Sharna, 1);
        Check("Lapi still draws on the opponent turn", Offer(lapi, 1));
        Link(lapi, 1);
        Finish();
        Check("Lapi holds acceleration on an empty field", !Offer(lapi, 2));
        Monster(BlueEyes, 0, 1);
        Monster(Magician, 1, 1);
        Check("Lapi responds to deployment", Offer(lapi, 2));
        Link(lapi, 2);
        duel.SolvingChainIndex = 1;
        Check("Take Jackpot for two opposing monsters",
            Pick(HintMsg.SpSummon, Extra(Number76), Extra(NoMoreBets), Extra(Jackpot)) == Extra(Jackpot));
        Finish();

        Start();
        NextTurn();
        lapi = Monster(Lapi, 0);
        Monster(Sharna, 1);
        Monster(Kulshe, 2);
        Monster(BlueEyes, 0, 1);
        Monster(Magician, 1, 1);
        Monster(Carol, 2, 1);
        Check("Three bodies permit Lapi's Ptolemy play", Offer(lapi, 2));
        Link(lapi, 2);
        Link(Card(RunickTip, CardLocation.SpellZone, 1), 0);
        duel.SolvingChainIndex = 2;
        Executor.OnChainSolved(2);
        duel.SolvingChainIndex = 1;
        Check("Lapi chooses Ptolemy once the higher search link has resolved",
            Pick(HintMsg.SpSummon, Extra(Jackpot), Extra(NoMoreBets), Extra(Ptolemy)) == Extra(Ptolemy));
        Finish(remaining: 1);

        Start();
        NextTurn();
        lapi = Monster(Lapi, 0);
        Monster(Sharna, 1);
        Link(Card(RunickTip, CardLocation.SpellZone, 1), 0);
        Check("Lapi responds to a pending search", Offer(lapi, 2));
        Link(lapi, 2);
        duel.SolvingChainIndex = 2;
        Check("No More Bets can replace a pending lower search link",
            Pick(HintMsg.SpSummon, Extra(Jackpot), Extra(NoMoreBets)) == Extra(NoMoreBets));
        Finish();

        Start();
        NextTurn();
        lapi = Monster(Lapi, 0);
        Monster(Sharna, 1);
        Monster(BlueEyes, 0, 1);
        Monster(Magician, 1, 1);
        foreach (int id in new[] { BlueEyes, Magician, Carol, Kulshe })
            enemy.Graveyard.Add(Card(id, CardLocation.Grave, 1));
        Check("Lapi can accelerate into graveyard interaction", Offer(lapi, 2));
        Link(lapi, 2);
        duel.SolvingChainIndex = 1;
        Check("Four graveyard monsters favor Number 76",
            Pick(HintMsg.SpSummon, Extra(Jackpot), Extra(Number76)) == Extra(Number76));
        Finish();
        var number = Monster(Number76, 0);
        bot.MonsterZone[1] = null;
        number.RawOverlays.AddRange(new[] { Lapi, Sharna });
        var revived = enemy.Graveyard[1];
        Link(Card(Reborn, CardLocation.SpellZone, 1), 0);
        duel.ChainTargets.Add(revived);
        Check("Number 76 answers Monster Reborn", Offer(number));
        Link(number, 0);
        Check("Attach the targeted card before detaching at resolution",
            Pick(HintMsg.XyzMaterial, enemy.Graveyard.ToArray()) == revived);
        Finish();
    }

    private static void CieloRecovery()
    {
        foreach (string state in new[] { "last two cards", "Lights and Fallen", "Winda", "Baronne", "no Raise Moon Xyz" })
        {
            if (state == "Lights and Fallen")
                Open(Carol, Carol, Cielo, Lights, Fallen);
            else
                Open(Carol, Carol, Cielo);
            if (state == "Winda" || state == "Baronne")
            {
                duel.Turn = 2;
                Monster(state == "Winda" ? 94977269 : 84815190, 0, 1);
            }
            if (state == "no Raise Moon Xyz")
                foreach (var xyz in bot.ExtraDeck.Where(c => c.IsCode(Bets, Jackpot)).ToList())
                    Dump(xyz.Id);
            var prior = bot.Hand[0];
            var spare = bot.Hand[1];
            var cielo = bot.Hand[2];
            // Enter at Carol's Normal Summon, independent of opening order.
            duel.LastSummonPlayer = 0;
            ai.OnSummoning();
            Move(prior, CardLocation.MonsterZone);
            bot.MonsterZone[0] = prior;
            Check("Use Carol before Ash " + state, ai.OnSelectEffectYn(prior, Desc(Carol, 2)));
            Link(prior, 2);
            var ash = Card(14558127, CardLocation.Hand, 1);
            Link(ash, null);
            ash.Location = CardLocation.Grave;
            enemy.Graveyard.Add(ash);
            duel.NegatedChainIndexList.Add(1);
            Finish();
            Activate(Idle(), cielo, Desc(Cielo, 1));
            if (state == "Winda" || state == "no Raise Moon Xyz")
            {
                Check("Do not spend the spare Carol without a conversion " + state,
                    ai.OnSelectIdleCmd(duel.MainPhase).Action == MainPhaseAction.MainAction.ToEndPhase &&
                    Prediction() == null && !ai.HaveSelectedCards());
                NextTurn();
                NextTurn();
                var fresh = Idle();
                fresh.SummonableCards.Add(spare);
                Activate(fresh, cielo, Desc(Cielo, 1));
                Planned("Keep the refreshed Normal Summon " + state, MainPhaseAction.MainAction.Summon, 0);
                continue;
            }

            Planned("Recover with hand Cielo after Ash " + state, MainPhaseAction.MainAction.Activate, 0);
            Link(cielo, 1);
            var costs = bot.Hand.Where(c => c != cielo).Concat(new[] { prior }).ToArray();
            if (state != "Lights and Fallen")
                Array.Reverse(costs);
            Check("Pay with only the spare hand Carol " + state, Pick(HintMsg.ToDeck, costs) == spare);
            Move(spare, CardLocation.Deck);
            bot.Deck.Insert(0, spare);
            if (state == "Baronne")
            {
                Link(enemy.MonsterZone[0], 1, true);
                duel.NegatedChainIndexList.Add(1);
                Move(cielo, CardLocation.Grave);
                Finish();
                Check("Baronne leaves the cost paid without a phantom summon",
                    Prediction() == null && !ai.HaveSelectedCards() && bot.Deck[0] == spare &&
                    bot.Hand.Count == 0 && bot.Graveyard.Contains(cielo) && bot.GetMonsters().Single() == prior);
                continue;
            }
            Move(cielo, CardLocation.MonsterZone);
            cielo.Sequence = 1;
            bot.MonsterZone[1] = cielo;
            duel.SummoningCards.Add(cielo);
            ai.OnSpSummoned();
            duel.SummoningCards.Clear();
            Finish();
            Check("Use Cielo after Carol was denied " + state,
                ai.OnSelectChain(new[] { cielo }, new[] { Desc(Cielo, 2) }, new[] { false }, 0) == 0);
            Link(cielo, 2, true);
            bot.Deck.RemoveAt(bot.Deck.Count - 1);
            bot.Hand.Add(Card(14558127, CardLocation.Hand));
            ai.OnDraw(0);
            Finish();
            var main = Idle();
            main.SpecialSummonableCards.Add(Extra(Jackpot));
            Extra(Bets).ActionIndex[1] = 1;
            main.SpecialSummonableCards.Add(Extra(Bets));
            Planned("Convert after Cielo " + state, MainPhaseAction.MainAction.SpSummon, 1);
            var pair = ai.OnSelectCard(new[] { prior, cielo }, 2, 2, HintMsg.XyzMaterial, false);
            Check("Preserved both Rank 7 materials " + state, pair.Count == 2 && pair.Contains(prior) &&
                pair.Contains(cielo) && Executor.OnSelectPlace(Bets, 0, CardLocation.MonsterZone, 0x41) == 64);
        }
    }

    private static void DeniedDrawConversion()
    {
        const int ash = 14558127;
        foreach (int id in new[] { Lapi, Carol })
        foreach (int turn in new[] { 1, 2, 3 })
        foreach (bool denied in new[] { true, false })
        {
            Start();
            duel.Turn = turn;
            duel.Phase = turn == 1 ? DuelPhase.Main1 : DuelPhase.Main2;
            Monster(Bets, 5);
            var prior = Monster(id == Lapi ? Carol : Lapi, 0);
            var cielo = Monster(Cielo, 1);
            Link(prior, prior.Id == Carol ? 2 : 1);
            if (denied)
            {
                var response = Card(ash, CardLocation.Hand, 1);
                Link(response, null);
                response.Location = CardLocation.Grave;
                enemy.Graveyard.Add(response);
                duel.NegatedChainIndexList.Add(1);
            }
            else
            {
                enemy.Graveyard.Add(Card(Magician, CardLocation.Grave, 1));
                ai.OnDraw(0);
            }
            Finish();
            Link(cielo, 2, true);
            var third = Card(id, CardLocation.Hand);
            bot.Hand.Add(third);
            ai.OnDraw(0);
            Finish();
            string label = third.Name + " turn " + turn + " previous draw denied=" + denied;
            Check("Take the fresh hand summon " + label, ai.OnSelectEffectYn(third, Desc(id, 0)));
            Link(third, 0);
            Move(third, CardLocation.MonsterZone);
            third.Sequence = 2;
            bot.MonsterZone[2] = third;
            Finish();
            int offset = id == Carol ? 2 : 1;
            Check("Skip only for an unlocked Arise-Heart " + label,
                ai.OnSelectChain(new[] { third }, new[] { Desc(id, offset) }, new[] { false }, 0) == (denied ? -1 : 0));
            if (denied)
            {
                Check("Fallback still accepts Arise-Heart " + label, Summon(Arise));
                ai.CleanSelectMaterials();
                var main = Idle();
                main.SpecialSummonableCards.Add(Extra(Jackpot));
                Extra(Arise).ActionIndex[1] = 1;
                main.SpecialSummonableCards.Add(Extra(Arise));
                Planned("Convert after Ash " + label, MainPhaseAction.MainAction.SpSummon, 1);
                var offered = new[] { third, cielo, prior };
                var materials = ai.OnSelectCard(offered, 3, 3, HintMsg.XyzMaterial, false);
                Check("Exactly three offered sevens " + label, materials.Count == 3 && offered.All(materials.Contains));
            }
            else
            {
                Link(third, offset);
                Finish();
            }
            NextTurn();
            var fresh = Monster(id, 3);
            Check("Next turn accepts a fresh summon draw " + label, ai.OnSelectEffectYn(fresh, Desc(id, offset)));
        }

        foreach (int id in new[] { Lapi, Carol })
        {
            Open(id, ash, 97268402, 59438930);
            duel.Turn = 3;
            duel.Phase = DuelPhase.Main2;
            Monster(Bets, 5);
            Monster(Sharna, 0);
            Monster(Cielo, 1);
            duel.LastSummonPlayer = 0;
            ai.OnSummoning();
            enemy.Graveyard.Add(Card(ash, CardLocation.Grave, 1));
            var city = bot.SpellZone[0] = Card(City, CardLocation.SpellZone);
            Activate(Idle(), city, Desc(City, 0));
            Planned("City redraws a third body " + id, MainPhaseAction.MainAction.Activate, 0);
            var model = Prediction();
            Check("City forecasts neither a LIGHT lock nor a bonus draw " + id,
                !(bool)model.GetType().GetField("LightOnly").GetValue(model) &&
                (int)model.GetType().GetField("Unknown").GetValue(model) == 0);
        }

        foreach (string state in new[] { "token", "no grave", "Fallen", "missing", "already summoned" })
        {
            Start();
            Monster(Bets, 5);
            Monster(state == "token" ? 28674153 : Sharna, 0);
            Monster(Cielo, 1);
            var lapi = Monster(Lapi, 2);
            if (state != "no grave")
                enemy.Graveyard.Add(Card(ash, CardLocation.Grave, 1));
            if (state == "Fallen")
                bot.Hand.Add(Card(Fallen, CardLocation.Hand));
            if (state == "missing")
                Dump(Arise);
            if (state == "already summoned")
            {
                bot.ExtraDeck.Remove(Extra(Arise));
                Monster(Arise, 3);
            }
            Check("Lapi keeps the draw with " + state, ai.OnSelectEffectYn(lapi, Desc(Lapi, 1)));
        }
    }

    private static void LapiAfterTwoFusions()
    {
        const int beasts = 7894706, mudragon = 54757758;
        foreach (string state in new[] { "WATER", "LIGHT", "no Fallen", "other threat", "no JACKPOT",
            "controlled", "spent return", "attachment only", "spent Beasts", "pending search" })
        foreach (bool reverse in new[] { false, true })
        {
            bool set = state != "no Fallen" && state != "spent Beasts";
            Open(set ? new[] { Fallen } : new int[0]);
            duel.Turn = 3;
            if (set)
                SetSpellAt(bot.Hand.Single(), 0);
            NextTurn();
            // The five public Fusion materials are Raviel, Hamon, Uria,
            // Dark Magician and Red-Eyes Black Dragon.
            foreach (int id in new[] { 69890967, 32491822, 6007213, Magician, 74677422 })
                enemy.Graveyard.Add(Card(id, CardLocation.Grave, 1));
            var boss = EnemyFieldCard(state == "other threat" ? BlueEyes : beasts, CardLocation.MonsterZone, 0);
            var fusion = EnemyFieldCard(mudragon, CardLocation.MonsterZone, 1);
            if (state == "LIGHT")
                ObservedAttribute(fusion, CardAttribute.Light);
            if (state == "spent Beasts")
            {
                int slot = 0;
                foreach (int id in new[] { 14558127, 59438930, 97268402 })
                {
                    var target = Monster(id, slot);
                    slot += 2;
                    Link(boss, 0);
                    duel.CurrentChainInfo[0].Targets.Add(target);
                    Disable(target);
                    Finish();
                }
            }
            if (state == "no JACKPOT")
                while (bot.HasInExtra(Jackpot))
                    Dump(Jackpot);
            if (state == "controlled" || state == "spent return" || state == "attachment only")
            {
                var old = Extra(Jackpot);
                bot.ExtraDeck.Remove(old);
                Move(old, CardLocation.MonsterZone);
                bot.MonsterZone[0] = old;
                if (state != "controlled")
                {
                    // Prior trigger after a summon from hand or a non-draw
                    // departure from the opponent's Deck. Only the return
                    // spends its shared use when Solemn Strike negates it.
                    if (state == "spent return")
                        old.RawOverlays.Add(Carol);
                    Link(old, state == "spent return" ? 1 : 2);
                    if (state == "spent return")
                    {
                        old.RawOverlays.Clear();
                        bot.Graveyard.Add(Card(Carol, CardLocation.Grave));
                    }
                    var strike = enemy.SpellZone[0] = Card(40605147, CardLocation.SpellZone, 1);
                    Link(strike, null, true);
                    enemy.LifePoints -= 1500;
                    duel.NegatedChainIndexList.Add(1);
                    bot.MonsterZone[0] = null;
                    Move(old, CardLocation.Grave);
                    Finish();
                    enemy.SpellZone[0] = null;
                    strike.Location = CardLocation.Grave;
                    enemy.Graveyard.Add(strike);
                }
            }
            var lapi = Monster(Lapi, 1);
            Link(lapi, 1, true);
            ai.OnDraw(0);
            Finish();
            var cielo = Monster(Cielo, 3);
            Link(cielo, 2, true);
            ai.OnDraw(0);
            Finish();
            if (state == "pending search")
                Link(enemy.SpellZone[0] = Card(32807846, CardLocation.SpellZone, 1), null);
            string label = state + " reverse=" + reverse;
            Check("Lapi after two Fusions " + label, enemy.Graveyard.Count(c => c.IsMonster()) == 5 &&
                bot.HasInExtra(Ecclesia) && ai.OnSelectChain(new[] { lapi }, new[] { Desc(Lapi, 2) }, new[] { false }, 0) == 0);
            Link(lapi, 2, true);
            var offers = state == "no JACKPOT" ? new[] { Extra(Number76), Extra(Bets) } :
                new[] { Extra(Number76), Extra(Bets), Extra(Jackpot) };
            if (reverse)
                Array.Reverse(offers);
            int expected = state == "LIGHT" || state == "no Fallen" || state == "pending search" ? Bets :
                state == "WATER" || state == "spent Beasts" || state == "attachment only" ? Jackpot : Number76;
            Check("Prefer a live Beasts return over Gradielle " + label, Pick(HintMsg.SpSummon, offers) == Extra(expected));
            var pair = ai.OnSelectCard(new[] { cielo, lapi }, 2, 2, HintMsg.XyzMaterial, false);
            Check("Use the two drawn Level 7s " + label, pair.Count == 2 && pair.Contains(lapi) && pair.Contains(cielo));
            Finish();
        }
    }

    private static void LapiReturnWindow()
    {
        const int falcon = 86221741, baronne = 84815190, infinity = 10443957, beasts = 7894706;
        foreach (string state in new[] { "Falcon", "no Bets", "ordinary", "two negates", "spent",
            "Fallen in hand", "Fallen set", "Crow resolved", "no banishes" })
        foreach (bool reverse in new[] { false, true })
        {
            Start();
            if (state == "no Bets")
                while (bot.HasInExtra(Bets))
                    Dump(Bets);
            if (state == "Fallen in hand")
                bot.Hand.Add(Card(Fallen, CardLocation.Hand));
            if (state == "Fallen set")
            {
                var set = bot.SpellZone[0] = Card(Fallen, CardLocation.SpellZone);
                set.Position = (int)CardPosition.FaceDownDefence;
            }
            NextTurn();
            var lapi = Monster(Lapi, 0);
            var carol = Monster(Carol, 1);
            if (state == "two negates" || state == "spent")
            {
                var fleur = Monster(baronne, 0, 1);
                var dragon = Monster(infinity, 1, 1);
                if (state == "two negates")
                    dragon.RawOverlays.Add(58069384);
                if (state == "spent")
                {
                    // Baronne answered an earlier Ash. Infinity has no
                    // material left. Neither can answer the next return.
                    var search = enemy.SpellZone[0] = Card(32807846, CardLocation.SpellZone, 1);
                    Link(search, null);
                    var ash = Card(14558127, CardLocation.Hand);
                    Link(ash, null);
                    ash.Location = CardLocation.Grave;
                    bot.Graveyard.Add(ash);
                    Link(fleur, 1);
                    duel.NegatedChainIndexList.Add(2);
                    Finish();
                    enemy.SpellZone[0] = null;
                    search.Location = CardLocation.Grave;
                    enemy.Graveyard.Add(search);
                }
            }
            else
            {
                duel.Phase = DuelPhase.End;
                Monster(state.StartsWith("Fallen", StringComparison.Ordinal) ? beasts :
                    state == "Crow resolved" || state == "no banishes" ? 27572350 :
                    state == "ordinary" ? BlueEyes : falcon, 0, 1);
            }
            var stars = Card(Stars, CardLocation.Grave);
            if (state == "Crow resolved" || state == "no banishes")
                bot.Graveyard.Add(stars);
            string label = state + " reverse=" + reverse;
            Check("Lapi takes the opponent-turn window " + label,
                ai.OnSelectChain(new[] { lapi }, new[] { Desc(Lapi, 2) }, new[] { false }, 0) == 0);
            Link(lapi, 2);
            if (state == "Crow resolved")
            {
                // A higher link supplies Dis Pater with our banished card.
                var crow = Card(24508238, CardLocation.Hand, 1);
                Link(crow, null, true);
                crow.Location = CardLocation.Grave;
                enemy.Graveyard.Add(crow);
                duel.CurrentChainInfo[1].Targets.Add(stars);
                bot.Graveyard.Remove(stars);
                Move(stars, CardLocation.Removed);
                Executor.OnChainSolved(2);
            }
            duel.SolvingChainIndex = 1;
            var offers = state == "no Bets" ? new[] { Extra(Jackpot) } :
                reverse ? new[] { Extra(Bets), Extra(Jackpot) } : new[] { Extra(Jackpot), Extra(Bets) };
            bool protect = state == "Falcon" || state == "two negates" || state == "Fallen in hand" || state == "Crow resolved";
            Check("Recheck the offered Xyz at resolution " + label,
                Pick(HintMsg.SpSummon, offers) == Extra(protect ? Bets : Jackpot));
            var materials = ai.OnSelectCard(new[] { carol, lapi }, 2, 2, HintMsg.XyzMaterial, false);
            Check("Commit only Lapi and Carol " + label, materials.Count == 2 &&
                materials.Contains(lapi) && materials.Contains(carol) &&
                Executor.OnSelectPlace(protect ? Bets : Jackpot, 0, CardLocation.MonsterZone, 0x41) == (protect ? 64 : 1));
            Finish(remaining: 1);
        }
    }

    private static void LapiSearchWindow()
    {
        const int rota = 32807846, sage = 8240199, wishes = 80326401;
        const int terraforming = 73628505, soul = 7044562, ophion = 91279700, heliotrope = 77542832;
        foreach (string state in new[] { "ROTA", "Terraforming", "Card of the Soul", "Ophion", "Sage",
            "Wishes", "Runick Tip", "negated ROTA", "Sage discard", "Wishes equip", "Runick summon" })
        foreach (bool reverse in new[] { false, true })
        {
            Start();
            NextTurn();
            var lapi = Monster(Lapi, 0);
            var carol = Monster(Carol, 1);
            // Keep an enemy body in play. An empty field would choose Bets
            // independently of the search and mask a missing lower link.
            var dragon = Monster(BlueEyes, 0, 1);
            if (state == "Sage")
                Link(Monster(sage, 1, 1), null);
            else if (state == "Ophion")
            {
                var xyz = Monster(ophion, 1, 1);
                xyz.RawOverlays.Add(heliotrope);
                Link(xyz, 0);
                xyz.RawOverlays.RemoveAt(0);
                enemy.Graveyard.Add(Card(heliotrope, CardLocation.Grave, 1));
            }
            else if (state == "Sage discard")
            {
                var target = Monster(Lapi, 1, 1);
                var cost = Card(sage, CardLocation.Hand, 1);
                Link(cost, null);
                cost.Location = CardLocation.Grave;
                enemy.Graveyard.Add(cost);
                duel.CurrentChainInfo[0].Targets.Add(target);
            }
            else if (state == "Wishes equip")
            {
                var cost = Card(wishes, CardLocation.Grave, 1);
                Link(cost, 1);
                cost.Location = CardLocation.Removed;
                enemy.Banished.Add(cost);
                duel.CurrentChainInfo[0].Targets.Add(dragon);
            }
            else
            {
                int id = state == "Wishes" ? wishes : state == "Terraforming" ? terraforming :
                    state == "Card of the Soul" ? soul : state.StartsWith("Runick", StringComparison.Ordinal) ? RunickTip : rota;
                var spell = enemy.SpellZone[0] = Card(id, CardLocation.SpellZone, 1);
                Link(spell, id == RunickTip ? (state == "Runick summon" ? 1 : 0) : id == wishes ? 0 : (int?)null);
                if (id == wishes)
                    enemy.Graveyard.Add(Card(Magician, CardLocation.Grave, 1));
            }
            string label = state + " reverse=" + reverse;
            bool search = state != "Sage discard" && state != "Wishes equip" && state != "Runick summon";
            int reply = ai.OnSelectChain(new[] { lapi }, new[] { Desc(Lapi, 2) }, new[] { false }, 0);
            Check("Lapi checks the activated effect " + label, reply == (search ? 0 : -1));
            if (!search)
            {
                Finish();
                continue;
            }

            Link(lapi, 2);
            if (state == "negated ROTA")
            {
                // Runick Tip finished above Lapi. Independently inject
                // the client's CL1 negation status to exclude both searches.
                var tip = enemy.SpellZone[1] = Card(RunickTip, CardLocation.SpellZone, 1);
                tip.Sequence = 1;
                Link(tip, 0, true);
                Executor.OnChainSolved(3);
                duel.NegatedChainIndexList.Add(1);
            }
            duel.SolvingChainIndex = 2;
            var offers = reverse ? new[] { Extra(Bets), Extra(Jackpot) } : new[] { Extra(Jackpot), Extra(Bets) };
            int expected = state == "negated ROTA" ? Jackpot : Bets;
            Check("Lapi covers only pending searches " + label, Pick(HintMsg.SpSummon, offers) == Extra(expected));
            var materials = ai.OnSelectCard(new[] { carol, lapi }, 2, 2, HintMsg.XyzMaterial, false);
            Check("Lapi converts the offered pair " + label,
                materials.Count == 2 && materials.Contains(lapi) && materials.Contains(carol) &&
                Executor.OnSelectPlace(expected, 0, CardLocation.MonsterZone, 0x41) == (expected == Bets ? 64 : 1));
            Finish(remaining: 2);
        }
    }

    private static void CostAndTarget()
    {
        Start();
        NextTurn();
        var arise = Monster(Arise, 0);
        var weak = Monster(Sharna, 0, 1);
        var threat = Monster(BlueEyes, 1, 1);
        arise.RawOverlays.AddRange(new[] { Carol, Lapi });
        Check("Arise-Heart cannot pay with two materials", !Offer(arise, 2));
        arise.RawOverlays.AddRange(new[] { Sharna, Kulshe });
        Check("Arise-Heart can answer a threat", Offer(arise, 2));
        Link(arise, 2);
        var overlays = arise.RawOverlays.Select(id => Card(id, CardLocation.Overlay)).ToArray();
        var paid = ai.OnSelectCard(overlays, 3, 3, HintMsg.RemoveXyz, false);
        Check("Detach three distinct materials", paid.Distinct().Count() == 3 && paid.All(overlays.Contains));
        foreach (var cost in paid)
            arise.RawOverlays.Remove(cost.Id);
        Check("Arise-Heart keeps its target through the detach cost",
            Pick(HintMsg.Remove, arise, weak, threat) == threat);
        Finish(true);
        var unrelated = Executor.OnSelectCard(new[] { arise, weak, threat }, 1, 1, HintMsg.Remove, false);
        Check("Negated Arise-Heart releases its target", unrelated == null);
    }

    private static void PhotonLine()
    {
        Start();
        Check("Skip the Photon climb on turn one", !Summon(Iris) && !Summon(Photon));
        NextTurn();
        NextTurn();
        var fresh = Monster(Jackpot, 0);
        fresh.RawOverlays.AddRange(new[] { Carol, Kulshe });
        var other = Monster(Number76, 1);
        other.RawOverlays.Add(Sharna);
        Check("Fresh Jackpot enables Iris", Summon(Iris));
        Check("Preserve Number 76 as a separate interaction",
            Pick(HintMsg.XyzMaterial, other, fresh) == fresh);
        ai.CleanSelectMaterials();
        var iris = Monster(Iris, 0);
        Check("Use the Xyz battle boost", Offer(iris, 1));
        Link(iris, 1);
        Finish();
        Check("Photon printing uses canonical ID", Extra(Photon).IsCode(Photon) && Summon(Photon));
        Check("Photon uses Iris", Pick(HintMsg.XyzMaterial, iris) == iris);
        ai.CleanSelectMaterials();
        var photon = Monster(Photon, 0);
        photon.RawOverlays.AddRange(new[] { Iris, Jackpot, Carol, Kulshe });
        Check("No Full Armor without a worthwhile target", !Summon(Armor));
        duel.Phase = DuelPhase.Main2;
        var city = Card(City, CardLocation.SpellZone, 1);
        enemy.SpellZone[0] = city;
        var weak = Monster(Sharna, 0, 1);
        Check("Use Full Armor after battling", Summon(Armor));
        Check("Full Armor overlays Photon", Pick(HintMsg.XyzMaterial, photon) == photon);
        ai.CleanSelectMaterials();
        var armor = Monster(Armor, 0);
        armor.RawOverlays.Add(Photon);
        armor.RawOverlays.AddRange(photon.RawOverlays);
        Check("Save Full Armor removal before ZEUS", !Summon(Zeus));
        Check("Ignore Full Armor equip mode", !Offer(armor, 1));
        Check("Full Armor removal is live", Offer(armor, 2));
        Link(armor, 2);
        var costs = armor.RawOverlays.Select(id => Card(id, CardLocation.Overlay)).ToArray();
        var paid = Pick(HintMsg.RemoveXyz, costs);
        armor.RawOverlays.Remove(paid.Id);
        Check("Full Armor still targets the continuous spell after its cost",
            Pick(HintMsg.Destroy, weak, city) == city);
        Finish();
        enemy.SpellZone[0] = null;
        Check("Post-battle ZEUS is available after removal", Summon(Zeus));
        Check("ZEUS uses the material-rich base", Pick(HintMsg.XyzMaterial, other, armor) == armor);
    }

    private static void ZeusRecovery()
    {
        // c90448279 distinguishes the free destruction trigger (2) from the
        // two-material board wipe (1). The attach prompt occurs on resolution.
        Start();
        NextTurn();
        var zeus = Monster(Zeus, 0);
        Check("An empty ZEUS accepts its replacement material trigger", Offer(zeus, 2));
        Link(zeus, 2);
        duel.SolvingChainIndex = 1;
        var options = new[] { Card(Carol, CardLocation.Hand), Card(Lights, CardLocation.Deck), Extra(Jackpot) };
        var chosen = Pick(HintMsg.XyzMaterial, options);
        Check("ZEUS reload chooses the offered Lights", chosen == options[1]);
        var stars = Card(Stars, CardLocation.Deck);
        Check("ZEUS can load Stars when Lights is unavailable",
            Pick(HintMsg.XyzMaterial, Card(Carol, CardLocation.Deck), stars, Extra(Jackpot)) == stars);
        Finish();
        zeus.RawOverlays.Add(chosen.Id);
        Monster(Sharna, 0, 1);
        Check("ZEUS cannot spend a single material", !Offer(zeus, 1));
        zeus.RawOverlays.Add(Armor);
        Check("Do not wipe one ordinary monster", !Offer(zeus, 1));
        Monster(Magician, 1, 1);
        Monster(BlueEyes, 2, 1);
        Check("ZEUS answers opposing deployment", Offer(zeus, 1));
        Link(zeus, 1);
        zeus.RawOverlays.Clear();
        Check("Do not chain a second wipe without materials", !Offer(zeus, 1));
        Finish(true);
        Check("Negation does not refund the cost", !Offer(zeus, 1));
    }

    private static void SetSpellAt(ClientCard card, int slot)
    {
        CardLocation from = card.Location;
        if (from == CardLocation.Hand)
            bot.Hand.Remove(card);
        else if (from == CardLocation.Deck)
            bot.Deck.RemoveAt(bot.Deck.Count - 1);
        else if (from == CardLocation.SpellZone)
            bot.SpellZone[card.Sequence] = null;
        card.Location = CardLocation.SpellZone;
        card.Position = (int)CardPosition.FaceDownDefence;
        card.Sequence = slot;
        bot.SpellZone[slot] = card;
        ai.OnMove(card, 0, (int)from, 0, (int)CardLocation.SpellZone);
    }

    private static void LapiAgainstBeasts(string label, bool live, bool reverse)
    {
        var lapi = Monster(Lapi, 1);
        var cielo = Monster(Cielo, 3);
        Monster(7894706, 4, 1);
        duel.Phase = DuelPhase.End;
        ai.OnNewPhase();
        label += " reverse=" + reverse;
        Check("Lapi takes the End Phase window " + label,
            ai.OnSelectChain(new[] { lapi }, new[] { Desc(Lapi, 2) }, new[] { false }, 0) == 0);
        Link(lapi, 2, true);
        var offers = reverse ? new[] { Extra(Bets), Extra(Jackpot) } : new[] { Extra(Jackpot), Extra(Bets) };
        int expected = live ? Jackpot : Bets;
        Check("JACKPOT needs an available Fallen " + label,
            bot.HasInExtra(Ecclesia) && Pick(HintMsg.SpSummon, offers) == Extra(expected));
        var materials = ai.OnSelectCard(new[] { cielo, lapi }, 2, 2, HintMsg.XyzMaterial, false);
        Check("Use only Cielo and Lapi " + label, materials.Count == 2 && materials.Contains(lapi) &&
            materials.Contains(cielo) && Executor.OnSelectPlace(expected, 0, CardLocation.MonsterZone, 0x41) ==
            (live ? 1 : 64));
        Finish();
    }

    private static void FallenSetTiming()
    {
        foreach (string state in new[] { "Albion", "older", "both", "none", "older moved",
            "Albion moved", "replaced", "next turn" })
        foreach (bool reverse in new[] { false, true })
        {
            bool old = state == "older" || state == "both" || state == "older moved" || state == "replaced";
            Open(old ? new[] { Fallen } : new int[0]);
            if (old)
                SetSpellAt(bot.Hand.Single(), 0);
            NextTurn();
            if (state == "older moved")
                SetSpellAt(bot.SpellZone[0], 3);
            if (state == "replaced")
                Move(bot.SpellZone[0], CardLocation.Grave);
            if (state != "none" && state != "older" && state != "older moved")
            {
                var albion = Dump(Albion);
                duel.Phase = DuelPhase.End;
                ai.OnNewPhase();
                Check("Albion can set the remaining Fallen " + state, Offer(albion, 1));
                Link(albion, 1, true);
                var fresh = Card(Fallen, CardLocation.Deck);
                var choices = reverse ? new[] { 1153, 1190 } : new[] { 1190, 1153 };
                Check("Select the offered Set option " + state,
                    Pick(HintMsg.OperateCard, fresh) == fresh && ai.OnSelectOption(choices) == (reverse ? 0 : 1));
                SetSpellAt(fresh, state == "replaced" ? 0 : 3);
                Finish();
                if (state == "Albion moved")
                    SetSpellAt(fresh, 1);
                if (state == "next turn")
                {
                    NextTurn();
                    NextTurn();
                }
            }
            bool live = state == "older" || state == "older moved" || state == "both" || state == "next turn";
            LapiAgainstBeasts(state, live, reverse);
        }

        foreach (string state in new[] { "new Set", "hand", "full back row" })
        {
            bool protect = state != "hand";
            if (state == "full back row")
            {
                Open(Fallen, Lights, Lights, Lights, City, City);
                for (int i = 0; i < 5; ++i)
                    SetSpellAt(bot.Hand[1], i);
            }
            else
                Open(Fallen);
            duel.Turn = 2;
            if (state == "new Set")
                SetSpellAt(bot.Hand.Single(), 2);
            Monster(7894706, 0, 1);
            Monster(Carol, 0);
            Monster(Lapi, 1);
            Check("Own turn fallback checks Fallen availability " + state, Summon(Bets) == protect);
            ai.CleanSelectMaterials();
            var main = Idle();
            main.SpecialSummonableCards.Add(Extra(Jackpot));
            Extra(Bets).ActionIndex[1] = 1;
            main.SpecialSummonableCards.Add(Extra(Bets));
            Planned("Own turn planner checks Fallen availability " + state,
                MainPhaseAction.MainAction.SpSummon, protect ? 1 : 0);
        }
    }

    private static void FallenOath()
    {
        const int judgment = 41420027, baronne = 84815190, abyss = 9753964;
        const int herald = 79606837, infinity = 10443957, dragite = 9464441;
        foreach (string state in new[] { "resolved", "Abyss", "Judgment", "Baronne", "Herald",
            "Infinity", "Dragite", "next turn", "opponent only" })
        foreach (bool reverse in new[] { false, true })
        {
            Open(state == "opponent only" ? new[] { Fallen } : new[] { Fallen, Fallen });
            duel.Turn = 3;
            SetSpellAt(bot.Hand[0], 0);
            if (bot.Hand.Count != 0)
                SetSpellAt(bot.Hand[0], 1);
            NextTurn();
            if (state == "opponent only")
            {
                var target = Monster(Sharna, 0);
                var opposing = enemy.SpellZone[0] = Card(Fallen, CardLocation.SpellZone, 1);
                Link(opposing, null);
                enemy.Graveyard.Add(Card(Albion, CardLocation.Grave, 1));
                duel.CurrentChainInfo[0].Targets.Add(target);
                bot.MonsterZone[0] = null;
                Move(target, CardLocation.Grave);
                Finish();
                enemy.SpellZone[0] = null;
                opposing.Location = CardLocation.Grave;
                enemy.Graveyard.Add(opposing);
                LapiAgainstBeasts(state, true, reverse);
                continue;
            }

            // CL1 City, CL2 our older Fallen. Albion is paid regardless
            // of whether the activation or the effect is negated.
            int id = state == "Baronne" ? baronne : state == "Abyss" ? abyss :
                state == "Herald" ? herald : state == "Infinity" ? infinity : state == "Dragite" ? dragite : 0;
            var responder = id == 0 ? null : Monster(id, 0, 1);
            if (id == infinity)
                responder.RawOverlays.AddRange(new[] { 58069384, 70095154 });
            if (id == dragite)
                enemy.Graveyard.Add(Card(20001443, CardLocation.Grave, 1));
            var city = enemy.SpellZone[0] = Card(City, CardLocation.SpellZone, 1);
            Link(city, null);
            var first = bot.SpellZone[1];
            Check("Use the first Fallen in response to City " + state, Offer(first));
            first.Position = (int)CardPosition.FaceUpAttack;
            Link(first, null);
            Check("Send Albion for the first Fallen " + state,
                Pick(HintMsg.ToGrave, Extra(Ecclesia), Extra(Albion)) == Extra(Albion));
            var payment = Dump(Albion);
            var targets = enemy.GetFaceupMonsters().Concat(new[] { city }).ToArray();
            var chosen = Pick(HintMsg.Destroy, targets);
            Check("Target City or the opposing monster " + state, targets.Contains(chosen));
            duel.CurrentChainInfo[1].Targets.Add(chosen);
            if (state == "Judgment")
            {
                responder = enemy.SpellZone[1] = Card(judgment, CardLocation.SpellZone, 1);
                responder.Sequence = 1;
                enemy.LifePoints /= 2;
            }
            if (responder == null)
            {
                enemy.SpellZone[0] = null;
                city.Location = CardLocation.Grave;
                enemy.Graveyard.Add(city);
            }
            else
            {
                int? offset = id == baronne || id == dragite ? 1 :
                    id == herald || id == abyss ? 0 : (int?)null;
                Link(responder, offset, true);
                if (id == herald)
                {
                    // Its tribute moves the live object before resolution.
                    enemy.MonsterZone[0] = null;
                    responder.Location = CardLocation.Grave;
                    enemy.Graveyard.Add(responder);
                    ai.OnMove(responder, 1, (int)CardLocation.MonsterZone, 1, (int)CardLocation.Grave);
                }
                if (id == infinity)
                {
                    responder.RawOverlays.RemoveAt(0);
                    enemy.Graveyard.Add(Card(58069384, CardLocation.Grave, 1));
                }
                // Both protocol messages mark CL2 before CL3 is solved.
                // Abyss disables the targeted spell without negating activation.
                duel.NegatedChainIndexList.Add(2);
                if (id == abyss)
                {
                    duel.CurrentChainInfo[2].Targets.Add(first);
                    Disable(first);
                }
                else
                    Move(first, CardLocation.Grave);
            }
            Finish();
            if (first.Location == CardLocation.SpellZone)
                Move(first, CardLocation.Grave);
            if (state == "Judgment")
            {
                enemy.SpellZone[1] = null;
                responder.Location = CardLocation.Grave;
                enemy.Graveyard.Add(responder);
            }
            Check("Keep the first cost paid and the other copy Set " + state,
                bot.Graveyard.Contains(payment) && !bot.HasInExtra(Albion) && bot.SpellZone[0].IsFacedown());
            if (state == "next turn")
            {
                NextTurn();
                NextTurn();
            }
            LapiAgainstBeasts(state, state != "resolved" && state != "Abyss", reverse);
        }
    }

    private static void FallenAgainstBeasts()
    {
        foreach (string state in new[] { "fresh", "disabled", "second target", "spent disables" })
        foreach (bool reverse in new[] { false, true })
        {
            Open(Fallen);
            var fallen = bot.Hand.Single();
            SetSpellAt(fallen, 2);
            NextTurn();
            var boss = Monster(7894706, 0, 1);
            if (state == "disabled")
                Disable(boss);
            if (state == "spent disables")
            {
                foreach (int id in new[] { 14558127, 59438930, 97268402 })
                {
                    var target = Monster(id, bot.GetMonsterCount());
                    Link(boss, 0);
                    duel.CurrentChainInfo[0].Targets.Add(target);
                    Disable(target);
                    Finish();
                }
            }
            var other = state == "second target" ? Monster(BlueEyes, 1, 1) : null;
            bool destroy = other != null || state == "disabled";
            string label = state + " reverse=" + reverse;
            Check("Preserve Fallen against destruction protection " + label,
                ai.OnSelectChain(new[] { fallen }, new[] { 0 }, new[] { false }, 0) == (destroy ? 0 : -1));
            if (destroy)
            {
                fallen.Position = (int)CardPosition.FaceUpAttack;
                Link(fallen, null);
                Dump(Albion);
                var targets = enemy.GetMonsters().ToArray();
                if (reverse)
                    Array.Reverse(targets);
                Check("Destroy the vulnerable monster " + label, Pick(HintMsg.Destroy, targets) == (other ?? boss));
                Finish();
                continue;
            }
            Check("No premature cost or target " + label,
                bot.HasInExtra(Albion) && fallen.IsFacedown() && !ai.HaveSelectedCards());
            if (state == "spent disables")
                continue;

            var lapi = Monster(Lapi, 0);
            var cielo = Monster(Cielo, 1);
            duel.Phase = DuelPhase.End;
            ai.OnNewPhase();
            var offers = reverse ? new[] { lapi, fallen } : new[] { fallen, lapi };
            int choice = ai.OnSelectChain(offers, offers.Select(c => c == lapi ? Desc(Lapi, 2) : 0).ToArray(),
                new[] { false, false }, 0);
            Check("Take Lapi instead of spending Fallen " + label, choice == (reverse ? 0 : 1));
            Link(lapi, 2, true);
            var jackpot = Extra(Jackpot);
            Check("Fallen covers JACKPOT " + label, Pick(HintMsg.SpSummon, Extra(Bets), jackpot) == jackpot);
            var pair = ai.OnSelectCard(new[] { lapi, cielo }, 2, 2, HintMsg.XyzMaterial, false);
            Check("Convert both offered bodies " + label, pair.Contains(lapi) && pair.Contains(cielo));
            foreach (var card in pair)
            {
                bot.MonsterZone[card.Sequence] = null;
                Move(card, CardLocation.Overlay);
                jackpot.RawOverlays.Add(card.Id);
            }
            bot.ExtraDeck.Remove(jackpot);
            Move(jackpot, CardLocation.MonsterZone);
            bot.MonsterZone[0] = jackpot;
            Finish();

            Check("JACKPOT still returns the protected monster " + label, Offer(jackpot, 1));
            Link(jackpot, 1);
            var cost = Pick(HintMsg.RemoveXyz, lapi, cielo);
            jackpot.RawOverlays.Remove(cost.Id);
            Move(cost, CardLocation.Grave);
            Link(boss, 0);
            duel.CurrentChainInfo[1].Targets.Add(jackpot);
            duel.ChainTargets.Add(jackpot);
            Check("Now respond to the targeted disable " + label,
                ai.OnSelectChain(new[] { fallen }, new[] { 0 }, new[] { false }, 0) == 0);
            fallen.Position = (int)CardPosition.FaceUpAttack;
            Link(fallen, null);
            Check("Spend Albion on the actual dodge " + label,
                Pick(HintMsg.ToGrave, Extra(Ecclesia), Extra(Albion)) == Extra(Albion));
            Dump(Albion);
            var dodge = reverse ? new[] { jackpot, boss } : new[] { boss, jackpot };
            Check("Remove the targeted JACKPOT " + label, Pick(HintMsg.Destroy, dodge) == jackpot);
            duel.CurrentChainInfo[2].Targets.Add(jackpot);
            duel.SolvingChainIndex = 3;
            bot.MonsterZone[0] = null;
            Move(jackpot, CardLocation.Grave);
            jackpot.RawOverlays.Clear();
            Move(cost == lapi ? cielo : lapi, CardLocation.Grave);
            Executor.OnChainSolved(3);
            duel.SolvingChainIndex = 2;
            Executor.OnChainSolved(2);
            duel.SolvingChainIndex = 1;
            Check("The original JACKPOT link still returns Beasts " + label, Pick(HintMsg.ToDeck, boss) == boss);
            Finish(remaining: 1);
        }
    }

    private static void MudragonAndFallen()
    {
        const int mudragon = 54757758, beasts = 7894706;
        foreach (bool light in new[] { true, false })
        foreach (bool reverse in new[] { false, true })
        {
            Open(Fallen);
            SetSpellAt(bot.Hand.Single(), 0);
            NextTurn();
            var fusion = EnemyFieldCard(mudragon, CardLocation.MonsterZone, 0);
            if (light)
            {
                Link(fusion, null, true);
                ObservedAttribute(fusion, CardAttribute.Light);
                Finish();
            }
            LapiAgainstBeasts(light ? "LIGHT Mudragon" : "WATER Mudragon", !light, reverse);
        }

        foreach (string state in new[] { "LIGHT", "WATER", "disabled LIGHT" })
        {
            Open(Fallen);
            duel.Turn = 2;
            var fallen = bot.Hand.Single();
            var boss = EnemyFieldCard(beasts, CardLocation.MonsterZone, 0);
            var fusion = EnemyFieldCard(mudragon, CardLocation.MonsterZone, 1);
            if (state != "WATER")
                ObservedAttribute(fusion, CardAttribute.Light);
            if (state == "disabled LIGHT")
            {
                // A separate effect can keep the attribute LIGHT after
                // Mudragon's own attribute change has been disabled.
                EnemyFieldCard(56769674, CardLocation.SpellZone, 1);
                ObservedAttribute(boss, CardAttribute.Light);
                Disable(fusion);
            }
            bool protect = state == "LIGHT";
            Monster(Carol, 0);
            Monster(Lapi, 1);
            Check("Hand Fallen checks Mudragon " + state, Summon(Bets) == protect);
            ai.CleanSelectMaterials();

            // Test the response separately. Mudragon can change attribute
            // after we have chosen JACKPOT and before Beasts targets it.
            bot.MonsterZone[0] = bot.MonsterZone[1] = null;
            var jackpot = Monster(Jackpot, 0);
            jackpot.RawOverlays.AddRange(new[] { Carol, Lapi });
            Link(jackpot, 1);
            jackpot.RawOverlays.RemoveAt(0);
            bot.Graveyard.Add(Card(Carol, CardLocation.Grave));
            Link(boss, 0);
            duel.CurrentChainInfo[1].Targets.Add(jackpot);
            duel.ChainTargets.Add(jackpot);
            int response = ai.OnSelectChain(new[] { fallen }, new[] { 0 }, new[] { false }, 0);
            Check("Our Fallen must be able to target our own JACKPOT " + state, response == (protect ? -1 : 0));
            if (!protect)
            {
                Move(fallen, CardLocation.SpellZone);
                Link(fallen, null);
                Dump(Albion);
                Check("Dodge only with a legal target " + state,
                    Pick(HintMsg.Destroy, boss, jackpot) == jackpot);
            }
            Finish();
        }
    }

    private static void FragranceSetTiming()
    {
        const int fragrance = 58921041;
        foreach (string state in new[] { "active at Set", "later", "removed", "disabled", "disabled at Set",
            "moved", "older copy", "replacement trap", "next own turn", "next opposing turn" })
        foreach (bool reverse in new[] { false, true })
        {
            Open(state == "older copy" ? new[] { Fallen, Fallen } : new[] { Fallen });
            duel.Turn = 2;
            Executor.OnNewTurn();
            if (state == "older copy")
                SetSpellAt(bot.Hand[0], 0);
            ClientCard trap = null;
            if (state != "later")
            {
                trap = EnemyFieldCard(fragrance, CardLocation.SpellZone, 4);
                Link(trap, null);
                Finish();
                if (state == "disabled at Set")
                    Disable(trap);
            }
            SetSpellAt(bot.Hand.Single(), 2);
            NextTurn();
            if (state == "moved")
                SetSpellAt(bot.SpellZone[2], 3);
            if (state == "disabled")
                Disable(trap);
            if (state == "removed" || state == "replacement trap" || state == "disabled at Set")
            {
                enemy.SpellZone[4] = null;
                trap.Location = CardLocation.Grave;
                enemy.Graveyard.Add(trap);
                ai.OnMove(trap, 1, (int)CardLocation.SpellZone, 1, (int)CardLocation.Grave);
            }
            // The flag belongs to the Set card. A second active copy can
            // enforce the same flag, but cannot create one retroactively.
            if (state == "later" || state == "replacement trap" || state == "disabled at Set")
            {
                trap = EnemyFieldCard(fragrance, CardLocation.SpellZone, 1);
                Link(trap, null);
                Finish();
            }
            if (state == "next own turn" || state == "next opposing turn")
            {
                NextTurn();
                if (state == "next own turn")
                {
                    Monster(7894706, 4, 1);
                    Monster(Lapi, 1);
                    Monster(Cielo, 3);
                    Check("Fallen becomes live on our next turn under Fragrance", !Summon(Bets) && Summon(Jackpot));
                    ai.CleanSelectMaterials();
                    continue;
                }
                NextTurn();
            }
            bool live = state != "active at Set" && state != "moved" && state != "replacement trap";
            LapiAgainstBeasts("Fragrance " + state, live, reverse);
        }
    }

    private static void VillageLapi()
    {
        const int village = 68462976, veiler = 97268402, compulsory = 94192409;
        foreach (string state in new[] { "only Cielo", "Veiler", "disabled Veiler", "face-down Veiler",
            "no enemy caster", "disabled Village", "Veiler bounced", "Magician bounced",
            "spare Carol", "spent Cielo", "disabled Cielo", "second Cielo" })
        foreach (bool reverse in new[] { false, true })
        {
            Open(Fallen);
            duel.Turn = 3;
            SetSpellAt(bot.Hand.Single(), 2);
            NextTurn();
            var field = EnemyFieldCard(village, CardLocation.SpellZone, 5);
            if (state == "disabled Village")
                Disable(field);
            var magician = state == "no enemy caster" ? null : EnemyFieldCard(Magician, CardLocation.MonsterZone, 3);
            EnemyFieldCard(7894706, CardLocation.MonsterZone, 1);
            var lapi = Monster(Lapi, 0);
            var cielo = Monster(Cielo, 3);
            var support = state.Contains("Veiler") ? Monster(veiler, 4) : null;
            if (state == "disabled Veiler")
                Disable(support);
            if (state == "face-down Veiler")
                support.Position = (int)CardPosition.FaceDownDefence;
            bool spare = state == "spare Carol" || state == "spent Cielo" || state == "disabled Cielo" || state == "second Cielo";
            var third = spare ? Monster(state == "second Cielo" ? Cielo : Carol, 2) : null;
            if (state == "spent Cielo")
            {
                Link(cielo, 2, true);
                ai.OnDraw(0);
                Finish();
            }
            if (state == "disabled Cielo")
                Disable(cielo);

            duel.Phase = DuelPhase.End;
            ai.OnNewPhase();
            string label = state + " reverse=" + reverse;
            Check("Use Lapi in the Village End Phase " + label,
                ai.OnSelectChain(new[] { lapi }, new[] { Desc(Lapi, 2) }, new[] { false }, 0) == 0);
            Link(lapi, 2);
            if (state == "Veiler bounced" || state == "Magician bounced")
            {
                var trap = EnemyFieldCard(compulsory, CardLocation.SpellZone, 0);
                Link(trap, null, true);
                var target = support ?? magician;
                duel.CurrentChainInfo[1].Targets.Add(target);
                var owner = duel.Fields[target.Controller];
                owner.MonsterZone[target.Sequence] = null;
                target.Location = CardLocation.Hand;
                owner.Hand.Add(target.Controller == 0 ? target : Card(0, CardLocation.Hand, 1));
                ai.OnMove(target, target.Controller, (int)CardLocation.MonsterZone, target.Controller, (int)CardLocation.Hand);
                Executor.OnChainSolved(2);
            }

            // Village checks face-up Spellcasters after overlay. Disabled
            // monsters count, and JACKPOT itself is a Machine.
            bool blocked = state == "only Cielo" || state == "face-down Veiler" || state == "Veiler bounced";
            duel.SolvingChainIndex = 1;
            var offers = reverse ? new[] { Extra(Bets), Extra(Jackpot) } : new[] { Extra(Jackpot), Extra(Bets) };
            Check("Forecast Fallen access after the Village overlay " + label,
                Pick(HintMsg.SpSummon, offers) == Extra(blocked ? Bets : Jackpot));
            var materials = spare ? new[] { cielo, third, lapi } : new[] { cielo, lapi };
            if (reverse)
                Array.Reverse(materials);
            var pair = ai.OnSelectCard(materials, 2, materials.Length, HintMsg.XyzMaterial, false);
            Check("Keep a face-up Spellcaster when possible " + label,
                pair.Count == 2 && pair.Contains(lapi) && pair.All(materials.Contains) &&
                (spare ? pair.Count(c => c.IsCode(Cielo)) == (state == "second Cielo" ? 1 : 0) : pair.Contains(cielo)));
            Finish(remaining: 1);
        }
    }

    private static void VillagePlanner()
    {
        foreach (string state in new[] { "only Cielo", "Veiler", "disabled Veiler", "face-down Veiler",
            "no enemy caster", "disabled Village", "spare Carol", "disabled Cielo",
            "disabled Cielo without Bets", "second Cielo", "no caster" })
        foreach (bool reverse in new[] { false, true })
        {
            Open(Fallen);
            duel.Turn = 2;
            bool noBets = state == "disabled Cielo without Bets";
            if (noBets)
                while (bot.HasInExtra(Bets))
                    Dump(Bets);
            var field = EnemyFieldCard(68462976, CardLocation.SpellZone, 5);
            if (state == "disabled Village")
                Disable(field);
            if (state != "no enemy caster")
                EnemyFieldCard(Magician, CardLocation.MonsterZone, 3);
            EnemyFieldCard(7894706, CardLocation.MonsterZone, 1);
            var lapi = Monster(Lapi, 0);
            var other = Monster(state == "no caster" ? Carol : Cielo, 3);
            var support = state.Contains("Veiler") ? Monster(97268402, 4) : null;
            if (state == "disabled Veiler")
                Disable(support);
            if (state == "face-down Veiler")
                support.Position = (int)CardPosition.FaceDownDefence;
            bool spare = state == "spare Carol" || state == "disabled Cielo" || noBets || state == "second Cielo";
            var third = spare ? Monster(state == "second Cielo" ? Cielo : Carol, 2) : null;
            if (state == "disabled Cielo" || noBets)
                Disable(other);
            else if (other.Id == Cielo)
            {
                Link(other, 2, true);
                ai.OnDraw(0);
                Finish();
            }
            var materials = spare ? new[] { other, third, lapi } : new[] { other, lapi };
            if (reverse)
                Array.Reverse(materials);
            string label = state + " reverse=" + reverse;
            bool protect = state == "only Cielo" || state == "face-down Veiler" || state == "no caster";
            int maximum = protect ? 2 : materials.Length;
            Check("Village fallback evaluates the remaining casters " + label,
                (noBets || Summon(Bets) == protect) && (protect || Summon(Jackpot)));
            var fallback = ai.OnSelectCard(materials, 2, maximum, HintMsg.XyzMaterial, false);
            Check("Village fallback uses only the chosen pair " + label, fallback.Count == 2 &&
                fallback.All(materials.Contains) && fallback.Contains(lapi) &&
                (!spare || materials.Except(fallback).Single().HasRace(CardRace.SpellCaster)));
            ai.CleanSelectMaterials();

            var main = Idle();
            // Protected Bets can keep a live Lapi. If only JACKPOT is
            // offered, leave the disabled Spellcaster for Fallen instead.
            bool keepLapi = state == "disabled Cielo";
            int expected = protect || keepLapi ? Bets : Jackpot;
            var offers = noBets ? new[] { Extra(Jackpot) } : new[] { Extra(Jackpot), Extra(Bets) };
            if (reverse)
                Array.Reverse(offers);
            foreach (var xyz in offers)
            {
                xyz.ActionIndex[1] = main.SpecialSummonableCards.Count;
                main.SpecialSummonableCards.Add(xyz);
            }
            Planned("Village planner forecasts the field after overlay " + label,
                MainPhaseAction.MainAction.SpSummon, offers[0].IsCode(expected) ? 0 : 1);
            var pair = ai.OnSelectCard(materials, 2, expected == Bets ? 2 : maximum, HintMsg.XyzMaterial, false);
            Check("Village planner preserves the chosen pair and hand spell " + label,
                pair.Count == 2 && pair.All(materials.Contains) &&
                (keepLapi ? pair.Contains(other) && pair.Contains(third) : pair.Contains(lapi) &&
                    (!spare || materials.Except(pair).Single().HasRace(CardRace.SpellCaster))) &&
                bot.Hand.Single().IsCode(Fallen));
        }
    }

    private static void VillageDelayedMaterials()
    {
        const int book = 14087893, elf = 15025844;
        foreach (string state in new[] { "Book", "Book disabled Cielo", "End Phase", "Veiler", "disabled Village" })
        foreach (bool reverse in new[] { false, true })
        {
            Open(Fallen);
            duel.Turn = 2;
            SetSpellAt(bot.Hand.Single(), 2);
            NextTurn();
            var field = EnemyFieldCard(68462976, CardLocation.SpellZone, 5);
            if (state == "disabled Village")
                Disable(field);
            EnemyFieldCard(elf, CardLocation.MonsterZone, 0);
            EnemyFieldCard(7894706, CardLocation.MonsterZone, 1);
            var carol = Monster(Carol, 0);
            var lapi = Monster(Lapi, 1);
            var cielo = Monster(Cielo, 2);
            if (state == "Book disabled Cielo")
                Disable(cielo);
            if (state == "Veiler")
                Monster(97268402, 3);
            bool chained = state.StartsWith("Book");
            if (chained)
            {
                Link(EnemyFieldCard(book, CardLocation.SpellZone, 0), null);
                duel.CurrentChainInfo[0].Targets.Add(lapi);
                duel.ChainTargets.Add(lapi);
            }
            else
            {
                duel.Phase = DuelPhase.End;
                ai.OnNewPhase();
            }
            string label = state + " reverse=" + reverse;
            Check("Use Lapi before the delayed overlay " + label,
                ai.OnSelectChain(new[] { lapi }, new[] { Desc(Lapi, 2) }, new[] { false }, 0) == 0);
            Link(lapi, 2, true);
            var offers = bot.ExtraDeck.Where(c => c.IsCode(Ptolemy, Number76, Bets, Jackpot)).ToArray();
            var materials = new[] { carol, lapi, cielo };
            if (reverse)
            {
                Array.Reverse(offers);
                Array.Reverse(materials);
            }
            Check("Choose JACKPOT before Lapi resolves " + label, Pick(HintMsg.SpSummon, offers).IsCode(Jackpot));

            // Native 509 and 513 prompts straddle MSG_CHAIN_SOLVED.
            // At CL1, MSG_CHAIN_END also occurs before material selection.
            ai.OnChainSolved(chained ? 2 : 1);
            if (!chained)
            {
                ai.OnChainEnd();
                duel.LastChainPlayer = -1;
                duel.LastChainLocation = 0;
                duel.CurrentChain.Clear();
                duel.CurrentChainInfo.Clear();
                duel.SolvingChainIndex = 0;
            }
            var pair = ai.OnSelectCard(materials, 2, 3, HintMsg.XyzMaterial, false);
            bool keepCaster = state != "Veiler" && state != "disabled Village";
            Check("Retain Cielo only when Fallen needs her " + label,
                pair.Count == 2 && pair.Contains(carol) && pair.Contains(keepCaster ? lapi : cielo));
            if (chained)
                Finish(remaining: 1);
        }
    }

    private static void FallenMonsterLocks()
    {
        const int denko = 13974207, diabellze = 53765052, canceller = 84636823, rod = 40672993;
        foreach (int id in new[] { denko, diabellze, 53765053, canceller, rod })
        foreach (string state in new[] { "active", "disabled", "enemy Set", "Main2", "alone", "both locks" })
        foreach (string copy in new[] { "hand", "older Set", "opponent turn" })
        {
            if (state == "enemy Set" && id != denko || state == "Main2" && id != rod ||
                state == "alone" && (id != canceller || copy == "opponent turn") ||
                state == "both locks" && (id != denko || copy != "older Set"))
                continue;
            bool both = state == "both locks";
            Open(both ? new[] { Fallen, Fallen } : new[] { Fallen });
            duel.Turn = 2;
            if (copy != "hand")
            {
                SetSpellAt(bot.Hand.First(), 1);
                NextTurn();
                if (copy == "older Set")
                    NextTurn();
            }
            if (state == "Main2")
            {
                duel.Phase = DuelPhase.Main2;
                ai.OnNewPhase();
            }
            var monster = EnemyFieldCard(id, CardLocation.MonsterZone, 0);
            if (state == "disabled")
                Disable(monster);
            if (state == "enemy Set")
                EnemyFieldCard(0, CardLocation.SpellZone, 1);
            if (state != "alone")
                EnemyFieldCard(7894706, CardLocation.MonsterZone, 1);
            if (both)
                EnemyFieldCard(diabellze, CardLocation.MonsterZone, 2);

            // Denko checks its controller's Set back row. Diabellze
            // requires our spell to be Set. Canceller cannot answer
            // JACKPOT itself, even when script hints are enabled.
            bool blocked = both || state == "active" && (id == denko ? copy != "hand" :
                id == canceller || id == rod || copy == "hand");
            string label = id + " " + state + " " + copy;
            var lapi = Monster(Lapi, 1);
            Monster(Carol, 0);
            if (copy == "opponent turn")
            {
                Check("Lapi can overlay under " + label,
                    ai.OnSelectChain(new[] { lapi }, new[] { Desc(Lapi, 2) }, new[] { false }, 0) == 0);
                Link(lapi, 2, true);
                Check("Lapi respects the Set spell window under " + label,
                    Pick(HintMsg.SpSummon, Extra(Bets), Extra(Jackpot)) == Extra(blocked ? Bets : Jackpot));
                Finish();
                continue;
            }
            Check("Check Fallen access before summoning under " + label,
                Summon(Bets) == blocked && (blocked || Summon(Jackpot)));
            ai.CleanSelectMaterials();
            var main = Idle();
            main.SpecialSummonableCards.Add(Extra(Jackpot));
            Extra(Bets).ActionIndex[1] = 1;
            main.SpecialSummonableCards.Add(Extra(Bets));
            Planned("Plan the Rank 7 under " + label, MainPhaseAction.MainAction.SpSummon, blocked ? 1 : 0);
        }
    }

    private static void VeilerForJackpot()
    {
        const int veiler = 97268402, ash = 14558127, beasts = 7894706;
        foreach (string state in new[] { "Denko", "Rod", "Canceller", "Main2", "End", "Ash", "no Fallen",
            "Macro", "disabled Macro", "Fissure", "DARK Mudragon", "WATER Mudragon", "second Beasts",
            "Baronne", "Village", "Fallen only", "JACKPOT spent" })
        foreach (bool reverse in new[] { false, true })
        {
            bool ashOnly = state == "Ash" || state == "Fallen only";
            Open(state == "no Fallen" ? new[] { veiler } : new[] { Fallen, ashOnly ? ash : veiler });
            // A second Beasts must have been summoned on a previous turn.
            duel.Turn = state == "second Beasts" ? 4 : 2;
            if (state != "no Fallen")
                SetSpellAt(bot.Hand.First(), 2);
            NextTurn();
            var boss = EnemyFieldCard(beasts, CardLocation.MonsterZone, 1);
            int lockId = state == "Denko" || state == "Fissure" ? 13974207 : state == "Rod" ? 40672993 : 84636823;
            var other = EnemyFieldCard(state == "Village" || state == "Fallen only" ? Magician : lockId,
                CardLocation.MonsterZone, 0);
            if (state == "Village")
                EnemyFieldCard(68462976, CardLocation.SpellZone, 5);
            if (state == "Macro" || state == "disabled Macro")
            {
                var macro = EnemyFieldCard(30241314, CardLocation.SpellZone, 1);
                if (state == "disabled Macro")
                    Disable(macro);
            }
            if (state == "Fissure")
                EnemyFieldCard(81674782, CardLocation.SpellZone, 1);
            if (state.EndsWith("Mudragon"))
            {
                var mud = EnemyFieldCard(54757758, CardLocation.MonsterZone, 2);
                if (state == "DARK Mudragon")
                    ObservedAttribute(mud, CardAttribute.Dark);
            }
            if (state == "second Beasts" || state == "Baronne")
                EnemyFieldCard(state == "Baronne" ? 84815190 : beasts, CardLocation.MonsterZone, 2);
            if (state == "JACKPOT spent")
            {
                var prior = Extra(Jackpot);
                bot.ExtraDeck.Remove(prior);
                bot.MonsterZone[0] = prior;
                Move(prior, CardLocation.MonsterZone);
                prior.RawOverlays.Add(Carol);
                Link(prior, 1);
                prior.RawOverlays.Clear();
                bot.Graveyard.Add(Card(Carol, CardLocation.Grave));
                var strike = EnemyFieldCard(40605147, CardLocation.SpellZone, 0);
                Link(strike, null, true);
                enemy.LifePoints -= 1500;
                duel.NegatedChainIndexList.Add(1);
                bot.MonsterZone[0] = null;
                Move(prior, CardLocation.Grave);
                Finish();
                enemy.SpellZone[0] = null;
                strike.Location = CardLocation.Grave;
                enemy.Graveyard.Add(strike);
            }
            var lapi = Monster(Lapi, 0);
            var cielo = Monster(Cielo, 1);
            if (state == "End" || state == "Main2")
            {
                duel.Phase = state == "End" ? DuelPhase.End : DuelPhase.Main2;
                ai.OnNewPhase();
            }
            bool protect = state == "End" || state == "Ash" || state == "Macro" || state == "Fissure" ||
                state == "DARK Mudragon" || state == "second Beasts" || state == "Baronne" || state == "JACKPOT spent";
            string label = state + " reverse=" + reverse;
            Check("Use Lapi before assessing Veiler " + label,
                ai.OnSelectChain(new[] { lapi }, new[] { Desc(Lapi, 2) }, new[] { false }, 0) == 0);
            Link(lapi, 2, true);
            var jackpot = Extra(Jackpot);
            var offers = reverse ? new[] { Extra(Bets), jackpot } : new[] { jackpot, Extra(Bets) };
            Check("Check Beasts answers before overlay " + label,
                Pick(HintMsg.SpSummon, offers) == (protect ? Extra(Bets) : jackpot));
            Finish();
            if (state != "Denko" && state != "Rod" && state != "Canceller")
                continue;

            // Reproduce the two-material return and the CL3 Veiler
            // response while the Set Quick-Play Spell is unavailable.
            var pair = ai.OnSelectCard(new[] { lapi, cielo }, 2, 2, HintMsg.XyzMaterial, false);
            foreach (var card in pair)
            {
                bot.MonsterZone[card.Sequence] = null;
                Move(card, CardLocation.Overlay);
                jackpot.RawOverlays.Add(card.Id);
            }
            bot.ExtraDeck.Remove(jackpot);
            Move(jackpot, CardLocation.MonsterZone);
            bot.MonsterZone[0] = jackpot;
            Check("Use JACKPOT with Veiler available " + label, Offer(jackpot, 1));
            Link(jackpot, 1);
            var cost = ai.OnSelectCard(pair, 1, 2, HintMsg.RemoveXyz, false);
            Check("Pay for both returns " + label, cost.Count == 2 && cost.Contains(lapi) && cost.Contains(cielo));
            jackpot.RawOverlays.Clear();
            foreach (var card in cost)
                Move(card, CardLocation.Grave);
            Link(boss, 0);
            duel.CurrentChainInfo[1].Targets.Add(jackpot);
            duel.ChainTargets.Add(jackpot);
            var response = bot.Hand.Single();
            Check("Chain Veiler to Beasts " + label, response.IsCode(veiler) &&
                ai.OnSelectChain(new[] { response }, new[] { Desc(veiler, 0) }, new[] { false }, 0) == 0);
            Link(response, 0);
            Move(response, CardLocation.Grave);
            var targets = reverse ? new[] { boss, other } : new[] { other, boss };
            Check("Veiler targets Beasts and preserves Fallen " + label,
                Pick(HintMsg.Disable, targets) == boss && bot.SpellZone[2].IsFacedown() && bot.HasInExtra(Albion));
            duel.CurrentChainInfo[2].Targets.Add(boss);
            duel.SolvingChainIndex = 3;
            Disable(boss);
            ai.OnChainSolved(3);
            duel.SolvingChainIndex = 2;
            duel.NegatedChainIndexList.Add(2);
            ai.OnChainSolved(2);
            duel.SolvingChainIndex = 1;
            var returns = ai.OnSelectCard(targets, 2, 2, HintMsg.ToDeck, false);
            Check("Return Beasts and the lock " + label, returns.Contains(boss) && returns.Contains(other));
            Finish(remaining: 1);
        }

        Open(veiler);
        duel.Turn = 2;
        EnemyFieldCard(beasts, CardLocation.MonsterZone, 0);
        Monster(Lapi, 0);
        Monster(Cielo, 1);
        Check("A hand Veiler cannot answer Beasts on our turn", Summon(Bets));
    }

    private static void VeilerMindDrain()
    {
        const int drain = 68937720, veiler = 97268402;
        foreach (string state in new[] { "active", "disabled", "restored", "gone", "hidden",
            "our active", "our disabled", "Set Fallen", "live Fallen" })
        {
            bool set = state == "Set Fallen" || state == "live Fallen";
            Open(set ? new[] { Fallen, veiler } : new[] { veiler });
            duel.Turn = 2;
            if (set)
                SetSpellAt(bot.Hand.First(), 3);
            NextTurn();
            duel.Phase = DuelPhase.Main2;
            ai.OnNewPhase();
            EnemyFieldCard(7894706, CardLocation.MonsterZone, 3);
            EnemyFieldCard(state == "live Fallen" ? Magician : 13974207, CardLocation.MonsterZone, 2);
            // Exchange can give us the opponent's Trap. A hidden opposing
            // Set has no known identity and no active continuous effect.
            bool ours = state.StartsWith("our ");
            var trap = ours ? Card(drain, CardLocation.SpellZone) :
                EnemyFieldCard(state == "hidden" ? 0 : drain, CardLocation.SpellZone, 1);
            if (ours)
                bot.SpellZone[0] = trap;
            if (state != "hidden")
                duel.Fields[trap.Controller].LifePoints -= 1000;
            if (state.EndsWith("disabled") || state == "restored")
                Disable(trap);
            if (state == "restored")
                typeof(ClientCard).GetProperty("Disabled").SetValue(trap, 0, null);
            if (state == "gone")
            {
                enemy.SpellZone[1] = null;
                trap.Location = CardLocation.Grave;
                enemy.Graveyard.Add(trap);
                ai.OnMove(trap, 1, (int)CardLocation.SpellZone, 1, (int)CardLocation.Grave);
            }
            var lapi = Monster(Lapi, 2);
            Monster(Cielo, 1);
            Check("Mind Drain leaves field Lapi available " + state,
                ai.OnSelectChain(new[] { lapi }, new[] { Desc(Lapi, 2) }, new[] { false }, 0) == 0);
            Link(lapi, 2, true);
            bool blocked = state == "active" || state == "restored" || state == "our active" || state == "Set Fallen";
            Check("Mind Drain blocks only the hand response " + state,
                Pick(HintMsg.SpSummon, Extra(Bets), Extra(Jackpot)) == Extra(blocked ? Bets : Jackpot));
            Finish();
        }
    }

    private static void FallenSpellLocks()
    {
        const int order = 61740673, fragrance = 58921041;
        foreach (int id in new[] { order, fragrance, 0 })
        foreach (bool disabled in id == 0 ? new[] { false } : new[] { false, true })
        {
            // The older Set predates Fragrance. A face-down opposing card
            // has no known identity or active continuous effect.
            string label = id + " disabled=" + disabled;
            Open(Fallen);
            SetSpellAt(bot.Hand.Single(), 1);
            NextTurn();
            var trap = EnemyFieldCard(id, CardLocation.SpellZone, 0);
            if (disabled)
                Disable(trap);
            LapiAgainstBeasts("old Set under " + label, id != order || disabled, false);

            Open(Fallen);
            duel.Turn = 2;
            trap = EnemyFieldCard(id, CardLocation.SpellZone, 0);
            if (disabled)
                Disable(trap);
            Monster(7894706, 0, 1);
            Monster(Carol, 0);
            Monster(Lapi, 1);
            bool protect = id != 0 && !disabled;
            Check("Hand Fallen needs an open spell window " + label, Summon(Bets) == protect);
            ai.CleanSelectMaterials();
            var main = Idle();
            main.SpecialSummonableCards.Add(Extra(Jackpot));
            Extra(Bets).ActionIndex[1] = 1;
            main.SpecialSummonableCards.Add(Extra(Bets));
            Planned("Plan the Rank 7 under " + label, MainPhaseAction.MainAction.SpSummon, protect ? 1 : 0);
        }

        // Exercise the real pre-activation filter. Order negates a spell
        // only after it resolves. Fallen can destroy Order on a higher link.
        foreach (string state in new[] { "active", "disabled", "activating", "targeted disable" })
        {
            Open(Fallen);
            var fallen = bot.Hand.Single();
            SetSpellAt(fallen, 0);
            NextTurn();
            var trap = EnemyFieldCard(order, CardLocation.SpellZone, 0);
            if (state == "disabled")
                Disable(trap);
            if (state == "activating")
                Link(trap, null);
            if (state == "targeted disable")
            {
                var jackpot = Monster(Jackpot, 0);
                jackpot.RawOverlays.AddRange(new[] { Carol, Lapi });
                var boss = Monster(7894706, 0, 1);
                Link(jackpot, 1);
                jackpot.RawOverlays.RemoveAt(0);
                bot.Graveyard.Add(Card(Carol, CardLocation.Grave));
                Link(boss, 0);
                duel.CurrentChainInfo[1].Targets.Add(jackpot);
                duel.ChainTargets.Add(jackpot);
            }
            else if (state != "activating")
                Monster(BlueEyes, 0, 1);
            bool usable = state == "disabled" || state == "activating";
            int reply = ai.OnSelectChain(new[] { fallen }, new[] { 0 }, new[] { false }, 0);
            Check("Respect the actual Imperial Order window " + state,
                reply == (usable ? 0 : -1) && (usable || !ai.HaveSelectedCards() && bot.HasInExtra(Albion)));
            if (state == "activating")
            {
                fallen.Position = (int)CardPosition.FaceUpAttack;
                Link(fallen, null);
                Check("Pay for the higher link", Pick(HintMsg.ToGrave, Extra(Albion), Extra(Ecclesia)) == Extra(Albion));
                Dump(Albion);
                Check("Destroy Order before it resolves", Pick(HintMsg.Destroy, trap) == trap);
            }
            Finish();
        }
    }

    private static void OgreOrFallen()
    {
        const int ogre = 59438930;
        foreach (string state in new[] { "Ogre first", "Fallen first", "Ogre alone" })
        {
            Open(state == "Ogre alone" ? new[] { ogre } : new[] { ogre, Fallen });
            duel.Turn = 2;
            var boss = Monster(7894706, 0, 1);
            var jackpot = Monster(Jackpot, 0);
            jackpot.RawOverlays.AddRange(new[] { Carol, Lapi });
            Link(jackpot, 1);
            jackpot.RawOverlays.RemoveAt(0);
            bot.Graveyard.Add(Card(Carol, CardLocation.Grave));
            Link(boss, 0);
            duel.CurrentChainInfo[1].Targets.Add(jackpot);
            duel.ChainTargets.Add(jackpot);

            var offers = state == "Fallen first" ? bot.Hand.Reverse().ToArray() : bot.Hand.ToArray();
            int reply = ai.OnSelectChain(offers, new int[offers.Length], new bool[offers.Length], 0);
            if (state == "Ogre alone")
            {
                Check("Do not spend Ogre on the protected Beasts", reply == -1 && !ai.HaveSelectedCards());
                Finish();
                continue;
            }
            Check("Save Ogre and dodge the targeted disable " + state,
                reply >= 0 && reply < offers.Length && offers[reply].IsCode(Fallen));
            Move(offers[reply], CardLocation.SpellZone);
            Link(offers[reply], null);
            Check("Pay Albion for Fallen " + state, Pick(HintMsg.ToGrave, Extra(Ecclesia), Extra(Albion)) == Extra(Albion));
            Dump(Albion);
            Check("Destroy our JACKPOT and retain Ogre " + state,
                Pick(HintMsg.Destroy, boss, jackpot) == jackpot && bot.Hand.Single().IsCode(ogre));
            Finish();
        }

        // City is already face-up and its controller has a Raise Moon
        // Spellcaster Xyz, so its draw ignition is a valid Ogre window.
        Open(ogre);
        NextTurn();
        Monster(Bets, 0, 1);
        var city = EnemyFieldCard(City, CardLocation.SpellZone, 0);
        Link(city, 0);
        Check("Ogre still answers City's draw ignition",
            ai.OnSelectChain(bot.Hand, new[] { 0 }, new[] { false }, 0) == 0);
        Finish();
    }

    private static void FallenLine()
    {
        Start();
        var fallen = Card(Fallen, CardLocation.Hand);
        bot.Hand.Add(fallen);
        Check("Set Fallen for the opponent turn", Offer(fallen, 0, ExecutorType.SpellSet));
        bot.Hand.Remove(fallen);
        fallen.Location = CardLocation.SpellZone;
        fallen.Position = (int)CardPosition.FaceDownDefence;
        bot.SpellZone[0] = fallen;
        NextTurn();
        Check("No premature Fallen activation", !Offer(fallen));
        var city = Card(City, CardLocation.SpellZone, 1);
        enemy.SpellZone[0] = city;
        Link(city, 0);
        Check("Fallen responds to a continuous spell", Offer(fallen));
        fallen.Position = (int)CardPosition.FaceUpAttack;
        Link(fallen, 0);
        Check("Send Albion first", Pick(HintMsg.ToGrave, Extra(Ecclesia), Extra(Albion)) == Extra(Albion));
        var albion = Dump(Albion);
        var other = Monster(BlueEyes, 0, 1);
        Check("Destroy the activating permanent", Pick(HintMsg.Destroy, other, city) == city);
        Finish(true);
        bot.SpellZone[0] = null;
        fallen.Location = CardLocation.Grave;
        bot.Graveyard.Add(fallen);
        Check("Albion cannot set before End Phase", !Offer(albion, 1));
        duel.Phase = DuelPhase.End;
        Check("Albion remains available after Fallen was negated", Offer(albion, 1));
        Link(albion, 1);
        duel.SolvingChainIndex = 1;
        var second = Card(Fallen, CardLocation.Deck);
        Check("Albion finds Fallen", Pick(HintMsg.OperateCard, second) == second);
        Check("Albion selects set by the offered index", ai.OnSelectOption(new[] { 1153, 1190 }) == 0);
        Finish();
        NextTurn();
        second.Location = CardLocation.SpellZone;
        second.Position = (int)CardPosition.FaceDownDefence;
        bot.SpellZone[0] = second;
        var jackpot = Monster(Jackpot, 0);
        Link(jackpot, 1);
        Link(Card(10045474, CardLocation.SpellZone, 1), 0);
        Check("Do not sacrifice a boss without a target", !Offer(second));
        duel.ChainTargets.Add(jackpot);
        Check("Dodge targeted negation on an active Jackpot", Offer(second));
        second.Position = (int)CardPosition.FaceUpAttack;
        Link(second, 0);
        Check("The remaining cost is Ecclesia", Pick(HintMsg.ToGrave, Extra(Ecclesia)) == Extra(Ecclesia));
        var ecclesia = Dump(Ecclesia);
        Check("Remove the targeted boss", Pick(HintMsg.Destroy, other, jackpot) == jackpot);
        Finish();
        bot.MonsterZone[0] = null;
        bot.SpellZone[0] = null;
        Check("Ecclesia can recycle a previous-turn Albion", Offer(ecclesia, 1));
        Link(ecclesia, 1);
        Check("Ecclesia targets the Fusion first", Pick(HintMsg.ToDeck, albion) == albion);
        Check("Ecclesia also selects the opposing threat", Pick(HintMsg.ToDeck, city, other) == other);
        Finish();
    }

    private static void GraveRecovery()
    {
        Start();
        var fallen = Card(Fallen, CardLocation.Hand);
        var wing = Card(Lapi, CardLocation.Grave);
        bot.Graveyard.Add(wing);
        var blue = Card(BlueEyes, CardLocation.Grave, 1);
        enemy.Graveyard.Add(blue);
        Monster(Sharna, 0, 1);
        Check("No revival without Ecclesia", !Offer(fallen));
        Dump(Ecclesia);
        Check("Fallen can revive with Ecclesia in the graveyard", Offer(fallen));
        Link(fallen, 0);
        Check("Fallen revival is selected even if listed first",
            ai.OnSelectOption(new[] { Desc(Fallen, 2), Desc(Fallen, 1) }) == 0);
        Check("Revive the stronger opposing body", Pick(HintMsg.SpSummon, wing, blue) == blue);
        Finish();

        Start();
        var ecclesia = Dump(Ecclesia);
        NextTurn();
        NextTurn();
        var albion = Dump(Albion);
        Monster(BlueEyes, 0, 1);
        Check("Keep the freshly sent Albion for End Phase", !Offer(ecclesia, 1));
        duel.Phase = DuelPhase.End;
        Check("Albion can attempt to set", Offer(albion, 1));
        Link(albion, 1);
        Finish(true);
        var prompt = new[] { Card(Stars, CardLocation.Deck), Card(Fallen, CardLocation.Deck) };
        Check("Negated Albion cannot take a later prompt",
            Executor.OnSelectCard(prompt, 1, 1, HintMsg.OperateCard, false) == null);
        NextTurn();
        Check("Ecclesia waits for our Main Phase", !Offer(ecclesia, 1));
        NextTurn();
        bot.Graveyard.Remove(albion);
        albion.Location = CardLocation.Removed;
        bot.Banished.Add(albion);
        Check("Ecclesia also recovers a face-up banished Albion", Offer(ecclesia, 1));
        Link(ecclesia, 1);
        Check("Take the offered banished Fusion", Pick(HintMsg.ToDeck, albion) == albion);
        Finish(true);

        Start();
        NextTurn();
        Dump(Albion);
        Dump(Ecclesia);
        var city = Card(City, CardLocation.SpellZone, 1);
        enemy.SpellZone[0] = city;
        Link(city, 0);
        var set = Card(Fallen, CardLocation.SpellZone);
        Check("No destruction without an Extra Deck cost", !Offer(set) && !ai.HaveSelectedCards());
        Finish();
    }

    private static void MatchDecisions()
    {
        Start();
        NextTurn();
        NextTurn();
        Monster(Sharna, 0);
        Monster(Kulshe, 1);
        Monster(7894706, 0, 1);
        Check("A live multi-negate favors protected Bets", Summon(Bets));
        ai.CleanSelectMaterials();
        var copy = Card(Fallen, CardLocation.Hand);
        bot.Hand.Add(copy);
        Check("With Fallen available choose an exposed removal line instead", !Summon(Bets) && Summon(Jackpot));

        Start();
        NextTurn();
        var boss = Monster(Jackpot, 0);
        boss.RawOverlays.Add(Lights);
        var sharna = Monster(Sharna, 1);
        var first = Monster(BlueEyes, 0, 1);
        Link(sharna, 1);
        duel.CurrentChainInfo[0].Targets.Add(first);
        Check("Reserve the only opposing card for Sharna", !Offer(boss, 1));
        var second = Monster(Magician, 1, 1);
        Check("Another opponent card makes Jackpot valuable", Offer(boss, 1));
        Link(boss, 1, true);
        Check("Leave Sharna's target for its own link", Pick(HintMsg.ToDeck, first, second) == second);
        Finish();

        Start();
        NextTurn();
        var trap = Card(Lights, CardLocation.SpellZone);
        var spare = Card(Lights, CardLocation.SpellZone);
        bot.SpellZone[0] = trap;
        bot.SpellZone[1] = spare;
        Link(Card(7044562, CardLocation.SpellZone, 1), 0);
        Check("First Lights intercepts a search", Offer(trap));
        Link(trap, 0);
        Check("Do not spend a second copy for the same search", !Offer(spare));
        Finish();

        Start();
        var cielo = Monster(Cielo, 0);
        typeof(ClientCard).GetProperty("Disabled").SetValue(cielo, 1, null);
        var sword = Card(Sword, CardLocation.Hand);
        bot.Hand.Add(sword);
        Check("Use a stranded disabled Cielo for Sword", Offer(sword));
        Check("Pay with Cielo", Pick(HintMsg.Remove, cielo) == cielo);
        Start();
        bot.Hand.Add(Card(City, CardLocation.Hand));
        bot.Hand.Add(Card(Cielo, CardLocation.Hand));
        Check("Keep City to redraw Cielo", !Offer(bot.Hand.Last(), 1));
    }

    // Exercise actual dispatcher order and wire indices. The planner must win the
    // decision itself, even when the previous reactive handlers agree with it.
    private static MainPhase Idle()
    {
        return duel.MainPhase = new MainPhase { CanEndPhase = true };
    }

    private static void Activate(MainPhase main, ClientCard card, int desc)
    {
        main.ActivableIndexes.Add(main.ActivableCards.Count);
        main.ActivableCards.Add(card);
        main.ActivableDescs.Add(desc);
    }

    private static void Open(params int[] ids)
    {
        Start();
        var remaining = deck.Cards.ToList();
        foreach (int id in ids)
        {
            remaining.Remove(remaining.First(c => c.Id == id));
            bot.Deck.RemoveAt(bot.Deck.Count - 1);
            ClientCard card = Card(id, CardLocation.Hand);
            card.Sequence = bot.Hand.Count;
            bot.Hand.Add(card);
        }
        bot.SetInitialDeck(remaining);
    }

    private static void Move(ClientCard card, CardLocation to)
    {
        CardLocation from = card.Location;
        if (from == CardLocation.Hand)
            bot.Hand.Remove(card);
        if (from == CardLocation.SpellZone)
            bot.SpellZone[card.Sequence] = null;
        card.Location = to;
        card.Sequence = 0;
        if (to == CardLocation.SpellZone)
            bot.SpellZone[0] = card;
        if (to == CardLocation.Grave)
            bot.Graveyard.Add(card);
        if (to == CardLocation.Removed)
            bot.Banished.Add(card);
        ai.OnMove(card, 0, (int)from, 0, (int)to);
    }

    private static object Prediction()
    {
        var field = Executor.GetType().GetField("_prediction",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        if (field == null)
            throw new InvalidOperationException("Missing planner prediction");
        return field.GetValue(Executor);
    }

    private static void Planned(string name, MainPhaseAction.MainAction kind, int index)
    {
        MainPhaseAction action = ai.OnSelectIdleCmd(duel.MainPhase);
        string source = ai.LastDecisionSource ?? "";
        Check(name + " (" + source + ", " + action.Action + " #" + action.Index + ")",
            action.Action == kind && action.Index == index && source.Contains("TryMoonPlan") && Prediction() != null);
    }

    private static void CompareBosses(int threat, int expected)
    {
        Start();
        if (threat != 0)
        {
            duel.Turn = 2;
            Monster(threat, 0, 1);
        }
        var carol = Monster(Carol, 0);
        var lapi = Monster(Lapi, 1);
        var main = Idle();
        // Offer the worse branch first in each case.
        foreach (int id in new[] { expected == Bets ? Jackpot : Bets, expected })
        {
            ClientCard boss = Extra(id);
            boss.ActionIndex[1] = main.SpecialSummonableCards.Count;
            main.SpecialSummonableCards.Add(boss);
        }
        Planned("Boss selection against " + threat, MainPhaseAction.MainAction.SpSummon, 1);
        var materials = ai.OnSelectCard(new[] { lapi, carol }, 2, 2, HintMsg.XyzMaterial, false);
        Check("The accepted boss uses both offered cards " + threat,
            materials.Count == 2 && materials.Contains(lapi) && materials.Contains(carol));
        Check("The chosen boss respects the open zones " + threat,
            Executor.OnSelectPlace(expected, 0, CardLocation.MonsterZone, 0x42) == (expected == Bets ? 64 : 2));
        NextTurn();
        Check("New turn retires the unconfirmed summon " + threat, Prediction() == null);
    }

    private static void NegateCity(ClientCard answer)
    {
        var city = bot.SpellZone[0] = Card(City, CardLocation.SpellZone);
        Link(city, null);
        Link(answer, answer.Id == 10443957 ? (int?)null : 1);
        if (answer.Id == 10443957)
            answer.RawOverlays.RemoveAt(0);
        duel.NegatedChainIndexList.Add(1);
        Move(city, CardLocation.Grave);
        Finish();
    }

    private static void SpentBeasts()
    {
        const int beasts = 7894706;
        foreach (string state in new[] { "spent", "two uses", "second copy", "activation negated",
            "next turn", "left and returned", "second pending", "third pending" })
        foreach (bool reverse in new[] { false, true })
        {
            Start();
            duel.Turn = 7;
            NextTurn();
            var boss = Monster(beasts, 0, 1);
            var prior = new[] { 14558127, 59438930, 97268402 };
            int count = state == "second pending" ? 1 :
                state == "two uses" || state == "third pending" ? 2 : 3;
            // Each use needs a separate chain and a fresh face-up effect
            // monster. These targets cannot become Lapi's Rank 7 materials.
            for (int i = 0; i < count; ++i)
            {
                var target = Monster(prior[i], i * 2);
                Link(boss, 0);
                duel.CurrentChainInfo[0].Targets.Add(target);
                if (state == "activation negated" && i == 2)
                {
                    // Infinity can negate its controller's own activation.
                    // Beasts survives by spending one destruction protection.
                    var infinity = Monster(10443957, 2, 1);
                    infinity.RawOverlays.Add(58069384);
                    Link(infinity, null, true);
                    infinity.RawOverlays.Clear();
                    enemy.Graveyard.Add(Card(58069384, CardLocation.Grave, 1));
                    duel.NegatedChainIndexList.Add(1);
                }
                else
                    Disable(target);
                Finish();
            }

            if (state == "second copy")
                Monster(beasts, 1, 1);
            if (state == "next turn")
            {
                NextTurn();
                NextTurn();
            }
            if (state == "left and returned")
            {
                enemy.MonsterZone[0] = null;
                boss.Location = CardLocation.Removed;
                enemy.Banished.Add(boss);
                ai.OnMove(boss, 1, (int)CardLocation.MonsterZone, 1, (int)CardLocation.Removed);
                enemy.Banished.Remove(boss);
                boss.Location = CardLocation.MonsterZone;
                enemy.MonsterZone[0] = boss;
                ai.OnMove(boss, 1, (int)CardLocation.Removed, 1, (int)CardLocation.MonsterZone);
            }
            var lapi = Monster(Lapi, 1);
            var carol = Monster(Carol, 3);
            duel.Phase = DuelPhase.End;
            ai.OnNewPhase();
            if (state == "second pending" || state == "third pending")
            {
                Link(boss, 0);
                duel.CurrentChainInfo[0].Targets.Add(lapi);
                duel.ChainTargets.Add(lapi);
            }
            string label = state + " reverse=" + reverse;
            Check("Use Lapi before the next chain " + label,
                ai.OnSelectChain(new[] { lapi }, new[] { Desc(Lapi, 2) }, new[] { false }, 0) == 0);
            Link(lapi, 2, true);
            bool spent = state == "spent" || state == "activation negated" || state == "third pending";
            var offers = reverse ? new[] { Extra(Bets), Extra(Jackpot) } : new[] { Extra(Jackpot), Extra(Bets) };
            Check("Count the remaining Beasts disables per copy " + label,
                Pick(HintMsg.SpSummon, offers) == Extra(spent ? Jackpot : Bets));
            var pair = ai.OnSelectCard(new[] { lapi, carol }, 2, 2, HintMsg.XyzMaterial, false);
            Check("Use the offered Level 7 pair " + label, pair.Count == 2 && pair.Contains(lapi) && pair.Contains(carol));
            Finish();
        }
    }

    private static void JackpotNegates()
    {
        const int baronne = 84815190, infinity = 10443957, nova = 58069384, herald = 79606837;
        const int dragite = 9464441, moYe = 20001443, beasts = 7894706;
        foreach (string state in new[] { "both", "spent Baronne", "empty Infinity", "disabled",
            "spent both", "next turn", "Herald", "targeted", "dry Dragite", "live Dragite",
            "spent Dragite", "Dragite alone" })
        {
            Start();
            duel.Turn = 2;
            bot.Hand.Add(Card(Fallen, CardLocation.Hand));
            bool protect;
            if (state == "Herald")
            {
                Monster(herald, 0, 1);
                protect = true;
            }
            else if (state == "targeted" || state.Contains("Dragite"))
            {
                // Dragite cannot answer a monster, but can stop Fallen
                // destroying JACKPOT to escape the Beasts' targeted negate.
                if (state != "Dragite alone")
                    Monster(beasts, 0, 1);
                if (state != "targeted")
                {
                    var rock = Monster(dragite, 1, 1);
                    if (state != "dry Dragite")
                        enemy.Graveyard.Add(Card(moYe, CardLocation.Grave, 1));
                    if (state == "spent Dragite")
                        NegateCity(rock);
                }
                protect = state == "live Dragite";
            }
            else
            {
                var fleur = Monster(baronne, 0, 1);
                var dragon = Monster(infinity, 1, 1);
                if (state != "empty Infinity")
                    dragon.RawOverlays.AddRange(new[] { nova, 70095154 });
                if (state == "disabled")
                {
                    Disable(fleur);
                    Disable(dragon);
                }
                if (state == "spent Baronne" || state == "spent both" || state == "next turn")
                    NegateCity(fleur);
                if (state == "spent both" || state == "next turn")
                    NegateCity(dragon);
                if (state == "next turn")
                {
                    NextTurn();
                    NextTurn();
                }
                protect = state != "disabled" && state != "spent both";
            }

            var carol = Monster(Carol, 0);
            var lapi = Monster(Lapi, 1);
            Check("Fallback assesses every responder " + state, Summon(Bets) == protect);
            ai.CleanSelectMaterials();
            var main = Idle();
            foreach (int id in new[] { Jackpot, Bets })
            {
                var boss = Extra(id);
                boss.ActionIndex[1] = main.SpecialSummonableCards.Count;
                main.SpecialSummonableCards.Add(boss);
            }
            Planned("Fallen against " + state, MainPhaseAction.MainAction.SpSummon, protect ? 1 : 0);
            var pair = ai.OnSelectCard(new[] { lapi, carol }, 2, 2, HintMsg.XyzMaterial, false);
            Check("Keep Fallen and use only the offered pair " + state,
                pair.Contains(carol) && pair.Contains(lapi) && bot.Hand.Single().IsCode(Fallen));
        }
    }

    private static void DisPaterResponses()
    {
        const int disPater = 27572350;
        // Going second, Carol and Lapi have drawn. Stars in our banished
        // pile enables Dis Pater's negate. Their own card only enables
        // destruction, which cannot stop JACKPOT's non-targeting return.
        foreach (string state in new[] { "live", "empty", "enemy only", "disabled", "Fallen",
            "spent negate", "spent destroy", "negated", "other negate", "next turn" })
        {
            Start();
            duel.Turn = 2;
            var pater = Monster(disPater, 0, 1);
            var carol = Monster(Carol, 0);
            Link(carol, 2);
            Finish();
            var lapi = Monster(Lapi, 1);
            Link(lapi, 1);
            if (state != "empty" && state != "enemy only")
                bot.Banished.Add(Card(Stars, CardLocation.Removed));
            if (state == "enemy only")
                enemy.Banished.Add(Card(Magician, CardLocation.Removed, 1));
            if (state == "disabled")
                Disable(pater);
            if (state == "Fallen")
                bot.Hand.Add(Card(Fallen, CardLocation.Hand));
            if (state == "spent negate" || state == "negated" || state == "other negate" || state == "next turn")
            {
                var lights = Card(Lights, CardLocation.Removed);
                bot.Banished.Add(lights);
                Link(pater, 0);
                duel.CurrentChainInfo[1].Targets.Add(lights);
                if (state != "negated")
                {
                    bot.Banished.Remove(lights);
                    duel.NegatedChainIndexList.Add(1);
                }
            }
            Finish(state == "negated");
            if (state == "spent destroy")
            {
                var cielo = Monster(Cielo, 2);
                var target = Card(Magician, CardLocation.Removed, 1);
                enemy.Banished.Add(target);
                Link(cielo, 2);
                Link(pater, 1);
                duel.CurrentChainInfo[1].Targets.Add(target);
                enemy.Banished.Remove(target);
                bot.MonsterZone[2] = null;
                Move(cielo, CardLocation.Grave);
                Finish();
            }
            if (state == "other negate")
                Monster(7894706, 1, 1);
            if (state == "next turn")
            {
                NextTurn();
                NextTurn();
            }

            bool protect = state == "live" || state == "Fallen" || state == "other negate" || state == "next turn";
            var main = Idle();
            main.CanBattlePhase = true;
            foreach (int id in new[] { protect ? Jackpot : Bets, protect ? Bets : Jackpot })
            {
                var boss = Extra(id);
                boss.ActionIndex[1] = main.SpecialSummonableCards.Count;
                main.SpecialSummonableCards.Add(boss);
            }
            Planned("Dis Pater " + state, MainPhaseAction.MainAction.SpSummon, 1);
            var pair = ai.OnSelectCard(new[] { lapi, carol }, 2, 2, HintMsg.XyzMaterial, false);
            Check("Use the offered Carol and Lapi against Dis Pater " + state,
                pair.Count == 2 && pair.Contains(lapi) && pair.Contains(carol));
            Check("Dis Pater placement " + state,
                Executor.OnSelectPlace(protect ? Bets : Jackpot, 0, CardLocation.MonsterZone, 0x41) == (protect ? 64 : 1));
        }
    }

    private static ClientCard FirstTrigger(ClientCard body, int offset, ClientCard jackpot, bool reverse)
    {
        var cards = reverse ? new[] { body, jackpot } : new[] { jackpot, body };
        var descs = cards.Select(c => Desc(c.Id, c == body ? offset : 1)).ToArray();
        int reply = ai.OnSelectChain(cards, descs, new[] { false, false }, 0);
        return reply < 0 ? null : cards[reply];
    }

    private static void DrawBeforeJackpot()
    {
        // Both triggers see the same Special Summon from the hand. Resolving
        // the draw last leaves a fresh window for the drawn monster.
        foreach (int id in new[] { Lapi, Carol })
        foreach (bool reverse in new[] { false, true })
        foreach (string state in new[] { "live", "negated return", "disabled draw", "last card" })
        {
            Start();
            NextTurn();
            var jackpot = Monster(Jackpot, 0);
            jackpot.RawOverlays.AddRange(new[] { Cielo, Sharna });
            var body = Monster(id, 1);
            int offset = id == Carol ? 2 : 1;
            var target = Monster(BlueEyes, 0, 1);
            if (state == "disabled draw")
                Disable(body);
            if (state == "last card")
                while (bot.Deck.Count > 1)
                    bot.Deck.RemoveAt(bot.Deck.Count - 1);

            string label = body.Name + " " + state + " reverse=" + reverse;
            bool draw = state == "live" || state == "negated return";
            Check("First trigger with JACKPOT and " + label,
                FirstTrigger(body, offset, jackpot, reverse) == (draw ? body : jackpot));
            if (!draw)
                continue;
            Link(body, offset);
            Check("Chain JACKPOT above " + label,
                ai.OnSelectChain(new[] { jackpot }, new[] { Desc(Jackpot, 1) }, new[] { false }, 0) == 0);
            Link(jackpot, 1);
            var costs = jackpot.RawOverlays.Select(c => Card(c, CardLocation.Overlay)).ToArray();
            var paid = Pick(HintMsg.RemoveXyz, costs);
            jackpot.RawOverlays.Remove(paid.Id);
            duel.SolvingChainIndex = 2;
            if (state == "negated return")
                duel.NegatedChainIndexList.Add(2);
            else
            {
                Check("Return the enemy monster before drawing " + label, Pick(HintMsg.ToDeck, target) == target);
                enemy.MonsterZone[0] = null;
            }
            Executor.OnChainSolved(2);
            duel.SolvingChainIndex = 1;
            ai.OnDraw(0);
            Finish(remaining: 1);
            var drawn = Card(Cielo, CardLocation.Hand);
            bot.Hand.Add(drawn);
            Check("Paid once and accept the next drawn Cielo " + label,
                jackpot.OverlayCount == 1 && !ai.HaveSelectedCards() &&
                ai.OnSelectChain(new[] { drawn }, new[] { Desc(Cielo, 0) }, new[] { false }, 0) == 0);
        }
    }

    private static void ReserveJackpotReturn()
    {
        const int warwolf = 69247929;
        foreach (int id in new[] { Sharna, Kulshe })
        foreach (bool reverse in new[] { false, true })
        foreach (string state in new[] { "only target", "second target", "disabled" })
        {
            Start();
            NextTurn();
            var jackpot = Monster(Jackpot, 0);
            jackpot.RawOverlays.AddRange(new[] { Sharna, Carol });
            var body = Monster(id, 1);
            var target = id == Sharna ? Monster(warwolf, 0, 1) :
                (enemy.SpellZone[0] = Card(City, CardLocation.SpellZone, 1));
            var other = state == "second target" ? Monster(Lapi, 1, 1) : null;
            if (state == "disabled")
                Disable(body);
            string label = body.Name + " " + state + " reverse=" + reverse;
            Check("Reserve a live return before JACKPOT " + label,
                FirstTrigger(body, 1, jackpot, reverse) == (state == "disabled" ? jackpot : body));
            if (state == "disabled")
                continue;
            Link(body, 1);
            var targets = id == Sharna && other != null ? new[] { other, target } : new[] { target };
            var selected = Pick(HintMsg.ToDeck, targets);
            Check("Target the Warwolf or City " + label, selected == target);
            duel.CurrentChainInfo[0].Targets.Add(selected);
            int next = ai.OnSelectChain(new[] { jackpot }, new[] { Desc(Jackpot, 1) }, new[] { false }, 0);
            if (other == null)
            {
                Check("Save both JACKPOT materials " + label, next == -1 && jackpot.OverlayCount == 2);
                Finish(true);
                // The failed return no longer reserves a target on a new hand summon.
                Link(Card(Cielo, CardLocation.Hand), 0);
                Monster(Cielo, 2);
                Finish();
                Check("Release the target after negation " + label,
                    ai.OnSelectChain(new[] { jackpot }, new[] { Desc(Jackpot, 1) }, new[] { false }, 0) == 0);
                continue;
            }
            Check("Use JACKPOT for a different card " + label, next == 0);
            Link(jackpot, 1);
            var costs = jackpot.RawOverlays.Select(c => Card(c, CardLocation.Overlay)).ToArray();
            var paid = ai.OnSelectCard(costs, 1, 2, HintMsg.RemoveXyz, false);
            Check("Pay for just one unreserved card " + label, paid.Count == 1 && costs.Contains(paid[0]));
            jackpot.RawOverlays.Remove(paid[0].Id);
            duel.SolvingChainIndex = 2;
            Check("Leave the targeted card for its lower link " + label, Pick(HintMsg.ToDeck, target, other) == other);
            Finish();
        }
    }

    private static void SwordReveals(int first, int second, int expected, bool monster, bool spell, bool spent = false)
    {
        foreach (bool reverse in new[] { false, true })
        {
            // State immediately after Sword drew two. Its Lapi payment is
            // outside the hand and is never an eligible reveal.
            Open(Sword, Lapi, 14558127, 14558127, 27204311, 59438930, first, second);
            duel.Turn = 2;
            var sword = bot.Hand[0];
            var paid = bot.Hand[1];
            Move(sword, CardLocation.Grave);
            Move(paid, CardLocation.Removed);
            if (spent)
            {
                duel.LastSummonPlayer = 0;
                ai.OnSummoning();
            }
            const int fissure = 81674782;
            var front = monster ? Monster(BlueEyes, 0, 1) : null;
            var back = spell ? (enemy.SpellZone[0] = Card(fissure, CardLocation.SpellZone, 1)) : null;
            var cards = bot.Hand.Skip(4).ToArray();
            if (reverse)
                Array.Reverse(cards);
            var descriptions = cards.Select(c => Desc(c.Id, 0)).ToArray();
            string label = first + "/" + second + " vs " +
                (monster && spell ? "both" : monster ? "monster" : spell ? "spell" : "empty field") +
                (spent ? " normal spent" : " normal free") + " reverse=" + reverse;
            int reply = ai.OnSelectChain(cards, descriptions, new[] { false, false }, 0);
            Check("Choose the live Sword reveal " + label,
                reply >= 0 && reply < cards.Length && cards[reply].IsCode(expected) && !ai.HaveSelectedCards());
            var selected = cards[reply];
            Link(selected, 0);
            Move(selected, CardLocation.MonsterZone);
            bot.MonsterZone[0] = selected;
            duel.SummoningCards.Add(selected);
            ai.OnSpSummoned();
            duel.SummoningCards.Clear();
            Finish();

            if (expected == Sharna && front == null || expected == Kulshe && back == null)
            {
                // Special Summon the body with no target. Carol can still
                // Normal Summon, draw and make a Rank 7 with that body.
                var carol = cards[1 - reply];
                Check("Reserve Carol after Sword " + label, carol.IsCode(Carol) &&
                    bot.Hand.Contains(carol) && bot.Banished.Single() == paid);
                Idle().SummonableCards.Add(carol);
                Planned("Normal Summon Carol " + label, MainPhaseAction.MainAction.Summon, 0);
                duel.LastSummonPlayer = 0;
                ai.OnSummoning();
                Move(carol, CardLocation.MonsterZone);
                carol.Sequence = 1;
                bot.MonsterZone[1] = carol;
                Check("Take Carol's summon draw " + label, ai.OnSelectEffectYn(carol, Desc(Carol, 2)));
                Link(carol, 2, true);
                ai.OnDraw(0);
                Finish();
                if (back != null)
                {
                    var main = Idle();
                    main.SpecialSummonableCards.Add(Extra(Jackpot));
                    Extra(Bets).ActionIndex[1] = 1;
                    main.SpecialSummonableCards.Add(Extra(Bets));
                    Planned("Protect Bets against Dimensional Fissure " + label, MainPhaseAction.MainAction.SpSummon, 1);
                    var pair = ai.OnSelectCard(new[] { carol, selected }, 2, 2, HintMsg.XyzMaterial, false);
                    Check("Convert both Sword draws " + label, pair.Contains(carol) && pair.Contains(selected));
                }
                continue;
            }

            int offset = expected == Carol || expected == Cielo ? 2 : 1;
            Check("Accept the summoned monster's follow-up " + label,
                ai.OnSelectChain(new[] { selected }, new[] { Desc(expected, offset) }, new[] { false }, 0) == 0 &&
                bot.Banished.Single() == paid && bot.Hand.Contains(cards[1 - reply]));
            Link(selected, offset);
            var target = expected == Sharna ? front : expected == Kulshe ? back : null;
            if (target != null)
                Check("Return the relevant card " + label, Pick(HintMsg.ToDeck, target) == target);
            Finish();
        }
    }

    private static void CompetingSwordDraws()
    {
        SwordReveals(Sharna, Kulshe, Kulshe, false, true);
        SwordReveals(Sharna, Kulshe, Sharna, true, true);
        foreach (int id in new[] { Lapi, Carol })
        {
            SwordReveals(Sharna, id, id == Carol ? Sharna : id, false, true);
            SwordReveals(Kulshe, id, id == Carol ? Kulshe : id, true, false);
            SwordReveals(Kulshe, id, Kulshe, false, true);
            SwordReveals(Sharna, id, Sharna, true, false);
            SwordReveals(Sharna, id, id == Carol ? Sharna : id, false, false);
        }
        SwordReveals(Cielo, Carol, Cielo, false, false);
        SwordReveals(Sharna, Carol, Carol, false, true, true);
        SwordReveals(Kulshe, Carol, Carol, true, false, true);
        SwordReveals(Sharna, Carol, Carol, false, false, true);
    }

    private static void PlannerDecisions()
    {
        CompareBosses(0, Bets);
        CompareBosses(BlueEyes, Jackpot);
        CompareBosses(7894706, Bets);

        const int ash = 14558127, Veiler = 97268402;
        Open(Stars, Carol, Veiler, ash, 59438930);
        var stars = bot.Hand[0];
        var carol = bot.Hand[1];
        var main = Idle();
        main.SummonableCards.Add(carol);
        Activate(main, stars, Desc(Stars, 0));
        Planned("Stack before committing the normal summon", MainPhaseAction.MainAction.Activate, 0);
        object interrupted = Prediction();
        Check("Search leaves hand and deck counts untouched",
            bot.Hand.Count == 5 && bot.Deck.Count == 35 && bot.GetCardCountInDeck(Cielo) == 3);
        Move(stars, CardLocation.SpellZone);
        Link(stars, 0);
        Link(Monster(84815190, 0, 1), 0);
        duel.NegatedChainIndexList.Add(1);
        Finish();
        Move(stars, CardLocation.Grave);
        Check("Negated Stars leaves neither a prediction nor a queued selection",
            Prediction() == null && !ai.HaveSelectedCards());
        Idle().SummonableCards.Add(carol);
        Planned("Replan from the new Carol offer", MainPhaseAction.MainAction.Summon, 0);
        Check("The replacement is a fresh prediction", !ReferenceEquals(interrupted, Prediction()));

        Open(Carol, Cielo, 27204311, Veiler, 59438930);
        main = Idle();
        main.SummonableCards.Add(bot.Hand[0]);
        Activate(main, bot.Hand[1], Desc(Cielo, 1));
        Planned("Try Carol before paying for Cielo", MainPhaseAction.MainAction.Summon, 0);
        Check("Unchosen Cielo did not prepare a cost", !ai.HaveSelectedCards());

        Open(Sword, Lapi, Lapi, Carol, 27204311);
        var sword = bot.Hand[0];
        var first = bot.Hand[1];
        var second = bot.Hand[2];
        carol = bot.Hand[3];
        main = Idle();
        Activate(main, sword, 0);
        Planned("Convert the redundant Level 7", MainPhaseAction.MainAction.Activate, 0);
        Move(sword, CardLocation.SpellZone);
        Link(sword, 0);
        var payment = Pick(HintMsg.Remove, carol, second, first);
        Check("Select one offered Lapi copy and preserve Carol", payment == first || payment == second);
        Move(payment, CardLocation.Removed);
        Link(Card(ash, CardLocation.Hand, 1), 0);
        duel.NegatedChainIndexList.Add(1);
        Finish();
        Move(sword, CardLocation.Grave);
        Check("Negated Sword retains its real payment and grants no model draw",
            Prediction() == null && bot.Banished.Single() == payment && bot.Hand.Count == 3 &&
            bot.Hand.Count(c => c.IsCode(Lapi)) == 1 && !ai.HaveSelectedCards());
        Idle().SummonableCards.Add(carol);
        Planned("The paid-cost line still has Carol", MainPhaseAction.MainAction.Summon, 0);

        Open(Stars, Carol, Veiler, ash, 59438930);
        Link(Card(Droll, CardLocation.Hand, 1), 0);
        Finish();
        Idle();
        Check("No offered play leaves no pending prediction",
            ai.OnSelectIdleCmd(duel.MainPhase).Action == MainPhaseAction.MainAction.ToEndPhase &&
            Prediction() == null && !ai.HaveSelectedCards());
    }

    private static void PlannerIsolation()
    {
        const System.Reflection.BindingFlags instance = System.Reflection.BindingFlags.NonPublic |
            System.Reflection.BindingFlags.Instance;
        Open(Carol, Lights, 14558127, 59438930, 97268402);
        var main = Idle();
        main.SummonableCards.Add(bot.Hand[0]);
        Planned("No unknown draw receives a concrete identity", MainPhaseAction.MainAction.Summon, 0);
        object outcome = Prediction();
        Type model = outcome.GetType();
        var hand = (System.Collections.Generic.IList<int>)model.GetField("Hand").GetValue(outcome);
        Check("One unresolved draw stays separate from the four known cards",
            hand.Count == 4 && !hand.Contains(Carol) && (int)model.GetField("Unknown").GetValue(outcome) == 1 &&
            (int)model.GetField("Deck").GetValue(outcome) == 34 && bot.Hand.Count == 5 && bot.Deck.Count == 35);
        bot.Hand.RemoveAt(1);
        Check("Live hand changes do not mutate a forecast", hand.Contains(Lights));

        Type type = Executor.GetType();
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
            object plan = choose.Invoke(Executor, new object[] { main });
            watch.Stop();
            Check("Waiting for the shared search slot consumes the same deadline",
                plan == null && gate.CurrentCount == 0 && watch.ElapsedMilliseconds < 1000);
        }
        finally
        {
            if (held > 0)
                gate.Release(held);
        }
        Check("Expired work does not leak or over-release permits", permits > 0 && gate.CurrentCount == permits);
        type.GetMethod("OnDisconnected", instance).Invoke(Executor, new object[] { null });
        Check("Disconnect retires the prediction and cancels future work",
            Prediction() == null && choose.Invoke(Executor, new object[] { main }) == null && gate.CurrentCount == permits);

        // A new duel has two bodies from two completed special summons. Extending
        // through a fifth summon first would expose both to Nibiru.
        Open(Stars, Carol, Cielo, 14558127, 97268402);
        var one = Monster(Sharna, 0);
        var two = Monster(Kulshe, 1);
        foreach (var card in new[] { one, two })
        {
            duel.SummoningCards.Add(card);
            ai.OnSpSummoned();
            duel.SummoningCards.Clear();
        }
        main = Idle();
        Activate(main, bot.Hand[0], Desc(Stars, 0));
        Activate(main, bot.Hand[2], Desc(Cielo, 1));
        main.SummonableCards.Add(bot.Hand[1]);
        main.SpecialSummonableCards.Add(Extra(Bets));
        Planned("Protect the existing pair before extending into Nibiru",
            MainPhaseAction.MainAction.SpSummon, 0);
        var pair = ai.OnSelectCard(new[] { one, two }, 2, 2, HintMsg.XyzMaterial, false);
        Check("The conservative branch commits only the available pair", pair.Contains(one) && pair.Contains(two));
    }

    private static void DelayedChoices()
    {
        const int squeeze = 47605577;
        foreach (bool negate in new[] { false, true })
        {
            Open(squeeze, squeeze, 27204311, 59438930, 97268402);
            NextTurn();
            duel.Phase = DuelPhase.Draw;
            var draw = bot.Hand[0];
            var watch = bot.Hand[1];
            int[] options = { Desc(squeeze, 1), Desc(squeeze, 2) };
            Check("Double Squeeze starts with an immediate draw " + negate,
                Offer(draw) && ai.OnSelectOption(options) == 1);
            Link(draw, 0);
            Move(draw, CardLocation.Grave);
            Finish();
            var until = Executor.GetType().GetField("_rankSevenUntil",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            Check("Drawing alone applies no Rank lock " + negate, (int)until.GetValue(Executor) == 0);
            duel.Phase = DuelPhase.Standby;
            Executor.OnNewPhase();
            Check("Standby uses the other copy's search mode " + negate,
                Offer(watch) && ai.OnSelectOption(options) == 0);
            Link(watch, 0);
            Move(watch, CardLocation.Grave);
            Finish(negate);
            Check("Only the resolved search mode persists through the next turn " + negate,
                (int)until.GetValue(Executor) == (negate ? 0 : duel.Turn + 1));
            NextTurn();
            Monster(Jackpot, 0);
            Check("Next turn's Iris climb respects Squeeze " + negate, Summon(Iris) == negate);
        }

        Open(Fallen, Carol, 27204311, 59438930, 97268402);
        duel.Turn = 2;
        duel.Phase = DuelPhase.Draw;
        Monster(BlueEyes, 0, 1);
        Check("A nonurgent Fallen waits for the Draw Phase window to close",
            !Offer(bot.Hand[0]) && !ai.HaveSelectedCards());
        duel.Phase = DuelPhase.Main1;
        Check("The same Fallen still answers a large monster at Main", Offer(bot.Hand[0]));

        Start();
        Monster(Bets, 5);
        Monster(Cielo, 0);
        Monster(Sharna, 1);
        var carol = Monster(Carol, 2);
        enemy.Graveyard.Add(Card(BlueEyes, CardLocation.Grave, 1));
        Check("Carol can preserve the DARK summon by declining its draw", !Offer(carol, 2));
        Idle().SpecialSummonableCards.Add(Extra(Arise));
        Planned("Convert the three available sevens into Arise-Heart",
            MainPhaseAction.MainAction.SpSummon, 0);
        Start();
        Monster(Bets, 5);
        Monster(Cielo, 0);
        Monster(Sharna, 1);
        carol = Monster(Carol, 2);
        enemy.Graveyard.Add(Card(BlueEyes, CardLocation.Grave, 1));
        bot.Hand.Add(Card(Fallen, CardLocation.Hand));
        Check("An unspent Fallen makes the grave redirect a liability", Offer(carol, 2));
    }

    private static void BeastBattleForecast()
    {
        foreach (bool negated in new[] { true, false })
        {
            Open(Carol, Lights, 14558127, 59438930, 97268402);
            NextTurn();
            NextTurn();
            enemy.LifePoints = 3500;
            var beast = Monster(Beast, 0);
            Link(beast, 1);
            Finish(negated);
            var main = Idle();
            main.CanBattlePhase = true;
            main.SummonableCards.Add(bot.Hand[0]);
            Planned("Reconsider Carol after the Beast wipe, negated " + negated,
                MainPhaseAction.MainAction.Summon, 0);
            object forecast = Prediction();
            int power = (int)forecast.GetType().GetMethod("Attack").Invoke(forecast, null);
            Check("A resolved Beast wipe also prevents newly summoned Carol from attacking directly, negated " +
                negated + ", forecast " + power, power == (negated ? 3700 : 3000));
        }
    }

    private const int Hypernova = 30698243, KingsResonance = 17269895, RedDragon = 70902743;

    private static void Disable(ClientCard card)
    {
        using (var data = new MemoryStream())
        using (var writer = new BinaryWriter(data))
        using (var reader = new BinaryReader(data))
        {
            writer.Write((int)Query.Status);
            writer.Write(1);
            data.Position = 0;
            card.Update(reader, duel);
        }
    }

    private static void TargetingWindows()
    {
        const int destorbim = 94641726, harmonia = 70088809, scarred = 87451661;
        // The native offer had two legal targets despite three monsters.
        // Yazi and Saint Azamina protect themselves in the same position.
        foreach (int id in new[] { destorbim, 43202238, 85065943 })
        foreach (bool disabled in new[] { false, true })
        {
            Start();
            duel.Turn = 2;
            Monster(Sharna, 0);
            Monster(Carol, 1);
            Monster(Sharna, 2);
            var boss = Monster(id, 0, 1);
            Monster(harmonia, 1, 1);
            Monster(scarred, 2, 1);
            if (disabled)
                Disable(boss);
            var main = Idle();
            main.CanBattlePhase = true;
            main.SpecialSummonableCards.Add(Extra(Ptolemy));
            string label = id + (disabled ? " disabled" : " active");
            Planned("Ptolemy into a mixed board " + label, MainPhaseAction.MainAction.SpSummon, 0);
            object projection = Prediction();
            var model = projection.GetType();
            object xyz = ((Array)model.GetField("Field").GetValue(projection)).GetValue(0);
            int retained = disabled ? 0 : 1;
            Check("Leave exactly the protected monster and material " + label,
                (int)model.GetField("Monsters").GetValue(projection) == retained &&
                (int)xyz.GetType().GetField("Materials").GetValue(xyz) == retained);

            Start();
            duel.Turn = 2;
            boss = Monster(id, 0, 1);
            Monster(harmonia, 1, 1);
            Monster(scarred, 2, 1);
            if (disabled)
                Disable(boss);
            var ptolemy = Monster(Ptolemy, 0);
            var materials = new[] { Sharna, Carol, Sharna };
            ptolemy.RawOverlays.AddRange(materials);
            Link(ptolemy, 1);
            var offered = materials.Select(m => new ClientCard(m, CardLocation.Overlay, -1)).ToArray();
            Check("Match detach cost to the available targets " + label,
                ai.OnSelectCard(offered, 1, 3 - retained, HintMsg.RemoveXyz, false).Count == 3 - retained);
            Finish();
        }

        Start();
        duel.Turn = 2;
        var storm = Monster(destorbim, 0, 1);
        var jackpot = Monster(Jackpot, 0);
        jackpot.RawOverlays.AddRange(new[] { Carol, Sharna });
        Check("Destorbim remains available to non-targeting Jackpot",
            ai.OnSelectChain(new[] { jackpot }, new[] { Desc(Jackpot, 1) }, new[] { false }) == 0);
        Link(jackpot, 1, true);
        Check("Resolve Jackpot against Destorbim", Pick(HintMsg.ToDeck, storm) == storm);
        Finish();
    }

    private static ClientCard EnemyFieldCard(int id, CardLocation location, int slot)
    {
        // Use the duel's field references for continuous protection from
        // other cards, including protection shared by two monsters.
        var card = Card(id, location, 1);
        duel.AddCard(location, card, 1, slot, card.Position, id);
        return card;
    }

    private static void BetsTargetProtection()
    {
        const int veil = 96457619, haine = 84523092;
        foreach (string state in new[] { "Veil", "no material", "disabled Veil", "bare", "two Haine", "one Haine" })
        foreach (bool reverse in new[] { false, true })
        {
            Open(Sharna, Lapi);
            duel.Turn = 2;
            var bets = EnemyFieldCard(Bets, CardLocation.MonsterZone, 0);
            if (state != "no material")
                bets.RawOverlays.Add(Carol);
            if (state == "Veil" || state == "no material" || state == "disabled Veil")
            {
                var trap = EnemyFieldCard(veil, CardLocation.SpellZone, 0);
                if (state == "disabled Veil")
                    Disable(trap);
            }
            if (state == "one Haine" || state == "two Haine")
                EnemyFieldCard(haine, CardLocation.MonsterZone, 1);
            if (state == "two Haine")
                EnemyFieldCard(haine, CardLocation.MonsterZone, 2);

            // Unlike EMZ immunity, targeting protection leaves JACKPOT live.
            // A single Haine protects Bets but cannot protect itself.
            bool covered = state == "Veil" || state == "two Haine";
            string label = state + " reverse=" + reverse;
            var jackpot = covered ? Monster(Jackpot, 1) : null;
            if (covered)
                jackpot.RawOverlays.Add(Carol);
            var offers = reverse ? bot.Hand.Reverse().ToArray() : bot.Hand.ToArray();
            int reply = ai.OnSelectChain(offers, offers.Select(c => Desc(c.Id, 0)).ToArray(), new[] { false, false }, 0);
            Check("Reveal against Main Monster Zone Bets " + label,
                reply >= 0 && reply < offers.Length && offers[reply].IsCode(covered ? Lapi : Sharna));
            var selected = offers[reply];
            Link(selected, 0);
            Move(selected, CardLocation.MonsterZone);
            bot.MonsterZone[0] = selected;
            Finish();
            if (!covered)
            {
                var target = state == "one Haine" ? enemy.MonsterZone[1] : bets;
                Check("Sharna has a legal return " + label, Offer(selected, 1));
                Link(selected, 1);
                Check("Use the exposed target " + label, Pick(HintMsg.ToDeck, target) == target);
                Finish();
                continue;
            }

            Check("Lapi draws below the non-targeting return " + label,
                FirstTrigger(selected, 1, jackpot, reverse) == selected);
            Link(selected, 1);
            Check("JACKPOT can still return Bets " + label, Offer(jackpot, 1));
            Link(jackpot, 1);
            var cost = Card(Carol, CardLocation.Overlay);
            Check("Pay for one return " + label, Pick(HintMsg.RemoveXyz, cost) == cost);
            jackpot.RawOverlays.Clear();
            duel.SolvingChainIndex = 2;
            var field = enemy.GetMonsters().Concat(enemy.GetSpells()).ToArray();
            if (reverse)
                Array.Reverse(field);
            Check("Return the protected Main Monster Zone Bets " + label, Pick(HintMsg.ToDeck, field) == bets);
            Finish();
        }

        foreach (string state in new[] { "bare", "EMZ", "two Haine" })
        {
            Open(Fallen);
            duel.Turn = 2;
            var fallen = bot.Hand.Single();
            var bets = EnemyFieldCard(Bets, CardLocation.MonsterZone, state == "EMZ" ? 5 : 0);
            var own = Monster(Carol, 0);
            if (state == "two Haine")
            {
                EnemyFieldCard(haine, CardLocation.MonsterZone, 1);
                EnemyFieldCard(haine, CardLocation.MonsterZone, 2);
            }
            // Our own Carol keeps the activation legal even if all opposing
            // monsters are untargetable. Save Fallen in that case.
            Check("Fallen against Bets " + state, Offer(fallen) == (state == "bare"));
            if (state != "bare")
                continue;
            Move(fallen, CardLocation.SpellZone);
            Link(fallen, null);
            Check("Send Albion for the exposed copy", Pick(HintMsg.ToGrave, Extra(Ecclesia), Extra(Albion)) == Extra(Albion));
            Dump(Albion);
            Check("Destroy Main Monster Zone Bets", Pick(HintMsg.Destroy, own, bets) == bets);
            Finish();
        }
    }

    private static void ObservedAttribute(ClientCard card, CardAttribute attribute)
    {
        using (var buffer = new MemoryStream())
        using (var writer = new BinaryWriter(buffer))
        using (var reader = new BinaryReader(buffer))
        {
            writer.Write((int)Query.Attribute);
            writer.Write((int)attribute);
            buffer.Position = 0;
            card.Update(reader, duel);
        }
    }

    private static void ProtectedSetCards()
    {
        const int knight = 41721210, elf = 27381364, mudragon = 54757758;
        foreach (bool hidden in new[] { true, false })
        foreach (bool reverse in new[] { false, true })
        foreach (string state in new[] { "active", "disabled", "removed" })
        {
            Open(Kulshe, Lapi);
            duel.Turn = 2;
            var dragon = EnemyFieldCard(knight, CardLocation.MonsterZone, 0);
            var back = EnemyFieldCard(hidden ? 0 : City, CardLocation.SpellZone, 0);
            if (state == "disabled")
                Disable(dragon);
            if (state == "removed")
            {
                enemy.MonsterZone[0] = null;
                dragon.Location = CardLocation.Grave;
                enemy.Graveyard.Add(dragon);
                ai.OnMove(dragon, 1, (int)CardLocation.MonsterZone, 1, (int)CardLocation.Grave);
            }
            var jackpot = Monster(Jackpot, 1);
            jackpot.RawOverlays.AddRange(new[] { Carol, Cielo, Sharna });
            string label = state + " hidden=" + hidden + " reverse=" + reverse;
            var offers = reverse ? bot.Hand.Reverse().ToArray() : bot.Hand.ToArray();
            int reply = ai.OnSelectChain(offers, offers.Select(c => Desc(c.Id, 0)).ToArray(), new[] { false, false }, 0);
            Check("Kulshe checks Dragon Knight " + label, reply >= 0 && reply < offers.Length &&
                offers[reply].IsCode(state == "active" ? Lapi : Kulshe));
            var selected = offers[reply];
            Link(selected, 0);
            Move(selected, CardLocation.MonsterZone);
            bot.MonsterZone[0] = selected;
            Finish();
            Check("Resolve the hand summon before JACKPOT " + label,
                FirstTrigger(selected, 1, jackpot, reverse) == selected);
            Link(selected, 1);
            if (state != "active")
            {
                Check("Kulshe can target the exposed card " + label, Pick(HintMsg.ToDeck, back) == back);
                Finish();
                continue;
            }

            Check("JACKPOT can return both protected and protecting cards " + label, Offer(jackpot, 1));
            Link(jackpot, 1);
            var costs = jackpot.RawOverlays.Select(id => Card(id, CardLocation.Overlay)).ToArray();
            var paid = ai.OnSelectCard(costs, 1, 2, HintMsg.RemoveXyz, false);
            Check("Pay for both non-targeting returns " + label, paid.Distinct().Count() == 2 && paid.All(costs.Contains));
            foreach (var card in paid)
                jackpot.RawOverlays.Remove(card.Id);
            duel.SolvingChainIndex = 2;
            var field = reverse ? new[] { back, dragon } : new[] { dragon, back };
            var returns = ai.OnSelectCard(field, 2, 2, HintMsg.ToDeck, false);
            Check("Return both without revealing a Set identity " + label,
                returns.Contains(dragon) && returns.Contains(back) && (!hidden || back.Id == 0));
            Finish();
        }

        foreach (int slot in new[] { 0, 1 })
        {
            // Mudragon has declared FIRE, protecting itself and Elf. The
            // unknown monster is a legal target only outside Elf's arrows.
            Open(Sharna, Lapi);
            duel.Turn = 2;
            var link = EnemyFieldCard(elf, CardLocation.MonsterZone, 5);
            using (var buffer = new MemoryStream())
            using (var writer = new BinaryWriter(buffer))
            using (var reader = new BinaryReader(buffer))
            {
                writer.Write((int)Query.Link);
                writer.Write(link.Data.Level);
                writer.Write(link.Data.LinkMarker);
                buffer.Position = 0;
                link.Update(reader, duel);
            }
            Check("EMZ Elf points to opposing main slots 0 and 2", link.GetLinkedZones() == 5);
            var fusion = EnemyFieldCard(mudragon, CardLocation.MonsterZone, 4);
            ObservedAttribute(fusion, CardAttribute.Fire);
            var unknown = EnemyFieldCard(0, CardLocation.MonsterZone, slot);
            int reply = ai.OnSelectChain(bot.Hand, new[] { Desc(Sharna, 0), Desc(Lapi, 0) }, new[] { false, false }, 0);
            Check("Use only Elf's linked zones for a hidden monster " + slot,
                reply == (slot == 0 ? 1 : 0) && unknown.Id == 0);
        }
    }

    private static void RestrictedReturns()
    {
        const int hunter = 4130270, infiniteLight = 72883039, metaion = 74530899;
        foreach (bool disabled in new[] { false, true })
        {
            // G.B. Hunter blocks all on-field returns. Both Xyz Summons are
            // legal, but the server cannot offer JACKPOT's return until it lifts.
            Start();
            duel.Turn = 2;
            var blocker = Monster(hunter, 0, 1);
            if (disabled)
                Disable(blocker);
            Monster(BlueEyes, 1, 1);
            enemy.SpellZone[0] = Card(City, CardLocation.SpellZone, 1);
            Monster(Carol, 0);
            Monster(Lapi, 1);
            var main = Idle();
            main.SpecialSummonableCards.Add(Extra(Jackpot));
            Extra(Bets).ActionIndex[1] = 1;
            main.SpecialSummonableCards.Add(Extra(Bets));
            Planned("G.B. Hunter disabled=" + disabled, MainPhaseAction.MainAction.SpSummon, disabled ? 0 : 1);

            foreach (int id in new[] { Sharna, Kulshe })
            {
                Open(id, Lapi);
                duel.Turn = 2;
                blocker = Monster(hunter, 0, 1);
                if (disabled)
                    Disable(blocker);
                enemy.SpellZone[0] = Card(City, CardLocation.SpellZone, 1);
                int reveal = ai.OnSelectChain(bot.Hand, new[] { Desc(id, 0), Desc(Lapi, 0) }, new[] { false, false }, 0);
                Check("Drawn monster vs Hunter " + id + " disabled=" + disabled, reveal == (disabled ? 0 : 1));
            }

            // Infinite Light is a legal return even while it protects Metaion.
            // Kulshe claims it, leaving no useful detach unless the trap is off.
            Start();
            NextTurn();
            var jackpot = Monster(Jackpot, 0);
            jackpot.RawOverlays.AddRange(new[] { Carol, Lapi });
            var kulshe = Monster(Kulshe, 1);
            var lord = Monster(metaion, 0, 1);
            var light = enemy.SpellZone[0] = Card(infiniteLight, CardLocation.SpellZone, 1);
            if (disabled)
                Disable(light);
            Check("Reserve Infinite Light for Kulshe " + disabled, FirstTrigger(kulshe, 1, jackpot, false) == kulshe);
            Link(kulshe, 1);
            duel.CurrentChainInfo[0].Targets.Add(Pick(HintMsg.ToDeck, light));
            int next = ai.OnSelectChain(new[] { jackpot }, new[] { Desc(Jackpot, 1) }, new[] { false }, 0);
            Check("Count only unreserved, returnable cards under Infinite Light " + disabled, next == (disabled ? 0 : -1));
            if (disabled)
            {
                Link(jackpot, 1);
                var costs = jackpot.RawOverlays.Select(c => Card(c, CardLocation.Overlay)).ToArray();
                var paid = ai.OnSelectCard(costs, 1, 2, HintMsg.RemoveXyz, false);
                Check("One material for the exposed Timelord", paid.Count == 1 && costs.Contains(paid[0]));
                jackpot.RawOverlays.Remove(paid[0].Id);
                duel.SolvingChainIndex = 2;
                Check("Return Metaion while Infinite Light is disabled", Pick(HintMsg.ToDeck, light, lord) == lord);
            }
            Finish();
        }
    }

    private static void UnaffectedReturns()
    {
        const int falcon = 86221741, rising = 71222868, armor = 54082269, arrival = 11738489;
        const int sigma = 42632209, noir = 83827392, destorbim = 94641726;
        const int howitzer = 87182127, cyberdarkEnd = 37542782;
        foreach (int id in new[] { Bets, sigma, noir, falcon, rising, armor, arrival, howitzer, cyberdarkEnd })
        foreach (bool protectedNow in new[] { true, false })
        {
            Start();
            NextTurn();
            var jackpot = Monster(Jackpot, 0);
            jackpot.RawOverlays.AddRange(new[] { Carol, Lapi });
            var sharna = Monster(Sharna, 1);
            // Bets and Final Sigma depend on the zone. Noir depends on
            // the current material count, regardless of attached identities.
            bool zone = id == Bets || id == sigma;
            var target = Monster(id, (zone && protectedNow) || id == arrival ? 5 : 0, 1);
            if (id == noir)
                target.RawOverlays.AddRange(Enumerable.Repeat(0, protectedNow ? 5 : 4));
            else if (!zone && !protectedNow)
                Disable(target);
            string label = target.Name + " protected=" + protectedNow;
            Check("Do not return an unaffected monster " + label,
                FirstTrigger(sharna, 1, jackpot, false) == (protectedNow ? null : sharna));
            Check("JACKPOT checks immunity separately from targeting " + label,
                Offer(jackpot, 1) == !protectedNow && jackpot.OverlayCount == 2 && !ai.HaveSelectedCards());
        }

        foreach (bool reverse in new[] { false, true })
        foreach (int id in new[] { Magician, destorbim })
        {
            Start();
            NextTurn();
            var jackpot = Monster(Jackpot, 0);
            jackpot.RawOverlays.AddRange(new[] { Carol, Lapi });
            var immune = Monster(falcon, 0, 1);
            var live = Monster(id, 1, 1);
            var offers = reverse ? new[] { live, immune } : new[] { immune, live };
            string label = live.Name + " reverse=" + reverse;
            Check("Use the non-targeting return " + label,
                ai.OnSelectChain(new[] { jackpot }, new[] { Desc(Jackpot, 1) }, new[] { false }) == 0);
            Link(jackpot, 1);
            var costs = jackpot.RawOverlays.Select(c => Card(c, CardLocation.Overlay)).ToArray();
            var paid = ai.OnSelectCard(costs, 1, 2, HintMsg.RemoveXyz, false);
            Check("Pay only for one affected card " + label, paid.Count == 1 && costs.Contains(paid[0]));
            jackpot.RawOverlays.Remove(paid[0].Id);
            duel.SolvingChainIndex = 1;
            Check("Leave Ultimate Falcon in place " + label, Pick(HintMsg.ToDeck, offers) == live);
            Finish();
            if (id == Magician)
            {
                Start();
                NextTurn();
                immune = Monster(falcon, 0, 1);
                live = Monster(Magician, 1, 1);
                offers = reverse ? new[] { live, immune } : new[] { immune, live };
                var sharna = Monster(Sharna, 1);
                Check("Sharna has one effective target " + label, Offer(sharna, 1));
                Link(sharna, 1);
                Check("Sharna targets Dark Magician over Ultimate Falcon " + label, Pick(HintMsg.ToDeck, offers) == live);
                Finish();
            }
        }
        CompareBosses(falcon, Bets);
        CompareBosses(destorbim, Jackpot);
        CompareBosses(Bets, Jackpot); // Their Bets occupies a Main Monster Zone.
    }

    private static void ProtectedReturns()
    {
        foreach (string state in new[] { "cold", "ordinary", "live", "spent", "disabled" })
        {
            Start();
            duel.Turn = 2;
            Monster(Carol, 0);
            Monster(Carol, 1);
            Monster(Lapi, 2);
            var boss = Monster(state == "ordinary" ? BlueEyes : Hypernova, 0, 1);
            Monster(Magician, 1, 1);
            Monster(BlueEyes, 2, 1);
            if (state == "disabled")
                Disable(boss);
            if (state == "spent")
            {
                Link(boss, 0, true);
                Finish(true);
            }
            var main = Idle();
            main.CanBattlePhase = true;
            main.SpecialSummonableCards.Add(Extra(Ptolemy));
            // On a cold runtime JIT work can exhaust the planning budget.
            // Verify the live action first, then inspect fresh forecasts.
            if (state == "cold")
            {
                var opening = ai.OnSelectIdleCmd(main);
                Check("Choose the legal Ptolemy summon on cold start",
                    opening.Action == MainPhaseAction.MainAction.SpSummon && opening.Index == 0);
                continue;
            }
            Planned("Plan Ptolemy against " + state + " defenders", MainPhaseAction.MainAction.SpSummon, 0);
            // Spending the wipe does not remove Hypernova's targeting immunity.
            object projection = Prediction();
            var model = projection.GetType();
            var bodies = (Array)model.GetField("Field").GetValue(projection);
            object xyz = bodies.GetValue(0);
            int retained = state == "live" || state == "spent" ? 1 : 0;
            Check("Preserve untargetable defenders in the forecast " + state,
                (int)model.GetField("Monsters").GetValue(projection) == retained);
            Check("Only detach for legal Ptolemy targets " + state,
                (int)xyz.GetType().GetField("Materials").GetValue(xyz) == retained);
            Check("Forecast the remaining wipe separately " + state,
                (bool)model.GetField("LiveSweep").GetValue(projection) == (state == "live"));
        }

        Start();
        duel.Turn = 2;
        var ptolemy = Monster(Ptolemy, 0);
        ptolemy.RawOverlays.AddRange(new[] { Carol, Cielo, Lapi });
        var nova = Monster(Hypernova, 0, 1);
        Check("Ptolemy holds against a lone untargetable monster",
            ai.OnSelectChain(new[] { ptolemy }, new[] { Desc(Ptolemy, 1) }, new[] { false }) < 0);
        var other = Monster(BlueEyes, 1, 1);
        var jackpot = Monster(Jackpot, 1);
        jackpot.RawOverlays.AddRange(new[] { Cielo, Lapi });
        Link(jackpot, 1, true);
        Check("Non-targeting Jackpot returns Hypernova on resolution",
            Pick(HintMsg.ToDeck, other, nova) == nova);
        Finish();

        foreach (string state in new[] { "resolved", "negated", "two summons", "expired" })
        {
            Start();
            duel.Turn = 2;
            var first = Monster(Cielo, 0);
            var second = Monster(Lapi, 1);
            jackpot = Monster(Jackpot, 2);
            jackpot.RawOverlays.AddRange(new[] { Cielo, Lapi });
            foreach (var card in new[] { first, second, jackpot }.Skip(state == "two summons" ? 1 : 0))
            {
                duel.SummoningCards.Add(card);
                ai.OnSpSummoned();
                duel.SummoningCards.Clear();
            }
            bot.MonsterZone[0] = bot.MonsterZone[1] = null;
            Link(Card(KingsResonance, CardLocation.SpellZone, 1), 0, true);
            Finish(state == "negated");
            // The protection includes a Red Dragon arriving after resolution.
            Monster(RedDragon, 0, 1);
            if (state == "expired")
            {
                NextTurn();
                NextTurn();
            }
            int reply = ai.OnSelectChain(new[] { jackpot }, new[] { Desc(Jackpot, 1) }, new[] { false });
            Check("Respect the King's Resonance protection window " + state,
                reply == (state == "resolved" ? -1 : 0));
            // Sharna can target a protected RDA, but cannot return it.
            var blade = Monster(Sharna, 0);
            Check("Sharna and JACKPOT both respect King's Resonance " + state,
                FirstTrigger(blade, 1, jackpot, false) == (state == "resolved" ? null : blade));
        }
    }

    private static void ShowdownPrevention()
    {
        const int peace = 33782437, waboku = 12607053, wombat = 9637706;
        foreach (string state in new[] { "Peace", "Peace above lethal", "negated Peace", "one draw", "Waboku",
            "Des Wombat", "live Hypernova", "spent Hypernova", "disabled Hypernova" })
        {
            Open(Lights, Lights);
            duel.Turn = 2;
            enemy.LifePoints = state == "Peace" || state.EndsWith("Hypernova", StringComparison.Ordinal) ? 3000 : 3001;
            var boss = Monster(Showdown, 0);
            boss.RawOverlays.AddRange(new[] { Lights, Cielo, Carol });
            if (state.Contains("Peace") || state == "one draw")
            {
                Link(Card(peace, CardLocation.SpellZone, 0), 0, true);
                if (state != "negated Peace")
                    ai.OnDraw(0);
                if (state != "negated Peace" && state != "one draw")
                    ai.OnDraw(1);
                Finish(state == "negated Peace");
            }
            else if (state == "Waboku")
            {
                Link(Card(waboku, CardLocation.SpellZone, 1), 0, true);
                Finish();
            }
            else if (state == "Des Wombat")
                Monster(wombat, 0, 1);
            else
            {
                var nova = Monster(Hypernova, 0, 1);
                if (state == "spent Hypernova")
                {
                    Link(nova, 0, true);
                    Finish(true);
                }
                if (state == "disabled Hypernova")
                    Disable(nova);
            }
            // GameAI may enter Battle by default. Check whether it took the
            // priority win line, independently of the fallback phase change.
            var main = Idle();
            main.CanBattlePhase = true;
            ai.OnSelectIdleCmd(main);
            bool lethal = state != "Peace above lethal" && state != "Waboku" && state != "live Hypernova";
            Check("Separate LP loss from prevented damage " + state,
                (ai.LastDecisionSource ?? "").Contains("TakeShowdownWin") == lethal);
            duel.Phase = DuelPhase.BattleStart;
            ai.OnNewPhase();
            Link(boss, 0, true);
            bool three = state != "negated Peace" && state != "one draw";
            Check("Spend a pair only when it improves the outcome " + state,
                ai.OnSelectYesNo(Desc(Showdown, 1)) == three);
            boss.RawOverlays.AddRange(three ? new[] { Lights, Lights } : new[] { Kulshe, Sharna });
            Check("Take a legal Showdown payoff " + state, ai.OnSelectYesNo(Desc(Showdown, 2)));
            if (three)
                Check("Choose direct LP loss " + state,
                    ai.OnSelectOption(new[] { Desc(Showdown, 3), Desc(Showdown, 4) }) == 1);
            Finish();
        }
    }

    private const int Showdown = 101308041, Twinkling = 101308064;

    // Cielo's mandatory amount is two. A short Deck changes the minimum
    // hand contribution and skips the script's initial yes/no prompt.
    private static ClientCard ShowdownBattle(int lp, int[] material, params int[] hand)
    {
        Open(hand.Concat(material).ToArray());
        duel.Turn = 2;
        enemy.LifePoints = lp;
        var boss = Extra(Showdown);
        bot.ExtraDeck.Remove(boss);
        boss.Location = CardLocation.MonsterZone;
        boss.Sequence = 0;
        bot.MonsterZone[0] = boss;
        foreach (int id in material)
        {
            bot.Hand.RemoveAt(hand.Length);
            boss.RawOverlays.Add(id);
        }
        if (lp == 8000)
            Monster(BlueEyes, 0, 1);
        if (lp == 2999)
            while (bot.Deck.Count > 1)
                bot.Deck.RemoveAt(bot.Deck.Count - 1);
        duel.Phase = DuelPhase.BattleStart;
        ai.OnNewPhase();
        Check("Battle Start offers Showdown for " + lp,
            ai.OnSelectChain(new[] { boss }, new[] { Desc(Showdown, 0) }, new[] { false }) == 0);
        Link(boss, 0, true);
        return boss;
    }

    private static void ShowdownModes()
    {
        const int ash = 14558127;
        var boss = ShowdownBattle(4200, new[] { Carol, Lapi }, ash, Twinkling);
        Check("Two existing sevens keep the hand intact", !ai.OnSelectYesNo(Desc(Showdown, 1)));
        boss.RawOverlays.AddRange(new[] { Sharna, Stars });
        Check("Accept the two-sevens detach", ai.OnSelectYesNo(Desc(Showdown, 2)));
        var offered = new[] { Card(Carol, CardLocation.Overlay), Card(Lapi, CardLocation.Overlay),
            Card(Sharna, CardLocation.Overlay) };
        var pay = ai.OnSelectCard(offered, 2, 2, HintMsg.RemoveXyz, false);
        Check("Only the two offered Level 7 costs", pay.Count == 2 && pay.Distinct().Count() == 2 &&
            pay.All(c => offered.Contains(c)));
        Finish();

        foreach (int lp in new[] { 3000, 4800, 2999 })
        {
            boss = ShowdownBattle(lp, new[] { Cielo, Cielo }, ash, Cielo);
            int minimum = Math.Max(0, 2 - bot.Deck.Count);
            if (minimum == 0)
                Check("Hand guarantees three copies at " + lp, ai.OnSelectYesNo(Desc(Showdown, 1)));
            var third = ai.OnSelectCard(bot.Hand.ToArray(), minimum, 2, HintMsg.XyzMaterial, false);
            Check("Attach exactly the third Cielo at " + lp, third.Count == 1 && third[0] == bot.Hand[1]);
            bot.Hand.Remove(third[0]);
            boss.RawOverlays.AddRange(new[] { Cielo, Stars });
            Check("Prefer LP loss to doubling at " + lp, ai.OnSelectYesNo(Desc(Showdown, 2)) &&
                ai.OnSelectOption(new[] { Desc(Showdown, 3), Desc(Showdown, 4) }) == 1);
            // SelectSubGroup prompts advance one card at a time.
            for (int i = 0; i < 3; ++i)
            {
                var copy = new ClientCard(Cielo, CardLocation.Overlay, -1);
                Check("Take a legal identical-name overlay " + i, Pick(HintMsg.RemoveXyz, copy) == copy);
            }
            Finish();
        }

        boss = ShowdownBattle(8000, new[] { Cielo, Lapi, Carol }, ash, Lights, Twinkling);
        Check("Attach for five names", ai.OnSelectYesNo(Desc(Showdown, 1)));
        var additions = ai.OnSelectCard(bot.Hand.ToArray(), 0, 2, HintMsg.XyzMaterial, false);
        Check("Attach both distinct archetype spells, keeping Ash", additions.Count == 2 &&
            additions.Contains(bot.Hand[1]) && additions.Contains(bot.Hand[2]));
        foreach (var card in additions)
        {
            bot.Hand.Remove(card);
            boss.RawOverlays.Add(card.Id);
        }
        Check("Prefer 5000 and repeat attacks over doubling",
            ai.OnSelectYesNo(Desc(Showdown, 2)) &&
            ai.OnSelectOption(new[] { Desc(Showdown, 3), Desc(Showdown, 5) }) == 1);
        var candidates = boss.RawOverlays.Select(id => new ClientCard(id, CardLocation.Overlay, -1)).ToList();
        while (candidates.Count > 0)
        {
            var next = Pick(HintMsg.RemoveXyz, candidates.ToArray());
            Check("Select one remaining distinct name " + candidates.Count, candidates.Remove(next));
        }
        Finish();
        Check("Showdown enables Stars' one-sided draw",
            ai.OnSelectOption(new[] { Desc(Stars, 3), Desc(Stars, 4) }) == 1);
        Check("Showdown enables City's draw", ai.OnSelectOption(new[] { Desc(City, 1), Desc(City, 2) }) == 1);
    }

    private static void SpellAnswerControls()
    {
        const int dragite = 9464441, baronne = 84815190, moYe = 20001443, chixiao = 69248256;
        foreach (string state in new[] { "only Dragite", "only Baronne", "Baronne spent", "Dragite spent",
            "Baronne disabled", "Dragite disabled", "Baronne last turn", "Dragite last turn", "only one copy" })
        {
            Open(Twinkling, state == "only one copy" ? Stars : Twinkling, Carol, Sharna, Kulshe);
            var fleur = Monster(baronne, 0, 1);
            var rock = Monster(dragite, 1, 1);
            var other = Monster(chixiao, 2, 1);
            enemy.Graveyard.Add(Card(moYe, CardLocation.Grave, 1));
            if (state == "only Dragite")
                enemy.MonsterZone[0] = null;
            if (state == "only Baronne")
                enemy.MonsterZone[1] = null;
            var tested = state.StartsWith("Baronne", StringComparison.Ordinal) ? fleur : rock;
            if (state.EndsWith("disabled", StringComparison.Ordinal))
                Disable(tested);
            if (state.EndsWith("spent", StringComparison.Ordinal) || state.EndsWith("last turn", StringComparison.Ordinal))
            {
                Link(tested, 1, true);
                Finish();
                if (state.EndsWith("last turn", StringComparison.Ordinal))
                {
                    NextTurn();
                    NextTurn();
                }
            }
            Link(other, 1, true);
            Finish();
            var main = Idle();
            foreach (var card in bot.Hand.Where(c => c.Id == Twinkling))
                Activate(main, card, Desc(Twinkling, 0));
            var selected = ai.OnSelectIdleCmd(main);
            Check("Twinkling can start with " + state, selected.Action == MainPhaseAction.MainAction.Activate);
            Move(main.ActivableCards[selected.Index], CardLocation.SpellZone);
            // Dragite refreshes on a later turn. A face-up Baronne does not.
            bool draw = state == "Dragite last turn";
            Check("Choose the right first effect with " + state,
                ai.OnSelectOption(new[] { Desc(Twinkling, 1), Desc(Twinkling, 2) }) == (draw ? 0 : 1));
            if (!draw && state != "only one copy")
            {
                var live = state == "only Baronne" || tested == rock && state != "only Dragite" ? fleur : rock;
                Check("Return the live Spell negate with " + state,
                    Pick(HintMsg.ToDeck, enemy.GetMonsters().ToArray()) == live);
            }
        }
    }

    private static void TwoSpellNegates()
    {
        const int dragite = 9464441, baronne = 84815190, moYe = 20001443;
        foreach (int negate in new[] { dragite, baronne })
        {
            Open(Twinkling, Twinkling, Kulshe, Sharna, Carol);
            MonsterInterruption();
            var first = bot.Hand[0];
            var second = bot.Hand[1];
            var a = Monster(baronne, 0, 1);
            var b = Monster(dragite, 1, 1);
            enemy.Graveyard.Add(Card(moYe, CardLocation.Grave, 1));
            Check("Start a two-copy line against both Spell negates " + negate,
                TwinklingOffer(first, true) == MainPhaseAction.MainAction.Activate);
            Move(first, CardLocation.SpellZone);
            Check("Lead with draw against two live Spell negates " + negate,
                ai.OnSelectOption(new[] { Desc(Twinkling, 2), Desc(Twinkling, 1) }) == 1);
            Link(first, 0);
            var spent = negate == dragite ? b : a;
            var live = negate == dragite ? a : b;
            Link(spent, 1);
            duel.NegatedChainIndexList.Add(1);
            Move(first, CardLocation.Grave);
            Finish();
            Check("The other spell is still available after negation " + negate,
                TwinklingOffer(second, true) == MainPhaseAction.MainAction.Activate);
            Move(second, CardLocation.SpellZone);
            // The one remaining mode skips SelectOption entirely.
            Check("Lock the remaining negator out of its own response " + negate,
                Pick(HintMsg.ToDeck, spent, live) == live);
            Link(second, 0, true);
            Finish();
        }

        Open(Twinkling, Twinkling, Kulshe, Sharna, Carol);
        MonsterInterruption();
        var spell = bot.Hand[0];
        var fleur = Monster(baronne, 0, 1);
        var rock = Monster(dragite, 1, 1);
        Check("A dry Dragite does not require a draw bait",
            TwinklingOffer(spell, true) == MainPhaseAction.MainAction.Activate);
        Move(spell, CardLocation.SpellZone);
        Check("Without WATER in the opposing GY, answer Baronne directly",
            ai.OnSelectOption(new[] { Desc(Twinkling, 1), Desc(Twinkling, 2) }) == 1 &&
            Pick(HintMsg.ToDeck, rock, fleur) == fleur);
    }

    private static void KeepLightsForShowdown()
    {
        Open(Lights, Lights, Lights, 97268402, 59438930);
        var trap = bot.Hand[0];
        Move(trap, CardLocation.SpellZone);
        trap.Position = (int)CardPosition.FaceDownDefence;
        NextTurn();
        enemy.LifePoints = 3000;
        Check("A pair of Lights enables the opponent-turn Showdown line",
            ai.OnSelectChain(new[] { trap }, new[] { Desc(Lights, 0) }, new[] { false }) == 0);
        trap.Position = (int)CardPosition.FaceUpAttack;
        Link(trap, 0, true);
        var boss = Extra(Showdown);
        Check("One Lights overlay can finish the triplet", Pick(HintMsg.SpSummon, Extra(Bets), Extra(Jackpot), boss) == boss);
        bot.ExtraDeck.Remove(boss);
        boss.Location = CardLocation.MonsterZone;
        boss.Position = (int)CardPosition.FaceUpDefence;
        boss.Sequence = 0;
        bot.MonsterZone[0] = boss;
        Move(trap, CardLocation.Overlay);
        boss.RawOverlays.Add(Lights);
        Finish();
        NextTurn();
        var ash = Card(14558127, CardLocation.Hand);
        bot.Hand.Add(ash);
        bot.Deck.RemoveAt(bot.Deck.Count - 1);
        ai.OnDraw(0);
        var main = Idle();
        main.CanBattlePhase = true;
        main.ReposableCards.Add(boss);
        main.SpellSetableCards.Add(bot.Hand[0]);
        main.SpellSetableCards.Add(bot.Hand[1]);
        Check("Keep both Lights for lethal while Showdown is in Defense",
            !Offer(bot.Hand[0], 0, ExecutorType.SpellSet));
        Check("Enter Battle before setting or repositioning",
            ai.OnSelectIdleCmd(main).Action == MainPhaseAction.MainAction.ToBattlePhase);
        duel.Phase = DuelPhase.BattleStart;
        ai.OnNewPhase();
        Check("Resolve the Battle Start trigger even in Defense",
            ai.OnSelectChain(new[] { boss }, new[] { Desc(Showdown, 0) }, new[] { false }) == 0);
        Link(boss, 0, true);
        Check("Attach two from hand for LP loss", ai.OnSelectYesNo(Desc(Showdown, 1)));
        var hand = ai.OnSelectCard(bot.Hand.ToArray(), 0, 2, HintMsg.XyzMaterial, false);
        Check("Keep Veiler, Ogre and Ash while attaching both Lights",
            hand.Count == 2 && hand.Distinct().Count() == 2 && hand.All(c => c.Id == Lights));
        foreach (var extra in hand)
        {
            bot.Hand.Remove(extra);
            boss.RawOverlays.Add(extra.Id);
        }
        Check("Detach Lights for LP loss when Lua offers a single mode", ai.OnSelectYesNo(Desc(Showdown, 2)));
        for (int i = 0; i < 3; ++i)
        {
            var overlay = new ClientCard(Lights, CardLocation.Overlay, -1);
            Check("Use the next offered Lights material " + i, Pick(HintMsg.RemoveXyz, overlay) == overlay);
        }
        Finish();
    }

    private static MainPhaseAction.MainAction TwinklingOffer(ClientCard card, bool activate)
    {
        var main = Idle();
        main.SpellSetableCards.Add(card);
        if (activate)
            Activate(main, card, Desc(Twinkling, 0));
        return ai.OnSelectIdleCmd(main).Action;
    }

    private static void MonsterInterruption()
    {
        // Kulshe paid its discard before the opposing Ash activation.
        var kulshe = bot.Hand.First(c => c.Id == Kulshe);
        Link(kulshe, 2);
        Move(kulshe, CardLocation.Grave);
        Link(Card(14558127, CardLocation.Hand, 1), 0);
        duel.NegatedChainIndexList.Add(1);
        Finish();
    }

    private static void TwinklingModes()
    {
        Open(Twinkling, Twinkling, Kulshe, Carol, Sharna);
        var first = bot.Hand[0];
        var second = bot.Hand[1];
        Check("Keep inactive Twinkling in hand", TwinklingOffer(first, false) == MainPhaseAction.MainAction.ToEndPhase);
        MonsterInterruption();
        var threat = Monster(84815190, 0, 1);
        var set = Monster(0, 1, 1);
        Check("Opponent monster effect unlocks Twinkling",
            TwinklingOffer(first, true) == MainPhaseAction.MainAction.Activate);
        // Option and target are selected before OnChaining on this activation.
        Move(first, CardLocation.SpellZone);
        Check("Choose the protected bottom-deck effect against Baronne",
            ai.OnSelectOption(new[] { Desc(Twinkling, 1), Desc(Twinkling, 2) }) == 1);
        Check("Return the public threat over an unknown set",
            Pick(HintMsg.ToDeck, set, threat) == threat);
        Link(first, 0, true);
        enemy.MonsterZone[0] = null;
        ai.OnDraw(0);
        Move(first, CardLocation.Grave);
        Finish();
        Check("The other mode remains available on copy two",
            TwinklingOffer(second, true) == MainPhaseAction.MainAction.Activate);
        Move(second, CardLocation.SpellZone);
        Check("A single draw option uses menu index zero",
            ai.OnSelectOption(new[] { Desc(Twinkling, 1) }) == 0);
        Link(second, 0, true);
        Finish();

        Open(Twinkling, Kulshe, Carol, Sharna, Cielo);
        first = bot.Hand[0];
        ai.OnDraw(0);
        MonsterInterruption();
        Check("Draws do not break Twinkling's duel condition",
            TwinklingOffer(first, true) == MainPhaseAction.MainAction.Activate);
        Move(first, CardLocation.SpellZone);
        Link(first, 0, true);
        Finish();

        Open(Twinkling, Kulshe, Carol, Sharna, Cielo);
        first = bot.Hand[0];
        var added = Card(Lapi, CardLocation.Hand);
        bot.Hand.Add(added);
        bot.Deck.RemoveAt(bot.Deck.Count - 1);
        ai.OnMove(added, 0, (int)CardLocation.Deck, 0, (int)CardLocation.Hand);
        NextTurn();
        NextTurn();
        MonsterInterruption();
        Check("A prior non-draw addition closes the duel-long window",
            TwinklingOffer(first, true) == MainPhaseAction.MainAction.ToEndPhase);
    }

    private static void ShowdownChecks()
    {
        Start();
        Check("Showdown list uses the existing RaiseMoon executor and an expanded CDB",
            Executor.Deck == "AI_RaiseMoon" && deck.Cards.Count == 40 && deck.ExtraCards.Count == 15 &&
            bot.HasInDeck(Twinkling) && Extra(Showdown).HasType(CardType.Xyz));
        ProtectedReturns();
        TargetingWindows();
        ShowdownModes();
        TwinklingModes();
        KeepLightsForShowdown();
        TwoSpellNegates();
        SpellAnswerControls();
        ShowdownPrevention();
    }

    private static void ConsecutiveWipes()
    {
        Start();
        var zeus = Monster(Zeus, 0);
        zeus.RawOverlays.AddRange(new[] { Bets, Jackpot, Carol, Kulshe, Lapi, Sharna });
        Monster(BlueEyes, 0, 1);
        Monster(Magician, 1, 1);
        NextTurn();
        Check("Zeus can break the opposing board", Offer(zeus, 1));
        Link(zeus, 1);
        zeus.RawOverlays.RemoveRange(0, 2);
        Check("Zeus saves four materials after an unanswered wipe", !Offer(zeus, 1));
        Link(Card(10045474, CardLocation.SpellZone, 1), 0);
        Check("Zeus considers a second wipe in response to disruption", Offer(zeus, 1));
        Finish();
        Check("A later field can justify a new wipe", Offer(zeus, 1));
    }

    private static void SecondCity()
    {
        foreach (string state in new[] { "ready", "spent", "no caster", "opponent caster", "droll", "low deck", "one slot" })
        {
            Open(City, City, 14558127, 59438930, 97268402);
            ClientCard first = bot.Hand[0], second = bot.Hand[1];
            Move(first, CardLocation.SpellZone);
            if (state != "ready")
            {
                Link(first, 0);
                Finish();
            }
            if (state == "opponent caster")
                Monster(Bets, 5, 1);
            else if (state != "no caster")
                Monster(Bets, 5);
            if (state == "droll")
            {
                Link(Card(Droll, CardLocation.Hand, 1), 0);
                Finish();
            }
            if (state == "low deck")
                while (bot.Deck.Count > 4)
                    bot.Deck.RemoveAt(bot.Deck.Count - 1);
            if (state == "one slot")
                for (int i = 1; i < 4; ++i)
                    bot.SpellZone[i] = Card(Lights, CardLocation.SpellZone);
            var main = Idle();
            Activate(main, second, 0);
            if (state == "ready")
                Activate(main, first, Desc(City, 0));
            if (state != "spent")
            {
                var choice = ai.OnSelectIdleCmd(main);
                Check("Second City held with " + state, choice.Action != MainPhaseAction.MainAction.Activate ||
                    (state == "ready" && choice.Index == 1));
                continue;
            }

            Planned("Use a fresh City for the one-sided draw", MainPhaseAction.MainAction.Activate, 0);
            object projection = Prediction();
            Check("Continuous Spell keeps a zone occupied",
                (int)projection.GetType().GetField("FreeSpells").GetValue(projection) == 3);
            bot.Hand.Remove(second);
            second.Sequence = 1;
            second.Location = CardLocation.SpellZone;
            bot.SpellZone[1] = second;
            ai.OnMove(second, 0, (int)CardLocation.Hand, 0, (int)CardLocation.SpellZone);
            Link(second, -1);
            Finish();
            main = Idle();
            Activate(main, second, Desc(City, 0));
            Planned("The unused City can draw after the first copy", MainPhaseAction.MainAction.Activate, 0);
            Check("Fresh City chooses the draw without a return",
                ai.OnSelectOption(new[] { Desc(City, 1), Desc(City, 2) }) == 1);
            Link(second, 0);
            Finish();
            Check("Both individual City draws are spent", !Offer(first) && !Offer(second));
            NextTurn();
            NextTurn();
            Check("City draws refresh next turn", Offer(first) && Offer(second));
        }
    }

    private static void StockBattleFinish()
    {
        const int taia = 56495147, waboku = 12607053;
        foreach (string scenario in new[] { "finish", "short", "prevented", "negated", "single",
            "hidden", "defense", "not offered", "Hamon" })
        {
            Start();
            NextTurn();
            NextTurn();
            duel.Phase = DuelPhase.BattleStep;
            enemy.LifePoints = scenario == "short" ? 1201 : 1200;
            var battle = new BattlePhase { CanMainPhaseTwo = true, CanEndPhase = true };
            bool two = scenario == "finish" || scenario == "short" || scenario == "prevented" || scenario == "negated";
            if (two)
                battle.AttackableCards.Add(Monster(Bets, 5));
            var zeus = Monster(Zeus, 0);
            zeus.ActionIndex[1] = battle.AttackableCards.Count;
            battle.AttackableCards.Add(zeus);
            var hard = Monster(two ? BlueEyes : Magician, 0, 1);
            var soft = Monster(scenario == "hidden" ? 0 : taia, 1, 1);
            if (scenario == "defense")
                soft.Position = (int)CardPosition.FaceUpDefence;
            if (scenario == "Hamon")
                Monster(32491822, 2, 1).Position = (int)CardPosition.FaceUpDefence;
            if (scenario == "prevented" || scenario == "negated")
            {
                Link(Card(waboku, CardLocation.SpellZone, 1), 0);
                Finish(scenario == "negated");
            }
            var action = ai.OnSelectBattleCmd(battle);
            if (scenario == "Hamon")
            {
                Check("Respect the attack restriction from Hamon", action.Action == BattlePhaseAction.BattleAction.ToMainPhaseTwo);
                continue;
            }
            int expected = scenario == "finish" || scenario == "negated" ? 1 : 0;
            Check("Use the offered attacker for " + scenario,
                action.Action == BattlePhaseAction.BattleAction.Attack && action.Index == expected);
            var legal = scenario == "not offered" ? new[] { hard } : new[] { hard, soft };
            Check("Choose a legal target for " + scenario, Pick(HintMsg.AttackTarget, legal) ==
                (scenario == "hidden" || scenario == "defense" || scenario == "not offered" ? hard : soft));
        }

        Start();
        NextTurn();
        NextTurn();
        duel.Phase = DuelPhase.BattleStep;
        enemy.LifePoints = 1200;
        var attacker = Monster(Zeus, 0);
        var stronger = Monster(Magician, 0, 1);
        var weaker = Monster(taia, 1, 1);
        ai.Attack(attacker, stronger);
        Check("Recheck lethal at the target prompt", Pick(HintMsg.AttackTarget, stronger, weaker) == weaker);
        ai.Attack(attacker, Monster(14558127, 2, 1));
        Check("Replan a missing target from the legal menu", Pick(HintMsg.AttackTarget, stronger, weaker) == weaker);
    }

    private static void SaveBrightLights()
    {
        foreach (string scenario in new[] { "wipe", "response", "attachment", "occupied", "negated",
            "pending", "no Bets", "intervening link" })
        {
            Start();
            var zeus = Monster(Zeus, 0);
            zeus.RawOverlays.AddRange(new[] { Armor, Photon });
            Monster(BlueEyes, 0, 1);
            Monster(Magician, 1, 1);
            var trap = bot.SpellZone[0] = Card(Lights, CardLocation.SpellZone);
            trap.Position = (int)CardPosition.FaceDownDefence;
            if (scenario == "occupied")
                Monster(Iris, 5);
            if (scenario == "no Bets")
            {
                foreach (var card in bot.ExtraDeck.Where(c => c.Id == Bets).ToList())
                    bot.ExtraDeck.Remove(card);
            }
            NextTurn();
            if (scenario == "response")
                Link(Card(Reborn, CardLocation.SpellZone, 1), 0);
            if (scenario == "pending")
                Link(Card(Lights, CardLocation.SpellZone), 0);
            if (scenario == "attachment")
                Link(zeus, 2);
            else
            {
                if (scenario == "wipe" || scenario == "response")
                    Check("Zeus is payable for " + scenario, Offer(zeus, 1));
                Link(zeus, 1);
                zeus.RawOverlays.RemoveRange(0, 2);
            }
            if (scenario == "negated")
                duel.NegatedChainIndexList.Add(duel.CurrentChain.Count);
            if (scenario == "intervening link")
                Link(Card(Reborn, CardLocation.SpellZone), 0);
            bool save = scenario == "wipe" || scenario == "response";
            int index = ai.OnSelectChain(new[] { trap }, new[] { Desc(Lights, 0) }, new[] { false });
            Check("Bright Lights response to " + scenario, index == (save ? 0 : -1));
            if (!save)
                continue;
            trap.Position = (int)CardPosition.FaceUpAttack;
            Link(trap, 0, true);
            Check("Select the offered protected Xyz", Pick(HintMsg.SpSummon, Extra(Jackpot), Extra(Bets)) == Extra(Bets));
            Check("Reserve an available Extra Monster Zone", Executor.OnSelectPlace(Bets, 0, CardLocation.MonsterZone, 126) == 32);
        }
    }

    private static void Configure(ClientCard c, Query query, int value)
    {
        using (var buffer = new MemoryStream())
        using (var packet = new BinaryWriter(buffer))
        using (var reader = new BinaryReader(buffer))
        {
            packet.Write((int)query);
            packet.Write(value);
            buffer.Position = 0;
            c.Update(reader, duel);
        }
    }

    private static void Ophion(string variant)
    {
        Start();
        NextTurn();
        NextTurn();
        var carol = Monster(Carol, 0);
        Configure(carol, Query.Attack, 700);
        var trap = Card(Lights, CardLocation.SpellZone);
        trap.Position = (int)CardPosition.FaceDown;
        trap.Sequence = 2;
        bot.SpellZone[2] = trap;
        var enemyCard = Monster(variant == "another" ? 84013237 : 91279700, 2, 1);
        if (variant != "empty")
            enemyCard.RawOverlays.Add(77542832);
        if (variant == "disabled")
            Configure(enemyCard, Query.Status, 1);
        if (variant == "weak")
            Configure(enemyCard, Query.Attack, 2100);
        if (variant == "defense")
            enemyCard.Position = (int)CardPosition.FaceUpDefence;
        if (variant == "two")
            Monster(Lapi, 1);
        if (variant == "other attacker")
            Monster(77542832, 1, 1);
        if (variant == "stronger")
            Monster(BlueEyes, 1, 1);
        if (variant == "no Iris")
            bot.ExtraDeck.Remove(Extra(Iris));
        if (variant == "no Photon")
            bot.ExtraDeck.Remove(Extra(Photon));
        NextTurn();
        duel.Phase = DuelPhase.Draw;
        if (variant == "standby")
            duel.Phase = DuelPhase.Standby;
        if (variant == "main")
            duel.Phase = DuelPhase.Main1;
        if (variant == "battle")
            duel.Phase = DuelPhase.BattleStart;
        if (variant == "late")
            duel.Phase = DuelPhase.Main2;
        if (variant == "effect")
            Monster(79785958, 1, 1);
        if (variant == "unknown")
            Monster(0, 1, 1).Position = (int)CardPosition.FaceDownDefence;
        if (variant == "three bodies")
        {
            Monster(77542832, 1, 1);
            Monster(77542832, 0, 1);
        }
        if (variant == "rank")
            typeof(WindBot.Game.AI.Decks.RaiseMoonExecutor).GetField("_rankSevenUntil",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                .SetValue(Executor, duel.Turn + 1);
        if (variant == "search")
            Link(Card(RunickTip, CardLocation.SpellZone, 1), 0);
        int ix = ai.OnSelectChain(new[] { trap }, new[] { Desc(Lights, 0) }, new[] { false });
        bool wait = variant == "live" || variant == "reversed" || variant == "unoffered" ||
            variant == "standby" || variant == "main" || variant.StartsWith("deploy") ||
            variant.StartsWith("hold");
        Check("Bright Lights timing for " + variant, ix == (wait ? -1 : 0));
        if (ix < 0)
        {
            if (variant.StartsWith("deploy"))
            {
                duel.Phase = DuelPhase.Main1;
                Monster(variant == "deploy normal" ? 77542832 : 79785958, 1, 1);
            }
            else if (variant == "hold search")
            {
                duel.Phase = DuelPhase.Main1;
                Link(Card(RunickTip, CardLocation.SpellZone, 1), 0);
            }
            else if (variant == "hold wipe")
                Link(Card(18144506, CardLocation.SpellZone, 1), 0);
            else
                duel.Phase = DuelPhase.BattleStart;
            ix = ai.OnSelectChain(new[] { trap }, new[] { Desc(Lights, 0) }, new[] { false });
        }
        if (ix != 0)
            throw new InvalidOperationException("No Lights in " + variant);
        trap.Position = (int)CardPosition.FaceUp;
        Link(trap, 0, true);
        var cards = bot.ExtraDeck.Where(c => c.Id == Bets || (c.Id == Jackpot && variant != "unoffered")).ToArray();
        if (variant == "reversed")
            Array.Reverse(cards);
        var chosen = Pick(HintMsg.SpSummon, cards);
        var pos = ai.OnSelectPosition(chosen.Id, new[] { CardPosition.FaceUpAttack, CardPosition.FaceUpDefence });
        int place = Executor.OnSelectPlace(chosen.Id, 0, CardLocation.MonsterZone, 126);
        bool shield = variant == "live" || variant == "reversed" || variant == "other attacker" ||
            variant == "main" || variant == "standby" || variant == "battle" || variant == "deploy normal";
        Check("Bright Lights offered Xyz for " + variant, cards.Contains(chosen) &&
            chosen.Id == (shield ? Jackpot : Bets) && pos == CardPosition.FaceUpDefence);
        Check("Place the chosen Xyz for " + variant, place == (shield ? 2 : 32));
        if (variant == "live")
        {
            Finish();
            var boss = Monster(chosen.Id, place == 32 ? 5 : 1);
            boss.Position = (int)pos;
            boss.RawOverlays.Add(Lights);
            bot.ExtraDeck.Remove(chosen);
            bot.SpellZone[2] = null;
            NextTurn();
            Check("Preserved JACKPOT can become Irisfil", Summon(Iris));
        }
    }

    private static void CheckOphion()
    {
        foreach (string k in new[] { "live", "reversed", "other attacker", "another", "empty",
            "disabled", "defense", "weak", "stronger", "two", "no Iris", "no Photon",
            "search", "rank", "unoffered", "standby", "main", "battle", "late", "effect", "unknown",
            "three bodies", "deploy normal", "deploy effect", "hold search", "hold wipe" })
            Ophion(k);
    }

    private static void PendingWipe()
    {
        foreach (string scenario in new[] { "open", "response", "interrupted", "their Lights", "negated", "attachment" })
        {
            Start();
            var zeus = Monster(Zeus, 0);
            zeus.RawOverlays.AddRange(new[] { Jackpot, Iris, Armor, Photon });
            Monster(BlueEyes, 0, 1);
            Monster(Magician, 1, 1);
            var trap = bot.SpellZone[0] = Card(Lights, CardLocation.SpellZone);
            trap.Position = (int)CardPosition.FaceDownDefence;
            NextTurn();
            if (scenario == "response")
                Link(Card(Reborn, CardLocation.SpellZone, 1), 0);
            if (scenario == "attachment")
                Link(zeus, 2);
            else
            {
                Check("First wipe offered for " + scenario, Offer(zeus, 1));
                Link(zeus, 1);
                zeus.RawOverlays.RemoveRange(0, 2);
            }
            int wipe = duel.CurrentChainInfo.Count;
            if (scenario == "open" || scenario == "response" || scenario == "interrupted")
                Check("Save Lights instead of wiping twice for " + scenario,
                    ai.OnSelectChain(new[] { trap, zeus }, new[] { Desc(Lights, 0), Desc(Zeus, 1) },
                        new[] { false, false }) == 0);
            if (scenario == "their Lights")
                Link(Card(Lights, CardLocation.SpellZone, 1), 0);
            else
            {
                trap.Position = (int)CardPosition.FaceUpAttack;
                Link(trap, 0);
            }
            if (scenario == "interrupted")
                Link(Card(10045474, CardLocation.SpellZone, 1), 0);
            if (scenario == "negated")
                duel.NegatedChainIndexList.Add(wipe);
            int next = ai.OnSelectChain(new[] { zeus }, new[] { Desc(Zeus, 1) }, new[] { false });
            bool saveMaterials = scenario == "open" || scenario == "response";
            Check("Second wipe after Lights for " + scenario, next == (saveMaterials ? -1 : 0));
            if (!saveMaterials)
                continue;
            duel.SolvingChainIndex = duel.CurrentChainInfo.Count;
            Check("Protected Xyz with the pending wipe for " + scenario,
                Pick(HintMsg.SpSummon, Extra(Jackpot), Extra(Bets)) == Extra(Bets));
            Finish();
            Check("Keep another wipe for the next board for " + scenario, Offer(zeus, 1));
        }
    }

    private static void OphionSearch()
    {
        foreach (int materials in new[] { 1, 2 })
        {
            Start();
            NextTurn();
            NextTurn();
            var trap = bot.SpellZone[2] = Card(Lights, CardLocation.SpellZone);
            trap.Sequence = 2;
            trap.Position = (int)CardPosition.FaceDownDefence;
            var ophion = Monster(91279700, 2, 1);
            for (int i = 0; i < materials; i++)
                ophion.RawOverlays.Add(77542832);
            Monster(Carol, 0);
            NextTurn();
            duel.Phase = DuelPhase.Draw;
            Check("Hold Lights before the Ophion search " + materials,
                ai.OnSelectChain(new[] { trap }, new[] { Desc(Lights, 0) }, new[] { false }) == -1);
            duel.Phase = DuelPhase.Main1;
            ophion.RawOverlays.RemoveAt(0);
            Link(ophion, 0);
            Check("Chain Lights after the Ophion search cost " + materials,
                ai.OnSelectChain(new[] { trap }, new[] { Desc(Lights, 0) }, new[] { false }) == 0);
            trap.Position = (int)CardPosition.FaceUpAttack;
            Link(trap, 0, true);
            Check("Bets covers the lower search link " + materials,
                Pick(HintMsg.SpSummon, Extra(Jackpot), Extra(Bets)) == Extra(Bets));
            Check("Bets goes to the open extra zone " + materials,
                Executor.OnSelectPlace(Bets, 0, CardLocation.MonsterZone, 126) == 32);
        }
    }

    private static void Main(string[] args)
    {
        Config.Load(new string[0]);
        NamedCardsManager.Init(args[0]);
        DecksManager.Init();
        deck = Deck.Load(args[1]);
        if (deck.ExtraCards.Any(c => c.Id == Showdown))
        {
            ShowdownChecks();
            SecondCity();
            ConsecutiveWipes();
            Console.WriteLine("PASS {0} RaiseMoon Showdown checks", passed);
            return;
        }
        Start();
        Check("RaiseMoon registered with 40 and 15", Executor.Deck == "AI_RaiseMoon" &&
            deck.Cards.Count == 40 && deck.ExtraCards.Count == 15 && bot.HasInDeck(Beast));
        DrawWindows();
        SecondCity();
        ConsecutiveWipes();
        Stacking();
        StarsFallback();
        PositionsAndCosts();
        DrawModesAndBosses();
        AttachBanishments();
        DrawRestrictions();
        OpponentXyz();
        LapiSearchWindow();
        LapiReturnWindow();
        LapiAfterTwoFusions();
        DeniedDrawConversion();
        CieloRecovery();
        CostAndTarget();
        PhotonLine();
        ZeusRecovery();
        FallenLine();
        FallenSetTiming();
        FallenOath();
        FallenAgainstBeasts();
        MudragonAndFallen();
        FallenSpellLocks();
        FragranceSetTiming();
        VillageLapi();
        VillagePlanner();
        VillageDelayedMaterials();
        FallenMonsterLocks();
        VeilerForJackpot();
        VeilerMindDrain();
        OgreOrFallen();
        GraveRecovery();
        MatchDecisions();
        PlannerDecisions();
        DisPaterResponses();
        JackpotNegates();
        SpentBeasts();
        DrawBeforeJackpot();
        ReserveJackpotReturn();
        CompetingSwordDraws();
        PlannerIsolation();
        DelayedChoices();
        BeastBattleForecast();
        ProtectedReturns();
        TargetingWindows();
        UnaffectedReturns();
        RestrictedReturns();
        BetsTargetProtection();
        ProtectedSetCards();
        StockBattleFinish();
        SaveBrightLights();
        CheckOphion();
        PendingWipe();
        OphionSearch();
        Console.WriteLine("PASS {0} RaiseMoon checks", passed);
    }
}
