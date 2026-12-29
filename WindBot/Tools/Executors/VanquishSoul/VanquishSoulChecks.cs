using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using WindBot;
using WindBot.Game;
using WindBot.Game.AI;
using WindBot.Game.AI.Decks;
using YGOSharp.Network;
using YGOSharp.OCGWrapper;
using YGOSharp.OCGWrapper.Enums;
using Action = WindBot.Game.MainPhaseAction.MainAction;
using Id = WindBot.Game.AI.Decks.VanquishSoulExecutor.CardId;

internal static class VanquishSoulChecks
{
    private const int Chixiao = 69248256; // Swordsoul Grandmaster - Chixiao
    private const int Baronne = 84815190; // Baronne de Fleur
    private const int RoyalDecree = 51452091; // Royal Decree
    private const int Emptiness = 5851097; // Vanity's Emptiness
    private const int Dyna = 42009836; // Fossil Dyna Pachycephalo
    private const int Wombat = 9637706; // Des Wombat
    private const int DracoEquiste = 14017402; // Dragon Knight Draco-Equiste
    private const int Lantron = 76865611; // Morphtronic Lantron
    private const int GhostBelle = 73642296;
    private const int MonsterReborn = 83764718;
    private const int Plaguespreader = 33420078; // Plaguespreader Zombie
    private const int JetSynchron = 9742784;
    private const int Steam = 9047460; // Blackwing - Steam the Cloak
    private const int TreebornFrog = 12538374;
    private const int WhiteStone = 71039903; // The White Stone of Ancients
    private const int Droll = 94145021;
    private static int passed;
    private static Deck deck;

    private static void Check(bool success, string detail)
    {
        if (!success) throw new InvalidOperationException(detail);
        passed++;
    }

    private sealed class Fixture
    {
        internal readonly Duel Duel = new Duel { Turn = 3, Player = 0, Phase = DuelPhase.Main1 };
        internal readonly GameAI AI;

        internal Fixture(params int[] hand)
        {
            var remaining = deck.Cards.ToList();
            Duel.IsNewRule = Duel.IsNewRule2020 = true;
            Duel.Fields[0].Init(remaining.Count - hand.Length, 0, 0);
            foreach (int id in hand)
            {
                NamedCard card = remaining.First(c => c.Id == id);
                remaining.Remove(card);
                Put(id, CardLocation.Hand);
            }
            Duel.Fields[0].SetInitialDeck(remaining);
            foreach (NamedCard card in deck.ExtraCards)
                Put(card.Id, CardLocation.Extra, Duel.Fields[0].ExtraDeck.Count);
            Duel.Fields[1].Init(40, 0, 1);
            Duel.Fields[0].LifePoints = Duel.Fields[1].LifePoints = 8000;
            AI = new GameAI(new GameClient(new WindBotInfo { Chat = false, Deck = "VanquishSoul" }), Duel);
            AI.Executor = new VanquishSoulExecutor(AI, Duel);
            AI.OnNewTurn();
            AI.OnNewPhase();
        }

        internal ClientCard Put(int id, CardLocation location, int sequence = 0, int player = 0)
        {
            var card = new ClientCard(id, location, sequence, (int)CardPosition.FaceUpAttack);
            foreach (string field in new[] { "Type", "Level", "Attack", "Defense", "Attribute", "Race" })
                typeof(ClientCard).GetProperty(field).SetValue(card, card.Data.GetType().GetProperty(field).GetValue(card.Data));
            Duel.AddCard(location, card, player, sequence, card.Position, id);
            return card;
        }

        internal ClientCard InHand(int id)
        {
            return Duel.Fields[0].Hand.First(c => c.Id == id);
        }

        internal MainPhaseAction Open(int spell, params int[] normals)
        {
            var menu = Duel.MainPhase = new MainPhase { CanEndPhase = true };
            foreach (int id in normals)
            {
                ClientCard card = InHand(id);
                card.ActionIndex[(int)Action.Summon] = menu.SummonableCards.Count;
                menu.SummonableCards.Add(card);
            }
            if (spell != 0)
            {
                menu.ActivableCards.Add(InHand(spell));
                menu.ActivableIndexes.Add(0);
                menu.ActivableDescs.Add(0);
            }
            return AI.OnSelectIdleCmd(menu);
        }

        internal void StartSpell(ClientCard card)
        {
            Duel.Fields[0].Hand.Remove(card);
            Duel.AddCard(CardLocation.SpellZone, card, 0, 0, card.Position, card.Id);
            AI.OnMove(card, 0, (int)CardLocation.Hand, 0, (int)CardLocation.SpellZone);
        }

        internal void Begin(ClientCard card, int desc = 0)
        {
            Duel.LastChainLocation = card.Location;
            AI.OnChaining(card, 0);
            Duel.LastChainPlayer = 0;
            Duel.CurrentChain.Add(card);
            Duel.CurrentChainInfo.Add(new ChainInfo(card, 0, desc));
        }

        internal void End()
        {
            AI.OnChainEnd();
            Duel.CurrentChain.Clear();
            Duel.CurrentChainInfo.Clear();
            Duel.NegatedChainIndexList.Clear();
            Duel.LastChainLocation = 0;
            Duel.SolvingChainIndex = 0;
            Duel.LastChainPlayer = -1;
        }

        internal void OpponentLink(ClientCard source, ClientCard target = null, int? description = null)
        {
            AI.OnChaining(source, 1);
            Duel.LastChainPlayer = 1;
            Duel.CurrentChain.Add(source);
            var link = new ChainInfo(source, 1, description ?? source.Id * 16);
            Duel.CurrentChainInfo.Add(link);
            if (target == null) return;
            link.Targets.Add(target);
            Duel.LastChainTargets.Add(target);
            Duel.ChainTargets.Add(target);
        }

        internal int Offer(ClientCard card, params int[] offsets)
        {
            return AI.OnSelectChain(Enumerable.Repeat(card, offsets.Length).ToArray(),
                offsets.Select(i => card.Id * 16 + i).ToArray(), new bool[offsets.Length]);
        }

        internal void ResolveDroll(bool negated)
        {
            OpponentLink(Put(Droll, CardLocation.Grave, player: 1));
            Duel.SolvingChainIndex = 1;
            if (negated) Duel.NegatedChainIndexList.Add(1);
            AI.OnChainSolved(1);
            End();
        }
    }

    private static void KeepCrow(int trap, bool earlierTarget = false)
    {
        var f = new Fixture(Id.Crow);
        if (earlierTarget)
        {
            f.Begin(f.Put(Id.CalledByTheGrave, CardLocation.SpellZone));
            var old = f.Put(Plaguespreader, CardLocation.Grave, player: 1);
            f.Duel.CurrentChainInfo[0].Targets.Add(old);
            f.Duel.LastChainTargets.Add(old);
        }
        else if (trap == GhostBelle)
        {
            f.Put(Id.Razen, CardLocation.Grave);
            f.Begin(f.Put(Id.Rock, CardLocation.MonsterZone, 5), Id.Rock * 16 + 1);
        }
        else
            f.Begin(f.Put(Id.Razen, CardLocation.MonsterZone), Id.Razen * 16);

        // The hand trap becomes public at activation. Its discard moves the same instance.
        ClientCard revealed = new ClientCard(trap, CardLocation.Hand, 0, 0) { Controller = 1 };
        f.Duel.LastChainLocation = CardLocation.Hand;
        f.OpponentLink(revealed);
        f.Duel.AddCard(CardLocation.Grave, revealed, 1, 0, (int)CardPosition.FaceUpAttack, trap);
        f.AI.OnMove(revealed, 1, (int)CardLocation.Hand, 1, (int)CardLocation.Grave);
        Check(f.Offer(f.InHand(Id.Crow), 0) < 0 && !f.AI.HaveSelectedCards(),
            "Keep the sole DARK reveal after a discarded " + revealed.Name + " and ignore lower-link targets");
    }

    private static void CrowRevival(bool self, bool reverse)
    {
        var f = new Fixture(Id.Crow);
        f.Duel.Turn++;
        f.Duel.Player = 1;
        f.AI.OnNewTurn();
        f.AI.OnNewPhase();
        ClientCard decoy = f.Put(Id.Mad, CardLocation.Grave, player: 1);
        ClientCard target = f.Put(Plaguespreader, CardLocation.Grave, player: 1);
        ClientCard source = self ? target : f.Put(MonsterReborn, CardLocation.SpellZone, 0, 1);
        f.Duel.LastChainLocation = source.Location;
        f.OpponentLink(source, self ? null : target);
        ClientCard crow = f.InHand(Id.Crow);
        Check(f.Offer(crow, 0) == 0, "Interrupt the live revival from " + source.Name);
        f.Duel.RemoveCard(CardLocation.Hand, crow, 0, crow.Sequence);
        f.Duel.AddCard(CardLocation.Grave, crow, 0, 0, (int)CardPosition.FaceUpAttack, crow.Id);
        f.AI.OnMove(crow, 0, (int)CardLocation.Hand, 0, (int)CardLocation.Grave);
        var options = reverse ? new[] { target, decoy } : new[] { decoy, target };
        Check(f.AI.OnSelectCard(options, 1, 1, HintMsg.Remove, false).Single() == target && !f.AI.HaveSelectedCards(),
            "Banish the exact monster about to return after paying Crow's discard");
    }

    private static void CrowGrave(int id, int description, bool interrupt, bool discard = false)
    {
        var f = discard ? new Fixture(Id.Crow, Id.Crow, Id.Razen) : new Fixture(Id.Crow, Id.Razen);
        f.Duel.Turn++;
        f.Duel.Player = 1;
        f.Duel.Phase = id == TreebornFrog ? DuelPhase.Standby : id == WhiteStone ? DuelPhase.End : DuelPhase.Main1;
        f.AI.OnNewTurn();
        f.AI.OnNewPhase();
        ClientCard crow = f.InHand(Id.Crow);
        ClientCard other = f.Put(id, CardLocation.Grave, player: 1);
        ClientCard source = f.Put(id, CardLocation.Grave, player: 1);
        f.Duel.LastChainLocation = CardLocation.Grave;
        f.OpponentLink(source, description: description);
        if (discard)
        {
            // Jet Synchron gives neither effect a description. Only its revival discards.
            ClientCard paid = f.Put(Id.Crow, CardLocation.Grave, player: 1);
            f.AI.OnMove(paid, 1, (int)CardLocation.Hand, 1, (int)CardLocation.Grave);
        }
        Check((f.Offer(crow, 0) == 0) == interrupt,
            "Check whether " + source.Name + " still needs its own graveyard card for " + description);
        if (interrupt)
        {
            f.Duel.RemoveCard(CardLocation.Hand, crow, 0, crow.Sequence);
            f.Duel.AddCard(CardLocation.Grave, crow, 0, 0, (int)CardPosition.FaceUpAttack, crow.Id);
            f.AI.OnMove(crow, 0, (int)CardLocation.Hand, 0, (int)CardLocation.Grave);
            var pick = f.AI.OnSelectCard(new[] { other, source }, 1, 1, HintMsg.Remove, false);
            Check(pick.Single() == source, "Banish the activating copy of " + source.Name);
        }
        Check(!f.AI.HaveSelectedCards(), "No pending Crow selection after " + source.Name);
        if (!discard) return;
        f.End();
        f.Duel.Turn += 2;
        f.AI.OnNewTurn();
        f.AI.OnNewPhase();
        f.Duel.LastChainLocation = CardLocation.Grave;
        f.OpponentLink(other, description: 0);
        Check(f.Offer(f.InHand(Id.Crow), 0) < 0 && !f.AI.HaveSelectedCards(), "A prior discard does not identify a later Jet effect");
    }

    private static ClientCard SetCalledBy(Fixture f)
    {
        ClientCard spell = f.Put(Id.CalledByTheGrave, CardLocation.SpellZone, 2);
        spell.Position = (int)CardPosition.FaceDownDefence;
        return spell;
    }

    private static void NegateMiddleColumn(Fixture f)
    {
        ClientCard trap = f.Put(Id.InfiniteImpermanence, CardLocation.SpellZone, 2, 1);
        ClientCard target = f.Put(Id.Razen, CardLocation.MonsterZone);
        f.OpponentLink(trap, target);
        f.Duel.SolvingChainIndex = 1;
        f.AI.OnHintZone(1, 0x400);
        f.AI.OnChainSolved(1);
        f.End();
        f.Duel.RemoveCard(CardLocation.SpellZone, trap, 1, 2);
        f.Duel.AddCard(CardLocation.Grave, trap, 1, 0, (int)CardPosition.FaceUpAttack, trap.Id);
        f.Duel.RemoveCard(CardLocation.MonsterZone, target, 0, 0);
        f.Duel.AddCard(CardLocation.Grave, target, 0, 0, (int)CardPosition.FaceUpAttack, target.Id);
    }

    private static void CalledRevival(bool self, bool reverse)
    {
        var f = new Fixture();
        f.Duel.Turn++;
        f.Duel.Player = 1;
        f.AI.OnNewTurn();
        f.AI.OnNewPhase();
        ClientCard spell = SetCalledBy(f);
        ClientCard decoy = f.Put(self ? Plaguespreader : 89631139, CardLocation.Grave, player: 1);
        ClientCard target = f.Put(self ? Plaguespreader : 89631139, CardLocation.Grave, player: 1);
        ClientCard source = self ? target : f.Put(MonsterReborn, CardLocation.SpellZone, 0, 1);
        f.Duel.LastChainLocation = source.Location;
        f.OpponentLink(source, self ? null : target);
        Check(f.Offer(spell, 0) == 0, "Use set Called by the Grave to interrupt " + source.Name);
        var choices = reverse ? new[] { target, decoy } : new[] { decoy, target };
        Check(f.AI.OnSelectCard(choices, 1, 1, HintMsg.Remove, false).Single() == target && !f.AI.HaveSelectedCards(),
            "Banish the correct copy from the opponent's graveyard");
    }

    private static void CheckCalledTarget(Fixture f, ClientCard spell, ClientCard source, ClientCard decoy,
        bool reverse, bool negate)
    {
        ClientCard crow = f.InHand(Id.Crow);
        var offers = reverse ? new[] { spell, crow } : new[] { crow, spell };
        int pick = f.AI.OnSelectChain(offers, offers.Select(c => c.Id * 16).ToArray(), new bool[2]);
        if (!negate)
        {
            Check(pick < 0 && !f.AI.HaveSelectedCards(), "Keep both answers against " + source.Name);
            return;
        }
        Check(pick >= 0 && offers[pick] == spell, "Use Called by the Grave to negate " + source.Name + " and keep Crow");
        var targets = reverse ? new[] { source, decoy } : new[] { decoy, source };
        Check(f.AI.OnSelectCard(targets, 1, 1, HintMsg.Remove, false).Single() == source && !f.AI.HaveSelectedCards(),
            "Banish the public activating copy of " + source.Name);
    }

    private static void CalledSearch(int id, int offset, bool reverse, bool column = false)
    {
        var f = new Fixture(Id.Crow);
        f.Duel.Turn++;
        f.Duel.Player = 1;
        f.AI.OnNewTurn();
        f.AI.OnNewPhase();
        ClientCard spell = SetCalledBy(f);
        if (column) NegateMiddleColumn(f);
        if (id == WhiteStone)
        {
            f.Duel.Phase = DuelPhase.End;
            f.AI.OnNewPhase();
        }
        ClientCard decoy = f.Put(id, CardLocation.Grave, player: 1);
        ClientCard source = f.Put(id, CardLocation.Grave, player: 1);
        f.Duel.LastChainLocation = CardLocation.Grave;
        f.OpponentLink(source, description: id * 16 + offset);
        CheckCalledTarget(f, spell, source, decoy, reverse, !column && id != 92731385);
    }

    private static void CalledCrow(bool rock, bool reverse, bool intercept, bool reviveRocks = false)
    {
        var f = new Fixture(Id.Crow);
        ClientCard spell = SetCalledBy(f);
        ClientCard fighter = f.Put(reviveRocks ? Id.Rocks : Id.Razen, CardLocation.Grave);
        if (reviveRocks) typeof(ClientCard).GetProperty("ProcCompleted").SetValue(fighter, 1);
        if (rock)
            f.Begin(f.Put(Id.Rock, CardLocation.MonsterZone, 5), Id.Rock * 16 + 1);
        else
        {
            f.Begin(f.Put(Id.Continue, CardLocation.SpellZone), Id.Continue * 16);
            f.Duel.Fields[0].LifePoints -= 500;
            f.Duel.CurrentChainInfo[0].Targets.Add(fighter);
        }
        ClientCard target = intercept ? fighter : f.Put(rock ? Id.Snow : Id.Mad, CardLocation.Grave);
        ClientCard decoy = f.Put(Plaguespreader, CardLocation.Grave, player: 1);
        // The opposing Crow becomes public on activation, then moves to the GY as cost.
        ClientCard source = f.Put(Id.Crow, CardLocation.Hand, player: 1);
        f.Duel.LastChainLocation = CardLocation.Hand;
        f.OpponentLink(source, target);
        f.Duel.RemoveCard(CardLocation.Hand, source, 1, source.Sequence);
        f.Duel.AddCard(CardLocation.Grave, source, 1, 1, (int)CardPosition.FaceUpAttack, source.Id);
        f.AI.OnMove(source, 1, (int)CardLocation.Hand, 1, (int)CardLocation.Grave);
        CheckCalledTarget(f, spell, source, decoy, reverse, intercept);
    }

    private static void CalledControls()
    {
        var f = new Fixture(Id.Crow);
        f.Duel.Turn++;
        f.Duel.Player = 1;
        f.AI.OnNewTurn();
        f.AI.OnNewPhase();
        ClientCard spell = SetCalledBy(f);
        ClientCard monster = f.Put(Plaguespreader, CardLocation.Grave, player: 1);
        ClientCard raigeki = f.Put(Id.Raigeki, CardLocation.Grave, player: 1);
        f.OpponentLink(f.Put(31560081, CardLocation.MonsterZone, 0, 1), raigeki); // Magician of Faith
        Check(f.Offer(spell, 0) < 0 && !f.AI.HaveSelectedCards(), "Called by the Grave cannot banish a targeted Spell");
        Check(f.Offer(f.InHand(Id.Crow), 0) == 0 && f.AI.OnSelectCard(new[] { monster, raigeki },
            1, 1, HintMsg.Remove, false).Single() == raigeki, "Crow still answers the targeted Spell");
        foreach (bool column in new[] { false, true })
        {
            f = new Fixture();
            f.Duel.Turn++;
            f.Duel.Player = 1;
            f.AI.OnNewTurn();
            f.AI.OnNewPhase();
            spell = SetCalledBy(f);
            if (column) NegateMiddleColumn(f);
            else typeof(ClientCard).GetProperty("Disabled").SetValue(spell, 1);
            f.Duel.LastChainLocation = CardLocation.Grave;
            f.OpponentLink(f.Put(Plaguespreader, CardLocation.Grave, player: 1));
            Check(f.Offer(spell, 0) < 0 && !f.AI.HaveSelectedCards(),
                "Keep a negated Called by the Grave and its target uncommitted");
        }
    }

    private static void Dodge(int id, bool reverse, bool offered)
    {
        var f = new Fixture();
        var razen = f.Put(Id.Razen, CardLocation.MonsterZone);
        var mad = f.Put(Id.Mad, CardLocation.MonsterZone, 1);
        var hand = f.Put(id, CardLocation.Hand);
        f.OpponentLink(f.Put(Id.InfiniteImpermanence, CardLocation.SpellZone, player: 1), mad);
        Check(f.Offer(hand, 0) == 0, "Missed response with " + hand.Name);
        var cards = !offered ? new[] { razen } : reverse ? new[] { mad, razen } : new[] { razen, mad };
        var pick = f.AI.OnSelectCard(cards, 1, 1, HintMsg.ReturnToHand, false);
        Check(pick.Count == 1 && pick[0] == (offered ? mad : razen), "Wrong tag-out target for " + hand.Name);
        Check(!f.AI.HaveSelectedCards(), "Tag-out left a stale selection");
    }

    private static void ResolveTag(Fixture f, ClientCard tag, ClientCard target)
    {
        f.Begin(tag, tag.Id * 16);
        f.Duel.CurrentChainInfo[0].Targets.Add(target);
        f.Duel.SolvingChainIndex = 1;
        int slot = target.Sequence;
        f.Duel.RemoveCard(CardLocation.MonsterZone, target, 0, slot);
        f.Duel.AddCard(CardLocation.Hand, target, 0, 0, 0, target.Id);
        f.AI.OnMove(target, 0, (int)CardLocation.MonsterZone, 0, (int)CardLocation.Hand);
        f.Duel.RemoveCard(CardLocation.Hand, tag, 0, tag.Sequence);
        f.Duel.AddCard(CardLocation.MonsterZone, tag, 0, slot, (int)CardPosition.FaceUpAttack, tag.Id);
        f.AI.OnMove(tag, 0, (int)CardLocation.Hand, 0, (int)CardLocation.MonsterZone);
        f.AI.OnChainSolved(1);
        f.End();
    }

    private static void BorgerTag(bool reverse, bool lethal)
    {
        var f = new Fixture(Id.Borger, Id.MaxxC);
        f.Duel.Fields[1].LifePoints = lethal ? 1500 : 8000;
        f.Put(Id.Rock, CardLocation.MonsterZone, 5);
        ClientCard razen = f.Put(Id.Razen, CardLocation.MonsterZone);
        ClientCard mad = f.Put(Id.Mad, CardLocation.MonsterZone, 1);
        ClientCard borger = f.InHand(Id.Borger);
        Check(f.Offer(borger, 0) == 0, "Take the proactive Borger switch");
        var options = reverse ? new[] { razen, mad } : new[] { mad, razen };
        var pick = f.AI.OnSelectCard(options, 1, 1, HintMsg.ReturnToHand, false);
        Check(pick.Single() == (lethal ? razen : mad) && !f.AI.HaveSelectedCards(),
            "Return FIRE for lethal damage, otherwise return DARK for the draw");
        ResolveTag(f, borger, pick.Single());
        Check(f.Offer(borger, lethal ? 2 : 1) == 0, "Use Borger with the recovered reveal");
        ClientCard[] reveals = lethal ? new[] { f.InHand(Id.MaxxC), razen } : new[] { mad };
        var cost = f.AI.OnSelectCard(reveals, reveals.Length, reveals.Length, HintMsg.Confirm, false);
        Check(cost.Count == reveals.Length && reveals.All(cost.Contains) && cost.All(f.Duel.Fields[0].Hand.Contains),
            "Reveal the recovered card without consuming it");
    }

    private static void CaesarTag(bool reverse)
    {
        // YGOTac 02 after Sue recruits Mad Love, with only Caesar supplying EARTH.
        var f = new Fixture(Id.Razen, Id.Crow, Id.Caesar);
        f.Put(Id.Rock, CardLocation.MonsterZone, 5);
        f.Duel.AddCard(CardLocation.SpellZone, 0, 1, 0, (int)CardPosition.FaceDownDefence);
        ClientCard sue = f.Put(Id.Sue, CardLocation.MonsterZone);
        f.Begin(sue, Id.Sue * 16 + 2);
        f.Duel.SolvingChainIndex = 1;
        ClientCard mad = f.Put(Id.Mad, CardLocation.MonsterZone, 1);
        f.AI.OnChainSolved(1);
        f.End();
        f.Put(Id.Start, CardLocation.SpellZone, 5);
        ClientCard caesar = f.InHand(Id.Caesar);
        Check(f.Offer(caesar, 0) == 0, "Tag out the spent EARTH to make Caesar's destruction live");
        var options = reverse ? new[] { mad, sue } : new[] { sue, mad };
        var pick = f.AI.OnSelectCard(options, 1, 1, HintMsg.ReturnToHand, false);
        Check(pick.Single() == sue && !f.AI.HaveSelectedCards(), "Switch out Sue to preserve all three attributes");
        ResolveTag(f, caesar, sue);
        Check(f.Offer(caesar, 2) == 0, "Use Caesar against the opposing back row");
        var hand = f.Duel.Fields[0].Hand.ToList();
        var cost = f.AI.OnSelectCard(hand, 3, 3, HintMsg.Confirm, false);
        Check(cost.Count == 3 && cost.Select(c => c.Attribute).Distinct().Count() == 3 && cost.Contains(sue),
            "Reveal the returned EARTH alongside Razen and Crow");
        f.Begin(caesar, Id.Caesar * 16 + 2);
        f.Duel.SolvingChainIndex = 1;
        var backrow = f.Duel.Fields[1].SpellZone[0];
        Check(f.AI.OnSelectCard(new[] { mad, backrow }, 1, 1, HintMsg.Destroy, false).Single() == backrow,
            "Choose the opposing set card without inspecting its identity");
    }

    private static void CaesarReserve(bool spareEarth)
    {
        var f = new Fixture(Id.Caesar, Id.Razen, Id.Crow);
        f.Put(Id.Rock, CardLocation.MonsterZone, 5);
        f.Put(Id.Snow, CardLocation.SpellZone).Position = (int)CardPosition.FaceDownDefence;
        f.Duel.AddCard(CardLocation.SpellZone, 0, 1, 0, (int)CardPosition.FaceDownDefence);
        ClientCard mad = f.Put(Id.Mad, CardLocation.MonsterZone, 1);
        if (spareEarth) f.Put(Id.MaxxC, CardLocation.Hand);
        ClientCard caesar = f.InHand(Id.Caesar);
        Check((f.Offer(caesar, 0) == 0) == spareEarth, "Keep Snow Devil's only EARTH unless switching replaces it");
        if (!spareEarth)
        {
            Check(!f.AI.HaveSelectedCards(), "A held Caesar must not leave a return queued");
            f.OpponentLink(f.Put(Id.InfiniteImpermanence, CardLocation.SpellZone, 1, 1), mad);
            Check(f.Offer(caesar, 0) == 0, "Still answer a live Imperm targeting Mad Love");
        }
        Check(f.AI.OnSelectCard(new[] { mad }, 1, 1, HintMsg.ReturnToHand, false).Single() == mad
            && !f.AI.HaveSelectedCards(), "Return the only offered Mad Love and consume the selection");
    }

    private static void Borger(bool negated)
    {
        var f = new Fixture();
        var borger = f.Put(Id.Borger, CardLocation.MonsterZone);
        f.Put(Id.Crow, CardLocation.Hand);
        f.Put(Id.Razen, CardLocation.Hand);
        f.Put(Id.Pantera, CardLocation.Hand);
        f.ResolveDroll(negated);
        if (negated)
            Check(f.Offer(borger, 2, 1) == 1, "Negated Droll displaced a live draw");
        else
        {
            Check(f.Offer(borger, 2) == 0, "Missed damage under Droll with DARK in hand");
            f.Duel.Turn++;
            f.Duel.Player = 1;
            f.AI.OnNewTurn();
            f.AI.OnNewPhase();
            Check(f.Offer(borger, 2, 1) == 1, "Draw lock outlasted the turn");
        }
    }

    private static void DamageReplacement(int id)
    {
        var partial = SnowBattle(100, Id.Borger);
        ClientCard attacker = partial.Put(Chixiao, CardLocation.MonsterZone, 2, 1);
        ClientCard blocker = partial.Put(id, CardLocation.MonsterZone, 1, 1);
        Check(!OfferSnow(partial, attacker), "No damage-dependent defender against " + blocker.Name);
        partial.Duel.Fields[1].LifePoints = 400;
        Check(!OfferSnow(partial, attacker), "Do not count 400 damage through " + blocker.Name);
        typeof(ClientCard).GetProperty("Disabled").SetValue(blocker, 1);
        Check(OfferSnow(partial, attacker), "Take the 400 finish through a disabled " + blocker.Name);

        var two = SnowBattle(8000, Id.Crow, Id.Razen);
        two.Duel.Fields[1].LifePoints = 1000;
        two.Put(id, CardLocation.MonsterZone, 1, 1);
        Check(!OfferSnow(two, null), "Do not count 1000 damage through " + blocker.Name);

        var three = SnowBattle(8000, Id.Crow, Id.Razen, Id.MaxxC);
        three.Put(id, CardLocation.MonsterZone, 1, 1);
        three.Put(Chixiao, CardLocation.MonsterZone, 2, 1);
        Check(!OfferSnow(three, null), "Snow Devil needs the last 800 to clear the field against " + blocker.Name);
        three.Duel.Fields[1].LifePoints = 1800;
        Check(!OfferSnow(three, null), "Do not count 1800 damage through " + blocker.Name);

        foreach (bool reverse in new[] { false, true })
        {
            var f = new Fixture(Id.Crow, Id.Razen, Id.MaxxC);
            f.Duel.Fields[1].LifePoints = 1500;
            ClientCard borger = f.Put(Id.Borger, CardLocation.MonsterZone);
            blocker = f.Put(id, CardLocation.MonsterZone, 1, 1);
            int[] offsets = reverse ? new[] { 2, 1 } : new[] { 1, 2 };
            Check(f.Offer(borger, offsets) == Array.IndexOf(offsets, 1),
                "Choose Borger's draw over replaced damage against " + blocker.Name);
            Check(!f.AI.HaveSelectedCards(), "Borger does not preselect a reveal for a declined effect");
            f = new Fixture(Id.Crow, Id.Razen, Id.MaxxC);
            f.Duel.Fields[1].LifePoints = 1500;
            borger = f.Put(Id.Borger, CardLocation.MonsterZone);
            blocker = f.Put(id, CardLocation.MonsterZone, 1, 1);
            typeof(ClientCard).GetProperty("Disabled").SetValue(blocker, 1);
            Check(f.Offer(borger, offsets) == Array.IndexOf(offsets, 2),
                "Take lethal damage through a disabled " + blocker.Name);
        }
    }

    private static void DamageControls()
    {
        var f = new Fixture(Id.Crow);
        f.Duel.Fields[1].LifePoints = 1500;
        Check(f.Offer(f.Put(Id.Borger, CardLocation.MonsterZone), 1) == 0,
            "Draw at 1500 if DARK is the only available reveal");

        f = new Fixture(Id.MaxxC, Id.Razen);
        ClientCard borger = f.Put(Id.Borger, CardLocation.MonsterZone);
        f.Put(Id.GreedySarameya, CardLocation.MonsterZone, 1, 1);
        Check(f.Offer(borger, 2) < 0, "Do not burn into reflection even without a draw");

        // A monster taken with Sue affects its current controller. Prime Material affects both.
        f = SnowBattle(8000, Id.Borger);
        f.Duel.Fields[1].LifePoints = 400;
        ClientCard prime = f.Put(Id.PrimeMaterial, CardLocation.MonsterZone);
        Check(!OfferSnow(f, null), "Prime Material converts damage from either side");
        prime.Position = (int)CardPosition.FaceDownDefence;
        f.Put(Wombat, CardLocation.MonsterZone, 1);
        Check(OfferSnow(f, null), "Our Des Wombat and a face-down Prime Material do not protect the opponent");

        foreach (int id in new[] { DracoEquiste, Lantron })
        {
            f = SnowBattle(8000, Id.Borger);
            f.Duel.Fields[1].LifePoints = 400;
            f.Put(id, CardLocation.MonsterZone, 1, 1).Position = (int)CardPosition.FaceUpDefence;
            Check(OfferSnow(f, null), "No damage reflection from a Defense Position " + id);
        }
    }

    private static void SnowProtection(int monster, int blocker, bool protect)
    {
        var f = new Fixture(Id.Crow, Id.Razen);
        f.Duel.Turn++;
        f.Duel.Player = 1;
        f.AI.OnNewTurn();
        f.AI.OnNewPhase();
        ClientCard snow = f.Put(Id.Snow, CardLocation.SpellZone);
        snow.Position = (int)CardPosition.FaceDownDefence;
        ClientCard target = f.Put(monster, CardLocation.MonsterZone, monster == Id.Rock ? 5 : 0);
        f.Put(blocker, CardLocation.MonsterZone, 0, 1);
        f.OpponentLink(f.Put(Id.Raigeki, CardLocation.SpellZone, 0, 1));
        Check((f.Offer(snow, 0) == 0) == protect, "Check Snow Devil's independent protection against Raigeki for "
            + target.Name + " under " + blocker);
    }

    private static void ExcitonDamage(bool opponent, bool negated)
    {
        var f = new Fixture(Id.Crow, Id.Razen, Id.MaxxC);
        f.Duel.Fields[1].LifePoints = 1500;
        if (opponent)
        {
            f.Duel.Turn++;
            f.Duel.Player = 1;
            f.AI.OnNewTurn();
            f.AI.OnNewPhase();
            f.OpponentLink(f.Put(Id.Exciton, CardLocation.MonsterZone, 0, 1));
        }
        else
            f.Begin(f.Put(Id.Exciton, CardLocation.MonsterZone), Id.Exciton * 16);
        if (negated)
        {
            f.OpponentLink(f.Put(Baronne, CardLocation.MonsterZone, 1, 1));
            f.Duel.NegatedChainIndexList.Add(1);
            f.Duel.SolvingChainIndex = 2;
            f.AI.OnChainSolved(2);
        }
        f.Duel.SolvingChainIndex = 1;
        f.AI.OnChainSolved(1);
        f.End();

        ClientCard borger = f.Put(Id.Borger, CardLocation.MonsterZone, 1);
        bool blocked = !opponent && !negated;
        Check(f.Offer(borger, 2, 1) == (blocked ? 1 : 0),
            "Only our resolved Exciton stops Borger's damage to the opponent");
        if (blocked)
        {
            f.Duel.Turn++;
            f.Duel.Player = 1;
            f.AI.OnNewTurn();
            f.AI.OnNewPhase();
            Check(f.Offer(borger, 1, 2) == 1, "Exciton's damage prevention expires at turn end");
        }
    }

    private static Fixture StakeMenu()
    {
        return new Fixture(Id.Stake, Id.Mad, Id.AshBlossomJoyousSpring, Id.InfiniteImpermanence, Id.CalledByTheGrave);
    }

    private static void Stake(bool negated, bool costFirst = false)
    {
        var f = StakeMenu();
        Check(f.Open(Id.Stake, Id.Mad).Action == Action.Activate, "Start with Stake to preserve Mad Love's normal summon");
        ClientCard stake = f.InHand(Id.Stake);
        ClientCard ash = f.InHand(Id.AshBlossomJoyousSpring);
        f.StartSpell(stake);
        if (!costFirst) f.Begin(stake);
        var reveal = f.AI.OnSelectCard(new[] { f.InHand(Id.Mad), ash }, 1, 1, HintMsg.Confirm, false);
        Check(reveal.Single() == ash, "Reveal FIRE for Razen as the cost of Stake before resolution");
        if (costFirst) f.Begin(stake);
        if (negated)
        {
            f.OpponentLink(f.Put(Id.AshBlossomJoyousSpring, CardLocation.Grave, player: 1));
            f.Duel.SolvingChainIndex = 2;
            f.Duel.NegatedChainIndexList.Add(1);
            f.AI.OnChainSolved(2);
        }
        f.Duel.SolvingChainIndex = 1;
        if (!negated)
        {
            var jiao = new ClientCard(Id.Jiao, CardLocation.Deck, 0, 0) { Controller = 0 };
            var razen = new ClientCard(Id.Razen, CardLocation.Deck, 1, 0) { Controller = 0 };
            var recruit = f.AI.OnSelectCard(new[] { jiao, razen }, 1, 1, HintMsg.SpSummon, false);
            Check(recruit.Single() == razen, "Use the offered FIRE starter and leave the extender in Deck");
        }
        f.AI.OnChainSolved(1);
        f.End();
        f.Duel.Fields[0].SpellZone[0] = null;
        f.Duel.AddCard(CardLocation.Grave, stake, 0, 0, stake.Position, Id.Stake);
        f.AI.OnMove(stake, 0, (int)CardLocation.SpellZone, 0, (int)CardLocation.Grave);
        if (negated)
            Check(f.Open(0, Id.Mad).Action == Action.Summon && f.InHand(Id.AshBlossomJoyousSpring) == ash,
                "Recover from negated Stake with Mad Love and retain the revealed FIRE");
        Check(!f.AI.HaveSelectedCards(), "No pending Stake reveal or recruit remains");
    }

    private static void StakeRecovery(bool negated, bool reverse)
    {
        // Route 05. Only the interrupted line needs a normal summon to put Razen into play.
        var f = negated ? new Fixture(Id.Stake, Id.AshBlossomJoyousSpring, Id.Razen, Id.InfiniteImpermanence, Id.HarpiesFeatherDuster)
            : new Fixture(Id.Stake, Id.AshBlossomJoyousSpring, Id.CalledByTheGrave, Id.InfiniteImpermanence, Id.HarpiesFeatherDuster);
        ClientCard stake = f.InHand(Id.Stake);
        ClientCard ash = f.InHand(Id.AshBlossomJoyousSpring);
        f.StartSpell(stake);
        f.Begin(stake);
        var choices = negated ? new[] { f.InHand(Id.Razen), ash } : new[] { ash };
        Check(f.AI.OnSelectCard(choices, 1, 1, HintMsg.Confirm, false).Single() == ash,
            "Reveal Ash for Stake so Razen can be summoned");
        if (negated)
        {
            f.OpponentLink(f.Put(Id.AshBlossomJoyousSpring, CardLocation.Grave, player: 1));
            f.Duel.NegatedChainIndexList.Add(1);
            f.Duel.SolvingChainIndex = 2;
            f.AI.OnChainSolved(2);
        }
        f.Duel.SolvingChainIndex = 1;
        if (!negated)
        {
            var targets = new[] { Id.Jiao, Id.Razen }
                .Select((id, i) => new ClientCard(id, CardLocation.Deck, i, 0) { Controller = 0 }).ToArray();
            Check(f.AI.OnSelectCard(targets, 1, 1, HintMsg.SpSummon, false).Single() == targets[1],
                "Uninterrupted Stake summons Razen without spending the normal summon");
        }
        f.AI.OnChainSolved(1);
        f.End();
        f.Duel.RemoveCard(CardLocation.SpellZone, stake, 0, 0);
        f.Duel.AddCard(CardLocation.Grave, stake, 0, 0, 0, stake.Id);
        if (negated)
        {
            Check(f.Open(0, Id.Razen).Action == Action.Summon, "Use the normal summon on Razen after Ash stops Stake");
            f.Duel.LastSummonPlayer = 0;
            f.AI.OnSummoning();
        }

        // Resume at the observed Rock recovery after Razen searched and enabled Jiaolong.
        ClientCard razen = negated ? f.InHand(Id.Razen) : f.Put(Id.Razen, CardLocation.Hand);
        f.Duel.RemoveCard(CardLocation.Hand, razen, 0, razen.Sequence);
        f.Duel.AddCard(CardLocation.Grave, razen, 0, 0, 0, razen.Id);
        ClientCard jiao = f.Put(Id.Jiao, CardLocation.MonsterZone);
        ClientCard rock = f.Put(Id.Rock, CardLocation.MonsterZone, 5);
        f.Begin(rock, Id.Rock * 16 + 1);
        f.Duel.SolvingChainIndex = 1;
        f.Duel.RemoveCard(CardLocation.Grave, razen, 0, razen.Sequence);
        f.Duel.AddCard(CardLocation.Hand, razen, 0, 0, 0, razen.Id);
        f.AI.OnChainSolved(1);
        f.End();
        Check(f.Offer(jiao, 2) == 0, "Take the Jiaolong search with both FIRE cards recovered");
        var fires = new[] { razen, ash };
        var cost = f.AI.OnSelectCard(fires, 2, 2, HintMsg.Confirm, false);
        Check(cost.Count == 2 && fires.All(cost.Contains) && fires.All(f.Duel.Fields[0].Hand.Contains),
            "Stake's reveal stays in hand and can be shown again alongside Razen");
        f.Begin(jiao, Id.Jiao * 16 + 2);
        f.Duel.SolvingChainIndex = 1;
        var search = new[] { Id.Mad, Id.Start, Id.Sue }
            .Select((id, i) => new ClientCard(id, CardLocation.Deck, i, 0) { Controller = 0 }).ToArray();
        if (reverse) Array.Reverse(search);
        Check(f.AI.OnSelectCard(search, 1, 1, HintMsg.AddToHand, false).Single().Id == (negated ? Id.Start : Id.Mad),
            "Search Start directly with the normal summon spent, otherwise search Mad Love");
    }

    private static void SetStake()
    {
        var f = new Fixture(Id.Stake, Id.AshBlossomJoyousSpring);
        ClientCard stake = f.InHand(Id.Stake);
        f.Duel.Fields[0].Hand.Remove(stake);
        f.Duel.AddCard(CardLocation.SpellZone, stake, 0, 3, (int)CardPosition.FaceDownDefence, Id.Stake);
        var menu = f.Duel.MainPhase = new MainPhase { CanEndPhase = true };
        menu.ActivableCards.Add(stake);
        menu.ActivableIndexes.Add(0);
        menu.ActivableDescs.Add(0);
        Check(f.AI.OnSelectIdleCmd(menu).Action == Action.Activate, "Activate a previously set Stake with a legal FIRE reveal");
        stake.Position = (int)CardPosition.FaceUpAttack;
        f.Begin(stake);
        ClientCard ash = f.InHand(Id.AshBlossomJoyousSpring);
        Check(f.AI.OnSelectCard(new[] { ash }, 1, 1, HintMsg.Confirm, false).Single() == ash,
            "Pay the set Stake reveal from hand");
        f.Duel.SolvingChainIndex = 1;
        var jiao = new ClientCard(Id.Jiao, CardLocation.Deck, 0, 0) { Controller = 0 };
        var razen = new ClientCard(Id.Razen, CardLocation.Deck, 1, 0) { Controller = 0 };
        Check(f.AI.OnSelectCard(new[] { jiao, razen }, 1, 1, HintMsg.SpSummon, false).Single() == razen,
            "Use the set spell's offered Razen instead of the extender");
        f.AI.OnChainSolved(1);
        f.End();
    }

    private static void StakeWithoutPlan()
    {
        var f = new Fixture(Id.Stake, Id.MaxxC, Id.InfiniteImpermanence, Id.CalledByTheGrave);
        // Start at the chain callback with no preceding planned idle command.
        ClientCard stake = f.InHand(Id.Stake);
        f.StartSpell(stake);
        f.Begin(stake);
        ClientCard earth = f.InHand(Id.MaxxC);
        var reveal = f.AI.OnSelectCard(new[] { earth }, 1, 1, HintMsg.Confirm, false);
        Check(reveal.Single() == earth, "Use the only offered EARTH reveal without a cached plan");
        f.Duel.SolvingChainIndex = 1;
        var cards = new[] { Id.Pantera, Id.Caesar, Id.Sue }
            .Select((id, i) => new ClientCard(id, CardLocation.Deck, i, 0) { Controller = 0 }).ToArray();
        var pick = f.AI.OnSelectCard(cards, 1, 1, HintMsg.SpSummon, false);
        Check(pick.Single() == cards[2], "Take Sue for Rock to recover when Stake has no other Vanquish Soul in hand");
        f.AI.OnChainSolved(1);
        f.End();
    }

    private static MainPhaseAction DefenseMenu(Fixture f, bool reverse, int spell = 0)
    {
        var menu = f.Duel.MainPhase = new MainPhase { CanEndPhase = true };
        var monsters = f.Duel.Fields[0].Hand.Where(c => c.IsMonster() && c.Level <= 4);
        foreach (ClientCard card in reverse ? monsters.Reverse() : monsters)
        {
            card.ActionIndex[(int)Action.SetMonster] = menu.MonsterSetableCards.Count;
            menu.MonsterSetableCards.Add(card);
            card.ActionIndex[(int)Action.Summon] = menu.SummonableCards.Count;
            menu.SummonableCards.Add(card);
        }
        if (spell == Id.CalledByTheGrave)
        {
            ClientCard called = f.InHand(spell);
            called.ActionIndex[(int)Action.SetSpell] = 0;
            menu.SpellSetableCards.Add(called);
        }
        if (spell == Id.Stake)
        {
            menu.ActivableCards.Add(f.InHand(spell));
            menu.ActivableIndexes.Add(0);
            menu.ActivableDescs.Add(0);
        }
        return f.AI.OnSelectIdleCmd(menu);
    }

    private static void SpareDefense(bool reverse)
    {
        var f = new Fixture(Id.Crow, Id.Crow, Id.AshBlossomJoyousSpring, Id.CalledByTheGrave, Id.HarpiesFeatherDuster);
        f.Duel.Turn = 1;
        f.AI.OnNewTurn();
        f.AI.OnNewPhase();
        Check(DefenseMenu(f, reverse, Id.CalledByTheGrave).Action == Action.SetSpell,
            "Set Called by the Grave before considering the spare Crow");
        ClientCard called = f.InHand(Id.CalledByTheGrave);
        f.Duel.RemoveCard(CardLocation.Hand, called, 0, called.Sequence);
        f.Duel.AddCard(CardLocation.SpellZone, called, 0, 0, (int)CardPosition.FaceDownDefence, called.Id);
        f.AI.OnMove(called, 0, (int)CardLocation.Hand, 0, (int)CardLocation.SpellZone);
        MainPhaseAction play = DefenseMenu(f, reverse);
        Check(play.Action == Action.SetMonster && f.Duel.MainPhase.MonsterSetableCards[play.Index].Id == Id.Crow
            && !f.AI.HaveSelectedCards(), "Set a spare Crow on the empty field and keep Ash in hand");

        f = new Fixture(Id.Crow, Id.AshBlossomJoyousSpring, Id.Crow, Id.AshBlossomJoyousSpring, Id.Raigeki);
        play = DefenseMenu(f, reverse);
        Check(play.Action == Action.SetMonster && f.Duel.MainPhase.MonsterSetableCards[play.Index].Id == Id.AshBlossomJoyousSpring,
            "Prefer a duplicate Ash's 1800 DEF when both hand traps have spare copies");
        f = new Fixture(Id.Crow, Id.Crow, Id.Razen, Id.InfiniteImpermanence, Id.HarpiesFeatherDuster);
        play = DefenseMenu(f, reverse);
        Check(play.Action == Action.Summon && f.Duel.MainPhase.SummonableCards[play.Index].Id == Id.Razen,
            "Normal Summon Razen before setting a spare Crow");
        f = new Fixture(Id.Crow, Id.Crow, Id.Stake, Id.AshBlossomJoyousSpring, Id.HarpiesFeatherDuster);
        Check(DefenseMenu(f, reverse, Id.Stake).Action == Action.Activate, "Use a live Stake before setting a hand trap");
    }

    private static void CrowDefense(bool keepAsh, bool reverse)
    {
        var f = new Fixture(keepAsh ? Id.AshBlossomJoyousSpring : Id.Raigeki, Id.Crow,
            Id.InfiniteImpermanence, Id.CalledByTheGrave, Id.HarpiesFeatherDuster);
        f.Duel.Turn = 1;
        f.AI.OnNewTurn();
        f.AI.OnNewPhase();
        foreach (int id in new[] { Id.InfiniteImpermanence, Id.CalledByTheGrave })
        {
            ClientCard spell = f.InHand(id);
            f.Duel.RemoveCard(CardLocation.Hand, spell, 0, spell.Sequence);
            f.Duel.AddCard(CardLocation.SpellZone, spell, 0, id == Id.CalledByTheGrave ? 2 : 1,
                (int)CardPosition.FaceDownDefence, id);
            f.AI.OnMove(spell, 0, (int)CardLocation.Hand, 0, (int)CardLocation.SpellZone);
        }
        MainPhaseAction play = DefenseMenu(f, reverse);
        Check(play.Action == Action.SetMonster && f.Duel.MainPhase.MonsterSetableCards[play.Index] == f.InHand(Id.Crow),
            "Set Crow when Called by the Grave can cover a revival and no other defender is available");
        Check(!f.AI.HaveSelectedCards(), "A monster set uses the offered action index without a queued selection");
    }

    private static void CrowReserve()
    {
        var f = new Fixture(Id.Crow, Id.AshBlossomJoyousSpring);
        Check(DefenseMenu(f, true).Action == Action.ToEndPhase, "Retain two distinct hand traps without revival coverage");
        f = new Fixture(Id.Crow);
        Check(DefenseMenu(f, false).Action == Action.ToEndPhase, "Keep a lone Crow without a live substitute");
        foreach (int guard in new[] { Id.Snow, Id.Sue, Id.InfiniteImpermanence, Id.CalledByTheGrave, Id.Rock })
        {
            f = new Fixture(Id.Crow, Id.AshBlossomJoyousSpring);
            ClientCard spell = SetCalledBy(f);
            if (guard == Id.Snow)
                f.Put(Id.Snow, CardLocation.SpellZone).Position = (int)CardPosition.FaceDownDefence;
            else if (guard == Id.Sue)
                f.Put(Id.Sue, CardLocation.Hand);
            else if (guard == Id.InfiniteImpermanence)
                NegateMiddleColumn(f);
            else if (guard == Id.CalledByTheGrave)
                typeof(ClientCard).GetProperty("Disabled").SetValue(spell, 1);
            else
                f.Put(Id.Rock, CardLocation.MonsterZone, 5);
            Check(DefenseMenu(f, false).Action == Action.ToEndPhase && !f.AI.HaveSelectedCards(),
                "Keep Crow when DARK is needed, the backup is negated or a defender exists: " + guard);
        }
    }

    private static void HoldDefense()
    {
        var f = new Fixture(Id.Crow, Id.AshBlossomJoyousSpring, Id.MaxxC, Id.Raigeki, Id.HarpiesFeatherDuster);
        Check(DefenseMenu(f, false).Action == Action.ToEndPhase, "Keep distinct hand traps available");
        f = new Fixture(Id.Crow, Id.Crow);
        f.Put(Id.Mad, CardLocation.MonsterZone);
        Check(DefenseMenu(f, false).Action == Action.ToEndPhase, "Do not set a hand trap behind an existing monster");
        f = new Fixture(Id.MaxxC, Id.MaxxC);
        Check(DefenseMenu(f, false).Action == Action.ToEndPhase, "Retain Maxx C even with two copies");
        f = new Fixture(Id.AshBlossomJoyousSpring, Id.AshBlossomJoyousSpring, Id.Jiao);
        Check(DefenseMenu(f, false).Action == Action.ToEndPhase, "Keep both FIRE reveals for Jiaolong");
    }

    private static void NormalChoice()
    {
        var dark = new Fixture(Id.Mad, Id.Razen, Id.Crow, Id.InfiniteImpermanence, Id.CalledByTheGrave);
        MainPhaseAction play = dark.Open(0, Id.Mad, Id.Razen);
        Check(play.Action == Action.Summon && play.Index == 1, "Use Razen with a DARK reveal even when Mad Love is listed first");
        var fire = new Fixture(Id.Mad, Id.Razen, Id.AshBlossomJoyousSpring, Id.InfiniteImpermanence, Id.CalledByTheGrave);
        play = fire.Open(0, Id.Razen, Id.Mad);
        Check(play.Action == Action.Summon && play.Index == 1, "Use Mad Love to find Start and make a DARK reveal available alongside FIRE");
    }

    private static void ContinueOptions(bool drawTax, bool empty, bool reverse)
    {
        var f = new Fixture(Id.Continue, Id.AshBlossomJoyousSpring);
        if (drawTax)
        {
            f.OpponentLink(f.Put(Id.MaxxC, CardLocation.Grave, player: 1));
            f.Duel.SolvingChainIndex = 1;
            f.AI.OnChainSolved(1);
            f.End();
        }
        if (!empty) f.Put(Id.Sue, CardLocation.MonsterZone);
        ClientCard razen = f.Put(Id.Razen, CardLocation.Grave);
        ClientCard spell = f.InHand(Id.Continue);
        f.StartSpell(spell);
        f.Duel.Fields[0].LifePoints -= 500;
        f.Begin(spell);
        f.Duel.CurrentChainInfo[0].Targets.Add(razen);
        f.Duel.LastChainTargets.Add(razen);
        f.Duel.ChainTargets.Add(razen);
        f.Duel.SolvingChainIndex = 1;
        int[] options = reverse ? new[] { 1152, 1190 } : new[] { 1190, 1152 };
        int pick = f.AI.OnSelectOption(options);
        Check(options[pick] == (drawTax || empty ? 1190 : 1152),
            drawTax ? "Recover Razen to hand under Maxx C" : empty ? "Keep the normal summon available for recovered Razen"
            : "Extend in defense with a live Razen search");
        f.AI.OnChainSolved(1);
        f.End();
    }

    private static Fixture AfterSnowBlock(int boss, bool spareSnow, bool maxx)
    {
        // After the third direct attack, Snow has put a defender into battle and it has fallen.
        var f = new Fixture(Id.HarpiesFeatherDuster);
        f.Duel.Turn = 2;
        f.Duel.Player = 1;
        f.Duel.Phase = DuelPhase.BattleStep;
        f.Duel.Fields[0].LifePoints = 2000;
        f.Duel.Fields[1].LifePoints = 7600;
        f.AI.OnNewTurn();
        f.AI.OnNewPhase();
        for (int i = 0; i < 3; i++)
            f.Put(89631139, CardLocation.MonsterZone, i, 1); // Blue-Eyes White Dragon
        f.Put(Id.Snow, CardLocation.Grave);
        f.Put(boss, CardLocation.Grave);
        f.Put(Id.Continue, CardLocation.SpellZone).Position = (int)CardPosition.FaceDownDefence;
        if (spareSnow)
            f.Put(Id.Snow, CardLocation.SpellZone, 1).Position = (int)CardPosition.FaceDownDefence;
        if (maxx)
        {
            f.OpponentLink(f.Put(Id.MaxxC, CardLocation.Grave, player: 1));
            f.Duel.SolvingChainIndex = 1;
            f.AI.OnChainSolved(1);
            f.End();
        }
        return f;
    }

    private static void ContinueAfterAttack(int boss, bool attackedAgain, bool reverse)
    {
        var f = AfterSnowBlock(boss, true, attackedAgain);
        ClientCard spell = f.Duel.Fields[0].SpellZone[0];
        ClientCard target = f.Duel.Fields[0].Graveyard.Single(c => c.Id == boss);
        Check(f.Offer(spell, 0) < 0 && !f.AI.HaveSelectedCards(),
            "Wait for another attack before spending Continue after a Snow Devil block");
        if (attackedAgain)
        {
            f.Duel.Fields[0].UnderAttack = true;
            f.Duel.Fields[1].BattlingMonster = f.Put(Baronne, CardLocation.MonsterZone, 3, 1);
        }
        else
        {
            f.Duel.Phase = reverse ? DuelPhase.End : DuelPhase.Main2;
            f.AI.OnNewPhase();
        }
        Check(f.Offer(spell, 0) == 0, "Use Continue at the next attack or after battle");
        spell.Position = (int)CardPosition.FaceUpAttack;
        f.Begin(spell);
        f.Duel.Fields[0].LifePoints -= 500;
        Check(f.AI.OnSelectCard(new[] { target }, 1, 1, HintMsg.Target, false).Single() == target,
            "Target the fighter that blocked the previous attack");
        f.Duel.CurrentChainInfo[0].Targets.Add(target);
        f.Duel.SolvingChainIndex = 1;
        int[] options = reverse ? new[] { 1152, 1190 } : new[] { 1190, 1152 };
        Check(options[f.AI.OnSelectOption(options)] == (attackedAgain ? 1152 : 1190),
            attackedAgain ? "Revive in defense against lethal despite Maxx C" : "Return the missing color for the set Snow Devil");
        f.AI.OnChainSolved(1);
        f.End();
        Check(f.Duel.Fields[0].LifePoints == 1500 && !f.AI.HaveSelectedCards(), "No extra selection after Continue resolves");
    }

    private static void ContinueColors(bool haveDark, bool reverse)
    {
        var f = AfterSnowBlock(Id.Borger, true, false);
        f.Duel.Phase = DuelPhase.Main2;
        f.AI.OnNewPhase();
        if (haveDark) f.Put(Id.Crow, CardLocation.Hand);
        ClientCard spell = f.Duel.Fields[0].SpellZone[0];
        ClientCard borger = f.Duel.Fields[0].Graveyard.Single(c => c.Id == Id.Borger);
        ClientCard caesar = f.Put(Id.Caesar, CardLocation.Grave);
        Check(f.Offer(spell, 0) == 0, "Take the post-battle Continue with two available colors");
        spell.Position = (int)CardPosition.FaceUpAttack;
        f.Begin(spell);
        f.Duel.Fields[0].LifePoints -= 500;
        var choices = reverse ? new[] { borger, caesar } : new[] { caesar, borger };
        var pick = f.AI.OnSelectCard(choices, 1, 1, HintMsg.Target, false);
        Check(pick.Single() == (haveDark ? caesar : borger) && !f.AI.HaveSelectedCards(),
            "Prefer Borger unless Crow already provides DARK, then recover EARTH");
    }

    private static void ContinueLocked(int lockId, bool disabled, bool rocksOnly = false, bool summoned = false)
    {
        var f = new Fixture();
        f.Duel.Turn++;
        f.Duel.Player = 1;
        f.Duel.Phase = DuelPhase.BattleStep;
        f.Duel.Fields[0].LifePoints = 1500;
        f.AI.OnNewTurn();
        f.AI.OnNewPhase();
        ClientCard spell = f.Put(Id.Continue, CardLocation.SpellZone);
        spell.Position = (int)CardPosition.FaceDownDefence;
        ClientCard target = f.Put(rocksOnly ? Id.Rocks : Id.Caesar, CardLocation.Grave);
        if (summoned) typeof(ClientCard).GetProperty("ProcCompleted").SetValue(target, 1);
        ClientCard lockCard = f.Put(lockId, lockId == Dyna ? CardLocation.MonsterZone : CardLocation.SpellZone, 0, 1);
        if (disabled) typeof(ClientCard).GetProperty("Disabled").SetValue(lockCard, 1);
        ClientCard attacker = lockId == Dyna ? lockCard : f.Put(Id.Mad, CardLocation.MonsterZone, 0, 1);
        f.Duel.Fields[1].BattlingMonster = attacker;
        f.Duel.Fields[0].UnderAttack = true;
        Check(attacker.Attack == 1200, "The attack is survivable before paying 500 LP");
        if (!disabled || rocksOnly && !summoned)
        {
            Check(f.Offer(spell, 0) < 0 && !f.AI.HaveSelectedCards(),
                "Do not make 1200 damage lethal under a summon lock or with only an unsummoned Xyz in the graveyard");
            return;
        }
        Check(f.Offer(spell, 0) == 0, "Use Continue when the visible summon lock is disabled");
        spell.Position = (int)CardPosition.FaceUpAttack;
        f.Begin(spell);
        f.Duel.Fields[0].LifePoints -= 500;
        Check(f.AI.OnSelectCard(new[] { target }, 1, 1, HintMsg.Target, false).Single() == target,
            "Target the revivable fighter");
        f.Duel.CurrentChainInfo[0].Targets.Add(target);
        f.Duel.SolvingChainIndex = 1;
        Check(f.AI.OnSelectOption(new[] { 1190, 1152 }) == 1, "Revive the defender after payment");
    }

    private static void ContinueBeforeBattle(bool disabled)
    {
        var f = new Fixture();
        f.Duel.Turn++;
        f.Duel.Player = 1;
        f.Duel.Fields[0].LifePoints = 1500;
        f.AI.OnNewTurn();
        f.AI.OnNewPhase();
        ClientCard spell = f.Put(Id.Continue, CardLocation.SpellZone);
        spell.Position = (int)CardPosition.FaceDownDefence;
        ClientCard dyna = f.Put(Dyna, CardLocation.MonsterZone, 0, 1);
        if (disabled) typeof(ClientCard).GetProperty("Disabled").SetValue(dyna, 1);
        // Card Destruction discarded Borger before Dyna declared its attack.
        f.Put(Id.Borger, CardLocation.Grave);
        f.Put(Id.Crow, CardLocation.Grave);
        f.Put(Id.HarpiesFeatherDuster, CardLocation.Grave);
        f.Put(Id.Raigeki, CardLocation.Grave);
        Check((f.Offer(spell, 0) == 0) == disabled,
            "Preserve 1500 LP in Main Phase 1 when Dyna prevents a defender from reviving");
    }

    private static void ContinueGuard()
    {
        var f = AfterSnowBlock(Id.Borger, false, false);
        Check(f.Offer(f.Duel.Fields[0].SpellZone[0], 0) == 0, "Without a second Snow Devil the ordinary revival remains available");
        f = AfterSnowBlock(Id.Caesar, true, false);
        f.Duel.Fields[0].LifePoints = 500;
        f.Duel.Fields[0].UnderAttack = true;
        f.Duel.Fields[1].BattlingMonster = f.Put(Baronne, CardLocation.MonsterZone, 3, 1);
        Check(f.Offer(f.Duel.Fields[0].SpellZone[0], 0) < 0, "Never pay the last 500 LP for Continue");
    }

    private static void RazenForSnow(int partner, bool spareSnow, bool reverse, bool fourthAttack = false)
    {
        // On the fourth attack Continue had to revive its target and the defender fell again.
        // Otherwise the first color is already in hand when Razen appears.
        var f = fourthAttack ? new Fixture(Id.HarpiesFeatherDuster) : new Fixture(partner, Id.HarpiesFeatherDuster);
        f.Duel.Fields[0].LifePoints = fourthAttack ? 1300 : 1500;
        f.Duel.Fields[1].LifePoints = fourthAttack ? 6100 : 7600;
        if (partner != Id.Crow) f.Put(Id.Continue, CardLocation.Grave);
        ClientCard fallen = fourthAttack ? f.Put(partner, CardLocation.Grave) : null;
        f.Put(Id.Snow, CardLocation.Grave);
        ClientCard snow = null;
        if (spareSnow)
        {
            snow = f.Put(Id.Snow, CardLocation.SpellZone);
            snow.Position = (int)CardPosition.FaceDownDefence;
        }
        for (int i = 0; i < 3; i++)
            f.Put(89631139, CardLocation.MonsterZone, i, 1);
        f.Duel.LastSummonPlayer = 0;
        f.AI.OnSummoning();
        ClientCard razen = f.Put(Id.Razen, CardLocation.MonsterZone);
        f.Begin(razen, Id.Razen * 16);
        f.Duel.SolvingChainIndex = 1;
        var search = new[] { Id.Sue, Id.Borger, Id.Caesar, Id.Jiao, Id.Mad }
            .Select((id, i) => new ClientCard(id, CardLocation.Deck, i, 0) { Controller = 0 }).ToArray();
        if (reverse) Array.Reverse(search);
        int wanted = !spareSnow ? Id.Sue : partner == Id.Caesar ? Id.Borger : Id.Caesar;
        Check(f.AI.OnSelectCard(search, 1, 1, HintMsg.AddToHand, false).Single().Id == wanted,
            "Search the missing color for the set Snow Devil and keep Sue's route without it");
        if (!spareSnow) return;
        f.Put(wanted, CardLocation.Hand);
        f.AI.OnChainSolved(1);
        f.End();

        var menu = f.Duel.MainPhase = new MainPhase { CanBattlePhase = true, CanEndPhase = true };
        var rock = f.Duel.Fields[0].ExtraDeck.First(c => c.Id == Id.Rock);
        rock.ActionIndex[(int)Action.SpSummon] = 0;
        menu.SpecialSummonableCards.Add(rock);
        Check(f.AI.OnSelectIdleCmd(menu).Action == Action.SpSummon
            && f.AI.OnSelectCard(new[] { razen }, 1, 1, HintMsg.LinkMaterial, false).Single() == razen,
            "Turn Razen into Rock to recover FIRE");
        f.Duel.RemoveCard(CardLocation.MonsterZone, razen, 0, razen.Sequence);
        f.Duel.AddCard(CardLocation.Grave, razen, 0, 0, 0, razen.Id);
        f.Duel.RemoveCard(CardLocation.Extra, rock, 0, rock.Sequence);
        f.Duel.AddCard(CardLocation.MonsterZone, rock, 0, 5, (int)CardPosition.FaceUpAttack, rock.Id);
        f.AI.CleanSelectMaterials(); // GameBehavior clears the Link material selection on the summon.
        int[] offsets = reverse ? new[] { 1, 0 } : new[] { 0, 1 };
        Check(f.Offer(rock, offsets) == Array.IndexOf(offsets, 1), "Return FIRE rather than summon a reveal from hand");
        f.Begin(rock, Id.Rock * 16 + 1);
        f.Duel.SolvingChainIndex = 1;
        var grave = fourthAttack ? (reverse ? new[] { razen, fallen } : new[] { fallen, razen }) : new[] { razen };
        Check(f.AI.OnSelectCard(grave, 1, 1, HintMsg.AddToHand, false).Single() == razen,
            "Recover the offered Razen");
        f.Duel.RemoveCard(CardLocation.Grave, razen, 0, razen.Sequence);
        f.Duel.AddCard(CardLocation.Hand, razen, 0, 0, 0, razen.Id);
        f.AI.OnChainSolved(1);
        f.End();
        if (fourthAttack)
        {
            Check(f.Offer(snow, 0) < 0 && !f.AI.HaveSelectedCards(), "Two colors cannot clear the attackers yet");
            f.Duel.Turn++;
            f.Duel.Player = 1;
            f.AI.OnNewTurn();
            f.AI.OnNewPhase();
            Check(f.Offer(rock, offsets) == Array.IndexOf(offsets, 1),
                "Use the next turn's Rock to complete Snow Devil before spending Razen");
            f.Begin(rock, Id.Rock * 16 + 1);
            f.Duel.SolvingChainIndex = 1;
            Check(f.AI.OnSelectCard(new[] { fallen }, 1, 1, HintMsg.AddToHand, false).Single() == fallen,
                "Recover the fourth attack's lost defender");
            f.Duel.RemoveCard(CardLocation.Grave, fallen, 0, fallen.Sequence);
            f.Duel.AddCard(CardLocation.Hand, fallen, 0, 0, 0, fallen.Id);
            f.AI.OnChainSolved(1);
            f.End();
        }
        Check(f.Offer(snow, 0) == 0, "Answer the three remaining attackers with Snow Devil");
        var reveals = f.Duel.Fields[0].Hand.Where(c => c.IsMonster()).ToList();
        var pick = f.AI.OnSelectCard(reveals, 1, 3, HintMsg.Confirm, false);
        Check(pick.Count == 3 && pick.Select(c => c.Attribute).Distinct().Count() == 3 && pick.All(reveals.Contains),
            "Reveal the held color, searched fighter and returned Razen");
    }

    private static void SnowFollowUp(int afterFirstDamage, int expected, bool reverse, bool spareDark = false,
        bool singleBlocker = false)
    {
        var f = spareDark ? new Fixture(Id.Borger, Id.Caesar, Id.HarpiesFeatherDuster, Id.Crow)
            : new Fixture(Id.Borger, Id.Caesar, Id.HarpiesFeatherDuster);
        f.Duel.MainPhase = new MainPhase { CanBattlePhase = true, CanEndPhase = true };
        f.Duel.Fields[0].LifePoints = 1500;
        f.Duel.Fields[1].LifePoints = afterFirstDamage + 400;
        int count = singleBlocker ? 1 : 3;
        for (int i = 0; i < count; i++)
            f.Put(singleBlocker ? 5053103 : 89631139, CardLocation.MonsterZone, i, 1);
        ClientCard razen = f.Put(Id.Razen, CardLocation.MonsterZone);
        f.Begin(razen, Id.Razen * 16);
        f.Duel.SolvingChainIndex = 1;
        f.AI.OnChainSolved(1);
        f.End();
        f.Duel.RemoveCard(CardLocation.MonsterZone, razen, 0, razen.Sequence);
        f.Duel.AddCard(CardLocation.Grave, razen, 0, 0, 0, razen.Id);
        f.Begin(f.Put(Id.Rock, CardLocation.MonsterZone, 5), Id.Rock * 16 + 1);
        f.Duel.SolvingChainIndex = 1;
        f.Duel.RemoveCard(CardLocation.Grave, razen, 0, razen.Sequence);
        f.Duel.AddCard(CardLocation.Hand, razen, 0, 0, 0, razen.Id);
        f.AI.OnChainSolved(1);
        f.End();

        ClientCard snow = f.Put(Id.Snow, CardLocation.SpellZone);
        snow.Position = (int)CardPosition.FaceDownDefence;
        Check(f.Offer(snow, 0) == 0, "Take Snow Devil's three-color board clear");
        snow.Position = (int)CardPosition.FaceUpAttack;
        f.Begin(snow, Id.Snow * 16);
        var hand = new[] { razen, f.InHand(Id.Caesar), f.InHand(Id.Borger) };
        if (reverse) Array.Reverse(hand);
        var remaining = hand.ToList();
        if (spareDark) remaining.Add(f.InHand(Id.Crow));
        for (int i = 0; i < 3; i++)
        {
            var reveal = f.AI.OnSelectCard(remaining, i == 0 ? 1 : 0, 1, HintMsg.Confirm, i > 0);
            Check(reveal.Count == 1 && remaining.Remove(reveal[0]), "Confirm each of the three colors exactly once");
            remaining.RemoveAll(c => c.Attribute == reveal[0].Attribute);
        }
        f.Duel.SolvingChainIndex = 1;
        f.Duel.Fields[1].LifePoints -= 400;
        Check(f.AI.OnSelectYesNo(Id.Snow * 16 + 1), "Accept the summon after 400 damage");
        var summon = f.AI.OnSelectCard(hand, 1, 1, HintMsg.SpSummon, false);
        Check(summon.Single() == f.InHand(expected), "Summon " + f.InHand(expected).Name
            + " at " + afterFirstDamage + " LP instead of reusing spent Razen");
        var positions = new[] { CardPosition.FaceUpDefence, CardPosition.FaceUpAttack };
        Check(f.AI.OnSelectPosition(expected, positions) == CardPosition.FaceUpAttack,
            "Keep the summoned fighter ready to attack after the wipe");
        if (!singleBlocker && (!spareDark || expected != Id.Borger)) return;
        ClientCard fighter = summon.Single();
        f.Duel.RemoveCard(CardLocation.Hand, fighter, 0, fighter.Sequence);
        f.Duel.AddCard(CardLocation.MonsterZone, fighter, 0, 0, (int)CardPosition.FaceUpAttack, fighter.Id);
        f.AI.OnMove(fighter, 0, (int)CardLocation.Hand, 0, (int)CardLocation.MonsterZone);
        f.Duel.Fields[1].LifePoints -= 1400;
        bool wipe = !singleBlocker || f.Duel.Fields[1].LifePoints <= (expected == Id.Borger ? 4000 : 3000);
        Check(f.AI.OnSelectYesNo(Id.Snow * 16 + 2) == wipe,
            "Spend Rock on one Battle Ox only when clearing it enables a finishing attack");
        if (!wipe) return;
        for (int i = 0; i < count; i++)
        {
            ClientCard enemy = f.Duel.Fields[1].MonsterZone[i];
            f.Duel.RemoveCard(CardLocation.MonsterZone, enemy, 1, i);
            f.Duel.AddCard(CardLocation.Grave, enemy, 1, i, 0, enemy.Id);
        }
        ClientCard rock = f.Duel.Fields[0].MonsterZone[5];
        f.Duel.RemoveCard(CardLocation.MonsterZone, rock, 0, 5);
        f.Duel.AddCard(CardLocation.Grave, rock, 0, 0, 0, rock.Id);
        f.AI.OnChainSolved(1);
        f.End();
        f.Duel.RemoveCard(CardLocation.SpellZone, snow, 0, 0);
        f.Duel.AddCard(CardLocation.Grave, snow, 0, 1, 0, snow.Id);
        if (expected == Id.Borger) BorgerFinish(f, fighter, reverse, true);
        else Check(f.AI.OnSelectIdleCmd(f.Duel.MainPhase).Action == Action.ToBattlePhase,
            "Finish with Caesar's direct attack after the wipe");
    }

    private static void BorgerFinish(Fixture f, ClientCard borger, bool reverse, bool lethal)
    {
        var menu = f.Duel.MainPhase;
        int[] offsets = reverse ? new[] { 1, 2 } : new[] { 2, 1 };
        foreach (int offset in offsets)
        {
            menu.ActivableCards.Add(borger);
            menu.ActivableIndexes.Add(menu.ActivableIndexes.Count);
            menu.ActivableDescs.Add(Id.Borger * 16 + offset);
        }
        MainPhaseAction play = f.AI.OnSelectIdleCmd(menu);
        Check(play.Action == Action.Activate && offsets[play.Index] == (lethal ? 2 : 1),
            "Prefer 1500 damage to a live DARK draw only with a finishing attack at " + f.Duel.Fields[1].LifePoints);
        if (!lethal) return;
        var colors = new[] { f.InHand(Id.Caesar), f.InHand(Id.Razen) };
        var cost = f.AI.OnSelectCard(colors, 2, 2, HintMsg.Confirm, false);
        Check(cost.Count == 2 && colors.All(cost.Contains), "Keep EARTH and FIRE for the finishing burn");
        f.Begin(borger, Id.Borger * 16 + 2);
        f.Duel.SolvingChainIndex = 1;
        f.Duel.Fields[1].LifePoints -= 1500;
        f.AI.OnChainSolved(1);
        f.End();
        menu = f.Duel.MainPhase = new MainPhase { CanBattlePhase = true, CanEndPhase = true };
        Check(f.AI.OnSelectIdleCmd(menu).Action == Action.ToBattlePhase && borger.Attack >= f.Duel.Fields[1].LifePoints,
            "Take the direct attack after Borger's 1500 damage");
    }

    private static void BorgerFinishGuard(bool reverse, bool battle, bool blocker, bool spent, int life,
        bool swords = false)
    {
        var f = new Fixture(Id.Razen, Id.Caesar, Id.Crow);
        f.Duel.MainPhase = new MainPhase { CanBattlePhase = battle, CanEndPhase = true };
        f.Duel.Fields[1].LifePoints = life;
        ClientCard borger = f.Put(Id.Borger, CardLocation.MonsterZone);
        borger.Attacked = spent;
        if (blocker) f.Put(Chixiao, CardLocation.MonsterZone, 2, 1);
        if (swords) f.Put(72302403, CardLocation.SpellZone, 1, 1);
        BorgerFinish(f, borger, reverse, false);
    }

    private static void ClearValley(bool negated, bool reverse)
    {
        var f = new Fixture(Id.HarpiesFeatherDuster, Id.Razen);
        f.Duel.Fields[0].LifePoints = 2000;
        for (int i = 0; i < 3; i++)
            f.Put(89631139, CardLocation.MonsterZone, i, 1);
        ClientCard valley = f.Put(47355498, CardLocation.SpellZone, 5, 1);
        ClientCard target = f.Put(Id.Borger, CardLocation.Grave);
        ClientCard spell = f.Put(Id.Continue, CardLocation.SpellZone, 1);
        spell.Position = (int)CardPosition.FaceDownDefence;
        f.Put(Id.Snow, CardLocation.SpellZone, 2).Position = (int)CardPosition.FaceDownDefence;
        ClientCard duster = f.InHand(Id.HarpiesFeatherDuster);
        var menu = f.Duel.MainPhase = new MainPhase { CanBattlePhase = true, CanEndPhase = true };
        menu.SummonableCards.Add(f.InHand(Id.Razen));
        foreach (var card in reverse ? new[] { spell, duster } : new[] { duster, spell })
        {
            menu.ActivableIndexes.Add(menu.ActivableCards.Count);
            menu.ActivableCards.Add(card);
            menu.ActivableDescs.Add(0);
        }
        MainPhaseAction play = f.AI.OnSelectIdleCmd(menu);
        Check(play.Action == Action.Activate && menu.ActivableCards[play.Index] == duster,
            "Clear the lone Necrovalley before paying Continue or summoning Razen");
        f.StartSpell(duster);
        f.Begin(duster);
        f.Duel.SolvingChainIndex = 1;
        if (negated)
            f.Duel.NegatedChainIndexList.Add(1);
        else
        {
            f.Duel.RemoveCard(CardLocation.SpellZone, valley, 1, 5);
            f.Duel.AddCard(CardLocation.Grave, valley, 1, 0, (int)CardPosition.FaceUpAttack, valley.Id);
            f.AI.OnMove(valley, 1, (int)CardLocation.SpellZone, 1, (int)CardLocation.Grave);
        }
        f.AI.OnChainSolved(1);
        f.End();
        f.Duel.RemoveCard(CardLocation.SpellZone, duster, 0, 0);
        f.Duel.AddCard(CardLocation.Grave, duster, 0, 0, (int)CardPosition.FaceUpAttack, duster.Id);
        f.AI.OnMove(duster, 0, (int)CardLocation.SpellZone, 0, (int)CardLocation.Grave);
        if (negated)
        {
            Check(f.Offer(spell, 0) < 0 && !f.AI.HaveSelectedCards(), "A stopped Duster leaves Necrovalley active");
            return;
        }
        Check(f.Offer(spell, 0) == 0, "Use Continue after the graveyard unlocks");
        spell.Position = (int)CardPosition.FaceUpAttack;
        f.Begin(spell);
        f.Duel.Fields[0].LifePoints -= 500;
        Check(f.AI.OnSelectCard(new[] { target }, 1, 1, HintMsg.Target, false).Single() == target,
            "Choose Borger as the missing DARK reveal");
        f.Duel.CurrentChainInfo[0].Targets.Add(target);
        f.Duel.SolvingChainIndex = 1;
        int[] options = reverse ? new[] { 1152, 1190 } : new[] { 1190, 1152 };
        Check(options[f.AI.OnSelectOption(options)] == 1190,
            "Take Borger to hand with Razen observed, the normal summon available and Snow Devil set");
    }

    private static void DusterControls()
    {
        var f = new Fixture(Id.HarpiesFeatherDuster);
        f.Put(47355498, CardLocation.SpellZone, 5, 1);
        Check(f.Open(Id.HarpiesFeatherDuster).Action == Action.ToEndPhase,
            "Keep Duster when no graveyard play depends on clearing a lone field spell");
        f.Duel.AddCard(CardLocation.SpellZone, 0, 1, 1, (int)CardPosition.FaceDownDefence);
        Check(f.Open(Id.HarpiesFeatherDuster).Action == Action.Activate,
            "The usual two-card Duster remains available");
    }

    private static void GraveLock(bool active, bool hidden, bool reverse)
    {
        var f = new Fixture(Id.Mad);
        if (hidden)
            f.Duel.AddCard(CardLocation.SpellZone, 0, 1, 5, (int)CardPosition.FaceDownDefence);
        else
        {
            ClientCard valley = f.Put(47355498, CardLocation.SpellZone, 5, 1); // Necrovalley
            if (!active) typeof(ClientCard).GetProperty("Disabled").SetValue(valley, 1);
        }
        ClientCard rock = f.Put(Id.Rock, CardLocation.MonsterZone, 5);
        f.Put(Id.Razen, CardLocation.Grave);
        ClientCard spell = f.Put(Id.Continue, CardLocation.SpellZone);
        spell.Position = (int)CardPosition.FaceDownDefence;
        Check((f.Offer(spell, 0) == 0) == !active, "Do not spend Continue's 500 LP under a live Necrovalley");
        if (!active) return;
        Check(!f.AI.HaveSelectedCards(), "Declining Continue must leave no graveyard selection");
        int[] offsets = reverse ? new[] { 0, 1 } : new[] { 1, 0 };
        Check(f.Offer(rock, offsets) == Array.IndexOf(offsets, 0),
            "Use Rock's hand summon instead of a negated recovery");
        f.Begin(rock, Id.Rock * 16);
        f.Duel.SolvingChainIndex = 1;
        ClientCard mad = f.InHand(Id.Mad);
        Check(f.AI.OnSelectCard(new[] { mad }, 1, 1, HintMsg.SpSummon, false).Single() == mad,
            "Necrovalley does not prevent summoning Mad Love from the hand");
    }

    private static void SnowReveals(bool costFirst)
    {
        var f = new Fixture(Id.AshBlossomJoyousSpring, Id.Crow, Id.MaxxC);
        f.Duel.Turn++;
        f.Duel.Player = 1;
        f.Duel.Fields[1].LifePoints = 1800;
        f.AI.OnNewTurn();
        f.AI.OnNewPhase();
        ClientCard snow = f.Put(Id.Snow, CardLocation.SpellZone);
        Check(f.Offer(snow, 0) == 0, "Take Snow Devil's three-attribute finish at 1800 life points");
        if (!costFirst) f.Begin(snow);
        var candidates = f.Duel.Fields[0].Hand.ToList();
        for (int i = 0; i < 3; i++)
        {
            // The Lua subgroup selection offers an optional stop after the first reveal.
            var pick = f.AI.OnSelectCard(candidates, i == 0 ? 1 : 0, 1, HintMsg.Confirm, i > 0);
            Check(pick.Count == 1 && candidates.Remove(pick[0]), "Continue the Snow Devil reveal through attribute " + (i + 1));
        }
        Check(!f.AI.HaveSelectedCards(), "Snow Devil does not queue an extra reveal");
        f = new Fixture(Id.Razen, Id.AshBlossomJoyousSpring, Id.Crow);
        f.Duel.Fields[1].LifePoints = 1800;
        snow = f.Put(Id.Snow, CardLocation.SpellZone);
        Check(f.Offer(snow, 0) < 0, "Two FIRE monsters cannot supply three distinct Snow Devil attributes");
    }

    private static Fixture SnowBattle(int life, params int[] hand)
    {
        var f = new Fixture(hand);
        f.Duel.Turn = 11;
        f.Duel.Player = 1;
        f.Duel.Phase = DuelPhase.BattleStart;
        f.Duel.Fields[0].LifePoints = life;
        f.AI.OnNewTurn();
        f.AI.OnNewPhase();
        f.Put(Id.Snow, CardLocation.SpellZone, 2).Position = (int)CardPosition.FaceDownDefence;
        return f;
    }

    private static bool OfferSnow(Fixture f, ClientCard attacker)
    {
        f.Duel.Fields[1].BattlingMonster = attacker;
        f.Duel.Fields[0].UnderAttack = attacker != null;
        return f.AI.OnSelectChain(new[] { f.Duel.Fields[0].SpellZone[2] }, new[] { Id.Snow * 16 },
            new[] { false }, attacker == null ? 8 : 0x1000000) == 0;
    }

    private static void SnowDefense(bool negated, bool twoAttributes)
    {
        int fighter = twoAttributes ? Id.Borger : Id.Caesar;
        var f = twoAttributes ? SnowBattle(100, fighter, Id.AshBlossomJoyousSpring) : SnowBattle(2800, fighter);
        ClientCard attacker = f.Put(Chixiao, CardLocation.MonsterZone, 2, 1);
        ClientCard baronne = negated ? f.Put(Baronne, CardLocation.MonsterZone, 1, 1) : null;
        Check(!OfferSnow(f, null), "Wait for an actual attack before spending a partial Snow Devil");
        Check(OfferSnow(f, attacker), "Answer a lethal direct attack with a live Snow Devil summon");
        ClientCard snow = f.Duel.Fields[0].SpellZone[2];
        snow.Position = (int)CardPosition.FaceUpAttack;
        var choices = f.Duel.Fields[0].Hand.ToList();
        int count = choices.Count;
        for (int i = 0; i < count; i++)
        {
            var reveal = f.AI.OnSelectCard(choices, i == 0 ? 1 : 0, 1, HintMsg.Confirm, i != 0);
            Check(reveal.Count == 1 && choices.Remove(reveal[0]), "Pay each distinct reveal from the offered hand");
        }
        f.Begin(snow, Id.Snow * 16);
        ClientCard held = f.InHand(fighter);
        var positions = new[] { CardPosition.FaceUpAttack, CardPosition.FaceUpDefence };
        if (negated)
        {
            f.OpponentLink(baronne);
            f.Duel.NegatedChainIndexList.Add(1);
            f.Duel.SolvingChainIndex = 2;
            f.AI.OnChainSolved(2);
        }
        f.Duel.SolvingChainIndex = 1;
        if (!negated)
        {
            f.Duel.Fields[1].LifePoints -= 400;
            Check(f.AI.OnSelectYesNo(Id.Snow * 16 + 1), "Accept the optional summon after Snow Devil inflicts damage");
            var summon = f.AI.OnSelectCard(new[] { held }, 1, 1, HintMsg.SpSummon, false);
            Check(summon.Single() == held, "Use the offered fighter after revealing it");
            Check(f.AI.OnSelectPosition(fighter, positions) == CardPosition.FaceUpDefence,
                "Summon the defender in face-up defense against Chixiao");
        }
        f.AI.OnChainSolved(1);
        f.End();
        Check(!f.AI.HaveSelectedCards() && !f.AI.HaveSelectedPosition(),
            "Clear defensive prompts after resolution or negation");
        Check(f.AI.OnSelectPosition(fighter, positions) == CardPosition.FaceUpAttack,
            "Do not carry the emergency position into another summon");
    }

    private static void CaesarReplay(int attackerId, bool stronger, bool canAttack, bool reverse, int modifier = 0)
    {
        var f = SnowBattle(modifier != 0 ? 800 : 2000, Id.Caesar);
        ClientCard attacker = f.Put(attackerId, CardLocation.MonsterZone, 2, 1);
        if (modifier != 0)
            f.Put(modifier, CardLocation.SpellZone, modifier == 71645242 ? 5 : 1, 1);
        if (stronger)
            f.Put(23995346, CardLocation.MonsterZone, 1, 1); // Blue-Eyes Ultimate Dragon
        Check(OfferSnow(f, attacker), "Use Snow Devil against an otherwise lethal direct attack");
        ClientCard snow = f.Duel.Fields[0].SpellZone[2];
        snow.Position = (int)CardPosition.FaceUpAttack;
        ClientCard caesar = f.InHand(Id.Caesar);
        Check(f.AI.OnSelectCard(new[] { caesar }, 1, 1, HintMsg.Confirm, false).Single() == caesar,
            "Reveal Caesar as the only EARTH");
        f.Begin(snow, Id.Snow * 16);
        f.Duel.SolvingChainIndex = 1;
        f.Duel.Fields[1].LifePoints -= 400;
        Check(f.AI.OnSelectYesNo(Id.Snow * 16 + 1)
            && f.AI.OnSelectCard(new[] { caesar }, 1, 1, HintMsg.SpSummon, false).Single() == caesar,
            "Bring Caesar out before the attack replay");
        var positions = canAttack ? new[] { CardPosition.FaceUpAttack, CardPosition.FaceUpDefence }
            : new[] { CardPosition.FaceUpDefence };
        if (reverse) Array.Reverse(positions);
        bool trade = attackerId == 89631139 && !stronger && canAttack && modifier == 0;
        Check(f.AI.OnSelectPosition(Id.Caesar, positions)
            == (trade ? CardPosition.FaceUpAttack : CardPosition.FaceUpDefence),
            "Trade with an equal Blue-Eyes only when safe and offered against " + attacker.Name);
        f.AI.OnChainSolved(1);
        f.End();
    }

    private static void SnowGuards()
    {
        var safe = SnowBattle(2801, Id.Borger, Id.AshBlossomJoyousSpring);
        safe.Put(Baronne, CardLocation.MonsterZone, 1, 1);
        Check(!OfferSnow(safe, safe.Put(Chixiao, CardLocation.MonsterZone, 2, 1)),
            "Another visible attacker might have already attacked");
        var spent = SnowBattle(5400, Id.Caesar, Id.MaxxC);
        spent.Put(15291624, CardLocation.MonsterZone, 2, 1); // Thunder Dragon Colossus
        Check(!OfferSnow(spent, spent.Put(70636044, CardLocation.MonsterZone, 1, 1)),
            "Do not add the Colossus attack that already left 5400 LP to Varudras's 3000");
        var stranded = SnowBattle(100, Id.Crow, Id.AshBlossomJoyousSpring);
        Check(!OfferSnow(stranded, stranded.Put(Chixiao, CardLocation.MonsterZone, 2, 1)),
            "Two reveal attributes alone cannot put a blocker on the field");
        var guarded = SnowBattle(100, Id.Borger);
        guarded.Duel.Fields[0].BattlingMonster = guarded.Put(Id.Razen, CardLocation.MonsterZone);
        Check(!OfferSnow(guarded, guarded.Put(Chixiao, CardLocation.MonsterZone, 2, 1)),
            "Do not spend a partial Snow Devil as if an attack on Razen were direct");
        foreach (int id in new[] { RoyalDecree, Emptiness, Dyna, Wombat })
        {
            var f = SnowBattle(100, Id.Borger);
            ClientCard attacker = f.Put(Chixiao, CardLocation.MonsterZone, 2, 1);
            var zone = id == RoyalDecree || id == Emptiness ? CardLocation.SpellZone : CardLocation.MonsterZone;
            ClientCard blocker = f.Put(id, zone, 1, 1);
            Check(!OfferSnow(f, attacker), "Hold Snow Devil when its emergency summon is blocked by " + blocker.Name);
            typeof(ClientCard).GetProperty("Disabled").SetValue(blocker, 1);
            Check(OfferSnow(f, attacker), "Ignore a disabled " + blocker.Name + " when defending a direct attack");
        }
    }

    private static void Columns()
    {
        var f = new Fixture(Id.Crow, Id.AshBlossomJoyousSpring, Id.MaxxC);
        f.Put(Id.Borger, CardLocation.MonsterZone, 0, 1);
        f.Put(Id.CalledByTheGrave, CardLocation.SpellZone, 4, 1);
        Check(f.AI.OnSelectPlace(Id.Razen, 1, 0x1fu) == 0x10u, "Place Razen opposite the visible monster");
        Check(f.AI.OnSelectPlace(Id.Pantera, 1, 0x1fu) == 1u, "Place Pantera opposite the revealed back row");
        Check(f.AI.OnSelectPlace(Id.Razen, 1, 2u) == 2u, "Respect the only offered monster zone");
    }

    private static void RazenColumns(int enemySlot, int column, int ownExtraSlot)
    {
        var f = new Fixture(Id.Crow, Id.AshBlossomJoyousSpring);
        f.Put(enemySlot >= 5 ? Id.Rock : Id.Borger, CardLocation.MonsterZone, enemySlot, 1);
        Check(f.AI.OnSelectPlace(Id.Razen, 1, 0x1fu) == (1u << column),
            "Align Razen with the monster in opposing slot " + enemySlot);
        ClientCard razen = f.Put(Id.Razen, CardLocation.MonsterZone, column);
        Check(f.Offer(razen, 2) == 0, "Take the aligned FIRE and DARK effect against opposing slot " + enemySlot);
        if (enemySlot >= 5) return;
        // Test a friendly Link above the target column with the opposing monster in a main zone.
        var blocked = new Fixture(Id.Crow, Id.AshBlossomJoyousSpring);
        blocked.Put(Id.Borger, CardLocation.MonsterZone, enemySlot, 1);
        blocked.Put(Id.Rock, CardLocation.MonsterZone, ownExtraSlot);
        Check(blocked.AI.OnSelectPlace(Id.Razen, 1, 0x1fu) != (1u << column),
            "Avoid a column shared with our own Extra Monster Zone");
        razen = blocked.Put(Id.Razen, CardLocation.MonsterZone, column);
        Check(blocked.Offer(razen, 2) < 0, "Hold the destruction effect when it would remove our own Rock");
    }

    private static void RazenReveal(bool reverse, bool shared)
    {
        var f = new Fixture(Id.Jiao, Id.Crow, Id.AshBlossomJoyousSpring);
        ClientCard razen = f.Put(Id.Razen, CardLocation.MonsterZone, 1);
        f.Put(Chixiao, CardLocation.MonsterZone, 3, 1);
        if (shared) f.Put(Id.Rock, CardLocation.MonsterZone, 5);
        int[] offsets = reverse ? new[] { 2, 1 } : new[] { 1, 2 };
        int expected = shared ? 1 : 2;
        Check(f.Offer(razen, offsets) == Array.IndexOf(offsets, expected),
            "Enable Jiaolong without destroying Rock, but clear an unshared enemy column");
    }

    private static void RazenBackRow(bool maxx)
    {
        // Route 01 after searching Jiaolong. No opposing monster shares Razen's column.
        var f = new Fixture(Id.Jiao, Id.Crow, Id.AshBlossomJoyousSpring, Id.InfiniteImpermanence, Id.CalledByTheGrave);
        f.Duel.AddCard(CardLocation.SpellZone, 0, 1, 0, (int)CardPosition.FaceDownDefence);
        ClientCard razen = f.Put(Id.Razen, CardLocation.MonsterZone, 1);
        if (maxx)
        {
            f.OpponentLink(f.Put(Id.MaxxC, CardLocation.Grave, player: 1));
            f.Duel.SolvingChainIndex = 1;
            f.AI.OnChainSolved(1);
            f.End();
            Check(f.Offer(razen, 1) < 0 && !f.AI.HaveSelectedCards(), "Hold the extension under Maxx C");
            f.Duel.Turn += 2;
            f.AI.OnNewTurn();
            f.AI.OnNewPhase();
        }
        Check(f.Offer(razen, 1) == 0, "A DARK in hand and opposing back row do not make a column target");
        var fires = new[] { f.InHand(Id.Jiao), f.InHand(Id.AshBlossomJoyousSpring) };
        Check(fires.Contains(f.AI.OnSelectCard(fires, 1, 1, HintMsg.Confirm, false).Single()),
            "Use one offered FIRE for Razen's protection");
        f.Begin(razen, Id.Razen * 16 + 1);
        f.Duel.SolvingChainIndex = 1;
        f.AI.OnChainSolved(1);
        f.End();
        Check(f.Offer(f.InHand(Id.Jiao), 0) == 0 && !f.AI.HaveSelectedCards(),
            "Continue with the offered Jiaolong hand trigger after the reveal");
    }

    private static void SueColumns()
    {
        var f = new Fixture(Id.Sue, Id.Mad, Id.AshBlossomJoyousSpring);
        f.Duel.Turn++;
        f.Duel.Player = 1;
        f.AI.OnNewTurn();
        f.AI.OnNewPhase();
        f.Put(Id.Borger, CardLocation.MonsterZone, 2, 1);
        uint place = f.AI.OnSelectPlace(Id.Sue, 1, 0x1fu);
        Check((place & 0x1bu) != 0 && (place & 4u) == 0,
            "Leave the opposing monster's column open for Sue's FIRE and DARK recruit");
        Check(f.AI.OnSelectPlace(Id.Razen, 1, 0x1fu & ~place) == 4u,
            "Place the recruited Razen in the reserved column");
        f.Put(Id.Pantera, CardLocation.MonsterZone, 0);
        f.Put(Id.Jiao, CardLocation.MonsterZone, 1);
        f.Put(Id.Borger, CardLocation.MonsterZone, 3);
        Check(f.AI.OnSelectPlace(Id.Sue, 1, 0x14u) == 0x10u,
            "Use the only other offered column on a crowded board");
        f.Put(Id.Caesar, CardLocation.MonsterZone, 4);
        Check(f.AI.OnSelectPlace(Id.Sue, 1, 4u) == 4u,
            "Use the last offered zone when no column can be reserved");
    }

    private static void MixedResponses(bool reverse)
    {
        var f = new Fixture(Id.Sue, Id.Caesar, Id.Razen);
        ClientCard mad = f.Put(Id.Mad, CardLocation.MonsterZone, 0);
        ClientCard razen = f.Put(Id.Razen, CardLocation.MonsterZone, 1);
        ClientCard sue = f.InHand(Id.Sue);
        ClientCard caesar = f.InHand(Id.Caesar);
        f.OpponentLink(f.Put(Id.InfiniteImpermanence, CardLocation.SpellZone, player: 1), razen);
        var offers = reverse ? new[] { caesar, sue } : new[] { sue, caesar };
        int index = f.AI.OnSelectChain(offers, offers.Select(c => c.Id * 16).ToArray(), new bool[2]);
        Check(index >= 0 && offers[index] == caesar, "Protect the targeted starter with Caesar before extending with Sue");
        var target = f.AI.OnSelectCard(new[] { mad, razen }, 1, 1, HintMsg.ReturnToHand, false);
        Check(target.Single() == razen && !f.AI.HaveSelectedCards(), "Return the exact Imperm target and clear the pending tag");
    }

    private static void OpponentTurn()
    {
        var draw = new Fixture(Id.Razen, Id.Crow);
        draw.Duel.Turn++;
        draw.Duel.Player = 1;
        draw.Duel.Phase = DuelPhase.Draw;
        draw.AI.OnNewTurn();
        draw.AI.OnNewPhase();
        ClientCard sue = draw.Put(Id.Sue, CardLocation.MonsterZone);
        Check(draw.Offer(sue, 2) < 0, "Hold the FIRE and DARK recruit during the opposing Draw Phase");

        var main = new Fixture(Id.Razen, Id.Crow, Id.MaxxC);
        main.Duel.Turn++;
        main.Duel.Player = 1;
        main.AI.OnNewTurn();
        main.AI.OnNewPhase();
        sue = main.Put(Id.Sue, CardLocation.MonsterZone);
        main.Put(Id.Caesar, CardLocation.MonsterZone, 0, 1);
        Check(main.Offer(sue, 2, 1) == 1, "Use EARTH and DARK to take control of a visible threat before recruiting");

        foreach (int id in new[] { Id.Borger, Id.Caesar })
        {
            var quiet = new Fixture(id);
            quiet.Put(Id.Mad, CardLocation.MonsterZone);
            quiet.OpponentLink(quiet.Put(Id.MaxxC, CardLocation.Grave, player: 1));
            Check(quiet.Offer(quiet.InHand(id), 0) < 0 && !quiet.AI.HaveSelectedCards(),
                "Keep the tag against an untargeted draw effect with " + quiet.InHand(id).Name);
        }
    }

    private static void MadLink(int life, int interruption, bool reverse = false)
    {
        // Route 04, Main Phase 1 going second. Mad Love already searched Start, which found Razen.
        var f = new Fixture(Id.Razen, Id.Crow, Id.InfiniteImpermanence, Id.CalledByTheGrave, Id.HarpiesFeatherDuster);
        f.Duel.Turn = 2;
        f.Duel.Fields[1].LifePoints = life;
        f.AI.OnNewTurn();
        f.AI.OnNewPhase();
        f.Duel.LastSummonPlayer = 0;
        f.AI.OnSummoning();
        ClientCard mad = f.Put(Id.Mad, CardLocation.MonsterZone);
        f.Begin(mad, Id.Mad * 16);
        f.Duel.SolvingChainIndex = 1;
        f.AI.OnChainSolved(1);
        f.End();
        ClientCard start = f.Put(Id.Start, CardLocation.SpellZone, 5);
        f.Begin(start, Id.Start * 16);
        f.Duel.CurrentChainInfo[0].Targets.Add(mad);
        f.Duel.SolvingChainIndex = 1;
        f.AI.OnChainSolved(1);
        f.End();
        if (interruption == Id.Rock)
        {
            ClientCard earlier = f.Put(Id.Rock, CardLocation.MonsterZone, 5);
            f.Begin(earlier, Id.Rock * 16 + 1);
            f.Duel.SolvingChainIndex = 1;
            f.AI.OnChainSolved(1);
            f.End();
            f.Duel.RemoveCard(CardLocation.MonsterZone, earlier, 0, 5);
            f.Duel.AddCard(CardLocation.Grave, earlier, 0, 0, 0, earlier.Id);
        }
        else if (interruption != 0)
        {
            f.OpponentLink(f.Put(interruption, CardLocation.Grave, player: 1));
            f.Duel.SolvingChainIndex = 1;
            f.AI.OnChainSolved(1);
            f.End();
        }

        var menu = f.Duel.MainPhase = new MainPhase { CanBattlePhase = true, CanEndPhase = true };
        var rock = f.Duel.Fields[0].ExtraDeck.First(c => c.Id == Id.Rock);
        rock.ActionIndex[(int)Action.SpSummon] = 0;
        menu.SpecialSummonableCards.Add(rock);
        MainPhaseAction play = f.AI.OnSelectIdleCmd(menu);
        if (life <= mad.Attack || interruption != 0)
        {
            Check(play.Action == Action.ToBattlePhase, "Retain Mad Love for immediate lethal or a blocked Rock line " + interruption);
            return;
        }
        Check(play.Action == Action.SpSummon && play.Index == 0, "Link spent Mad Love to convert 1200 into 2500");
        Check(f.AI.OnSelectCard(new[] { mad }, 1, 1, HintMsg.LinkMaterial, false).Single() == mad, "Use Mad Love for Rock");
        f.Duel.RemoveCard(CardLocation.MonsterZone, mad, 0, 0);
        f.Duel.AddCard(CardLocation.Grave, mad, 0, 0, 0, mad.Id);
        f.Duel.RemoveCard(CardLocation.Extra, rock, 0, rock.Sequence);
        f.Duel.AddCard(CardLocation.MonsterZone, rock, 0, 5, (int)CardPosition.FaceUpAttack, rock.Id);
        int[] offsets = reverse ? new[] { 1, 0 } : new[] { 0, 1 };
        Check(f.Offer(rock, offsets) == Array.IndexOf(offsets, 0), "Summon Razen instead of recovering Mad Love");
        f.Begin(rock, Id.Rock * 16);
        f.Duel.SolvingChainIndex = 1;
        ClientCard razen = f.InHand(Id.Razen);
        Check(f.AI.OnSelectCard(new[] { razen }, 1, 1, HintMsg.SpSummon, false).Single() == razen, "Use the offered Razen");
        f.Duel.RemoveCard(CardLocation.Hand, razen, 0, razen.Sequence);
        f.Duel.AddCard(CardLocation.MonsterZone, razen, 0, 0, (int)CardPosition.FaceUpAttack, razen.Id);
        f.AI.OnChainSolved(1);
        f.End();
        Check(f.Offer(razen, 0) == 0, "Use Razen's search");
        f.Begin(razen, Id.Razen * 16);
        f.Duel.SolvingChainIndex = 1;
        var search = new[] { Id.Sue, Id.Borger, Id.Jiao }
            .Select((id, i) => new ClientCard(id, CardLocation.Deck, i, 0) { Controller = 0 }).ToArray();
        Check(f.AI.OnSelectCard(search, 1, 1, HintMsg.AddToHand, false).Single() == search[1], "Find Borger for the switch");
        ClientCard borger = f.Put(Id.Borger, CardLocation.Hand);
        f.AI.OnChainSolved(1);
        f.End();
        Check(f.Offer(borger, 0) == 0 && f.AI.OnSelectCard(new[] { razen }, 1, 1, HintMsg.ReturnToHand, false).Single() == razen,
            "Switch Razen for Borger with Crow still available");
        ResolveTag(f, borger, razen);
        menu = f.Duel.MainPhase = new MainPhase { CanBattlePhase = true, CanEndPhase = true };
        menu.ActivableCards.Add(borger);
        menu.ActivableIndexes.Add(0);
        menu.ActivableDescs.Add(Id.Borger * 16 + 1);
        Check(f.AI.OnSelectIdleCmd(menu).Action == Action.ToBattlePhase && borger.Attack >= life,
            "Take the direct finish ahead of an unnecessary draw");
    }

    private static void StartEndPhase(bool alreadySet)
    {
        var f = new Fixture();
        ClientCard field = f.Put(Id.Start, CardLocation.SpellZone, 5);
        f.Put(Id.Sue, CardLocation.MonsterZone);
        f.Put(Id.Jiao, CardLocation.MonsterZone, 1);
        if (alreadySet)
            f.Put(Id.Snow, CardLocation.SpellZone).Position = (int)CardPosition.FaceDownDefence;
        f.Duel.Phase = DuelPhase.End;
        f.AI.OnNewPhase();
        Check(f.AI.OnSelectEffectYn(field, -1) == !alreadySet, alreadySet
            ? "Decline the generic End Phase prompt with Snow Devil already set"
            : "Accept the generic Start prompt with two Vanquish Soul monsters and no Snow Devil");
    }

    private static void RestoreEarth()
    {
        var f = new Fixture(Id.AshBlossomJoyousSpring, Id.Razen, Id.Crow);
        f.Duel.Turn++;
        f.Duel.Player = 1;
        f.Duel.Phase = DuelPhase.Draw;
        f.AI.OnNewTurn();
        f.AI.OnNewPhase();
        ClientCard jiao = f.Put(Id.Jiao, CardLocation.MonsterZone);
        f.Put(Id.Sue, CardLocation.MonsterZone, 1);
        f.Put(Id.Snow, CardLocation.SpellZone).Position = (int)CardPosition.FaceDownDefence;
        Check(f.Offer(jiao, 2) == 0, "Take the Jiaolong search in the opposing Draw Phase");
        f.Begin(jiao, Id.Jiao * 16 + 2);
        var fire = new[] { f.InHand(Id.AshBlossomJoyousSpring), f.InHand(Id.Razen) };
        var reveal = f.AI.OnSelectCard(fire, 2, 2, HintMsg.Confirm, false);
        Check(reveal.Count == 2 && fire.All(reveal.Contains), "Reveal the two offered FIRE monsters for Jiaolong");
        f.Duel.SolvingChainIndex = 1;
        var choices = new[] { Id.Borger, Id.Sue, Id.Caesar }
            .Select((id, i) => new ClientCard(id, CardLocation.Deck, i, 0) { Controller = 0 }).ToArray();
        var pick = f.AI.OnSelectCard(choices, 1, 1, HintMsg.AddToHand, false);
        Check(pick.Single() == choices[2], "Recover EARTH for the set Snow Devil with Caesar while Sue is face-up");
        f.AI.OnChainSolved(1);
        f.End();
    }

    private static void StopAttack(int source, int offset, bool reverse, bool removed = false)
    {
        bool jiao = source == Id.Jiao;
        bool bounce = offset == 2;
        var f = jiao ? new Fixture(Id.Razen, Id.AshBlossomJoyousSpring)
            : bounce ? new Fixture(Id.Crow, Id.MaxxC) : new Fixture(Id.Crow);
        f.Duel.Turn++;
        f.Duel.Player = 1;
        f.Duel.Phase = DuelPhase.BattleStep;
        f.AI.OnNewTurn();
        f.AI.OnNewPhase();
        ClientCard defender = f.Put(source, CardLocation.MonsterZone);
        ClientCard attacker = f.Put(bounce ? Id.Borger : Chixiao, CardLocation.MonsterZone, 0, 1);
        ClientCard spent = f.Put(bounce ? Id.Caesar : Baronne, CardLocation.MonsterZone, 1, 1);
        spent.Attacked = true;
        f.Duel.Fields[0].BattlingMonster = defender;
        f.Duel.Fields[0].UnderAttack = true;
        f.Duel.Fields[1].BattlingMonster = attacker;
        f.Duel.Fields[0].LifePoints = attacker.Attack - defender.Attack;
        int[] offsets = jiao ? (reverse ? new[] { 1, 2 } : new[] { 2, 1 })
            : bounce ? new[] { 2, 1 } : new[] { 1 };
        Check(f.Offer(defender, offsets) == Array.IndexOf(offsets, offset),
            "Stop the lethal attack before searching with " + defender.Name);
        ClientCard[] reveals = jiao ? new[] { f.InHand(Id.Razen), f.InHand(Id.AshBlossomJoyousSpring) }
            : f.Duel.Fields[0].Hand.ToArray();
        var reveal = f.AI.OnSelectCard(reveals, offset, offset, HintMsg.Confirm, false);
        Check(reveal.Count == offset && reveal.All(reveals.Contains), "Pay the offered reveal for " + defender.Name);
        f.Begin(defender, source * 16 + offset);
        f.Duel.SolvingChainIndex = 1;
        if (removed)
            f.Duel.RemoveCard(CardLocation.MonsterZone, attacker, 1, attacker.Sequence);
        var options = removed ? new[] { spent } : reverse ? new[] { attacker, spent } : new[] { spent, attacker };
        int hint = jiao ? HintMsg.PosChange : bounce ? HintMsg.ReturnToHand : HintMsg.Faceup;
        Check(f.AI.OnSelectCard(options, 1, 1, hint, false).Single() == (removed ? spent : attacker),
            "Answer the actual attacker when offered, not the stronger spent monster, with " + defender.Name);
    }

    private static void MadReduction(bool reverse)
    {
        var f = new Fixture(Id.Crow, Id.MaxxC);
        f.Duel.Turn++;
        f.Duel.Player = 1;
        f.Duel.Phase = DuelPhase.BattleStep;
        f.AI.OnNewTurn();
        f.AI.OnNewPhase();
        ClientCard mad = f.Put(Id.Mad, CardLocation.MonsterZone);
        ClientCard attacker = f.Put(Baronne, CardLocation.MonsterZone, 0, 1);
        ClientCard spent = f.Put(Chixiao, CardLocation.MonsterZone, 1, 1);
        spent.Attacked = true;
        f.Duel.Fields[0].BattlingMonster = mad;
        f.Duel.Fields[0].UnderAttack = true;
        f.Duel.Fields[1].BattlingMonster = attacker;
        f.Duel.Fields[0].LifePoints = 1800;
        int[] offsets = reverse ? new[] { 1, 2 } : new[] { 2, 1 };
        Check(f.Offer(mad, offsets) == Array.IndexOf(offsets, 1),
            "Reduce Baronne's lethal attack by 500 when only Chixiao can be returned");
    }

    private static void PanteraBattle(bool defending, bool ownAttack, int power, bool protect, bool? reverse = null)
    {
        var f = new Fixture(Id.MaxxC, Id.Razen);
        f.Duel.Player = ownAttack ? 0 : 1;
        f.Duel.Phase = DuelPhase.BattleStep;
        f.AI.OnNewPhase();
        ClientCard pantera = f.Put(Id.Pantera, CardLocation.MonsterZone, 2);
        if (defending) pantera.Position = (int)CardPosition.FaceUpDefence;
        ClientCard other = f.Put(Id.Razen, CardLocation.MonsterZone, 0, 1);
        typeof(ClientCard).GetProperty("Attack").SetValue(other, power);
        f.Duel.Fields[0].BattlingMonster = pantera;
        f.Duel.Fields[1].BattlingMonster = other;
        f.Duel.Fields[ownAttack ? 1 : 0].UnderAttack = true;
        int[] offsets = new[] { 1 };
        if (reverse.HasValue)
        {
            f.Duel.AddCard(CardLocation.SpellZone, 0, 1, 2, (int)CardPosition.FaceDownDefence);
            offsets = reverse.Value ? new[] { 2, 1 } : new[] { 1, 2 };
        }
        int expected = protect ? Array.IndexOf(offsets, 1) : Array.IndexOf(offsets, 2);
        Check(f.Offer(pantera, offsets) == expected, "Use Pantera's battle protection only at risk against " + power
            + (defending ? " in Defense Position" : " in Attack Position"));
        if (!protect) return;
        ClientCard earth = f.InHand(Id.MaxxC);
        Check(f.AI.OnSelectCard(new[] { earth }, 1, 1, HintMsg.Confirm, false).Single() == earth,
            "Reveal the offered EARTH for Pantera without spending FIRE");
    }

    private static void PanteraControls()
    {
        var f = new Fixture(Id.MaxxC);
        f.Duel.Player = 1;
        f.Duel.Phase = DuelPhase.BattleStep;
        f.AI.OnNewPhase();
        ClientCard pantera = f.Put(Id.Pantera, CardLocation.MonsterZone);
        f.OpponentLink(f.Put(Id.InfiniteImpermanence, CardLocation.SpellZone, 0, 1), pantera);
        Check(f.Offer(pantera, 1) < 0, "Battle protection cannot dodge an Imperm targeting Pantera");
        f = new Fixture(Id.MaxxC, Id.Jiao);
        f.Duel.Phase = DuelPhase.BattleStep;
        f.AI.OnNewPhase();
        pantera = f.Put(Id.Pantera, CardLocation.MonsterZone);
        Check(f.Offer(pantera, 1) == 0, "Keep the Earth reveal available to trigger Jiaolong on our turn");
    }

    private static void Battle()
    {
        var f = new Fixture();
        f.Duel.Phase = DuelPhase.BattleStep;
        f.Duel.Fields[1].LifePoints = 2000;
        f.AI.OnNewPhase();
        ClientCard small = f.Put(Id.Mad, CardLocation.MonsterZone);
        ClientCard big = f.Put(Id.Caesar, CardLocation.MonsterZone, 1);
        small.CanDirectAttack = big.CanDirectAttack = true;
        big.ActionIndex[(int)BattlePhaseAction.BattleAction.Attack] = 1;
        var battle = f.Duel.BattlePhase;
        battle.CanMainPhaseTwo = true;
        battle.AttackableCards.Add(small);
        battle.AttackableCards.Add(big);
        BattlePhaseAction attack = f.AI.OnSelectBattleCmd(battle);
        Check(attack.Action == BattlePhaseAction.BattleAction.Attack && attack.Index == 1,
            "Take the direct finish with Caesar at the second offered battle index");
        ClientCard blocker = f.Put(Id.Borger, CardLocation.MonsterZone, 0, 1);
        ClientCard lethal = f.Put(Id.Crow, CardLocation.MonsterZone, 1, 1);
        big.CanDirectAttack = false;
        var pick = f.AI.OnSelectCard(new[] { blocker, lethal }, 1, 1, HintMsg.AttackTarget, true);
        Check(pick.Count == 1 && pick[0] == lethal, "Recompute lethal from the offered replay defenders");
    }

    private static void Budget()
    {
        var f = StakeMenu();
        Type type = f.AI.Executor.GetType();
        const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;
        var gate = (SemaphoreSlim)type.GetField("SearchSlots", flags).GetValue(null);
        int limit = (int)type.GetField("DeadlineMs", flags).GetRawConstantValue();
        int permits = gate.CurrentCount;
        int held = 0;
        try
        {
            while (gate.Wait(0)) held++;
            var watch = Stopwatch.StartNew();
            Action fallback = f.Open(Id.Stake, Id.Mad).Action;
            watch.Stop();
            Check(held > 0 && watch.ElapsedMilliseconds >= limit / 2 && watch.ElapsedMilliseconds < limit + 500
                && type.GetField("choice", flags).GetValue(f.AI.Executor) == null
                && (fallback == Action.Activate || fallback == Action.Summon),
                "A saturated search respects its deadline and chooses an offered starter");
            Check(gate.CurrentCount == 0, "A timeout does not release another search's permit");
        }
        finally
        {
            if (held > 0) gate.Release(held);
        }
        Check(f.Open(Id.Stake, Id.Mad).Action == Action.Activate && gate.CurrentCount == permits
            && type.GetField("choice", flags).GetValue(f.AI.Executor) != null,
            "A successful search returns the permit and selects a plan");
        var connection = new YGOClient();
        typeof(GameClient).GetProperty("Connection").SetValue(f.AI.Game, connection, null);
        f.AI.Executor = DecksManager.Instantiate(f.AI, f.Duel);
        f.AI.OnNewTurn();
        Check(f.Open(Id.Stake, Id.Mad).Action == Action.Activate, "Plan before the connection retires");
        connection.Close();
        connection.Update();
        var cancellation = (CancellationTokenSource)type.GetField("disconnected", flags).GetValue(f.AI.Executor);
        Check(cancellation.IsCancellationRequested && f.AI.OnSelectIdleCmd(f.Duel.MainPhase).Action == Action.ToEndPhase
            && !f.AI.HaveSelectedCards() && gate.CurrentCount == permits,
            "Disconnect retires the cached opener without leaking selections or permits");
        f = StakeMenu();
        Check(f.Open(Id.Stake, Id.Mad).Action == Action.Activate && gate.CurrentCount == permits,
            "The next duel plans independently of the disconnected one");
    }

    public static void Main(string[] args)
    {
        WindBot.Config.Load(new string[0]);
        NamedCardsManager.Init(args[0]);
        DecksManager.Init();
        deck = Deck.Load(Path.Combine("Decks", "AI_VanquishSoul.ydk"));
        Check(deck != null && deck.Cards.Count == 41 && deck.ExtraCards.Count == 15
            && DecksManager.HasDeck("VanquishSoul"), "Registered VanquishSoul deck and Extra Deck");
        KeepCrow(Id.AshBlossomJoyousSpring);
        KeepCrow(GhostBelle);
        KeepCrow(GhostBelle, true);
        CrowGrave(26202165, 0, false); // Sangan searches independently.
        CrowGrave(92731385, 92731385 * 16 + 2, false); // Kitkallos mills independently.
        CrowGrave(WhiteStone, WhiteStone * 16 + 1, false);
        CrowGrave(Steam, Steam * 16, false);
        CrowGrave(Steam, -1, false);
        CrowGrave(Steam, Steam * 16 + 1, true);
        CrowGrave(JetSynchron, 0, false);
        CrowGrave(JetSynchron, 0, true, true);
        CrowGrave(TreebornFrog, TreebornFrog * 16, true);
        CrowGrave(41999284, 0, true); // Linkuriboh revives itself.
        CrowGrave(37961969, 37961969 * 16 + 1, true); // Havnis needs itself as Fusion Material.
        CrowGrave(44932065, 44932065 * 16, false); // Byblisp searches without itself.
        CrowGrave(44932065, -1, false);
        CrowGrave(44932065, 44932065 * 16 + 1, true); // Its revival does need the same card.
        CrowGrave(67441435, 67441435 * 16, true); // Glow-Up Bulb
        CrowGrave(37629703, 37629703 * 16 + 1, true); // Labrynth Chandraglier
        foreach (bool reverse in new[] { false, true })
        {
            CrowRevival(false, reverse);
            CrowRevival(true, reverse);
            CalledRevival(false, reverse);
            CalledRevival(true, reverse);
            CalledSearch(WhiteStone, 1, reverse);
            CalledSearch(WhiteStone, 1, reverse, true);
            CalledSearch(79814787, 0, reverse); // The White Stone of Legend
            CalledSearch(26202165, 0, reverse); // Sangan
            CalledSearch(92731385, 2, reverse); // Kitkallos mills instead of searching.
            CalledCrow(true, reverse, true);
            CalledCrow(false, reverse, true);
            CalledCrow(true, reverse, false);
            CalledCrow(false, reverse, false);
            CalledCrow(false, reverse, true, true);
            CalledCrow(false, reverse, false, true);
        }
        CalledControls();
        foreach (int id in new[] { Id.Borger, Id.Caesar })
        {
            Dodge(id, false, true);
            Dodge(id, true, true);
            Dodge(id, false, false);
        }
        Borger(false);
        Borger(true);
        foreach (int id in new[] { Wombat, Id.PrimeMaterial, Id.OracleKing, Id.GreedySarameya, Id.BlackWingedDragon,
            25165047, 84425220, 92536468, DracoEquiste, Lantron })
            DamageReplacement(id);
        DamageControls();
        SnowProtection(Id.Mad, Wombat, true);
        SnowProtection(Id.Rocks, Wombat, true);
        SnowProtection(Id.Rock, Wombat, false);
        SnowProtection(Id.Mad, Id.GreedySarameya, false);
        ExcitonDamage(false, false);
        ExcitonDamage(false, true);
        ExcitonDamage(true, false);
        Stake(false);
        Stake(false, true);
        Stake(true);
        foreach (bool reverse in new[] { false, true })
        {
            StakeRecovery(false, reverse);
            StakeRecovery(true, reverse);
        }
        SetStake();
        StakeWithoutPlan();
        NormalChoice();
        HoldDefense();
        CrowReserve();
        foreach (bool reverse in new[] { false, true })
        {
            CrowDefense(false, reverse);
            CrowDefense(true, reverse);
        }
        SpareDefense(false);
        SpareDefense(true);
        foreach (bool reverse in new[] { false, true })
        {
            BorgerTag(reverse, false);
            BorgerTag(reverse, true);
            CaesarTag(reverse);
            CaesarReserve(reverse);
            MixedResponses(reverse);
            ContinueOptions(false, true, reverse);
            ContinueOptions(false, false, reverse);
            ContinueOptions(true, false, reverse);
        }
        SnowReveals(false);
        SnowReveals(true);
        ContinueGuard();
        ContinueBeforeBattle(false);
        ContinueBeforeBattle(true);
        ContinueLocked(Dyna, false);
        ContinueLocked(Emptiness, false);
        ContinueLocked(Dyna, true);
        ContinueLocked(Emptiness, true);
        ContinueLocked(Dyna, true, true);
        ContinueLocked(Dyna, true, true, true);
        GraveLock(false, false, false);
        GraveLock(false, true, false);
        GraveLock(true, false, false);
        GraveLock(true, false, true);
        DusterControls();
        ClearValley(false, false);
        ClearValley(false, true);
        ClearValley(true, true);
        foreach (bool reverse in new[] { false, true })
        {
            ContinueAfterAttack(Id.Borger, false, reverse);
            ContinueAfterAttack(Id.Caesar, false, reverse);
            ContinueAfterAttack(Id.Borger, true, reverse);
            ContinueColors(false, reverse);
            ContinueColors(true, reverse);
            RazenForSnow(Id.Borger, false, reverse);
            RazenForSnow(Id.Borger, true, reverse);
            RazenForSnow(Id.Caesar, true, reverse);
            RazenForSnow(Id.Crow, true, reverse);
            RazenForSnow(Id.Borger, true, reverse, true);
            RazenForSnow(Id.Caesar, true, reverse, true);
            SnowFollowUp(7200, Id.Borger, reverse);
            SnowFollowUp(4300, Id.Caesar, reverse);
            SnowFollowUp(4401, Id.Borger, reverse, true);
            SnowFollowUp(4900, Id.Borger, reverse, true);
            SnowFollowUp(5400, Id.Borger, reverse, true);
            SnowFollowUp(5401, Id.Caesar, reverse, true);
            SnowFollowUp(4400, Id.Caesar, reverse, true, true);
            SnowFollowUp(4900, Id.Borger, reverse, true, true);
            SnowFollowUp(5401, Id.Borger, reverse, false, true);
            BorgerFinishGuard(reverse, true, false, false, 4001);
            BorgerFinishGuard(reverse, false, false, false, 3500);
            BorgerFinishGuard(reverse, true, true, false, 3500);
            BorgerFinishGuard(reverse, true, false, true, 3500);
            BorgerFinishGuard(reverse, true, false, false, 3500, true);
            CaesarReplay(89631139, false, true, reverse);
            CaesarReplay(Baronne, false, true, reverse);
            CaesarReplay(89631139, true, true, reverse);
            CaesarReplay(89631139, false, false, reverse);
            CaesarReplay(89631139, false, true, reverse, 44947065); // Burden of the Mighty
            CaesarReplay(89631139, false, true, reverse, 71645242); // Black Garden
        }
        SnowDefense(false, true);
        SnowDefense(false, false);
        SnowDefense(true, true);
        SnowGuards();
        OpponentTurn();
        MadLink(1200, 0);
        MadLink(2000, Id.Rock);
        MadLink(2000, Id.MaxxC);
        MadLink(2000, Droll);
        MadLink(2000, 0);
        MadLink(2000, 0, true);
        StartEndPhase(false);
        StartEndPhase(true);
        RestoreEarth();
        Columns();
        RazenColumns(3, 1, 5);
        RazenColumns(1, 3, 6);
        RazenColumns(6, 1, 5);
        RazenColumns(5, 3, 6);
        RazenBackRow(false);
        RazenBackRow(true);
        foreach (bool reverse in new[] { false, true })
        {
            RazenReveal(reverse, false);
            RazenReveal(reverse, true);
        }
        SueColumns();
        foreach (bool reverse in new[] { false, true })
        {
            StopAttack(Id.Mad, 1, reverse);
            StopAttack(Id.Mad, 2, reverse);
            StopAttack(Id.Jiao, 1, reverse);
            MadReduction(reverse);
        }
        StopAttack(Id.Jiao, 1, true, true);
        StopAttack(Id.Mad, 1, true, true);
        PanteraBattle(false, false, 1700, true);
        PanteraBattle(false, false, 1600, false);
        PanteraBattle(false, true, 1800, true);
        PanteraBattle(true, false, 1900, false);
        PanteraBattle(true, false, 2000, true);
        PanteraBattle(false, false, 1800, true, true);
        PanteraBattle(false, false, 1800, true, false);
        PanteraBattle(false, false, 1600, false, true);
        PanteraControls();
        Battle();
        Budget();
        Console.WriteLine("PASS " + passed + " Vanquish Soul checks.");
    }
}
