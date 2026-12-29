// Run with check_executor_scenarios.py --deck SacredBeastFiendsmith.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using WindBot;
using WindBot.Game;
using WindBot.Game.AI;
using WindBot.Game.AI.Decks;
using YGOSharp.OCGWrapper;
using YGOSharp.OCGWrapper.Enums;
using C = WindBot.Game.AI.Decks.SacredBeastFiendsmithExecutor.CardId;

internal static class SacredBeastFiendsmithChecks
{
    private static void Check(bool success, string message)
    {
        if (!success) throw new Exception(message);
        Console.WriteLine("OK " + message);
    }

    private static ClientCard Card(int id, CardLocation location, int controller)
    {
        return new ClientCard(id, location, 0, (int)CardPosition.FaceUpAttack) { Controller = controller };
    }

    private sealed class Fixture
    {
        internal readonly Duel Duel;
        internal readonly GameAI AI;
        internal ClientField Bot { get { return Duel.Fields[0]; } }
        internal ClientField Enemy { get { return Duel.Fields[1]; } }

        internal Fixture()
        {
            var deck = Deck.Load("AI_SacredBeastFiendsmith");
            if (deck == null || deck.Cards.Count != 40 || deck.ExtraCards.Count != 15)
                throw new Exception("Run with the supplied SacredBeastFiendsmith YDK");
            Duel = new Duel { Turn = 1, Player = 0, Phase = DuelPhase.Main1, IsNewRule = true, IsNewRule2020 = true };
            Bot.Init(deck.Cards.Count, 0, 0);
            Enemy.Init(40, 0, 1);
            Bot.LifePoints = Enemy.LifePoints = 8000;
            Bot.SetInitialDeck(deck.Cards);
            foreach (var card in deck.ExtraCards) Bot.ExtraDeck.Add(Card(card.Id, CardLocation.Extra, 0));
            AI = new GameAI(new GameClient(new WindBotInfo
            {
                Chat = false,
                Deck = "SacredBeastFiendsmith",
                Dialog = "default"
            }), Duel);
            AI.Executor = new SacredBeastFiendsmithExecutor(AI, Duel);
            AI.Executor.Deck = "AI_SacredBeastFiendsmith";
            AI.OnNewTurn();
            AI.OnNewPhase();
        }

        internal ClientCard Add(int id, CardLocation zone, int slot = 0)
        {
            var extra = Bot.ExtraDeck.FirstOrDefault(c => c.IsCode(id));
            var card = extra ?? Card(id, zone, 0);
            if (extra != null)
                Bot.ExtraDeck.Remove(extra);
            else
            {
                if (!Bot.HasInDeck(id)) throw new Exception("Missing fixture card " + id);
                typeof(ClientField).GetMethod("TrackRemoveFromDeck", System.Reflection.BindingFlags.Instance |
                    System.Reflection.BindingFlags.NonPublic).Invoke(Bot, new object[] { id });
                Bot.Deck.RemoveAt(Bot.Deck.Count - 1);
            }
            card.Location = zone;
            card.Sequence = slot;
            card.Position = (int)(zone == CardLocation.Hand ? CardPosition.FaceDownDefence : CardPosition.FaceUpAttack);
            if (zone == CardLocation.Hand) Bot.Hand.Add(card);
            if (zone == CardLocation.Grave) Bot.Graveyard.Add(card);
            if (zone == CardLocation.MonsterZone) Bot.MonsterZone[slot] = card;
            if (zone == CardLocation.SpellZone) Bot.SpellZone[slot] = card;
            ReadStats(card);
            return card;
        }

        internal ClientCard Hand(int id) { return Add(id, CardLocation.Hand); }

        internal ClientCard Extra(int id) { return Bot.ExtraDeck.First(c => c.IsCode(id)); }

        internal void Move(ClientCard card, CardLocation destination, int slot = 0)
        {
            var previous = card.Location;
            int player = card.Controller;
            card.LastLocation = previous;
            Duel.RemoveCard(previous, card, player, card.Sequence);
            Duel.AddCard(destination, card, player, slot, (int)CardPosition.FaceUpAttack, card.RawId);
            AI.OnMove(card, player, (int)previous, player, (int)destination);
        }

        internal void Summoned(params ClientCard[] cards)
        {
            Duel.LastSummonPlayer = 0;
            Duel.LastSummonedCards.Clear();
            foreach (var card in cards)
            {
                card.IsSpecialSummoned = true;
                Duel.LastSummonedCards.Add(card);
            }
            AI.OnSpSummoned();
        }

        internal static void Offer(MainPhase menu, ClientCard card, int desc)
        {
            menu.ActivableIndexes.Add(menu.ActivableCards.Count);
            menu.ActivableCards.Add(card);
            menu.ActivableDescs.Add(desc);
        }

        internal ClientCard Select(MainPhase menu, params int[] summons)
        {
            foreach (int id in summons)
            {
                var card = Extra(id);
                card.ActionIndex[(int)MainPhaseAction.MainAction.SpSummon] = menu.SpecialSummonableCards.Count;
                menu.SpecialSummonableCards.Add(card);
            }
            menu.CanEndPhase = true;
            Duel.MainPhase = menu;
            var action = AI.OnSelectIdleCmd(menu);
            if (action.Action == MainPhaseAction.MainAction.Activate)
                return menu.ActivableCards[action.Index];
            if (action.Action == MainPhaseAction.MainAction.SpSummon)
                return menu.SpecialSummonableCards[action.Index];
            return null;
        }

        internal void Link(ClientCard card, int desc, bool solving)
        {
            AI.OnChaining(card, card.Controller);
            Duel.CurrentChain.Add(card);
            Duel.CurrentChainInfo.Add(new ChainInfo(card, card.Controller, desc));
            Duel.LastChainPlayer = card.Controller;
            Duel.LastChainLocation = card.Location;
            Duel.SolvingChainIndex = solving ? Duel.CurrentChain.Count : 0;
        }

        internal void End(bool negated, int? resolving = null)
        {
            int index = resolving ?? Duel.CurrentChain.Count;
            Duel.SolvingChainIndex = index;
            if (negated) Duel.NegatedChainIndexList.Add(index);
            AI.OnChainSolved(index);
            AI.OnChainEnd();
            Duel.CurrentChain.Clear();
            Duel.CurrentChainInfo.Clear();
            Duel.ChainTargets.Clear();
            Duel.LastChainTargets.Clear();
            Duel.ChainTargetOnly.Clear();
            Duel.NegatedChainIndexList.Clear();
            Duel.SolvingChainIndex = 0;
            Duel.LastChainPlayer = -1;
        }
    }

    private static void RankTenLines()
    {
        foreach (int life in new[] { 2000, 2001 })
        {
            var f = new Fixture();
            f.Enemy.LifePoints = life;
            var a = f.Add(C.Hamon, CardLocation.MonsterZone, 0);
            var b = f.Add(C.Raviel, CardLocation.MonsterZone, 1);
            var selected = f.Select(new MainPhase(), C.Varudras, C.Gustav);
            Check(selected != null && selected.IsCode(life == 2000 ? C.Gustav : C.Varudras),
                "Compare lethal burn and Varudras at " + life + " LP");
            var pair = f.AI.OnSelectCard(new[] { b, a }, 2, 2, HintMsg.XyzMaterial, false);
            Check(pair.Count == 2 && pair.Contains(a) && pair.Contains(b),
                "Return exactly the two offered rank materials at " + life + " LP");
        }
    }

    private static void LinkPlacement()
    {
        foreach (bool blocked in new[] { false, true })
        {
            var f = new Fixture();
            var a = f.Add(C.Martyr, CardLocation.MonsterZone, 0);
            var keep = f.Add(C.Martyr, CardLocation.MonsterZone, 1);
            var b = f.Add(C.Martyr, CardLocation.MonsterZone, 2);
            f.Add(C.Summoner, CardLocation.MonsterZone, 4);
            if (blocked)
                f.Enemy.MonsterZone[6] = Card(C.MoonOfTheClosedHeaven, CardLocation.MonsterZone, 1);
            var chosen = f.Select(new MainPhase(), C.MoonOfTheClosedHeaven, C.Reprodocus);
            Check(chosen != null && chosen.IsCode(blocked ? C.MoonOfTheClosedHeaven : C.Reprodocus),
                blocked ? "Use Moon when the useful linked zone is blocked" : "Choose Reprodocus over Moon");
            var pair = f.AI.OnSelectCard(new[] { keep, b, a }, 2, 2, HintMsg.LinkMaterial, false);
            Check(pair.Count == 2 && pair.Distinct().Count() == 2 &&
                (blocked || !pair.Contains(keep)), "Conserve the linked Martyr when available");
            if (blocked) continue;
            Check(f.AI.Executor.OnSelectPlace(C.Reprodocus, 0, CardLocation.MonsterZone,
                Zones.z5 | Zones.z6) == Zones.z5, "Select the legal zone over the retained Martyr");
        }
    }

    private static void ReleasedBeforeLinks()
    {
        // Public idle offers immediately after Martyr summoned its other two copies.
        var f = new Fixture();
        f.Add(C.Released, CardLocation.Grave);
        f.Add(C.AshBlossomJoyousSpring, CardLocation.Grave);
        f.Add(C.InfiniteImpermanence, CardLocation.Grave);
        f.Add(C.EffectVeiler, CardLocation.Grave);
        f.Add(C.Summoner, CardLocation.Grave);
        var uria = f.Hand(C.Uria);
        f.Hand(C.CalledByTheGrave);
        f.Add(C.Martyr, CardLocation.MonsterZone, 0);
        f.Add(C.Martyr, CardLocation.MonsterZone, 1);
        f.Add(C.Raviel, CardLocation.MonsterZone, 2);
        f.Add(C.Martyr, CardLocation.MonsterZone, 3);
        var clap = f.Add(C.Thunderclap, CardLocation.SpellZone, 2);
        var menu = new MainPhase();
        Fixture.Offer(menu, uria, C.Uria * 16);
        Fixture.Offer(menu, clap, C.Thunderclap * 16);
        var selected = f.Select(menu, C.Quartet, C.Reprodocus, C.MoonOfTheClosedHeaven);
        Check(selected == clap, "Resolve Thunderclap before spending Martyrs on Link materials");
    }

    private static void RecoverSummoner()
    {
        // Summoner revived Hamon by banishing itself. Varudras has consumed both Level 10s.
        var f = new Fixture();
        var banished = f.Add(C.Summoner, CardLocation.Removed);
        f.Bot.Banished.Add(banished);
        f.Add(C.Varudras, CardLocation.MonsterZone, 2);
        f.Add(C.Martyr, CardLocation.MonsterZone, 0);
        f.Add(C.Martyr, CardLocation.MonsterZone, 1);
        f.Add(C.Martyr, CardLocation.MonsterZone, 3);
        f.Hand(C.Uria);
        f.Hand(C.Assault);
        var field = f.Add(C.Paradise, CardLocation.SpellZone, 5);
        var claps = Enumerable.Range(0, 3).Select(i => f.Add(C.Thunderclap, CardLocation.SpellZone, i)).ToArray();
        var menu = new MainPhase();
        Fixture.Offer(menu, field, C.Paradise * 16);
        Check(f.Select(menu, C.Reprodocus, C.MoonOfTheClosedHeaven) == field,
            "Convert Thunderclaps while the banished Summoner still has a free zone");
        f.Link(field, C.Paradise * 16, true);
        var sends = f.AI.OnSelectCard(claps, 3, 3, HintMsg.ToGrave, false);
        Check(sends.Distinct().Count() == 3 && sends.All(claps.Contains),
            "Preserve Paradise when selecting the three conversion sends");
        foreach (var clap in claps)
        {
            f.Bot.SpellZone[clap.Sequence] = null;
            clap.Location = CardLocation.Grave;
            f.Bot.Graveyard.Add(clap);
            f.AI.OnMove(clap, 0, (int)CardLocation.SpellZone, 0, (int)CardLocation.Grave);
        }
        var choices = new[] { Card(C.Raviel, CardLocation.Deck, 0),
            Card(C.Summoner, CardLocation.Deck, 0), banished };
        Check(f.AI.OnSelectCard(choices, 1, 1, HintMsg.SpSummon, false).Single() == banished,
            "Recover the banished Summoner before taking a fresh copy from the deck");
    }

    private static void ProtectMartyr()
    {
        foreach (bool assault in new[] { false, true })
        {
            var f = new Fixture();
            f.Add(C.Released, CardLocation.Grave);
            var paid = f.Add(C.Summoner, CardLocation.Removed);
            f.Bot.Banished.Add(paid);
            var raviel = f.Add(C.Raviel, CardLocation.MonsterZone, 2);
            var hamon = f.Add(C.Hamon, CardLocation.MonsterZone, 0);
            hamon.Position = (int)CardPosition.FaceUpDefence;
            var martyr = f.Hand(C.Martyr);
            var uria = f.Hand(C.Uria);
            f.Hand(assault ? C.Assault : C.CalledByTheGrave);
            var menu = new MainPhase();
            menu.SummonableCards.Add(martyr);
            Fixture.Offer(menu, uria, C.Uria * 16);
            var selected = f.Select(menu, C.Reprodocus, C.MoonOfTheClosedHeaven, C.Gustav, C.Colossus, C.Varudras);
            Check(selected != null && selected.IsCode(C.Varudras),
                "Protect the Martyr normal summon with Varudras when Assault is " + (assault ? "held" : "absent"));
            var pair = f.AI.OnSelectCard(new[] { raviel, hamon }, 2, 2, HintMsg.XyzMaterial, false);
            Check(pair.Count == 2 && pair.Contains(raviel) && pair.Contains(hamon),
                "Overlay the two offered Level 10s without spending the normal summon");
        }
    }

    private static void PreserveLinkColumns()
    {
        foreach (var id in new[] { C.Hamon, C.Raviel, C.Varudras })
        {
            var f = new Fixture();
            const int offered = Zones.z1 | Zones.z3 | Zones.z4;
            int place = f.AI.Executor.OnSelectPlace(id, 0, CardLocation.MonsterZone, offered);
            Check(place == Zones.z4, "Reserve both Reprodocus columns when placing " + id);
        }
    }

    private static void InterruptedStarters()
    {
        var f = new Fixture();
        var released = f.Hand(C.Released);
        var summoner = f.Add(C.Summoner, CardLocation.Grave);
        var uria = f.Add(C.Uria, CardLocation.Grave);
        var start = new MainPhase();
        Fixture.Offer(start, released, C.Released * 16);
        Check(f.Select(start) == released, "Start with the three-card search while it is offered");
        f.Bot.Hand.Remove(released);
        released.Location = CardLocation.SpellZone;
        f.Bot.SpellZone[0] = released;
        f.Link(released, C.Released * 16, true);
        f.End(true);
        f.Bot.SpellZone[0] = null;
        released.Location = CardLocation.Grave;
        f.Bot.Graveyard.Add(released);
        f.AI.Executor.OnMove(released, 0, (int)CardLocation.SpellZone, 0, (int)CardLocation.Grave);
        var next = new MainPhase();
        Fixture.Offer(next, summoner, C.Summoner * 16 + 2);
        Check(f.Select(next) == summoner && f.Bot.Hand.Count == 0,
            "An interrupted Released leaves no fictitious searches or discards and replans to Summoner");
        f.Link(summoner, C.Summoner * 16 + 2, false);
        f.Bot.Graveyard.Remove(summoner);
        summoner.Location = CardLocation.Removed;
        f.Bot.Banished.Add(summoner);
        f.AI.Executor.OnMove(summoner, 0, (int)CardLocation.Grave, 0, (int)CardLocation.Removed);
        f.End(true);
        Check(f.Bot.Banished.Contains(summoner) && f.Bot.Graveyard.Contains(uria) &&
            f.Bot.GetMonsterCount() == 0 && !f.AI.HaveSelectedCards(), "A negated revival preserves the paid banish");
        var replacement = f.Hand(C.Hamon);
        var recovery = new MainPhase();
        Fixture.Offer(recovery, replacement, C.Hamon * 16);
        var other = f.Hand(C.Raviel);
        Fixture.Offer(recovery, other, C.Raviel * 16);
        Check(f.Select(recovery) == other, "Replan after the lost Summoner without repeating Released");
    }

    private static void SearchLock()
    {
        var f = new Fixture();
        var released = f.Hand(C.Released);
        var summon = f.Hand(C.Summoner);
        var raviel = f.Hand(C.Raviel);
        var droll = Card(94145021, CardLocation.Hand, 1);
        f.Link(droll, 94145021 * 16, true);
        f.End(false);
        var menu = new MainPhase();
        Fixture.Offer(menu, summon, C.Summoner * 16);
        Check(f.Select(menu) == summon, "Summoner still extends after the opponent resolves Droll");
        Check(!f.AI.OnSelectEffectYn(released, C.Released * 16) &&
            !f.AI.OnSelectEffectYn(raviel, C.Raviel * 16), "Reject searches during the lock");
        f.Duel.Turn += 2;
        f.AI.OnNewTurn();
        f.AI.OnNewPhase();
        Check(f.AI.OnSelectEffectYn(released, C.Released * 16), "Retire the search lock on a new turn");
    }

    private static void ParadiseLines()
    {
        var basic = new Fixture();
        var paradise = basic.Add(C.Paradise, CardLocation.SpellZone, 5);
        var claps = Enumerable.Range(0, 3).Select(i => basic.Add(C.Thunderclap, CardLocation.SpellZone, i)).ToArray();
        basic.Add(C.Martyr, CardLocation.MonsterZone, 1);
        var menu = new MainPhase();
        Fixture.Offer(menu, paradise, C.Paradise * 16);
        Check(basic.Select(menu) == paradise, "Convert three face-up Thunderclaps");
        basic.Link(paradise, C.Paradise * 16, true);
        var sends = basic.AI.OnSelectCard(claps.Reverse().ToList(), 3, 3, HintMsg.ToGrave, false);
        Check(sends.Distinct().Count() == 3 && sends.All(claps.Contains),
            "Paradise sends exactly three offered spells on resolution");
        foreach (var c in claps) basic.Bot.SpellZone[c.Sequence] = null;
        var targets = new[] { Card(C.Raviel, CardLocation.Deck, 0), Card(C.Summoner, CardLocation.Deck, 0) };
        Check(basic.AI.OnSelectCard(targets, 1, 1, HintMsg.SpSummon, false).Single() == targets[1],
            "Keep the first Paradise summon for Summoner");

        foreach (bool assault in new[] { false, true })
        {
            var f = new Fixture();
            var field = f.Add(C.Paradise, CardLocation.SpellZone, 5);
            f.Add(C.Quartet, CardLocation.MonsterZone, 5);
            f.Add(C.FiendsmithsSequence, CardLocation.MonsterZone, 0);
            f.Add(C.FiendsmithEngraver, CardLocation.MonsterZone, 1);
            f.Add(C.FiendsmithsLacrima, CardLocation.MonsterZone, 2);
            f.Add(C.Summoner, CardLocation.MonsterZone, 3);
            f.Hand(C.Uria);
            if (assault) f.Hand(C.Assault);
            var options = new MainPhase();
            Fixture.Offer(options, field, C.Paradise * 16);
            var chosen = f.Select(options, C.Chorozo);
            Check(chosen != null && chosen.IsCode(assault ? C.Paradise : C.Chorozo),
                assault ? "Prefer the second Paradise conversion with Combined Assault" :
                    "Leave the Chorozo and Baronne line available without Combined Assault");
        }
    }

    private static void PreserveCrimson()
    {
        foreach (bool reversed in new[] { false, true })
        {
            var f = new Fixture();
            f.Add(C.LacrimaTheCrimsonTears, CardLocation.Grave);
            var held = f.Hand(C.LacrimaTheCrimsonTears);
            var imperm = f.Hand(C.InfiniteImpermanence);
            var raviel = f.Hand(C.Raviel);
            var summoner = f.Hand(C.Summoner);
            var martyr = f.Hand(C.Martyr);
            var uria = f.Hand(C.Uria);
            f.Link(raviel, C.Raviel * 16, true);
            var discard = new[] { held, martyr, summoner, raviel, uria, imperm };
            var offered = reversed ? discard.Reverse().ToList() : discard.ToList();
            Check(f.AI.OnSelectCard(offered, 1, 1, HintMsg.Discard, false).Single() == imperm,
                "Preserve Requiem's last reachable Crimson after the Raviel search");
        }
    }

    private static void PaidSummoner()
    {
        var f = new Fixture();
        var summoner = f.Add(C.Summoner, CardLocation.MonsterZone);
        var uria = f.Add(C.Uria, CardLocation.Grave);
        var expendable = f.Hand(C.Thunderclap);
        var trap = f.Hand(C.Assault);
        var start = new MainPhase();
        Fixture.Offer(start, summoner, C.Summoner * 16 + 1);
        Check(f.Select(start) == summoner, "Use a field Summoner when Uria can be revived");
        f.Link(summoner, C.Summoner * 16 + 1, false);
        var chosen = f.AI.OnSelectCard(new[] { trap, expendable }, 1, 1, HintMsg.Discard, false).Single();
        Check(chosen == expendable, "Do not discard Combined Assault for a summon");
        f.Bot.Hand.Remove(chosen);
        chosen.Location = CardLocation.Grave;
        f.Bot.Graveyard.Add(chosen);
        f.AI.Executor.OnMove(chosen, 0, (int)CardLocation.Hand, 0, (int)CardLocation.Grave);
        f.End(true);
        var remaining = f.Select(new MainPhase(), C.Colossus);
        Check(remaining == f.Extra(C.Colossus) && f.Bot.Hand.Single() == trap &&
            f.Bot.Graveyard.Contains(uria) && f.Bot.Graveyard.Contains(expendable),
            "After negation retain the paid discard and use the fresh Colossus offer");
    }

    private static void NegatedCardOrEffect()
    {
        var f = new Fixture();
        var field = Card(C.Paradise, CardLocation.SpellZone, 1);
        f.Enemy.SpellZone[5] = field;
        var boss = f.Add(C.Varudras, CardLocation.MonsterZone);
        boss.RawOverlays.Add(C.Uria);
        f.Link(field, C.Paradise * 16 + 1, false);
        f.Link(boss, C.Varudras * 16 + 1, true);
        Check(f.AI.Executor.OnSelectYesNo(C.Varudras * 16 + 3),
            "An established Paradise remains destructible after negating its draw effect");
        Check(f.AI.OnSelectCard(new[] { boss, field }, 1, 1, 0, false).Single() == field,
            "An unhinted destruction selects the established field spell rather than Varudras");
    }

    private static Fixture OpponentBattle(int attackers, int life)
    {
        var f = new Fixture();
        f.Duel.Turn = 2;
        f.Duel.Player = 1;
        f.Duel.Phase = DuelPhase.BattleStart;
        f.Bot.LifePoints = life;
        f.AI.OnNewTurn();
        f.AI.OnNewPhase();
        for (int i = 0; i < attackers; i++)
        {
            // Public boosted ATK. Neither Normal Monster has a live battle effect.
            var card = Card(i == 3 ? 46986414 : 89631139, CardLocation.MonsterZone, 1);
            card.Sequence = i;
            typeof(ClientCard).GetProperty("Type").SetValue(card, card.Data.Type, null);
            typeof(ClientCard).GetProperty("Attack").SetValue(card, 4500, null);
            typeof(ClientCard).GetProperty("Defense").SetValue(card, card.Data.Defense, null);
            f.Enemy.MonsterZone[i] = card;
        }
        return f;
    }

    private static void HamonEmergency()
    {
        foreach (int attackers in new[] { 1, 4 })
        {
            var f = OpponentBattle(attackers, 1000);
            var boss = f.Add(C.Varudras, CardLocation.MonsterZone, 0);
            boss.RawOverlays.Add(C.Uria);
            var hamon = f.Add(C.Hamon, CardLocation.MonsterZone, 2);
            var spell = Card(14087893, CardLocation.SpellZone, 1);
            f.Enemy.SpellZone[0] = spell;
            f.Link(spell, 0, false);
            f.Link(boss, C.Varudras * 16 + 1, true);
            Check(f.AI.Executor.OnSelectYesNo(C.Varudras * 16 + 3),
                "Use the remaining Varudras material against " + attackers + " live attackers");
            var enemies = f.Enemy.GetFaceupMonsters().ToList();
            var candidates = enemies.Concat(new[] { boss, hamon }).ToArray();
            var chosen = f.AI.OnSelectCard(candidates, 1, 1, 0, false).Single();
            Check(attackers == 4 ? chosen == hamon : enemies.Contains(chosen),
                attackers == 4 ? "Destroy Hamon to stop otherwise lethal battle damage" :
                    "Remove a single lethal attacker without sacrificing Hamon");
        }

        var limited = OpponentBattle(4, 1000);
        var xyz = limited.Add(C.Varudras, CardLocation.MonsterZone, 0);
        xyz.RawOverlays.Add(C.Uria);
        limited.Add(C.Hamon, CardLocation.MonsterZone, 2);
        var quick = Card(14087893, CardLocation.SpellZone, 1);
        limited.Enemy.SpellZone[0] = quick;
        limited.Link(quick, 0, false);
        limited.Link(xyz, C.Varudras * 16 + 1, true);
        limited.AI.Executor.OnSelectYesNo(C.Varudras * 16 + 3);
        var offers = limited.Enemy.GetFaceupMonsters().ToList();
        var result = limited.AI.OnSelectCard(offers.Concat(new[] { xyz }).ToList(), 1, 1, 0, false);
        Check(result.Count == 1 && offers.Contains(result.Single()), "Never return an unoffered Hamon");
    }

    private static void RavielCost()
    {
        var f = OpponentBattle(2, 8000);
        var raviel = f.Add(C.Raviel, CardLocation.MonsterZone, 0);
        var a = f.Add(C.Martyr, CardLocation.MonsterZone, 1);
        var b = f.Add(C.Martyr, CardLocation.MonsterZone, 2);
        var keep = f.Add(C.Summoner, CardLocation.MonsterZone, 3);
        Check(f.AI.OnSelectEffectYn(raviel, C.Raviel * 16 + 1), "Accept Raviel against two boosted attackers");
        var chosen = f.AI.OnSelectCard(new[] { keep, b, a }, 2, 2, HintMsg.Release, false);
        Check(chosen.Count == 2 && chosen.Contains(a) && chosen.Contains(b),
            "Release two distinct Martyrs and preserve the live Summoner");
    }

    private static void GraveAssault()
    {
        var f = OpponentBattle(2, 8000);
        var trap = f.Add(C.Assault, CardLocation.Grave);
        var live = f.Add(C.Hamon, CardLocation.MonsterZone, 2);
        var hand = new[] { f.Hand(C.Hamon), f.Hand(C.Uria), f.Hand(C.Raviel) };
        Check(f.AI.OnSelectEffectYn(trap, C.Assault * 16 + 1),
            "Use the graveyard Fusion against multiple live attackers");
        f.Link(trap, C.Assault * 16 + 1, true);
        f.Bot.Graveyard.Remove(trap);
        trap.Location = CardLocation.Removed;
        f.Bot.Banished.Add(trap);
        f.AI.OnMove(trap, 0, (int)CardLocation.Grave, 0, (int)CardLocation.Removed);
        var chaos = f.Extra(C.Chaos);
        Check(f.AI.OnSelectCard(new[] { chaos }, 1, 1, HintMsg.SpSummon, false).Single() == chaos,
            "Choose the offered Chaos Fusion after banishing Combined Assault");
        var offers = new[] { live }.Concat(hand).ToArray();
        var materials = f.AI.OnSelectCard(offers, 3, 3, HintMsg.FusionMaterial, false);
        Check(materials.Distinct().Count() == 3 && materials.All(hand.Contains),
            "Spend the three Level 10s in hand and keep the on-field Hamon");
    }

    private static void ParadiseAfterSearch()
    {
        // Check the forecast itself. The immediate Uria search can still
        // be worthwhile with no draw, so its selection alone proves little.
        var type = typeof(SacredBeastFiendsmithExecutor);
        var flags = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance |
            System.Reflection.BindingFlags.Static;
        Func<object, string, int> value = (obj, field) => (int)obj.GetType().GetField(field).GetValue(obj);
        Func<string, object, int, int, object> find = (name, pos, id, index) =>
            ((System.Collections.IEnumerable)type.GetMethod(name, flags).Invoke(null, new[] { pos })).Cast<object>()
                .FirstOrDefault(q => value(q, "Id") == id && value(q, "Offset") == index &&
                    (id != C.Summoner || value(q, "Target") == C.Uria));
        Func<object, object, object> advance = (pos, step) =>
            type.GetMethod("Advance", flags).Invoke(null, new object[] { pos, step, false });
        foreach (int left in new[] { 2, 3, 4 })
        {
            var f = new Fixture();
            f.Add(C.Hamon, CardLocation.Grave);
            f.Add(C.Summoner, CardLocation.MonsterZone);
            var martyr = f.Add(C.Martyr, CardLocation.MonsterZone, 1);
            f.Add(C.Varudras, CardLocation.MonsterZone, 2).RawOverlays.Add(C.Raviel);
            var paradise = f.Add(C.Paradise, CardLocation.SpellZone, 5);
            f.Hand(C.Assault);
            f.Hand(C.Uria);
            f.Link(paradise, C.Paradise * 16, true);
            f.End(false);
            f.Link(martyr, C.Martyr * 16 + 1, true);
            f.End(true);
            typeof(ClientCard).GetProperty("Disabled").SetValue(martyr, 1, null);
            // Leave a single searchable Assault and only non-engine cards.
            foreach (var item in Deck.Load("AI_SacredBeastFiendsmith").Cards)
            {
                if (f.Bot.Deck.Count <= left) break;
                if (f.Bot.GetCardCountInDeck(item.Id) <= (item.Id == C.Assault ? 1 : 0)) continue;
                f.Bot.Banished.Add(f.Add(item.Id, CardLocation.Removed));
            }
            Check(f.Bot.Deck.Count == left && f.Bot.GetCardCountInDeck(C.Assault) == 1,
                "Track the remaining Assault at deck size " + left);
            f.Duel.MainPhase = new MainPhase();
            var root = type.GetMethod("Observe", flags).Invoke(f.AI.Executor, null);
            var search = find("SearchMoves", root, C.Uria, 0);
            var searched = advance(root, search);
            var revived = advance(searched, find("Develop", searched, C.Summoner, 1));
            var draw = find("Develop", revived, C.Paradise, 1);
            Check((draw != null) == (left >= 3) && value(revived, "Draws") == 0,
                "Require two cards after Uria searches from " + left);
            if (draw != null)
                Check(value(advance(revived, draw), "Draws") == 2, "Credit two Paradise draws after searching from " + left);
        }
    }

    private static void MartyrRecovery()
    {
        foreach (string state in new[] { "live", "spent", "disabled", "draw used", "grave locked", "no spare" })
        {
            var f = new Fixture();
            var hamon = f.Add(C.Hamon, CardLocation.Grave);
            var summoner = f.Add(C.Summoner, CardLocation.MonsterZone);
            var martyr = f.Add(C.Martyr, CardLocation.MonsterZone, 1);
            f.Add(C.Varudras, CardLocation.MonsterZone, 2).RawOverlays.Add(C.Raviel);
            var paradise = f.Add(C.Paradise, CardLocation.SpellZone, 5);
            f.Hand(C.Assault);
            var uria = f.Hand(C.Uria);
            f.Link(Card(C.Hamon, CardLocation.Hand, 0), C.Hamon * 16, true);
            f.End(false);
            f.Link(Card(C.Summoner, CardLocation.Grave, 0), C.Summoner * 16 + 2, true);
            f.End(false);
            f.Link(paradise, C.Paradise * 16, true);
            f.End(false);
            f.Link(martyr, C.Martyr * 16 + 1, true);
            f.End(true);
            typeof(ClientCard).GetProperty("Disabled").SetValue(martyr, 1, null);
            if (state == "spent")
            {
                f.Link(summoner, C.Summoner * 16 + 1, true);
                f.End(true);
            }
            if (state == "disabled") typeof(ClientCard).GetProperty("Disabled").SetValue(summoner, 1, null);
            if (state == "draw used")
            {
                f.Link(paradise, C.Paradise * 16 + 1, true);
                f.End(false);
            }
            if (state == "grave locked") f.Enemy.SpellZone[5] = Card(47355498, CardLocation.SpellZone, 1);
            if (state == "no spare")
            {
                f.Add(C.Assault, CardLocation.Grave);
                f.Add(C.Assault, CardLocation.Grave);
            }
            var menu = new MainPhase();
            if (state != "no spare") Fixture.Offer(menu, uria, C.Uria * 16);
            if (state != "spent" && state != "disabled") Fixture.Offer(menu, summoner, C.Summoner * 16 + 1);
            var chosen = f.Select(menu, C.Colossus);
            Check(chosen != null && chosen.Id == (state == "live" ? C.Uria : C.Colossus),
                "Check the spare Assault route after Martyr is negated with Summoner and Paradise " + state);
            if (state != "live") continue;
            f.Link(uria, C.Uria * 16, true);
            var spare = Card(C.Assault, CardLocation.Deck, 0);
            Check(f.AI.OnSelectCard(new[] { spare }, 1, 1, 506, false).Single() == spare,
                "Search the second Combined Assault on resolution");
            f.End(false);
            var second = f.Hand(C.Assault);
            f.Bot.Hand.Remove(uria);
            uria.Location = CardLocation.Grave;
            f.Bot.Graveyard.Add(uria);
            f.AI.OnMove(uria, 0, (int)CardLocation.Hand, 0, (int)CardLocation.Grave);
            var follow = new MainPhase();
            Fixture.Offer(follow, summoner, C.Summoner * 16 + 1);
            Check(f.Select(follow, C.Colossus) == summoner, "Use field Summoner before releasing it for Colossus");
            var payment = f.AI.OnSelectCard(f.Bot.Hand.ToList(), 1, 1, HintMsg.Discard, false).Single();
            Check(payment.Id == C.Assault && f.Bot.Hand.Contains(payment) && f.Bot.Hand.Contains(second),
                "Pay one of two actual Combined Assault copies");
            f.Bot.Hand.Remove(payment);
            payment.Location = CardLocation.Grave;
            f.Bot.Graveyard.Add(payment);
            f.AI.OnMove(payment, 0, (int)CardLocation.Hand, 0, (int)CardLocation.Grave);
            f.Link(summoner, C.Summoner * 16 + 1, true);
            Check(f.AI.OnSelectCard(new[] { hamon, uria }, 1, 1, HintMsg.SpSummon, false).Single() == uria &&
                f.Bot.Hand.Single().Id == C.Assault, "Revive Uria while retaining one settable Assault");
        }
    }

    private static void ColossusTribute()
    {
        // The summon procedure offers both Thunder monsters, with Hamon first.
        var f = new Fixture();
        f.Hand(C.CalledByTheGrave);
        f.Hand(C.Assault);
        var hamon = f.Add(C.Hamon, CardLocation.MonsterZone, 0);
        hamon.Position = (int)CardPosition.FaceUpDefence;
        f.Add(C.Baronne, CardLocation.MonsterZone, 1);
        f.Add(C.Varudras, CardLocation.MonsterZone, 2);
        f.Add(C.DDDWaveHighKingCaesar, CardLocation.MonsterZone, 3);
        var summoner = f.Add(C.Summoner, CardLocation.MonsterZone, 4);
        f.Add(C.Paradise, CardLocation.SpellZone, 5);
        var selected = f.Select(new MainPhase(), C.Colossus);
        Check(selected == f.Extra(C.Colossus), "Take the offered Colossus summon");
        var cost = f.AI.OnSelectCard(new[] { hamon, summoner }, 1, 1, HintMsg.Release, true);
        Check(cost != null && cost.Count == 1 && cost.Single() == summoner,
            "Tribute Summoner before a freshly revived Hamon for Colossus");
    }

    private static void HamonBattleDamage()
    {
        foreach (var state in new[]
        {
            // After one removal the other 4500 ATK attacker can deal 1500 over Varudras.
            new { Count = 2, Life = 1501, Defend = false, NeedHamon = false },
            new { Count = 2, Life = 1000, Defend = true, NeedHamon = false },
            new { Count = 3, Life = 1000, Defend = true, NeedHamon = false },
            new { Count = 2, Life = 1000, Defend = false, NeedHamon = true },
            new { Count = 2, Life = 1500, Defend = false, NeedHamon = true },
            new { Count = 3, Life = 1000, Defend = false, NeedHamon = true }
        })
        {
            var f = OpponentBattle(state.Count, state.Life);
            var boss = f.Add(C.Varudras, CardLocation.MonsterZone, 0);
            boss.RawOverlays.Add(C.Uria);
            var hamon = f.Add(C.Hamon, CardLocation.MonsterZone, 2);
            if (state.Defend) boss.Position = hamon.Position = (int)CardPosition.FaceUpDefence;
            var spell = Card(14087893, CardLocation.SpellZone, 1);
            f.Enemy.SpellZone[0] = spell;
            f.Link(spell, 0, false);
            f.Link(boss, C.Varudras * 16 + 1, true);
            Check(f.AI.Executor.OnSelectYesNo(C.Varudras * 16 + 3),
                "A legal opposing attacker is available for the second detach");
            var enemies = f.Enemy.GetFaceupMonsters().ToList();
            var options = enemies.Concat(new[] { boss, hamon }).ToArray();
            var chosen = f.AI.OnSelectCard(options, 1, 1, 0, false).Single();
            Check(state.NeedHamon ? chosen == hamon : enemies.Contains(chosen),
                "Recheck surviving battle damage against " + state.Count + " attackers at " +
                state.Life + " LP in " + (state.Defend ? "defense" : "attack"));
        }
    }

    private static void IslandEffects()
    {
        const int islandId = 57554544;
        foreach (int desc in new[] { 0, islandId * 16, islandId * 16 + 1 })
        {
            var f = new Fixture();
            f.Duel.Turn = 2;
            f.Duel.Player = 1;
            f.AI.OnNewTurn();
            var spell = Card(islandId, CardLocation.SpellZone, 1);
            spell.Sequence = 5;
            f.Enemy.SpellZone[5] = spell;
            var boss = f.Add(C.Varudras, CardLocation.MonsterZone);
            boss.RawOverlays.Add(C.Raviel);
            f.Link(spell, desc, false);
            f.Link(boss, C.Varudras * 16 + 1, true);
            Check(f.AI.Executor.OnSelectYesNo(C.Varudras * 16 + 3) == (desc != 0),
                desc == 0 ? "Keep the second material after negating a fresh Island activation" :
                    "An established Island remains after negating ignition " + (desc - islandId * 16));
            if (desc == 0) continue;
            var target = f.AI.OnSelectCard(new[] { boss, spell }, 1, 1, 0, false);
            Check(target.Count == 1 && target.Single() == spell,
                "Destroy the offered face-up Island instead of Varudras");
        }
    }

    private static void NegatedIslandWithAttacker()
    {
        var f = OpponentBattle(1, 8000);
        f.Duel.Phase = DuelPhase.Main1;
        var boss = f.Add(C.Varudras, CardLocation.MonsterZone);
        boss.RawOverlays.Add(C.Uria);
        var spell = Card(57554544, CardLocation.SpellZone, 1);
        spell.Sequence = 5;
        f.Enemy.SpellZone[5] = spell;
        var enemy = f.Enemy.MonsterZone[0];
        f.Link(spell, 0, false);
        f.Link(boss, C.Varudras * 16 + 1, true);
        Check(f.AI.Executor.OnSelectYesNo(C.Varudras * 16 + 3),
            "An opposing monster remains even though the fresh Island activation was negated");
        var target = f.AI.OnSelectCard(new[] { boss, enemy }, 1, 1, 0, false);
        Check(target.Count == 1 && target.Single() == enemy, "Use only the remaining legal destruction choices");
    }

    private static void VarudrasBattle(int power, int life, bool replay, bool withMaterial)
    {
        var f = new Fixture();
        f.Duel.Turn = 3;
        f.Duel.Player = 0;
        f.Duel.Phase = DuelPhase.BattleStep;
        f.Enemy.LifePoints = life;
        f.AI.OnNewTurn();
        f.AI.OnNewPhase();
        var boss = f.Add(C.Varudras, CardLocation.MonsterZone, 0);
        if (withMaterial) boss.RawOverlays.Add(C.Uria);
        var target = Card(power == 500 ? 3573512 : 89631139, CardLocation.MonsterZone, 1);
        typeof(ClientCard).GetProperty("Type").SetValue(target, target.Data.Type, null);
        typeof(ClientCard).GetProperty("Attack").SetValue(target, power, null);
        typeof(ClientCard).GetProperty("Defense").SetValue(target, target.Data.Defense, null);
        f.Enemy.MonsterZone[0] = target;
        var battle = new BattlePhase { CanEndPhase = true, CanMainPhaseTwo = true };
        battle.AttackableCards.Add(boss);
        var reply = f.AI.OnSelectBattleCmd(battle);
        if (!withMaterial)
        {
            Check(reply.Action != BattlePhaseAction.BattleAction.Attack,
                "Avoid crashing an empty Varudras into the stronger attacker");
            return;
        }
        Check(reply.Action == BattlePhaseAction.BattleAction.Attack,
            "Declare Varudras against an opposing " + power + " ATK monster");
        var selected = f.AI.OnSelectCard(new[] { target }, 1, 1, HintMsg.AttackTarget, false);
        Check(selected.Count == 1 && selected.Single() == target, "Use the actual attack target prompt");
        f.Bot.BattlingMonster = boss;
        f.Enemy.BattlingMonster = target;
        if (replay)
        {
            f.Enemy.MonsterZone[0] = null;
            Check(f.AI.OnSelectBattleReplay(), "Allow an actual replay on an empty opposing field");
            return;
        }
        f.Duel.Phase = DuelPhase.Damage;
        f.AI.OnNewPhase();
        bool remove = f.AI.OnSelectEffectYn(boss, C.Varudras * 16 + 1);
        if (power < boss.Attack)
        {
            Check(!remove, "Preserve lethal battle damage without relying on a replay in the Damage Step");
            return;
        }
        Check(remove, "Use the battle trigger against the stronger monster");
        f.Link(boss, C.Varudras * 16 + 1, true);
        var destroy = f.AI.OnSelectCard(new[] { boss, target }, 1, 1, HintMsg.Destroy, false);
        Check(destroy.Count == 1 && destroy.Single() == target, "Destroy the opposing 3500 ATK monster");
    }

    private static void LethalBattle() { VarudrasBattle(500, 1000, false, true); }
    private static void RemoveBlocker() { VarudrasBattle(3500, 8000, false, true); }
    private static void ActualReplay() { VarudrasBattle(500, 1000, true, true); }
    private static void EmptyMaterial() { VarudrasBattle(3500, 8000, false, false); }

    private static void TrackedIsland()
    {
        const int id = 57554544;
        foreach (bool resolved in new[] { false, true })
        {
            var f = new Fixture();
            f.Duel.Player = 1;
            var boss = f.Add(C.Varudras, CardLocation.MonsterZone);
            boss.RawOverlays.Add(C.Uria);
            var field = Card(id, CardLocation.SpellZone, 1);
            field.Sequence = 5;
            field.LastLocation = CardLocation.Hand;
            typeof(ClientCard).GetProperty("Type").SetValue(field, field.Data.Type, null);
            f.Enemy.SpellZone[5] = field;
            f.AI.OnMove(field, 1, (int)CardLocation.Hand, 1, (int)CardLocation.SpellZone);
            f.Link(field, 0, resolved);
            if (resolved)
            {
                f.End(false);
                f.Link(field, id * 16, false);
            }
            f.Link(boss, C.Varudras * 16 + 1, true);
            Check(f.AI.Executor.OnSelectYesNo(C.Varudras * 16 + 3) == resolved,
                "Observe whether Fire King Island resolved before this chain");
        }
    }

    private static Fixture DefensiveResponse(int turn, bool opponent = true)
    {
        var f = new Fixture();
        f.Duel.Turn = turn;
        f.Duel.Player = opponent ? 1 : 0;
        f.AI.OnNewTurn();
        f.AI.OnNewPhase();
        return f;
    }

    private static void ResolveAssault(Fixture f, ClientCard[] offers, int wanted, string reason)
    {
        var trap = f.Add(C.Assault, CardLocation.SpellZone);
        f.Link(trap, C.Assault * 16, true);
        var selected = f.AI.OnSelectCard(offers, 1, 1, HintMsg.SpSummon, false).Single();
        Check(selected == offers[wanted], reason + " (selected index " + Array.IndexOf(offers, selected) + ")");
    }

    private static void ExposedMartyr()
    {
        var f = DefensiveResponse(3);
        f.Add(C.Martyr, CardLocation.MonsterZone);
        f.Add(C.Varudras, CardLocation.MonsterZone, 1);
        f.Enemy.MonsterZone[0] = Card(55273560, CardLocation.MonsterZone, 1);
        ResolveAssault(f, new[] {
            f.Add(C.Raviel, CardLocation.Grave), f.Add(C.Uria, CardLocation.Grave),
            f.Add(C.Uria, CardLocation.Grave), f.Add(C.Hamon, CardLocation.Grave)
        }, 3, "Protect Martyr and empty Varudras when only one tribute is live");
    }

    private static void OpposingReleased()
    {
        var f = DefensiveResponse(2);
        f.Add(C.Martyr, CardLocation.MonsterZone);
        var kaiju = Card(48770333, CardLocation.MonsterZone, 0);
        kaiju.Sequence = 1;
        f.Bot.MonsterZone[1] = kaiju;
        var spell = Card(C.Released, CardLocation.SpellZone, 1);
        f.Enemy.SpellZone[0] = spell;
        f.Link(spell, 0, false);
        ResolveAssault(f, new[] {
            f.Hand(C.Raviel), f.Add(C.Hamon, CardLocation.Grave), f.Add(C.Uria, CardLocation.Grave),
            f.Add(C.Uria, CardLocation.Grave), f.Add(C.Summoner, CardLocation.Grave),
            f.Add(C.Summoner, CardLocation.Grave), f.Add(C.Raviel, CardLocation.Grave)
        }, 1, "Kaiju cannot supply the second tribute and Released will leave");
    }

    private static void OpposingHeavyPolymerization()
    {
        var f = DefensiveResponse(3);
        f.Add(C.Varudras, CardLocation.MonsterZone);
        f.Add(C.Martyr, CardLocation.MonsterZone, 1);
        var spell = Card(58570206, CardLocation.SpellZone, 1);
        f.Enemy.SpellZone[0] = spell;
        f.Link(spell, 0, false);
        ResolveAssault(f, new[] {
            f.Hand(C.Uria), f.Add(C.Uria, CardLocation.Grave), f.Add(C.Raviel, CardLocation.Grave),
            f.Add(C.Summoner, CardLocation.Grave), f.Add(C.Martyr, CardLocation.Grave),
            f.Add(C.Martyr, CardLocation.Grave), f.Add(C.Hamon, CardLocation.Grave)
        }, 6, "Martyrs in grave cannot pay for Raviel and Heavy Polymerization will leave");
    }

    private static ClientCard[] ThreeBeasts(Fixture f)
    {
        return new[] { f.Add(C.Raviel, CardLocation.Grave), f.Add(C.Hamon, CardLocation.Grave),
            f.Add(C.Uria, CardLocation.Grave) };
    }

    private static void AssaultControls()
    {
        var f = DefensiveResponse(2);
        f.Add(C.Martyr, CardLocation.MonsterZone);
        f.Add(C.Martyr, CardLocation.MonsterZone, 1);
        ResolveAssault(f, ThreeBeasts(f), 0, "Keep Raviel with two live tributes");
        f = DefensiveResponse(2);
        f.Enemy.SpellZone[5] = Card(57554544, CardLocation.SpellZone, 1);
        ResolveAssault(f, ThreeBeasts(f), 2, "Remove an established opposing Field Spell with Uria");
        f = DefensiveResponse(2);
        f.Add(C.Raviel, CardLocation.MonsterZone);
        f.Add(C.Uria, CardLocation.MonsterZone, 1);
        ResolveAssault(f, ThreeBeasts(f), 1, "Complete the three-beast formation with Hamon");
        f = DefensiveResponse(3, false);
        ResolveAssault(f, ThreeBeasts(f), 0, "Keep the own-turn Raviel line");
        f = DefensiveResponse(2);
        var summoner = f.Add(C.Summoner, CardLocation.MonsterZone);
        f.Link(summoner, C.Summoner * 16, true);
        var offers = ThreeBeasts(f);
        Check(f.AI.OnSelectCard(offers, 1, 1, HintMsg.SpSummon, false).Single() == offers[0],
            "Keep Summoner's independent selection");
        f = DefensiveResponse(2);
        ResolveAssault(f, new[] { f.Add(C.Uria, CardLocation.Grave), f.Add(C.Raviel, CardLocation.Grave) },
            1, "Respect a missing Hamon offer");
    }

    private const int MoYe = 20001443;
    private const int Blackout = 14821890;
    private const int Qixing = 47710198;

    private static void UriaBeforeQixing()
    {
        // s7-replay 03 after Released added all three Level 10s and
        // discarded Paradise and Hamon. The opposing set is unknown.
        foreach (bool reversed in new[] { false, true })
        {
            var f = DefensiveResponse(2, false);
            f.Bot.LifePoints = 6800;
            OpposingMonster(f, 69248256, 0);
            var qixing = OpposingMonster(f, Qixing, 1);
            OpposingGrave(f, MoYe);
            OpposingGrave(f, 56495147);
            OpposingGrave(f, 93490856);
            f.Duel.AddCard(CardLocation.SpellZone, 0, 1, 3, (int)CardPosition.FaceDownDefence);
            var unknown = f.Enemy.SpellZone[3];
            var assault = f.Hand(C.Assault);
            var martyr = f.Hand(C.Martyr);
            var called = f.Hand(C.CalledByTheGrave);
            var summoner = f.Hand(C.Summoner);
            var raviel = f.Hand(C.Raviel);
            var uria = f.Hand(C.Uria);
            var hamon = f.Add(C.Hamon, CardLocation.Grave);
            f.Add(C.Paradise, CardLocation.Grave);
            f.Move(f.Add(C.Released, CardLocation.SpellZone), CardLocation.Grave);
            var menu = new MainPhase { CanBattlePhase = true };
            menu.SummonableCards.Add(martyr);
            menu.SpellSetableCards.Add(assault);
            menu.SpellSetableCards.Add(called);
            var effects = new[] { called, raviel, uria, summoner };
            if (reversed) Array.Reverse(effects);
            foreach (var card in effects) Fixture.Offer(menu, card, card == called ? 0 : card.Id * 16);
            Check(f.Select(menu) == summoner, "Continue Released with Summoner from hand into Qixing");
            f.Link(summoner, C.Summoner * 16, true);
            var hand = f.Bot.Hand.ToList();
            if (reversed) hand.Reverse();
            Check(f.AI.OnSelectCard(hand, 1, 1, HintMsg.Discard, false).Single() == summoner,
                "Discard Summoner itself to preserve the grave revival");
            f.Move(summoner, CardLocation.Grave);
            var options = reversed ? new[] { uria, martyr, raviel } : new[] { raviel, martyr, uria };
            var pick = f.AI.OnSelectCard(options, 1, 1, HintMsg.SpSummon, false).Single();
            Check(pick == uria && !f.AI.HaveSelectedCards(),
                "Summon Uria to remove the unknown backrow before Qixing banishes it (picked " + pick.Name + ")");
            f.Move(uria, CardLocation.MonsterZone);
            uria.Position = (int)CardPosition.FaceUpDefence;
            f.Summoned(uria);
            f.End(false);
            f.Link(qixing, Qixing * 16 + 1, false);
            var answers = reversed ? new[] { uria, called } : new[] { called, uria };
            int choice = f.AI.OnSelectChain(answers, answers.Select(c => c == called ? 0 : C.Uria * 16 + 1).ToArray(),
                new bool[2]);
            Check(choice == Array.IndexOf(answers, uria), "Chain Uria's removal to the delayed monster banish");
            f.Link(uria, C.Uria * 16 + 1, false);
            Check(unknown.Id == 0 && f.AI.OnSelectCard(new[] { unknown }, 1, 1, HintMsg.Destroy, false).Single() == unknown &&
                !f.AI.HaveSelectedCards(), "Target the actual facedown card without knowing its identity");
            f.Duel.CurrentChainInfo.Last().Targets.Add(unknown);
            f.Duel.SolvingChainIndex = 2;
            f.Move(unknown, CardLocation.Grave);
            unknown.SetId(Blackout);
            f.AI.OnChainSolved(2);
            f.Duel.SolvingChainIndex = 1;
            f.Move(uria, CardLocation.Removed);
            f.Bot.LifePoints -= 1200;
            f.End(false, 1);
            Check(f.Enemy.GetSpellCount() == 0 && f.Bot.Hand.Contains(raviel) && f.Bot.Hand.Contains(assault) &&
                !f.AI.HaveSelectedCards(), "Clear the backrow and retain Raviel and Assault after Uria is banished");
            var follow = new MainPhase { CanBattlePhase = true };
            follow.SummonableCards.Add(martyr);
            Fixture.Offer(follow, summoner, C.Summoner * 16 + 2);
            Fixture.Offer(follow, raviel, C.Raviel * 16);
            Fixture.Offer(follow, called, 0);
            Check(f.Select(follow) == summoner, "Continue with Summoner's independent grave effect");
            f.Link(summoner, C.Summoner * 16 + 2, false);
            f.Move(summoner, CardLocation.Removed);
            f.Duel.SolvingChainIndex = 1;
            Check(f.AI.OnSelectCard(new[] { hamon }, 1, 1, HintMsg.SpSummon, false).Single() == hamon &&
                !f.AI.HaveSelectedCards(), "Revive Hamon after paying Summoner, with no stale Uria selection");
        }
    }

    private static void UriaBeforeQixingControls()
    {
        foreach (string state in new[] { "no set", "disabled", "spent", "no Uria", "no Qixing" })
        {
            var f = DefensiveResponse(2, false);
            if (state != "no set")
                f.Duel.AddCard(CardLocation.SpellZone, 0, 1, 3, (int)CardPosition.FaceDownDefence);
            var qixing = state == "no Qixing" ? null : OpposingMonster(f, Qixing, 1);
            if (state == "disabled")
                typeof(ClientCard).GetProperty("Disabled").SetValue(qixing, 1, null);
            if (state == "spent")
            {
                var previous = f.Add(C.FiendsmithEngraver, CardLocation.MonsterZone);
                f.Summoned(previous);
                f.Link(qixing, Qixing * 16 + 1, true);
                f.Move(previous, CardLocation.Removed);
                f.End(false);
            }
            var summoner = f.Hand(C.Summoner);
            var raviel = f.Hand(C.Raviel);
            var options = new List<ClientCard> { f.Hand(C.Martyr), raviel };
            if (state != "no Uria") options.Insert(0, f.Hand(C.Uria));
            f.Link(summoner, C.Summoner * 16, true);
            f.Move(summoner, CardLocation.Grave);
            Check(f.AI.OnSelectCard(options, 1, 1, HintMsg.SpSummon, false).Single() == raviel &&
                !f.AI.HaveSelectedCards(), "Keep the normal Raviel choice (" + state + ")");
        }
    }

    private static void ReadStats(ClientCard card)
    {
        foreach (string key in new[] { "Type", "Level", "Attribute", "Race", "Attack", "Defense" })
        {
            object value = card.Data.GetType().GetProperty(key).GetValue(card.Data, null);
            typeof(ClientCard).GetProperty(key).SetValue(card, value, null);
        }
    }

    private static ClientCard OpposingMonster(Fixture f, int id, int slot)
    {
        var card = Card(id, CardLocation.MonsterZone, 1);
        card.Sequence = slot;
        ReadStats(card);
        f.Enemy.MonsterZone[slot] = card;
        return card;
    }

    private static ClientCard OpposingGrave(Fixture f, int id)
    {
        var card = Card(id, CardLocation.Grave, 1);
        ReadStats(card);
        f.Duel.AddCard(CardLocation.Grave, card, 1, 0, card.Position, card.RawId);
        return card;
    }

    private static Fixture BaronneStandby(bool spent)
    {
        // Stock-control 07. Go second and draw Summoner into the five-card opening.
        var f = DefensiveResponse(2, false);
        var released = f.Hand(C.Released);
        var assault = f.Hand(C.Assault);
        var martyr = f.Hand(C.Martyr);
        var paradise = f.Hand(C.Paradise);
        var called = f.Hand(C.CalledByTheGrave);
        var summoner = f.Hand(C.Summoner);
        f.Bot.LifePoints = 6800;
        var chixiao = OpposingMonster(f, 69248256, 0);
        var baronne = OpposingMonster(f, C.Baronne, 1);
        OpposingGrave(f, MoYe);
        var taia = OpposingGrave(f, 56495147);
        OpposingGrave(f, 93490856);
        f.Enemy.SpellZone[3] = new ClientCard(0, CardLocation.SpellZone, 3,
            (int)CardPosition.FaceDownDefence) { Controller = 1 };
        var menu = new MainPhase { CanBattlePhase = true };
        menu.SummonableCards.Add(martyr);
        Fixture.Offer(menu, called, 0);
        Fixture.Offer(menu, summoner, C.Summoner * 16);
        Fixture.Offer(menu, paradise, 0);
        Fixture.Offer(menu, released, C.Released * 16);
        Check(f.Select(menu) == released, "Open Released into Baronne and Chixiao with Summoner drawn");
        f.Move(released, CardLocation.SpellZone);
        f.Link(released, C.Released * 16, false);
        f.Link(baronne, C.Baronne * 16 + 1, true);
        f.Duel.NegatedChainIndexList.Add(1);
        f.Move(released, CardLocation.Grave);
        f.End(false);
        f.Move(paradise, CardLocation.SpellZone, 5);
        f.Link(paradise, 0, true);
        f.End(false);
        f.Link(summoner, C.Summoner * 16, true);
        Check(f.AI.OnSelectCard(new[] { assault, called, summoner }, 1, 1, HintMsg.Discard, false).Single() == summoner,
            "Keep both settable answers while Summoner brings out Martyr");
        f.Move(summoner, CardLocation.Grave);
        f.Move(martyr, CardLocation.MonsterZone, 1);
        martyr.Position = (int)CardPosition.FaceUpDefence;
        f.Summoned(martyr);
        f.End(false);
        f.Link(martyr, C.Martyr * 16, false);
        f.Link(chixiao, chixiao.Id * 16 + 1, true);
        f.Enemy.Graveyard.Remove(taia);
        f.Duel.AddCard(CardLocation.Removed, taia, 1, 0, taia.Position, taia.RawId);
        f.Duel.CurrentChainInfo.Last().Targets.Add(martyr);
        f.Duel.NegatedChainIndexList.Add(1);
        f.End(false);
        f.Move(called, CardLocation.SpellZone, 1);
        f.Move(assault, CardLocation.SpellZone, 2);
        called.Position = assault.Position = (int)CardPosition.FaceDownDefence;
        f.Duel.Turn = 3;
        f.Duel.Player = 1;
        f.Duel.Phase = DuelPhase.Draw;
        f.AI.OnNewTurn();
        f.AI.OnNewPhase();
        if (spent)
        {
            // Alternate line where Assault already resolved during the Draw Phase.
            assault.Position = (int)CardPosition.FaceUpAttack;
            f.Link(assault, C.Assault * 16, true);
            f.Move(summoner, CardLocation.MonsterZone);
            summoner.Position = (int)CardPosition.FaceUpDefence;
            f.Summoned(summoner);
            f.Move(assault, CardLocation.Grave);
            f.End(false);
        }
        f.Duel.Phase = DuelPhase.Standby;
        f.AI.OnNewPhase();
        f.Link(baronne, C.Baronne * 16 + 2, false);
        var target = f.Enemy.Graveyard.Single(c => c.Id == MoYe);
        f.Duel.CurrentChainInfo.Last().Targets.Add(target);
        f.Duel.ChainTargets.Add(target);
        f.Duel.LastChainTargets.Add(target);
        return f;
    }

    private static void StopBaronneRevival()
    {
        foreach (string state in new[] { "saved", "reversed", "spent", "alternate target" })
        {
            var f = BaronneStandby(state == "spent");
            var called = f.Bot.SpellZone[1];
            var assault = f.Bot.SpellZone[2];
            var target = f.Duel.CurrentChainInfo.Last().Targets.Single();
            var other = state == "saved" ? null : OpposingGrave(f, MoYe);
            var answers = assault == null ? new[] { called } : new[] { assault, called };
            if (state == "reversed") Array.Reverse(answers);
            int choice = f.AI.OnSelectChain(answers, answers.Select(c => c == called ? 0 : C.Assault * 16).ToArray(),
                new bool[answers.Length]);
            Check(choice == Array.IndexOf(answers, called), "Answer Baronne's Mo Ye revival with Called by (" +
                state + ", index " + choice + ")");
            called.Position = (int)CardPosition.FaceUpAttack;
            f.Link(called, 0, false);
            var offered = f.Enemy.Graveyard.ToList();
            if (state == "reversed") offered.Reverse();
            if (state == "alternate target") offered.Remove(target);
            var picked = f.AI.OnSelectCard(offered, 1, 1, HintMsg.Remove, false).Single();
            Check(picked == (offered.Contains(target) ? target : other) && !f.AI.HaveSelectedCards(),
                "Banish Baronne's exact target before an alternate same-name copy");
            if (assault != null)
                Check(f.AI.OnSelectChain(new[] { assault }, new[] { C.Assault * 16 }, new[] { false }) == -1 &&
                    assault.IsFacedown(), "Keep Assault set after committing Called by");
        }
    }

    private static void BaronneRevivalControls()
    {
        foreach (string state in new[] { "disabled", "different link", "target spent" })
        {
            var f = BaronneStandby(true);
            if (state == "disabled")
                typeof(ClientCard).GetProperty("Disabled").SetValue(f.Enemy.MonsterZone[1], 1, null);
            else
            {
                var chixiao = f.Enemy.MonsterZone[0];
                f.Link(chixiao, chixiao.Id * 16 + 1, false);
                var cost = f.Enemy.Graveyard.Single(c => c.Id == (state == "target spent" ? MoYe : 93490856));
                f.Enemy.Graveyard.Remove(cost);
                f.Duel.AddCard(CardLocation.Removed, cost, 1, 0, cost.Position, cost.RawId);
                f.Duel.CurrentChainInfo.Last().Targets.Add(f.Bot.MonsterZone[1]);
            }
            Check(f.AI.OnSelectChain(new[] { f.Bot.SpellZone[1] }, new[] { 0 }, new[] { false }) == -1 &&
                !f.AI.HaveSelectedCards(), "Do not inherit a stale Baronne target (" + state + ")");
            f.End(false);
            f.Duel.Phase = DuelPhase.Main1;
            f.AI.OnNewPhase();
            Check(f.AI.OnSelectChain(new[] { f.Bot.SpellZone[1] }, new[] { 0 }, new[] { false }) == -1 &&
                !f.AI.HaveSelectedCards(), "Release the revival context after the chain");
        }
    }

    private static void MoYeToken()
    {
        // The reveal has already been paid. Only a separate, public copy
        // of Mo Ye in the opposing grave can stop this token via Called by.
        foreach (string state in new[] { "matching", "reversed", "Longyuan only" })
        {
            var f = DefensiveResponse(3);
            var called = f.Add(C.CalledByTheGrave, CardLocation.SpellZone);
            var imperm = f.Add(C.InfiniteImpermanence, CardLocation.SpellZone, 1);
            called.Position = imperm.Position = (int)CardPosition.FaceDownDefence;
            var moYe = OpposingMonster(f, MoYe, 0);
            OpposingGrave(f, 93490856);
            var copy = state == "Longyuan only" ? null : OpposingGrave(f, MoYe);
            f.Link(moYe, MoYe * 16, false);
            var answers = new[] { imperm, called };
            if (state == "reversed") Array.Reverse(answers);
            int choice = f.AI.OnSelectChain(answers, new int[2], new bool[2]);
            var chosen = copy == null ? imperm : called;
            Check(choice == Array.IndexOf(answers, chosen), "Stop Mo Ye's token with " + chosen.Name +
                " (" + state + ", index " + choice + ")");
            chosen.Position = (int)CardPosition.FaceUpAttack;
            f.Link(chosen, 0, false);
            var targets = copy == null ? new List<ClientCard> { moYe } : f.Enemy.Graveyard.ToList();
            if (state == "reversed") targets.Reverse();
            int hint = copy == null ? HintMsg.Disable : HintMsg.Remove;
            Check(f.AI.OnSelectCard(targets, 1, 1, hint, false).Single() == (copy ?? moYe) &&
                !f.AI.HaveSelectedCards() && (copy == null ? called : imperm).IsFacedown(),
                "Target only the matching Mo Ye and keep the other answer set (" + state + ")");
        }
    }

    private static void MoYeTokenControls()
    {
        foreach (string state in new[] { "disabled", "different link", "Synchro draw" })
        {
            var f = DefensiveResponse(3);
            var called = f.Add(C.CalledByTheGrave, CardLocation.SpellZone);
            called.Position = (int)CardPosition.FaceDownDefence;
            OpposingGrave(f, MoYe);
            if (state == "Synchro draw")
            {
                OpposingMonster(f, 69248256, 1);
                f.Link(OpposingGrave(f, MoYe), 0, false);
            }
            else
            {
                var moYe = OpposingMonster(f, MoYe, 0);
                if (state == "disabled")
                    typeof(ClientCard).GetProperty("Disabled").SetValue(moYe, 1, null);
                f.Link(moYe, MoYe * 16, false);
                if (state == "different link")
                {
                    var chixiao = OpposingMonster(f, 69248256, 1);
                    var martyr = f.Add(C.Martyr, CardLocation.MonsterZone);
                    f.Link(chixiao, chixiao.Id * 16 + 1, false);
                    f.Move(OpposingGrave(f, 93490856), CardLocation.Removed);
                    f.Duel.CurrentChainInfo.Last().Targets.Add(martyr);
                }
            }
            Func<int> answer = () => f.AI.OnSelectChain(new[] { called }, new[] { 0 }, new[] { false });
            Check(answer() == -1 && !f.AI.HaveSelectedCards(), "No live Mo Ye token trigger (" + state + ")");
            f.End(false);
            Check(answer() == -1 && !f.AI.HaveSelectedCards(), "Reset Mo Ye response at chain end (" + state + ")");
        }
    }

    private static ClientCard OpenBlackout(Fixture f, ClientCard first, ClientCard second, ClientCard wyrm = null)
    {
        if (wyrm == null) wyrm = OpposingMonster(f, MoYe, 0);
        var trap = f.Enemy.SpellZone[3] = Card(Blackout, CardLocation.SpellZone, 1);
        trap.Sequence = 3;
        f.Link(trap, 0, false);
        // The script targets its Wyrm and our two cards in separate calls.
        foreach (var target in new[] { wyrm, first, second })
        {
            f.Duel.CurrentChainInfo.Last().Targets.Add(target);
            f.Duel.ChainTargets.Add(target);
            if (target != wyrm) f.Duel.LastChainTargets.Add(target);
        }
        return trap;
    }

    private static void QixingAfterBlackout()
    {
        // s7-replay 03, after Summoner discarded itself to summon Raviel.
        foreach (bool reversed in new[] { false, true })
        {
            var f = DefensiveResponse(2, false);
            f.Bot.LifePoints = 6800;
            var chixiao = OpposingMonster(f, 69248256, 0);
            var qixing = OpposingMonster(f, Qixing, 1);
            var copy = OpposingGrave(f, MoYe);
            var taia = OpposingGrave(f, 56495147);
            OpposingGrave(f, 93490856);
            var raviel = f.Add(C.Raviel, CardLocation.MonsterZone);
            raviel.Position = (int)CardPosition.FaceUpDefence;
            var summoner = f.Add(C.Summoner, CardLocation.Grave);
            var hamon = f.Add(C.Hamon, CardLocation.Grave);
            f.Add(C.Released, CardLocation.Grave);
            f.Add(C.Paradise, CardLocation.Grave);
            var martyr = f.Hand(C.Martyr);
            var trap = f.Hand(C.Assault);
            var called = f.Hand(C.CalledByTheGrave);
            f.Hand(C.Uria);
            f.Summoned(raviel);
            f.Link(qixing, Qixing * 16 + 1, true);
            f.Move(raviel, CardLocation.Removed);
            f.Bot.LifePoints -= 1200;
            f.End(false);
            f.Link(summoner, C.Summoner * 16 + 2, true);
            f.Move(summoner, CardLocation.Removed);
            f.Move(hamon, CardLocation.MonsterZone);
            hamon.Position = (int)CardPosition.FaceUpDefence;
            f.Summoned(hamon);
            f.End(false);
            f.Move(martyr, CardLocation.MonsterZone, 1);
            f.Link(martyr, C.Martyr * 16, false);
            f.Link(chixiao, chixiao.Id * 16 + 1, true);
            f.Move(taia, CardLocation.Removed);
            f.Duel.CurrentChainInfo.Last().Targets.Add(martyr);
            f.Duel.NegatedChainIndexList.Add(1);
            f.End(false);
            f.Move(called, CardLocation.SpellZone, 2);
            f.Move(trap, CardLocation.SpellZone, 1);
            called.Position = trap.Position = (int)CardPosition.FaceDownDefence;
            f.Duel.Phase = DuelPhase.BattleStart;
            f.AI.OnNewPhase();
            // Both cards were just set and cannot chain to Blackout.
            var blackout = OpenBlackout(f, hamon, martyr, chixiao);
            f.Duel.SolvingChainIndex = 1;
            foreach (var card in new[] { martyr, hamon, chixiao, blackout }) f.Move(card, CardLocation.Grave);
            f.End(false);
            Check(f.AI.OnSelectEffectYn(hamon, C.Hamon * 16 + 2), "Take Hamon's protection on the destruction turn");
            f.Link(hamon, C.Hamon * 16 + 2, true);
            f.End(false);
            f.Duel.Turn++;
            f.Duel.Player = 1;
            f.Duel.Phase = DuelPhase.Main1;
            f.AI.OnNewTurn();
            f.AI.OnNewPhase();
            var moYe = OpposingMonster(f, MoYe, 0);
            f.Link(moYe, MoYe * 16, false);
            var answers = reversed ? new[] { called, trap } : new[] { trap, called };
            int choice = f.AI.OnSelectChain(answers, answers.Select(c => c == called ? 0 : C.Assault * 16).ToArray(),
                new bool[2]);
            Check(choice == Array.IndexOf(answers, called), "Use Called by for Mo Ye after losing Hamon and Martyr");
            called.Position = (int)CardPosition.FaceUpAttack;
            f.Link(called, 0, false);
            var targets = f.Enemy.Graveyard.Where(c => c.IsMonster()).ToList();
            if (reversed) targets.Reverse();
            Check(f.AI.OnSelectCard(targets, 1, 1, HintMsg.Remove, false).Single() == copy,
                "Banish the grave Mo Ye over Chixiao and Longyuan");
            f.Duel.CurrentChainInfo.Last().Targets.Add(copy);
            f.Duel.SolvingChainIndex = 2;
            f.Move(copy, CardLocation.Removed);
            f.Move(called, CardLocation.Grave);
            f.End(false);
            typeof(ClientCard).GetProperty("Disabled").SetValue(moYe, 1, null);
            Func<int> answer = () => f.AI.OnSelectChain(new[] { trap }, new[] { C.Assault * 16 }, new[] { false });
            f.Duel.Phase = DuelPhase.BattleStart;
            f.AI.OnNewPhase();
            Check(answer() == -1 && !f.AI.HaveSelectedCards(),
                "Hold Assault at 5600 against 4600 ATK and Qixing's refreshed 1200 burn");
            f.Duel.Phase = DuelPhase.BattleStep;
            f.AI.OnNewPhase();
            foreach (var attacker in reversed ? new[] { qixing, moYe } : new[] { moYe, qixing })
            {
                f.Enemy.BattlingMonster = attacker;
                f.Bot.UnderAttack = true;
                f.AI.OnAttack();
                Check(answer() == -1 && !f.AI.HaveSelectedCards(), "Keep Assault set during " + attacker.Name + "'s attack");
                f.Bot.LifePoints -= attacker.Attack;
                f.Enemy.BattlingMonster = null;
                f.Bot.UnderAttack = false;
                Check(answer() == -1, "Do not count the previous attacker again at " + f.Bot.LifePoints + " LP");
            }
            foreach (var phase in new[] { DuelPhase.Main2, DuelPhase.End })
            {
                f.Duel.Phase = phase;
                f.AI.OnNewPhase();
                Check(f.Bot.LifePoints == 1000 && answer() == -1 && !f.AI.HaveSelectedCards(),
                    "Avoid Qixing's lethal banish at 1000 LP in " + phase);
            }
            Check(f.AI.OnSelectEffectYn(martyr, C.Martyr * 16 + 2), "Recover Martyr with Hamon still in the grave");
            f.Link(martyr, C.Martyr * 16 + 2, true);
            f.Move(martyr, CardLocation.Hand);
            f.End(false);
            Check(f.Bot.Hand.Contains(martyr) && f.Bot.Graveyard.Contains(hamon) && trap.IsFacedown(),
                "Keep the recovered Martyr, Hamon and unused Assault for the next turn");
        }
    }

    private static void QixingControls()
    {
        foreach (string state in new[] { "monster spent", "disabled", "second Beast", "shield", "shield negated",
            "attacks lethal", "both burns", "safe", "spell spent", "one burn safe" })
        {
            var f = DefensiveResponse(3);
            var qixing = OpposingMonster(f, Qixing, 1);
            OpposingMonster(f, MoYe, 0);
            var trap = f.Add(C.Assault, CardLocation.SpellZone, 1);
            trap.Position = (int)CardPosition.FaceDownDefence;
            var hamon = f.Add(C.Hamon, CardLocation.Grave);
            var martyr = f.Add(C.Martyr, CardLocation.Grave);
            var uria = f.Hand(C.Uria);
            int life = 5600;
            if (state == "monster spent")
            {
                var requiem = f.Add(C.FiendsmithsRequiem, CardLocation.MonsterZone, 5);
                f.Link(requiem, requiem.Id * 16, true);
                f.Move(requiem, CardLocation.Grave);
                var engraver = f.Add(C.FiendsmithEngraver, CardLocation.MonsterZone);
                f.Summoned(engraver);
                f.End(false);
                f.Link(qixing, Qixing * 16 + 1, true);
                f.Move(engraver, CardLocation.Removed);
                f.End(false);
            }
            if (state == "disabled")
                typeof(ClientCard).GetProperty("Disabled").SetValue(qixing, 1, null);
            if (state == "second Beast") f.Add(C.Raviel, CardLocation.MonsterZone);
            if (state == "shield" || state == "shield negated")
            {
                f.Link(hamon, C.Hamon * 16 + 2, true);
                f.End(state == "shield negated");
            }
            if (state == "attacks lethal") life = 4600;
            if (state == "both burns") life = 7000;
            if (state == "safe") life = 7001;
            if (state == "spell spent" || state == "one burn safe")
            {
                var called = f.Add(C.CalledByTheGrave, CardLocation.SpellZone);
                var target = OpposingGrave(f, 93490856);
                f.Link(called, 0, false);
                f.Duel.CurrentChainInfo.Last().Targets.Add(target);
                f.Link(qixing, Qixing * 16 + 2, true);
                f.Move(called, CardLocation.Removed);
                f.AI.OnChainSolved(2);
                f.Duel.SolvingChainIndex = 1;
                f.Move(target, CardLocation.Removed);
                f.End(false, 1);
                life = state == "spell spent" ? 5800 : 5801;
            }
            f.Bot.LifePoints = life;
            f.Duel.Phase = DuelPhase.BattleStart;
            f.AI.OnNewPhase();
            bool hold = state == "both burns" || state == "spell spent" || state == "shield negated";
            int answer = f.AI.OnSelectChain(new[] { trap }, new[] { C.Assault * 16 }, new[] { false });
            Check(answer == (hold ? -1 : 0) && !f.AI.HaveSelectedCards(),
                "Compare remaining attacks and live Qixing effects (" + state + ", " + life + " LP)");
            if (hold) continue;
            trap.Position = (int)CardPosition.FaceUpAttack;
            f.Link(trap, C.Assault * 16, true);
            Check(f.AI.OnSelectCard(new[] { uria, martyr, hamon }, 1, 1, HintMsg.SpSummon, false).Single() == hamon,
                "Keep Hamon as the 4000 DEF recovery when Assault is used (" + state + ")");
        }
    }

    private static void ChainAssault(Fixture f, ClientCard trap)
    {
        int desc = C.Assault * 16;
        Check(f.AI.OnSelectChain(new[] { trap }, new[] { desc }, new[] { false }) == 0,
            "Chain the set Combined Assault to Blackout");
        trap.Position = (int)CardPosition.FaceUpAttack;
        f.Link(trap, desc, true);
    }

    private static void BlackoutTributes()
    {
        foreach (bool exposed in new[] { false, true })
        foreach (bool reversed in new[] { false, true })
        {
            var f = DefensiveResponse(4);
            var first = f.Add(C.Martyr, CardLocation.MonsterZone);
            var second = f.Add(C.Martyr, CardLocation.MonsterZone, 1);
            var caesar = f.Add(C.DDDWaveHighKingCaesar, CardLocation.MonsterZone, 2);
            var field = f.Add(C.Paradise, CardLocation.SpellZone, 5);
            var trap = f.Add(C.Assault, CardLocation.SpellZone);
            trap.Position = (int)CardPosition.FaceDownDefence;
            var raviel = f.Add(C.Raviel, CardLocation.Grave);
            var hamon = f.Add(C.Hamon, CardLocation.Grave);
            OpposingMonster(f, 56495147, 1); // Taia
            OpposingMonster(f, 93490856, 2); // Longyuan
            OpenBlackout(f, exposed ? first : caesar, exposed ? second : field);
            ChainAssault(f, trap);
            var offers = new[] { raviel, hamon };
            if (reversed) Array.Reverse(offers);
            var chosen = f.AI.OnSelectCard(offers, 1, 1, HintMsg.SpSummon, false).Single();
            Check(chosen == (exposed ? hamon : raviel), exposed ?
                "Revive Hamon when Blackout will remove both tributes before Raviel can act" :
                "Keep Raviel's wipe when Blackout targets neither Martyr");
        }
    }

    private static void ReserveAssault()
    {
        // Without Called by, a lone Level 8 Summoner does not interfere with
        // Baronne's revival, Mo Ye's token or Chixiao's monster negate.
        var f = DefensiveResponse(3);
        var martyr = f.Add(C.Martyr, CardLocation.MonsterZone, 1);
        f.Add(C.Summoner, CardLocation.Grave);
        f.Add(C.Paradise, CardLocation.SpellZone, 5);
        var trap = f.Add(C.Assault, CardLocation.SpellZone, 2);
        trap.Position = (int)CardPosition.FaceDownDefence;
        var baronne = OpposingMonster(f, C.Baronne, 1);
        var chixiao = OpposingMonster(f, 69248256, 2);
        var moYe = OpposingGrave(f, MoYe);
        var fuel = OpposingGrave(f, 93490856);
        f.Duel.Phase = DuelPhase.Standby;
        f.AI.OnNewPhase();
        f.Link(baronne, C.Baronne * 16 + 2, false);
        f.Duel.CurrentChainInfo.Last().Targets.Add(moYe);
        Func<int> answer = () => f.AI.OnSelectChain(new[] { trap }, new[] { C.Assault * 16 }, new[] { false });
        Check(answer() == -1 && !f.AI.HaveSelectedCards(), "Hold Assault through the Standby revival");
        f.Move(baronne, CardLocation.Extra);
        f.Move(moYe, CardLocation.MonsterZone);
        f.End(false);
        f.Link(moYe, MoYe * 16, false);
        Check(answer() == -1 && !f.AI.HaveSelectedCards(), "Do not spend Assault on the Mo Ye token trigger");
        f.End(false);
        f.Duel.Phase = DuelPhase.Main1;
        f.AI.OnNewPhase();
        f.Link(chixiao, chixiao.Id * 16 + 1, false);
        f.Move(fuel, CardLocation.Removed);
        f.Duel.CurrentChainInfo.Last().Targets.Add(martyr);
        Check(answer() == -1 && !f.AI.HaveSelectedCards(), "Hold Assault while Chixiao targets Martyr");
        f.End(false);
        f.Duel.Phase = DuelPhase.BattleStart;
        f.AI.OnNewPhase();
        Check(answer() == 0, "Use the saved Assault when Summoner's 3000 DEF matters in battle");
    }

    private static void AssaultAfterBlackout()
    {
        foreach (bool reversed in new[] { false, true })
        {
            var f = DefensiveResponse(3);
            f.Duel.Phase = DuelPhase.BattleStart;
            f.AI.OnNewPhase();
            f.Add(C.Released, CardLocation.Grave);
            var martyr = f.Add(C.Martyr, CardLocation.MonsterZone);
            var summoner = f.Add(C.Summoner, CardLocation.Grave);
            var paradise = f.Add(C.Paradise, CardLocation.SpellZone, 5);
            var trap = f.Add(C.Assault, CardLocation.SpellZone, 2);
            trap.Position = (int)CardPosition.FaceDownDefence;
            OpposingMonster(f, 69248256, 1);
            var blackout = OpenBlackout(f, martyr, paradise);
            Check(f.AI.OnSelectChain(new[] { trap }, new[] { C.Assault * 16 }, new[] { false }) == -1 &&
                !f.AI.HaveSelectedCards(), "Wait for Blackout to put Martyr in reach of the surviving Assault");
            f.Duel.SolvingChainIndex = 1;
            f.Move(f.Enemy.MonsterZone[0], CardLocation.Grave);
            f.Move(martyr, CardLocation.Grave);
            f.Move(paradise, CardLocation.Grave);
            f.Move(blackout, CardLocation.Grave);
            f.End(false);
            Check(f.AI.OnSelectChain(new[] { trap }, new[] { C.Assault * 16 }, new[] { false }) == 0,
                "Use the saved Assault after Blackout resolves");
            trap.Position = (int)CardPosition.FaceUpAttack;
            f.Link(trap, C.Assault * 16, true);
            var offers = new[] { summoner, martyr };
            if (reversed) Array.Reverse(offers);
            Check(f.AI.OnSelectCard(offers, 1, 1, HintMsg.SpSummon, false).Single() == martyr,
                "Revive the newly available Martyr before Summoner");
            f.Move(martyr, CardLocation.MonsterZone);
            martyr.Position = (int)CardPosition.FaceUpDefence;
            f.Summoned(martyr);
            f.Move(trap, CardLocation.Grave);
            f.End(false);
            Check(f.AI.OnSelectEffectYn(martyr, C.Martyr * 16), "Use the revived Martyr's placement trigger");
            f.Link(martyr, C.Martyr * 16, true);
            var field = Card(C.Paradise, CardLocation.Deck, 0);
            var clap = Card(C.Thunderclap, CardLocation.Deck, 0);
            Check(f.AI.OnSelectCard(new[] { field, clap }, 1, 1, HintMsg.ToField, false).Single() == clap,
                "Prepare Thunderclap with Released available to find a Level 10 next turn");
        }
    }

    private static void MirroredAssault()
    {
        foreach (string state in new[] { "off-column", "mirrored", "reversed" })
        {
            int slot = state == "off-column" ? 0 : 1;
            var f = DefensiveResponse(3);
            f.Duel.Phase = DuelPhase.BattleStart;
            f.AI.OnNewPhase();
            var paradise = f.Add(C.Paradise, CardLocation.SpellZone, 5);
            var trap = f.Add(C.Assault, CardLocation.SpellZone, 2);
            var imperm = f.Add(C.InfiniteImpermanence, CardLocation.SpellZone, slot);
            trap.Position = imperm.Position = (int)CardPosition.FaceDownDefence;
            var summoner = f.Add(C.Summoner, CardLocation.Grave);
            OpenBlackout(f, trap, paradise);
            var answers = new[] { trap, imperm };
            var descriptions = new[] { C.Assault * 16, 0 };
            if (state == "reversed")
            {
                Array.Reverse(answers);
                Array.Reverse(descriptions);
            }
            int answer = f.AI.OnSelectChain(answers, descriptions, new bool[2]);
            if (slot != 1)
            {
                Check(answer == 0, "Spend targeted Assault when the set Impermanence is off-column");
                trap.Position = (int)CardPosition.FaceUpAttack;
                f.Link(trap, C.Assault * 16, true);
                Check(f.AI.OnSelectCard(new[] { summoner }, 1, 1, HintMsg.SpSummon, false).Single() == summoner,
                    "The summoned defender is outside Blackout's fixed targets");
                continue;
            }
            Check(answer == Array.IndexOf(answers, imperm), "Use mirrored Impermanence first to save both targets");
            imperm.Position = (int)CardPosition.FaceUpAttack;
            f.Link(imperm, 0, false);
            var moYe = f.Enemy.MonsterZone[0];
            Check(f.AI.OnSelectCard(new[] { moYe }, 1, 1, HintMsg.Disable, false).Single() == moYe,
                "Target Mo Ye to disable Blackout's column");
            f.Duel.CurrentChainInfo.Last().Targets.Add(moYe);
            Check(f.AI.OnSelectChain(new[] { trap }, new[] { C.Assault * 16 }, new[] { false }) == -1 &&
                !f.AI.HaveSelectedCards(), "Keep Assault set behind the pending mirrored Impermanence");
        }
    }

    private static void QixingColumn()
    {
        // Alternate opposing turn. Both traps were set before this turn.
        // With Qixing's Spell/Trap banish spent, it can survive as the
        // Impermanence target even though Blackout targets Chixiao.
        foreach (bool spent in new[] { true, false })
        foreach (bool reversed in new[] { false, true })
        {
            var f = DefensiveResponse(3);
            var hamon = f.Add(C.Hamon, CardLocation.MonsterZone);
            var martyr = f.Add(C.Martyr, CardLocation.MonsterZone, 1);
            var summoner = f.Add(C.Summoner, CardLocation.Grave);
            var called = f.Add(C.CalledByTheGrave, CardLocation.SpellZone);
            var imperm = f.Add(C.InfiniteImpermanence, CardLocation.SpellZone, 1);
            var trap = f.Add(C.Assault, CardLocation.SpellZone, 2);
            called.Position = imperm.Position = trap.Position = (int)CardPosition.FaceDownDefence;
            var uria = spent ? null : f.Hand(C.Uria);
            var chixiao = OpposingMonster(f, 69248256, 0);
            var qixing = OpposingMonster(f, Qixing, 1);
            var moYe = OpposingMonster(f, MoYe, 2);
            var copy = OpposingGrave(f, MoYe);
            f.Link(moYe, MoYe * 16, false);
            var answers = new[] { trap, imperm, called };
            if (reversed) Array.Reverse(answers);
            Check(f.AI.OnSelectChain(answers, answers.Select(c => c == trap ? C.Assault * 16 : 0).ToArray(),
                new bool[3]) == Array.IndexOf(answers, called), "Keep the mirrored trap set while answering Mo Ye");
            called.Position = (int)CardPosition.FaceUpAttack;
            f.Link(called, 0, false);
            Check(f.AI.OnSelectCard(new[] { copy }, 1, 1, HintMsg.Remove, false).Single() == copy,
                "Target the public copy before Qixing can respond");
            f.Duel.CurrentChainInfo.Last().Targets.Add(copy);
            if (spent)
            {
                f.Link(qixing, Qixing * 16 + 2, true);
                f.Move(called, CardLocation.Removed);
                f.Bot.LifePoints -= 1200;
                f.AI.OnChainSolved(3);
            }
            // Removing the Quick-Play Spell does not negate its effect.
            f.Duel.SolvingChainIndex = 2;
            f.Move(copy, CardLocation.Removed);
            if (!spent) f.Move(called, CardLocation.Grave);
            f.End(false, 2);
            typeof(ClientCard).GetProperty("Disabled").SetValue(moYe, 1, null);
            f.Duel.Phase = DuelPhase.BattleStart;
            f.AI.OnNewPhase();
            var blackout = OpenBlackout(f, hamon, martyr, chixiao);
            answers = answers.Where(c => c != called).ToArray();
            Check(f.AI.OnSelectChain(answers, answers.Select(c => c == trap ? C.Assault * 16 : 0).ToArray(),
                new bool[2]) == Array.IndexOf(answers, imperm), "Use set Impermanence opposite Blackout");
            imperm.Position = (int)CardPosition.FaceUpAttack;
            f.Link(imperm, 0, false);
            var targets = reversed ? new[] { qixing, chixiao } : new[] { chixiao, qixing };
            Check(f.AI.OnSelectCard(targets, 1, 1, HintMsg.Disable, false).Single() == qixing,
                "Target surviving Qixing, excluding the disabled Mo Ye");
            f.Duel.CurrentChainInfo.Last().Targets.Add(qixing);
            f.Duel.ChainTargets.Add(qixing);
            f.Duel.LastChainTargets.Clear();
            f.Duel.LastChainTargets.Add(qixing);
            if (spent)
            {
                Check(f.AI.OnSelectChain(new[] { trap }, new[] { C.Assault * 16 }, new[] { false }) == -1 &&
                    !f.AI.HaveSelectedCards(), "Keep Assault set behind live column protection for Hamon and Martyr");
                continue;
            }
            // A live third link will remove Impermanence before the column
            // effect can apply. Uria allows Assault to disable Blackout now.
            f.Link(qixing, Qixing * 16 + 2, false);
            ChainAssault(f, trap);
            var bodies = reversed ? new[] { uria, summoner } : new[] { summoner, uria };
            Check(f.AI.OnSelectCard(bodies, 1, 1, HintMsg.SpSummon, false).Single() == uria,
                "Summon Uria with Hamon when Qixing will remove Impermanence");
            f.Move(uria, CardLocation.MonsterZone, 2);
            uria.Position = (int)CardPosition.FaceUpDefence;
            f.Summoned(uria);
            var options = new[] { qixing, chixiao, blackout };
            if (reversed) Array.Reverse(options);
            Check(f.AI.OnSelectYesNo(C.Assault * 16 + 2) &&
                f.AI.OnSelectCard(options, 1, 1, HintMsg.Disable, false).Single() == blackout &&
                !f.AI.HaveSelectedCards(), "Disable Blackout directly before losing the column");
        }
    }

    private static void AssaultAfterHamon()
    {
        foreach (bool endangered in new[] { true, false })
        {
            var f = DefensiveResponse(3);
            var hamon = f.Add(C.Hamon, CardLocation.MonsterZone);
            var martyr = f.Add(C.Martyr, CardLocation.MonsterZone, 1);
            var summoner = f.Add(C.Summoner, CardLocation.Grave);
            var trap = f.Add(C.Assault, CardLocation.SpellZone, 2);
            trap.Position = (int)CardPosition.FaceDownDefence;
            var chixiao = OpposingMonster(f, 69248256, 0);
            var qixing = OpposingMonster(f, Qixing, 1);
            // Qixing can no longer banish another summoned defender.
            var engraver = f.Add(C.FiendsmithEngraver, CardLocation.MonsterZone, 2);
            f.Summoned(engraver);
            f.Link(qixing, Qixing * 16 + 1, true);
            f.Move(engraver, CardLocation.Removed);
            f.Bot.LifePoints -= 1200;
            f.End(false);
            f.Duel.Phase = DuelPhase.BattleStart;
            f.AI.OnNewPhase();
            var blackout = OpenBlackout(f, hamon, endangered ? trap : martyr, chixiao);
            if (endangered)
            {
                ChainAssault(f, trap);
                Check(f.AI.OnSelectCard(new[] { summoner }, 1, 1, HintMsg.SpSummon, false).Single() == summoner,
                    "Spend endangered Assault on its only available defender");
                continue;
            }
            Check(f.AI.OnSelectChain(new[] { trap }, new[] { C.Assault * 16 }, new[] { false }) == -1 &&
                !f.AI.HaveSelectedCards(), "Wait until Blackout destroys both Hamon and Martyr");
            f.Duel.SolvingChainIndex = 1;
            foreach (var card in new[] { hamon, martyr, chixiao, blackout }) f.Move(card, CardLocation.Grave);
            f.End(false);
            Check(f.AI.OnSelectEffectYn(hamon, C.Hamon * 16 + 2), "Take Hamon's protection before the revival");
            f.Link(hamon, C.Hamon * 16 + 2, true);
            f.End(false);
            Check(f.AI.OnSelectChain(new[] { trap }, new[] { C.Assault * 16 }, new[] { false }) == 0,
                "Release the hold when Hamon becomes available");
            trap.Position = (int)CardPosition.FaceUpAttack;
            f.Link(trap, C.Assault * 16, true);
            Check(f.AI.OnSelectCard(new[] { summoner, martyr, hamon }, 1, 1, HintMsg.SpSummon, false).Single() == hamon &&
                !f.AI.HaveSelectedCards(), "Revive Hamon over Summoner and Martyr after Blackout");
        }
    }

    private static void PendingHamonProtection()
    {
        foreach (bool monsterSpent in new[] { false, true })
        foreach (int life in new[] { 1000, 1200 })
        {
            var f = DefensiveResponse(3);
            var qixing = OpposingMonster(f, Qixing, 1);
            if (monsterSpent)
            {
                var previous = f.Add(C.FiendsmithEngraver, CardLocation.MonsterZone);
                f.Summoned(previous);
                f.Link(qixing, Qixing * 16 + 1, true);
                f.Move(previous, CardLocation.Removed);
                f.End(false);
            }
            // Immediately after Blackout resolved. Qixing's Spell/Trap
            // banish can resolve above Hamon's protection in this chain.
            f.Duel.Phase = DuelPhase.BattleStart;
            f.AI.OnNewPhase();
            f.Bot.LifePoints = life;
            OpposingGrave(f, 69248256);
            OpposingGrave(f, Blackout);
            var hamon = f.Add(C.Hamon, CardLocation.Grave);
            var martyr = f.Add(C.Martyr, CardLocation.Grave);
            var summoner = f.Add(C.Summoner, CardLocation.Grave);
            var trap = f.Add(C.Assault, CardLocation.SpellZone, 2);
            trap.Position = (int)CardPosition.FaceDownDefence;
            Check(f.AI.OnSelectEffectYn(hamon, C.Hamon * 16 + 2), "Activate Hamon's shield at " + life + " LP");
            f.Link(hamon, C.Hamon * 16 + 2, false);
            Func<int> answer = () => f.AI.OnSelectChain(new[] { trap }, new[] { C.Assault * 16 }, new[] { false });
            Check(answer() == -1 && !f.AI.HaveSelectedCards(),
                "Do not expose Assault to lethal burn before Hamon's shield resolves at " + life + " LP");
            f.End(false);
            if (!monsterSpent) continue;
            Check(answer() == 0, "Allow Assault after damage protection with Qixing's monster banish spent");
            trap.Position = (int)CardPosition.FaceUpAttack;
            f.Link(trap, C.Assault * 16, true);
            var targets = life == 1000 ? new[] { summoner, martyr, hamon } : new[] { hamon, martyr, summoner };
            Check(f.AI.OnSelectCard(targets, 1, 1, HintMsg.SpSummon, false).Single() == hamon &&
                hamon.Defense == 4000 && !f.AI.HaveSelectedCards(), "Recover the 4000 DEF Hamon safely");
        }
    }

    private static void SpendQixingSpell(Fixture f, ClientCard qixing)
    {
        var called = f.Add(C.CalledByTheGrave, CardLocation.SpellZone);
        var target = OpposingGrave(f, MoYe);
        f.Link(called, 0, false);
        f.Duel.CurrentChainInfo.Last().Targets.Add(target);
        f.Link(qixing, Qixing * 16 + 2, true);
        f.Move(called, CardLocation.Removed);
        f.AI.OnChainSolved(2);
        f.Duel.SolvingChainIndex = 1;
        f.Move(target, CardLocation.Removed);
        f.End(false, 1);
    }

    private static void HamonBelowDraw()
    {
        // A synthetic opponent uses Reckless Greed (outside the stock
        // Swordsoul list) between Hamon's trigger and our response window.
        foreach (string state in new[] { "live", "reversed", "1201", "spell spent",
            "defender 1200", "defender 1201", "defender spell spent" })
        {
            var f = DefensiveResponse(5);
            var qixing = OpposingMonster(f, Qixing, 4);
            if (state.EndsWith("spell spent")) SpendQixingSpell(f, qixing);
            if (state.StartsWith("defender"))
                f.Add(C.Martyr, CardLocation.MonsterZone, 3).Position = (int)CardPosition.FaceUpDefence;
            f.Bot.LifePoints = state.EndsWith("1201") ? 1201 : 1200;
            f.Duel.Phase = DuelPhase.BattleStart;
            f.AI.OnNewPhase();
            var hamon = f.Add(C.Hamon, CardLocation.Grave);
            var martyr = f.Add(C.Martyr, CardLocation.Grave);
            var traps = new[] { f.Add(C.Assault, CardLocation.SpellZone, 3), f.Add(C.Assault, CardLocation.SpellZone, 1) };
            foreach (var trap in traps) trap.Position = (int)CardPosition.FaceDownDefence;
            if (state == "reversed") Array.Reverse(traps);
            f.Link(hamon, C.Hamon * 16 + 2, false);
            var draw = Card(37576645, CardLocation.SpellZone, 1);
            ReadStats(draw);
            draw.Sequence = 2;
            f.Enemy.SpellZone[2] = draw;
            f.Link(draw, 0, false);
            Func<int> answer = () => f.AI.OnSelectChain(traps, new[] { C.Assault * 16, C.Assault * 16 }, new bool[2]);
            // Only the Spell/Trap banish can resolve above the shield.
            // The summon banish would trigger on the following chain.
            bool hold = state == "live" || state == "reversed" || state == "defender 1200";
            int choice = answer();
            Check((hold ? choice == -1 : choice >= 0 && choice < traps.Length) && !f.AI.HaveSelectedCards(),
                "Check the pending Hamon beneath Reckless Greed before exposing Assault (" + state + ")");
            if (!hold) continue;
            f.Duel.SolvingChainIndex = 2;
            f.AI.OnChainSolved(2);
            f.Duel.SolvingChainIndex = 1;
            f.Move(draw, CardLocation.Grave);
            f.End(false, 1);
            choice = answer();
            Check(choice >= 0 && choice < traps.Length, "Release the hold after Hamon's protection resolves");
            traps[choice].Position = (int)CardPosition.FaceUpAttack;
            f.Link(traps[choice], C.Assault * 16, true);
            var options = state == "reversed" ? new[] { hamon, martyr } : new[] { martyr, hamon };
            Check(f.AI.OnSelectCard(options, 1, 1, HintMsg.SpSummon, false).Single() == hamon &&
                !f.AI.HaveSelectedCards(), "Select the offered Hamon after the intervening chain ends");
        }
    }

    private static void QixingDefender()
    {
        foreach (string state in new[] { "Martyr", "safe", "attack position", "second attacker",
            "monster spent", "spell spent", "one burn safe", "Raviel", "Raviel reversed" })
        {
            var f = DefensiveResponse(5);
            var qixing = OpposingMonster(f, Qixing, 4);
            if (state == "second attacker") OpposingMonster(f, 69248256, 1);
            if (state == "monster spent")
            {
                var previous = f.Add(C.FiendsmithEngraver, CardLocation.MonsterZone);
                f.Summoned(previous);
                f.Link(qixing, Qixing * 16 + 1, true);
                f.Move(previous, CardLocation.Removed);
                f.End(false);
            }
            if (state == "spell spent" || state == "one burn safe") SpendQixingSpell(f, qixing);
            f.Bot.LifePoints = state == "safe" ? 2401 : state == "spell spent" ? 1200 :
                state == "one burn safe" ? 1201 : 2400;
            bool pair = state.StartsWith("Raviel");
            var defender = f.Add(pair ? C.Raviel : C.Martyr, CardLocation.MonsterZone, 3);
            if (state != "attack position") defender.Position = (int)CardPosition.FaceUpDefence;
            var hamon = f.Add(C.Hamon, CardLocation.Grave);
            var summoner = pair ? f.Add(C.Summoner, CardLocation.Grave) : null;
            var trap = f.Add(C.Assault, CardLocation.SpellZone, 3);
            trap.Position = (int)CardPosition.FaceDownDefence;
            f.Duel.Phase = DuelPhase.BattleStart;
            f.AI.OnNewPhase();
            Func<int> answer = () => f.AI.OnSelectChain(new[] { trap }, new[] { C.Assault * 16 }, new[] { false });
            bool hold = state == "Martyr" || state == "spell spent";
            Check(answer() == (hold ? -1 : 0) && !f.AI.HaveSelectedCards(),
                "Compare Qixing's burns with a single defender (" + state + ", " + f.Bot.LifePoints + " LP)");
            if (hold)
            {
                f.Duel.Phase = DuelPhase.BattleStep;
                f.AI.OnNewPhase();
                f.Enemy.BattlingMonster = qixing;
                f.Bot.BattlingMonster = defender;
                f.Bot.UnderAttack = true;
                f.AI.OnAttack();
                Check(answer() == -1 && !f.AI.HaveSelectedCards(), "Keep the trap set while Martyr blocks Qixing");
            }
            if (!pair) continue;
            // Qixing can remove the Normal Trap, but it still resolves.
            // Two Level 10s can disable Qixing before its summon trigger.
            trap.Position = (int)CardPosition.FaceUpAttack;
            f.Link(trap, C.Assault * 16, false);
            f.Link(qixing, Qixing * 16 + 2, true);
            f.Move(trap, CardLocation.Removed);
            f.Bot.LifePoints -= 1200;
            f.AI.OnChainSolved(2);
            f.Duel.SolvingChainIndex = 1;
            var options = state == "Raviel" ? new[] { summoner, hamon } : new[] { hamon, summoner };
            Check(f.AI.OnSelectCard(options, 1, 1, HintMsg.SpSummon, false).Single() == hamon,
                "Revive Hamon beside Raviel despite the trap's banishment");
            f.Move(hamon, CardLocation.MonsterZone);
            hamon.Position = (int)CardPosition.FaceUpDefence;
            f.Summoned(hamon);
            Check(f.AI.OnSelectYesNo(C.Assault * 16 + 2) &&
                f.AI.OnSelectCard(new[] { qixing }, 1, 1, HintMsg.Disable, false).Single() == qixing &&
                !f.AI.HaveSelectedCards(), "Disable Qixing with both Level 10s before the delayed burn");
        }
    }

    private static void BlackoutDisable()
    {
        foreach (bool reversed in new[] { false, true })
        {
            var f = DefensiveResponse(4);
            var hamon = f.Add(C.Hamon, CardLocation.MonsterZone);
            var caesar = f.Add(C.DDDWaveHighKingCaesar, CardLocation.MonsterZone, 1);
            var trap = f.Add(C.Assault, CardLocation.SpellZone);
            trap.Position = (int)CardPosition.FaceDownDefence;
            var raviel = f.Add(C.Raviel, CardLocation.Grave);
            var blackout = OpenBlackout(f, hamon, caesar);
            ChainAssault(f, trap);
            Check(f.AI.OnSelectCard(new[] { raviel }, 1, 1, HintMsg.SpSummon, false).Single() == raviel,
                "Revive the second original Level 10 before the optional disable");
            f.Move(raviel, CardLocation.MonsterZone, 2);
            raviel.Position = (int)CardPosition.FaceUpDefence;
            f.Summoned(raviel);
            Check(f.AI.OnSelectYesNo(C.Assault * 16 + 2), "Take Combined Assault's optional disable");
            var offers = new[] { f.Enemy.MonsterZone[0], blackout };
            if (reversed) Array.Reverse(offers);
            Check(f.AI.OnSelectCard(offers, 1, 1, HintMsg.Disable, false).Single() == blackout,
                "Negate the pending Blackout to save both Hamon and Caesar");
        }
    }

    private static void BlackoutImmunity()
    {
        foreach (bool revived in new[] { false, true })
        {
            var f = DefensiveResponse(3, false);
            var paradise = f.Add(C.Paradise, CardLocation.SpellZone, 5);
            f.Link(paradise, C.Paradise * 16, true);
            for (int i = 0; i < 3; i++) f.Add(C.Thunderclap, CardLocation.Grave);
            var summoner = f.Add(C.Summoner, CardLocation.MonsterZone);
            f.Summoned(summoner);
            f.End(false);
            if (revived)
            {
                // Route 01 steps 18 and 22. Quartet brings back the same
                // Summoner, but Paradise no longer protects it.
                f.Move(summoner, CardLocation.Grave);
                var sequence = f.Add(C.FiendsmithsSequence, CardLocation.Grave);
                var quartet = f.Add(C.Quartet, CardLocation.MonsterZone, 5);
                f.Link(quartet, C.Quartet * 16, true);
                f.Move(summoner, CardLocation.MonsterZone);
                f.Move(sequence, CardLocation.MonsterZone, 2);
                f.Summoned(summoner, sequence);
                f.End(false);
            }
            f.Add(C.Martyr, CardLocation.MonsterZone, 1);
            var trap = f.Add(C.Assault, CardLocation.SpellZone);
            trap.Position = (int)CardPosition.FaceDownDefence;
            var raviel = f.Add(C.Raviel, CardLocation.Grave);
            var hamon = f.Add(C.Hamon, CardLocation.Grave);
            f.Duel.Turn++;
            f.Duel.Player = 1;
            f.AI.OnNewTurn();
            f.AI.OnNewPhase();
            OpposingMonster(f, 56495147, 1);
            OpposingMonster(f, 93490856, 2);
            OpenBlackout(f, summoner, paradise);
            ChainAssault(f, trap);
            var chosen = f.AI.OnSelectCard(new[] { raviel, hamon }, 1, 1, HintMsg.SpSummon, false).Single();
            Check(chosen == (revived ? hamon : raviel), revived ?
                "A Summoner revived by Quartet is vulnerable to Blackout" :
                "Count the surviving Paradise-protected Summoner across turns");
        }
    }

    private static void BlackoutColumn()
    {
        foreach (int index in new[] { -1, 0, 1 })
        {
            var f = DefensiveResponse(3, false);
            var summoner = f.Add(C.Summoner, CardLocation.MonsterZone);
            var caesar = f.Add(C.DDDWaveHighKingCaesar, CardLocation.MonsterZone, 1);
            var wrong = f.Add(C.InfiniteImpermanence, CardLocation.SpellZone, 2);
            var offers = new[] { wrong };
            if (index >= 0)
            {
                var matching = f.Add(C.InfiniteImpermanence, CardLocation.SpellZone, 1);
                offers = new[] { matching, wrong };
                if (index == 1) Array.Reverse(offers);
            }
            foreach (var card in offers) card.Position = (int)CardPosition.FaceDownDefence;
            OpenBlackout(f, summoner, caesar);
            int choice = f.AI.OnSelectChain(offers, new int[offers.Length], new bool[offers.Length]);
            Check(choice == index, index < 0 ? "Keep the off-column Impermanence against Blackout" :
                "Use the set Impermanence opposite Blackout (selected index " + choice + ")");
            if (choice >= 0)
            {
                var moYe = f.Enemy.MonsterZone[0];
                Check(f.AI.OnSelectCard(new[] { moYe }, 1, 1, HintMsg.Disable, false).Single() == moYe,
                    "Target the face-up effect monster for Impermanence");
            }
            Check(!f.AI.HaveSelectedCards(), "No lingering target after the Impermanence decision");
        }
    }

    private static void BlackoutRequiem()
    {
        foreach (bool exhausted in new[] { false, true })
        {
            var f = DefensiveResponse(3, false);
            var requiem = f.Add(C.FiendsmithsRequiem, CardLocation.MonsterZone, 5);
            var other = f.Add(C.Martyr, CardLocation.MonsterZone);
            if (exhausted)
                for (int i = 0; i < 2; i++) f.Add(C.LacrimaTheCrimsonTears, CardLocation.Grave);
            OpenBlackout(f, requiem, other);
            int desc = C.FiendsmithsRequiem * 16;
            int choice = f.AI.OnSelectChain(new[] { requiem }, new[] { desc }, new[] { false });
            Check(choice == 0, exhausted ? "Tribute targeted Requiem with both Crimson copies spent" :
                "Keep Requiem's normal response when Crimson remains in the deck");
            f.Link(requiem, desc, false);
            f.Move(requiem, CardLocation.Grave);
            f.Duel.SolvingChainIndex = 2;
            var engraver = Card(C.FiendsmithEngraver, CardLocation.Deck, 0);
            var crimson = Card(C.LacrimaTheCrimsonTears, CardLocation.Deck, 0);
            var offers = exhausted ? new[] { engraver } : new[] { engraver, crimson };
            Check(f.AI.OnSelectCard(offers, 1, 1, HintMsg.SpSummon, false).Single() ==
                (exhausted ? engraver : crimson), "Resolve Requiem from the actual remaining Fiendsmith offers");
        }
    }

    private static void BlackoutRaviel()
    {
        foreach (int life in new[] { 5001, 4500, 5000 })
        {
            var f = DefensiveResponse(3, false);
            f.Enemy.LifePoints = life;
            f.Duel.MainPhase = new MainPhase { CanBattlePhase = true };
            var raviel = f.Add(C.Raviel, CardLocation.MonsterZone);
            var spare = f.Add(C.Martyr, CardLocation.MonsterZone, 1);
            spare.Position = (int)CardPosition.FaceUpDefence;
            var first = f.Add(C.Martyr, CardLocation.MonsterZone, 2);
            var second = f.Add(C.Martyr, CardLocation.MonsterZone, 3);
            OpenBlackout(f, first, second);
            int choice = f.AI.OnSelectChain(new[] { raviel }, new[] { C.Raviel * 16 + 1 }, new[] { false });
            Check(choice == (life > 5000 ? -1 : 0), "Check Raviel's single-Wyrm lethal at " + life + " LP");
            if (choice < 0) continue;
            var cards = new[] { spare, second, first };
            if (life == 5000) Array.Reverse(cards);
            var paid = f.AI.OnSelectCard(cards, 2, 2, HintMsg.Release, false);
            Check(paid.Count == 2 && paid.Contains(first) && paid.Contains(second),
                "Pay only the two targeted Martyr instances");
        }
    }

    private static void BaronneAssault()
    {
        // Master Duel Meta #11. Baronne's negate does not refresh on a new turn.
        foreach (string state in new[] { "live", "returned", "spare", "spent", "reversed" })
        {
            var f = DefensiveResponse(2);
            var baronne = f.Add(C.Baronne, CardLocation.MonsterZone);
            if (state != "live" && state != "spare")
            {
                f.Link(Card(C.Raigeki, CardLocation.SpellZone, 1), 0, false);
                f.Link(baronne, C.Baronne * 16 + 1, true);
                f.End(false);
                if (state == "returned")
                {
                    f.Move(baronne, CardLocation.Grave);
                    f.Move(baronne, CardLocation.MonsterZone);
                    f.Summoned(baronne);
                }
            }
            f.Duel.Turn = 4;
            f.AI.OnNewTurn();
            f.AI.OnNewPhase();
            OpposingMonster(f, MoYe, 0);
            var hamon = f.Add(C.Hamon, CardLocation.MonsterZone, 1);
            var raviel = f.Add(C.Raviel, CardLocation.MonsterZone, 2);
            var trap = f.Add(C.Assault, CardLocation.Grave);
            var offers = new List<ClientCard> { baronne, hamon, raviel };
            if (state == "spare") offers.Add(f.Hand(C.Uria));
            if (state == "reversed") offers.Reverse();
            int desc = C.Assault * 16 + 1;
            bool use = state != "live" && state != "returned";
            Check(f.AI.OnSelectEffectYn(trap, desc) == use, "Assess graveyard Assault with Baronne " + state);
            if (!use) continue;
            f.Link(trap, desc, true);
            f.Move(trap, CardLocation.Removed);
            var chaos = f.Extra(C.Chaos);
            Check(f.AI.OnSelectCard(new[] { chaos }, 1, 1, HintMsg.SpSummon, false).Single() == chaos,
                "Select Chaos after paying the Assault banish cost");
            var paid = f.AI.OnSelectCard(offers, 3, 3, HintMsg.FusionMaterial, false);
            Check(paid.Distinct().Count() == 3 && paid.All(offers.Contains) &&
                paid.Contains(baronne) == (state != "spare"), "Use spent Baronne and preserve a live negate");
        }
    }

    private static void EngraverPayment()
    {
        // Inspect both simulated outcomes of the same legal offer. A negated
        // Engraver revival has no server summon to expose a refunded model cost.
        var f = new Fixture();
        f.Add(C.FiendsmithEngraver, CardLocation.Grave);
        f.Add(C.FiendsmithsSequence, CardLocation.Grave);
        var type = typeof(SacredBeastFiendsmithExecutor);
        var source = type.GetMethod("Observe", BindingFlags.NonPublic | BindingFlags.Instance)
            .Invoke(f.AI.Executor, null);
        const BindingFlags model = BindingFlags.NonPublic | BindingFlags.Static;
        var moves = (System.Collections.IEnumerable)type.GetMethod("ExtraMoves", model)
            .Invoke(null, new[] { source });
        var action = moves.Cast<object>().Single();
        var position = source.GetType();
        var grave = position.GetField("Grave");
        var extra = position.GetField("Extra");
        foreach (bool negated in new[] { false, true })
        {
            var result = type.GetMethod("Advance", model).Invoke(null, new object[] { source, action, negated });
            var remaining = (List<int>)grave.GetValue(result);
            var returned = (List<int>)extra.GetValue(result);
            bool summoned = (bool)position.GetMethod("Has").Invoke(result, new object[] { C.FiendsmithEngraver });
            Check(returned.Contains(C.FiendsmithsSequence) && !remaining.Contains(C.FiendsmithsSequence) &&
                remaining.Contains(C.FiendsmithEngraver) == negated && summoned != negated,
                negated ? "Negated Engraver still paid Sequence and remains in the graveyard" :
                    "Engraver returned Sequence and revived on successful resolution");
            Check(((List<int>)grave.GetValue(source)).Count == 2 &&
                !((List<int>)extra.GetValue(source)).Contains(C.FiendsmithsSequence),
                "Simulated payment preserves the original resource snapshot");
        }
    }

    private static void CaesarPayment(bool lethal)
    {
        // Released returns Requiem and Crimson for Lacrima, then Sequence for Engraver.
        // Without another LIGHT Fiend in the graveyard, detaching Lacrima first loses its trigger.
        foreach (bool reversed in new[] { false, true })
        {
            var f = DefensiveResponse(2);
            var moYe = OpposingMonster(f, MoYe, 0);
            var caesar = f.Add(C.DDDWaveHighKingCaesar, CardLocation.MonsterZone);
            var fusion = f.Add(C.FiendsmithsLacrima, CardLocation.Overlay);
            var engraver = f.Add(C.FiendsmithEngraver, CardLocation.Overlay);
            if (lethal)
            {
                f.Enemy.LifePoints = 1200;
                f.Add(C.FiendsmithsSequence, CardLocation.Grave);
            }
            var offers = new[] { fusion, engraver };
            if (reversed) Array.Reverse(offers);
            foreach (var card in offers)
            {
                caesar.RawOverlays.Add(card.RawId);
                card.OwnTargets.Add(caesar);
            }
            f.Link(moYe, MoYe * 16, false);
            int desc = C.DDDWaveHighKingCaesar * 16;
            Check(f.AI.OnSelectChain(new[] { caesar }, new[] { desc }, new[] { false }) == 0,
                "Answer Mo Ye's token effect with Caesar");
            if (reversed) f.Link(caesar, desc, false);
            var paid = f.AI.OnSelectCard(offers, 1, 1, reversed ? HintMsg.RemoveXyz : 0, false).Single();
            Check(paid == (lethal ? fusion : engraver) && !f.AI.HaveSelectedCards(),
                (lethal ? "Detach Lacrima for lethal with Sequence available" :
                    "Detach Engraver to fund Lacrima's later damage") + " (paid " + paid.Name + ")");
        }
    }

    private static void CaesarSetup() { CaesarPayment(false); }
    private static void CaesarLethal() { CaesarPayment(true); }

    private static void OtherDetach()
    {
        var f = DefensiveResponse(2);
        f.Add(C.DDDWaveHighKingCaesar, CardLocation.MonsterZone);
        var host = f.Add(C.Varudras, CardLocation.MonsterZone, 1);
        var cards = new[] { Card(C.Uria, CardLocation.Overlay, 0), Card(C.Raviel, CardLocation.Overlay, 0) };
        foreach (var card in cards)
        {
            host.RawOverlays.Add(card.RawId);
            card.OwnTargets.Add(host);
        }
        Check(f.AI.Executor.OnSelectCard(cards, 1, 1, HintMsg.RemoveXyz, false) == null,
            "Caesar leaves another Xyz monster's detach prompt untouched");
    }

    private static void LacrimaDamageCost()
    {
        foreach (bool reversed in new[] { false, true })
        {
            var f = DefensiveResponse(2);
            var fusion = f.Add(C.FiendsmithsLacrima, CardLocation.Grave);
            var engraver = f.Add(C.FiendsmithEngraver, CardLocation.Grave);
            var sequence = f.Add(C.FiendsmithsSequence, CardLocation.Grave);
            int desc = C.FiendsmithsLacrima * 16 + 1;
            Check(f.AI.OnSelectChain(new[] { fusion }, new[] { desc }, new[] { false }) == 0,
                "Use Lacrima's delayed damage trigger after Caesar detaches it");
            var costs = new[] { engraver, sequence };
            if (reversed)
            {
                f.Link(fusion, desc, false);
                Array.Reverse(costs);
            }
            var paid = f.AI.OnSelectCard(costs, 1, 1, HintMsg.ToDeck, false).Single();
            Check(paid == sequence && !f.AI.HaveSelectedCards(),
                "Return Sequence for damage and retain Engraver (paid " + paid.Name + ")");
            if (!reversed) f.Link(fusion, desc, false);
            f.Move(paid, CardLocation.Extra);
            f.End(true);
            f.Duel.Turn++;
            f.Duel.Player = 0;
            f.AI.OnNewTurn();
            f.AI.OnNewPhase();
            Check(f.Bot.Graveyard.Contains(engraver) && !f.Bot.Graveyard.Contains(sequence) &&
                f.AI.Executor.OnSelectCard(new[] { engraver, fusion }, 1, 1, HintMsg.ToDeck, false) == null,
                "Keep the cost spent after negation and release the damage prompt next turn");
        }
    }

    private static Fixture CaesarResponse(int attackers, int tributes)
    {
        var f = OpponentBattle(attackers, 8000);
        f.Add(C.DDDWaveHighKingCaesar, CardLocation.MonsterZone).RawOverlays.Add(C.FiendsmithEngraver);
        for (int i = 1; i <= tributes; i++) f.Add(C.Martyr, CardLocation.MonsterZone, i);
        return f;
    }

    private static void CaesarWithTributes()
    {
        var f = CaesarResponse(2, 2);
        var offers = ThreeBeasts(f);
        ResolveAssault(f, offers, 0, "Take the live Raviel wipe when Uria has no Spell or Trap to remove");
        var raviel = offers[0];
        f.Bot.Graveyard.Remove(raviel);
        raviel.Location = CardLocation.MonsterZone;
        raviel.Sequence = 3;
        raviel.Position = (int)CardPosition.FaceUpDefence;
        f.Bot.MonsterZone[3] = raviel;
        f.AI.OnMove(raviel, 0, (int)CardLocation.Grave, 0, (int)CardLocation.MonsterZone);
        f.End(false);
        Check(f.AI.OnSelectEffectYn(raviel, C.Raviel * 16 + 1),
            "Use the newly revived Raviel while two opponents remain");
        var tributes = new[] { f.Bot.MonsterZone[2], f.Bot.MonsterZone[1] };
        var chosen = f.AI.OnSelectCard(tributes, 2, 2, HintMsg.Release, false);
        Check(chosen.Distinct().Count() == 2 && chosen.All(tributes.Contains),
            "Pay exactly the two offered Martyrs without spending Caesar");
    }

    private static void CaesarWithoutHamon()
    {
        foreach (bool reversed in new[] { false, true })
        {
            var f = CaesarResponse(1, 0);
            f.Add(C.InfiniteImpermanence, CardLocation.Grave);
            f.Add(C.Assault, CardLocation.Grave);
            var offers = new[] { f.Hand(C.Raviel), f.Add(C.Uria, CardLocation.Grave),
                f.Add(C.Raviel, CardLocation.Grave) };
            if (reversed) Array.Reverse(offers);
            ResolveAssault(f, offers, reversed ? 0 : 2,
                "Preserve the hand copy and take 4000 DEF over a weak targetless Uria");
        }
    }

    private static void CaesarDuplicateHamon()
    {
        foreach (bool reversed in new[] { false, true })
        {
            var f = CaesarResponse(1, 1);
            var offers = new[] { f.Hand(C.Hamon), f.Add(C.Raviel, CardLocation.Grave),
                f.Add(C.Uria, CardLocation.Grave), f.Add(C.Hamon, CardLocation.Grave) };
            if (reversed) Array.Reverse(offers);
            ResolveAssault(f, offers, reversed ? 0 : 3,
                "Keep protective Hamon and preserve its hand copy with one live tribute");
        }
    }

    private static void CaesarAlternatives()
    {
        var f = CaesarResponse(2, 2);
        f.Enemy.SpellZone[5] = Card(57554544, CardLocation.SpellZone, 1);
        ResolveAssault(f, ThreeBeasts(f), 2, "Keep Uria when a Field Spell remains a live target");
        f = CaesarResponse(1, 0);
        f.Enemy.SpellZone[0] = new ClientCard(0, CardLocation.SpellZone, 0,
            (int)CardPosition.FaceDownDefence) { Controller = 1 };
        ResolveAssault(f, new[] { f.Add(C.Uria, CardLocation.Grave), f.Hand(C.Raviel) },
            0, "A set backrow card can be removed without knowing its identity");
        f = CaesarResponse(1, 0);
        for (int i = 0; i < 3; i++) f.Add(C.InfiniteImpermanence, CardLocation.Grave);
        f.Add(C.Assault, CardLocation.Grave);
        ResolveAssault(f, new[] { f.Hand(C.Raviel), f.Add(C.Uria, CardLocation.Grave) },
            1, "Preserve Uria with enough Traps for a strong defense");
        f = CaesarResponse(1, 1);
        ResolveAssault(f, new[] { f.Hand(C.Hamon), f.Add(C.Raviel, CardLocation.Grave) },
            0, "An absent Uria offer cannot displace the protective Hamon");
        f = CaesarResponse(2, 1);
        ResolveAssault(f, ThreeBeasts(f), 1, "Caesar is not a second tribute for Raviel");
    }

    private static void HandRavielFirst()
    {
        var f = DefensiveResponse(2);
        ResolveAssault(f, new[] {
            f.Hand(C.Raviel), f.Add(C.Raviel, CardLocation.Grave), f.Add(C.Uria, CardLocation.Grave)
        }, 1, "Revive the grave copy of Raviel before spending the hand copy");
    }

    private static void GraveRavielFirst()
    {
        var f = DefensiveResponse(2);
        ResolveAssault(f, new[] {
            f.Add(C.Uria, CardLocation.Grave), f.Add(C.Raviel, CardLocation.Grave), f.Hand(C.Raviel)
        }, 1, "Keep the grave copy of Raviel first even if the offer is reversed");
    }

    private static void HandOnlyRaviel()
    {
        var f = DefensiveResponse(2);
        ResolveAssault(f, new[] { f.Add(C.Uria, CardLocation.Grave), f.Hand(C.Raviel) },
            1, "Keep the Raviel preference when only one copy in hand is offered");
    }

    private static void PendingTribute()
    {
        foreach (bool negated in new[] { false, true })
        {
            var f = DefensiveResponse(2);
            f.Add(C.Martyr, CardLocation.MonsterZone);
            var summoner = f.Add(C.Summoner, CardLocation.Removed);
            f.Link(summoner, C.Summoner * 16 + 1, false);
            if (negated) f.Duel.NegatedChainIndexList.Add(1);
            ResolveAssault(f, ThreeBeasts(f), negated ? 1 : 0, "Count a pending Summoner only while live");
        }
    }

    private static void ExactOffer()
    {
        var f = new Fixture();
        var hamon = f.Hand(C.Hamon);
        var wrong = new MainPhase();
        Fixture.Offer(wrong, hamon, C.Hamon * 16 + 1);
        Check(f.Select(wrong) == null && !f.AI.HaveSelectedCards(),
            "A damage-effect description cannot activate a hand search");
        var right = new MainPhase();
        Fixture.Offer(right, hamon, C.Hamon * 16);
        Check(f.Select(right) == hamon, "A rejected description did not consume the live search");
    }


    private static void CheckPlans()
    {
        int failures = 0;
        foreach (var test in new Action[]
        {
            RankTenLines, LinkPlacement, ReleasedBeforeLinks, RecoverSummoner,
              ProtectMartyr, PreserveLinkColumns, InterruptedStarters, SearchLock, ParadiseLines,
            PreserveCrimson, PaidSummoner, NegatedCardOrEffect, ExactOffer,
              HamonEmergency, RavielCost, GraveAssault, ColossusTribute, MartyrRecovery, ParadiseAfterSearch,
              HamonBattleDamage, IslandEffects, NegatedIslandWithAttacker, TrackedIsland,
              LethalBattle, RemoveBlocker, ActualReplay, EmptyMaterial,
              ExposedMartyr, OpposingReleased, OpposingHeavyPolymerization, AssaultControls, PendingTribute,
              HandRavielFirst, GraveRavielFirst, HandOnlyRaviel,
              CaesarWithTributes, CaesarWithoutHamon, CaesarDuplicateHamon, CaesarAlternatives,
              CaesarSetup, CaesarLethal, LacrimaDamageCost, BlackoutTributes, BlackoutDisable,
              BlackoutColumn, BlackoutRequiem, BlackoutImmunity, EngraverPayment,
              BlackoutRaviel, BaronneAssault, OtherDetach, StopBaronneRevival, BaronneRevivalControls,
              ReserveAssault, AssaultAfterBlackout, MirroredAssault, MoYeToken, MoYeTokenControls,
              QixingAfterBlackout, QixingControls, UriaBeforeQixing, UriaBeforeQixingControls,
              QixingColumn, AssaultAfterHamon, PendingHamonProtection, HamonBelowDraw, QixingDefender
        })
        {
            try { test(); }
            catch (Exception ex)
            {
                Console.WriteLine("FAIL " + test.Method.Name + " " + ex);
                failures++;
            }
        }
        if (failures != 0) throw new Exception("Failed groups: " + failures);
    }


    public static void Main(string[] args)
    {
        Config.Load(new string[0]);
        NamedCardsManager.Init(args.Single());
        var duel = new Duel { Turn = 2, Player = 1, Phase = DuelPhase.Main1 };
        duel.Fields[0].Init(40, 0, 0);
        duel.Fields[1].Init(40, 0, 1);
        var ai = new GameAI(new GameClient(new WindBotInfo { Chat = false }), duel);
        ai.Executor = new SacredBeastFiendsmithExecutor(ai, duel);
        ai.OnNewTurn();
        ai.OnNewPhase();
        var fallen = Card(C.Varudras, CardLocation.Grave, 0);
        int description = C.Varudras * 16;
        Check(!ai.OnSelectEffectYn(fallen, description + 2), "Decline destruction on an empty opposing field");
        Check(!ai.Executor.OnSelectYesNo(description + 3), "Keep material when only friendly cards remain");
        var enemy = Card(C.Paradise, CardLocation.SpellZone, 1);
        duel.AddCard(enemy.Location, enemy, 1, 0, enemy.Position, enemy.Id);
        Check(ai.OnSelectEffectYn(fallen, description + 2), "Use the destruction trigger on the opposing turn");
        Check(ai.Executor.OnSelectYesNo(description + 3), "Detach to remove an opposing spell");

        var boss = Card(C.Varudras, CardLocation.MonsterZone, 0);
        duel.AddCard(boss.Location, boss, 0, 0, boss.Position, boss.Id);
        ai.OnChaining(boss, 0);
        duel.LastChainPlayer = 0;
        duel.CurrentChain.Add(boss);
        duel.CurrentChainInfo.Add(new ChainInfo(boss, 0, description + 1));
        duel.SolvingChainIndex = 1;
        foreach (var offered in new[] { new[] { boss, enemy }, new[] { enemy, boss } })
        {
            Check(ai.OnSelectCard(offered.ToList(), 1, 1, 0, false).Single() == enemy,
                "Choose the opposing spell without a hint in either offer order");
        }
        var material = Card(C.Uria, CardLocation.Overlay, 0);
        Check(ai.OnSelectCard(new[] { material }.ToList(), 1, 1, 0, false).Single() == material,
            "Leave the detach prompt alone");

        foreach (int id in new[] { C.HarpiesFeatherDuster, 58570206 })
        {
            var spell = Card(id, CardLocation.SpellZone, 1);
            duel.Fields[1].SpellZone[0] = spell;
            duel.CurrentChainInfo.Clear();
            duel.CurrentChainInfo.Add(new ChainInfo(spell, 1, 0));
            duel.CurrentChainInfo.Add(new ChainInfo(boss, 0, description + 1));
            duel.SolvingChainIndex = 2;
            Check(!ai.Executor.OnSelectYesNo(description + 3), "Exclude a negated activation still in the zone");
            duel.Fields[1].SpellZone[1] = enemy;
            Check(ai.Executor.OnSelectYesNo(description + 3), "Keep a separate opposing spell eligible");
            duel.Fields[1].SpellZone[1] = null;
            duel.Fields[1].MonsterZone[0] = Card(C.Martyr, CardLocation.MonsterZone, 1);
            Check(ai.Executor.OnSelectYesNo(description + 3), "Keep an opposing monster eligible");
            duel.Fields[1].MonsterZone[0] = null;
        }
        CheckPlans();
    }
}
