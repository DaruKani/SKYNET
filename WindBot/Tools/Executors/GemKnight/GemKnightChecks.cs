// Run with check_executor_scenarios.py --deck GemKnight.
using System;
using System.Linq;
using WindBot;
using WindBot.Game;
using WindBot.Game.AI;
using WindBot.Game.AI.Decks;
using YGOSharp.OCGWrapper;
using YGOSharp.OCGWrapper.Enums;
using C = WindBot.Game.AI.Decks.GemKnightExecutor.CardId;

internal static class GemKnightChecks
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
            var deck = Deck.Load("AI_GemKnight");
            if (deck == null || deck.Cards.Count != 40 || deck.ExtraCards.Count != 15)
                throw new Exception("Run with the supplied GemKnight YDK");
            Duel = new Duel { Turn = 1, Player = 0, Phase = DuelPhase.Main1, IsNewRule = true, IsNewRule2020 = true };
            Bot.Init(deck.Cards.Count, 0, 0);
            Enemy.Init(40, 0, 1);
            Bot.LifePoints = Enemy.LifePoints = 8000;
            Bot.SetInitialDeck(deck.Cards);
            foreach (var card in deck.ExtraCards) Bot.ExtraDeck.Add(Card(card.Id, CardLocation.Extra, 0));
            AI = new GameAI(new GameClient(new WindBotInfo
            {
                Chat = false,
                Deck = "GemKnight",
                Dialog = "default"
            }), Duel);
            AI.Executor = new GemKnightExecutor(AI, Duel);
            AI.Executor.Deck = "AI_GemKnight";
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
            if (zone == CardLocation.Removed) Bot.Banished.Add(card);
            if (zone == CardLocation.Grave) Bot.Graveyard.Add(card);
            if (zone == CardLocation.MonsterZone) Bot.MonsterZone[slot] = card;
            if (zone == CardLocation.SpellZone) Bot.SpellZone[slot] = card;
            RefreshStats(card);
            return card;
        }

        internal static void RefreshStats(ClientCard card)
        {
            foreach (string key in new[] { "Type", "Level", "Attribute", "Race", "Attack", "Defense" })
            {
                object value = card.Data.GetType().GetProperty(key).GetValue(card.Data, null);
                typeof(ClientCard).GetProperty(key).SetValue(card, value, null);
            }
        }

        internal ClientCard Threat(int id = 89631139, int slot = 0)
        {
            var c = Card(id, CardLocation.MonsterZone, 1);
            c.Sequence = slot;
            foreach (string key in new[] { "Type", "Level", "Attribute", "Race", "Attack", "Defense" })
            {
                object value = c.Data.GetType().GetProperty(key).GetValue(c.Data, null);
                typeof(ClientCard).GetProperty(key).SetValue(c, value, null);
            }
            Enemy.MonsterZone[slot] = c;
            return c;
        }

        internal void GoSecond(int threat = 89631139)
        {
            Duel.Turn = 2;
            AI.OnNewTurn();
            AI.OnNewPhase();
            Threat(threat);
        }

        internal void OpponentMain()
        {
            Duel.Turn = 2;
            Duel.Player = 1;
            AI.OnNewTurn();
            AI.OnNewPhase();
        }

        internal void Pay(ClientCard card, CardLocation destination)
        {
            var from = card.Location;
            if (from == CardLocation.Hand) Bot.Hand.Remove(card);
            if (from == CardLocation.Grave) Bot.Graveyard.Remove(card);
            if (from == CardLocation.Removed) Bot.Banished.Remove(card);
            if (from == CardLocation.SpellZone) Bot.SpellZone[card.Sequence] = null;
            if (from == CardLocation.MonsterZone) Bot.MonsterZone[card.Sequence] = null;
            card.LastLocation = from;
            card.Location = destination;
            card.Position = (int)(destination == CardLocation.Hand ? CardPosition.FaceDownDefence : CardPosition.FaceUpAttack);
            if (destination == CardLocation.Hand) Bot.Hand.Add(card);
            if (destination == CardLocation.Grave) Bot.Graveyard.Add(card);
            if (destination == CardLocation.Removed) Bot.Banished.Add(card);
            if (destination == CardLocation.Deck)
            {
                typeof(ClientField).GetMethod("TrackAddToDeck", System.Reflection.BindingFlags.Instance |
                    System.Reflection.BindingFlags.NonPublic).Invoke(Bot, new object[] { card.Id });
                Bot.Deck.Add(Card(0, CardLocation.Deck, 0));
            }
            AI.OnMove(card, 0, (int)from, 0, (int)destination);
        }

        internal ClientCard Hand(int id) { return Add(id, CardLocation.Hand); }

        internal ClientCard Extra(int id) { return Bot.ExtraDeck.First(c => c.IsCode(id)); }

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
            if (action.Action == MainPhaseAction.MainAction.Summon)
                return menu.SummonableCards[action.Index];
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

        internal void End(bool negated, int index = 0)
        {
            if (index == 0) index = Duel.CurrentChain.Count;
            Duel.SolvingChainIndex = index;
            if (negated) Duel.NegatedChainIndexList.Add(index);
            AI.OnChainSolved(index);
            AI.OnChainEnd();
            Duel.CurrentChain.Clear();
            Duel.CurrentChainInfo.Clear();
            Duel.NegatedChainIndexList.Clear();
            Duel.SolvingChainIndex = 0;
            Duel.LastChainPlayer = -1;
        }
    }

    private static MainPhase Activate(ClientCard card, int desc)
    {
        var menu = new MainPhase();
        Fixture.Offer(menu, card, desc);
        return menu;
    }

    private static void PhantomCost()
    {
        foreach (int life in new[] { 1000, 1001 })
        {
            var f = new Fixture();
            var phantom = f.Add(C.Phantom, CardLocation.MonsterZone, 5);
            f.Add(C.Hollow, CardLocation.Grave);
            f.Add(C.Nepyrim, CardLocation.Removed);
            f.Bot.LifePoints = life;
            var selected = f.Select(Activate(phantom, C.Phantom * 16 + 1));
            Check(life == 1000 ? selected == null : selected == phantom,
                "Phantom Quartz respects the 1000 LP cost at " + life);
            if (life == 1000) continue;
            f.Bot.LifePoints -= 1000;
            f.Link(phantom, C.Phantom * 16 + 1, true);
            f.End(true);
            Check(f.Bot.LifePoints == 1 && f.Bot.Banished.Single().IsCode(C.Nepyrim) &&
                f.Bot.Graveyard.Single().IsCode(C.Hollow), "A failed Fusion does not refund LP or spend unselected materials");
        }
    }

    private static void DrollLock()
    {
        var f = new Fixture();
        var phantom = f.Add(C.Phantom, CardLocation.MonsterZone, 5);
        var hollow = f.Add(C.Hollow, CardLocation.Grave);
        var nep = f.Add(C.Nepyrim, CardLocation.Grave);
        var droll = Card(94145021, CardLocation.Hand, 1);
        f.Link(droll, 94145021 * 16, true);
        f.End(false);
        Check(!f.AI.OnSelectEffectYn(phantom, C.Phantom * 16),
            "Do not search with Phantom after Droll resolves");
        Check(f.Select(Activate(phantom, C.Phantom * 16 + 1)) == phantom,
            "Droll still permits the Phantom Fusion");
        f.Link(phantom, C.Phantom * 16 + 1, true);
        var pair = f.AI.OnSelectCard(new[] { nep, hollow }, 2, 2, HintMsg.FusionMaterial, false);
        Check(pair.Count == 2 && pair.Contains(nep) && pair.Contains(hollow),
            "Return exactly the offered Graveyard Fusion materials");
        f.End(false);
        f.Duel.Turn += 2;
        f.AI.OnNewTurn();
        f.AI.OnNewPhase();
        Check(f.AI.OnSelectEffectYn(phantom, C.Phantom * 16), "A new turn clears the search lock");
    }

    private static void PaidHollow()
    {
        foreach (bool redirected in new[] { false, true })
        {
            var f = new Fixture();
            var hollow = f.Hand(C.Hollow);
            f.Hand(C.InfiniteImpermanence);
            Check(f.Select(Activate(hollow, C.Hollow * 16)) == hollow, "Take the offered Hollowcore special summon");
            var deckFusion = Card(C.Fusion, CardLocation.Deck, 0);
            var choices = new[] { Card(C.Garnet, CardLocation.Deck, 0), deckFusion };
            Check(f.AI.OnSelectCard(choices, 1, 1, HintMsg.ToGrave, false).Single() == deckFusion,
                "Send the searchable Fusion before Garnet");
            var destination = redirected ? CardLocation.Removed : CardLocation.Grave;
            var cost = f.Add(C.Fusion, CardLocation.Grave);
            f.AI.OnMove(cost, 0, (int)CardLocation.Deck, 0, (int)CardLocation.Grave);
            f.Link(hollow, C.Hollow * 16, true);
            if (redirected) f.Pay(cost, CardLocation.Removed);
            f.End(true);
            var armadillo = f.Hand(C.Armadillo);
            var recovery = new MainPhase();
            recovery.SummonableCards.Add(armadillo);
            Check(f.Select(recovery) == armadillo, "Recompute after a negated Hollowcore and accept the offered normal");
            Check(f.Bot.Graveyard.Contains(cost) != redirected && f.Bot.Banished.Contains(cost) == redirected &&
                !f.Bot.GetMonsters().Any(), "Keep the observed payment in " + destination);
        }
    }

    private static void DispersionMode()
    {
        foreach (bool fusion in new[] { false, true })
        {
            var f = new Fixture();
            if (fusion) f.Add(C.Fusion, CardLocation.Grave);
            var spell = f.Hand(C.Dispersion);
            f.Hand(C.InfiniteImpermanence);
            Check(f.Select(Activate(spell, C.Dispersion * 16)) == spell,
                "Accept Dispersion when an opener or a deck Fusion is available");
            var options = new[] { C.Dispersion * 16 + 1, C.Dispersion * 16 + 2 };
            Check(f.AI.OnSelectOption(options) == (fusion ? 0 : 1),
                fusion ? "Fuse with deck materials when Fusion is in the Graveyard" :
                "Search first when no Fusion materials are available");
            var only = new[] { options[1] };
            Check(f.AI.OnSelectOption(only) == 0, "Never invent an unoffered Dispersion mode");
        }
    }

    private static void BrilliantFirst()
    {
        var f = new Fixture();
        f.GoSecond();
        var quartz = f.Hand(C.Quartz);
        var brilliant = f.Hand(C.Brilliant);
        f.Hand(C.InfiniteImpermanence);
        var menu = Activate(quartz, 0);
        Fixture.Offer(menu, brilliant, 0);
        Check(f.Select(menu) == brilliant, "Use held Brilliant Fusion before imposing a Gem-only Extra Deck lock");
    }

    private static void HollowNegate()
    {
        var f = new Fixture();
        f.OpponentMain();
        var hollow = f.Add(C.Hollow, CardLocation.Grave);
        var keep = f.Add(C.Fusion, CardLocation.Grave);
        var a = f.Add(C.Garnet, CardLocation.Grave);
        var b = f.Add(C.Quartz, CardLocation.Grave);
        f.Add(C.Rose, CardLocation.MonsterZone, 2);
        var threat = Card(12580477, CardLocation.SpellZone, 1);
        f.Enemy.SpellZone[2] = threat;
        f.Link(threat, 0, false);
        Check(f.AI.OnSelectEffectYn(hollow, C.Hollow * 16 + 1), "Answer a live opposing board wipe with Hollowcore");
        var chosen = f.AI.OnSelectCard(new[] { keep, a, b }, 2, 2, HintMsg.Remove, false);
        Check(chosen.Count == 2 && chosen.Contains(a) && chosen.Contains(b),
            "Keep Fusion recoverable when two other Gem costs exist");
        foreach (var card in new[] { hollow, a, b }) f.Pay(card, CardLocation.Removed);
        f.Link(hollow, C.Hollow * 16 + 1, true);
        f.End(true);
        Check(f.Bot.Banished.Count == 3 && f.Bot.Graveyard.Single() == keep,
            "Negating the response does not return any of the three banished cards");
    }

    private static void SprindBounce()
    {
        var f = new Fixture();
        f.OpponentMain();
        var sprind = f.Add(C.Sprind, CardLocation.MonsterZone, 5);
        f.Hand(C.Crystal);
        var caesar = f.Add(C.DDDWaveHighKingCaesar, CardLocation.MonsterZone, 2);
        caesar.RawOverlays.Add(C.FiendsmithEngraver);
        caesar.RawOverlays.Add(C.FiendsmithsLacrima);
        var enemy = f.Threat();
        f.Duel.LastSummonPlayer = 1;
        f.Duel.LastSummonedCards.Add(enemy);
        f.AI.OnSpSummoned();
        Check(f.AI.OnSelectEffectYn(sprind, C.Sprind * 16 + 1),
            "Sprind can bounce a special summon when Crystal Rose has already left the deck");
        var cards = new[] { sprind, caesar, enemy };
        Check(f.AI.OnSelectCard(cards, 1, 1, HintMsg.ReturnToHand, false).Single() == enemy,
            "Return the opponent's summon without bouncing our negate");
    }

    private static void LittleKnight()
    {
        var f = new Fixture();
        f.OpponentMain();
        var little = f.Add(C.LittleKnight, CardLocation.MonsterZone, 5);
        var caesar = f.Add(C.DDDWaveHighKingCaesar, CardLocation.MonsterZone, 1);
        caesar.RawOverlays.Add(C.FiendsmithEngraver);
        var threat = f.Threat(84815190);
        f.Link(threat, 84815190 * 16, false);
        Check(f.AI.OnSelectEffectYn(little, C.LittleKnight * 16 + 1), "Respond to a live monster with Little Knight");
        var own = f.AI.OnSelectCard(new[] { caesar, little }, 1, 1, HintMsg.Remove, false);
        Check(own.Count == 1 && own.Single() == little, "Temporarily banish Little Knight before a loaded Caesar");
        var second = f.AI.OnSelectCard(new[] { caesar, threat }, 1, 1, HintMsg.Remove, false);
        Check(second.Count == 1 && second.Single() == threat, "Use the second prompt on the opposing threat");
    }

    private static void RoseStart()
    {
        var f = new Fixture();
        var crystal = f.Hand(C.Crystal);
        f.Hand(C.InfiniteImpermanence);
        var menu = new MainPhase();
        menu.SummonableCards.Add(crystal);
        Check(f.Select(menu) == crystal, "Normal summon Crystal Rose with an expendable spell or trap");
    }

    private static T Read<T>(Fixture f, string name)
    {
        var field = typeof(GemKnightExecutor).GetField(name,
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        if (field == null) throw new Exception("No executor state for " + name);
        return (T)field.GetValue(f.AI.Executor);
    }

    private static void QuartzResolution()
    {
        foreach (bool negated in new[] { true, false })
        {
            var f = new Fixture();
            f.GoSecond();
            var card = f.Hand(C.Quartz);
            f.Hand(C.InfiniteImpermanence);
            Check(f.Select(Activate(card, 0)) == card, "Use Quartz when the opponent controls a monster");
            f.Pay(card, CardLocation.Grave);
            f.Link(card, 0, true);
            Check(!Read<bool>(f, "_gemOnly"), "Paying for Quartz does not impose its resolution lock");
            f.End(negated);
            Check(Read<bool>(f, "_gemOnly") != negated && f.Bot.Graveyard.Contains(card),
                "Keep the paid discard and apply the Extra Deck lock only on resolution");
            f.Duel.Turn += 2;
            f.AI.OnNewTurn();
            Check(!Read<bool>(f, "_gemOnly"), "Clear the Quartz lock on the following turn");
        }
    }

    private static void PhantomResolution()
    {
        var f = new Fixture();
        var phantom = f.Add(C.Phantom, CardLocation.MonsterZone, 5);
        var hollow = f.Add(C.Hollow, CardLocation.Grave);
        var nep = f.Add(C.Nepyrim, CardLocation.Removed);
        Check(f.Select(Activate(phantom, C.Phantom * 16 + 1)) == phantom, "Use the Phantom ignition");
        f.Bot.LifePoints -= 1000;
        f.Link(phantom, C.Phantom * 16 + 1, true);
        var choices = new[] { f.Extra(C.Seraphinite), f.Extra(C.Rose) };
        Check(f.AI.OnSelectCard(choices, 1, 1, HintMsg.SpSummon, false).Single() == choices[1],
            "Recycle a face-up banished Fairy and grave Gem into Lady Rose Diamond");
        var pair = f.AI.OnSelectCard(new[] { nep, hollow }, 2, 2, HintMsg.FusionMaterial, false);
        Check(pair.Count == 2 && pair.Contains(nep) && pair.Contains(hollow),
            "Use the banished and Graveyard cards without duplicating either one");
        f.Bot.Banished.Remove(nep);
        f.Bot.Graveyard.Remove(hollow);
        var rose = f.Add(C.Rose, CardLocation.MonsterZone, 2);
        rose.LastLocation = CardLocation.Extra;
        f.AI.OnMove(rose, 0, (int)CardLocation.Extra, 0, (int)CardLocation.MonsterZone);
        f.Duel.LastSummonPlayer = 0;
        f.Duel.LastSummonedCards.Add(rose);
        f.AI.OnSpSummoned();
        f.End(false);
        var limited = Read<System.Collections.Generic.HashSet<ClientCard>>(f, "_noDirect");
        Check(limited.Count == 1 && limited.Contains(rose), "Only the Phantom Fusion loses direct attacks");
        f.Bot.BattlingMonster = rose;
        Check(!f.AI.OnSelectBattleReplay(), "A replay cannot bypass the Phantom direct attack restriction");
        f.Duel.Turn++;
        f.AI.OnNewTurn();
        Check(Read<System.Collections.Generic.HashSet<ClientCard>>(f, "_noDirect").Count == 0,
            "The Phantom direct attack restriction expires at turn end");
    }

    private static void TractWithLurrie()
    {
        var f = new Fixture();
        var lurrie = f.Hand(C.Lurrie);
        var tract = f.Hand(C.Tract);
        var trap = f.Hand(C.InfiniteImpermanence);
        Check(f.Select(Activate(tract, C.Tract * 16)) == tract,
            "Use Tract when Lurrie is already in hand");
        f.Link(tract, C.Tract * 16, true);
        var options = new[] { Card(C.LacrimaTheCrimsonTears, CardLocation.Deck, 0),
            Card(C.FiendsmithEngraver, CardLocation.Deck, 0) };
        var chosen = f.AI.OnSelectCard(options, 1, 1, HintMsg.AddToHand, false);
        Check(chosen.Count == 1 && options.Contains(chosen.Single()), "Search an offered LIGHT Fiend");
        var added = f.Hand(chosen.Single().Id);
        var cost = f.AI.OnSelectCard(new[] { trap, added, lurrie }, 1, 1, HintMsg.Discard, false);
        Check(cost.Single() == lurrie, "Discard held Lurrie to preserve the new search and the trap");
    }

    private static void EngraverWithLurrie()
    {
        var f = new Fixture();
        f.Hand(C.Lurrie);
        var engraver = f.Hand(C.FiendsmithEngraver);
        Check(f.Select(Activate(engraver, C.FiendsmithEngraver * 16)) == engraver,
            "Keep the Engraver search live with Lurrie in hand");
    }

    private static object ObserveTable(Fixture f)
    {
        return typeof(GemKnightExecutor).GetMethod("ReadTable",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
            .Invoke(f.AI.Executor, null);
    }

    private static int Slots(Fixture f, string name)
    {
        var table = ObserveTable(f);
        return (int)table.GetType().GetField(name).GetValue(table);
    }

    private static void ZoneAnnouncements()
    {
        const int shangri = 73542331;
        var f = new Fixture();
        var xyz = f.Threat(shangri);
        f.AI.OnHintZone(1, Zones.z2 << 16);
        f.Link(xyz, shangri * 16, true);
        f.End(true);
        Check(Slots(f, "Space") == 5, "A negated Shangri-Ira effect does not consume an announced zone");
        f.AI.OnHintZone(1, Zones.z2 << 16);
        f.Link(xyz, shangri * 16, true);
        f.End(false);
        Check(Slots(f, "Space") == 4 && Slots(f, "FreeSpells") == 5,
            "Track a public monster zone lock against the right player");
        f.AI.OnHintZone(1, 512 << 16);
        f.Link(xyz, shangri * 16, true);
        f.End(false);
        Check(Slots(f, "Space") == 4 && Slots(f, "FreeSpells") == 4,
            "Accumulate a spell zone lock without forgetting the first one");
        int old = xyz.Position;
        xyz.Position = (int)CardPosition.FaceDownDefence;
        f.AI.OnPosChange(xyz, old, xyz.Position);
        Check(Slots(f, "Space") == 5 && Slots(f, "FreeSpells") == 5,
            "Turning the lock source face-down releases both zones");
    }

    private static void SeraphiniteNormal()
    {
        var f = new Fixture();
        f.Duel.LastSummonPlayer = 0;
        f.AI.OnSummoning();
        var seraphinite = f.Add(C.Seraphinite, CardLocation.MonsterZone, 0);
        foreach (int disabled in new[] { 0, 1 })
        {
            typeof(ClientCard).GetProperty("Disabled").SetValue(seraphinite, disabled, null);
            var table = ObserveTable(f);
            bool canNormal = (bool)table.GetType().GetProperty("CanNormal").GetValue(table, null);
            Check(canNormal == (disabled == 0), "Spend a Seraphinite extra normal only while its effect applies");
        }
    }

    private static void LittleKnightReplay()
    {
        foreach (bool negated in new[] { false, true })
        {
            var f = new Fixture();
            var little = f.Add(C.LittleKnight, CardLocation.MonsterZone, 5);
            var rose = f.Add(C.Rose, CardLocation.MonsterZone, 1);
            f.Enemy.Graveyard.Add(Card(89631139, CardLocation.Grave, 1));
            f.Link(little, C.LittleKnight * 16, true);
            f.End(negated);
            f.Bot.BattlingMonster = rose;
            Check(f.AI.OnSelectBattleReplay() == negated,
                "S:P field-wide direct attack restriction depends on successful resolution");
        }
    }

    private static Fixture AfterAccusation(int opponent)
    {
        // Turn four after Phantom returned Nepyrim and Lazuli, then Lady fell in battle.
        var f = new Fixture();
        f.Duel.Turn = 4;
        f.AI.OnNewTurn();
        f.AI.OnNewPhase();
        f.Bot.LifePoints = 6700;
        f.Enemy.LifePoints = 6350;
        f.Threat(opponent);
        f.Enemy.Graveyard.Add(Card(72270339, CardLocation.Grave, 1)); // Diabellstar
        var trap = f.Enemy.SpellZone[0] = Card(0, CardLocation.SpellZone, 1);
        trap.Position = (int)CardPosition.FaceDownDefence;
        var phantom = f.Add(C.Phantom, CardLocation.MonsterZone, 6);
        typeof(ClientCard).GetProperty("LinkMarker").SetValue(phantom, phantom.Data.LinkMarker, null);
        f.Add(C.Rose, CardLocation.Grave);
        f.Add(C.InfiniteImpermanence, CardLocation.Grave);
        f.Add(C.InfiniteImpermanence, CardLocation.Grave);
        f.Hand(C.EffectVeiler);
        f.Hand(C.EffectVeiler);
        var held = f.Hand(C.Dispersion);
        var arm = f.Add(C.Armadillo, CardLocation.MonsterZone, 2);
        f.Duel.LastSummonPlayer = 0;
        f.AI.OnSummoning();
        f.Link(arm, C.Armadillo * 16, true);
        var hollow = f.Hand(C.Hollow);
        f.End(false);
        var fusion = f.Add(C.Fusion, CardLocation.Grave);
        f.AI.OnMove(fusion, 0, (int)CardLocation.Deck, 0, (int)CardLocation.Grave);
        f.Link(hollow, C.Hollow * 16, true);
        f.Pay(hollow, CardLocation.MonsterZone);
        hollow.Position = (int)CardPosition.FaceUpDefence;
        f.Bot.MonsterZone[hollow.Sequence = 1] = hollow;
        f.End(false);
        var before = Activate(held, C.Dispersion * 16);
        Fixture.Offer(before, fusion, C.Fusion * 16 + 1);
        before.CanBattlePhase = true;
        Check(f.Select(before, C.LittleKnight, C.Masquerena, C.MoonOfTheClosedHeaven) == held &&
            f.AI.OnSelectOption(new[] { C.Dispersion * 16 + 1, C.Dispersion * 16 + 2 }) == 0,
            "Prefer the live Dispersion Deck Fusion to S:P before the interruption");
        f.Pay(held, CardLocation.SpellZone);
        f.Bot.SpellZone[held.Sequence = 1] = held;
        f.Link(held, C.Dispersion * 16, false);
        trap.SetId(78114463);
        trap.Position = (int)CardPosition.FaceUpAttack;
        f.Enemy.LifePoints -= 1500;
        f.Link(trap, trap.Id * 16, true);
        f.Pay(held, CardLocation.Grave);
        f.AI.OnChainSolved(2);
        f.End(true, 1);
        f.Enemy.SpellZone[0] = null;
        trap.Location = CardLocation.Grave;
        f.Enemy.Graveyard.Add(trap);
        return f;
    }

    private static void LittleKnightGuards()
    {
        foreach (string state in new[] { "2500", "2900", "Chaos MAX", "Iron Wall", "Maxx C", "two monsters", "no offer" })
        {
            var f = AfterAccusation(state == "2500" ? 46986414 : state == "2900" ? 32626733 :
                state == "Chaos MAX" ? 55410871 : 38331244);
            if (state == "Iron Wall") f.Enemy.SpellZone[0] = Card(30459350, CardLocation.SpellZone, 1);
            if (state == "Maxx C")
            {
                f.Link(Card(C.MaxxC, CardLocation.Hand, 1), C.MaxxC * 16, true);
                f.End(false);
            }
            if (state == "two monsters") f.Threat(89631139, 2);
            var menu = new MainPhase { CanBattlePhase = true };
            if (state != "Iron Wall")
                Fixture.Offer(menu, f.Bot.Graveyard.Single(c => c.Id == C.Fusion), C.Fusion * 16 + 1);
            var links = new[] { C.Masquerena, C.MoonOfTheClosedHeaven, C.LittleKnight };
            if (state == "no offer")
            {
                f.Add(C.LittleKnight, CardLocation.Removed).Position = (int)CardPosition.FaceDownDefence;
                f.Add(C.MoonOfTheClosedHeaven, CardLocation.Removed).Position = (int)CardPosition.FaceDownDefence;
            }
            Check(f.Select(menu, links.Where(id => f.Bot.HasInExtra(id)).ToArray()) == null &&
                !f.AI.HaveSelectedCards(), "Decline the S:P fallback with " + state);
        }
    }

    private static void LittleKnightAfterAccusation()
    {
        foreach (bool late in new[] { false, true })
        {
            var f = AfterAccusation(38331244); // Akasuna the Battle Ashtra, 3000 ATK
            // Moon is still offered, but its Fiendsmith continuation is missing.
            f.Add(C.FiendsmithsRequiem, CardLocation.Removed).Position = (int)CardPosition.FaceDownDefence;
            if (late)
            {
                f.Duel.Phase = DuelPhase.Main2;
                f.AI.OnNewPhase();
            }
            var phantom = f.Bot.MonsterZone[6];
            var arm = f.Bot.MonsterZone[2];
            var hollow = f.Bot.MonsterZone[1];
            var lady = f.Bot.Graveyard.Single(c => c.Id == C.Rose);
            var fusion = f.Bot.Graveyard.Single(c => c.Id == C.Fusion);
            var menu = Activate(fusion, C.Fusion * 16 + 1);
            menu.CanBattlePhase = !late;
            var links = new[] { C.MoonOfTheClosedHeaven, C.Masquerena, C.LittleKnight };
            var bodies = new[] { hollow, arm, phantom }.ToList();
            if (late)
            {
                Array.Reverse(links);
                bodies.Reverse();
            }
            Check(f.Select(menu, links) == f.Extra(C.LittleKnight),
                "Link into S:P after Solemn Accusation stops Dispersion in " + f.Duel.Phase);
            var first = f.AI.OnSelectCard(bodies, 1, 1, HintMsg.LinkMaterial, false).Single();
            bodies.Remove(first);
            var second = f.AI.OnSelectCard(bodies, 1, 1, HintMsg.LinkMaterial, false).Single();
            Check(first != second && first != hollow && second != hollow,
                "Use Phantom to enable the banish and Armadillo to preserve Hollowcore");
            f.AI.CleanSelectMaterials();
            f.Pay(first, CardLocation.Grave);
            f.Pay(second, CardLocation.Grave);
            var little = f.Add(C.LittleKnight, CardLocation.MonsterZone, 6);
            f.Duel.LastSummonedCards.Clear();
            f.Duel.LastSummonedCards.Add(little);
            f.AI.OnSpSummoned();
            var wall = f.Enemy.MonsterZone[0];
            var targets = f.Enemy.Graveyard.Concat(f.Bot.Graveyard).Concat(new[] { hollow, little, wall }).ToList();
            Check(f.AI.OnSelectEffectYn(little, C.LittleKnight * 16) &&
                f.AI.OnSelectCard(targets, 1, 1, HintMsg.Remove, false).Single() == wall,
                "Target Akasuna ahead of either Graveyard or our own monsters");
            f.Link(little, C.LittleKnight * 16, true);
            f.Duel.CurrentChainInfo.Last().Targets.Add(wall);
            f.Enemy.MonsterZone[0] = null;
            wall.Location = CardLocation.Removed;
            f.Enemy.Banished.Add(wall);
            f.AI.OnMove(wall, 1, (int)CardLocation.MonsterZone, 1, (int)CardLocation.Removed);
            f.End(false);
            if (late) continue;

            var recover = Activate(fusion, C.Fusion * 16 + 1);
            recover.CanBattlePhase = true;
            Check(f.Select(recover) == fusion &&
                f.AI.OnSelectCard(new[] { lady, phantom }, 1, 1, HintMsg.Remove, false).Single() == phantom,
                "Recover Fusion by banishing the spent Phantom");
            f.Pay(phantom, CardLocation.Removed);
            f.Link(fusion, C.Fusion * 16 + 1, true);
            f.Pay(fusion, CardLocation.Hand);
            f.End(false);
            var cast = Activate(fusion, C.Fusion * 16);
            cast.CanBattlePhase = true;
            Check(f.Select(cast) == fusion, "Fuse Hollowcore with a LIGHT from hand");
            f.Pay(fusion, CardLocation.SpellZone);
            f.Bot.SpellZone[fusion.Sequence = 1] = fusion;
            f.Link(fusion, C.Fusion * 16, true);
            var choices = f.Bot.ExtraDeck.Where(c => c.Id == C.Seraphinite).ToList();
            var sera = f.AI.OnSelectCard(choices, 1, 1, HintMsg.SpSummon, false).Single();
            var pool = f.Bot.Hand.Concat(new[] { hollow }).ToList();
            var pair = f.AI.OnSelectCard(pool, 2, 2, HintMsg.FusionMaterial, false);
            Check(pair.Contains(hollow) && pair.Count(c => c.Id == C.EffectVeiler && f.Bot.Hand.Contains(c)) == 1,
                "Use the field Hollowcore and only one of the two offered Veilers");
            foreach (var card in pair) f.Pay(card, CardLocation.Grave);
            f.Bot.ExtraDeck.Remove(sera);
            sera.Location = CardLocation.MonsterZone;
            f.Bot.MonsterZone[sera.Sequence = 2] = sera;
            f.AI.OnMove(sera, 0, (int)CardLocation.Extra, 0, (int)CardLocation.MonsterZone);
            f.Pay(fusion, CardLocation.Grave);
            f.End(false);
            f.Bot.BattlingMonster = sera;
            Check(!f.AI.OnSelectBattleReplay() && f.Bot.Hand.Single().Id == C.EffectVeiler,
                "S:P also prevents the newly summoned Seraphinite from attacking directly");
            f.Bot.BattlingMonster = null;
            f.Duel.Turn++;
            f.Duel.Player = 1;
            f.AI.OnNewTurn();
            f.AI.OnNewPhase();
            var wipe = f.Enemy.SpellZone[0] = Card(12580477, CardLocation.SpellZone, 1);
            f.Link(wipe, 0, false);
            var dispersion = f.Bot.Graveyard.Single(c => c.Id == C.Dispersion);
            Check(f.AI.OnSelectEffectYn(hollow, C.Hollow * 16 + 1) &&
                !f.AI.OnSelectCard(new[] { fusion, lady, dispersion }, 2, 2, HintMsg.Remove, false).Contains(fusion),
                "Negate Raigeki with Hollowcore, Lady and Dispersion while retaining Fusion");
        }
    }

    private static ClientCard BlockerChoice(Fixture f, bool battle = true)
    {
        var menu = Activate(f.Bot.Graveyard.Single(c => c.Id == C.Fusion), C.Fusion * 16 + 1);
        menu.CanBattlePhase = battle;
        var links = new[] { C.LittleKnight, C.Masquerena, C.MoonOfTheClosedHeaven };
        return f.Select(menu, links.Where(id => f.Bot.HasInExtra(id)).ToArray());
    }

    private static void FiendsmithGuards()
    {
        foreach (string state in new[] { "7350", "7351", "3500 ATK", "no battle", "no Moon", "1000 LP", "held card", "set card" })
        {
            var f = AfterAccusation(state == "3500 ATK" ? 18940556 : 89631139);
            if (state == "7350" || state == "7351") f.Enemy.LifePoints = int.Parse(state);
            if (state == "1000 LP") f.Bot.LifePoints = 1000;
            if (state == "held card") f.Enemy.Hand.Add(Card(0, CardLocation.Hand, 1));
            if (state == "set card")
            {
                f.Enemy.SpellZone[0] = Card(0, CardLocation.SpellZone, 1);
                f.Enemy.SpellZone[0].Position = (int)CardPosition.FaceDownDefence;
            }
            if (state == "no Moon")
                f.Add(C.MoonOfTheClosedHeaven, CardLocation.Removed).Position = (int)CardPosition.FaceDownDefence;
            int expected = state == "7350" ? C.MoonOfTheClosedHeaven : C.LittleKnight;
            Check(BlockerChoice(f, state != "no battle") == f.Extra(expected),
                "Choose " + f.Extra(expected).Name + " with " + state);
        }
    }

    private static ClientCard SmithBody(Fixture f, int id, int slot)
    {
        var c = f.Add(id, CardLocation.MonsterZone, slot);
        if (c.HasType(CardType.Link))
            typeof(ClientCard).GetProperty("LinkMarker").SetValue(c, c.Data.LinkMarker, null);
        else
            c.Position = (int)f.AI.OnSelectPosition(id, new[] { CardPosition.FaceUpAttack, CardPosition.FaceUpDefence });
        f.AI.OnMove(c, 0, (int)CardLocation.Extra, 0, (int)CardLocation.MonsterZone);
        f.Duel.LastSummonPlayer = 0;
        f.Duel.LastSummonedCards.Clear();
        f.Duel.LastSummonedCards.Add(c);
        f.AI.OnSpSummoned();
        return c;
    }

    private static void SmithMaterials(Fixture f, ClientCard a, ClientCard b)
    {
        var pool = f.Bot.GetFaceupMonsters().ToList();
        var first = f.AI.OnSelectCard(pool, 1, 1, HintMsg.LinkMaterial, false).Single();
        pool.Remove(first);
        var second = f.AI.OnSelectCard(pool, 1, 1, HintMsg.LinkMaterial, false).Single();
        Check(first == a && second == b || first == b && second == a, "Link " + a.Name + " with " + b.Name);
        f.AI.CleanSelectMaterials();
        f.Pay(first, CardLocation.Grave);
        f.Pay(second, CardLocation.Grave);
    }

    private static MainPhaseAction CaesarMenu(Fixture f)
    {
        var menu = f.Duel.MainPhase = new MainPhase { CanEndPhase = true, CanBattlePhase = true };
        foreach (int id in new[] { C.LittleKnight, C.DDDWaveHighKingCaesar, C.Sprind, C.Masquerena })
        {
            var c = f.Extra(id);
            c.ActionIndex[(int)MainPhaseAction.MainAction.SpSummon] = menu.SpecialSummonableCards.Count;
            menu.SpecialSummonableCards.Add(c);
        }
        return f.AI.OnSelectIdleCmd(menu);
    }

    private static void BattleBeforeCaesar()
    {
        foreach (int life in new[] { 7351, 7350, 5551, 5550 })
        {
            var f = new Fixture();
            f.GoSecond(38331244);
            f.Enemy.LifePoints = life;
            var phantom = SmithBody(f, C.Phantom, 6);
            f.Link(phantom, C.Phantom * 16 + 1, true);
            f.Bot.LifePoints -= 1000;
            SmithBody(f, C.Zirconia, 1);
            f.End(false);
            SmithBody(f, C.FiendsmithsSequence, 2);
            SmithBody(f, C.FiendsmithsLacrima, 3);
            var engraver = f.Add(C.FiendsmithEngraver, CardLocation.MonsterZone, 4);
            if (life <= 5551) engraver.Position = (int)CardPosition.FaceUpDefence;
            typeof(ClientCard).GetProperty("Attack").SetValue(f.Enemy.MonsterZone[0], 2400, null);
            var choice = CaesarMenu(f);
            Check(life == 7350 || life == 5550 ? choice.Action == MainPhaseAction.MainAction.ToBattlePhase :
                choice.Action == MainPhaseAction.MainAction.SpSummon && choice.Index == 1,
                "Compare the damage before overlaying Lacrima and Engraver at " + life + " LP");
        }
    }

    private static void FiendsmithAfterAccusation()
    {
        var f = AfterAccusation(38331244);
        var phantom = f.Bot.MonsterZone[6];
        var arm = f.Bot.MonsterZone[2];
        var hollow = f.Bot.MonsterZone[1];
        var lady = f.Bot.Graveyard.Single(c => c.Id == C.Rose);
        var fusion = f.Bot.Graveyard.Single(c => c.Id == C.Fusion);
        Check(BlockerChoice(f) == f.Extra(C.MoonOfTheClosedHeaven), "Use Moon before S:P against the exposed Akasuna");
        SmithMaterials(f, arm, hollow);
        var moon = SmithBody(f, C.MoonOfTheClosedHeaven, 2);
        var menu = Activate(fusion, C.Fusion * 16 + 1);
        Fixture.Offer(menu, phantom, C.Phantom * 16 + 1);
        menu.CanBattlePhase = true;
        Check(f.Select(menu, C.FiendsmithsRequiem, C.FiendsmithsSequence, C.LittleKnight) == phantom,
            "Recycle Moon's materials before using Requiem");
        f.Bot.LifePoints -= 1000;
        f.Link(phantom, C.Phantom * 16 + 1, true);
        var offered = f.Extra(C.Zirconia);
        Check(f.AI.OnSelectCard(new[] { offered }, 1, 1, HintMsg.SpSummon, false).Single() == offered,
            "Summon the offered Zirconia for battle");
        var pair = f.AI.OnSelectCard(new[] { lady, hollow, arm }, 2, 2, HintMsg.FusionMaterial, false);
        Check(pair.Contains(arm) && pair.Contains(hollow), "Return the Rock and Knight without losing Lady");
        foreach (var card in pair) f.Pay(card, CardLocation.Deck);
        var zirconia = SmithBody(f, C.Zirconia, 1);
        f.End(false);
        var follow = Activate(fusion, C.Fusion * 16 + 1);
        follow.CanBattlePhase = true;
        Check(f.Select(follow, C.FiendsmithsSequence, C.LittleKnight, C.FiendsmithsRequiem) == f.Extra(C.FiendsmithsRequiem) &&
            f.AI.OnSelectCard(new[] { moon }, 1, 1, HintMsg.LinkMaterial, false).Single() == moon,
            "Convert the LIGHT Fiend into Requiem");
        f.AI.CleanSelectMaterials();
        f.Pay(moon, CardLocation.Grave);
        var requiem = SmithBody(f, C.FiendsmithsRequiem, 2);
        var call = Activate(requiem, requiem.Id * 16);
        call.CanBattlePhase = true;
        Check(f.Select(call) == requiem, "Use Requiem's summon effect");
        f.Pay(requiem, CardLocation.Grave);
        f.Link(requiem, requiem.Id * 16, true);
        var red = Card(C.LacrimaTheCrimsonTears, CardLocation.Deck, 0);
        var smith = Card(C.FiendsmithEngraver, CardLocation.Deck, 0);
        Check(f.AI.OnSelectCard(new[] { smith, red }, 1, 1, HintMsg.SpSummon, false).Single() == red,
            "Summon Crimson from deck");
        var crimson = f.Add(red.Id, CardLocation.MonsterZone, 3);
        f.AI.OnMove(crimson, 0, (int)CardLocation.Deck, 0, (int)CardLocation.MonsterZone);
        f.End(false);
        Check(f.AI.OnSelectEffectYn(crimson, crimson.Id * 16), "Use Crimson's summon trigger");
        f.Link(crimson, crimson.Id * 16, true);
        Check(f.AI.OnSelectCard(new[] { Card(C.Tract, CardLocation.Deck, 0), smith }, 1, 1, HintMsg.ToGrave, false)
            .Single() == smith, "Send Engraver from deck");
        var engraver = f.Add(smith.Id, CardLocation.Grave);
        f.AI.OnMove(engraver, 0, (int)CardLocation.Deck, 0, (int)CardLocation.Grave);
        f.End(false);
        var revive = Activate(engraver, engraver.Id * 16 + 2);
        Fixture.Offer(revive, requiem, requiem.Id * 16 + 1);
        revive.CanBattlePhase = true;
        Check(f.Select(revive, C.FiendsmithsSequence) == engraver &&
            f.AI.OnSelectCard(new[] { requiem, moon }, 1, 1, HintMsg.ToDeck, false).Single() == moon,
            "Return Moon to revive Engraver and preserve Requiem");
        f.Pay(moon, CardLocation.Extra);
        f.Bot.ExtraDeck.Add(moon);
        f.Link(engraver, engraver.Id * 16 + 2, true);
        Revive(f, engraver, 4, CardPosition.FaceUpAttack);
        f.End(false);
        Check(f.Select(new MainPhase { CanBattlePhase = true }, C.Masquerena, C.FiendsmithsSequence, C.LittleKnight) ==
            f.Extra(C.FiendsmithsSequence), "Link into Sequence with the two LIGHT Fiends");
        SmithMaterials(f, crimson, engraver);
        var sequence = SmithBody(f, C.FiendsmithsSequence, 2);
        var summon = Activate(sequence, sequence.Id * 16);
        summon.CanBattlePhase = true;
        Check(f.Select(summon) == sequence, "Use Sequence's Fusion effect");
        f.Link(sequence, sequence.Id * 16, true);
        var lacrima = f.Extra(C.FiendsmithsLacrima);
        Check(f.AI.OnSelectCard(new[] { lacrima }, 1, 1, HintMsg.SpSummon, false).Single() == lacrima,
            "Choose Fiendsmith's Lacrima");
        pair = f.AI.OnSelectCard(new[] { engraver, crimson, requiem }, 2, 2, HintMsg.FusionMaterial, false);
        Check(pair.Contains(crimson) && pair.Contains(requiem), "Leave Engraver available for Lacrima");
        f.Pay(crimson, CardLocation.Deck);
        f.Pay(requiem, CardLocation.Extra);
        f.Bot.ExtraDeck.Add(requiem);
        SmithBody(f, lacrima.Id, 3);
        var wall = f.Enemy.MonsterZone[0];
        typeof(ClientCard).GetProperty("Attack").SetValue(wall, wall.Attack - 600, null);
        f.End(false);
        Check(f.AI.OnSelectEffectYn(lacrima, lacrima.Id * 16) &&
            f.AI.OnSelectCard(new[] { engraver }, 1, 1, HintMsg.Target, false).Single() == engraver,
            "Target Engraver with Lacrima");
        f.Link(lacrima, lacrima.Id * 16, true);
        Check(f.AI.OnSelectOption(new[] { 1190, 1152 }) == 1, "Special Summon Engraver instead of adding it to hand");
        Revive(f, engraver, 4, f.AI.OnSelectPosition(engraver.Id, new[] { CardPosition.FaceUpAttack, CardPosition.FaceUpDefence }));
        f.End(false);
        Check(CaesarMenu(f).Action == MainPhaseAction.MainAction.ToBattlePhase,
            "Keep the attack reduction and enter battle before Caesar");
        f.Duel.Phase = DuelPhase.BattleStep;
        f.AI.OnNewPhase();
        var battle = f.Duel.BattlePhase;
        battle.CanMainPhaseTwo = true;
        var attackers = f.Bot.GetFaceupMonsters().Where(c => c.IsAttack()).ToList();
        Check(attackers.Count == 5 && attackers.Sum(c => c.Attack) - wall.Attack == 7350 &&
            f.Bot.LifePoints == 5700 && f.Enemy.LifePoints == 4850, "Five attackers cover the remaining LP after the paid effects");
        while (f.Enemy.LifePoints > 0 && attackers.Count != 0)
        {
            battle.AttackableCards.Clear();
            foreach (var c in attackers)
            {
                c.ActionIndex[(int)BattlePhaseAction.BattleAction.Attack] = battle.AttackableCards.Count;
                battle.AttackableCards.Add(c);
            }
            var attack = f.AI.OnSelectBattleCmd(battle);
            Check(attack.Action == BattlePhaseAction.BattleAction.Attack, "Continue through the offered battle actions");
            var attacker = attackers[attack.Index];
            int damage = attacker.Attack;
            if (f.Enemy.GetMonsterCount() != 0)
            {
                Check(attacker == zirconia && f.AI.OnSelectCard(new[] { wall }, 1, 1, HintMsg.AttackTarget, true).Single() == wall,
                    "Spend Zirconia's restricted attack on the 2400 ATK Akasuna");
                f.Enemy.MonsterZone[0] = null;
                wall.Location = CardLocation.Grave;
                f.Enemy.Graveyard.Add(wall);
                damage -= wall.Attack;
            }
            attacker.Attacked = true;
            attackers.Remove(attacker);
            f.Enemy.LifePoints -= damage;
        }
        Check(f.Enemy.LifePoints <= 0, "Win on turn four without attacking directly with Zirconia");
    }

    private static void Disconnect()
    {
        var f = new Fixture();
        var spell = f.Hand(C.Dispersion);
        f.Hand(C.InfiniteImpermanence);
        Check(f.Select(Activate(spell, C.Dispersion * 16)) == spell, "Commit a live Dispersion offer");
        var type = typeof(GemKnightExecutor);
        var flags = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
        type.GetMethod("Disconnect", flags).Invoke(f.AI.Executor, new object[] { null });
        Check(Read<System.Threading.CancellationTokenSource>(f, "_lifetime").IsCancellationRequested &&
            Read<object>(f, "_chosen") == null && Read<object>(f, "_committed") == null,
            "Retire the search and all pending selections on disconnect");
    }

    private static void UnknownHand(Fixture f)
    {
        // Only the public count matters for exposure to interruptions.
        for (int i = 0; i < 5; i++)
            f.Enemy.Hand.Add(Card(0, CardLocation.Hand, 1));
    }

    private static void GarnetLink()
    {
        var f = new Fixture();
        UnknownHand(f);
        var nep = f.Add(C.Nepyrim, CardLocation.MonsterZone, 2);
        f.Duel.LastSummonPlayer = 0;
        f.AI.OnSummoning();
        f.Hand(C.AshBlossomJoyousSpring);
        f.Hand(C.InfiniteImpermanence);
        f.Hand(C.CalledByTheGrave);
        f.Hand(C.Garnet);
        var dispersion = f.Add(C.Dispersion, CardLocation.SpellZone);
        f.Link(dispersion, C.Dispersion * 16, true);
        f.AI.OnSelectCard(new[] { Card(C.Armadillo, CardLocation.Deck, 0) }, 1, 1, HintMsg.AddToHand, false);
        f.End(false);
        f.Pay(dispersion, CardLocation.Grave);
        f.Link(nep, C.Nepyrim * 16 + 1, true);
        var arm = f.Add(C.Armadillo, CardLocation.MonsterZone, 1);
        f.AI.OnSummoning();
        f.End(false);
        var hollow = f.Hand(C.Hollow);
        var menu = Activate(hollow, C.Hollow * 16);
        var selected = f.Select(menu, C.MoonOfTheClosedHeaven, C.LittleKnight, C.Masquerena, C.Phantom);
        Check(selected == hollow, "Summon Hollowcore before linking away Armadillo in the Nepyrim opening");
        f.Link(hollow, C.Hollow * 16, true);
        f.Bot.Hand.Remove(hollow);
        hollow.Location = CardLocation.MonsterZone;
        hollow.Sequence = 3;
        hollow.Position = (int)CardPosition.FaceUpAttack;
        f.Bot.MonsterZone[3] = hollow;
        f.AI.OnMove(hollow, 0, (int)CardLocation.Hand, 0, (int)CardLocation.MonsterZone);
        f.Add(C.Fusion, CardLocation.Grave);
        f.End(false);
        Check(f.Select(new MainPhase(), C.Phantom) == f.Extra(C.Phantom), "Link into Phantom with three available bodies");
        var pool = new[] { arm, nep, hollow }.ToList();
        var first = f.AI.OnSelectCard(pool, 1, 1, HintMsg.LinkMaterial, false).Single();
        pool.Remove(first);
        var second = f.AI.OnSelectCard(pool, 1, 1, HintMsg.LinkMaterial, false).Single();
        Check(first != arm && second != arm && first != second, "Preserve Armadillo through both Phantom material prompts");
    }

    private static void ArmadilloSearch(bool brilliant)
    {
        var f = new Fixture();
        UnknownHand(f);
        var nep = f.Add(C.Nepyrim, CardLocation.MonsterZone, 2);
        f.Hand(C.AshBlossomJoyousSpring);
        f.Hand(C.InfiniteImpermanence);
        f.Hand(C.CalledByTheGrave);
        if (brilliant)
        {
            f.Add(C.Brilliant, CardLocation.SpellZone, 1);
            f.Add(C.Seraphinite, CardLocation.MonsterZone, 0);
            f.Add(C.Hollow, CardLocation.Grave);
            f.Add(C.EffectVeiler, CardLocation.Grave);
        }
        else
        {
            f.Hand(C.Garnet);
            f.Duel.LastSummonPlayer = 0;
            f.AI.OnSummoning();
        }
        f.Link(nep, C.Nepyrim * 16, true);
        var dispersion = f.Hand(C.Dispersion);
        f.End(false);
        var menu = Activate(dispersion, C.Dispersion * 16);
        if (!brilliant) Fixture.Offer(menu, nep, C.Nepyrim * 16 + 1);
        Check(f.Select(menu) == dispersion, "Use Dispersion with the Nepyrim normal summon still available");
        f.Link(dispersion, C.Dispersion * 16, true);
        var arm = Card(C.Armadillo, CardLocation.Deck, 0);
        var cards = new[] { Card(C.Hollow, CardLocation.Deck, 0), Card(C.Quartz, CardLocation.Deck, 0), arm };
        Check(f.AI.OnSelectCard(cards, 1, 1, HintMsg.AddToHand, false).Single() == arm,
            "Find Armadillo before Hollowcore with " + (brilliant ? "Seraphinite" : "Garnet"));
    }

    private static void GarnetSearch() { ArmadilloSearch(false); }
    private static void BrilliantSearch() { ArmadilloSearch(true); }

    private static void DrawnEngravers()
    {
        var f = new Fixture();
        UnknownHand(f);
        var spell = f.Hand(C.Tract);
        var first = f.Hand(C.FiendsmithEngraver);
        var second = f.Hand(C.FiendsmithEngraver);
        f.Hand(C.AshBlossomJoyousSpring);
        var trap = f.Hand(C.InfiniteImpermanence);
        Check(f.Select(Activate(spell, C.Tract * 16)) == spell,
            "Use Tract when neither copy of Engraver remains in deck");
        f.Link(spell, C.Tract * 16, true);
        var lurrie = Card(C.Lurrie, CardLocation.Deck, 0);
        var search = new[] { Card(C.LacrimaTheCrimsonTears, CardLocation.Deck, 0), lurrie };
        Check(f.AI.OnSelectCard(search, 1, 1, HintMsg.AddToHand, false).Single() == lurrie,
            "Find Lurrie to preserve a normal summon into Requiem");
        var added = f.Hand(C.Lurrie);
        var choice = f.AI.OnSelectCard(new[] { added, first, trap, second }, 1, 1, HintMsg.Discard, false);
        Check(choice.Count == 1 && (choice.Single() == first || choice.Single() == second),
            "Put an actual drawn Engraver in the Graveyard while keeping Lurrie");
    }

    private static void MasterDiamond()
    {
        var f = new Fixture();
        f.Duel.Turn = 3;
        f.Enemy.LifePoints = 3000;
        var spell = f.Hand(C.Fusion);
        f.Hand(C.Garnet);
        f.Hand(C.Quartz);
        f.Hand(C.Hollow);
        var menu = Activate(spell, C.Fusion * 16);
        menu.CanBattlePhase = true;
        Check(f.Select(menu) == spell,
            "Use Gem-Knight Fusion with three actual Knights for direct lethal");
        f.Link(spell, C.Fusion * 16, true);
        var master = f.Extra(C.Master);
        var options = new[] { f.Extra(C.Rose), master };
        Check(f.AI.OnSelectCard(options, 1, 1, HintMsg.SpSummon, false).Single() == master,
            "Choose Master Diamond when grave bonuses clear the lethal threshold");
    }

    private static void AshProtection()
    {
        var f = new Fixture();
        UnknownHand(f);
        var spell = f.Hand(C.Dispersion);
        var nep = f.Hand(C.Nepyrim);
        f.Hand(C.InfiniteImpermanence);
        f.Hand(C.EffectVeiler);
        f.Hand(C.Raigeki);
        var menu = Activate(spell, C.Dispersion * 16);
        menu.SummonableCards.Add(nep);
        Check(f.Select(menu) == nep, "Preserve the Dispersion search by leading with Nepyrim");
    }

    private static void WipeResponse(bool reverse, bool smallSearch)
    {
        // Public chain after the Gem-Knight board is established. The client
        // offers actual card references in a different order on each branch.
        var f = new Fixture();
        f.OpponentMain();
        f.Hand(C.AshBlossomJoyousSpring);
        f.Hand(C.EffectVeiler);
        f.Hand(C.Fusion);
        f.Add(C.Armadillo, CardLocation.Grave);
        f.Add(C.Dispersion, CardLocation.Grave);
        var hollow = f.Add(C.Hollow, CardLocation.Grave);
        f.Add(C.Dispersion, CardLocation.Grave);
        f.Add(C.Armadillo, CardLocation.Grave);
        f.Add(C.Seraphinite, CardLocation.Grave);
        f.Add(C.Nepyrim, CardLocation.Grave);
        f.Add(C.Fusion, CardLocation.Grave);
        f.Add(C.Rose, CardLocation.MonsterZone, 0);
        var caesar = f.Add(C.DDDWaveHighKingCaesar, CardLocation.MonsterZone, 1);
        caesar.RawOverlays.Add(C.FiendsmithEngraver);
        caesar.RawOverlays.Add(C.FiendsmithsLacrima);
        var ip = f.Add(C.Masquerena, CardLocation.MonsterZone, 2);
        f.Add(C.FiendsmithsSequence, CardLocation.MonsterZone, 3);
        var shadow = f.Add(C.Shadow, CardLocation.MonsterZone, 4);
        f.Add(C.InfiniteImpermanence, CardLocation.SpellZone, 2).Position = (int)CardPosition.FaceDownDefence;
        if (smallSearch)
        {
            var enemy = f.Threat(C.Armadillo);
            f.Link(enemy, C.Armadillo * 16, false);
        }
        else
        {
            var spell = Card(reverse ? C.Raigeki : 53129443, CardLocation.SpellZone, 1);
            spell.Sequence = 2;
            f.Enemy.SpellZone[2] = spell;
            f.Link(spell, 0, false);
        }
        var cards = reverse ? new[] { ip, shadow, hollow } : new[] { hollow, ip, shadow };
        var descs = cards.Select(c => c.Id * 16 + (c == hollow ? 1 : 0)).ToArray();
        int reply = f.AI.OnSelectChain(cards, descs, new[] { false, false, false });
        Check(reply >= 0 && reply < cards.Length && cards[reply] == (smallSearch ? ip : hollow),
            smallSearch ? "Keep the three Graveyard costs against a lone minor search" :
                reverse ? "Choose Hollowcore against Raigeki even when offered last" :
                "Negate Dark Hole before spending I:P or A Bao A Qu");
    }

    private static void DarkHoleResponse() { WipeResponse(false, false); }
    private static void RaigekiResponse() { WipeResponse(true, false); }
    private static void MinorSearchResponse() { WipeResponse(false, true); }

    private static void SpentBrilliant()
    {
        var f = new Fixture();
        f.OpponentMain();
        var hollow = f.Add(C.Hollow, CardLocation.Grave);
        f.Add(C.Quartz, CardLocation.Grave);
        f.Add(C.Nepyrim, CardLocation.Grave);
        f.Add(C.Rose, CardLocation.MonsterZone, 0);
        var ip = f.Add(C.Masquerena, CardLocation.MonsterZone, 1);
        f.Add(C.FiendsmithsSequence, CardLocation.MonsterZone, 2);
        f.Add(C.Brilliant, CardLocation.SpellZone, 2);
        var duster = Card(C.HarpiesFeatherDuster, CardLocation.SpellZone, 1);
        f.Enemy.SpellZone[0] = duster;
        f.Link(duster, 0, false);
        int reply = f.AI.OnSelectChain(new[] { ip, hollow },
            new[] { C.Masquerena * 16, C.Hollow * 16 + 1 }, new[] { false, false });
        Check(reply == -1, "Keep I:P and Hollowcore when Duster only threatens a spent Brilliant Fusion");
    }

    private static void HollowResponse(bool testPayment)
    {
        var f = new Fixture();
        f.OpponentMain();
        f.Hand(C.AshBlossomJoyousSpring);
        f.Hand(C.EffectVeiler);
        f.Hand(C.Fusion);
        f.Add(C.Armadillo, CardLocation.Grave);
        var a = f.Add(C.Dispersion, CardLocation.Grave);
        var hollow = f.Add(C.Hollow, CardLocation.Grave);
        var b = f.Add(C.Dispersion, CardLocation.Grave);
        f.Add(C.Armadillo, CardLocation.Grave);
        var seraphinite = f.Add(C.Seraphinite, CardLocation.Grave);
        var nep = f.Add(C.Nepyrim, CardLocation.Grave);
        var fusion = f.Add(C.Fusion, CardLocation.Grave);
        f.Add(C.Rose, CardLocation.MonsterZone, 0);
        f.Add(C.DDDWaveHighKingCaesar, CardLocation.MonsterZone, 1);
        var ip = f.Add(C.Masquerena, CardLocation.MonsterZone, 2);
        f.Add(C.FiendsmithsSequence, CardLocation.MonsterZone, 3);
        var shadow = f.Add(C.Shadow, CardLocation.MonsterZone, 4);
        var wipe = Card(53129443, CardLocation.SpellZone, 1);
        f.Enemy.SpellZone[2] = wipe;
        f.Link(wipe, 0, false);
        var cards = new[] { hollow, ip, shadow };
        var descs = new[] { C.Hollow * 16 + 1, C.Masquerena * 16, C.Shadow * 16 };
        Check(f.AI.OnSelectChain(cards, descs, new[] { false, false, false }) == 0,
            "Select Hollowcore from the actual three chain offers");
        f.Link(hollow, descs[0], false);
        var offered = new[] { fusion, nep, seraphinite, b, a };
        var paid = f.AI.OnSelectCard(offered, 2, 2, HintMsg.Remove, false);
        if (testPayment)
        {
            Check(paid.Count == 2 && paid.Contains(a) && paid.Contains(b),
                "Pay with two distinct spent Dispersions before recoverable Fusion or monsters");
            return;
        }
        foreach (var card in paid.ToArray()) f.Pay(card, CardLocation.Removed);
        f.Pay(hollow, CardLocation.Removed);
        int next = f.AI.OnSelectChain(new[] { ip, shadow }, new[] { descs[1], descs[2] }, new[] { false, false });
        Check(next == -1, "Do not chain I:P or A Bao to an already answered transient spell");
    }

    private static void HollowPayment() { HollowResponse(true); }
    private static void HoldAfterHollow() { HollowResponse(false); }

    private static void ColdTract()
    {
        var f = new Fixture();
        UnknownHand(f);
        var tract = f.Hand(C.Tract);
        var first = f.Hand(C.FiendsmithEngraver);
        var second = f.Hand(C.FiendsmithEngraver);
        var veil = f.Hand(C.EffectVeiler);
        var called = f.Hand(C.CalledByTheGrave);
        var pool = (System.Threading.SemaphoreSlim)typeof(GemKnightExecutor).GetField("Capacity",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static).GetValue(null);
        int acquired = 0;
        try
        {
            while (acquired < 2 && pool.Wait(0)) acquired++;
            Check(acquired == 2 && pool.CurrentCount == 0, "Saturate the search capacity for one idle menu");
            Check(f.Select(Activate(tract, C.Tract * 16)) == tract,
                "The fallback accepts the actual Tract offer without a search permit");
        }
        finally
        {
            if (acquired > 0) pool.Release(acquired);
        }
        Check(pool.CurrentCount == 2 && Read<object>(f, "_committed") == null,
            "Recover both permits without retaining a speculative commitment");
        f.Bot.Hand.Remove(tract);
        tract.Location = CardLocation.SpellZone;
        tract.Position = (int)CardPosition.FaceUpAttack;
        f.Bot.SpellZone[0] = tract;
        f.AI.OnMove(tract, 0, (int)CardLocation.Hand, 0, (int)CardLocation.SpellZone);
        f.Link(tract, C.Tract * 16, true);
        var target = Card(C.Lurrie, CardLocation.Deck, 0);
        var search = new[] { Card(C.LacrimaTheCrimsonTears, CardLocation.Deck, 0), target };
        Check(f.AI.OnSelectCard(search, 1, 1, HintMsg.AddToHand, false).Single() == target,
            "Find Lurrie through the fallback search");
        var lurrie = f.Hand(C.Lurrie);
        f.AI.OnMove(lurrie, 0, (int)CardLocation.Deck, 0, (int)CardLocation.Hand);
        var cost = f.AI.OnSelectCard(new[] { lurrie, first, second, veil, called }, 1, 1, HintMsg.Discard, false);
        Check(cost.Count == 1 && (cost.Single() == first || cost.Single() == second),
            "Preserve the Lurrie normal summon when both Engravers are drawn and planning timed out");
    }

    private static void ShadowChoice(int life, bool quick, int restriction, int slot, bool full, bool expected)
    {
        var f = new Fixture();
        f.Duel.Turn = 3;
        f.Enemy.LifePoints = life;
        f.AI.OnNewTurn();
        f.AI.OnNewPhase();
        var shadow = f.Add(C.Shadow, CardLocation.MonsterZone, slot);
        var cost = f.Hand(C.Fusion);
        var rose = f.Add(C.Crystal, CardLocation.Grave);
        if (full)
        {
            int[] fillers = { C.Armadillo, C.Garnet, C.Nepyrim, C.Hollow, C.Quartz };
            for (int i = 0; i < fillers.Length; i++)
            {
                if (slot == i) continue;
                var body = f.Add(fillers[i], CardLocation.MonsterZone, i);
                body.Position = (int)CardPosition.FaceUpDefence;
            }
        }
        if (restriction == 34267821)
        {
            var lancea = Card(restriction, CardLocation.Hand, 1);
            f.Link(lancea, restriction * 16 + 1, true);
            f.End(false);
        }
        if (restriction == 30459350 || restriction == 47355498)
        {
            var active = Card(restriction, CardLocation.SpellZone, 1);
            active.Sequence = restriction == 47355498 ? 5 : 0;
            f.Enemy.SpellZone[active.Sequence] = active;
        }
        bool chosen;
        if (quick)
            chosen = f.AI.OnSelectChain(new[] { shadow }, new[] { C.Shadow * 16 }, new[] { false }, 0) == 0;
        else
        {
            var menu = Activate(shadow, C.Shadow * 16);
            menu.CanEndPhase = true;
            menu.CanBattlePhase = true;
            f.Duel.MainPhase = menu;
            var reply = f.AI.OnSelectIdleCmd(menu);
            chosen = reply.Action == MainPhaseAction.MainAction.Activate;
        }
        Check(chosen == expected, "A Bao revival decision at " + life + " LP with restriction " + restriction +
            ", slot " + slot + (full ? ", all main zones occupied" : ", open main zone") +
            (quick ? ", free-chain prompt" : ", idle prompt"));
        if (!chosen) return;
        f.Link(shadow, C.Shadow * 16, false);
        var paid = f.AI.OnSelectCard(new[] { cost }, 1, 1, HintMsg.Discard, false);
        Check(paid.Single() == cost, "A Bao pays the exact Fusion offered");
        f.Pay(cost, CardLocation.Grave);
        var options = new[] { C.Shadow * 16 + 2, C.Shadow * 16 + 3 };
        Check(f.AI.OnSelectOption(options) == 1, "Pick the offered temporary banish and revival mode");
        f.Duel.SolvingChainIndex = 1;
        f.Pay(shadow, CardLocation.Removed);
        var pick = f.AI.OnSelectCard(new[] { rose }, 1, 1, HintMsg.SpSummon, false);
        Check(pick.Single() == rose, "Revive the actual Crystal Rose after A Bao leaves");
    }

    private static void ShadowIdleLethal() { ShadowChoice(2100, false, 0, 5, false, false); }
    private static void ShadowQuickLethal() { ShadowChoice(2100, true, 0, 5, false, false); }
    private static void ShadowLive() { ShadowChoice(8000, false, 0, 5, false, true); }
    private static void ShadowQuickLive() { ShadowChoice(8000, true, 0, 5, false, true); }
    private static void ShadowMainSlot() { ShadowChoice(8000, false, 0, 2, true, true); }
    private static void ShadowFull() { ShadowChoice(8000, false, 0, 5, true, false); }

    private static void ShadowLock(int id)
    {
        foreach (bool quick in new[] { false, true })
            foreach (int life in new[] { 8000, 2100 })
                ShadowChoice(life, quick, id, 5, false, false);
    }

    private static void ShadowLancea() { ShadowLock(34267821); }
    private static void ShadowIronWall() { ShadowLock(30459350); }
    private static void ShadowNecrovalley() { ShadowLock(47355498); }

    private static void ShadowDestroy()
    {
        var f = new Fixture();
        f.OpponentMain();
        var shadow = f.Add(C.Shadow, CardLocation.MonsterZone, 5);
        var cost = f.Hand(C.Fusion);
        var monster = f.Threat(84815190);
        f.Link(monster, 84815190 * 16, false);
        Check(f.AI.OnSelectChain(new[] { shadow }, new[] { C.Shadow * 16 }, new[] { false }) == 0,
            "Keep A Bao's live opposing-turn destruction response");
        f.Link(shadow, C.Shadow * 16, false);
        Check(f.AI.OnSelectCard(new[] { cost }, 1, 1, HintMsg.Discard, false).Single() == cost,
            "Pay the offered discard for destruction");
        f.Pay(cost, CardLocation.Grave);
        Check(f.AI.OnSelectOption(new[] { C.Shadow * 16 + 3, C.Shadow * 16 + 2 }) == 1,
            "Use the destruction index even in a reversed option list");
        f.Duel.SolvingChainIndex = 2;
        Check(f.AI.OnSelectCard(new[] { shadow, monster }, 1, 1, HintMsg.Destroy, false).Single() == monster,
            "Destroy the opposing live target");
    }

    private static void EmergencySet()
    {
        foreach (int life in new[] { 4600, 8000 })
        {
            var f = new Fixture();
            f.Duel.Turn = 10;
            f.Bot.LifePoints = life;
            f.AI.OnNewTurn();
            f.AI.OnNewPhase();
            var menu = f.Duel.MainPhase = new MainPhase { CanEndPhase = true, CanBattlePhase = true };
            foreach (int id in new[] { C.EffectVeiler, C.Lazuli })
            {
                var card = f.Hand(id);
                card.ActionIndex[(int)MainPhaseAction.MainAction.SetMonster] = menu.MonsterSetableCards.Count;
                menu.MonsterSetableCards.Add(card);
                menu.SummonableCards.Add(card);
            }
            f.Threat(7894706, 2);
            f.Add(7394770, CardLocation.SpellZone, 2);
            f.Enemy.SpellZone[5] = Card(65861210, CardLocation.SpellZone, 1);
            var action = f.AI.OnSelectIdleCmd(menu);
            Check((action.Action == MainPhaseAction.MainAction.SetMonster) == (life == 4600),
                "Use the spare body only against visible lethal, LP " + life);
        }
    }

    private static void LazuliAfterSearch()
    {
        foreach (string state in new[] { "Ash", "Droll", "disabled", "lock", "disabled lock", "missing", "no LP" })
        {
            var f = new Fixture();
            var nep = f.Add(C.Nepyrim, CardLocation.MonsterZone, 2);
            var lazuli = f.Hand(C.Lazuli);
            f.Hand(C.EffectVeiler);
            f.Duel.LastSummonPlayer = 0;
            f.AI.OnSummoning();
            if (state == "Droll" || state == "no LP")
            {
                f.Link(Card(94145021, CardLocation.Hand, 1), 94145021 * 16, true);
                f.End(false);
            }
            else
            {
                f.Link(nep, C.Nepyrim * 16, true);
                f.End(true);
            }
            if (state == "lock" || state == "disabled lock")
            {
                var blocker = f.Threat(C.FossilDyna);
                typeof(ClientCard).GetProperty("Disabled").SetValue(blocker, state == "disabled lock" ? 1 : 0, null);
            }
            if (state == "disabled")
                typeof(ClientCard).GetProperty("Disabled").SetValue(nep, 1, null);
            if (state == "missing")
                f.Bot.ExtraDeck.Remove(f.Extra(C.Phantom));
            if (state == "no LP")
                f.Bot.LifePoints = 1000;
            var selected = f.Select(Activate(nep, C.Nepyrim * 16 + 1));
            bool extend = state == "Ash" || state == "Droll";
            Check(extend ? selected == nep : selected == null, "Lazuli extension after " + state);
            if (!extend)
                continue;
            f.Link(nep, C.Nepyrim * 16 + 1, true);
            Check(f.AI.OnSelectCard(new[] { lazuli }, 1, 1, HintMsg.Summon, false).Single() == lazuli,
                "Use the offered Lazuli for the additional Normal Summon");
            f.Bot.Hand.Remove(lazuli);
            lazuli.Location = CardLocation.MonsterZone;
            lazuli.Sequence = 3;
            lazuli.Position = (int)CardPosition.FaceUpAttack;
            f.Bot.MonsterZone[3] = lazuli;
            f.AI.OnMove(lazuli, 0, (int)CardLocation.Hand, 0, (int)CardLocation.MonsterZone);
            f.AI.OnSummoning();
            f.End(false);
            Check(f.Select(new MainPhase(), C.Phantom) == f.Extra(C.Phantom),
                "Link Nepyrim and Lazuli after the interrupted search");
            var pair = f.AI.OnSelectCard(new[] { lazuli, nep }, 2, 2, HintMsg.LinkMaterial, false);
            Check(pair.Count == 2 && pair.Contains(lazuli) && pair.Contains(nep), "Use both offered material identities");
            f.AI.CleanSelectMaterials();
            f.Pay(nep, CardLocation.Grave);
            f.Pay(lazuli, CardLocation.Grave);
            var phantom = f.Add(C.Phantom, CardLocation.MonsterZone, 5);
            Check(f.Select(Activate(phantom, C.Phantom * 16 + 1)) == phantom,
                "Pay Phantom when the recycle pair remains");
            f.Bot.LifePoints -= 1000;
            f.Link(phantom, C.Phantom * 16 + 1, true);
            var rose = f.Extra(C.Rose);
            var got = f.AI.OnSelectCard(new[] { f.Extra(C.Zirconia), rose }, 1, 1, HintMsg.SpSummon, false).Single();
            Check(got == rose,
                "Use the legal Fairy plus Knight for Lady Rose " + got.Id);
            var recycled = f.AI.OnSelectCard(new[] { nep, lazuli }, 2, 2, HintMsg.FusionMaterial, false);
            Check(recycled.Count == 2 && recycled.Contains(nep) && recycled.Contains(lazuli),
                "Recycle Nepyrim and Lazuli without counting a Lazuli trigger");
        }
    }

    private static void StrandedPhantom()
    {
        foreach (string state in new[] { "Impermanence", "healthy", "tax", "tax then Droll", "battle", "no Lady", "no Quartz", "unspent", "Fusion negated", "Lazuli" })
        {
            var f = new Fixture();
            var sequence = f.Add(C.FiendsmithsSequence, CardLocation.MonsterZone, 2);
            var crystal = f.Add(C.Crystal, CardLocation.MonsterZone, 3);
            var sprind = f.Add(C.Sprind, CardLocation.MonsterZone, 4);
            var phantom = f.Add(C.Phantom, CardLocation.MonsterZone, 6);
            f.Add(C.Hollow, CardLocation.Grave);
            f.Add(C.Hollow, CardLocation.Grave);
            f.Add(C.Dispersion, CardLocation.Grave);
            var fusion = f.Hand(C.Fusion);
            var nep = f.Hand(C.Nepyrim);
            var quartz = state == "no Quartz" ? null : f.Hand(state == "Lazuli" ? C.Lazuli : C.Quartz);
            f.Hand(C.EffectVeiler);
            if (state != "healthy")
                typeof(ClientCard).GetProperty("Disabled").SetValue(phantom, 1, null);
            if (state != "unspent")
            {
                f.Link(sequence, C.FiendsmithsSequence * 16, true);
                f.End(false);
            }
            if (state == "tax" || state == "tax then Droll")
            {
                f.Link(Card(C.MaxxC, CardLocation.Hand, 1), C.MaxxC * 16, true);
                f.End(false);
                if (state == "tax then Droll")
                {
                    f.Link(Card(94145021, CardLocation.Hand, 1), 94145021 * 16, true);
                    f.End(false);
                }
            }
            if (state == "no Lady") f.Bot.ExtraDeck.Remove(f.Extra(C.Rose));
            if (state == "battle") f.Duel.Turn = 3;
            var menu = Activate(fusion, C.Fusion * 16);
            menu.CanBattlePhase = state == "battle";
            var choice = f.Select(menu, C.Shadow);
            bool recover = state == "Impermanence" || state == "Fusion negated" || state == "Lazuli" || state == "tax then Droll";
            Check(recover ? choice == fusion : choice == null, "Use only the stranded Phantom recovery after " + state);
            if (!recover) continue;
            f.Link(fusion, C.Fusion * 16, true);
            if (state == "Fusion negated")
            {
                f.End(true);
                Check(f.Select(new MainPhase(), C.Shadow) == null, "Reassess after the Fusion failed");
                continue;
            }
            var rose = f.Extra(C.Rose);
            Check(f.AI.OnSelectCard(new[] { f.Extra(C.Seraphinite), rose }, 1, 1, HintMsg.SpSummon, false).Single() == rose,
                "Restore the Fusion for Hollowcore");
            var materials = f.AI.OnSelectCard(new[] { quartz, nep }, 2, 2, HintMsg.FusionMaterial, false);
            Check(materials.Contains(nep) && materials.Contains(quartz), "Use the two held Knights");
            f.Pay(quartz, CardLocation.Grave);
            f.Pay(nep, CardLocation.Grave);
            f.Pay(fusion, CardLocation.Grave);
            f.Add(C.Rose, CardLocation.MonsterZone, 1);
            f.End(false);
            Check(f.Select(new MainPhase(), C.Shadow) == f.Extra(C.Shadow), "Finish with Shadow after Lady resolves");
            var offered = new[] { sequence, crystal, phantom, rose }.ToList();
            var first = f.AI.OnSelectCard(offered, 1, 1, HintMsg.LinkMaterial, false).Single();
            offered.Remove(first);
            var second = f.AI.OnSelectCard(offered, 1, 1, HintMsg.LinkMaterial, false).Single();
            Check(first != second && new[] { first, second }.Contains(sequence) && new[] { first, second }.Contains(phantom) &&
                f.Bot.MonsterZone[4] == sprind, "Use the Fiend and the disabled Phantom while preserving Sprind and Lady");
        }
    }

    private static void TwoNepyrim()
    {
        foreach (bool reversed in new[] { false, true })
        {
            var f = new Fixture();
            var first = f.Add(C.Nepyrim, CardLocation.MonsterZone, 0);
            typeof(ClientCard).GetProperty("Disabled").SetValue(first, 1, null);
            var second = f.Add(C.Nepyrim, CardLocation.MonsterZone, 2);
            var seraphinite = f.Add(C.Seraphinite, CardLocation.MonsterZone, 3);
            f.Add(C.Hollow, CardLocation.Grave);
            f.Hand(C.InfiniteImpermanence);
            Check(f.Select(new MainPhase(), C.Masquerena, C.Phantom) == f.Extra(C.Phantom),
                "Phantom remains possible after Impermanence on one Nepyrim");
            var pool = new[] { first, seraphinite, second }.ToList();
            if (reversed)
                pool.Reverse();
            var one = f.AI.OnSelectCard(pool, 1, 1, HintMsg.LinkMaterial, false).Single();
            pool.Remove(one);
            var two = f.AI.OnSelectCard(pool, 1, 1, HintMsg.LinkMaterial, false).Single();
            Check(one != two && one.Id == C.Nepyrim && two.Id == C.Nepyrim,
                "Keep Seraphinite by paying two distinct Nepyrim cards");
        }
    }

    private static Fixture Crisis(int lp = 1900)
    {
        var f = new Fixture();
        f.Duel.Turn = 11;
        f.AI.OnNewTurn();
        f.AI.OnNewPhase();
        f.Bot.LifePoints = lp;
        f.Threat(7894706, 2);
        return f;
    }

    private static void CrystalPayment(bool linked, bool subset)
    {
        var f = Crisis();
        var rose = f.Add(C.Rose, CardLocation.Grave);
        var sera = f.Add(C.Seraphinite, CardLocation.Grave);
        var zir = f.Add(C.Zirconia, CardLocation.Grave);
        var crystal = f.Add(C.Crystal, CardLocation.Grave);
        f.Add(C.FiendsmithsLacrima, CardLocation.Removed);
        var hand = f.Hand(C.Fusion);
        var gy = f.Add(C.Fusion, CardLocation.Grave);
        var trap = f.Add(C.InfiniteImpermanence, CardLocation.SpellZone, 1);
        trap.Position = (int)CardPosition.FaceDownDefence;
        f.Add(C.Brilliant, CardLocation.SpellZone, 2);
        f.Enemy.SpellZone[5] = Card(65861210, CardLocation.SpellZone, 1);
        var menu = Activate(crystal, 0);
        menu.CanBattlePhase = true;
        menu.CanEndPhase = true;
        menu.SpellSetableCards.Add(hand);
        Fixture.Offer(menu, gy, 0);
        Fixture.Offer(menu, trap, 0);
        f.Duel.MainPhase = menu;
        var action = f.AI.OnSelectIdleCmd(menu);
        Check(action.Action == MainPhaseAction.MainAction.Activate && menu.ActivableCards[action.Index] == crystal,
            "Crystal under lethal after exhausted engine");
        if (linked) f.Link(crystal, 0, false);
        var offer = subset ? new[] { rose, sera } : new[] { rose, sera, zir };
        var chosen = f.AI.OnSelectCard(offer, 1, 1, HintMsg.Remove, false).Single();
        Check(chosen == (subset ? sera : zir), "cost drawn only from offered fuel, linked=" + linked + " subset=" + subset);
        f.Pay(chosen, CardLocation.Removed);
        if (!linked) f.Link(crystal, 0, true);
        f.End(true);
        Check(f.Select(Activate(crystal, 0)) == null, "negated revival cost paid, no second use");
    }

    private static void TestCrystal()
    {
        foreach (bool linked in new[] { false, true })
        {
            var f = new Fixture();
            var crystal = f.Add(C.Crystal, CardLocation.Grave);
            var lady = f.Add(C.Rose, CardLocation.Grave);
            var lacrima = f.Add(C.FiendsmithsLacrima, CardLocation.Grave);
            Check(f.Select(Activate(crystal, 0)) == crystal, "Ordinary Crystal revival with Lacrima available");
            if (linked) f.Link(crystal, 0, false);
            var chosen = f.AI.OnSelectCard(new[] { lady, lacrima }, 1, 1, HintMsg.Remove, false).Single();
            Check(chosen == lacrima, "Preserve Lady on the ordinary Crystal revival, linked=" + linked);
        }
        foreach (bool linked in new[] { false, true })
            foreach (bool subset in new[] { false, true }) CrystalPayment(linked, subset);
        foreach (var fuel in new[] { C.Rose, C.Master, C.Seraphinite, C.Zirconia, C.FiendsmithsLacrima, C.Phantom, C.Fusion })
        {
            foreach (int lp in new[] { 5000, 5001 })
            {
                var f = Crisis(lp);
                var rose = f.Add(C.Crystal, CardLocation.Grave);
                f.Add(fuel, CardLocation.Grave);
                var chosen = f.Select(Activate(rose, 0));
                bool expect = fuel == C.FiendsmithsLacrima ||
                    lp == 5000 && fuel != C.Phantom && fuel != C.Fusion && fuel != C.Rose;
                Check((chosen == rose) == expect, "GY fuel " + fuel + " at LP " + lp);
            }
        }
        foreach (int id in new[] { 47355498, 73599290, 5851097, 30459350, 34267821, 42009836, 47084486,
            59509952, 65403020, 88240808, 97940434, 30241314 })
        foreach (bool disabled in new[] { false, true })
        {
            var f = Crisis();
            var crystal = f.Add(C.Crystal, CardLocation.Grave);
            f.Add(C.Zirconia, CardLocation.Grave);
            if (id == 34267821)
            {
                f.Link(Card(id, CardLocation.Hand, 1), id * 16 + 1, true);
                f.End(disabled);
            }
            else
            {
                bool continuous = new[] { 47355498, 73599290, 5851097, 30459350, 30241314 }.Contains(id);
                var card = continuous ? Card(id, CardLocation.SpellZone, 1) : f.Threat(id, 3);
                if (continuous) f.Enemy.SpellZone[card.Sequence = id == 47355498 ? 5 : 1] = card;
                typeof(ClientCard).GetProperty("Disabled").SetValue(card, disabled ? 1 : 0, null);
            }
            bool expect = (disabled || id == 30241314);
            Check((f.Select(Activate(crystal, 0)) == crystal) == expect,
                "active and disabled restriction " + id + " disabled=" + disabled);
        }
        foreach (string test in new[] { "wrong-desc", "monster", "def", "hidden", "blocked", "not-offered",
            "used-field", "queue", "other-chain", "engine", "disabled", "set", "main2", "no-cost" })
        {
            var f = Crisis();
            var crystal = f.Add(C.Crystal, CardLocation.Grave);
            if (test != "no-cost") f.Add(C.Seraphinite, CardLocation.Grave);
            var menu = test == "not-offered" ? new MainPhase() : Activate(crystal, test == "wrong-desc" ? C.Crystal * 16 + 1 : 0);
            menu.CanEndPhase = true;
            if (test == "monster") f.Add(C.Lazuli, CardLocation.MonsterZone, 1).Position = (int)CardPosition.FaceDownDefence;
            if (test == "def") f.Enemy.MonsterZone[2].Position = (int)CardPosition.FaceUpDefence;
            if (test == "hidden") f.Enemy.MonsterZone[2].Position = (int)CardPosition.FaceDownDefence;
            if (test == "disabled") typeof(ClientCard).GetProperty("Disabled").SetValue(crystal, 1, null);
            if (test == "main2") f.Duel.Phase = DuelPhase.Main2;
            if (test == "used-field")
            {
                crystal.Location = CardLocation.MonsterZone;
                f.Link(crystal, 0, true);
                f.End(false);
                crystal.Location = CardLocation.Grave;
            }
            if (test == "other-chain") f.Link(Card(14558127, CardLocation.Hand, 1), 0, false);
            if (test == "engine") Fixture.Offer(menu, f.Hand(C.Raigeki), 0);
            if (test == "blocked")
            {
                var shangri = f.Threat(73542331, 1);
                f.AI.Executor.OnHintZone(1, 31 << 16);
                f.Link(shangri, 0, true);
                f.End(false);
            }
            if (test == "set")
            {
                foreach (int id in new[] { C.EffectVeiler, C.Lazuli })
                {
                    var c = f.Hand(id);
                    c.ActionIndex[(int)MainPhaseAction.MainAction.SetMonster] = menu.MonsterSetableCards.Count;
                    menu.MonsterSetableCards.Add(c);
                    menu.SummonableCards.Add(c);
                }
            }
            f.Duel.MainPhase = menu;
            var gate = (System.Threading.SemaphoreSlim)typeof(GemKnightExecutor).GetField("Capacity",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static).GetValue(null);
            if (test == "queue")
            {
                gate.Wait();
                gate.Wait();
            }
            MainPhaseAction action;
            try
            {
                action = f.AI.OnSelectIdleCmd(menu);
            }
            finally
            {
                if (test == "queue") gate.Release(2);
            }
            if (test == "set")
                Check(action.Action == MainPhaseAction.MainAction.SetMonster && menu.MonsterSetableCards[action.Index].Id == C.Lazuli,
                    "Lazuli set before Veiler and recovery");
            else if (test == "engine")
                Check(action.Action == MainPhaseAction.MainAction.Activate && menu.ActivableCards[action.Index].Id == C.Raigeki,
                    "Board clear before revival");
            else
                Check((action.Action == MainPhaseAction.MainAction.Activate && menu.ActivableCards[action.Index] == crystal)
                    == ((test == "queue" || test == "used-field" || test == "main2")), "gate " + test);
        }
    }

    private static void PreservePhantomPair()
    {
        foreach (int partner in new[] { C.Nepyrim, C.Lazuli })
        foreach (string state in new[] { "board", "Maxx C", "Fuwalos", "Droll", "short", "Dispersion", "Lady" })
        {
            var f = new Fixture();
            var nep = f.Add(C.Nepyrim, CardLocation.MonsterZone, 1);
            f.Add(partner, CardLocation.MonsterZone, 2);
            if (state == "board") f.Threat(15291624);
            else
            {
                int id = state == "Maxx C" ? C.MaxxC : state == "Fuwalos" ? 42141493 : 94145021;
                f.Link(Card(id, CardLocation.Hand, 1), id * 16, true);
                f.End(false);
            }
            if (state == "Dispersion")
            {
                f.Hand(C.Dispersion);
                f.Add(C.Fusion, CardLocation.Grave);
            }
            if (state == "Lady") f.Add(C.Rose, CardLocation.MonsterZone, 3);
            f.Bot.LifePoints = state == "short" ? 1000 : 1001;
            var choice = f.Select(new MainPhase(), C.Phantom);
            Check((choice == f.Extra(C.Phantom)) == (state == "Droll"), "Recheck Phantom recovery under " + state);
            if (choice == null) continue;
            var second = f.Bot.MonsterZone[2];
            var pair = f.AI.OnSelectCard(new[] { nep, second }, 2, 2, HintMsg.LinkMaterial, false);
            Check(pair.Count == 2 && pair.Contains(nep) && pair.Contains(second), "Link with both offered cards");
            f.AI.CleanSelectMaterials();
            f.Pay(nep, CardLocation.Grave);
            f.Pay(second, CardLocation.Grave);
            var phantom = f.Add(C.Phantom, CardLocation.MonsterZone, 5);
            Check(f.Select(Activate(phantom, C.Phantom * 16 + 1)) == phantom, "Recycle through Droll above 1000 LP");
            f.Link(phantom, C.Phantom * 16 + 1, true);
            var first = f.AI.OnSelectCard(new[] { second, nep }, 1, 1, HintMsg.FusionMaterial, false).Single();
            var other = first == nep ? second : nep;
            Check(f.AI.OnSelectCard(new[] { other }, 1, 1, HintMsg.FusionMaterial, false).Single() == other,
                "Pay from the fresh second offer even with two matching names");
        }
    }

    private static void DrollBattleNormal()
    {
        // Route 02 after the first Normal Summon. Droll follows the
        // Dispersion search, before there is a Fusion in the Graveyard.
        foreach (int partner in new[] { C.Lazuli, C.Nepyrim })
        foreach (int life in new[] { 1000, 8000 })
        {
            var f = new Fixture();
            f.GoSecond(46986414); // Dark Magician, 2500 ATK
            f.Bot.LifePoints = life;
            var nep = f.Add(C.Nepyrim, CardLocation.MonsterZone, 1);
            var spare = f.Hand(partner);
            foreach (int id in new[] { C.AshBlossomJoyousSpring, C.EffectVeiler, C.InfiniteImpermanence, C.InfiniteImpermanence })
                f.Hand(id);
            f.Duel.LastSummonPlayer = 0;
            f.AI.OnSummoning();
            Check(f.AI.OnSelectEffectYn(nep, C.Nepyrim * 16), "Start the Nepyrim search before Droll");
            f.Link(nep, C.Nepyrim * 16, true);
            var dispersion = Card(C.Dispersion, CardLocation.Deck, 0);
            var search = new[] { Card(C.Hollow, CardLocation.Deck, 0), dispersion };
            Check(f.AI.OnSelectCard(search, 1, 1, HintMsg.AddToHand, false).Single() == dispersion,
                "Open with Dispersion before the search lock");
            var held = f.Hand(C.Dispersion);
            f.End(false);
            f.Link(Card(94145021, CardLocation.Hand, 1), 94145021 * 16, true);
            f.End(false);

            var menu = Activate(held, C.Dispersion * 16);
            Fixture.Offer(menu, nep, C.Nepyrim * 16 + 1);
            menu.CanBattlePhase = true;
            var selected = f.Select(menu);
            if (life == 1000)
            {
                Check(selected == held && !f.AI.HaveSelectedCards(),
                    "Keep the hand and field Fusion available when Phantom would cost all remaining LP");
                continue;
            }
            Check(selected == nep, "Use Nepyrim's extra Normal Summon into Dark Magician under Droll with " + spare.Name);
            f.Link(nep, C.Nepyrim * 16 + 1, true);
            Check(f.AI.OnSelectCard(new[] { spare }, 1, 1, HintMsg.Summon, false).Single() == spare,
                "Normal Summon the offered partner from hand");
            f.Bot.Hand.Remove(spare);
            spare.Location = CardLocation.MonsterZone;
            spare.Sequence = 2;
            spare.Position = (int)CardPosition.FaceUpAttack;
            f.Bot.MonsterZone[2] = spare;
            f.AI.OnMove(spare, 0, (int)CardLocation.Hand, 0, (int)CardLocation.MonsterZone);
            f.AI.OnSummoning();
            f.End(false);
            var follow = Activate(held, C.Dispersion * 16);
            follow.CanBattlePhase = true;
            Check(f.Select(follow, C.Masquerena, C.Phantom) == f.Extra(C.Phantom),
                "Follow the extra Normal Summon with Phantom despite held Dispersion");
        }
    }

    private static void DrollAfterDrawEffect()
    {
        foreach (string state in new[] { "Ash", "negated Droll", "Necrovalley", "Maxx C", "Fuwalos" })
        {
            var f = new Fixture();
            bool fuwalos = state == "Fuwalos";
            if (!fuwalos) f.GoSecond(46986414); // Fuwalos requires an empty opposing field.
            if (state == "Necrovalley")
            {
                var valley = Card(C.Necrovalley, CardLocation.SpellZone, 1);
                f.Enemy.SpellZone[valley.Sequence = 5] = valley;
            }
            int tax = fuwalos ? 42141493 : C.MaxxC;
            f.Link(Card(tax, CardLocation.Hand, 1), tax * 16, true);
            f.End(false);
            var nep = f.Add(C.Nepyrim, CardLocation.MonsterZone, 1);
            var lazuli = f.Hand(C.Lazuli);
            f.Hand(C.AshBlossomJoyousSpring);
            f.Hand(C.EffectVeiler);
            f.Hand(C.InfiniteImpermanence);
            if (!fuwalos) f.Hand(C.InfiniteImpermanence);
            f.Duel.LastSummonPlayer = 0;
            f.AI.OnSummoning();
            f.Link(nep, C.Nepyrim * 16, false);
            var menu = new MainPhase { CanBattlePhase = !fuwalos };
            if (state == "Ash")
            {
                f.Link(Card(C.AshBlossomJoyousSpring, CardLocation.Hand, 1), 0, true);
                f.AI.OnChainSolved(2);
                f.End(true, 1);
            }
            else
            {
                Fixture.Offer(menu, f.Hand(C.Dispersion), C.Dispersion * 16);
                f.End(false);
                f.Link(Card(94145021, CardLocation.Hand, 1), 94145021 * 16, true);
                f.End(state == "negated Droll");
            }
            Fixture.Offer(menu, nep, C.Nepyrim * 16 + 1);
            bool extend = state == "Maxx C" || fuwalos;
            Check((f.Select(menu) == nep) == extend, "Reassess the extra Normal Summon after " + state);
            if (!extend) continue;
            f.Link(nep, C.Nepyrim * 16 + 1, true);
            Check(f.AI.OnSelectCard(new[] { lazuli }, 1, 1, HintMsg.Summon, false).Single() == lazuli,
                "Use the offered Lazuli while both players cannot draw");
            f.Bot.Hand.Remove(lazuli);
            lazuli.Location = CardLocation.MonsterZone;
            lazuli.Position = (int)CardPosition.FaceUpAttack;
            f.Bot.MonsterZone[lazuli.Sequence = 2] = lazuli;
            f.AI.OnMove(lazuli, 0, (int)CardLocation.Hand, 0, (int)CardLocation.MonsterZone);
            f.AI.OnSummoning();
            f.End(false);
            var follow = Activate(f.Bot.Hand.Single(c => c.Id == C.Dispersion), C.Dispersion * 16);
            follow.CanBattlePhase = !fuwalos;
            Check(f.Select(follow, C.Phantom) == f.Extra(C.Phantom),
                "Droll prevents the opposing draw on the Phantom Link under " + state);
        }
    }

    private static void DrawEffectReset()
    {
        var f = new Fixture();
        f.GoSecond(46986414);
        f.Add(C.DDDWaveHighKingCaesar, CardLocation.MonsterZone, 2);
        f.Add(C.Fusion, CardLocation.Grave);
        foreach (bool locked in new[] { true, false })
        {
            f.Link(Card(C.MaxxC, CardLocation.Hand, 1), C.MaxxC * 16, true);
            f.End(false);
            var spell = f.Hand(C.Dispersion);
            if (locked)
            {
                f.Link(Card(94145021, CardLocation.Hand, 1), 94145021 * 16, true);
                f.End(false);
            }
            var menu = Activate(spell, C.Dispersion * 16);
            menu.CanBattlePhase = true;
            Check((f.Select(menu) == spell) == locked,
                "With Caesar established, only stop for a live opposing draw effect, locked=" + locked);
            if (!locked) continue;
            f.Pay(spell, CardLocation.SpellZone);
            f.Bot.SpellZone[spell.Sequence = 1] = spell;
            f.Link(spell, C.Dispersion * 16, true);
            f.End(true);
            f.Pay(spell, CardLocation.Grave);
            f.Duel.Turn += 2;
            f.AI.OnNewTurn();
            f.AI.OnNewPhase();
        }
    }

    private static void DrollBattlePair()
    {
        foreach (int partner in new[] { C.Nepyrim, C.Lazuli })
        foreach (string state in new[] { "3000 ATK", "1000 LP", "no battle", "Maxx C", "Necrovalley", "live", "reverse" })
        {
            var f = new Fixture();
            f.GoSecond(state == "3000 ATK" ? 89631139 : 46986414);
            var nep = f.Add(C.Nepyrim, CardLocation.MonsterZone, 1);
            var other = f.Add(partner, CardLocation.MonsterZone, 2);
            int interruption = state == "Maxx C" ? C.MaxxC : 94145021;
            f.Link(Card(interruption, CardLocation.Hand, 1), interruption * 16, true);
            f.End(false);
            if (state == "1000 LP") f.Bot.LifePoints = 1000;
            if (state == "Necrovalley")
            {
                var valley = Card(C.Necrovalley, CardLocation.SpellZone, 1);
                f.Enemy.SpellZone[valley.Sequence = 5] = valley;
            }
            bool reverse = state == "reverse";
            bool recover = state == "live" || reverse;
            var menu = new MainPhase { CanBattlePhase = state != "no battle" };
            var offered = reverse ? new[] { C.Phantom, C.Masquerena } : new[] { C.Masquerena, C.Phantom };
            var action = f.Select(menu, offered);
            Check(recover ? action == f.Extra(C.Phantom) : action == null && !f.AI.HaveSelectedCards(),
                "Recheck the turn-two Phantom pair with " + other.Name + " under " + state);
            if (!recover) continue;

            var bodies = reverse ? new[] { other, nep } : new[] { nep, other };
            var link = f.AI.OnSelectCard(bodies, 2, 2, HintMsg.LinkMaterial, false);
            Check(link.Count == 2 && link.Contains(nep) && link.Contains(other), "Link the two distinct offered Gems");
            f.AI.CleanSelectMaterials();
            foreach (var card in link) f.Pay(card, CardLocation.Grave);
            var phantom = f.Add(C.Phantom, CardLocation.MonsterZone, 5);
            var recycle = Activate(phantom, C.Phantom * 16 + 1);
            recycle.CanBattlePhase = true;
            Check(f.Select(recycle) == phantom, "Use Phantom's Fusion effect through Droll");
            f.Bot.LifePoints -= 1000;
            f.Link(phantom, C.Phantom * 16 + 1, true);
            var choices = new[] { f.Extra(C.Seraphinite), f.Extra(C.Rose) }.ToList();
            if (partner == C.Lazuli) choices.Add(f.Extra(C.Zirconia));
            if (reverse) choices.Reverse();
            Check(f.AI.OnSelectCard(choices, 1, 1, HintMsg.SpSummon, false).Single() == f.Extra(C.Rose),
                "Lady Rose can beat the 2500 ATK blocker");
            var materials = f.AI.OnSelectCard(bodies, 2, 2, HintMsg.FusionMaterial, false);
            Check(materials.Count == 2 && materials.Contains(nep) && materials.Contains(other) && f.Bot.LifePoints == 7000,
                "Pay 1000 LP and recycle both Link materials");
            foreach (var card in materials) f.Pay(card, CardLocation.Deck);
            PhantomBattle(f, phantom, C.Rose);
        }
    }

    private static void PhantomBattle(Fixture f, ClientCard phantom, int targetId, int slot = 2, int bonus = 0)
    {
        var fusion = f.Add(targetId, CardLocation.MonsterZone, slot);
        f.AI.OnMove(fusion, 0, (int)CardLocation.Extra, 0, (int)CardLocation.MonsterZone);
        if (bonus > 0) typeof(ClientCard).GetProperty("Attack").SetValue(fusion, fusion.Attack + bonus, null);
        f.End(false, f.Duel.SolvingChainIndex);
        f.Duel.Phase = DuelPhase.BattleStep;
        f.AI.OnNewPhase();
        var battle = f.Duel.BattlePhase;
        battle.CanMainPhaseTwo = true;
        battle.AttackableCards.Add(phantom);
        battle.AttackableCards.Add(fusion);
        fusion.ActionIndex[(int)BattlePhaseAction.BattleAction.Attack] = 1;
        var attack = f.AI.OnSelectBattleCmd(battle);
        var target = f.Enemy.MonsterZone[0];
        Check(attack.Action == BattlePhaseAction.BattleAction.Attack && attack.Index == 1 &&
            f.AI.OnSelectCard(new[] { target }, 1, 1, HintMsg.AttackTarget, true).Single() == target,
            "Use " + fusion.Name + " against " + target.Name + " and save Phantom for the open lane");
    }

    private static void ArmadilloThroughDroll()
    {
        // Route 01 has a Rock even without Lazuli. Hollowcore is the Knight.
        var f = new Fixture();
        f.GoSecond(65957473); // Metal Armored Bug, 2800 ATK
        var arm = f.Add(C.Armadillo, CardLocation.MonsterZone, 1);
        foreach (int id in new[] { C.AshBlossomJoyousSpring, C.EffectVeiler, C.MaxxC, C.InfiniteImpermanence, C.InfiniteImpermanence })
            f.Hand(id);
        f.Duel.LastSummonPlayer = 0;
        f.AI.OnSummoning();
        Check(f.AI.OnSelectEffectYn(arm, C.Armadillo * 16), "Use the Armadillo opener");
        f.Link(arm, C.Armadillo * 16, true);
        var choices = new[] { Card(C.Nepyrim, CardLocation.Deck, 0), Card(C.Hollow, CardLocation.Deck, 0) };
        Check(f.AI.OnSelectCard(choices, 1, 1, HintMsg.AddToHand, false).Single() == choices[1],
            "Find Hollowcore before Droll");
        var hollow = f.Hand(C.Hollow);
        f.End(false);
        f.Link(Card(94145021, CardLocation.Hand, 1), 94145021 * 16, true);
        f.End(false);
        var summon = Activate(hollow, C.Hollow * 16);
        summon.CanBattlePhase = true;
        Check(f.Select(summon) == hollow, "Hollowcore is live after Droll");
        var costs = new[] { Card(C.Garnet, CardLocation.Deck, 0), Card(C.Fusion, CardLocation.Deck, 0) };
        Check(f.AI.OnSelectCard(costs, 1, 1, HintMsg.ToGrave, false).Single() == costs[1], "Pay with Gem-Knight Fusion");
        var fusion = f.Add(C.Fusion, CardLocation.Grave);
        f.AI.OnMove(fusion, 0, (int)CardLocation.Deck, 0, (int)CardLocation.Grave);
        f.Link(hollow, C.Hollow * 16, true);
        f.Bot.Hand.Remove(hollow);
        hollow.Location = CardLocation.MonsterZone;
        hollow.Position = (int)CardPosition.FaceUpDefence;
        f.Bot.MonsterZone[hollow.Sequence = 2] = hollow;
        f.AI.OnMove(hollow, 0, (int)CardLocation.Hand, 0, (int)CardLocation.MonsterZone);
        f.End(false);
        Check(f.Select(new MainPhase { CanBattlePhase = true }, C.Phantom) == f.Extra(C.Phantom),
            "Use Armadillo and Hollowcore for Phantom under Droll");
        var link = f.AI.OnSelectCard(new[] { arm, hollow }, 2, 2, HintMsg.LinkMaterial, false);
        Check(link.Count == 2 && link.Contains(arm) && link.Contains(hollow), "Link the offered Rock and Knight");
        f.AI.CleanSelectMaterials();
        foreach (var card in link) f.Pay(card, CardLocation.Grave);
        var phantom = f.Add(C.Phantom, CardLocation.MonsterZone, 5);
        var menu = Activate(fusion, C.Fusion * 16 + 1);
        Fixture.Offer(menu, phantom, C.Phantom * 16 + 1);
        menu.CanBattlePhase = true;
        Check(f.Select(menu) == phantom, "Recycle through Phantom before recovering Fusion");
        f.Bot.LifePoints -= 1000;
        f.Link(phantom, C.Phantom * 16 + 1, true);
        var zirconia = f.Extra(C.Zirconia);
        Check(f.AI.OnSelectCard(new[] { zirconia }, 1, 1, HintMsg.SpSummon, false).Single() == zirconia,
            "Only Zirconia is legal from Armadillo and Hollowcore");
        var pair = f.AI.OnSelectCard(new[] { hollow, arm }, 2, 2, HintMsg.FusionMaterial, false);
        Check(pair.Count == 2 && pair.Contains(hollow) && pair.Contains(arm), "Recycle both link materials");
        foreach (var card in pair) f.Pay(card, CardLocation.Deck);
        Check(f.Bot.Graveyard.Single() == fusion, "Keep the original Hollowcore payment in the Graveyard");
        PhantomBattle(f, phantom, C.Zirconia);
    }

    private static void ZirconiaNormal()
    {
        // Route 02 with both partners drawn. Only Lazuli supplies the Rock.
        foreach (bool reverse in new[] { false, true })
        {
            var f = new Fixture();
            f.GoSecond(65957473);
            var nep = f.Add(C.Nepyrim, CardLocation.MonsterZone, 1);
            var second = f.Hand(C.Nepyrim);
            var lazuli = f.Hand(C.Lazuli);
            f.Hand(C.AshBlossomJoyousSpring);
            f.Hand(C.InfiniteImpermanence);
            f.Hand(C.EffectVeiler);
            f.Duel.LastSummonPlayer = 0;
            f.AI.OnSummoning();
            f.Link(nep, C.Nepyrim * 16, true);
            var dispersion = f.Hand(C.Dispersion);
            f.End(false);
            f.Link(Card(94145021, CardLocation.Hand, 1), 94145021 * 16, true);
            f.End(false);
            var menu = Activate(dispersion, C.Dispersion * 16);
            Fixture.Offer(menu, nep, C.Nepyrim * 16 + 1);
            menu.CanBattlePhase = true;
            Check(f.Select(menu) == nep, "Take the additional Normal Summon when one partner can clear 2800 ATK");
            f.Link(nep, C.Nepyrim * 16 + 1, true);
            var options = reverse ? new[] { lazuli, second } : new[] { second, lazuli };
            Check(f.AI.OnSelectCard(options, 1, 1, HintMsg.Summon, false).Single() == lazuli,
                "Choose Lazuli over the second Nepyrim for Zirconia, reversed=" + reverse);
        }
    }

    private static void ZirconiaLink()
    {
        foreach (string state in new[] { "duplicate", "missing", "2900", "2700", "2800", "2850" })
        {
            var f = new Fixture();
            f.GoSecond(state == "2900" ? 32626733 : state == "2700" ? 42129512 : state == "2850" ? 39111158 : 65957473);
            var nep = f.Add(C.Nepyrim, CardLocation.MonsterZone, 1);
            var spare = f.Add(state == "duplicate" ? C.Nepyrim : C.Lazuli, CardLocation.MonsterZone, 2);
            if (state == "missing") f.Bot.ExtraDeck.Remove(f.Extra(C.Zirconia));
            f.Link(Card(94145021, CardLocation.Hand, 1), 94145021 * 16, true);
            f.End(false);
            var chosen = f.Select(new MainPhase { CanBattlePhase = true }, C.Phantom);
            bool extend = state == "2700" || state == "2800" || state == "2850";
            Check(extend ? chosen == f.Extra(C.Phantom) : chosen == null && !f.AI.HaveSelectedCards(),
                "Link only for a winning Zirconia battle, " + state);
            if (!extend) continue;
            var link = f.AI.OnSelectCard(new[] { spare, nep }, 2, 2, HintMsg.LinkMaterial, false);
            Check(link.Count == 2 && link.Contains(nep) && link.Contains(spare), "Use Lazuli and Nepyrim for Phantom");
        }
    }

    private static void ZirconiaFusion()
    {
        foreach (string state in new[] { "Mudora", "Crow", "live", "reverse" })
        {
            var f = new Fixture();
            f.GoSecond(65957473);
            var phantom = f.Add(C.Phantom, CardLocation.MonsterZone, 5);
            var nep = f.Add(C.Nepyrim, CardLocation.Grave);
            var lazuli = f.Add(C.Lazuli, CardLocation.Grave);
            bool shuffled = state == "Mudora";
            var pair = shuffled ? new[] { f.Add(C.Quartz, CardLocation.Grave), f.Add(C.Hollow, CardLocation.Grave) }
                : new[] { lazuli, nep };
            var menu = Activate(phantom, C.Phantom * 16 + 1);
            menu.CanBattlePhase = true;
            Check(f.Select(menu) == phantom, "Activate Phantom against 2800 ATK, " + state);
            f.Bot.LifePoints -= 1000;
            f.Link(phantom, C.Phantom * 16 + 1, true);
            if (shuffled || state == "Crow")
            {
                // CL2 can change the pool. Crow leaves Lazuli face-up and usable.
                if (shuffled)
                {
                    f.Link(Card(99937011, CardLocation.Grave, 1), 0, true);
                    f.Pay(nep, CardLocation.Deck);
                    f.Pay(lazuli, CardLocation.Deck);
                }
                else
                {
                    f.Link(Card(24508238, CardLocation.Hand, 1), 24508238 * 16, true);
                    f.Pay(lazuli, CardLocation.Removed);
                }
                f.AI.OnChainSolved(2);
                f.Duel.SolvingChainIndex = 1;
            }
            var choices = shuffled ? new[] { f.Extra(C.Rose) } :
                new[] { f.Extra(C.Rose), f.Extra(C.Seraphinite), f.Extra(C.Zirconia) };
            if (state == "reverse") Array.Reverse(choices);
            var target = f.Extra(shuffled ? C.Rose : C.Zirconia);
            Check(f.AI.OnSelectCard(choices, 1, 1, HintMsg.SpSummon, false).Single() == target,
                "Use the current Phantom choices against 2800 ATK, " + state);
            var materials = f.AI.OnSelectCard(pair, 2, 2, HintMsg.FusionMaterial, false);
            Check(materials.Count == 2 && materials.Contains(pair[0]) && materials.Contains(pair[1]) &&
                f.Bot.LifePoints == 7000, "Return the two live materials after " + state);
        }
    }

    private static void MasterAfterRemoval()
    {
        // CL2 Mudora shuffles the only Rock away. Master needs three
        // Knights, and only Gems still in the Graveyard grant its ATK.
        foreach (string state in new[] { "2500", "tie", "missing", "Crow", "live", "reverse", "bonus", "split" })
        {
            bool bonus = state == "bonus" || state == "split";
            bool crow = state == "Crow";
            var f = new Fixture();
            f.GoSecond(state == "2500" ? 46986414 : state == "tie" || bonus ? 32626733 : 65957473);
            var phantom = f.Add(C.Phantom, CardLocation.MonsterZone, 5);
            var lazuli = f.Add(C.Lazuli, CardLocation.Grave);
            var nep = f.Add(C.Nepyrim, CardLocation.Grave);
            var quartz = f.Add(C.Quartz, CardLocation.Grave);
            var hollow = f.Add(C.Hollow, bonus ? CardLocation.Removed : CardLocation.Grave);
            var pool = new[] { nep, quartz, hollow }.ToList();
            if (bonus) pool.Insert(0, f.Add(C.Garnet, CardLocation.Grave));
            if (state == "missing") f.Add(C.Master, CardLocation.Removed).Position = (int)CardPosition.FaceDownDefence;
            var menu = Activate(phantom, C.Phantom * 16 + 1);
            menu.CanBattlePhase = true;
            Check(f.Select(menu) == phantom, "Start the Phantom Fusion before material disruption, " + state);
            f.Bot.LifePoints -= 1000;
            f.Link(phantom, C.Phantom * 16 + 1, false);
            var response = crow ? Card(24508238, CardLocation.Hand, 1) : Card(99937011, CardLocation.Grave, 1);
            f.Link(response, crow ? 24508238 * 16 : 0, true);
            response.LastLocation = response.Location;
            response.Location = crow ? CardLocation.Grave : CardLocation.Removed;
            if (crow) f.Enemy.Graveyard.Add(response);
            else f.Enemy.Banished.Add(response);
            f.AI.OnMove(response, 1, (int)response.LastLocation, 1, (int)response.Location);
            f.Pay(lazuli, crow ? CardLocation.Removed : CardLocation.Deck);
            f.AI.OnChainSolved(2);
            f.Duel.SolvingChainIndex = 1;
            var choices = new[] { f.Extra(C.Rose), f.Extra(C.Seraphinite) }.ToList();
            if (state != "missing") choices.Add(f.Extra(C.Master));
            if (crow) choices.Add(f.Extra(C.Zirconia));
            if (state == "reverse" || state == "split") choices.Reverse();
            var expected = crow ? C.Zirconia :
                state == "2500" || state == "tie" || state == "missing" ? C.Rose : C.Master;
            var target = f.AI.OnSelectCard(choices, 1, 1, HintMsg.SpSummon, false).Single();
            Check(target == f.Extra(expected) && f.Bot.LifePoints == 7000,
                "Choose the live Fusion after the paid effect loses its Rock or Crow banishes it, " + state);
            if (expected != C.Master) continue;

            var picked = new ClientCard[3];
            if (state == "reverse" || state == "split")
            {
                for (int i = 0; i < picked.Length; ++i)
                {
                    pool.Reverse();
                    picked[i] = f.AI.OnSelectCard(pool, 1, 1, HintMsg.FusionMaterial, false).Single();
                    Check(pool.Remove(picked[i]), "Select a remaining Knight from split offer " + (i + 1));
                }
            }
            else
                picked = f.AI.OnSelectCard(pool, 3, 3, HintMsg.FusionMaterial, false).ToArray();
            Check(picked.Length == 3 && picked.Distinct().Count() == 3 && picked.Contains(hollow) &&
                !picked.Contains(lazuli) && !f.AI.HaveSelectedCards(), "Recycle three distinct Knights, using banished fuel first");
            foreach (var card in picked) f.Pay(card, CardLocation.Deck);
            Check(f.Bot.Graveyard.Count == (bonus ? 1 : 0) && !f.Bot.Banished.Contains(hollow),
                "Count Master's ATK only after shuffling back the materials");
            PhantomBattle(f, phantom, C.Master, 2, f.Bot.Graveyard.Count * 100);
        }
    }

    private static void MasterWithSeraphinite()
    {
        // A drawn Brilliant Fusion has no Quartz lock. Hollowcore is
        // already banished, so it cannot negate Mudora from the GY.
        foreach (string state in new[] { "live", "in progress", "GY Engraver", "2500", "2900", "no battle",
            "no Requiem", "no Moon", "no Sequence", "no Lacrima", "no Crimson", "no Engraver" })
        {
            var f = new Fixture();
            f.GoSecond(state == "2500" ? 46986414 : state == "2900" ? 32626733 : 65957473);
            var phantom = f.Add(C.Phantom, CardLocation.MonsterZone, 6);
            typeof(ClientCard).GetProperty("LinkMarker").SetValue(phantom, phantom.Data.LinkMarker, null);
            var lazuli = f.Add(C.Lazuli, CardLocation.Grave);
            var nep = f.Add(C.Nepyrim, CardLocation.Grave);
            var quartz = f.Add(C.Quartz, CardLocation.Grave);
            var hollow = f.Add(C.Hollow, CardLocation.Removed);
            f.Add(C.Brilliant, CardLocation.SpellZone, 2);
            var sera = f.Add(C.Seraphinite, CardLocation.MonsterZone, 1);
            typeof(ClientCard).GetProperty("Attack").SetValue(sera, 0, null);
            typeof(ClientCard).GetProperty("Defense").SetValue(sera, 0, null);
            f.Add(C.Nepyrim, CardLocation.MonsterZone, 0);
            if (state == "in progress")
            {
                f.Add(C.FiendsmithsRequiem, CardLocation.Grave);
                f.Add(C.LacrimaTheCrimsonTears, CardLocation.MonsterZone, 4);
                f.Add(C.FiendsmithEngraver, CardLocation.Grave);
            }
            else if (state == "GY Engraver")
            {
                f.Add(C.FiendsmithEngraver, CardLocation.Grave);
                f.Add(C.FiendsmithEngraver, CardLocation.Removed).Position = (int)CardPosition.FaceDownDefence;
            }
            else if (state != "live")
            {
                int lost = state == "no Moon" ? C.MoonOfTheClosedHeaven : state == "no Sequence" ? C.FiendsmithsSequence :
                    state == "no Lacrima" ? C.FiendsmithsLacrima : state == "no Crimson" ? C.LacrimaTheCrimsonTears :
                    state == "no Engraver" ? C.FiendsmithEngraver : C.FiendsmithsRequiem;
                int copies = lost == C.LacrimaTheCrimsonTears || lost == C.FiendsmithEngraver ? 2 : 1;
                for (int i = 0; i < copies; i++)
                    f.Add(lost, CardLocation.Removed).Position = (int)CardPosition.FaceDownDefence;
            }

            var menu = f.Duel.MainPhase = Activate(phantom, C.Phantom * 16 + 1);
            menu.CanBattlePhase = state != "no battle";
            if (state == "no Requiem")
                Check(f.Select(menu, C.Masquerena, C.MoonOfTheClosedHeaven, C.LittleKnight, C.Sprind) == phantom,
                    "Pay for Phantom while the Rock and Knight are still available");
            f.Bot.LifePoints -= 1000;
            f.Link(phantom, C.Phantom * 16 + 1, false);
            var mudora = Card(99937011, CardLocation.Grave, 1);
            f.Link(mudora, 0, true);
            f.Duel.CurrentChainInfo.Last().Targets.Add(lazuli);
            mudora.Location = CardLocation.Removed;
            f.Enemy.Banished.Add(mudora);
            f.AI.OnMove(mudora, 1, (int)CardLocation.Grave, 1, (int)CardLocation.Removed);
            f.Pay(lazuli, CardLocation.Deck);
            f.AI.OnChainSolved(2);
            f.Duel.SolvingChainIndex = 1;
            var offers = new[] { f.Extra(C.Rose), f.Extra(C.Seraphinite), f.Extra(C.Master) };
            if (state == "no Moon" || state == "live") Array.Reverse(offers);
            bool upgrade = state.StartsWith("no ") && state != "no battle";
            var choice = f.AI.OnSelectCard(offers, 1, 1, HintMsg.SpSummon, false).Single();
            Check(choice == f.Extra(upgrade ? C.Master : C.Rose) && f.Bot.LifePoints == 7000,
                "After Mudora removes the Rock, reassess Seraphinite's Fiendsmith route with " + state);
            if (!upgrade) continue;

            var materials = new[] { quartz, hollow, nep };
            var pool = materials.ToList();
            while (pool.Count > 0)
            {
                pool.Reverse();
                var picked = f.AI.OnSelectCard(pool, 1, 1, HintMsg.FusionMaterial, false).Single();
                Check(pool.Remove(picked), "Recycle an offered Knight after losing the Rock, " + state);
            }
            foreach (var card in materials) f.Pay(card, CardLocation.Deck);
            PhantomBattle(f, phantom, C.Master, 3);
            f.Enemy.MonsterZone[0] = null;
            f.Bot.BattlingMonster = choice;
            Check(!f.AI.OnSelectBattleReplay(), "The recycled Master cannot attack directly this turn");
            f.Duel.Turn += 2;
            f.Duel.Phase = DuelPhase.Main1;
            f.AI.OnNewTurn();
            f.AI.OnNewPhase();
            f.Bot.BattlingMonster = choice;
            Check(f.AI.OnSelectBattleReplay(), "Master's attack restriction expires on the next turn");
        }
    }

    private static Fixture AfterMudoraMaster(bool bare)
    {
        // Agido milled two Knights and three other cards before turn two.
        var f = new Fixture();
        f.GoSecond(65957473);
        var mudora = f.Threat(99937011, 1);
        var quartz = f.Add(C.Quartz, CardLocation.Grave);
        var third = f.Add(bare ? C.Hollow : C.Garnet, CardLocation.Grave);
        foreach (int id in new[] { C.Tract, C.HarpiesFeatherDuster, C.CalledByTheGrave })
            f.Add(bare ? C.AshBlossomJoyousSpring : id, CardLocation.Grave);
        var nep = f.Add(C.Nepyrim, CardLocation.MonsterZone, 2);
        var lazuli = f.Hand(C.Lazuli);
        f.Hand(C.InfiniteImpermanence);
        f.Hand(C.InfiniteImpermanence);
        f.Hand(bare ? C.InfiniteImpermanence : C.EffectVeiler);
        f.Hand(bare ? C.HarpiesFeatherDuster : C.EffectVeiler);
        f.Duel.LastSummonPlayer = 0;
        f.AI.OnSummoning();
        f.Link(nep, C.Nepyrim * 16, true);
        var held = f.Hand(C.Dispersion);
        f.End(false);
        f.Link(Card(94145021, CardLocation.Hand, 1), 94145021 * 16, true);
        f.End(false);
        f.Link(nep, C.Nepyrim * 16 + 1, true);
        f.Pay(lazuli, CardLocation.MonsterZone);
        f.Bot.MonsterZone[lazuli.Sequence = 1] = lazuli;
        f.AI.OnSummoning();
        f.End(false);
        f.Pay(nep, CardLocation.Grave);
        f.Pay(lazuli, CardLocation.Grave);
        var phantom = SmithBody(f, C.Phantom, 6);
        var menu = Activate(held, C.Dispersion * 16);
        Fixture.Offer(menu, phantom, C.Phantom * 16 + 1);
        menu.CanBattlePhase = true;
        Check(f.Select(menu) == phantom, "Use Phantom before spending the held Dispersion");
        f.Bot.LifePoints -= 1000;
        f.Link(phantom, C.Phantom * 16 + 1, false);
        f.Link(mudora, 0, true);
        f.Duel.CurrentChainInfo.Last().Targets.Add(lazuli);
        f.Enemy.MonsterZone[1] = null;
        mudora.Location = CardLocation.Removed;
        f.Enemy.Banished.Add(mudora);
        f.AI.OnMove(mudora, 1, (int)CardLocation.MonsterZone, 1, (int)CardLocation.Removed);
        f.Pay(lazuli, CardLocation.Deck);
        f.AI.OnChainSolved(2);
        f.Duel.SolvingChainIndex = 1;
        var offers = new[] { f.Extra(C.Rose), f.Extra(C.Seraphinite), f.Extra(C.Master) };
        Check(f.AI.OnSelectCard(offers, 1, 1, HintMsg.SpSummon, false).Single() == f.Extra(C.Master),
            "Choose Master after Mudora shuffles Lazuli");
        var pair = f.AI.OnSelectCard(new[] { third, quartz, nep }, 3, 3, HintMsg.FusionMaterial, false);
        Check(pair.Distinct().Count() == 3 && pair.Contains(third), "Use both milled Knights and Nepyrim");
        foreach (var card in pair) f.Pay(card, CardLocation.Deck);
        SmithBody(f, C.Master, 2);
        f.End(false, 1);
        return f;
    }

    private static void HoldMaster(bool bare)
    {
        var f = AfterMudoraMaster(bare);
        var held = f.Bot.Hand.Single(c => c.Id == C.Dispersion);
        var master = f.Bot.MonsterZone[2];
        var phantom = f.Bot.MonsterZone[6];
        var menu = Activate(held, C.Dispersion * 16);
        menu.CanBattlePhase = true;
        Check(f.Select(menu, C.Sprind, C.LittleKnight, C.MoonOfTheClosedHeaven) == null && !f.AI.HaveSelectedCards(),
            "Preserve Master and Phantom before battle " + (bare ? "without a LIGHT" : "with two Veilers"));
        f.Duel.Phase = DuelPhase.BattleStep;
        f.AI.OnNewPhase();
        var battle = f.Duel.BattlePhase;
        battle.CanMainPhaseTwo = true;
        battle.AttackableCards.Add(phantom);
        battle.AttackableCards.Add(master);
        master.ActionIndex[(int)BattlePhaseAction.BattleAction.Attack] = 1;
        var wall = f.Enemy.MonsterZone[0];
        var attack = f.AI.OnSelectBattleCmd(battle);
        Check(attack.Action == BattlePhaseAction.BattleAction.Attack && attack.Index == 1 &&
            f.AI.OnSelectCard(new[] { wall }, 1, 1, HintMsg.AttackTarget, true).Single() == wall,
            "Spend Master's restricted attack on Metal Armored Bug");
        f.Enemy.LifePoints -= master.Attack - wall.Attack;
        f.Enemy.MonsterZone[0] = null;
        wall.Location = CardLocation.Grave;
        f.Enemy.Graveyard.Add(wall);
        f.Bot.BattlingMonster = master;
        Check(!f.AI.OnSelectBattleReplay(), "Master cannot redirect its attack to the opponent");
        f.Bot.BattlingMonster = null;
        master.Attacked = true;
        battle.AttackableCards.Remove(master);
        attack = f.AI.OnSelectBattleCmd(battle);
        Check(attack.Action == BattlePhaseAction.BattleAction.Attack && attack.Index == 0,
            "Attack directly with Phantom after clearing the blocker");
        phantom.Attacked = true;
        f.Enemy.LifePoints -= phantom.Attack;
        f.Duel.Phase = DuelPhase.Main2;
        f.AI.OnNewPhase();
        Check(f.Select(Activate(held, C.Dispersion * 16)) == null &&
            f.Enemy.LifePoints == 6450 && f.Bot.LifePoints == 7000, "Keep Dispersion through Main Phase 2 at 7000 to 6450");
        f.Duel.Turn += 2;
        f.Duel.Phase = DuelPhase.Main1;
        f.AI.OnNewTurn();
        f.AI.OnNewPhase();
        Check(f.Select(Activate(held, C.Dispersion * 16)) == held &&
            f.AI.OnSelectOption(new[] { C.Dispersion * 16 + 1, C.Dispersion * 16 + 2 }) == 1,
            "Use the saved search when Droll expires");
    }

    private static void HoldMasterWithVeilers() { HoldMaster(false); }
    private static void HoldMasterWithoutLight() { HoldMaster(true); }

    private static void MasterDispersionFinish()
    {
        foreach (int life in new[] { 3750, 3400, 2900, 3751, 2901 })
        {
            bool bare = life <= 2901;
            var f = AfterMudoraMaster(bare);
            f.Enemy.MonsterZone[0] = null;
            f.Enemy.LifePoints = life;
            var held = f.Bot.Hand.Single(c => c.Id == C.Dispersion);
            var master = f.Bot.MonsterZone[2];
            var phantom = f.Bot.MonsterZone[6];
            var menu = Activate(held, C.Dispersion * 16);
            menu.CanBattlePhase = true;
            var choice = f.Select(menu);
            bool lethal = life <= (bare ? 2900 : 3750);
            Check(lethal ? choice == held : choice == null, "Reassess the open lane after Master at " + life + " LP");
            if (!lethal) continue;
            f.Pay(held, CardLocation.SpellZone);
            f.Bot.SpellZone[held.Sequence = 1] = held;
            f.Link(held, C.Dispersion * 16, true);
            var offers = new[] { f.Extra(C.Zirconia) }.ToList();
            if (!bare) offers.Add(f.Extra(C.Seraphinite));
            Check(f.AI.OnSelectCard(offers, 1, 1, HintMsg.SpSummon, false).Single() == offers.Last(),
                "Make the Fusion that can deliver the remaining damage");
            if (life == 3750)
            {
                var knights = new[] { phantom, master };
                var lights = f.Bot.Hand.Where(c => c.Id == C.EffectVeiler).ToList();
                Check(f.AI.OnSelectCard(knights, 1, 1, HintMsg.FusionMaterial, false).Single() == master &&
                    lights.Contains(f.AI.OnSelectCard(lights, 1, 1, HintMsg.FusionMaterial, false).Single()),
                    "Keep Phantom for its 1450 direct attack with split material prompts");
                continue;
            }
            var pool = f.Bot.Hand.Where(c => c.Id == C.EffectVeiler).Concat(new[] { phantom, master }).ToList();
            var pair = f.AI.OnSelectCard(pool, 2, 2, HintMsg.FusionMaterial, false);
            Check(pair.Contains(master) && (bare ? pair.Contains(phantom) : pair.Count(c => c.Id == C.EffectVeiler) == 1),
                "Spend Master with exactly one compatible partner");
        }
    }

    private static Fixture AfterPhantom(int fusion)
    {
        // Route 02 after Droll. Lycoris dealt 200 on the draw and 200 on
        // the search. Phantom recycled both Gems, leaving no deck Fusion.
        var f = new Fixture();
        f.GoSecond(35199656);
        foreach (int id in new[] { C.AshBlossomJoyousSpring, C.EffectVeiler, C.InfiniteImpermanence,
            C.InfiniteImpermanence, C.Dispersion }) f.Hand(id);
        f.Duel.LastSummonPlayer = 0;
        f.AI.OnSummoning();
        f.Link(Card(94145021, CardLocation.Hand, 1), 94145021 * 16, true);
        f.End(false);
        var phantom = f.Add(C.Phantom, CardLocation.MonsterZone, 5);
        f.Bot.LifePoints = 6600;
        f.Link(phantom, C.Phantom * 16 + 1, true);
        var body = f.Add(fusion, CardLocation.MonsterZone, 2);
        f.AI.OnMove(body, 0, (int)CardLocation.Extra, 0, (int)CardLocation.MonsterZone);
        f.End(false);
        return f;
    }

    private static void HoldDispersion(DuelPhase phase)
    {
        foreach (int fusion in new[] { C.Rose, C.Zirconia })
        {
            var f = AfterPhantom(fusion);
            var held = f.Bot.Hand.Single(c => c.Id == C.Dispersion);
            if (phase == DuelPhase.Main2)
            {
                f.Enemy.MonsterZone[0] = null;
                f.Bot.MonsterZone[2].Attacked = f.Bot.MonsterZone[5].Attacked = true;
                f.Enemy.LifePoints -= f.Bot.MonsterZone[2].Attack - 1600 + 1450;
                f.Duel.Phase = phase;
                f.AI.OnNewPhase();
            }
            var menu = Activate(held, C.Dispersion * 16);
            menu.CanBattlePhase = phase == DuelPhase.Main1;
            Check(f.Select(menu) == null && !f.AI.HaveSelectedCards(),
                "Keep " + f.Bot.MonsterZone[2].Name + " and Veiler instead of trading down under Droll in " + phase);
            f.Duel.Turn += 2;
            f.Duel.Phase = DuelPhase.Main1;
            f.AI.OnNewTurn();
            f.AI.OnNewPhase();
            Check(f.Select(Activate(held, C.Dispersion * 16)) == held &&
                f.AI.OnSelectOption(new[] { C.Dispersion * 16 + 1, C.Dispersion * 16 + 2 }) == 1,
                "Search with the saved Dispersion after the turn reset");
        }
    }

    private static void HoldBeforeBattle() { HoldDispersion(DuelPhase.Main1); }
    private static void HoldAfterBattle() { HoldDispersion(DuelPhase.Main2); }

    private static void LiveDispersion()
    {
        foreach (bool deckFusion in new[] { false, true })
        {
            var f = AfterPhantom(C.Rose);
            var held = f.Bot.Hand.Single(c => c.Id == C.Dispersion);
            var resource = deckFusion ? f.Add(C.Fusion, CardLocation.Grave) : f.Add(C.Armadillo, CardLocation.Removed);
            var menu = Activate(held, C.Dispersion * 16);
            menu.CanBattlePhase = true;
            Check(f.Select(menu) == held, "Use Dispersion under Droll with " + resource.Name + " in " + resource.Location);
            if (!deckFusion)
                Check(f.AI.OnSelectOption(new[] { C.Dispersion * 16 + 1, C.Dispersion * 16 + 2 }) == 1,
                    "Droll allows retrieving a face-up banished Gem");
            f.Pay(held, CardLocation.SpellZone);
            f.Bot.SpellZone[held.Sequence = 1] = held;
            f.Link(held, C.Dispersion * 16, true);
            if (!deckFusion)
            {
                Check(f.AI.OnSelectCard(new[] { resource }, 1, 1, HintMsg.AddToHand, false).Single() == resource,
                    "Take the offered banished Armadillo");
                continue;
            }
            var offers = new[] { f.Extra(C.Zirconia), f.Extra(C.Master), f.Extra(C.Seraphinite) };
            Check(f.AI.OnSelectCard(offers, 1, 1, HintMsg.SpSummon, false).Single() == offers[2],
                "Add Seraphinite when deck materials preserve the existing board");
            var pool = new[] { f.Bot.MonsterZone[2], f.Bot.MonsterZone[5], Card(C.Quartz, CardLocation.Deck, 0),
                Card(C.Nepyrim, CardLocation.Deck, 0), Card(C.Hollow, CardLocation.Deck, 0) };
            var pair = f.AI.OnSelectCard(pool, 2, 2, HintMsg.FusionMaterial, false);
            Check(pair.Count == 2 && pair.Contains(pool[3]) && pair.All(c => c.Location == CardLocation.Deck),
                "Use two non-Rock Knights from the deck without losing Lady or Phantom");
        }
    }

    private static void DispersionFinish()
    {
        foreach (string state in new[] { "lethal", "reverse", "2800 ATK" })
        {
            var f = AfterPhantom(C.Rose);
            var held = f.Bot.Hand.Single(c => c.Id == C.Dispersion);
            var veiler = f.Bot.Hand.Single(c => c.Id == C.EffectVeiler);
            var lady = f.Bot.MonsterZone[2];
            var phantom = f.Bot.MonsterZone[5];
            bool wall = state == "2800 ATK";
            if (wall) f.Threat(65957473);
            else
            {
                f.Enemy.MonsterZone[0] = null;
                f.Enemy.LifePoints = 3400;
            }
            var menu = Activate(held, C.Dispersion * 16);
            menu.CanBattlePhase = true;
            Check(f.Select(menu) == held, "Spend Dispersion when the battle improves, " + state);
            f.Pay(held, CardLocation.SpellZone);
            f.Bot.SpellZone[held.Sequence = 1] = held;
            f.Link(held, C.Dispersion * 16, true);
            var offers = new[] { f.Extra(C.Seraphinite), f.Extra(C.Zirconia) };
            Check(f.AI.OnSelectCard(offers, 1, 1, HintMsg.SpSummon, false).Single() == offers[wall ? 1 : 0],
                "Choose a Fusion that can make the required attack, " + state);
            var knights = state == "reverse" ? new[] { lady, phantom } : new[] { phantom, lady };
            if (wall)
            {
                var pair = f.AI.OnSelectCard(knights, 2, 2, HintMsg.FusionMaterial, false);
                Check(pair.Count == 2 && pair.Contains(phantom) && pair.Contains(lady), "Use Phantom as Zirconia's Rock");
            }
            else
            {
                Check(f.AI.OnSelectCard(knights, 1, 1, HintMsg.FusionMaterial, false).Single() == lady &&
                    f.AI.OnSelectCard(new[] { veiler }, 1, 1, HintMsg.FusionMaterial, false).Single() == veiler,
                    "Keep Phantom for 1450 plus Seraphinite's 2300 direct damage");
            }
        }
    }

    private static void Revive(Fixture f, ClientCard card, int slot, CardPosition position)
    {
        f.Bot.Graveyard.Remove(card);
        card.Location = CardLocation.MonsterZone;
        card.LastLocation = CardLocation.Grave;
        card.Position = (int)position;
        f.Bot.MonsterZone[card.Sequence = slot] = card;
        f.AI.OnMove(card, 0, (int)CardLocation.Grave, 0, (int)CardLocation.MonsterZone);
        f.Duel.LastSummonPlayer = 0;
        f.Duel.LastSummonedCards.Clear();
        f.Duel.LastSummonedCards.Add(card);
        f.AI.OnSpSummoned();
    }

    private static void SprindThroughDroll()
    {
        // Tract opener after Droll chained to Lurrie. Lacrima has returned
        // Sequence to the Extra Deck for 1200, so that Link competes again.
        foreach (bool reverse in new[] { false, true })
        {
            var f = new Fixture();
            f.GoSecond(reverse ? 65957473 : 35199656);
            f.Bot.LifePoints = reverse ? 8000 : 7600;
            f.Enemy.LifePoints = 6800;
            f.Add(C.Tract, CardLocation.Grave);
            var duster = f.Hand(C.HarpiesFeatherDuster);
            foreach (int id in new[] { C.AshBlossomJoyousSpring, C.EffectVeiler, C.InfiniteImpermanence, C.InfiniteImpermanence })
                f.Hand(id);
            f.Link(Card(C.Lurrie, CardLocation.Grave, 0), 0, false);
            f.Link(Card(94145021, CardLocation.Hand, 1), 94145021 * 16, true);
            f.AI.OnChainSolved(2);
            f.End(false, 1);
            var crimson = f.Add(C.LacrimaTheCrimsonTears, CardLocation.MonsterZone, 4);
            var sprind = f.Add(C.Sprind, CardLocation.MonsterZone, 6);
            typeof(ClientCard).GetProperty("LinkMarker").SetValue(sprind, sprind.Data.LinkMarker, null);
            var fuel = f.Add(C.FiendsmithsLacrima, CardLocation.Grave);
            f.Link(sprind, C.Sprind * 16, true);
            var mills = new[] { Card(C.MaxxC, CardLocation.Deck, 0), Card(C.Crystal, CardLocation.Deck, 0) };
            Check(f.AI.OnSelectCard(mills, 1, 1, HintMsg.ToGrave, false).Single() == mills[1],
                "Send Crystal Rose with Sprind under Droll");
            var crystal = f.Add(C.Crystal, CardLocation.Grave);
            f.End(false);
            var revival = Activate(crystal, 0);
            revival.CanBattlePhase = true;
            Check(f.Select(revival) == crystal &&
                f.AI.OnSelectCard(new[] { fuel }, 1, 1, HintMsg.Remove, false).Single() == fuel,
                "Banish Fiendsmith's Lacrima to revive Crystal Rose");
            f.Pay(fuel, CardLocation.Removed);
            f.Link(crystal, 0, true);
            Revive(f, crystal, 3, CardPosition.FaceUpDefence);
            f.End(false);
            var copy = Activate(crystal, 0);
            copy.CanBattlePhase = true;
            Check(f.Select(copy) == crystal, "Use the field effect after the paid revival");
            f.Link(crystal, 0, true);
            var options = new[] { Card(C.Hollow, CardLocation.Deck, 0), Card(C.Nepyrim, CardLocation.Deck, 0) };
            Check(f.AI.OnSelectCard(options, 1, 1, HintMsg.ToGrave, false).Single() == options[1],
                "Copy Nepyrim from the deck");
            var nep = f.Add(C.Nepyrim, CardLocation.Grave);
            f.AI.OnMove(nep, 0, (int)CardLocation.Deck, 0, (int)CardLocation.Grave);
            if (reverse) typeof(ClientCard).GetProperty("Alias").SetValue(crystal, C.Nepyrim, null);
            f.End(false);
            Check(f.AI.OnSelectEffectYn(nep, C.Nepyrim * 16 + 2), "Use the milled Nepyrim's revival");
            f.Link(nep, C.Nepyrim * 16 + 2, true);
            Check(f.AI.OnSelectCard(f.Bot.Hand.ToList(), 1, 1, HintMsg.ToGrave, false).Single() == duster,
                "Send Duster at resolution and keep the hand traps");
            f.Pay(duster, CardLocation.Grave);
            Check(f.AI.OnSelectPlace(C.Nepyrim, 1, 7u) == 4u, "Use the zone Sprind points to for Nepyrim");
            Revive(f, nep, 2, CardPosition.FaceUpAttack);
            f.End(false);
            var offers = new[] { C.FiendsmithsSequence, C.Masquerena, C.Phantom };
            if (reverse) Array.Reverse(offers);
            Check(f.Select(new MainPhase { CanBattlePhase = true }, offers) == f.Extra(C.Phantom),
                "Use the copied Crystal Rose and Nepyrim before another Sequence, reversed=" + reverse);
            var bodies = reverse ? new[] { nep, crystal } : new[] { crystal, nep };
            var pair = f.AI.OnSelectCard(bodies, 2, 2, HintMsg.LinkMaterial, false);
            Check(pair.Count == 2 && pair.Contains(crystal) && pair.Contains(nep), "Use the two actual Gem instances");
            f.AI.CleanSelectMaterials();
            foreach (var card in pair) f.Pay(card, CardLocation.Grave);
            typeof(ClientCard).GetProperty("Alias").SetValue(crystal, 0, null);
            var phantom = f.Add(C.Phantom, CardLocation.MonsterZone, 2);
            var recycle = Activate(phantom, C.Phantom * 16 + 1);
            recycle.CanBattlePhase = true;
            Check(f.Select(recycle) == phantom, "Use Phantom in the linked zone");
            f.Bot.LifePoints -= 1000;
            f.Link(phantom, C.Phantom * 16 + 1, true);
            var targets = new[] { f.Extra(C.Seraphinite), f.Extra(C.Zirconia) };
            if (reverse) Array.Reverse(targets);
            Check(f.AI.OnSelectCard(targets, 1, 1, HintMsg.SpSummon, false).Single() == f.Extra(C.Zirconia),
                "Crystal Rose is a Rock again in the Graveyard, not a second Knight for Lady");
            var materials = f.AI.OnSelectCard(bodies, 2, 2, HintMsg.FusionMaterial, false);
            Check(materials.Count == 2 && materials.Contains(nep) && materials.Contains(crystal) &&
                f.Bot.MonsterZone[4] == crimson && f.Bot.MonsterZone[6] == sprind && f.Bot.Banished.Single() == fuel,
                "Recycle the Rock and Knight without losing either other attacker or refunding Lacrima");
            foreach (var card in materials) f.Pay(card, CardLocation.Deck);
            PhantomBattle(f, phantom, C.Zirconia, 1);
        }
    }

    private static void CrystalPairGuards()
    {
        foreach (string state in new[] { "1000 LP", "3000 ATK", "missing", "Seraphinite", "failed copy", "live" })
        {
            var f = new Fixture();
            f.GoSecond(state == "3000 ATK" ? 89631139 : state == "Seraphinite" ? 35199656 : 65957473);
            f.Link(Card(94145021, CardLocation.Hand, 1), 94145021 * 16, true);
            f.End(false);
            var crystal = f.Add(C.Crystal, CardLocation.MonsterZone, 0);
            var nep = f.Add(C.Nepyrim, CardLocation.MonsterZone, 1);
            if (state == "1000 LP") f.Bot.LifePoints = 1000;
            if (state == "missing" || state == "Seraphinite") f.Bot.ExtraDeck.Remove(f.Extra(C.Zirconia));
            if (state == "failed copy")
            {
                f.Link(crystal, 0, true);
                f.End(true);
                var lazuli = f.Add(C.Lazuli, CardLocation.MonsterZone, 2);
                Check(f.Select(new MainPhase { CanBattlePhase = true }, C.Phantom) == f.Extra(C.Phantom),
                    "A negated copy still leaves the real Gem pair");
                var pair = f.AI.OnSelectCard(new[] { nep, lazuli }, 2, 2, HintMsg.LinkMaterial, false);
                Check(pair.Contains(nep) && pair.Contains(lazuli), "Only the offered Gems can pay after the copy failed");
                continue;
            }
            typeof(ClientCard).GetProperty("Alias").SetValue(crystal, C.Nepyrim, null);
            bool extend = state == "Seraphinite" || state == "live";
            var selected = f.Select(new MainPhase { CanBattlePhase = true }, C.Phantom);
            Check(extend ? selected == f.Extra(C.Phantom) : selected == null && !f.AI.HaveSelectedCards(),
                "Check the Crystal line without Sprind before committing the pair, " + state);
        }
    }

    private static void QuartzAfterAsh()
    {
        // Route 02 after Ash stopped Nepyrim. Phantom searched Dispersion
        // for Quartz. Brilliant supplied the second Nepyrim and Hollowcore.
        foreach (string state in new[] { "2500 ATK", "unlocked", "Knight first", "Rock first", "together" })
        {
            var f = new Fixture();
            f.GoSecond(state == "2500 ATK" ? 46986414 : 44001993); // Magician of Dark Chaos - Black Chaos
            f.Duel.LastSummonPlayer = 0;
            f.AI.OnSummoning();
            f.Add(C.InfiniteImpermanence, CardLocation.Grave);
            f.Hand(C.InfiniteImpermanence);
            f.Hand(C.AshBlossomJoyousSpring);
            f.Add(C.AshBlossomJoyousSpring, CardLocation.Grave);
            var nep = f.Add(C.Nepyrim, CardLocation.Grave);
            var lazuli = f.Add(C.Lazuli, CardLocation.Grave);
            var phantom = f.Add(C.Phantom, CardLocation.MonsterZone, 6);
            var dispersion = f.Add(C.Dispersion, CardLocation.Grave);
            ClientCard quartz;
            if (state == "unlocked")
                quartz = f.Add(C.Quartz, CardLocation.Grave); // Held Brilliant, no Quartz activation.
            else
            {
                quartz = f.Hand(C.Quartz);
                f.Link(quartz, 0, true);
                f.Pay(quartz, CardLocation.Grave);
                f.End(false);
            }
            f.Add(C.Brilliant, CardLocation.SpellZone, 2);
            var hollow = f.Add(C.Hollow, CardLocation.Grave);
            var sera = f.Add(C.Seraphinite, CardLocation.MonsterZone, 1);
            typeof(ClientCard).GetProperty("Attack").SetValue(sera, 0, null);
            typeof(ClientCard).GetProperty("Defense").SetValue(sera, 0, null);
            f.Add(C.Nepyrim, CardLocation.MonsterZone, 2);
            var menu = Activate(phantom, C.Phantom * 16 + 1);
            menu.CanBattlePhase = true;
            Check(f.Select(menu) == phantom, "Use Phantom after Brilliant Fusion, " + state);
            f.Bot.LifePoints -= 1000;
            f.Link(phantom, C.Phantom * 16 + 1, true);
            var offers = new[] { f.Extra(C.Rose), f.Extra(C.Master), f.Extra(C.Seraphinite), f.Extra(C.Zirconia) };
            if (state == "Rock first") Array.Reverse(offers);
            bool keepLady = state == "2500 ATK" || state == "unlocked";
            var choice = f.AI.OnSelectCard(offers, 1, 1, HintMsg.SpSummon, false).Single();
            Check(choice == f.Extra(keepLady ? C.Rose : C.Zirconia),
                "Choose the battle Fusion with Seraphinite already on the field, " + state);
            if (keepLady) continue;

            var knights = new[] { hollow, quartz, nep };
            if (state == "together")
            {
                var pair = f.AI.OnSelectCard(new[] { quartz, hollow, lazuli, nep }, 2, 2, HintMsg.FusionMaterial, false);
                Check(pair.Count == 2 && pair.Contains(lazuli) && pair.Contains(nep),
                    "Use Lazuli and the Graveyard Nepyrim, keeping Hollowcore and Quartz");
            }
            else
            {
                bool rockFirst = state == "Rock first";
                if (rockFirst) Array.Reverse(knights);
                var rock = new[] { lazuli };
                var first = f.AI.OnSelectCard(rockFirst ? rock : knights, 1, 1, HintMsg.FusionMaterial, false).Single();
                var second = f.AI.OnSelectCard(rockFirst ? knights : rock, 1, 1, HintMsg.FusionMaterial, false).Single();
                Check(first == (rockFirst ? lazuli : nep) && second == (rockFirst ? nep : lazuli),
                    "Choose the two Link materials from split offers, " + state);
            }
            f.Pay(nep, CardLocation.Deck);
            f.Pay(lazuli, CardLocation.Deck);
            PhantomBattle(f, phantom, C.Zirconia, 3);
            f.Enemy.MonsterZone[0] = null;
            f.Duel.Turn++;
            f.Duel.Player = 1;
            f.Duel.Phase = DuelPhase.Main1;
            f.AI.OnNewTurn();
            f.AI.OnNewPhase();
            var trunade = Card(2729965, CardLocation.SpellZone, 1);
            f.Enemy.SpellZone[0] = trunade;
            f.Link(trunade, 0, false);
            Check(f.Bot.Graveyard.Contains(quartz) && f.Bot.Graveyard.Contains(dispersion) &&
                f.Bot.Graveyard.Contains(hollow) && f.AI.OnSelectEffectYn(hollow, C.Hollow * 16 + 1),
                "Keep Hollowcore and both other Gem-Knight costs to answer Hey, Space Trunade!");
        }
    }

    private static void LowLifeDispersion(int opponent, int target, string state, bool bounced = false,
        bool shuffled = false, int partnerId = C.Lazuli)
    {
        var f = new Fixture();
        f.GoSecond(opponent);
        f.Bot.LifePoints = 1000;
        var nep = f.Add(C.Nepyrim, CardLocation.MonsterZone, 1);
        var spare = f.Hand(state == "duplicate" ? C.Nepyrim : partnerId);
        bool nativeHand = shuffled || partnerId == C.Garnet;
        var light = f.Hand(state == "extra normal" ? C.Crystal : C.EffectVeiler);
        f.Hand(nativeHand ? C.EffectVeiler : C.AshBlossomJoyousSpring);
        var slot = f.Hand(C.InfiniteImpermanence);
        f.Hand(C.InfiniteImpermanence);
        if (nativeHand)
        {
            f.Enemy.LifePoints = 1000;
            f.Enemy.SpellZone[0] = Card(0, CardLocation.SpellZone, 1);
            f.Enemy.SpellZone[0].Position = (int)CardPosition.FaceDownDefence;
        }
        f.Duel.LastSummonPlayer = 0;
        f.AI.OnSummoning();
        f.Link(nep, C.Nepyrim * 16, true);
        var held = f.Hand(C.Dispersion);
        f.End(false);
        f.Link(Card(94145021, CardLocation.Hand, 1), 94145021 * 16, true);
        f.End(false);
        var menu = Activate(nep, C.Nepyrim * 16 + 1);
        Fixture.Offer(menu, held, C.Dispersion * 16);
        menu.CanBattlePhase = true;
        Check(f.Select(menu) == held, "At 1000 LP fuse from hand and field under Droll, " + state);
        f.Pay(held, CardLocation.SpellZone);
        f.Bot.SpellZone[held.Sequence = 1] = held;
        f.Link(held, C.Dispersion * 16, true);
        bool removed = state == "lost material";
        if (bounced)
        {
            // Compulsory returns the monster from the field, so Droll
            // permits the move and both Fusion materials remain in hand.
            var trap = f.Enemy.SpellZone[0] ?? Card(0, CardLocation.SpellZone, 1);
            trap.SetId(94192409);
            trap.Position = (int)CardPosition.FaceUpAttack;
            f.Enemy.SpellZone[0] = trap;
            f.Link(trap, 0, true);
            f.Duel.CurrentChainInfo.Last().Targets.Add(nep);
            f.Pay(nep, CardLocation.Hand);
            if (shuffled)
            {
                // GameBehavior.OnShuffleHand assigns the new codes to the
                // existing slots. LastLocation stays with the old slot.
                nep.SetId(slot.RawId);
                if (state == "reverse")
                {
                    slot.SetId(spare.RawId);
                    spare.SetId(C.Nepyrim);
                    nep = spare;
                    spare = slot;
                }
                else
                {
                    slot.SetId(C.Nepyrim);
                    nep = slot;
                }
                Check(f.Bot.Hand.Single(c => c.LastLocation == CardLocation.MonsterZone).Id == C.InfiniteImpermanence &&
                    nep.LastLocation != CardLocation.MonsterZone, "The returning slot now holds Impermanence");
            }
            f.AI.OnChainSolved(2);
            f.Duel.SolvingChainIndex = 1;
            Check(f.Bot.GetMonsterCount() == 0 && f.Bot.Hand.Contains(nep) && f.Bot.Hand.Contains(spare),
                "Compulsory leaves both offered Gem-Knights in hand");
        }
        else if (removed || state == "lost spell")
        {
            // Raigeki Break can remove a material or the resolving Normal
            // Spell. Only the former changes the legal Fusion choices.
            f.Link(Card(4178474, CardLocation.SpellZone, 1), 0, true);
            f.Pay(removed ? nep : held, CardLocation.Grave);
            f.AI.OnChainSolved(2);
            f.Duel.SolvingChainIndex = 1;
        }
        var source = f.Duel.GetCurrentSolvingChainInfo();
        Check(source.IsActivateCode(C.Dispersion) && source.ActivateLocation == CardLocation.SpellZone,
            "Resolve the original Dispersion link from the Spell Zone");
        var offers = new[] { f.Extra(C.Seraphinite) }.ToList();
        if (!removed)
        {
            offers.Add(f.Extra(C.Rose));
            if (spare.Id == C.Lazuli) offers.Add(f.Extra(C.Zirconia));
        }
        if (state == "reverse") offers.Reverse();
        Check(f.AI.OnSelectCard(offers, 1, 1, HintMsg.SpSummon, false).Single() == f.Extra(target),
            "Choose " + f.Extra(target).Name + " against " + f.Enemy.MonsterZone[0].Name + ", " + state);
        if (state == "extra normal" || state == "small" || state == "too high") return;
        var options = bounced || state == "duplicate" ? new[] { spare, nep } :
            new[] { removed ? light : target == C.Rose ? spare : nep };
        if (bounced && state == "reverse") Array.Reverse(options);
        var first = f.AI.OnSelectCard(options, 1, 1, HintMsg.FusionMaterial, false).Single();
        var partner = removed ? light : nep;
        var other = first == spare ? partner : spare;
        var second = f.AI.OnSelectCard(new[] { other }, 1, 1, HintMsg.FusionMaterial, false).Single();
        Check(first != second && new[] { first, second }.Contains(partner) && new[] { first, second }.Contains(spare) &&
            f.Bot.LifePoints == 1000 && !f.AI.HaveSelectedCards(),
            "Use the two remaining offered instances with no LP payment or stale selection");
        if (!bounced && partnerId != C.Garnet) return;
        f.Pay(first, CardLocation.Grave);
        f.Pay(second, CardLocation.Grave);
        var fusion = f.Add(target, CardLocation.MonsterZone, 1);
        f.AI.OnMove(fusion, 0, (int)CardLocation.Extra, 0, (int)CardLocation.MonsterZone);
        f.Pay(held, CardLocation.Grave);
        f.End(false, 1);
        if (!bounced)
        {
            // Nepyrim left the field, so the GY revival is not offered.
            Check(nep.LastLocation == CardLocation.MonsterZone && spare.LastLocation == CardLocation.Hand &&
                f.Bot.Hand.Count(c => c.Id == C.EffectVeiler) == 2, "Fuse the field Fairy with the held Garnet");
            f.Duel.Phase = DuelPhase.BattleStep;
            f.AI.OnNewPhase();
            var step = f.Duel.BattlePhase;
            step.CanMainPhaseTwo = true;
            step.AttackableCards.Add(fusion);
            var blocker = f.Enemy.MonsterZone[0];
            Check(f.AI.OnSelectBattleCmd(step).Action == BattlePhaseAction.BattleAction.Attack &&
                f.AI.OnSelectCard(new[] { blocker }, 1, 1, HintMsg.AttackTarget, true).Single() == blocker &&
                fusion.Attack - blocker.Attack == 200, "Lady clears 2500 ATK without a revival");
            return;
        }
        if (shuffled)
        {
            Check(Read<ChainInfo>(f, "_returnedNepyrim") == null, "Discard the return record at chain end");
            var trap = f.Enemy.SpellZone[0];
            f.Enemy.SpellZone[0] = null;
            trap.Location = CardLocation.Grave;
            f.Enemy.Graveyard.Add(trap);
            Fixture.RefreshStats(nep);
            Fixture.RefreshStats(spare);
        }
        Check(nep.LastLocation == CardLocation.Hand && f.AI.OnSelectEffectYn(nep, C.Nepyrim * 16 + 2),
            "The returned Nepyrim can revive after Dispersion sends it from hand");
        f.Link(nep, C.Nepyrim * 16 + 2, true);
        var sent = f.AI.OnSelectCard(f.Bot.Hand.ToList(), 1, 1, HintMsg.ToGrave, false).Single();
        Check(shuffled ? sent.Id == C.EffectVeiler && f.Bot.Hand.Contains(sent) : sent == light,
            "Send the offered Veiler for Nepyrim at resolution");
        f.Pay(sent, CardLocation.Grave);
        Revive(f, nep, 2, CardPosition.FaceUpAttack);
        f.End(false);
        Check(f.Bot.MonsterZone[1] == fusion && f.Bot.MonsterZone[2] == nep &&
            f.Bot.Graveyard.Contains(spare) && f.Bot.LifePoints == 1000,
            "Keep both attackers, the other material in the Graveyard and all remaining LP");
        if (!shuffled) return;
        if (target == C.Zirconia)
            Check(ZirconiaIdle(f, state == "reverse").Action == MainPhaseAction.MainAction.ToBattlePhase,
                "Enter battle with Zirconia and the revived Nepyrim after the hand shuffle");
        f.Duel.Phase = DuelPhase.BattleStep;
        f.AI.OnNewPhase();
        var battle = f.Duel.BattlePhase;
        battle.CanMainPhaseTwo = true;
        battle.AttackableCards.Add(nep);
        battle.AttackableCards.Add(fusion);
        fusion.ActionIndex[(int)BattlePhaseAction.BattleAction.Attack] = 1;
        var wall = f.Enemy.MonsterZone[0];
        var attack = f.AI.OnSelectBattleCmd(battle);
        Check(attack.Action == BattlePhaseAction.BattleAction.Attack && attack.Index == 1 && fusion.Attack > wall.Attack &&
            f.AI.OnSelectCard(new[] { wall }, 1, 1, HintMsg.AttackTarget, true).Single() == wall,
            "Clear the blocker with the Fusion after Compulsory");
        f.Enemy.LifePoints -= fusion.Attack - wall.Attack;
        f.Enemy.MonsterZone[0] = null;
        wall.Location = CardLocation.Grave;
        f.Enemy.Graveyard.Add(wall);
        battle.AttackableCards.Remove(fusion);
        fusion.Attacked = true;
        attack = f.AI.OnSelectBattleCmd(battle);
        Check(attack.Action == BattlePhaseAction.BattleAction.Attack && attack.Index == 0 && nep.Attack >= f.Enemy.LifePoints,
            "Finish with the revived Nepyrim using its current hand identity");
    }

    private static MainPhaseAction ZirconiaIdle(Fixture f, bool reverse)
    {
        // Zirconia is a non-Effect Fusion. It can pay for I:P or Phantom,
        // but the pair does not qualify for Moon or S:P.
        var offers = new[] { C.Masquerena, C.Phantom };
        if (reverse) Array.Reverse(offers);
        while (true)
        {
            var menu = f.Duel.MainPhase = new MainPhase { CanEndPhase = true, CanBattlePhase = f.Duel.Phase == DuelPhase.Main1 };
            foreach (int id in offers)
            {
                var link = f.Extra(id);
                link.ActionIndex[(int)MainPhaseAction.MainAction.SpSummon] = menu.SpecialSummonableCards.Count;
                menu.SpecialSummonableCards.Add(link);
            }
            foreach (var trap in f.Bot.Hand.Where(c => c.Id == C.InfiniteImpermanence))
            {
                trap.ActionIndex[(int)MainPhaseAction.MainAction.SetSpell] = menu.SpellSetableCards.Count;
                menu.SpellSetableCards.Add(trap);
            }
            var action = f.AI.OnSelectIdleCmd(menu);
            if (action.Action != MainPhaseAction.MainAction.SetSpell) return action;
            var set = menu.SpellSetableCards[action.Index];
            f.Pay(set, CardLocation.SpellZone);
            f.Bot.SpellZone[set.Sequence = f.Bot.GetSpellCount()] = set;
            set.Position = (int)CardPosition.FaceDownDefence;
        }
    }

    private static void ZirconiaAfterRevival()
    {
        foreach (string state in new[] { "search", "1001", "999", "1650", "1651", "Main2" })
        {
            var f = new Fixture();
            f.GoSecond(65957473);
            f.Bot.LifePoints = state == "999" ? 999 : state == "1001" ? 1001 : 1000;
            f.Enemy.LifePoints = state == "1650" ? 1650 : state == "1651" || state == "Main2" ? 1651 : 8000;
            f.Duel.LastSummonPlayer = 0;
            f.AI.OnSummoning();
            f.Hand(C.InfiniteImpermanence);
            f.Hand(C.InfiniteImpermanence);
            f.Hand(C.EffectVeiler);
            var cost = f.Hand(C.EffectVeiler);
            if (state != "search")
            {
                f.Link(Card(94145021, CardLocation.Hand, 1), 94145021 * 16, true);
                f.End(false);
            }
            f.Add(C.Dispersion, CardLocation.Grave);
            f.Add(C.Lazuli, CardLocation.Grave);
            var zirconia = f.Add(C.Zirconia, CardLocation.MonsterZone, 1);
            var nep = f.Add(C.Nepyrim, CardLocation.Grave);
            nep.LastLocation = CardLocation.Hand;
            f.Link(nep, C.Nepyrim * 16 + 2, true);
            f.Pay(cost, CardLocation.Grave);
            Revive(f, nep, 2, CardPosition.FaceUpAttack);
            f.End(false);
            if (state == "Main2")
            {
                f.Enemy.LifePoints -= zirconia.Attack - f.Enemy.MonsterZone[0].Attack + nep.Attack;
                f.Enemy.MonsterZone[0] = null;
                zirconia.Attacked = nep.Attacked = true;
                f.Duel.Phase = DuelPhase.Main2;
                f.AI.OnNewPhase();
            }
            var action = ZirconiaIdle(f, state == "1651" || state == "1001");
            if (state == "search" || state == "1001")
            {
                Check(action.Action == MainPhaseAction.MainAction.SpSummon &&
                    f.Duel.MainPhase.SpecialSummonableCards[action.Index].Id == C.Phantom,
                    "Keep the live Phantom route with " + state);
                var pair = f.AI.OnSelectCard(new[] { nep, zirconia }, 2, 2, HintMsg.LinkMaterial, false);
                f.AI.CleanSelectMaterials();
                foreach (var card in pair) f.Pay(card, CardLocation.Grave);
                var phantom = SmithBody(f, C.Phantom, 6);
                Check(state == "search" ? f.AI.OnSelectEffectYn(phantom, C.Phantom * 16) :
                    f.Select(Activate(phantom, C.Phantom * 16 + 1)) == phantom,
                    "Phantom still has a useful effect with " + state);
                continue;
            }
            Check(action.Action == (state == "Main2" ? MainPhaseAction.MainAction.ToEndPhase :
                MainPhaseAction.MainAction.ToBattlePhase) && f.Bot.MonsterZone[1] == zirconia && f.Bot.MonsterZone[2] == nep,
                "Keep both bodies when Phantom cannot search or pay, " + state);
        }
    }

    private static void ShuffledNepyrimLady()
    {
        LowLifeDispersion(46986414, C.Seraphinite, "extra normal", true, true);
        LowLifeDispersion(69247929, C.Seraphinite, "small", true, true);
        foreach (string state in new[] { "live", "reverse", "duplicate" })
            LowLifeDispersion(46986414, C.Rose, state, true, true);
    }

    private static void ShuffledNepyrimZirconia()
    {
        foreach (string state in new[] { "live", "reverse" })
            LowLifeDispersion(65957473, C.Zirconia, state, true, true);
    }

    private static void GarnetDispersion(bool bounced)
    {
        // Garnet is a Pyro. Nepyrim supplies the Fairy for Lady, but
        // neither monster supplies the Rock needed for Zirconia.
        LowLifeDispersion(69247929, C.Seraphinite, "small", bounced, bounced, C.Garnet);
        LowLifeDispersion(65957473, C.Seraphinite, "too high", bounced, bounced, C.Garnet);
        LowLifeDispersion(32626733, C.Seraphinite, "too high", bounced, bounced, C.Garnet);
        LowLifeDispersion(46986414, C.Rose, "live", bounced, bounced, C.Garnet);
        LowLifeDispersion(70781052, C.Rose, "reverse", bounced, bounced, C.Garnet);
    }

    private static void GarnetWithFieldNepyrim() { GarnetDispersion(false); }
    private static void GarnetAfterCompulsory() { GarnetDispersion(true); }

    private static void ReturnedNepyrimLady()
    {
        foreach (string state in new[] { "live", "reverse", "duplicate" })
            LowLifeDispersion(46986414, C.Rose, state, true);
    }

    private static void ReturnedNepyrimZirconia()
    {
        foreach (string state in new[] { "live", "reverse" })
            LowLifeDispersion(65957473, C.Zirconia, state, true);
    }

    private static void LowLifeLady()
    {
        foreach (string state in new[] { "live", "reverse", "duplicate", "lost spell" })
            LowLifeDispersion(46986414, C.Rose, state);
    }

    private static void LowLifeZirconia()
    {
        foreach (string state in new[] { "live", "reverse", "lost spell" })
            LowLifeDispersion(65957473, C.Zirconia, state);
    }

    private static void LowLifeSeraphinite()
    {
        LowLifeDispersion(69247929, C.Seraphinite, "small");
        LowLifeDispersion(46986414, C.Seraphinite, "extra normal");
        LowLifeDispersion(65957473, C.Seraphinite, "lost material");
        LowLifeDispersion(46986414, C.Seraphinite, "extra normal", true);
        LowLifeDispersion(69247929, C.Seraphinite, "small", true);
    }

    public static void Main(string[] args)
    {
        Config.Load(new string[0]);
        NamedCardsManager.Init(args[0]);
        EmergencySet();
        int failures = 0;
        foreach (var test in new Action[]
        {
            LazuliAfterSearch, TwoNepyrim, PreservePhantomPair, DrollBattleNormal, DrollBattlePair,
            ArmadilloThroughDroll, ZirconiaNormal, ZirconiaLink, ZirconiaFusion, MasterAfterRemoval, MasterWithSeraphinite,
            StrandedPhantom, TestCrystal,
            HoldBeforeBattle, HoldAfterBattle, LiveDispersion, DispersionFinish,
            HoldMasterWithVeilers, HoldMasterWithoutLight, MasterDispersionFinish,
            SprindThroughDroll, CrystalPairGuards, QuartzAfterAsh,
            LowLifeLady, LowLifeZirconia, LowLifeSeraphinite, DrollAfterDrawEffect, DrawEffectReset,
            ReturnedNepyrimLady, ReturnedNepyrimZirconia, ShuffledNepyrimLady, ShuffledNepyrimZirconia, ZirconiaAfterRevival,
            GarnetWithFieldNepyrim, GarnetAfterCompulsory,
            PhantomCost, DrollLock, PaidHollow, DispersionMode, BrilliantFirst, HollowNegate,
            SprindBounce, LittleKnight, RoseStart, QuartzResolution, PhantomResolution,
            TractWithLurrie, EngraverWithLurrie, ZoneAnnouncements, SeraphiniteNormal,
            LittleKnightReplay, LittleKnightGuards, LittleKnightAfterAccusation,
            FiendsmithGuards, BattleBeforeCaesar, FiendsmithAfterAccusation,
            Disconnect, GarnetLink, GarnetSearch, BrilliantSearch,
            DrawnEngravers, MasterDiamond, AshProtection, DarkHoleResponse, RaigekiResponse,
            MinorSearchResponse, SpentBrilliant, HollowPayment, HoldAfterHollow, ColdTract,
            ShadowIdleLethal, ShadowQuickLethal, ShadowLive, ShadowQuickLive, ShadowMainSlot,
            ShadowFull, ShadowLancea, ShadowIronWall, ShadowNecrovalley, ShadowDestroy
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
}
