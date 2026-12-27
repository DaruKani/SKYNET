// From a WindBot output directory in a Visual Studio Developer PowerShell:
// csc /langversion:6 /r:WindBot.exe /out:AngelechyChecks.exe <path-to-this-file>
// .\AngelechyChecks.exe <absolute-path-to-DeckWorkshop\Data\standard\cards.cdb>
// Synthetic observations only. The server supplies the legal offers in a duel.
using System;
using System.IO;
using System.Linq;
using WindBot;
using WindBot.Game;
using WindBot.Game.AI;
using WindBot.Game.AI.Decks;
using YGOSharp.OCGWrapper;
using YGOSharp.OCGWrapper.Enums;
using L = YGOSharp.OCGWrapper.Enums.CardLocation;

internal static class AngelechyChecks
{
    private static Duel _duel;
    private static GameAI _ai;
    private static int _checks;

    private static void Start()
    {
        _duel = new Duel { Turn = 1, Player = 0, Phase = DuelPhase.Main1 };
        string[] lines = File.ReadAllLines("Decks/AI_Angelechy.ydk");
        var main = lines.TakeWhile(x => x != "#extra").Where(x => x.Length > 0 && char.IsDigit(x[0]))
            .Select(x => NamedCard.Get(int.Parse(x))).ToList();
        var extra = lines.SkipWhile(x => x != "#extra").Skip(1).TakeWhile(x => x != "!side")
            .Select(x => NamedCard.Get(int.Parse(x))).ToList();
        if (main.Count != 40 || extra.Count != 15 || main.Concat(extra).Contains(null))
            throw new Exception("Angelechy deck mismatch");
        _duel.Fields[0].Init(40, 0, 0);
        _duel.Fields[0].SetInitialDeck(main);
        _duel.Fields[1].Init(40, 0, 1);
        _duel.Fields[0].LifePoints = _duel.Fields[1].LifePoints = 8000;
        foreach (NamedCard card in extra)
            _duel.Fields[0].ExtraDeck.Add(Card(card.Id, L.Extra));
        _ai = new GameAI(new GameClient(new WindBotInfo { Chat = false }), _duel);
        _ai.Executor = new AngelechyExecutor(_ai, _duel);
        _ai.OnNewTurn();
        _ai.OnNewPhase();
    }

    private static ClientCard Card(int id, L loc, int player = 0)
    {
        var card = new ClientCard(id, loc, 0, (int)CardPosition.FaceUpAttack) { Controller = player };
        foreach (string key in new[] { "Type", "Level", "Attack", "Defense", "Race", "Attribute" })
            typeof(ClientCard).GetProperty(key).SetValue(card, card.Data.GetType().GetProperty(key).GetValue(card.Data));
        return card;
    }

    private static ClientCard Put(int id, L loc, int seq = 0, int player = 0)
    {
        ClientCard card = Card(id, loc, player);
        _duel.AddCard(loc, card, player, seq, card.Position, id);
        return card;
    }

    private static void Link(ClientCard card, int offset = 0)
    {
        _duel.SolvingChainIndex = 0;
        _ai.OnChaining(card, card.Controller);
        _duel.LastChainPlayer = card.Controller;
        _duel.CurrentChain.Add(card);
        _duel.CurrentChainInfo.Add(new ChainInfo(card, card.Controller, card.Id * 16 + offset));
    }

    private static void End()
    {
        _ai.OnChainEnd();
        _duel.SolvingChainIndex = 0;
        _duel.CurrentChain.Clear();
        _duel.CurrentChainInfo.Clear();
        _duel.LastChainPlayer = -1;
        _duel.NegatedChainIndexList.Clear();
    }

    private static int Pick(int hint, L location, params int[] ids)
    {
        return _ai.OnSelectCard(ids.Select(id => Card(id, location)).ToList(), 1, 1, hint, false).Single().Id;
    }

    private static void Check(bool condition, string name)
    {
        if (!condition) throw new Exception(name);
        Console.WriteLine("OK " + name);
        _checks++;
    }

    private const int Problem = 17782288, Opposition = 86457955, Score = 13068112;
    private const int Endgame = 12845564, E4 = 80565021, Verdict = 48340269;
    private const int Disturbance = 54171327, Goods = 35726888;
    private const int Enlisted = 81797573, Seneschal = 86673403, Destrier = 55393975;
    private const int Castellan = 50284408, Bastion = 28904860, Shatranga = 42410161;
    private const int Hyperion = 63101468, Impulse = 40366667;

    private static void HyperionRoute()
    {
        Start();
        ClientCard problem = Put(Problem, L.SpellZone, 5);
        Check(!_ai.OnSelectEffectYn(problem, -1) && !_ai.HaveSelectedCards(), "No Problem without discard");
        Put(Impulse, L.Hand);
        Check(_ai.OnSelectEffectYn(problem, -1), "Problem with spell or trap");
        Link(problem);
        Check(Pick(HintMsg.Discard, L.Hand, Opposition, Impulse) == Impulse, "Preserve the other starter");
        Check(Pick(HintMsg.Discard, L.Hand, Impulse, Disturbance) == Disturbance, "Discard Disturbance for value");
        _duel.SolvingChainIndex = 1;
        Check(Pick(HintMsg.SpSummon, L.Extra, Destrier, Enlisted) == Enlisted, "Problem summons Enlisted");
        ClientCard tuner = Put(Enlisted, L.MonsterZone);
        Check(Pick(HintMsg.ToField, L.Extra, Bastion, Destrier) == Destrier, "Place Destrier");
        End();
        ClientCard destrier = Put(Destrier, L.SpellZone);
        Check(_ai.OnSelectEffectYn(destrier, Destrier * 16 + 1), "Destrier placement trigger");
        Link(destrier, 1);
        Check(Pick(HintMsg.AddToHand, L.Deck, Problem, Opposition, Score) == Score, "Bridge to Score");
        End();
        Link(Card(Score, L.SpellZone));
        Link(Card(14558127, L.Grave, 1));
        _duel.SolvingChainIndex = 1;
        Check(Pick(HintMsg.AddToHand, L.Deck, Problem, Endgame, Opposition) == Opposition, "Score finds Opposition on the older link");
        End();
        Link(Card(Opposition, L.SpellZone));
        _duel.SolvingChainIndex = 1;
        Check(Pick(HintMsg.Select, L.Extra, Destrier, Seneschal, Bastion) == Seneschal, "Opposition subgroup first pick");
        Check(Pick(HintMsg.Select, L.Extra, Destrier, Bastion, Castellan) == Castellan, "Opposition subgroup second pick");
        var pair = _ai.OnSelectCard(new[] { Card(Bastion, L.Extra), Card(Castellan, L.Extra), Card(Seneschal, L.Extra) },
            2, 2, HintMsg.Select, false);
        Check(pair.Count == 2 && pair.Distinct().Count() == 2 && pair.All(c => c.IsCode(Seneschal, Castellan)), "Atomic subgroup bounds");
        Check(Pick(HintMsg.SpSummon, L.Extra, Castellan, Seneschal) == Seneschal, "Send Seneschal to their side");
        End();
        ClientCard castellan = Put(Castellan, L.SpellZone, 1);
        Link(castellan, 1);
        Link(Put(Seneschal, L.MonsterZone, 0, 1));
        _duel.SolvingChainIndex = 2;
        Check(_ai.OnSelectYesNo(Seneschal * 16 + 3), "Accept free Fairy from the opposing trigger");
        Check(Pick(HintMsg.SpSummon, L.Extra, Hyperion, Shatranga, Bastion) == Bastion, "Negated Level 8 joins tuner");
        ClientCard fairy = Put(Bastion, L.MonsterZone, 1);
        _duel.SolvingChainIndex = 1;
        Check(Pick(HintMsg.ToGrave, L.Deck, Disturbance, Verdict) == Verdict, "Castellan mills Verdict");
        End();
        ClientCard grave = Put(Verdict, L.Grave);
        Check(_ai.OnSelectEffectYn(grave, Verdict * 16 + 1), "Use Verdict from grave");
        Link(grave, 1);
        _duel.SolvingChainIndex = 1;
        Check(Pick(HintMsg.ToGrave, L.SpellZone, Destrier, Problem) == Problem, "Spend field instead of a placement");
        Check(_ai.OnSelectYesNo(Verdict * 16 + 2), "Accept optional placement");
        Check(Pick(HintMsg.ToField, L.Extra, Shatranga, Bastion) == Bastion, "Place second Bastion");
        End();
        Link(Put(Bastion, L.SpellZone, 2), 1);
        Check(Pick(HintMsg.ToField, L.Extra, Enlisted, Shatranga) == Shatranga, "Bastion places Shatranga");
        End();
        Link(Put(Shatranga, L.SpellZone, 3), 1);
        Check(Pick(HintMsg.AddToHand, L.Deck, E4, Verdict) == Verdict, "Fetch second Verdict");
        End();
        var main = _duel.MainPhase;
        main.SpellSetableCards.Add(Put(Verdict, L.Hand));
        main.SpecialSummonableCards.Add(Card(Hyperion, L.Extra));
        Check(_ai.OnSelectIdleCmd(main).Action == MainPhaseAction.MainAction.SpSummon, "Make Hyperion before setting");
        Check(_ai.OnSelectCard(new[] { castellan, tuner, fairy }, 2, 2, HintMsg.SynchroMaterial, false)
            .All(c => c == tuner || c == fairy), "Use Enlisted and the monster Bastion");
        _ai.CleanSelectMaterials();
        _duel.Fields[0].MonsterZone[1] = null;
        Check(_ai.OnSelectIdleCmd(main).Action == MainPhaseAction.MainAction.SetSpell, "Lost material leaves fifth trap slot for Verdict");
        _duel.Player = 1;
        ClientCard trap = Card(Verdict, L.SpellZone);
        Check(!_ai.OnSelectEffectYn(trap, Verdict * 16), "Hold Verdict against Seneschal alone");
        ClientCard attacker = Put(22850702, L.MonsterZone, 1, 1);
        Check(_ai.OnSelectEffectYn(trap, Verdict * 16), "Banish their developed board");
        Link(attacker);
        Link(Card(Hyperion, L.MonsterZone), 1);
        Check(Pick(HintMsg.Remove, L.Grave, Bastion, Enlisted) == Enlisted, "Hyperion banishes spent tuner");
        Check(_ai.OnSelectCard(new[] { tuner, attacker }, 1, 1, HintMsg.Remove, false).Single() == attacker,
            "Hyperion target separate from cost");
    }

    private static void SecondAndSolo()
    {
        Start();
        Link(Card(Opposition, L.SpellZone));
        Check(Pick(HintMsg.Select, L.Extra, Destrier, Bastion) == Bastion, "Solo Opposition places Bastion");
        End();
        Put(Bastion, L.SpellZone, 0);
        Link(Put(Shatranga, L.SpellZone, 1), 1);
        Check(Pick(HintMsg.AddToHand, L.Deck, Verdict, E4) == E4, "Solo search for e4");
        End();
        Start();
        _duel.Player = 1;
        _duel.Phase = DuelPhase.Standby;
        ClientCard e4 = Card(E4, L.Hand);
        Check(_ai.OnSelectEffectYn(e4, E4 * 16), "Standby e4 from hand");
        Link(e4);
        Check(Pick(HintMsg.ToField, L.Deck, Endgame, Problem) == Problem, "First e4 field");
        Put(Problem, L.SpellZone, 5);
        Check(Pick(HintMsg.SpSummon, L.Extra, Enlisted, Destrier) == Destrier, "First e4 summons Destrier");
        Put(Destrier, L.MonsterZone, 5);
        Check(Pick(HintMsg.ToField, L.Extra, Destrier, Castellan) == Castellan, "First e4 places Castellan");
        Put(Castellan, L.SpellZone);
        End();
        Link(Card(Verdict, L.Grave), 1);
        var body = _duel.Fields[0].MonsterZone[5];
        Check(_ai.OnSelectCard(new[] { Card(Problem, L.SpellZone), body }, 1, 1, HintMsg.ToGrave, false)
            .Single() == body, "Free EMZ for second e4");
        End();
        Put(Bastion, L.SpellZone, 1);
        Link(Put(Shatranga, L.SpellZone, 2), 1);
        Check(Pick(HintMsg.AddToHand, L.Grave, Verdict, E4) == E4, "Recover e4 from grave");
        End();
        Link(e4);
        Check(Pick(HintMsg.ToField, L.Deck, Problem, Endgame) == Endgame, "Second e4 places Endgame");
        Check(Pick(HintMsg.SpSummon, L.Extra, Destrier, Enlisted) == Enlisted, "Second e4 summons Enlisted");
        Check(Pick(HintMsg.ToField, L.Extra, Bastion, Destrier) == Destrier, "Second e4 places Destrier");
        int zone = _ai.Executor.OnSelectPlace(Hyperion, 0, L.MonsterZone, Zones.z0 | Zones.z6);
        Check(zone == Zones.z6, "Only offered extra monster zone");
    }

    private static void Interruptions()
    {
        Start();
        Link(Card(Goods, L.SpellZone));
        Check(Pick(HintMsg.ToGrave, L.Deck, Verdict, Disturbance) == Disturbance, "Goods starts with Disturbance");
        End();
        Link(Card(Score, L.SpellZone));
        _duel.NegatedChainIndexList.Add(1);
        _duel.SolvingChainIndex = 1;
        _ai.OnChainSolved(1);
        End();
        Link(Card(Destrier, L.SpellZone), 1);
        Check(Pick(HintMsg.AddToHand, L.Deck, Score, Opposition) == Opposition, "Negated Score cannot be reused");
        End();
        Link(Card(42141493, L.Grave, 1));
        _duel.SolvingChainIndex = 1;
        _ai.OnChainSolved(1);
        End();
        Check(!_ai.OnSelectYesNo(Seneschal * 16 + 3), "Skip free summon under Fuwalos");
        Link(Card(94145021, L.Grave, 1));
        _duel.SolvingChainIndex = 1;
        _ai.OnChainSolved(1);
        End();
        Check(!_ai.OnSelectEffectYn(Card(Score, L.Hand), Score * 16), "No search into Droll");
        Put(Verdict, L.Grave);
        ClientCard shatranga = Put(Shatranga, L.SpellZone);
        Check(_ai.OnSelectEffectYn(shatranga, Shatranga * 16 + 1), "Droll permits grave recovery");
        Link(shatranga, 1);
        Check(_ai.OnSelectCard(new[] { Card(E4, L.Deck), Card(Verdict, L.Grave) }, 1, 1, HintMsg.AddToHand, false)
            .Single().Id == Verdict, "Recover Verdict despite Droll");
        End();
        _duel.Turn++;
        _ai.OnNewTurn();
        Check(_ai.OnSelectYesNo(Seneschal * 16 + 3), "Fuwalos reset");
        Link(Card(Destrier, L.SpellZone), 1);
        Check(Pick(HintMsg.AddToHand, L.Deck, Opposition, Score) == Score, "Score reset");
        End();
        Link(Card(14558127, L.Grave, 1));
        Check(!_ai.OnSelectEffectYn(Card(Impulse, L.Hand), Impulse * 16), "Avoid the early LIGHT lock");
        Check(_ai.OnSelectEffectYn(Card(Impulse, L.SpellZone), Impulse * 16), "Set Impulse retains LIGHT effects");
    }

    private static void AlternatePrintsAndColumns()
    {
        Start();
        ClientCard threat = Put(14558127, L.MonsterZone, 0, 1);
        ClientCard donated = Put(Seneschal, L.MonsterZone, 1, 1);
        Link(threat);
        ClientCard alt = Card(40366668, L.SpellZone);
        Check(alt.Id == Impulse && alt.RawId == 40366668 && _ai.OnSelectEffectYn(alt, Impulse * 16),
            "Overframe Impulse dispatches by the effective code");
        alt = Card(97045738, L.SpellZone);
        Check(alt.Id == 97045737 && _ai.OnSelectEffectYn(alt, -1), "Overframe Purge");
        End();
        alt = Card(22850703, L.MonsterZone);
        Check(alt.Id == 22850702 && _ai.OnSelectEffectYn(alt, alt.Id * 16 + 2), "Overframe Chaos Angel");
        Link(alt, 2);
        Check(_ai.OnSelectCard(new[] { donated, threat }, 1, 1, HintMsg.Remove, false).Single() == threat,
            "Preserve the fifth piece when banishing");
        End();
        Put(Endgame, L.SpellZone, 5);
        ClientCard bastion = Put(Bastion, L.MonsterZone, 4);
        Check(_ai.Executor.OnSelectPlace(0, 1, L.MonsterZone, Zones.z0 | Zones.z2) == Zones.z0,
            "Endgame places their monster across from Bastion");
        Check(_ai.OnSelectEffectYn(bastion, Bastion * 16), "Bastion with opposing card in column");
        _duel.Fields[1].MonsterZone[0] = null;
        Check(!_ai.OnSelectEffectYn(bastion, Bastion * 16), "No self-banish after the column empties");
        Start();
        Link(Card(23434538, L.Grave, 1));
        _duel.SolvingChainIndex = 1;
        _ai.OnChainSolved(1);
        End();
        Check(!_ai.OnSelectYesNo(Seneschal * 16 + 3), "Hold the free summon after Maxx C");
    }

    private static void ReserveHyperionCost()
    {
        Start();
        ClientCard hyperion = Put(Hyperion, L.MonsterZone, 5);
        ClientCard tuner = Put(Enlisted, L.Grave);
        ClientCard opposition = Put(Opposition, L.Grave);
        Check(!_ai.OnSelectEffectYn(opposition, -1) && !_ai.HaveSelectedCards(),
            "Decline Opposition when its only useful return pays Hyperion");
        ClientCard spent = Put(Verdict, L.Removed);
        Check(_ai.OnSelectEffectYn(opposition, -1), "Banished Verdict is recoverable");
        Link(opposition);
        _duel.SolvingChainIndex = 1;
        Check(_ai.OnSelectCard(new[] { tuner, spent }, 1, 5, HintMsg.ToDeck, false).Single() == spent,
            "Recover Verdict but leave Enlisted in the graveyard");
        Check(_ai.OnSelectCard(new[] { tuner, Card(Score, L.Grave) }, 1, 5, HintMsg.ToDeck, false).Single().Id == Score,
            "Mandatory selection after interruption preserves the last Fairy when possible");
        Check(_ai.OnSelectCard(new[] { tuner }, 1, 5, HintMsg.ToDeck, false).Single() == tuner,
            "Satisfy a mandatory single offer even after interruption");
        ClientCard spare = Put(Bastion, L.Grave);
        Check(_ai.OnSelectCard(new[] { tuner, spare, spent }, 1, 5, HintMsg.ToDeck, false)
            .OrderBy(c => c.Id).SequenceEqual(new[] { spare, spent }.OrderBy(c => c.Id)),
            "Return spare Fairy and spent trap while keeping one cost");
        Check(_ai.OnSelectCard(new[] { spent, tuner }, 1, 5, HintMsg.ToDeck, false).Count == 2,
            "An unoffered Fairy already covers the cost");
        _duel.Fields[0].MonsterZone[5] = null;
        Check(_ai.OnSelectCard(new[] { tuner, spare }, 1, 5, HintMsg.ToDeck, false).Count == 2,
            "Removing Hyperion during a chain releases both Fairies");
        End();

        Start();
        hyperion = Put(Hyperion, L.MonsterZone, 5);
        tuner = Put(Enlisted, L.Grave);
        ClientCard target = Put(22850702, L.MonsterZone, 0, 1);
        ClientCard donor = Put(Seneschal, L.MonsterZone, 1, 1);
        Link(target);
        Check(_ai.OnSelectEffectYn(hyperion, Hyperion * 16 + 1), "Respond with Hyperion");
        Link(hyperion, 1);
        Check(_ai.OnSelectCard(new[] { tuner }, 1, 1, HintMsg.Remove, false).Single() == tuner,
            "Pay with the reserved Enlisted");
        Check(_ai.OnSelectCard(new[] { donor, hyperion, target }, 1, 1, HintMsg.Remove, false).Single() == target,
            "Target their other monster to leave the fifth piece in play");
        End();
        _duel.Fields[0].Graveyard.Clear();
        Put(Enlisted, L.Removed);
        Check(_ai.OnSelectEffectYn(Put(Opposition, L.Grave), -1), "Recycle the banished cost on a later turn");

        Start();
        hyperion = Put(Hyperion, L.MonsterZone, 5);
        Put(Enlisted, L.Grave);
        ClientCard fleeting = Put(12580477, L.SpellZone, 0, 1);
        Link(fleeting);
        Check(!_ai.OnSelectEffectYn(hyperion, Hyperion * 16 + 1), "Banish does not negate a resolving Normal Spell");
        ClientCard ongoing = Put(Problem, L.SpellZone, 5, 1);
        Check(_ai.OnSelectEffectYn(hyperion, Hyperion * 16 + 1), "A second persistent target is useful");
        Link(hyperion, 1);
        Check(_ai.OnSelectCard(new[] { fleeting, ongoing }, 1, 1, HintMsg.Remove, false).Single() == ongoing,
            "Banish the opposing Field Spell instead of the resolving Normal Spell");
        End();
    }

    private static void PlacementLimits()
    {
        Start();
        ClientCard verdict = Put(Verdict, L.Grave);
        Put(Problem, L.SpellZone, 5);
        Put(Castellan, L.SpellZone, 0);
        for (int seq = 1; seq < 5; seq++) Put(Impulse, L.SpellZone, seq);
        Check(!_ai.OnSelectEffectYn(verdict, Verdict * 16 + 1), "Keep Verdict when no placement slot is free");
        _duel.Fields[0].SpellZone[4] = null;
        _duel.Fields[0].ExtraDeck.Clear();
        Check(!_ai.OnSelectEffectYn(verdict, Verdict * 16 + 1), "Keep Verdict when Extra Deck is empty");
        _duel.Fields[0].ExtraDeck.Add(Card(Bastion, L.Extra));
        Check(_ai.OnSelectEffectYn(verdict, Verdict * 16 + 1), "Use Verdict with a new name and free slot");
        Start();
        Put(22850702, L.MonsterZone, 3, 1);
        Check(_ai.Executor.OnSelectPlace(Destrier, 0, L.MonsterZone, Zones.z5 | Zones.z6) == Zones.z6,
            "Choose the Extra Monster Zone outside the target column");
        Start();
        Put(Destrier, L.SpellZone, 0);
        Put(Castellan, L.SpellZone, 1);
        Put(Shatranga, L.SpellZone, 2);
        Put(Verdict, L.SpellZone, 3);
        ClientCard bastion = Put(Bastion, L.MonsterZone, 1);
        Put(Seneschal, L.MonsterZone, 3, 1);
        Put(22850702, L.MonsterZone, 0, 1);
        Check(!_ai.OnSelectEffectYn(bastion, Bastion * 16), "Preserve the fifth piece in Bastion's column");
        _duel.Fields[0].SpellZone[3] = null;
        Check(_ai.OnSelectEffectYn(bastion, Bastion * 16), "Release the column when Verdict is gone");
    }

    private static int Metric(string name)
    {
        var field = typeof(AngelechyExecutor).GetField(name,
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        if (field == null || field.FieldType != typeof(int))
            throw new Exception("Missing diagnostic " + name);
        return (int)field.GetValue(_ai.Executor);
    }

    private static MainPhase Offer(params ClientCard[] cards)
    {
        var main = _duel.MainPhase = new MainPhase { CanEndPhase = true };
        foreach (ClientCard card in cards)
        {
            main.ActivableIndexes.Add(main.ActivableCards.Count);
            main.ActivableCards.Add(card);
            main.ActivableDescs.Add(card.IsCode(Problem, Goods, Endgame) ? 0 : card.Id * 16);
        }
        return main;
    }

    private static void Resolve(bool negated)
    {
        _duel.SolvingChainIndex = 1;
        if (negated)
            _duel.NegatedChainIndexList.Add(1);
        _ai.OnChainSolved(1);
        End();
    }

    private static void OpeningCompetition(bool reverse)
    {
        Start();
        var problem = Put(Problem, L.Hand);
        var opposition = Put(Opposition, L.Hand, 1);
        var score = Put(Score, L.Hand, 2);
        var impulse = Put(40366668, L.Hand, 3);
        Put(14558127, L.Hand, 4);
        var main = reverse ? Offer(opposition, problem, score) : Offer(score, opposition, problem);
        var action = _ai.OnSelectIdleCmd(main);
        Check(action.Action == MainPhaseAction.MainAction.Activate && main.ActivableCards[action.Index] == problem,
            "Start Problem with a spare cost regardless of offer order");
        Check(Metric("_searchCount") > 0 && Metric("_depth") > 1 && Metric("_alternatives") > 1,
            "Compare multiple projected continuations before choosing a starter");
        _duel.Fields[0].Hand.Remove(problem);
        problem = Put(Problem, L.SpellZone, 5);
        Link(problem);
        Resolve(false);
        main = Offer(opposition, score, problem);
        action = _ai.OnSelectIdleCmd(main);
        Check(action.Action == MainPhaseAction.MainAction.Activate && main.ActivableCards[action.Index] == problem,
            "Activate the field effect from the observed Spell Zone");
        Link(problem);
        Check(_ai.OnSelectCard(new[] { score, opposition, impulse }, 1, 1, HintMsg.Discard, false).Single() == impulse,
            "Discard the expendable printed Impulse and retain both starters");
        _duel.Fields[0].Hand.Remove(impulse);
        Put(40366668, L.Grave);
        int searches = Metric("_searchCount");
        int divergences = Metric("_divergences");
        Link(Card(14558127, L.Grave, 1));
        _duel.SolvingChainIndex = 2;
        _ai.OnChainSolved(2);
        Resolve(true);
        main = Offer(score, opposition);
        action = _ai.OnSelectIdleCmd(main);
        Check(action.Action == MainPhaseAction.MainAction.Activate && action.Index == 1,
            "Prefer Opposition over Score after losing the Problem effect");
        Check(Metric("_searchCount") > searches && Metric("_divergences") > divergences,
            "Replan from a paid discard and missing Enlisted");
    }

    private const int AssaultDragon = 73218989;

    private static MainPhase SynchroOffer(params int[] codes)
    {
        var main = Offer();
        foreach (int code in codes)
        {
            var card = _duel.Fields[0].ExtraDeck.First(c => c.Id == code);
            card.ActionIndex[1] = main.SpecialSummonableCards.Count;
            main.SpecialSummonableCards.Add(card);
        }
        return main;
    }

    private static void MaterialBoundaries()
    {
        Start();
        var tuner = Put(Enlisted, L.MonsterZone, 5);
        var placed = Put(Bastion, L.SpellZone, 1);
        var main = SynchroOffer(Hyperion);
        Check(_ai.OnSelectIdleCmd(main).Action == MainPhaseAction.MainAction.ToEndPhase,
            "Never count Bastion in the Spell Zone as a monster");
        var body = Put(Bastion, L.MonsterZone, 1);
        typeof(ClientCard).GetProperty("Level").SetValue(body, 7);
        Check(_ai.OnSelectIdleCmd(SynchroOffer(Hyperion)).Action == MainPhaseAction.MainAction.ToEndPhase,
            "Do not project a level ten Synchro from a changed 2+7 pair");
        typeof(ClientCard).GetProperty("Level").SetValue(tuner, 3);
        Check(_ai.OnSelectIdleCmd(SynchroOffer(Hyperion)).Action == MainPhaseAction.MainAction.SpSummon,
            "The observed 3+7 pair can make a level ten Synchro");
        Check(_ai.OnSelectCard(new[] { placed, body, tuner }, 2, 2, HintMsg.SynchroMaterial, false)
            .All(c => c == tuner || c == body), "Keep the exact monster copy of Bastion");
        _ai.CleanSelectMaterials();

        Start();
        tuner = Put(Enlisted, L.MonsterZone, 5);
        Put(Bastion, L.MonsterZone);
        typeof(ClientCard).GetProperty("Type").SetValue(tuner, tuner.Type & ~(int)CardType.Tuner);
        Check(_ai.OnSelectIdleCmd(SynchroOffer(Hyperion)).Action == MainPhaseAction.MainAction.ToEndPhase,
            "A former tuner no longer satisfies Hyperion");
    }

    private static void DominusLock(bool fromHand, bool negated, bool removed = false)
    {
        Start();
        var impulse = Put(40366668, L.SpellZone);
        impulse.LastLocation = L.Hand;
        if (!fromHand)
            impulse.Position = (int)CardPosition.FaceDownDefence;
        _ai.OnMove(impulse, 0, (int)L.Hand, 0, (int)L.SpellZone);
        impulse.Position = (int)CardPosition.FaceUpAttack;
        Link(impulse);
        if (removed)
        {
            Link(Card(8267140, L.SpellZone, 1));
            _duel.CurrentChainInfo.Last().Targets.Add(impulse);
            _duel.SolvingChainIndex = 2;
            _duel.Fields[0].SpellZone[0] = null;
            impulse.LastLocation = L.SpellZone;
            impulse.Location = L.Removed;
            _duel.Fields[0].Banished.Add(impulse);
            _ai.OnMove(impulse, 0, (int)L.SpellZone, 0, (int)L.Removed);
            _ai.OnChainSolved(2);
        }
        Resolve(negated);
        _duel.Fields[0].SpellZone[0] = null;
        _duel.Turn = 3;
        _ai.OnNewTurn();
        _ai.OnNewPhase();
        Put(Enlisted, L.MonsterZone, 5);
        Put(Bastion, L.MonsterZone);
        Put(Destrier, L.SpellZone);
        Put(Castellan, L.SpellZone, 1);
        var main = SynchroOffer(Hyperion, AssaultDragon);
        var action = _ai.OnSelectIdleCmd(main);
        bool locked = fromHand && !negated;
        Check(action.Action == MainPhaseAction.MainAction.SpSummon &&
            main.SpecialSummonableCards[action.Index].Id == (locked ? AssaultDragon : Hyperion),
            locked && removed ? "Banishment before resolution preserves the hand activation lock"
                : locked ? "A resolved hand Impulse still locks LIGHT on the next turn"
                : "Set or negated Impulse preserves the live Hyperion line");
    }

    private static void DoubleStandby()
    {
        Start();
        _duel.Player = 1;
        _duel.Phase = DuelPhase.Standby;
        Put(42141493, L.Grave);
        var e4 = Put(E4, L.SpellZone);
        Link(e4);
        _duel.SolvingChainIndex = 1;
        Check(Pick(HintMsg.ToField, L.Deck, Endgame, Problem) == Problem, "Open on Problem after Fuwalos");
        var field = Put(Problem, L.SpellZone, 5);
        Check(Pick(HintMsg.SpSummon, L.Extra, Destrier, Enlisted) == Enlisted,
            "The two-copy Standby line leads with Enlisted");
        var extra = _duel.Fields[0].ExtraDeck;
        extra.Remove(extra.First(c => c.Id == Enlisted));
        var body = Put(Enlisted, L.MonsterZone, 5);
        Check(Pick(HintMsg.ToField, L.Extra, Destrier, Castellan) == Castellan,
            "Place Castellan beside the first Enlisted");
        End();
        _duel.Fields[0].SpellZone[0] = null;
        Put(E4, L.Grave, 1);
        Put(Castellan, L.SpellZone, 1);
        Link(Put(Verdict, L.Grave, 2), 1);
        _duel.SolvingChainIndex = 1;
        Check(_ai.OnSelectCard(new[] { field, body }, 1, 1, HintMsg.ToGrave, false).Single() == body,
            "Verdict opens the Extra Monster Zone by sending Enlisted");
        _duel.Fields[0].MonsterZone[5] = null;
        Put(Enlisted, L.Grave, 3);
        Check(Pick(HintMsg.ToField, L.Extra, Shatranga, Bastion) == Bastion,
            "Place Bastion to extend through Shatranga");
        End();
        Put(Bastion, L.SpellZone, 2);
        Put(Shatranga, L.SpellZone, 3);
        Link(Put(E4, L.SpellZone));
        _duel.SolvingChainIndex = 1;
        Check(Pick(HintMsg.ToField, L.Deck, Problem, Endgame) == Endgame, "Replace Problem with Endgame");
        _duel.Fields[0].SpellZone[5] = null;
        var endgame = Put(Endgame, L.SpellZone, 5);
        Check(Pick(HintMsg.SpSummon, L.Extra, Destrier, Enlisted) == Enlisted, "Commit the second Enlisted");
        Put(Enlisted, L.MonsterZone, 5);
        Check(Pick(HintMsg.ToField, L.Extra, Shatranga, Destrier) == Destrier, "Place the fourth piece");
        End();
        _duel.Fields[0].SpellZone[0] = null;
        Link(Put(Destrier, L.SpellZone, 4), 1);
        _duel.SolvingChainIndex = 1;
        Check(Pick(HintMsg.AddToHand, L.Deck, Score, Opposition) == Opposition,
            "Search Opposition directly in the completed Standby line");
        End();
        Check(_ai.OnSelectEffectYn(endgame, Endgame * 16 + 1), "Draw on the opponent Standby with a full deck");
        var deck = _duel.Fields[0].Deck;
        while (deck.Count > 3)
            deck.RemoveAt(deck.Count - 1);
        Check(!_ai.OnSelectEffectYn(endgame, Endgame * 16 + 1), "Reserve the last three draws for normal turns");
    }

    private static void SecondTurnPressure()
    {
        Start();
        _duel.Turn = 2;
        _ai.OnNewTurn();
        Put(14558127, L.MonsterZone, 0, 1);
        Put(97268402, L.MonsterZone, 1, 1);
        var tuner = Put(Enlisted, L.MonsterZone, 5);
        var destrier = Put(Destrier, L.MonsterZone, 0);
        Put(Bastion, L.MonsterZone, 1);
        var main = SynchroOffer(Hyperion, 22850702, 31114334);
        main.CanBattlePhase = true;
        var action = _ai.OnSelectIdleCmd(main);
        Check(action.Action == MainPhaseAction.MainAction.SpSummon && action.Index == 2,
            "Kusanagi can attack both exposed monsters for lethal");
        Check(_ai.OnSelectCard(new[] { _duel.Fields[0].MonsterZone[1], tuner, destrier },
            2, 2, HintMsg.SynchroMaterial, false).All(c => c == tuner || c == destrier),
            "Kusanagi uses the level seven partner while keeping Bastion");
        Start();
        _duel.Turn = 2;
        _ai.OnNewTurn();
        Put(89631139, L.MonsterZone, 0, 1);
        Put(Enlisted, L.MonsterZone, 5);
        Put(Bastion, L.MonsterZone, 0);
        main = SynchroOffer(Hyperion, 22850702);
        main.CanBattlePhase = true;
        _duel.Fields[1].LifePoints = 3400;
        action = _ai.OnSelectIdleCmd(main);
        Check(action.Action == MainPhaseAction.MainAction.SpSummon && action.Index == 1,
            "Chaos Angel can banish the blocker before a direct lethal attack");
    }

    private static void DrollAfterVerdict()
    {
        Start();
        var field = Put(Problem, L.SpellZone, 5);
        var first = Put(Verdict, L.Grave);
        first.LastLocation = L.Hand;
        _ai.OnMove(first, 0, (int)L.Hand, 0, (int)L.Grave);
        Put(Enlisted, L.MonsterZone, 5);
        Put(Destrier, L.SpellZone);
        var opposition = Put(Opposition, L.Hand);
        Check(!_ai.OnSelectEffectYn(first, Verdict * 16 + 1),
            "Leave the graveyard trap available during the search response window");
        Link(Card(94145021, L.Grave, 1));
        Resolve(false);
        var main = Offer(first, opposition);
        main.ActivableDescs[0] = Verdict * 16 + 1;
        var action = _ai.OnSelectIdleCmd(main);
        Check(action.Action == MainPhaseAction.MainAction.Activate && action.Index == 1,
            "Under Droll use Opposition to supply a recoverable second trap");
        _duel.Fields[0].Hand.Remove(opposition);
        Link(Put(Opposition, L.SpellZone, 1));
        _duel.SolvingChainIndex = 1;
        Check(Pick(HintMsg.Select, L.Extra, Bastion, Destrier, Castellan) == Castellan,
            "With Destrier placed, choose Castellan alongside Seneschal");
        Resolve(false);
        _duel.Fields[0].SpellZone[1] = null;
        Link(Put(Castellan, L.SpellZone, 1), 1);
        _duel.SolvingChainIndex = 1;
        Check(Pick(HintMsg.ToGrave, L.Deck, Disturbance, Verdict) == Verdict,
            "Send the second Verdict after Droll blocks Disturbance");
        Resolve(false);
        var second = Put(Verdict, L.Grave, 1);
        Put(Bastion, L.MonsterZone);
        Check(_ai.OnSelectEffectYn(first, Verdict * 16 + 1), "Use Verdict when both traps are present");
        Link(first, 1);
        _duel.SolvingChainIndex = 1;
        Check(_ai.OnSelectCard(new[] { _duel.Fields[0].SpellZone[0], field }, 1, 1, HintMsg.ToGrave, false)
            .Single() == field, "Spend the field instead of a placed piece");
        Resolve(false);
        _duel.Fields[0].Graveyard.Remove(first);
        _duel.Fields[0].SpellZone[5] = null;
        Put(Bastion, L.SpellZone, 2);
        Link(Put(Shatranga, L.SpellZone, 3), 1);
        _duel.SolvingChainIndex = 1;
        Check(_ai.OnSelectCard(new[] { Card(E4, L.Deck), second }, 1, 1, HintMsg.AddToHand, false)
            .Single() == second, "Recover the remaining Verdict from the graveyard under Droll");
        End();
    }

    private static void PlainStandbyRecovery()
    {
        Start();
        _duel.Player = 1;
        _duel.Phase = DuelPhase.Standby;
        Put(Problem, L.SpellZone, 5);
        Put(Castellan, L.SpellZone, 1);
        Put(Bastion, L.SpellZone, 2);
        Put(Destrier, L.Grave);
        var used = Put(E4, L.Grave, 1);
        Link(Put(Shatranga, L.SpellZone, 3), 1);
        _duel.SolvingChainIndex = 1;
        Check(_ai.OnSelectCard(new[] { Card(E4, L.Deck), Card(Verdict, L.Deck), used },
            1, 1, HintMsg.AddToHand, false).Single() == used, "Recover the exact e4 copy spent before Destrier");
        End();
        _duel.Fields[0].Graveyard.Remove(used);
        _duel.Fields[0].SpellZone[5] = null;
        Put(Endgame, L.SpellZone, 5);
        Put(Enlisted, L.MonsterZone, 5);
        Link(Put(Destrier, L.SpellZone, 4), 1);
        _duel.SolvingChainIndex = 1;
        Check(Pick(HintMsg.AddToHand, L.Deck, Opposition, Score) == Score,
            "Plain e4 keeps the Strategy Score bridge");
        End();
    }

    private static void LegatiaAccess()
    {
        const int legatia = 15982593;
        Start();
        _duel.Turn = 2;
        _ai.OnNewTurn();
        Put(89631139, L.MonsterZone, 0, 1);
        var tuner = Put(Enlisted, L.MonsterZone, 5);
        var partner = Put(Shatranga, L.MonsterZone, 0);
        var placed = Put(Shatranga, L.SpellZone, 2);
        var main = SynchroOffer(legatia);
        main.CanBattlePhase = true;
        var action = _ai.OnSelectIdleCmd(main);
        Check(action.Action == MainPhaseAction.MainAction.SpSummon && action.Index == 0,
            "Enlisted and Shatranga can reach Legatia against an attacker");
        Check(_ai.OnSelectCard(new[] { placed, partner, tuner }, 2, 2, HintMsg.SynchroMaterial, false)
            .All(c => c == tuner || c == partner), "Use the monster Shatranga for Legatia");
        foreach (bool droll in new[] { false, true })
        {
            Start();
            if (droll)
            {
                Link(Card(94145021, L.Grave, 1));
                Resolve(false);
            }
            var summoned = Put(legatia, L.MonsterZone);
            Check(_ai.OnSelectEffectYn(summoned, legatia * 16) != droll,
                droll ? "Droll prevents the optional Legatia draw" : "Take the available Legatia draw");
        }
    }

    private static void BackrowCompetition(bool unknown, bool negated)
    {
        Start();
        _duel.Turn = 2;
        _ai.OnNewTurn();
        Put(89631139, L.MonsterZone, 0, 1);
        if (unknown)
        {
            var set = new ClientCard(0, L.SpellZone, 2, (int)CardPosition.FaceDownDefence) { Controller = 1 };
            _duel.AddCard(L.SpellZone, set, 1, 2, set.Position, 0);
        }
        var problem = Put(Problem, L.Hand);
        var opposition = Put(Opposition, L.Hand, 1);
        Put(59438930, L.Hand, 2);
        var main = Offer(opposition, problem);
        main.CanBattlePhase = true;
        var action = _ai.OnSelectIdleCmd(main);
        Check(action.Action == MainPhaseAction.MainAction.Activate && action.Index == (unknown ? 1 : 0),
            unknown ? "Test an unknown backrow with Problem before Opposition"
                : "With a clear backrow, lead Opposition to secure a cost");
        if (!unknown)
            return;
        _duel.Fields[0].Hand.Remove(problem);
        problem = Put(Problem, L.SpellZone, 5);
        _ai.OnMove(problem, 0, (int)L.Hand, 0, (int)L.SpellZone);
        Link(problem);
        Resolve(negated);
        if (negated)
        {
            _duel.Fields[0].SpellZone[5] = null;
            Put(Problem, L.Grave);
        }
        main = Offer(opposition);
        main.CanBattlePhase = true;
        action = _ai.OnSelectIdleCmd(main);
        Check(action.Action == MainPhaseAction.MainAction.Activate && action.Index == 0,
            negated ? "Fall back to solo Opposition after losing Problem"
                : "Use Opposition to supply the missing discard");
        if (negated)
            return;
        _duel.Fields[0].Hand.Remove(opposition);
        Link(Put(Opposition, L.SpellZone));
        _duel.SolvingChainIndex = 1;
        Check(Pick(HintMsg.Select, L.Extra, Castellan, Bastion, Destrier) == Destrier,
            "Place Destrier to search for a discard");
        Resolve(false);
        Link(Put(Destrier, L.SpellZone, 1), 1);
        _duel.SolvingChainIndex = 1;
        Check(Pick(HintMsg.AddToHand, L.Deck, 59062857, Score) == Score,
            "Preserve the Score search when only a monster is in hand");
        End();
    }

    private static void VerdictWithoutDroll()
    {
        Start();
        Put(Problem, L.SpellZone, 5);
        var first = Put(Verdict, L.Grave);
        first.LastLocation = L.Hand;
        _ai.OnMove(first, 0, (int)L.Hand, 0, (int)L.Grave);
        Put(Enlisted, L.MonsterZone, 5);
        Put(Destrier, L.SpellZone);
        var opposition = Put(Opposition, L.Hand);
        var main = Offer(first, opposition);
        main.ActivableDescs[0] = Verdict * 16 + 1;
        var action = _ai.OnSelectIdleCmd(main);
        Check(action.Action == MainPhaseAction.MainAction.Activate && action.Index == 0,
            "With search live, spend Verdict before Opposition");
        _duel.Fields[0].Graveyard.Remove(first);
        Link(Put(Verdict, L.Removed), 1);
        _duel.SolvingChainIndex = 1;
        Check(Pick(HintMsg.ToGrave, L.SpellZone, Destrier, Problem) == Problem, "Spend the field slot");
        _duel.Fields[0].SpellZone[5] = null;
        Put(Problem, L.Grave);
        Resolve(false);
        Link(Put(Bastion, L.SpellZone, 1), 1);
        Resolve(false);
        Link(Put(Shatranga, L.SpellZone, 2), 1);
        _duel.SolvingChainIndex = 1;
        Check(Pick(HintMsg.AddToHand, L.Deck, E4, Verdict) == Verdict,
            "Search Verdict when Opposition will reserve the last slot for a trap");
        End();
    }

    private const int ChaosAngel = 22850702, ChaosMax = 55410871, Obelisk = 10000000;
    private const int Destorbim = 94641726, Kusanagi = 31114334;
    private const int BlueEyes = 89631139, DarkMagician = 46986414, CelticGuardian = 91152256;

    private static void AttackChoice(int id, int life, bool replay, bool defence = false, bool disabled = false)
    {
        Start();
        _duel.Turn = 3;
        _duel.Phase = DuelPhase.BattleStep;
        _duel.Fields[1].LifePoints = life;
        _ai.OnNewTurn();
        _ai.OnNewPhase();
        var boss = Put(id, L.MonsterZone);
        if (disabled)
            typeof(ClientCard).GetProperty("Disabled").SetValue(boss, 1);
        var wall = Put(DarkMagician, L.MonsterZone, 0, 1);
        var weak = Put(CelticGuardian, L.MonsterZone, 1, 1);
        if (defence)
            weak.Position = (int)CardPosition.FaceUpDefence;
        var battle = _duel.BattlePhase = new BattlePhase { CanMainPhaseTwo = true };
        battle.AttackableCards.Add(boss);
        if (replay)
        {
            _duel.Fields[0].BattlingMonster = boss;
            Check(_ai.OnSelectBattleReplay(), "Resume the attack against the changed board");
        }
        else
            Check(_ai.OnSelectBattleCmd(battle).Action == BattlePhaseAction.BattleAction.Attack,
                "Attack with the offered boss " + id);
        var offered = replay ? new[] { weak, wall } : new[] { wall, weak };
        var chosen = _ai.OnSelectCard(offered, 1, 1, HintMsg.AttackTarget, true).Single();
        bool lethal = defence
            ? id == Kusanagi && !disabled && boss.Attack - weak.Defense >= life
            : boss.Attack - weak.Attack >= life;
        Check(chosen == (lethal ? weak : wall),
            "Check lethal damage and piercing over Celtic Guardian, attacker " + id + ", LP " + life);
    }

    private static ClientCard Blocker(int id, bool disabled)
    {
        var card = Put(id, L.MonsterZone, 0, 1);
        if (disabled)
            typeof(ClientCard).GetProperty("Disabled").SetValue(card, 1);
        return card;
    }

    private static void RemovalPlan(int id, bool disabled, bool reverse)
    {
        Start();
        _duel.Turn = 2;
        _ai.OnNewTurn();
        _duel.Fields[1].LifePoints = 3400;
        Blocker(id, disabled);
        var tuner = Put(Enlisted, L.MonsterZone, 5);
        var partner = Put(Bastion, L.MonsterZone);
        var main = reverse ? SynchroOffer(ChaosAngel, Hyperion) : SynchroOffer(Hyperion, ChaosAngel);
        main.CanBattlePhase = true;
        var action = _ai.OnSelectIdleCmd(main);
        bool protectedTarget = !disabled && (id == ChaosMax || id == Obelisk || id == Destorbim);
        Check(action.Action == MainPhaseAction.MainAction.SpSummon
            && main.SpecialSummonableCards[action.Index].Id == (protectedTarget ? Hyperion : ChaosAngel),
            "Count a direct Chaos Angel attack only after a legal banish, enemy " + id + ", disabled " + disabled);
        var materials = _ai.OnSelectCard(new[] { partner, tuner }, 2, 2, HintMsg.SynchroMaterial, false);
        Check(materials.Count == 2 && materials.Contains(tuner) && materials.Contains(partner),
            "Spend the offered Enlisted and Bastion");
    }

    private static void RemovalResponse(int bossId, int id, bool disabled, bool backrow = false)
    {
        Start();
        _duel.Turn = 3;
        _ai.OnNewTurn();
        var blocker = Blocker(id, disabled);
        var boss = Put(bossId, L.MonsterZone, 5);
        ClientCard target = disabled || id == BlueEyes ? blocker : null;
        if (backrow)
        {
            target = new ClientCard(0, L.SpellZone, 1, (int)CardPosition.FaceDownDefence) { Controller = 1 };
            _duel.AddCard(L.SpellZone, target, 1, 1, target.Position, 0);
        }

        bool hyperion = bossId == Hyperion;
        int offset = hyperion ? 1 : 2;
        ClientCard fuel = null;
        if (hyperion)
        {
            fuel = Put(Enlisted, L.Grave);
            Link(Put(23434538, L.Grave, 0, 1));
        }
        bool use = hyperion
            ? _ai.OnSelectChain(new[] { boss }, new[] { Hyperion * 16 + 1 }, new[] { false }) == 0
            : _ai.OnSelectEffectYn(boss, ChaosAngel * 16 + 2);
        Check(use == (target != null),
            "Require an opposing banish target for " + bossId + ", enemy " + id
            + ", disabled " + disabled + ", backrow " + backrow);
        if (use)
        {
            Link(boss, offset);
            if (hyperion)
                Check(_ai.OnSelectCard(new[] { fuel }, 1, 1, HintMsg.Remove, false).Single() == fuel,
                    "Pay Enlisted only after accepting the response");
            // A protected monster is absent from the actual target prompt.
            Check(_ai.OnSelectCard(new[] { boss, target }, 1, 1, HintMsg.Remove, false).Single() == target,
                "Select the enemy card over the activating monster");
        }
        End();
    }

    public static void Main(string[] args)
    {
        Config.Load(new string[0]);
        NamedCardsManager.Init(args.Single());
        HyperionRoute();
        SecondAndSolo();
        Interruptions();
        AlternatePrintsAndColumns();
        ReserveHyperionCost();
        PlacementLimits();
        DrollAfterVerdict();
        VerdictWithoutDroll();
        BackrowCompetition(false, false);
        BackrowCompetition(true, false);
        BackrowCompetition(true, true);
        DoubleStandby();
        PlainStandbyRecovery();
        LegatiaAccess();
        SecondTurnPressure();
        OpeningCompetition(false);
        OpeningCompetition(true);
        MaterialBoundaries();
        DominusLock(false, false);
        DominusLock(true, true);
        DominusLock(true, false);
        DominusLock(true, false, true);
        DominusLock(false, false, true);
        DominusLock(true, true, true);
        AttackChoice(ChaosAngel, 1200, false);
        AttackChoice(Hyperion, 1200, false);
        AttackChoice(ChaosAngel, 2700, false);
        AttackChoice(Hyperion, 2700, false);
        AttackChoice(ChaosAngel, 2100, true);
        AttackChoice(Hyperion, 1800, true);
        AttackChoice(Hyperion, 1200, false, true);
        RemovalPlan(BlueEyes, false, false);
        RemovalPlan(ChaosMax, false, false);
        RemovalPlan(Obelisk, false, true);
        RemovalPlan(ChaosMax, true, true);
        RemovalPlan(Obelisk, true, false);
        RemovalResponse(ChaosAngel, ChaosMax, false);
        RemovalResponse(ChaosAngel, Obelisk, false);
        RemovalResponse(ChaosAngel, ChaosMax, true);
        RemovalResponse(ChaosAngel, Obelisk, true);
        RemovalResponse(ChaosAngel, BlueEyes, false);
        RemovalResponse(ChaosAngel, ChaosMax, false, true);
        RemovalResponse(ChaosAngel, Seneschal, false);
        RemovalResponse(Hyperion, ChaosMax, false);
        RemovalResponse(Hyperion, Obelisk, false);
        RemovalResponse(Hyperion, ChaosMax, true);
        RemovalResponse(Hyperion, Obelisk, true);
        RemovalResponse(Hyperion, BlueEyes, false);
        RemovalResponse(Hyperion, Obelisk, false, true);
        RemovalResponse(Hyperion, Seneschal, false);
        AttackChoice(Kusanagi, 1800, false, true, false);
        AttackChoice(Kusanagi, 1800, false, true, true);
        RemovalPlan(Destorbim, false, false);
        RemovalPlan(Destorbim, true, true);
        RemovalResponse(ChaosAngel, Destorbim, false);
        RemovalResponse(ChaosAngel, Destorbim, true);
        RemovalResponse(Hyperion, Destorbim, false);
        RemovalResponse(Hyperion, Destorbim, true);
        RemovalResponse(ChaosAngel, Destorbim, false, true);
        RemovalResponse(Hyperion, Destorbim, false, true);
        Console.WriteLine("Passed " + _checks + " Angelechy synthetic checks");
    }
}
