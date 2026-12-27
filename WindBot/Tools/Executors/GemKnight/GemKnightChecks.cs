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
            foreach (string key in new[] { "Type", "Level", "Attribute", "Race", "Attack", "Defense" })
            {
                object value = card.Data.GetType().GetProperty(key).GetValue(card.Data, null);
                typeof(ClientCard).GetProperty(key).SetValue(card, value, null);
            }
            return card;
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

        internal void GoSecond()
        {
            Duel.Turn = 2;
            AI.OnNewTurn();
            AI.OnNewPhase();
            Threat();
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
            if (from == CardLocation.SpellZone) Bot.SpellZone[card.Sequence] = null;
            if (from == CardLocation.MonsterZone) Bot.MonsterZone[card.Sequence] = null;
            card.LastLocation = from;
            card.Location = destination;
            card.Position = (int)CardPosition.FaceUpAttack;
            if (destination == CardLocation.Grave) Bot.Graveyard.Add(card);
            if (destination == CardLocation.Removed) Bot.Banished.Add(card);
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

        internal void End(bool negated)
        {
            int index = Duel.CurrentChain.Count;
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

    public static void Main(string[] args)
    {
        Config.Load(new string[0]);
        NamedCardsManager.Init(args[0]);
        EmergencySet();
        int failures = 0;
        foreach (var test in new Action[]
        {
            PhantomCost, DrollLock, PaidHollow, DispersionMode, BrilliantFirst, HollowNegate,
            SprindBounce, LittleKnight, RoseStart, QuartzResolution, PhantomResolution,
            TractWithLurrie, EngraverWithLurrie, ZoneAnnouncements, SeraphiniteNormal,
            LittleKnightReplay, Disconnect, GarnetLink, GarnetSearch, BrilliantSearch,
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
