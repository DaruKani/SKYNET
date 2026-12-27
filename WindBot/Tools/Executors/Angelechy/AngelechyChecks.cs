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
        foreach (string key in new[] { "Type", "Level", "Attack", "Defense", "Race" })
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
        Console.WriteLine("Passed " + _checks + " Angelechy synthetic checks");
    }
}
