// Run with check_executor_scenarios.py --deck Invoked.
using System;
using System.Linq;
using WindBot;
using WindBot.Game;
using WindBot.Game.AI;
using WindBot.Game.AI.Decks;
using YGOSharp.OCGWrapper;
using YGOSharp.OCGWrapper.Enums;
using C = WindBot.Game.AI.Decks.InvokedExecutor.CardId;

internal static class InvokedChecks
{
    private const int Diabellze = 53765052; // Diabellze the Original Sinkeeper
    private const int Chixiao = 69248256; // Swordsoul Grandmaster - Chixiao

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
            var deck = Deck.Load("AI_Invoked");
            if (deck == null || deck.Cards.Count != 40 || deck.ExtraCards.Count != 15)
                throw new Exception("Run with the supplied Invoked YDK");
            Duel = new Duel { Turn = 1, Player = 0, Phase = DuelPhase.Main1, IsNewRule = true, IsNewRule2020 = true };
            Bot.Init(deck.Cards.Count, 0, 0);
            Enemy.Init(40, 0, 1);
            Bot.LifePoints = Enemy.LifePoints = 8000;
            Bot.SetInitialDeck(deck.Cards);
            foreach (var card in deck.ExtraCards) Bot.ExtraDeck.Add(Card(card.Id, CardLocation.Extra, 0));
            AI = new GameAI(new GameClient(new WindBotInfo
            {
                Chat = false,
                Deck = "Invoked",
                Dialog = "default"
            }), Duel);
            AI.Executor = new InvokedExecutor(AI, Duel);
            AI.Executor.Deck = "AI_Invoked";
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

        internal static ClientCard OpponentCard(int id, CardLocation zone)
        {
            var c = Card(id, zone, 1);
            foreach (string key in new[] { "Type", "Level", "Attribute", "Race", "Attack", "Defense" })
            {
                object value = c.Data.GetType().GetProperty(key).GetValue(c.Data, null);
                typeof(ClientCard).GetProperty(key).SetValue(c, value, null);
            }
            return c;
        }

        internal ClientCard Threat(int id = 89631139, int slot = 0)
        {
            var c = OpponentCard(id, CardLocation.MonsterZone);
            c.Sequence = slot;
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
            if (from == CardLocation.Extra) Bot.ExtraDeck.Remove(card);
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

    private static bool Chain(Fixture f, ClientCard card, int description)
    {
        return f.AI.OnSelectChain(new[] { card }, new[] { description }, new[] { false }) == 0;
    }

    private static void TriggerDroll(Fixture f, bool negated)
    {
        var droll = Card(94145021, CardLocation.Hand, 1);
        f.Link(droll, 94145021 * 16, true);
        f.End(negated);
    }

    private static void SearchLock()
    {
        foreach (bool negated in new[] { false, true })
        {
            var f = new Fixture();
            TriggerDroll(f, negated);
            var aleister = f.Add(C.Aleister, CardLocation.MonsterZone);
            Check(f.AI.OnSelectEffectYn(aleister, C.Aleister * 16 + 1) == negated,
                "Distinguish a resolved Droll from an attempted one for Aleister");
            var rem = f.Add(C.Reminiscent, CardLocation.MonsterZone, 1);
            Check(f.AI.OnSelectEffectYn(rem, C.Reminiscent * 16 + 1) == negated,
                "Do not spend the Extra Deck cost for a blocked search");
        }
    }

    private static void MeltdownChoice()
    {
        var f = new Fixture();
        var meltdown = f.Hand(C.Meltdown);
        Check(f.Select(Activate(meltdown, 0)) == meltdown, "Find an Aleister starter through Meltdown");
        f.Link(meltdown, 0, true);
        var aleister = Card(C.Aleister, CardLocation.Deck, 0);
        Check(f.AI.OnSelectCard(new[] { aleister }, 1, 1, HintMsg.AddToHand, false).Single() == aleister,
            "The Meltdown search only offers the original Aleister");
    }

    private static void DuplicateStarter()
    {
        var f = new Fixture();
        var held = f.Hand(C.Aleister);
        var meltdown = f.Add(C.Meltdown, CardLocation.SpellZone, 5);
        f.Link(meltdown, 0, true);
        var choices = new[] { Card(C.Aleister, CardLocation.Deck, 0), Card(C.Aleister, CardLocation.Deck, 0) };
        var chosen = f.AI.OnSelectCard(choices, 1, 1, HintMsg.AddToHand, false);
        Check(chosen.Count == 1 && choices.Contains(chosen.Single()) && !chosen.Contains(held),
            "Return one offered copy with another Aleister already in hand");
    }

    private static void MeltdownDroll()
    {
        var f = new Fixture();
        TriggerDroll(f, false);
        var meltdown = f.Hand(C.Meltdown);
        var aleister = f.Hand(C.Aleister);
        var menu = Activate(meltdown, 0);
        menu.SummonableCards.Add(aleister);
        Check(f.Select(menu) == aleister, "Take the available starter before a blocked Meltdown search");
    }

    private static void NormalPriority()
    {
        var f = new Fixture();
        var aleister = f.Hand(C.Aleister);
        var rem = f.Hand(C.Reminiscent);
        f.Hand(C.InfiniteImpermanence);
        var menu = new MainPhase();
        menu.SummonableCards.Add(rem);
        aleister.ActionIndex[(int)MainPhaseAction.MainAction.Summon] = 1;
        menu.SummonableCards.Add(aleister);
        Check(f.Select(menu) == aleister, "Keep the original Aleister normal summon with both starters");
    }

    private static void PaidReminiscent()
    {
        var f = new Fixture();
        var rem = f.Add(C.Reminiscent, CardLocation.MonsterZone);
        f.Hand(C.Law);
        f.Add(C.Baronne, CardLocation.MonsterZone, 1);
        f.Add(C.Sorath, CardLocation.Removed);
        var raidjin = f.Extra(C.Raidjin);
        var mechaba = f.Extra(C.Mechaba);
        var oceanus = f.Extra(C.Oceanus);
        Check(f.AI.OnSelectEffectYn(rem, C.Reminiscent * 16 + 1), "Accept a live Reminiscent search");
        var paid = f.AI.OnSelectCard(new[] { oceanus, mechaba, raidjin }, 1, 1, HintMsg.Remove, false);
        Check(paid.Count == 1 && paid.Single() == raidjin, "Keep Oceanus and Mechaba for the Law route");
        f.Pay(raidjin, CardLocation.Removed);
        f.Link(rem, C.Reminiscent * 16 + 1, true);
        f.End(true);
        var virakam = f.Hand(C.Virakam);
        Check(f.Select(Activate(virakam, C.Virakam * 16)) == virakam,
            "Accept an actual Virakam offer after the paid search was negated");
        Check(!f.Bot.HasInExtra(C.Raidjin) && f.Bot.Banished.Contains(raidjin) &&
            !f.Bot.Hand.Any(c => c.IsCode(C.Sword, C.Invocation)), "Do not refund the cost or invent a search");
    }

    private static void OceanusZones()
    {
        foreach (uint mask in new uint[] { 0x7f, 0x26, 0x51, 0x15, 0x08 })
        {
            var f = new Fixture();
            uint place = f.AI.OnSelectPlace(C.Oceanus, 1, mask);
            Check((place & mask) == place && place != 0 && (place & (place - 1)) == 0,
                "Respect the exact Oceanus zone mask " + mask);
            if ((mask & 0x60) != 0) Check((place & 0x60) != 0, "Take an available Extra Monster Zone");
        }
    }

    private static void AeonSelection()
    {
        var f = new Fixture();
        var aeon = f.Add(C.Aeon, CardLocation.MonsterZone, 1);
        var baronne = f.Add(C.Baronne, CardLocation.MonsterZone, 2);
        var publicCard = f.Threat();
        Check(!f.AI.OnSelectYesNo(C.Aeon * 16 + 2), "Decline the optional opposing Extra Deck inspection");
        f.Link(aeon, C.Aeon * 16, true);
        var targets = f.AI.OnSelectCard(new[] { baronne, publicCard, aeon }, 1, 3, HintMsg.Remove, false);
        Check(targets.Count == 1 && targets.Single() == publicCard,
            "A variable banish count must not consume friendly monsters");
    }

    private static void RaidjinTargets()
    {
        var f = new Fixture();
        f.OpponentMain();
        var raidjin = f.Add(C.Raidjin, CardLocation.MonsterZone);
        var link = f.Threat(C.LittleKnight);
        f.Link(link, C.LittleKnight * 16, false);
        Check(!Chain(f, raidjin, C.Raidjin * 16), "Decline a response against only a Link monster");
        var enemy = f.Threat(C.Baronne, 1);
        Check(Chain(f, raidjin, C.Raidjin * 16), "Accept a response with a valid face-up target");
        var selected = f.AI.OnSelectCard(new[] { raidjin, enemy }, 1, 1, HintMsg.PosChange, false);
        Check(selected.Single() == enemy, "Turn the opposing monster face-down instead of Raidjin");
    }

    private static void LittleKnight()
    {
        var f = new Fixture();
        f.OpponentMain();
        var little = f.Add(C.LittleKnight, CardLocation.MonsterZone, 5);
        var mechaba = f.Add(C.Mechaba, CardLocation.MonsterZone, 1);
        var threat = f.Threat(C.Baronne);
        f.Link(threat, C.Baronne * 16, false);
        Check(Chain(f, little, C.LittleKnight * 16 + 1), "Respond to a live monster with Little Knight");
        var own = f.AI.OnSelectCard(new[] { mechaba, little }, 1, 1, HintMsg.Remove, false);
        Check(own.Count == 1 && own.Single() == little, "Temporarily banish Little Knight before Mechaba");
        var second = f.AI.OnSelectCard(new[] { mechaba, threat }, 1, 1, HintMsg.Remove, false);
        Check(second.Count == 1 && second.Single() == threat, "Use the second prompt on the opposing threat");
    }

    private static void LittleKnightReplay()
    {
        foreach (bool negated in new[] { false, true })
        {
            var f = new Fixture();
            var little = f.Add(C.LittleKnight, CardLocation.MonsterZone, 5);
            var attacker = f.Add(C.Mechaba, CardLocation.MonsterZone, 1);
            f.Enemy.Graveyard.Add(Card(89631139, CardLocation.Grave, 1));
            f.Link(little, C.LittleKnight * 16, true);
            f.End(negated);
            f.Bot.BattlingMonster = attacker;
            Check(f.AI.OnSelectBattleReplay() == negated,
                "S:P field-wide direct attack restriction depends on successful resolution");
        }
    }
    private static void MechabaSend()
    {
        foreach (int kind in new[] { C.Baronne, C.Raigeki, C.InfiniteImpermanence })
        {
            var f = new Fixture();
            f.OpponentMain();
            var mechaba = f.Add(C.Mechaba, CardLocation.MonsterZone);
            var hostile = kind == C.Baronne ? f.Threat(kind) : Card(kind, CardLocation.SpellZone, 1);
            if (kind != C.Baronne) f.Enemy.SpellZone[0] = hostile;
            var matching = f.Hand(kind == C.Baronne ? C.EffectVeiler :
                kind == C.Raigeki ? C.Sword : C.InfiniteImpermanence);
            var spare = f.Hand(kind == C.Baronne ? C.Law : C.Aleister);
            f.Link(hostile, kind == C.Baronne ? kind * 16 : 0, false);
            f.Duel.CurrentChainInfo.Last().Targets.Add(mechaba);
            Check(Chain(f, mechaba, C.Mechaba * 16), "Answer a matching live card type for " + kind);
            var cost = f.AI.OnSelectCard(new[] { matching }, 1, 1, HintMsg.Discard, false);
            Check(cost.Single() == matching, "Return the exact same-type send from the offer");
            f.Pay(matching, CardLocation.Grave);
            f.Link(mechaba, C.Mechaba * 16, true);
            f.End(true);
            Check(f.Bot.Hand.Single() == spare && f.Bot.Graveyard.Contains(matching),
                "A negated Mechaba keeps the original payment");
        }
    }

    private static void MechabaNoCost()
    {
        foreach (bool replaced in new[] { false, true })
        {
            var f = new Fixture();
            f.OpponentMain();
            var mechaba = f.Add(C.Mechaba, CardLocation.MonsterZone);
            f.Hand(C.EffectVeiler);
            if (replaced)
            {
                f.Hand(C.Sword);
                f.Enemy.SpellZone[1] = Card(30241314, CardLocation.SpellZone, 1);
            }
            var hostile = Card(C.Raigeki, CardLocation.SpellZone, 1);
            f.Enemy.SpellZone[0] = hostile;
            f.Link(hostile, 0, false);
            Check(!Chain(f, mechaba, C.Mechaba * 16), replaced
                ? "No send-to-Grave cost through Macro Cosmos" : "No spell payment from a monster-only hand");
        }
    }

    private static void AleisterBattle()
    {
        foreach (int opposingAttack in new[] { 1800, 3000, 4200 })
        {
            var f = new Fixture();
            f.OpponentMain();
            var mechaba = f.Add(C.Mechaba, CardLocation.MonsterZone);
            var aleister = f.Hand(C.Aleister);
            var enemy = f.Threat();
            typeof(ClientCard).GetProperty("Attack").SetValue(enemy, opposingAttack, null);
            f.Duel.Phase = DuelPhase.Damage;
            f.Bot.BattlingMonster = mechaba;
            f.Enemy.BattlingMonster = enemy;
            bool act = Chain(f, aleister, C.Aleister * 16);
            Check(act == (opposingAttack == 3000), "Save an otherwise losing Fusion battle at " + opposingAttack);
            if (!act) continue;
            var spare = f.Add(C.Raidjin, CardLocation.MonsterZone, 1);
            var selected = f.AI.OnSelectCard(new[] { spare, mechaba }, 1, 1, HintMsg.Faceup, false);
            Check(selected.Single() == mechaba, "Apply the boost to the actual battling Fusion");
        }
    }

    private static void LawDodge()
    {
        var f = new Fixture();
        f.OpponentMain();
        var law = f.Add(C.Law, CardLocation.SpellZone);
        law.Position = (int)CardPosition.FaceDownDefence;
        var sorath = f.Add(C.Sorath, CardLocation.MonsterZone);
        var aeon = f.Add(C.Aeon, CardLocation.MonsterZone, 1);
        var pressure = Card(C.InfiniteImpermanence, CardLocation.SpellZone, 1);
        f.Enemy.SpellZone[0] = pressure;
        f.Link(pressure, 0, false);
        f.Duel.CurrentChainInfo.Last().Targets.Add(aeon);
        f.Duel.ChainTargets.Add(aeon);
        f.Duel.LastChainTargets.Add(aeon);
        Check(Chain(f, law, 0), "Let Law convert the marked Fusion before the opponent negates it");
        var paid = f.AI.OnSelectCard(new[] { sorath, aeon }, 1, 1, HintMsg.Release, false);
        Check(paid.Single() == aeon, "Pay the hostile target and keep the unmarked monster");
        f.Pay(aeon, CardLocation.Grave);
        f.Link(law, 0, true);
        var offered = new[] { f.Extra(C.Oceanus), f.Extra(C.Raidjin), f.Extra(C.Mechaba) };
        var chosen = f.AI.OnSelectCard(offered, 1, 1, HintMsg.SpSummon, false);
        Check(chosen.Count == 1 && offered.Contains(chosen.Single()) &&
            chosen.Single().Data.Attribute != aeon.Data.Attribute, "Use a different original Attribute from the live offer");
    }

    private static void SpareInvocation()
    {
        var f = new Fixture();
        f.Hand(C.AshBlossomJoyousSpring);
        var invocation = f.Hand(C.Invocation);
        var impermanence = f.Hand(C.InfiniteImpermanence);
        f.Add(C.CalledByTheGrave, CardLocation.Grave);
        f.Add(C.Almiraj, CardLocation.Removed);
        var aleister = f.Add(C.Aleister, CardLocation.MonsterZone, 1);
        aleister.Position = (int)CardPosition.FaceUpDefence;
        typeof(ClientCard).GetProperty("Disabled").SetValue(aleister, 1, null);
        f.Add(C.Sorath, CardLocation.MonsterZone, 2);
        f.Add(C.Gardna, CardLocation.MonsterZone, 6);
        var menu = Activate(invocation, C.Invocation * 16);
        menu.SpellSetableCards.Add(invocation);
        menu.SpellSetableCards.Add(impermanence);
        var chorozo = f.Extra(C.Chorozo);
        Check(f.Select(menu, C.Chorozo) == chorozo, "Convert Sorath and revived Aleister before the spare Invocation");
    }

    private static void NormalSummon(Fixture f, ClientCard normal)
    {
        // GameBehavior.InternalOnSummoning populates only SummoningCards until MSG_SUMMONED.
        f.Duel.LastSummonedCards.Clear();
        f.Duel.SummoningCards.Add(normal);
        f.Duel.LastSummonPlayer = normal.Controller;
        f.AI.OnSummoning();
        f.Duel.LastSummonedCards.Add(normal);
        f.Duel.SummoningCards.Clear();
    }

    private static void AlmirajFirst()
    {
        var f = new Fixture();
        var impermanence = f.Hand(C.InfiniteImpermanence);
        f.Hand(C.EffectVeiler);
        f.Hand(C.AshBlossomJoyousSpring);
        var invocation = f.Hand(C.Invocation);
        var called = f.Hand(C.CalledByTheGrave);
        var aleister = f.Add(C.Aleister, CardLocation.MonsterZone, 2);
        NormalSummon(f, aleister);
        f.Link(aleister, C.Aleister * 16 + 1, true);
        f.End(false);
        var menu = Activate(invocation, C.Invocation * 16);
        menu.SpellSetableCards.Add(impermanence);
        menu.SpellSetableCards.Add(invocation);
        menu.SpellSetableCards.Add(called);
        var almiraj = f.Extra(C.Almiraj);
        Check(f.Select(menu, C.Almiraj) == almiraj, "Keep Aleister and Almiraj available for the long line");
    }

    private static void MadnessBeforeInvocation(bool hasLaw)
    {
        var f = new Fixture();
        var impermanence = f.Hand(C.InfiniteImpermanence);
        f.Hand(C.AshBlossomJoyousSpring);
        var spare = f.Hand(hasLaw ? C.Law : C.AshBlossomJoyousSpring);
        var called = f.Hand(C.CalledByTheGrave);
        var sorath = f.Add(C.Sorath, CardLocation.Grave);
        f.Add(C.Baybarron, CardLocation.Grave);
        var rem = f.Add(C.Reminiscent, CardLocation.MonsterZone, 2);
        NormalSummon(f, rem);
        f.Link(rem, C.Reminiscent * 16 + 1, true);
        f.End(false);
        f.Pay(rem, CardLocation.Grave);
        f.Add(C.Virakam, CardLocation.MonsterZone, 1);
        f.Add(C.Chorozo, CardLocation.MonsterZone, 2);
        var invocation = f.Add(C.Invocation, CardLocation.SpellZone, 2);
        invocation.Position = (int)CardPosition.FaceDownDefence;
        var menu = Activate(invocation, C.Invocation * 16);
        Fixture.Offer(menu, sorath, C.Sorath * 16 + 1);
        menu.SpellSetableCards.Add(impermanence);
        if (hasLaw) menu.SpellSetableCards.Add(spare);
        menu.SpellSetableCards.Add(called);
        var madness = f.Extra(C.Madness);
        Check(f.Select(menu, C.Madness, C.LittleKnight, C.Masquerena) == madness,
            "Make Madness before consuming the set Invocation " + (hasLaw ? "with Law" : "with duplicate Ash"));
    }

    private static void HeldLaw() { MadnessBeforeInvocation(true); }
    private static void SearchLaw() { MadnessBeforeInvocation(false); }

    private static void RecoverBeforeReminiscent()
    {
        var f = new Fixture();
        var rem = f.Hand(C.Reminiscent);
        f.Hand(C.AshBlossomJoyousSpring);
        var impermanence = f.Hand(C.InfiniteImpermanence);
        f.Add(C.CalledByTheGrave, CardLocation.Grave);
        var invocation = f.Add(C.Invocation, CardLocation.Grave);
        f.Add(C.Almiraj, CardLocation.Removed);
        var aleister = f.Add(C.Aleister, CardLocation.MonsterZone, 2);
        NormalSummon(f, aleister);
        f.Pay(aleister, CardLocation.Removed);
        f.Add(C.Sorath, CardLocation.MonsterZone, 2);
        f.Add(C.Gardna, CardLocation.MonsterZone, 6);
        var menu = Activate(rem, C.Reminiscent * 16);
        Fixture.Offer(menu, invocation, C.Invocation * 16 + 1);
        menu.SpellSetableCards.Add(impermanence);
        Check(f.Select(menu) == invocation, "Recover Aleister for Sorath before spending the held Reminiscent");
    }

    private static void PlaceSpell(Fixture f, ClientCard card, int slot, bool set)
    {
        f.Bot.Hand.Remove(card);
        card.LastLocation = CardLocation.Hand;
        card.Location = CardLocation.SpellZone;
        card.Sequence = slot;
        card.Position = (int)(set ? CardPosition.FaceDownDefence : CardPosition.FaceUpAttack);
        f.Bot.SpellZone[slot] = card;
        f.AI.OnMove(card, 0, (int)CardLocation.Hand, 0, (int)CardLocation.SpellZone);
    }

    private static void ActivateInvocation(Fixture f, ClientCard invocation)
    {
        PlaceSpell(f, invocation, 2, false);
        f.Link(invocation, C.Invocation * 16, true);
    }

    private static ClientCard LinkSummon(Fixture f, ClientCard material, int extra)
    {
        var selected = f.AI.OnSelectCard(new[] { material }, 1, 1, HintMsg.LinkMaterial, false);
        Check(selected.Single() == material, "Consume the actual Link material for " + extra);
        f.Pay(material, CardLocation.Grave);
        var monster = f.Add(extra, CardLocation.MonsterZone, 6);
        monster.LastLocation = CardLocation.Extra;
        f.AI.OnMove(monster, 0, (int)CardLocation.Extra, 0, (int)CardLocation.MonsterZone);
        f.Duel.LastSummonedCards.Clear();
        f.AI.CleanSelectMaterials();
        f.Duel.SummoningCards.Add(monster);
        f.Duel.LastSummonPlayer = 0;
        f.AI.OnSpSummoning();
        monster.IsSpecialSummoned = true;
        f.Duel.LastSummonedCards.Add(monster);
        f.AI.OnSpSummoned();
        f.Duel.SummoningCards.Clear();
        return monster;
    }

    private static void VirakamAfterSorath()
    {
        var f = new Fixture();
        var impermanence = f.Hand(C.InfiniteImpermanence);
        f.Hand(C.Reminiscent);
        var virakam = f.Hand(C.Virakam);
        f.Hand(C.AshBlossomJoyousSpring);
        var invocation = f.Hand(C.Invocation);
        var aleister = f.Add(C.Aleister, CardLocation.MonsterZone, 2);
        NormalSummon(f, aleister);
        Check(f.Select(new MainPhase(), C.Almiraj) == f.Extra(C.Almiraj), "Use the normal Aleister as Link material");
        var almiraj = LinkSummon(f, aleister, C.Almiraj);
        Check(f.Select(new MainPhase(), C.Gardna) == f.Extra(C.Gardna), "Take the offered Gardna link");
        LinkSummon(f, almiraj, C.Gardna);
        var menu = Activate(virakam, C.Virakam * 16);
        Fixture.Offer(menu, invocation, C.Invocation * 16);
        menu.SpellSetableCards.Add(impermanence);
        menu.SpellSetableCards.Add(invocation);
        Check(f.Select(menu) == invocation, "Start the Sorath route before Virakam with all three starters");
        ActivateInvocation(f, invocation);
        var offers = new[] { f.Extra(C.Sorath), f.Extra(C.Omega), f.Extra(C.Mechaba),
            f.Extra(C.Baybarron), f.Extra(C.Oceanus) };
        var fusion = f.AI.OnSelectCard(offers, 1, 1, HintMsg.SpSummon, false);
        Check(fusion.Single() == offers[0], "Choose Sorath on the five-way Fusion prompt after Gardna");
    }

    private static void DarkHoleDefense()
    {
        var f = new Fixture();
        var mechaba = f.Add(C.Mechaba, CardLocation.MonsterZone);
        f.Add(C.Oceanus, CardLocation.MonsterZone, 6);
        f.Hand(C.AshBlossomJoyousSpring);
        var called = f.Hand(C.CalledByTheGrave);
        var menu = new MainPhase { CanEndPhase = true };
        menu.SpellSetableCards.Add(called);
        f.Duel.MainPhase = menu;
        Check(f.AI.OnSelectIdleCmd(menu).Action == MainPhaseAction.MainAction.ToEndPhase,
            "Keep the last spell in hand for a live Mechaba payment");
        f.OpponentMain();
        var hole = Card(53129443, CardLocation.SpellZone, 1);
        f.Enemy.SpellZone[0] = hole;
        f.Link(hole, 0, false);
        Check(Chain(f, mechaba, C.Mechaba * 16), "Protect the board against Dark Hole with Mechaba");
        var selected = f.AI.OnSelectCard(new[] { called }, 1, 1, HintMsg.Discard, false);
        Check(selected.Single() == called, "Send the retained spell to negate Dark Hole");
    }

    private static void ClearBirth()
    {
        var f = new Fixture();
        f.Duel.Turn = 2;
        f.AI.OnNewTurn();
        f.AI.OnNewPhase();
        f.Threat(68304193);
        f.Enemy.SpellZone[0] = Card(69540484, CardLocation.SpellZone, 1);
        var duster = f.Hand(C.HarpiesFeatherDuster);
        var invocation = f.Hand(C.Invocation);
        f.Add(C.Aleister, CardLocation.Grave);
        f.Add(C.Almiraj, CardLocation.Grave);
        var menu = Activate(invocation, C.Invocation * 16);
        Fixture.Offer(menu, duster, 0);
        Check(f.Select(menu) == duster, "Clear an active Kashtira Birth before exposing both grave materials");
    }

    private static void ChorozoBeforeReminiscent()
    {
        var f = new Fixture();
        var rem = f.Hand(C.Reminiscent);
        var impermanence = f.Hand(C.InfiniteImpermanence);
        f.Hand(C.AshBlossomJoyousSpring);
        f.Add(C.CalledByTheGrave, CardLocation.Grave);
        f.Add(C.Almiraj, CardLocation.Removed);
        var aleister = f.Add(C.Aleister, CardLocation.MonsterZone, 1);
        aleister.Position = (int)CardPosition.FaceUpDefence;
        typeof(ClientCard).GetProperty("Disabled").SetValue(aleister, 1, null);
        f.Add(C.Sorath, CardLocation.MonsterZone, 2);
        f.Add(C.Gardna, CardLocation.MonsterZone, 6);
        var menu = Activate(rem, C.Reminiscent * 16);
        menu.SpellSetableCards.Add(impermanence);
        var chorozo = f.Extra(C.Chorozo);
        Check(f.Select(menu, C.Chorozo) == chorozo, "Make Chorozo before the held Reminiscent after Sorath revives Aleister");
    }

    private static void OgreAfterPayment()
    {
        var f = new Fixture();
        var rem = f.Add(C.Reminiscent, CardLocation.MonsterZone, 2);
        NormalSummon(f, rem);
        f.Hand(C.Raigeki);
        f.Hand(C.InfiniteImpermanence);
        f.Hand(C.EffectVeiler);
        f.Hand(C.SolemnJudgment);
        f.Pay(f.Extra(C.Mechaba), CardLocation.Removed);
        f.Link(rem, C.Reminiscent * 16 + 1, false);
        var ogre = Card(59438930, CardLocation.Hand, 1);
        f.Link(ogre, ogre.Id * 16, true);
        ogre.Location = CardLocation.Grave;
        f.Enemy.Graveyard.Add(ogre);
        f.Pay(rem, CardLocation.Grave);
        f.AI.OnChainSolved(2);
        f.Duel.SolvingChainIndex = 1;
        var search = new[] {
            Card(C.Invocation, CardLocation.Deck, 0), Card(C.Invocation, CardLocation.Deck, 0),
            Card(C.Invocation, CardLocation.Deck, 0), Card(C.Sword, CardLocation.Deck, 0),
            Card(C.Sword, CardLocation.Deck, 0), Card(C.Sword, CardLocation.Deck, 0)
        };
        var chosen = f.AI.OnSelectCard(search, 1, 1, HintMsg.AddToHand, false);
        Check(search.Take(3).Contains(chosen.Single()), "Find Invocation after Ogre destroys Reminiscent before the paid search resolves");
        f.End(false);
        var invocation = f.Hand(C.Invocation);
        Check(f.Select(Activate(invocation, C.Invocation * 16)) == invocation,
            "Use the two public graveyards after Ogre without reclaiming Mechaba");
        ActivateInvocation(f, invocation);
        var baybarron = f.Extra(C.Baybarron);
        Check(f.AI.OnSelectCard(new[] { baybarron }, 1, 1, HintMsg.SpSummon, false).Single() == baybarron,
            "Use the actual Baybarron offer after a paid search");
    }

    private static void DrawPressure(int effect)
    {
        var f = new Fixture();
        var tax = Card(effect, CardLocation.Hand, 1);
        f.Link(tax, effect * 16, true);
        tax.Location = CardLocation.Grave;
        f.Enemy.Graveyard.Add(tax);
        f.End(false);
        var aleister = f.Add(C.Aleister, CardLocation.MonsterZone, 2);
        NormalSummon(f, aleister);
        f.Hand(C.Raigeki);
        f.Hand(C.InfiniteImpermanence);
        f.Hand(C.HarpiesFeatherDuster);
        f.Hand(C.SolemnJudgment);
        var invocation = f.Hand(C.Invocation);
        var almiraj = f.Extra(C.Almiraj);
        var opening = Activate(invocation, C.Invocation * 16);
        foreach (var card in f.Bot.Hand) opening.SpellSetableCards.Add(card);
        Check(f.Select(opening, C.Almiraj) == almiraj, "Preserve the short LIGHT Fusion line under " + effect);
        LinkSummon(f, aleister, C.Almiraj);
        Check(f.Select(new MainPhase(), C.Gardna) == f.Extra(C.Gardna), "Take Gardna under " + effect);
        var gardna = LinkSummon(f, almiraj, C.Gardna);
        Check(f.Select(Activate(invocation, C.Invocation * 16)) == invocation, "Keep the legal Fusion under " + effect);
        ActivateInvocation(f, invocation);
        var offers = new[] { f.Extra(C.Sorath), f.Extra(C.Omega), f.Extra(C.Mechaba),
            f.Extra(C.Baybarron) };
        if (effect == 42141493) offers = offers.Concat(new[] { f.Extra(C.Raidjin) }).ToArray();
        var fusion = f.AI.OnSelectCard(offers, 1, 1, HintMsg.SpSummon, false);
        Check(fusion.Single() == offers[2], "Take the short Mechaba route under " + effect);
        f.Pay(aleister, CardLocation.Removed);
        f.Pay(gardna, CardLocation.Removed);
        f.Pay(invocation, CardLocation.Grave);
        f.Add(C.Mechaba, CardLocation.MonsterZone, 2);
        f.End(false);
        Check(f.Select(Activate(invocation, C.Invocation * 16 + 1)) == invocation,
            "Recycle Invocation without feeding an extra special summon to " + effect);
    }

    private static void FuwalosLine() { DrawPressure(42141493); }
    private static void MaxxLine() { DrawPressure(C.MaxxC); }

    private static void LethalBoost()
    {
        var f = new Fixture();
        f.Duel.Turn = 3;
        f.Duel.Phase = DuelPhase.BattleStep;
        f.Enemy.LifePoints = 500;
        f.AI.OnNewTurn();
        f.AI.OnNewPhase();
        var mechaba = f.Add(C.Mechaba, CardLocation.MonsterZone);
        var aleister = f.Hand(C.Aleister);
        var target = f.Threat(89631139);
        var battle = new BattlePhase { CanEndPhase = true, CanMainPhaseTwo = true };
        battle.AttackableCards.Add(mechaba);
        var reply = f.AI.OnSelectBattleCmd(battle);
        Check(reply.Action == BattlePhaseAction.BattleAction.Attack, "Declare exact lethal through a 3000 ATK monster");
        var selected = f.AI.OnSelectCard(new[] { target }, 1, 1, HintMsg.AttackTarget, false);
        Check(selected.Single() == target, "Target the visible defender for the 500 damage attack");
        f.Bot.BattlingMonster = mechaba;
        f.Enemy.BattlingMonster = target;
        f.Duel.Phase = DuelPhase.Damage;
        f.AI.OnNewPhase();
        Check(Chain(f, aleister, C.Aleister * 16), "Apply the lethal boost in the Damage Step");
        Check(f.AI.OnSelectCard(new[] { mechaba }, 1, 1, HintMsg.Faceup, false).Single() == mechaba,
            "Boost the actual attacking Mechaba");
    }

    private static void GardnaBeforeInvocation()
    {
        var f = new Fixture();
        f.Hand(C.EffectVeiler);
        var invocation = f.Hand(C.Invocation);
        var impermanence = f.Hand(C.InfiniteImpermanence);
        f.Hand(C.Reminiscent);
        f.Hand(C.AshBlossomJoyousSpring);
        var aleister = f.Add(C.Aleister, CardLocation.MonsterZone, 2);
        NormalSummon(f, aleister);
        f.Link(aleister, C.Aleister * 16 + 1, true);
        f.End(false);
        var almiraj = f.Extra(C.Almiraj);
        Check(f.Select(Activate(invocation, C.Invocation * 16), C.Almiraj) == almiraj,
            "Take Almiraj with both Aleisters available");
        LinkSummon(f, aleister, C.Almiraj);
        var menu = Activate(invocation, C.Invocation * 16);
        menu.SpellSetableCards.Add(invocation);
        menu.SpellSetableCards.Add(impermanence);
        var gardna = f.Extra(C.Gardna);
        Check(f.Select(menu, C.Gardna) == gardna, "Use Gardna before committing Ash as a FIRE Fusion material");
    }

    private static void BattleWithSorath(bool defense, bool gardna)
    {
        var f = new Fixture();
        f.Duel.Turn = 3;
        f.Duel.Player = defense ? 1 : 0;
        f.Duel.Phase = DuelPhase.BattleStep;
        f.Enemy.LifePoints = defense ? 8000 : 500;
        f.AI.OnNewTurn();
        f.AI.OnNewPhase();
        var boss = f.Add(C.Mechaba, CardLocation.MonsterZone);
        var sorath = f.Add(C.Sorath, CardLocation.MonsterZone, 1);
        sorath.Position = (int)CardPosition.FaceUpDefence;
        if (gardna) f.Add(C.Gardna, CardLocation.MonsterZone, 5).Attacked = true;
        var aleister = f.Hand(C.Aleister);
        var enemy = f.Threat(89631139);
        if (!defense)
        {
            var menu = new BattlePhase { CanEndPhase = true, CanMainPhaseTwo = true };
            menu.AttackableCards.Add(boss);
            var reply = f.AI.OnSelectBattleCmd(menu);
            Check(reply.Action == BattlePhaseAction.BattleAction.Attack, "Commit a visible 500 damage lethal with Sorath in defense");
            var target = f.AI.OnSelectCard(new[] { enemy }, 1, 1, HintMsg.AttackTarget, false);
            Check(target.Single() == enemy, "Target Blue-Eyes with Mechaba");
        }
        f.Bot.BattlingMonster = boss;
        f.Enemy.BattlingMonster = enemy;
        f.Duel.Phase = DuelPhase.Damage;
        f.AI.OnNewPhase();
        Check(Chain(f, aleister, C.Aleister * 16), "Spend Aleister for the current 2500 versus 3000 battle");
        var chosen = f.AI.OnSelectCard(new[] { sorath, boss }, 1, 1, HintMsg.Faceup, false).Single();
        Check(chosen == boss, defense ? "Boost the attacked Mechaba while Sorath and Gardna are present" :
            "Boost the committed attacker with Gardna " + (gardna ? "spent" : "absent"));
        if (!defense)
            Check(boss.Attack + 1000 - enemy.Attack == f.Enemy.LifePoints, "The selected boost reaches exact lethal");
    }

    private static void AttackWithGardna() { BattleWithSorath(false, true); }
    private static void AttackWithoutGardna() { BattleWithSorath(false, false); }
    private static void DefendWithGardna() { BattleWithSorath(true, true); }

    private static void SorathSetup()
    {
        var f = new Fixture();
        var sorath = f.Add(C.Sorath, CardLocation.MonsterZone, 2);
        f.Add(C.Gardna, CardLocation.MonsterZone, 6);
        var aleister = f.Hand(C.Aleister);
        Check(Chain(f, aleister, C.Aleister * 16), "Keep the Main Phase Sorath setup");
        Check(f.AI.OnSelectCard(new[] { sorath }, 1, 1, HintMsg.Faceup, false).Single() == sorath,
            "Target Sorath during the setup without an active battle");
    }

    private static void EmergencySet()
    {
        foreach (int life in new[] { 3700, 8000 })
        {
            var f = new Fixture();
            f.Duel.Turn = 3;
            f.Bot.LifePoints = life;
            f.AI.OnNewTurn();
            f.AI.OnNewPhase();
            var menu = f.Duel.MainPhase = new MainPhase { CanEndPhase = true, CanBattlePhase = true };
            foreach (int id in new[] { C.Virakam, C.GhostBelleHauntedMansion })
            {
                var card = f.Hand(id);
                card.ActionIndex[(int)MainPhaseAction.MainAction.SetMonster] = menu.MonsterSetableCards.Count;
                menu.MonsterSetableCards.Add(card);
                menu.SummonableCards.Add(card);
            }
            f.Threat(59281922, 1);
            var infinity = f.Threat(10443957, 2);
            typeof(ClientCard).GetProperty("Attack").SetValue(infinity, 2500);
            menu.SpellSetableCards.Add(f.Hand(C.Invocation));
            var action = f.AI.OnSelectIdleCmd(menu);
            Check((action.Action == MainPhaseAction.MainAction.SetMonster) == (life == 3700),
                "Use the spare body only against visible lethal, LP " + life);
        }
    }

    private static Fixture ColumnTurn(int turn = 3)
    {
        var f = new Fixture();
        f.Duel.Turn = turn;
        f.AI.OnNewTurn();
        f.AI.OnNewPhase();
        return f;
    }

    private static void ResolveImperm(Fixture f, int side, int slot, bool hint, string mode, int ownTarget = C.Mechaba)
    {
        var infinity = side == 0 ? f.Threat(10443957) : f.Add(ownTarget, CardLocation.MonsterZone);
        var trap = side == 0 ? f.Add(C.InfiniteImpermanence, CardLocation.SpellZone, slot)
            : Card(C.InfiniteImpermanence, CardLocation.SpellZone, 1);
        trap.Sequence = slot;
        f.Duel.Fields[side].SpellZone[slot] = trap;
        if (mode == "hand")
        {
            trap.LastLocation = CardLocation.Hand;
            f.AI.OnMove(trap, side, (int)CardLocation.Hand, side, (int)CardLocation.SpellZone);
        }
        else
        {
            if (mode == "infinity")
            {
                var field = f.Add(C.Meltdown, CardLocation.SpellZone, 5);
                f.Link(field, 0, false);
                f.Link(infinity, 10443957 * 16 + 2, false);
            }
            f.AI.OnPosChange(trap, (int)CardPosition.FaceDownDefence, trap.Position);
        }
        f.Link(trap, 0, true);
        f.Duel.CurrentChainInfo.Last().Targets.Add(infinity);
        if (mode == "source left") f.Pay(trap, CardLocation.Grave);
        if (mode == "target left")
        {
            f.Enemy.MonsterZone[infinity.Sequence] = null;
            infinity.Location = CardLocation.Grave;
            f.Enemy.Graveyard.Add(infinity);
            f.AI.OnMove(infinity, 1, (int)CardLocation.MonsterZone, 1, (int)CardLocation.Grave);
        }
        if (hint) f.AI.OnHintZone(side, 0x100 << slot);
        if (mode == "infinity")
        {
            f.AI.OnChainSolved(3);
            f.Duel.SolvingChainIndex = 2;
            f.Duel.NegatedChainIndexList.Add(2);
            f.AI.OnChainSolved(2);
            f.Duel.SolvingChainIndex = 1;
            f.AI.OnChainSolved(1);
            f.AI.OnChainEnd();
            f.Duel.CurrentChain.Clear();
            f.Duel.CurrentChainInfo.Clear();
            f.Duel.NegatedChainIndexList.Clear();
            f.Duel.SolvingChainIndex = 0;
            f.Duel.LastChainPlayer = -1;
        }
        else f.End(mode == "negated");
        if (trap.Location == CardLocation.SpellZone)
        {
            if (side == 0) f.Pay(trap, CardLocation.Grave);
            else
            {
                f.Enemy.SpellZone[slot] = null;
                trap.Location = CardLocation.Grave;
                f.Enemy.Graveyard.Add(trap);
                f.AI.OnMove(trap, 1, (int)CardLocation.SpellZone, 1, (int)CardLocation.Grave);
            }
        }
    }

    private static void InvocationAfterInfinity()
    {
        var f = ColumnTurn();
        f.Add(C.Sword, CardLocation.SpellZone, 1).Position = (int)CardPosition.FaceDownDefence;
        f.Add(C.Law, CardLocation.SpellZone, 2).Position = (int)CardPosition.FaceDownDefence;
        ResolveImperm(f, 0, 3, false, "infinity");
        Check(f.AI.OnSelectPlace(C.Invocation, 1, 0x1900u) == 0x100u,
            "After Meltdown, Infinity and a set Impermanence, Invocation avoids column three without a hint");
        var virakam = f.Add(C.Virakam, CardLocation.MonsterZone, 1);
        f.Link(virakam, C.Virakam * 16 + 1, true);
        Check(f.AI.OnSelectPlace(0, 1, 0x1900u) == 0x100u,
            "An unnamed placement from Virakam avoids the same blocked column");
        f.End(false);
        Check(f.AI.OnSelectPlace(C.Invocation, 1, 0x800u) == 0x800u
            && f.AI.OnSelectPlace(C.Invocation, 1, 0x1800u) == 0x1000u,
            "A mandatory singleton cannot redirect a later safe placement");
        Check(f.AI.OnSelectPlace(C.Meltdown, 1, 0x2000u) == 0x2000u
            && f.AI.OnSelectPlace(C.Oceanus, 1, 0x61u) == 0x40u
            && f.AI.OnSelectPlace(0, 1, 0x19000000u) == 0x08000000u,
            "Preserve field, Oceanus Extra Monster Zone and opposing spell placements");
        f.Duel.Turn++;
        f.Duel.Player = 1;
        f.AI.OnNewTurn();
        f.AI.OnNewPhase();
        Check(f.AI.OnSelectPlace(C.Invocation, 1, 0x1900u) == 0x800u,
            "The column expires on the next turn");
    }

    private static void HintedColumns()
    {
        foreach (int side in new[] { 0, 1 })
        {
            for (int slot = 0; slot < 5; slot++)
            {
                var f = ColumnTurn();
                ResolveImperm(f, side, slot, true, "resolved");
                int local = side == 0 ? slot : 4 - slot;
                int other = 1 << ((local + 1) % 5);
                uint mask = (uint)((other | (1 << local)) << 8);
                f.AI.SelectPlace(1 << local);
                Check(f.AI.OnSelectPlace(C.Invocation, 1, mask) == (uint)(other << 8),
                    "Translate zone hints for player " + side + " slot " + slot + " before a queued placement");
            }
        }
        var both = ColumnTurn();
        ResolveImperm(both, 0, 2, true, "resolved");
        ResolveImperm(both, 1, 3, true, "resolved");
        Check(both.AI.OnSelectPlace(0, 1, 0x1f00u) == 0x800u
            && both.AI.OnSelectPlace(0, 1, 0x600u) == 0x400u,
            "Track multiple columns and preserve the offered mask if all are blocked");
    }

    private static void PlacementScope()
    {
        var f = ColumnTurn();
        ResolveImperm(f, 0, 1, false, "resolved");
        ResolveImperm(f, 1, 2, true, "resolved");
        Check(f.AI.OnSelectPlace(C.Invocation, 1, 0x700u) == 0x100u,
            "Use the open alternative to both a hinted column and our own inferred column");
        Check(f.AI.OnSelectPlace(C.Invocation, 1, 0x600u) == 0x200u,
            "Prefer the inferred risk if the only other offered column is confirmed disabled");
        var menu = f.Duel.MainPhase = new MainPhase { CanEndPhase = true };
        menu.SpellSetableCards.Add(f.Hand(C.SolemnJudgment));
        Check(f.AI.OnSelectIdleCmd(menu).Action == MainPhaseAction.MainAction.SetSpell
            && f.AI.OnSelectPlace(0, 1, 0x700u) == 0x400u
            && f.AI.OnSelectPlace(C.SolemnJudgment, 1, 0x700u) == 0x400u,
            "Preserve manual placement when setting a trap for a later turn");
    }

    private static void RequiredSet()
    {
        var f = ColumnTurn();
        ResolveImperm(f, 1, 2, true, "resolved");
        f.Threat(Diabellze);
        f.Link(Card(C.MaxxC, CardLocation.Hand, 1), C.MaxxC * 16, true);
        f.End(false);
        f.Add(C.Aleister, CardLocation.MonsterZone, 1);
        f.Hand(C.EffectVeiler);
        var menu = f.Duel.MainPhase = new MainPhase { CanEndPhase = true };
        menu.SpellSetableCards.Add(f.Hand(C.Invocation));
        Check(f.AI.OnSelectIdleCmd(menu).Action == MainPhaseAction.MainAction.SetSpell,
            "Set Invocation first when Diabellze requires it");
        Check(f.AI.OnSelectPlace(C.Invocation, 1, 0x700u) == 0x200u
            && f.AI.OnSelectPlace(0, 1, 0x700u) == 0x200u,
            "Keep a same-turn Invocation out of the negated column");
    }

    private static Fixture DiabellzeColumn(bool negated = false)
    {
        var f = ColumnTurn(2);
        f.Threat(Diabellze);
        f.Add(C.EffectVeiler, CardLocation.Grave);
        // Opposing slot 3 mirrors to our slot 1. The negated Aleister is still Fusion material.
        ResolveImperm(f, 1, 3, !negated, negated ? "negated" : "resolved", C.Aleister);
        if (!negated) typeof(ClientCard).GetProperty("Disabled").SetValue(f.Bot.MonsterZone[0], 1, null);
        return f;
    }

    private static void BlockedSet()
    {
        var f = DiabellzeColumn();
        f.Add(C.Law, CardLocation.SpellZone, 0).Position = (int)CardPosition.FaceDownDefence;
        f.Add(C.CalledByTheGrave, CardLocation.SpellZone, 2).Position = (int)CardPosition.FaceDownDefence;
        f.Add(C.SolemnJudgment, CardLocation.SpellZone, 3).Position = (int)CardPosition.FaceDownDefence;
        f.Add(C.InfiniteImpermanence, CardLocation.SpellZone, 4).Position = (int)CardPosition.FaceDownDefence;
        var invocation = f.Hand(C.Invocation);
        var menu = f.Duel.MainPhase = new MainPhase { CanEndPhase = true };
        menu.SpellSetableCards.Add(invocation);
        Check(f.AI.OnSelectIdleCmd(menu).Action == MainPhaseAction.MainAction.ToEndPhase,
            "Keep Invocation in hand when Diabellze would force a set in the only disabled column");
    }

    private static void NoSafeReplacement()
    {
        var f = ColumnTurn(4);
        f.Threat(53765052); // Diabellze the Original Sinkeeper
        ResolveImperm(f, 1, 3, true, "resolved", C.Aleister);
        f.Pay(f.Bot.MonsterZone[0], CardLocation.Grave);
        ResolveImperm(f, 1, 1, true, "resolved", C.Virakam);
        f.Add(C.Law, CardLocation.SpellZone, 0).Position = (int)CardPosition.FaceDownDefence;
        f.Add(C.CalledByTheGrave, CardLocation.SpellZone, 2).Position = (int)CardPosition.FaceDownDefence;
        f.Add(C.SolemnJudgment, CardLocation.SpellZone, 4).Position = (int)CardPosition.FaceDownDefence;
        var blocked = f.Add(C.Invocation, CardLocation.SpellZone, 1);
        blocked.Position = (int)CardPosition.FaceDownDefence;
        var spare = f.Hand(C.Invocation);
        var spent = f.Add(C.Invocation, CardLocation.Grave);
        var banished = f.Add(C.Aleister, CardLocation.Removed);
        var menu = Activate(blocked, C.Invocation * 16);
        Fixture.Offer(menu, spent, C.Invocation * 16 + 1);
        menu.SpellSetableCards.Add(spare);
        Check(f.Select(menu) == spent && f.AI.OnSelectCard(new[] { banished }, 1, 1,
            HintMsg.ReturnToHand, false).Single() == banished && f.Bot.Hand.Contains(spare),
            "Use the graveyard copy when both the set Invocation and the last empty column are disabled");
    }

    private static void BlockedActivation()
    {
        var f = DiabellzeColumn();
        var blocked = f.Add(C.Invocation, CardLocation.SpellZone, 1);
        blocked.Position = (int)CardPosition.FaceDownDefence;
        Check(f.Select(Activate(blocked, C.Invocation * 16)) == null,
            "Decline the set Invocation in the confirmed disabled column even without card status");
        var spent = f.Add(C.Invocation, CardLocation.Grave);
        var banished = f.Add(C.Aleister, CardLocation.Removed);
        var menu = Activate(blocked, C.Invocation * 16);
        Fixture.Offer(menu, spent, C.Invocation * 16 + 1);
        Check(f.Select(menu) == spent &&
            f.AI.OnSelectCard(new[] { banished }, 1, 1, HintMsg.ReturnToHand, false).Single() == banished,
            "The column does not prevent the graveyard Invocation from recovering Aleister");
        f.Link(spent, C.Invocation * 16 + 1, true);
        f.End(true);
        f.Duel.Turn += 2;
        f.AI.OnNewTurn();
        f.AI.OnNewPhase();
        typeof(ClientCard).GetProperty("Disabled").SetValue(f.Bot.MonsterZone[0], 0, null);
        Check(f.Select(Activate(blocked, C.Invocation * 16)) == blocked,
            "The same set Invocation becomes usable on our next turn");
    }

    private static void InterruptedColumn()
    {
        var f = DiabellzeColumn(true);
        var live = f.Add(C.Invocation, CardLocation.SpellZone, 1);
        live.Position = (int)CardPosition.FaceDownDefence;
        var menu = Activate(live, C.Invocation * 16);
        menu.SpellSetableCards.Add(f.Hand(C.Invocation));
        Check(f.Select(menu) == live, "A negated Impermanence leaves the original set Invocation usable");
    }

    private static void ReplacementInvocation()
    {
        foreach (bool reverse in new[] { false, true })
        {
            var f = DiabellzeColumn();
            var blocked = f.Add(C.Invocation, CardLocation.SpellZone, 1);
            blocked.Position = (int)CardPosition.FaceDownDefence;
            var live = f.Hand(C.Invocation);
            var menu = f.Duel.MainPhase = Activate(blocked, C.Invocation * 16);
            menu.CanEndPhase = true;
            menu.SpellSetableCards.Add(live);
            var action = f.AI.OnSelectIdleCmd(menu);
            Check(action.Action == MainPhaseAction.MainAction.SetSpell && menu.SpellSetableCards[action.Index] == live,
                "Under Diabellze, set a fresh Invocation when the existing offer is in a disabled column");
            uint place = f.AI.OnSelectPlace(C.Invocation, 1, 0x1d00u);
            Check((place & 0x1d00u) == place && place != 0 && (place & (place - 1)) == 0,
                "Return exactly one open column for the new copy");
            PlaceSpell(f, live, Enumerable.Range(0, 5).Single(i => place == (0x100u << i)), true);
            var offers = Activate(reverse ? live : blocked, C.Invocation * 16);
            Fixture.Offer(offers, reverse ? blocked : live, C.Invocation * 16);
            Check(f.Select(offers) == live, "Activate only the safe copy in either offer order");
            live.Position = (int)CardPosition.FaceUpAttack;
            f.AI.OnPosChange(live, (int)CardPosition.FaceDownDefence, live.Position);
            f.Link(live, C.Invocation * 16, true);
            var mechaba = f.Extra(C.Mechaba);
            var fusions = new[] { f.Extra(C.Baybarron), mechaba };
            var materials = new[] { f.Bot.MonsterZone[0], f.Bot.Graveyard.Single(c => c.IsCode(C.EffectVeiler)) };
            if (reverse)
            {
                Array.Reverse(fusions);
                Array.Reverse(materials);
            }
            Check(f.AI.OnSelectCard(fusions, 1, 1, HintMsg.SpSummon, false).Single() == mechaba,
                "Choose Mechaba over Baybarron when Aleister will be banished and Virakam has no enabler");
            Check(FusionPair(f, materials) && f.Bot.SpellZone[1] == blocked && blocked.IsFacedown(),
                "Fuse Aleister with the spent LIGHT monster and leave the blocked copy set");
        }
    }

    private static bool FusionPair(Fixture f, ClientCard[] materials)
    {
        // FOperationMix uses SelectSubGroup and offers one forward choice per prompt.
        var first = f.AI.OnSelectCard(materials, 1, 1, HintMsg.FusionMaterial, false).Single();
        var rest = materials.Where(c => c != first).ToArray();
        return rest.Length == 1 && f.AI.OnSelectCard(rest, 1, 1, HintMsg.FusionMaterial, false).Single() == rest[0];
    }

    private static void DiabellzeFusion(bool taxed)
    {
        var f = ColumnTurn(2);
        f.Threat(Diabellze);
        f.Hand(C.MaxxC);
        f.Hand(C.Law);
        f.Hand(C.SolemnJudgment);
        f.Hand(C.CalledByTheGrave);
        f.Hand(C.InfiniteImpermanence);
        var aleister = f.Add(C.Aleister, CardLocation.MonsterZone, 2);
        NormalSummon(f, aleister);
        var invocation = f.Add(C.Invocation, CardLocation.SpellZone, 2);
        invocation.Position = (int)CardPosition.FaceDownDefence;
        Check(f.Select(Activate(invocation, C.Invocation * 16), C.Almiraj) == f.Extra(C.Almiraj),
            "Use Almiraj before flipping a usable set Invocation under Diabellze");
        var almiraj = LinkSummon(f, aleister, C.Almiraj);
        Check(f.Select(Activate(invocation, C.Invocation * 16), C.Gardna) == f.Extra(C.Gardna),
            "Build the LIGHT and FIRE options with Gardna under Diabellze");
        var gardna = LinkSummon(f, almiraj, C.Gardna);
        if (taxed)
        {
            var tax = Fixture.OpponentCard(C.MaxxC, CardLocation.Hand);
            f.Link(tax, C.MaxxC * 16, true);
            tax.Location = CardLocation.Grave;
            f.Enemy.Graveyard.Add(tax);
            f.End(false);
        }
        Check(f.Select(Activate(invocation, C.Invocation * 16)) == invocation,
            "Use the set Invocation after both Links");
        invocation.Position = (int)CardPosition.FaceUpAttack;
        f.AI.OnPosChange(invocation, (int)CardPosition.FaceDownDefence, invocation.Position);
        f.Link(invocation, C.Invocation * 16, true);
        var fusions = new[] { f.Extra(C.Baybarron), f.Extra(C.Mechaba), f.Extra(C.Omega), f.Extra(C.Sorath) };
        if (taxed) Array.Reverse(fusions);
        var expected = f.Extra(taxed ? C.Mechaba : C.Sorath);
        Check(f.AI.OnSelectCard(fusions, 1, 1, HintMsg.SpSummon, false).Single() == expected,
            taxed ? "Shorten to Mechaba under Maxx C after Gardna" : "Choose Sorath to continue Aleister routes 01 and 02");
        var materials = new[] { taxed ? gardna : almiraj, aleister };
        Check(FusionPair(f, materials),
            taxed ? "Banish Gardna with Aleister for Mechaba" : "Banish Almiraj with Aleister and preserve Gardna");
    }

    private static void DiabellzeSorath() { DiabellzeFusion(false); }
    private static void DiabellzeMechaba() { DiabellzeFusion(true); }

    private static void ProtectAleister()
    {
        foreach (bool reverse in new[] { false, true })
        {
            var f = ColumnTurn(2);
            var chixiao = f.Threat(Chixiao, reverse ? 1 : 0);
            var other = f.Threat(96633955, reverse ? 0 : 1); // Swordsoul Supreme Sovereign - Chengying
            // Mo Ye or Tenyi Spirit - Ashuna provides a visible cost in the opposing GY.
            f.Enemy.Graveyard.Add(Fixture.OpponentCard(reverse ? 87052196 : 20001443, CardLocation.Grave));
            var trap = f.Hand(C.InfiniteImpermanence);
            var aleister = f.Hand(C.Aleister);
            var menu = Activate(trap, 0);
            menu.SummonableCards.Add(aleister);
            menu.SpellSetableCards.Add(trap);
            Check(f.Select(menu) == trap, "Protect the lone Aleister search before losing the hand Impermanence window");
            PlaceSpell(f, trap, 2, false);
            var targets = reverse ? new[] { chixiao, other } : new[] { other, chixiao };
            Check(f.AI.OnSelectCard(targets, 1, 1, HintMsg.Disable, false).Single() == chixiao &&
                !f.AI.HaveSelectedCards(), "Target the live Chixiao exactly once in either target order");
            f.Link(trap, 0, true);
            f.Duel.CurrentChainInfo.Last().Targets.Add(chixiao);
            f.End(reverse);
            f.Pay(trap, CardLocation.Grave);
            if (!reverse) typeof(ClientCard).GetProperty("Disabled").SetValue(chixiao, 1, null);
            var next = new MainPhase();
            next.SummonableCards.Add(aleister);
            Check(f.Select(next) == aleister && f.Bot.Graveyard.Contains(trap),
                reverse ? "Continue with the actual starter after Impermanence was negated" :
                    "Normal Summon Aleister after disabling Chixiao");
        }
    }

    private static void SaveImpermanence()
    {
        foreach (var reason in new[] { "no public cost", "disabled", "backup Invocation", "no summon", "spent", "search" })
        {
            var f = ColumnTurn(2);
            var chixiao = f.Threat(Chixiao);
            var aleister = f.Hand(C.Aleister);
            var trap = f.Hand(C.InfiniteImpermanence);
            if (reason == "no public cost") f.Enemy.Hand.Add(Card(0, CardLocation.Hand, 1));
            else f.Enemy.Graveyard.Add(Fixture.OpponentCard(20001443, CardLocation.Grave));
            if (reason == "disabled") typeof(ClientCard).GetProperty("Disabled").SetValue(chixiao, 1, null);
            if (reason == "backup Invocation") f.Hand(C.Invocation);
            if (reason == "spent" || reason == "search")
            {
                var target = reason == "spent" ? f.Threat(96633955, 1) : null;
                f.Link(chixiao, Chixiao * 16 + (reason == "spent" ? 1 : 0), true);
                if (reason == "spent")
                {
                    f.Enemy.Banished.Add(Fixture.OpponentCard(56495147, CardLocation.Removed));
                    f.Duel.CurrentChainInfo.Last().Targets.Add(target);
                }
                f.End(reason == "spent");
            }
            var menu = Activate(trap, 0);
            if (reason != "no summon") menu.SummonableCards.Add(aleister);
            Check(f.Select(menu) == (reason == "no summon" ? null : aleister) && !f.AI.HaveSelectedCards(),
                "Keep Impermanence without a vulnerable Aleister search against Chixiao, " + reason);
            if (reason != "spent") continue;
            f.Duel.Turn += 2;
            f.AI.OnNewTurn();
            f.AI.OnNewPhase();
            var retry = Activate(trap, 0);
            retry.SummonableCards.Add(aleister);
            Check(f.Select(retry) == trap, "Respect Chixiao's refreshed negate on a new turn");
        }
    }

    private static Fixture SwordsoulHand(int secondBook = C.Law, int firstBook = C.Law)
    {
        // The going-second hand from stock-control 03. Impermanence was the draw.
        var f = ColumnTurn(2);
        f.Bot.LifePoints = 6800;
        foreach (int id in new[] { C.Aleister, firstBook, C.CalledByTheGrave, C.SolemnJudgment, secondBook, C.InfiniteImpermanence })
            f.Hand(id);
        f.Threat(C.Baronne, 2);
        f.Threat(Chixiao, 3);
        // Mo Ye, Taia and Longyuan were all public after the two Synchro Summons.
        foreach (int id in new[] { 20001443, 56495147, 93490856 })
            f.Enemy.Graveyard.Add(Fixture.OpponentCard(id, CardLocation.Grave));
        var backrow = Card(0, CardLocation.SpellZone, 1);
        backrow.Position = (int)CardPosition.FaceDownDefence;
        f.Enemy.SpellZone[0] = backrow;
        return f;
    }

    private static MainPhase SwordsoulMenu(Fixture f, bool reverse)
    {
        var menu = new MainPhase { CanBattlePhase = true };
        foreach (var card in reverse ? f.Bot.Hand.Reverse<ClientCard>() : f.Bot.Hand)
        {
            if (card.Id == C.Aleister)
            {
                menu.SummonableCards.Add(card);
                menu.MonsterSetableCards.Add(card);
                continue;
            }
            card.ActionIndex[(int)MainPhaseAction.MainAction.SetSpell] = menu.SpellSetableCards.Count;
            menu.SpellSetableCards.Add(card);
            if (card.IsCode(C.CalledByTheGrave, C.InfiniteImpermanence, C.Raigeki, C.Invocation))
                Fixture.Offer(menu, card, card.Id == C.Invocation ? C.Invocation * 16 : 0);
        }
        return menu;
    }

    private static void BaronneNegates(Fixture f, ClientCard card)
    {
        f.Link(f.Enemy.MonsterZone[2], C.Baronne * 16 + 1, true);
        if (card.Location == CardLocation.SpellZone) f.Pay(card, CardLocation.Grave);
        f.AI.OnChainSolved(2);
        f.End(true, 1);
    }

    private static void OpenAgainstBoth(bool raigeki, bool reverse, bool negateFirst, bool lastFuel = false)
    {
        var f = SwordsoulHand(raigeki ? C.Raigeki : C.Law);
        var initial = f.Bot.Hand.Single(c => c.Id == (raigeki ? C.Raigeki : C.CalledByTheGrave));
        var moye = f.Enemy.Graveyard.Single(c => c.Id == 20001443);
        var chixiao = f.Enemy.MonsterZone[3];
        var trap = f.Bot.Hand.Single(c => c.Id == C.InfiniteImpermanence);
        var aleister = f.Bot.Hand.Single(c => c.Id == C.Aleister);
        if (lastFuel)
        {
            f.Enemy.Graveyard.Clear();
            f.Enemy.Graveyard.Add(moye);
            f.Enemy.Graveyard.Add(Fixture.OpponentCard(C.AshBlossomJoyousSpring, CardLocation.Grave));
        }
        Check(f.Select(SwordsoulMenu(f, reverse)) == initial, raigeki ?
            "Lead with Raigeki while keeping both hand responses" :
            "Pressure Baronne with Called by before committing Impermanence to Chixiao");
        PlaceSpell(f, initial, 2, false);
        if (!raigeki)
        {
            var targets = f.Enemy.Graveyard.ToArray();
            if (reverse) Array.Reverse(targets);
            Check(f.AI.OnSelectCard(targets, 1, 1, HintMsg.Remove, false).Single() == moye &&
                !f.AI.HaveSelectedCards(), "Target the opposing Mo Ye and preserve other Fusion materials");
        }
        f.Link(initial, 0, false);
        if (!raigeki) f.Duel.CurrentChainInfo.Last().Targets.Add(moye);
        if (negateFirst) BaronneNegates(f, initial);
        else
        {
            f.Enemy.Graveyard.Remove(moye);
            moye.Location = CardLocation.Removed;
            f.Enemy.Banished.Add(moye);
            f.AI.OnMove(moye, 1, (int)CardLocation.Grave, 1, (int)CardLocation.Removed);
            f.End(false);
            f.Pay(initial, CardLocation.Grave);
        }
        if (!raigeki)
            Check(!Chain(f, trap, 0) && !f.AI.HaveSelectedCards(),
                "Wait for a fresh summon offer after the Called by chain ends");
        var threat = lastFuel ? f.Enemy.MonsterZone[2] : chixiao;
        Check(f.Select(SwordsoulMenu(f, !reverse)) == trap && f.Enemy.Graveyard.Contains(moye) == negateFirst,
            "Recheck the surviving negate before summoning Aleister, " + threat.Name);
        PlaceSpell(f, trap, 2, false);
        var monsters = f.Enemy.GetFaceupMonsters().ToArray();
        if (reverse) Array.Reverse(monsters);
        Check(f.AI.OnSelectCard(monsters, 1, 1, HintMsg.Disable, false).Single() == threat &&
            !f.AI.HaveSelectedCards(), "Use Impermanence on the live negate in either target order, " + threat.Name);
        f.Link(trap, 0, false);
        f.Duel.CurrentChainInfo.Last().Targets.Add(threat);
        if (!negateFirst && (!lastFuel || reverse)) BaronneNegates(f, trap);
        else
        {
            typeof(ClientCard).GetProperty("Disabled").SetValue(threat, 1, null);
            f.End(false);
            f.Pay(trap, CardLocation.Grave);
        }
        Check(f.Select(SwordsoulMenu(f, reverse)) == aleister && f.Bot.Graveyard.Contains(initial) &&
            f.Bot.Graveyard.Contains(trap), "Commit Aleister after the hand trap window");
        f.Bot.Hand.Remove(aleister);
        f.Bot.MonsterZone[0] = aleister;
        aleister.Location = CardLocation.MonsterZone;
        aleister.Position = (int)CardPosition.FaceUpAttack;
        NormalSummon(f, aleister);
        Check(f.AI.OnSelectEffectYn(aleister, C.Aleister * 16 + 1), "Attempt the Aleister search");
        f.Link(aleister, C.Aleister * 16 + 1, false);
        if (!negateFirst && !lastFuel)
        {
            var taia = f.Enemy.Graveyard.Single(c => c.Id == 56495147);
            f.Enemy.Graveyard.Remove(taia);
            taia.Location = CardLocation.Removed;
            f.Enemy.Banished.Add(taia);
            f.Link(chixiao, Chixiao * 16 + 1, true);
            f.Duel.CurrentChainInfo.Last().Targets.Add(aleister);
            f.AI.OnChainSolved(2);
            f.End(true, 1);
            Check(!f.Bot.HasInHand(C.Invocation) && !f.AI.HaveSelectedCards(),
                "When Baronne saves its negate for Impermanence, Chixiao can still stop Aleister");
            return;
        }
        // Aleister's Lua adds the first matching Invocation directly, without a selection prompt.
        var invocation = f.Hand(C.Invocation);
        f.End(false);
        Check(f.Select(Activate(invocation, C.Invocation * 16), C.Almiraj) == f.Extra(C.Almiraj),
            "Convert the protected search into the Aleister opening");
    }

    private static void BaitBaronne()
    {
        OpenAgainstBoth(false, false, true);
        OpenAgainstBoth(false, true, true);
        OpenAgainstBoth(false, true, false);
    }

    private static void RaigekiFirst()
    {
        OpenAgainstBoth(true, false, true);
        OpenAgainstBoth(true, true, true);
    }

    private static void LastChixiaoCost()
    {
        OpenAgainstBoth(false, false, false, true);
        OpenAgainstBoth(false, true, false, true);
    }

    private static void LoneBaronne()
    {
        foreach (var mode in new[] { "spent", "backup", "live", "Iron Wall", "disabled Chixiao", "disabled" })
        {
            var f = ColumnTurn(2);
            var baronne = f.Threat(C.Baronne, 2);
            var trap = f.Hand(C.InfiniteImpermanence);
            var aleister = f.Hand(C.Aleister);
            if (mode == "spent")
            {
                var spell = f.Hand(C.Raigeki);
                PlaceSpell(f, spell, 1, false);
                f.Link(spell, 0, false);
                BaronneNegates(f, spell);
            }
            if (mode == "disabled")
            {
                typeof(ClientCard).GetProperty("Disabled").SetValue(baronne, 1, null);
                f.Threat(Chixiao, 3); // Legal trap target without a visible cost.
            }
            if (mode == "backup")
            {
                f.Hand(C.Invocation);
                f.Enemy.Graveyard.Add(Fixture.OpponentCard(C.AshBlossomJoyousSpring, CardLocation.Grave));
            }
            if (mode == "Iron Wall" || mode == "disabled Chixiao")
            {
                var chixiao = f.Threat(Chixiao, 3);
                f.Enemy.Graveyard.Add(Fixture.OpponentCard(20001443, CardLocation.Grave));
                if (mode == "Iron Wall") f.Enemy.SpellZone[0] = Fixture.OpponentCard(30459350, CardLocation.SpellZone);
                else typeof(ClientCard).GetProperty("Disabled").SetValue(chixiao, 1, null);
            }
            var action = f.Select(SwordsoulMenu(f, false));
            if (mode == "spent" || mode == "disabled" || mode == "backup")
            {
                Check((action == aleister || mode == "backup" && action != null && action.Id == C.Invocation) &&
                    !f.AI.HaveSelectedCards(), "Preserve Impermanence against Baronne, " + mode);
                if (mode != "disabled") continue;
                f.Duel.Turn += 2;
                typeof(ClientCard).GetProperty("Disabled").SetValue(baronne, 0, null);
                f.AI.OnNewTurn();
                f.AI.OnNewPhase();
                action = f.Select(SwordsoulMenu(f, true));
            }
            Check(action == trap, "Protect Aleister from the only live Baronne negate, " + mode);
            PlaceSpell(f, trap, 2, false);
            var targets = f.Enemy.GetFaceupMonsters().Where(c => !c.IsDisabled()).Reverse().ToArray();
            Check(f.AI.OnSelectCard(targets, 1, 1, HintMsg.Disable, false).Single() == baronne &&
                !f.AI.HaveSelectedCards(), "Target the live opposing Baronne, " + mode);
        }
    }

    private static void NecrovalleyCost()
    {
        foreach (bool disabled in new[] { true, false })
        {
            var f = ColumnTurn(2);
            var baronne = f.Threat(C.Baronne, 2);
            var chixiao = f.Threat(Chixiao, 3);
            f.Enemy.Graveyard.Add(Fixture.OpponentCard(C.MoYe, CardLocation.Grave));
            var valley = Fixture.OpponentCard(47355498, CardLocation.SpellZone);
            valley.Sequence = 5;
            f.Enemy.SpellZone[5] = valley;
            if (disabled) typeof(ClientCard).GetProperty("Disabled").SetValue(valley, 1, null);
            var trap = f.Hand(C.InfiniteImpermanence);
            f.Hand(C.Aleister);
            Check(f.Select(SwordsoulMenu(f, disabled)) == trap, "Protect Aleister under Necrovalley");
            PlaceSpell(f, trap, 2, false);
            var targets = disabled ? new[] { baronne, chixiao } : new[] { chixiao, baronne };
            Check(f.AI.OnSelectCard(targets, 1, 1, HintMsg.Disable, false).Single() == (disabled ? chixiao : baronne) &&
                !f.AI.HaveSelectedCards(), disabled ? "Disabled Necrovalley permits the visible Chixiao cost" :
                    "Target Baronne when Necrovalley blocks the only visible Chixiao cost");
        }
    }

    private static void BaronneWindows()
    {
        foreach (var mode in new[] { "absent", "disabled", "spent", "flipped", "returned", "destroy" })
        {
            var f = SwordsoulHand();
            var baronne = f.Enemy.MonsterZone[2];
            if (mode == "absent") f.Enemy.MonsterZone[2] = null;
            else if (mode == "disabled") typeof(ClientCard).GetProperty("Disabled").SetValue(baronne, 1, null);
            else if (mode == "destroy")
            {
                f.Duel.Player = 1;
                f.Duel.Turn = 3;
                f.AI.OnNewTurn();
                f.Link(baronne, C.Baronne * 16, true);
                f.Duel.CurrentChainInfo.Last().Targets.Add(f.Enemy.SpellZone[0]);
                f.End(true);
                f.Duel.Player = 0;
                f.Duel.Turn++;
                f.AI.OnNewTurn();
                f.AI.OnNewPhase();
            }
            else
            {
                var maxx = f.Hand(C.MaxxC);
                f.Link(maxx, C.MaxxC * 16, false);
                f.Pay(maxx, CardLocation.Grave);
                BaronneNegates(f, maxx);
                if (mode == "flipped")
                {
                    baronne.Position = (int)CardPosition.FaceDownDefence;
                    f.AI.OnPosChange(baronne, (int)CardPosition.FaceUpAttack, baronne.Position);
                    baronne.Position = (int)CardPosition.FaceUpAttack;
                    f.AI.OnPosChange(baronne, (int)CardPosition.FaceDownDefence, baronne.Position);
                }
                if (mode == "returned")
                {
                    f.Enemy.MonsterZone[2] = null;
                    baronne.Location = CardLocation.Removed;
                    f.AI.OnMove(baronne, 1, (int)CardLocation.MonsterZone, 1, (int)CardLocation.Removed);
                    baronne.Location = CardLocation.MonsterZone;
                    f.Enemy.MonsterZone[2] = baronne;
                    f.AI.OnMove(baronne, 1, (int)CardLocation.Removed, 1, (int)CardLocation.MonsterZone);
                }
                Check(f.Select(SwordsoulMenu(f, true)) == f.Bot.Hand.Single(c => c.Id == C.InfiniteImpermanence),
                    "The shared Baronne negate is spent for the rest of the turn, " + mode);
                f.Duel.Turn += 2;
                f.AI.OnNewTurn();
                f.AI.OnNewPhase();
            }
            int expected = mode == "flipped" || mode == "returned" || mode == "destroy" ?
                C.CalledByTheGrave : C.InfiniteImpermanence;
            Check(f.Select(SwordsoulMenu(f, false)) == f.Bot.Hand.Single(c => c.Id == expected),
                "Respect the lifetime of Baronne's face-up negate, " + mode);
        }
    }

    private static Fixture BaronneStandby()
    {
        // Stock-control 03 after Baronne negated Impermanence and Chixiao stopped Aleister.
        var f = SwordsoulHand();
        f.Pay(f.Bot.Hand.Single(c => c.Id == C.InfiniteImpermanence), CardLocation.Grave);
        var aleister = f.Bot.Hand.Single(c => c.Id == C.Aleister);
        f.Bot.Hand.Remove(aleister);
        aleister.Location = CardLocation.MonsterZone;
        aleister.Position = (int)CardPosition.FaceUpAttack;
        f.Bot.MonsterZone[0] = aleister;
        int slot = 0;
        foreach (var spell in f.Bot.Hand.ToArray()) PlaceSpell(f, spell, slot++, true);
        var taia = f.Enemy.Graveyard.Single(c => c.Id == 56495147);
        f.Enemy.Graveyard.Remove(taia);
        taia.Location = CardLocation.Removed;
        f.Enemy.Banished.Add(taia);
        f.Duel.Turn++;
        f.Duel.Player = 1;
        f.Duel.Phase = DuelPhase.Standby;
        f.AI.OnNewTurn();
        f.AI.OnNewPhase();
        return f;
    }

    private static void DenyBaronneRevival()
    {
        foreach (bool reverse in new[] { false, true })
        {
            var f = BaronneStandby();
            var called = f.Bot.GetSpells().Single(c => c.Id == C.CalledByTheGrave);
            var target = f.Enemy.Graveyard.Single(c => c.Id == 20001443);
            if (reverse) f.Enemy.Graveyard.Add(Fixture.OpponentCard(target.Id, CardLocation.Grave));
            f.Link(f.Enemy.MonsterZone[2], C.Baronne * 16 + 2, false);
            f.Duel.CurrentChainInfo.Last().Targets.Add(target);
            f.Duel.LastChainTargets.Add(target);
            Check(Chain(f, called, 0), "Answer Baronne's Standby revival before Mo Ye can make a token");
            called.Position = (int)CardPosition.FaceUpAttack;
            f.AI.OnPosChange(called, (int)CardPosition.FaceDownDefence, called.Position);
            var grave = f.Enemy.Graveyard.ToArray();
            if (reverse) Array.Reverse(grave);
            Check(f.AI.OnSelectCard(grave, 1, 1, HintMsg.Remove, false).Single() == target &&
                !f.AI.HaveSelectedCards(), "Banish the exact Mo Ye targeted by Baronne even with another copy offered");
            f.Link(called, 0, true);
            f.Duel.CurrentChainInfo.Last().Targets.Add(target);
            f.Enemy.Graveyard.Remove(target);
            target.Location = CardLocation.Removed;
            f.Enemy.Banished.Add(target);
            f.AI.OnMove(target, 1, (int)CardLocation.Grave, 1, (int)CardLocation.Removed);
            f.AI.OnChainSolved(2);
            f.End(false, 1);
            f.Pay(called, CardLocation.Grave);
            Check(f.Bot.GetSpells().Any(c => c.Id == C.SolemnJudgment && c.IsFacedown()) && f.Bot.LifePoints == 6800,
                "Keep the set Judgment while denying the revival");
        }
    }

    private static void RevivalControls()
    {
        foreach (var mode in new[] { "disabled", "target removed", "different link" })
        {
            var f = BaronneStandby();
            var called = f.Bot.GetSpells().Single(c => c.Id == C.CalledByTheGrave);
            var baronne = f.Enemy.MonsterZone[2];
            var target = f.Enemy.Graveyard.Single(c => c.Id == 20001443);
            if (mode == "disabled") typeof(ClientCard).GetProperty("Disabled").SetValue(baronne, 1, null);
            f.Link(baronne, C.Baronne * 16 + 2, false);
            f.Duel.CurrentChainInfo.Last().Targets.Add(target);
            if (mode != "disabled")
            {
                var cost = mode == "target removed" ? target : f.Enemy.Graveyard.Single(c => c.Id == 93490856);
                f.Enemy.Graveyard.Remove(cost);
                cost.Location = CardLocation.Removed;
                f.Enemy.Banished.Add(cost);
                f.AI.OnMove(cost, 1, (int)CardLocation.Grave, 1, (int)CardLocation.Removed);
                f.Link(f.Enemy.MonsterZone[3], Chixiao * 16 + 1, false);
                f.Duel.CurrentChainInfo.Last().Targets.Add(f.Bot.MonsterZone[0]);
            }
            Check(!Chain(f, called, 0) && !f.AI.HaveSelectedCards(),
                "Do not substitute a different graveyard target, " + mode);
            f.End(false);
            f.Duel.Turn++;
            f.Duel.Player = 0;
            f.Duel.Phase = DuelPhase.Main1;
            f.AI.OnNewTurn();
            f.AI.OnNewPhase();
            f.Link(f.Add(C.Meltdown, CardLocation.SpellZone, 5), 0, false);
            var ash = Fixture.OpponentCard(C.AshBlossomJoyousSpring, CardLocation.Grave);
            f.Enemy.Graveyard.Add(ash);
            f.Link(ash, C.AshBlossomJoyousSpring * 16, false);
            Check(Chain(f, called, 0) && f.AI.OnSelectCard(f.Enemy.Graveyard.ToArray(), 1, 1,
                HintMsg.Remove, false).Single() == ash, "Preserve the normal Called by response on a new turn");
        }
    }

    private static void RevivalResponses()
    {
        foreach (var mode in new[] { "in hand", "blocked", "Belle first", "Called by first" })
        {
            var f = ColumnTurn(2);
            var belle = f.Hand(C.GhostBelleHauntedMansion);
            var called = f.Hand(C.CalledByTheGrave);
            if (mode != "in hand") PlaceSpell(f, called, 3, true);
            var baronne = f.Threat(C.Baronne, 2);
            var target = Fixture.OpponentCard(C.MoYe, CardLocation.Grave);
            f.Enemy.Graveyard.Add(Fixture.OpponentCard(93490856, CardLocation.Grave));
            f.Enemy.Graveyard.Add(target);
            f.Duel.Turn++;
            f.Duel.Player = 1;
            f.Duel.Phase = DuelPhase.Draw;
            f.AI.OnNewTurn();
            f.AI.OnNewPhase();
            if (mode == "blocked") ResolveImperm(f, 1, 1, true, "resolved");
            f.Duel.Phase = DuelPhase.Standby;
            f.AI.OnNewPhase();
            f.Link(baronne, C.Baronne * 16 + 2, false);
            f.Duel.CurrentChainInfo.Last().Targets.Add(target);
            f.Duel.LastChainTargets.Add(target);
            var offers = mode == "in hand" ? new[] { belle } : mode == "Belle first" ?
                new[] { belle, called } : new[] { called, belle };
            int choice = f.AI.OnSelectChain(offers, offers.Select(c => c == called ? 0 : c.Id * 16).ToArray(),
                new bool[offers.Length]);
            bool fallback = mode == "in hand" || mode == "blocked";
            Check(choice >= 0 && offers[choice] == (fallback ? belle : called),
                "Prefer a usable set Called by over Ghost Belle for Baronne's revival, " + mode);
            if (!fallback)
            {
                called.Position = (int)CardPosition.FaceUpAttack;
                f.AI.OnPosChange(called, (int)CardPosition.FaceDownDefence, called.Position);
                Check(f.AI.OnSelectCard(f.Enemy.Graveyard.ToArray(), 1, 1, HintMsg.Remove, false).Single() == target,
                    "Banish Baronne's exact target while saving Ghost Belle");
            }
            Check(!f.AI.HaveSelectedCards(), "Leave no queued revival target, " + mode);
        }
    }

    private static void SwordsoulToken()
    {
        // Stock-control 03 turn 5. The first Mo Ye returned to the GY as Synchro Material.
        foreach (var mode in new[] { "disabled", "paid copy", "Mo Ye", "Taia" })
        {
            var f = ColumnTurn(4);
            f.Bot.LifePoints = 1600;
            f.Add(C.AshBlossomJoyousSpring, CardLocation.MonsterZone, 2).Position = (int)CardPosition.FaceDownDefence;
            for (int i = 1; i <= 2; i++) PlaceSpell(f, f.Hand(C.Law), i, true);
            var called = f.Hand(C.CalledByTheGrave);
            PlaceSpell(f, called, 3, true);
            f.Duel.Turn++;
            f.Duel.Player = 1;
            f.AI.OnNewTurn();
            f.AI.OnNewPhase();
            f.Threat(Chixiao, 3);
            var id = mode == "Taia" || mode == "paid copy" ? C.Taia : C.MoYe;
            var source = f.Threat(id, 2);
            var copy = Fixture.OpponentCard(id, CardLocation.Grave);
            var longyuan = Fixture.OpponentCard(93490856, CardLocation.Grave);
            f.Enemy.Graveyard.Add(longyuan);
            f.Enemy.Graveyard.Add(copy);
            f.Enemy.Graveyard.Add(Fixture.OpponentCard(Chixiao, CardLocation.Grave));
            if (id == C.Taia)
            {
                var cost = mode == "paid copy" ? copy : longyuan;
                f.Enemy.Graveyard.Remove(cost);
                cost.Location = CardLocation.Removed;
                f.Enemy.Banished.Add(cost);
                f.AI.OnMove(cost, 1, (int)CardLocation.Grave, 1, (int)CardLocation.Removed);
            }
            else f.Enemy.Hand.Add(Card(0, CardLocation.Hand, 1)); // Mo Ye revealed a card and shuffled the hand.
            if (mode == "disabled") typeof(ClientCard).GetProperty("Disabled").SetValue(source, 1, null);
            f.Link(source, id * 16, false);
            if (mode == "disabled" || mode == "paid copy")
            {
                Check(!Chain(f, called, 0) && !f.AI.HaveSelectedCards(), "Hold Called by against token effect, " + mode);
                continue;
            }
            Check(Chain(f, called, 0), "Answer the live token effect with Called by, " + mode);
            called.Position = (int)CardPosition.FaceUpAttack;
            f.AI.OnPosChange(called, (int)CardPosition.FaceDownDefence, called.Position);
            var targets = f.Enemy.Graveyard.ToArray();
            if (id == C.Taia) Array.Reverse(targets);
            Check(f.AI.OnSelectCard(targets, 1, 1, HintMsg.Remove, false).Single() == copy &&
                !f.AI.HaveSelectedCards(), "Banish the matching public graveyard copy, " + mode);
        }
    }

    private static void PressureControls()
    {
        var noTrap = SwordsoulHand();
        noTrap.Pay(noTrap.Bot.Hand.Single(c => c.Id == C.InfiniteImpermanence), CardLocation.Grave);
        Check(noTrap.Select(SwordsoulMenu(noTrap, false)) == noTrap.Bot.Hand.Single(c => c.Id == C.Aleister) &&
            !noTrap.AI.HaveSelectedCards(), "Keep Called by when there is no hand Impermanence to follow it");
        foreach (bool reverse in new[] { false, true })
        {
            var f = SwordsoulHand();
            var taia = f.Enemy.Graveyard.Single(c => c.Id == 56495147);
            foreach (var card in f.Enemy.Graveyard.Where(c => c != taia).ToArray())
            {
                f.Enemy.Graveyard.Remove(card);
                card.Location = CardLocation.Removed;
                f.Enemy.Banished.Add(card);
            }
            f.Enemy.Graveyard.Add(Fixture.OpponentCard(C.AshBlossomJoyousSpring, CardLocation.Grave));
            var called = f.Bot.Hand.Single(c => c.Id == C.CalledByTheGrave);
            Check(f.Select(SwordsoulMenu(f, reverse)) == called, "Pressure Baronne with Taia as the only Swordsoul target");
            PlaceSpell(f, called, 2, false);
            var targets = f.Enemy.Graveyard.ToArray();
            if (reverse) Array.Reverse(targets);
            Check(f.AI.OnSelectCard(targets, 1, 1, HintMsg.Remove, false).Single() == taia &&
                !f.AI.HaveSelectedCards(), "Select the live Taia in either order after Mo Ye leaves");
        }
    }

    private static void SacredBeastOpening()
    {
        // M_513157087 duel 2, turn 2 after Meltdown resolved. Reproduce prompts 36–48.
        foreach (bool reverse in new[] { false, true })
        {
            var f = ColumnTurn(2);
            var invocation = f.Hand(C.Invocation);
            var first = f.Hand(C.Aleister);
            var judgment = f.Hand(C.SolemnJudgment);
            var called = f.Hand(C.CalledByTheGrave);
            var second = f.Hand(C.Aleister);
            var maxx = f.Add(C.MaxxC, CardLocation.Grave);
            f.Add(C.InfiniteImpermanence, CardLocation.Grave);
            f.Add(C.Meltdown, CardLocation.SpellZone, 5);
            f.Threat(7894706, 2); // The Chaotic Phantasmal Sacred Beasts
            f.Threat(41999284, 6); // Linkuriboh
            foreach (int slot in new[] { 1, 2, 4 })
            {
                var spell = Fixture.OpponentCard(1259915, CardLocation.SpellZone);
                spell.Sequence = slot;
                f.Enemy.SpellZone[slot] = spell;
            }
            foreach (int id in new[] { 65861210, 65861210, 38776201, 42141493, 65861210, 59138498, 50251045, 23856331, 96345184 })
                f.Enemy.Graveyard.Add(Fixture.OpponentCard(id, CardLocation.Grave));
            f.Enemy.Banished.Add(Fixture.OpponentCard(50147815, CardLocation.Removed));
            var menu = new MainPhase { CanBattlePhase = true };
            foreach (var normal in reverse ? new[] { second, first } : new[] { first, second })
            {
                normal.ActionIndex[(int)MainPhaseAction.MainAction.Summon] = menu.SummonableCards.Count;
                menu.SummonableCards.Add(normal);
                menu.MonsterSetableCards.Add(normal);
            }
            foreach (var spell in new[] { invocation, judgment, called }) menu.SpellSetableCards.Add(spell);
            if (reverse) Fixture.Offer(menu, called, 0);
            Fixture.Offer(menu, invocation, C.Invocation * 16);
            if (!reverse) Fixture.Offer(menu, called, 0);
            Check(f.Select(menu) == invocation, "Use the drawn Invocation against SacredBeast before either normal summon");
            PlaceSpell(f, invocation, 2, false);
            f.Link(invocation, C.Invocation * 16, false);
            Check(!Chain(f, called, 0), "Leave the opposing graveyard available to Invocation");
            f.Duel.SolvingChainIndex = 1;
            var fusions = new[] { C.Sorath, C.Mechaba, C.Baybarron, C.Raidjin, C.Oceanus }.Select(f.Extra).ToArray();
            if (reverse) Array.Reverse(fusions);
            var sorath = f.Extra(C.Sorath);
            Check(f.AI.OnSelectCard(fusions, 1, 1, HintMsg.SpSummon, false).Single() == sorath,
                "Choose Sorath from the five offered Fusions with two Aleisters in hand");
            var uria = f.Enemy.Graveyard[7];
            var fuwalos = f.Enemy.Graveyard[3];
            var options = new[] { first, second, uria, fuwalos };
            if (reverse) Array.Reverse(options);
            var used = f.AI.OnSelectCard(options, 1, 1, HintMsg.FusionMaterial, false).Single();
            Check(used == first || used == second, "Send one actual Aleister from hand for Sorath");
            var spare = used == first ? second : first;
            var partners = reverse ? new[] { fuwalos, uria } : new[] { uria, fuwalos };
            var partner = f.AI.OnSelectCard(partners, 1, 1, HintMsg.FusionMaterial, false).Single();
            Check(partners.Contains(partner), "Use an offered opposing FIRE or WIND from the public graveyard");
            f.Pay(used, CardLocation.Grave);
            f.Enemy.Graveyard.Remove(partner);
            partner.Location = CardLocation.Removed;
            f.Enemy.Banished.Add(partner);
            f.AI.OnMove(partner, 1, (int)CardLocation.Grave, 1, (int)CardLocation.Removed);
            f.Add(C.Sorath, CardLocation.MonsterZone, 2);
            f.End(false);
            f.Pay(invocation, CardLocation.Grave);
            var effects = reverse ? new[] { sorath, spare, called } : new[] { called, spare, sorath };
            int choice = f.AI.OnSelectChain(effects, effects.Select(c => c == called ? 0 : c.Id * 16).ToArray(), new bool[3]);
            Check(choice >= 0 && effects[choice] == sorath, "Revive the spent Aleister before spending the spare");
            f.Link(sorath, C.Sorath * 16, false);
            var targets = new[] { used, maxx }.Concat(f.Enemy.Graveyard.Where(c => c.IsMonster() && c.Level <= 6)).ToArray();
            if (reverse) Array.Reverse(targets);
            Check(f.AI.OnSelectCard(targets, 1, 1, HintMsg.SpSummon, false).Single() == used,
                "Sorath targets the exact Aleister just sent to the graveyard");
            f.Duel.CurrentChainInfo.Last().Targets.Add(used);
            var responses = new[] { called, spare };
            var descs = new[] { 0, C.Aleister * 16 };
            Check(f.AI.OnSelectChain(responses, descs, new bool[2]) == -1, "Do not chain the spare Aleister to Sorath");
            f.Bot.Graveyard.Remove(used);
            used.Location = CardLocation.MonsterZone;
            used.Position = (int)CardPosition.FaceUpDefence;
            used.Sequence = 1;
            typeof(ClientCard).GetProperty("Disabled").SetValue(used, 1, null);
            f.Bot.MonsterZone[1] = used;
            f.AI.OnMove(used, 0, (int)CardLocation.Grave, 0, (int)CardLocation.MonsterZone);
            f.End(false);
            Check(f.AI.OnSelectChain(responses, descs, new bool[2]) == -1 && f.Bot.Hand.Contains(spare),
                "Preserve the second Aleister after Sorath revives the first in Defense Position");
        }
    }

    private static void DiabellzeDestroysSet()
    {
        foreach (string mode in new[] { "destroyed", "negated", "self", "no spare" })
        {
            bool negated = mode == "negated";
            var f = ColumnTurn(2);
            var diabellze = f.Threat(Diabellze);
            var other = diabellze;
            if (mode != "self")
            {
                other = Fixture.OpponentCard(C.Meltdown, CardLocation.SpellZone);
                other.Sequence = 5;
                f.Enemy.SpellZone[5] = other;
            }
            f.Add(C.Aleister, CardLocation.Grave);
            f.Add(C.EffectVeiler, CardLocation.Grave);
            var first = f.Hand(C.Invocation);
            var spare = mode == "no spare" ? null : f.Hand(C.Invocation);
            var menu = f.Duel.MainPhase = new MainPhase { CanEndPhase = true };
            menu.SpellSetableCards.Add(first);
            if (spare != null)
            {
                menu.SpellSetableCards.Add(spare);
                spare.ActionIndex[(int)MainPhaseAction.MainAction.SetSpell] = 1;
            }
            var action = f.AI.OnSelectIdleCmd(menu);
            Check(action.Action == MainPhaseAction.MainAction.SetSpell && action.Index == 0,
                "Set one Invocation before Diabellze's optional destruction");
            PlaceSpell(f, first, 2, true);
            f.Link(diabellze, 0, true);
            f.Duel.CurrentChainInfo.Last().Targets.Add(other);
            f.Duel.CurrentChainInfo.Last().Targets.Add(first);
            if (!negated)
            {
                f.Pay(first, CardLocation.Grave);
                if (other == diabellze) f.Enemy.MonsterZone[other.Sequence] = null;
                else f.Enemy.SpellZone[other.Sequence] = null;
                other.LastLocation = other.Location;
                other.Location = CardLocation.Grave;
                f.Enemy.Graveyard.Add(other);
                f.AI.OnMove(other, 1, (int)other.LastLocation, 1, (int)CardLocation.Grave);
            }
            f.End(negated);
            var next = f.Duel.MainPhase = negated ? Activate(first, C.Invocation * 16) : new MainPhase();
            next.CanEndPhase = true;
            if (spare == null)
            {
                Check(f.AI.OnSelectIdleCmd(next).Action == MainPhaseAction.MainAction.ToEndPhase &&
                    f.Bot.Graveyard.Contains(first) && f.Bot.Banished.Count == 0 && !f.AI.HaveSelectedCards(),
                    "Stop cleanly after losing the only Invocation without a banished Aleister to recover");
                continue;
            }
            if (other == diabellze) Fixture.Offer(next, spare, C.Invocation * 16);
            spare.ActionIndex[(int)MainPhaseAction.MainAction.SetSpell] = 0;
            next.SpellSetableCards.Add(spare);
            var follow = f.AI.OnSelectIdleCmd(next);
            if (other == diabellze)
            {
                Check(follow.Action == MainPhaseAction.MainAction.Activate && next.ActivableCards[follow.Index] == spare &&
                    spare.Location == CardLocation.Hand && f.Bot.Graveyard.Contains(first),
                    "Activate the remaining Invocation from hand after Diabellze destroys itself and the set copy");
                continue;
            }
            if (negated)
            {
                Check(follow.Action == MainPhaseAction.MainAction.Activate && next.ActivableCards[follow.Index] == first &&
                    f.Bot.Hand.Contains(spare), "When destruction is negated, activate the surviving set copy");
                continue;
            }
            Check(follow.Action == MainPhaseAction.MainAction.SetSpell && next.SpellSetableCards[follow.Index] == spare &&
                f.Bot.Graveyard.Contains(first), "Replace the destroyed set Invocation with the remaining hand copy");
            PlaceSpell(f, spare, 2, true);
            Check(f.Select(Activate(spare, C.Invocation * 16)) == spare && !f.AI.HaveSelectedCards(),
                "Only the fresh set copy can activate after Diabellze destroys the first one");
        }
    }

    private static Fixture AfterPressure(bool oceanus, bool reverse, string mode)
    {
        var f = SwordsoulHand(reverse ? C.Raigeki : C.Law, oceanus ? C.Law : C.EffectVeiler);
        var chixiao = f.Enemy.MonsterZone[3];
        if (mode != "live Baronne")
        {
            var spell = f.Bot.Hand.Single(c => c.Id == (reverse ? C.Raigeki : C.CalledByTheGrave));
            PlaceSpell(f, spell, 2, false);
            f.Link(spell, 0, false);
            if (!reverse) f.Duel.CurrentChainInfo.Last().Targets.Add(f.Enemy.Graveyard.Single(c => c.Id == 20001443));
            BaronneNegates(f, spell);
        }
        if (mode != "live Chixiao")
        {
            var trap = f.Bot.Hand.Single(c => c.Id == C.InfiniteImpermanence);
            PlaceSpell(f, trap, 2, false);
            f.Link(trap, 0, true);
            f.Duel.CurrentChainInfo.Last().Targets.Add(chixiao);
            typeof(ClientCard).GetProperty("Disabled").SetValue(chixiao, 1, null);
            f.End(false);
            f.Pay(trap, CardLocation.Grave);
        }
        if (mode == "alone")
        {
            f.Enemy.MonsterZone[3] = null;
            chixiao.Location = CardLocation.Removed;
            f.Enemy.Banished.Add(chixiao);
            f.AI.OnMove(chixiao, 1, (int)CardLocation.MonsterZone, 1, (int)CardLocation.Removed);
        }
        return f;
    }

    private static ClientCard[] DestructionTargets(Fixture f)
    {
        return f.Bot.GetMonsters().Concat(f.Enemy.GetMonsters()).Concat(f.Enemy.GetSpells()).ToArray();
    }

    private static void OmegaRoute(int enemyId, bool oceanus, bool reverse, bool negated, string mode = "pair")
    {
        bool pressure = enemyId == C.Baronne;
        var f = pressure ? AfterPressure(oceanus, reverse, mode) : ColumnTurn(2);
        var enemy = pressure ? f.Enemy.MonsterZone[2] : f.Threat(enemyId);
        var aleister = pressure ? f.Bot.Hand.Single(c => c.Id == C.Aleister) : f.Add(C.Aleister, CardLocation.MonsterZone, 2);
        if (!pressure) NormalSummon(f, aleister);
        if (enemyId == Chixiao)
        {
            f.Link(aleister, C.Aleister * 16 + 1, false);
            f.Enemy.Banished.Add(Fixture.OpponentCard(20001443, CardLocation.Removed));
            f.Link(enemy, Chixiao * 16 + 1, true);
            f.Duel.CurrentChainInfo.Last().Targets.Add(aleister);
            f.AI.OnChainSolved(2);
            f.End(true, 1);
        }
        // Resume at step 11 after Invocation recycled and Aleister was sent back to the GY.
        f.Pay(aleister, CardLocation.Grave);
        f.Add(C.Almiraj, CardLocation.Removed);
        var sorath = f.Add(C.Sorath, CardLocation.Grave);
        var gardna = f.Add(C.Gardna, CardLocation.Grave);
        var chorozo = f.Add(C.Chorozo, CardLocation.Grave);
        var baronne = f.Add(C.Baronne, CardLocation.MonsterZone, 1);
        if (!pressure)
        {
            f.Hand(C.EffectVeiler);
            f.Hand(C.InfiniteImpermanence);
            f.Hand(C.AshBlossomJoyousSpring);
            f.Hand(negated ? C.Sword : oceanus ? C.Law : C.CalledByTheGrave);
        }
        if (mode == "Maxx C")
        {
            var tax = Fixture.OpponentCard(C.MaxxC, CardLocation.Hand);
            f.Link(tax, C.MaxxC * 16, true);
            tax.Location = CardLocation.Grave;
            f.Enemy.Graveyard.Add(tax);
            f.End(false);
        }
        if (mode == "no Sorath") f.Pay(sorath, CardLocation.Removed);
        var menu = new MainPhase { CanBattlePhase = true };
        if (reverse && mode != "no Sorath") Fixture.Offer(menu, sorath, C.Sorath * 16 + 1);
        Fixture.Offer(menu, baronne, C.Baronne * 16);
        if (!reverse && mode != "no Sorath") Fixture.Offer(menu, sorath, C.Sorath * 16 + 1);
        if (pressure && f.Bot.HasInHand(C.CalledByTheGrave))
            Fixture.Offer(menu, f.Bot.Hand.Single(c => c.Id == C.CalledByTheGrave), 0);
        if (mode != "pair" && mode != "alone")
        {
            Check(f.Select(menu) == baronne && f.Enemy.GetMonsters().Contains(
                f.AI.OnSelectCard(DestructionTargets(f), 1, 1, HintMsg.Destroy, false).Single()),
                "Use Baronne on an opposing monster immediately, " + mode);
            return;
        }
        Check(f.Select(menu) == sorath, "Save Baronne for Omega against " + enemy.Name);
        f.Link(sorath, C.Sorath * 16 + 1, true);
        var omega = f.Extra(C.Omega);
        var offers = new[] { f.Extra(C.Augoeides), f.Extra(C.Mechaba), omega, f.Extra(C.Baybarron), f.Extra(C.Aeon) };
        if (reverse) Array.Reverse(offers);
        Check(f.AI.OnSelectCard(offers, 1, 1, HintMsg.SpSummon, false).Single() == omega &&
            f.AI.OnSelectCard(new[] { aleister }, 1, 1, HintMsg.FusionMaterial, false).Single() == aleister,
            "Choose Omega over Augoeides and pair the mandatory Sorath with Aleister");
        f.Pay(sorath, CardLocation.Removed);
        f.Pay(aleister, CardLocation.Removed);
        f.Add(C.Omega, CardLocation.MonsterZone, 2);
        f.End(false);
        Check(f.AI.OnSelectEffectYn(omega, C.Omega * 16), "Accept Omega's two-target banish");
        var graves = reverse ? new[] { gardna, chorozo } : new[] { chorozo, gardna };
        var field = f.Bot.GetMonsters().Concat(f.Enemy.GetMonsters()).ToArray();
        if (reverse) Array.Reverse(field);
        var own = f.AI.OnSelectCard(graves, 1, 1, HintMsg.Remove, false).Single();
        Check(own == (oceanus ? chorozo : gardna) &&
            f.AI.OnSelectCard(field, 1, 1, HintMsg.Remove, false).Single() == enemy && !f.AI.HaveSelectedCards(),
            oceanus ? "Target Chorozo then the threat, saving Gardna for Mechaba" :
                "Target Gardna then the threat, saving Chorozo for Aeon");
        f.Link(omega, C.Omega * 16, true);
        f.Duel.CurrentChainInfo.Last().Targets.Add(own);
        f.Duel.CurrentChainInfo.Last().Targets.Add(enemy);
        if (!negated)
        {
            f.Pay(own, CardLocation.Removed);
            f.Enemy.MonsterZone[enemy.Sequence] = null;
            enemy.Location = CardLocation.Removed;
            f.Enemy.Banished.Add(enemy);
            f.AI.OnMove(enemy, 1, (int)CardLocation.MonsterZone, 1, (int)CardLocation.Removed);
        }
        f.End(negated);
        var after = Activate(baronne, C.Baronne * 16);
        if (pressure)
            foreach (var spell in f.Bot.Hand.Where(c => c.IsCode(C.Law, C.CalledByTheGrave)))
                Fixture.Offer(after, spell, 0);
        Check(f.Select(after) == baronne, "Use the reserved Baronne destruction");
        if (negated && enemyId == Diabellze)
        {
            Check(f.Bot.Graveyard.Contains(own) &&
                f.AI.OnSelectCard(field, 1, 1, HintMsg.Destroy, false).Single() == enemy,
                "Negated Omega pays no material and Baronne must clear Diabellze for the held Sword");
            return;
        }
        var destroy = DestructionTargets(f);
        if (reverse) Array.Reverse(destroy);
        Check(f.AI.OnSelectCard(destroy, 1, 1, HintMsg.Destroy, false).Single() == omega &&
            (!negated || f.Bot.Graveyard.Contains(own) && f.Enemy.GetMonsters().Contains(enemy)),
            "Destroy our Fusion Summoned Omega even if its banish was interrupted");
        f.Link(baronne, C.Baronne * 16, true);
        f.Duel.CurrentChainInfo.Last().Targets.Add(omega);
        f.Pay(omega, CardLocation.Grave);
        f.End(false);
        Check(f.AI.OnSelectEffectYn(omega, C.Omega * 16 + 1), "Use Omega's destruction trigger");
        f.Link(omega, C.Omega * 16 + 1, true);
        var deck = new[] { C.Aleister, C.Reminiscent }.SelectMany(id => Enumerable.Range(0,
            f.Bot.GetCardCountInDeck(id)).Select(i => Card(id, CardLocation.Deck, 0))).ToArray();
        if (reverse) Array.Reverse(deck);
        var summon = f.AI.OnSelectCard(deck, 1, 1, HintMsg.SpSummon, false).Single();
        Check(deck.Contains(summon) && summon.Id == C.Reminiscent && !f.AI.OnSelectYesNo(C.Omega * 16 + 2),
            "Take the offered Reminiscent and keep Omega in the graveyard");
        f.End(false);
    }

    private static void SpentChixiao()
    {
        foreach (bool reverse in new[] { false, true })
        {
            OmegaRoute(Chixiao, false, reverse, false);
            OmegaRoute(Chixiao, true, reverse, false);
        }
    }

    private static void SpentPair()
    {
        OmegaRoute(C.Baronne, true, false, false);
        OmegaRoute(C.Baronne, true, true, false);
        OmegaRoute(C.Baronne, false, true, true);
    }

    private static void SpentBaronne()
    {
        OmegaRoute(C.Baronne, true, false, false, "alone");
        OmegaRoute(C.Baronne, false, true, false, "alone");
    }

    private static void PressureLimits()
    {
        foreach (var mode in new[] { "live Chixiao", "live Baronne", "Maxx C", "no Sorath" })
            OmegaRoute(C.Baronne, true, false, false, mode);
    }

    private static void ClearDiabellze()
    {
        OmegaRoute(Diabellze, false, false, false);
        OmegaRoute(Diabellze, true, true, false);
        OmegaRoute(Diabellze, false, true, true);
    }

    private static void BaronneControl()
    {
        foreach (bool taxed in new[] { false, true })
        {
            var f = ColumnTurn(2);
            var enemy = f.Threat(Diabellze);
            var baronne = f.Add(C.Baronne, CardLocation.MonsterZone);
            var menu = Activate(baronne, C.Baronne * 16);
            if (taxed)
            {
                var tax = Fixture.OpponentCard(C.MaxxC, CardLocation.Hand);
                f.Link(tax, C.MaxxC * 16, true);
                tax.Location = CardLocation.Grave;
                f.Enemy.Graveyard.Add(tax);
                f.End(false);
                f.Add(C.Aleister, CardLocation.Grave);
                f.Add(C.Gardna, CardLocation.Grave);
                f.Add(C.Chorozo, CardLocation.Grave);
                Fixture.Offer(menu, f.Add(C.Sorath, CardLocation.Grave), C.Sorath * 16 + 1);
            }
            Check(f.Select(menu) == baronne &&
                f.AI.OnSelectCard(new[] { baronne, enemy }, 1, 1, HintMsg.Destroy, false).Single() == enemy,
                taxed ? "Use Baronne directly under Maxx C" : "Use Baronne when Sorath is not offered");
        }
    }

    private static void NoColumn()
    {
        foreach (var mode in new[] { "hand", "negated", "source left", "target left" })
        {
            var f = ColumnTurn();
            ResolveImperm(f, 0, 2, false, mode);
            Check(f.AI.OnSelectPlace(C.Invocation, 1, 0x1f00u) == 0x400u,
                "No column inferred after Impermanence when " + mode);
        }
    }

    private static void EmergencyChoices()
    {
        foreach (var mode in new[] { "lethal", "one short", "defense", "covered", "starter", "not offered" })
        {
            var f = ColumnTurn();
            f.Bot.LifePoints = mode == "one short" ? 3001 : 3000;
            var attacker = f.Threat();
            if (mode == "defense") attacker.Position = (int)CardPosition.FaceUpDefence;
            if (mode == "covered") f.Add(C.Mechaba, CardLocation.MonsterZone);
            var menu = f.Duel.MainPhase = new MainPhase { CanEndPhase = true, CanBattlePhase = true };
            var spare = f.Hand(C.GhostBelleHauntedMansion);
            if (mode != "not offered") menu.MonsterSetableCards.Add(spare);
            if (mode == "starter")
            {
                var aleister = f.Hand(C.Aleister);
                menu.SummonableCards.Add(aleister);
                aleister.ActionIndex[(int)MainPhaseAction.MainAction.SetMonster] = 1;
                menu.MonsterSetableCards.Add(aleister);
            }
            var choice = f.AI.OnSelectIdleCmd(menu);
            Check((choice.Action == MainPhaseAction.MainAction.SetMonster) == (mode == "lethal")
                && (mode != "starter" || choice.Action == MainPhaseAction.MainAction.Summon),
                "Check an offered blocker after productive summons, " + mode);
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
            EmergencyChoices, InvocationAfterInfinity, HintedColumns, PlacementScope, RequiredSet, NoColumn,
            BlockedSet, NoSafeReplacement, BlockedActivation, InterruptedColumn, ReplacementInvocation,
            DiabellzeSorath, DiabellzeMechaba, ProtectAleister, SaveImpermanence,
            BaitBaronne, RaigekiFirst, BaronneWindows, LastChixiaoCost, LoneBaronne, NecrovalleyCost,
            DenyBaronneRevival, RevivalControls, SwordsoulToken, RevivalResponses,
            PressureControls, SacredBeastOpening, DiabellzeDestroysSet,
            SpentChixiao, ClearDiabellze, BaronneControl, SpentPair, SpentBaronne, PressureLimits,
            SearchLock, MeltdownChoice, DuplicateStarter, MeltdownDroll, NormalPriority, PaidReminiscent,
            OceanusZones, AeonSelection, RaidjinTargets, LittleKnight, LittleKnightReplay,
            MechabaSend, MechabaNoCost, AleisterBattle, LawDodge, SpareInvocation,
            AlmirajFirst, HeldLaw, SearchLaw, RecoverBeforeReminiscent, VirakamAfterSorath,
            DarkHoleDefense, ClearBirth, ChorozoBeforeReminiscent, OgreAfterPayment,
            FuwalosLine, MaxxLine, LethalBoost, GardnaBeforeInvocation,
            AttackWithGardna, AttackWithoutGardna, DefendWithGardna, SorathSetup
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
