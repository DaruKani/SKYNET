using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Web.Script.Serialization;

// Offline model checks only. This executable does not start an ocgcore duel and
// cannot establish engine legality or competitive strength.
internal static class SkyStrikerPlannerChecks
{
    private const BindingFlags Flags = BindingFlags.Public | BindingFlags.NonPublic |
        BindingFlags.Static | BindingFlags.Instance;
    private static Type ExecutorType;
    private static Type StateType;
    private static Type PlannerType;
    private static readonly List<Dictionary<string, object>> Results =
        new List<Dictionary<string, object>>();

    private static void Set(object target, string name, object value)
    {
        StateType.GetField(name, Flags).SetValue(target, value);
    }

    private static object Get(object target, string name)
    {
        FieldInfo field = target.GetType().GetField(name, Flags);
        return field == null
            ? target.GetType().GetProperty(name, Flags).GetValue(target, null)
            : field.GetValue(target);
    }

    private static object BaseState()
    {
        object state = Activator.CreateInstance(StateType, true);
        Set(state, "MainPhase", true);
        Set(state, "Main1", true);
        Set(state, "Turn1", true);
        Set(state, "NormalAvailable", true);
        Set(state, "DeckRaye", true);
        Set(state, "DeckRoze", true);
        Set(state, "DeckEngage", true);
        Set(state, "DeckHornet", true);
        Set(state, "DeckLinkage", true);
        Set(state, "DeckWidow", true);
        Set(state, "DeckLemnisgate", true);
        Set(state, "DeckMultirole", true);
        Set(state, "ExtraZero", true);
        Set(state, "ExtraKagari", true);
        Set(state, "ExtraBridge", true);
        Set(state, "ExtraHayate", true);
        Set(state, "ExtraShizuku", true);
        Set(state, "EnemyLife", 8000);
        Set(state, "DeckCount", 35);
        return state;
    }

    private static object Plan(object state)
    {
        return PlannerType.GetMethod("Plan", Flags).Invoke(null,
            new[] { state, (object)CancellationToken.None });
    }

    private static void SetExtra(object state, string kind)
    {
        Set(state, "ExtraKind", Enum.Parse(StateType.GetField("ExtraKind", Flags).FieldType, kind));
    }

    private static int ActionMask(string kind)
    {
        Type actionType = ExecutorType.GetNestedType("SkyStrategicActionKind", Flags);
        return 1 << Convert.ToInt32(Enum.Parse(actionType, kind));
    }

    private static void Record(string name, bool passed)
    {
        Results.Add(new Dictionary<string, object> { { "name", name }, { "passed", passed } });
        Console.WriteLine((passed ? "PASS " : "FAIL ") + name);
    }

    private static object Transition(object state, string kind)
    {
        var moves = (IEnumerable)PlannerType.GetMethod("Expand", Flags).Invoke(null,
            new[] { state, (object)CancellationToken.None });
        object move = moves.Cast<object>().First(item =>
            Get(Get(item, "Action"), "Kind").ToString() == kind);
        return Get(move, "After");
    }

    private static void CheckPlanningHorizon(Assembly assembly)
    {
        object otk = BaseState();
        Set(otk, "Turn1", false);
        Set(otk, "HandRaye", true);
        Set(otk, "HandLinkage", true);
        Check("Raye plus Linkage plans the battle starter before spending Zero",
            otk, "NormalRaye", 0, "LinkBattleStarter");
        Record("Normal summon route projects the full 8000 battle line",
            (int)PlannerType.GetMethod("GetPreparedBattleDamage", Flags).Invoke(null,
                new[] { Get(((IList)Get(Plan(otk), "Steps")).Cast<object>().Last(), "After") }) >= 8000);

        object risk = BaseState();
        Set(risk, "HandPot", true);
        Set(risk, "HandRoze", true);
        Set(risk, "PotPermitted", false);
        Set(risk, "RootActionMask", ActionMask("ActivatePot") | ActionMask("NormalRoze"));
        Check("Rejected Pot risk cannot deadlock the offered Roze setup", risk, "NormalRoze", 0);
        object pair = BaseState();
        SetExtra(pair, "Kagari");
        Set(pair, "ExtraAceId", 63288573);
        Set(pair, "ExtraFire", true);
        Set(pair, "ExtraKagari", false);
        Set(pair, "HandRoze", true);
        Set(pair, "RootActionMask", ActionMask("NormalRoze"));
        Check("Project Roze plus existing Kagari through Zero search", pair,
            "NormalRoze", 0, "LinkZero", "ResolveZeroSearch");

        object rotate = BaseState();
        SetExtra(rotate, "Bridge");
        Set(rotate, "ExtraAceId", 25072579);
        Set(rotate, "GraveEngage", true);
        Set(rotate, "GraveEngageCopies", 1);
        Set(rotate, "GraveSpells", 1);
        Set(rotate, "RootActionMask", ActionMask("LinkKagari"));
        Check("Rotate Amatsu through Kagari, recover Engage and finish Shizuku",
            rotate, "LinkKagari", 0, "ActivateEngage", "LinkShizuku");

        object rota = BaseState();
        Set(rota, "HandReinforcement", true);
        Set(rota, "DeckRaye", false);
        Set(rota, "MainRaye", 1);
        Set(rota, "RootActionMask", ActionMask("ActivateReinforcement"));
        Check("ROTA can find Roze with an occupied MMZ", rota, "ActivateReinforcement", 0);

        object locked = BaseState();
        Set(locked, "CanSearch", false);
        Set(locked, "CanDraw", false);
        Set(locked, "HandEngage", true);
        Set(locked, "HandPot", true);
        Set(locked, "HandReinforcement", true);
        Set(locked, "HandRaye", true);
        Check("Resolved Droll replans through Raye without fictional search or draw",
            locked, "NormalRaye", 0);
        Record("Droll route contains no deck search or Pot",
            !RouteKinds(Plan(locked)).Any(kind => kind == "ActivateEngage" ||
                kind == "ActivateReinforcement" || kind == "ActivatePot"));
        SetExtra(locked, "Zero");
        Set(locked, "PendingZeroSearch", true);
        Set(locked, "GraveEngage", true);
        Set(locked, "GraveEngageCopies", 1);
        Set(locked, "GraveSpells", 1);
        object recovered = Transition(locked, "ResolveZeroSearch");
        Record("Droll still permits Zero to recover grave Engage instead of Deck Engage",
            !(bool)Get(recovered, "GraveEngage") && (bool)Get(recovered, "DeckEngage"));

        object blockedEngage = BaseState();
        Set(blockedEngage, "HandEngage", true);
        Set(blockedEngage, "HandRaye", true);
        Set(blockedEngage, "RootActionMask", ActionMask("NormalRaye"));
        Check("Unavailable Engage replans through the offered normal summon",
            blockedEngage, "NormalRaye", 0, "RayeTagZero", "ResolveZeroSearch");
        Set(blockedEngage, "RootActionMask", 0);
        Check("No offered modeled action cannot reserve a fictional route",
            blockedEngage, "None", 0);

        // Exercise the live offer adapter using real protocol-model classes.
        Type mainType = assembly.GetType("WindBot.Game.MainPhase", true);
        Type cardType = assembly.GetType("WindBot.Game.ClientCard", true);
        object main = Activator.CreateInstance(mainType);
        object raye = System.Runtime.Serialization.FormatterServices.GetUninitializedObject(cardType);
        cardType.GetProperty("Id", Flags).SetValue(raye, 26077387, null);
        ((IList)mainType.GetProperty("SummonableCards").GetValue(main, null)).Add(raye);
        int offered = (int)ExecutorType.GetMethod("BuildStrategicRootOffers", Flags)
            .Invoke(null, new object[] { main, 0 });
        Record("Live offer adapter exposes Raye without inventing Engage or Extra summons",
            offered == ActionMask("NormalRaye"));

        object stranded = BaseState();
        SetExtra(stranded, "Kagari");
        Set(stranded, "HandHornet", true);
        Set(stranded, "HandWidow", true);
        Set(stranded, "ExtraBridge", false);
        Set(stranded, "RootActionMask", ActionMask("ActivateHornet"));
        Check("Do not spend Hornet into an unclearable Main Zone",
            stranded, "None", 0);
        object holdPlan = Plan(stranded);
        Record("Holding retains a rejected-action mask for executor dispatch",
            ((int)Get(holdPlan, "ConsideredRootActions") & ActionMask("ActivateHornet")) != 0);

        object zero = BaseState();
        SetExtra(zero, "Zero");
        Set(zero, "PendingZeroSearch", true);
        Set(zero, "GraveEngage", true);
        Set(zero, "GraveEngageCopies", 1);
        Set(zero, "GraveSpells", 3);
        object searched = Transition(zero, "ResolveZeroSearch");
        Record("Zero takes Deck Engage to retain three grave spells",
            (int)Get(searched, "GraveSpells") == 3 && (bool)Get(searched, "GraveEngage") &&
            !(bool)Get(searched, "DeckEngage"));
        Set(zero, "GraveSpells", 4);
        searched = Transition(zero, "ResolveZeroSearch");
        Record("Zero recovers grave Engage once three other spells remain",
            (int)Get(searched, "GraveSpells") == 3 && !(bool)Get(searched, "GraveEngage") &&
            (bool)Get(searched, "DeckEngage"));
        Set(zero, "GraveEngageCopies", 2);
        searched = Transition(zero, "ResolveZeroSearch");
        Record("Multiple grave Engages do not masquerade as other spells",
            (int)Get(searched, "GraveSpells") == 4 && !(bool)Get(searched, "DeckEngage"));

        object token = BaseState();
        Set(token, "MainToken", 1);
        object linked = Transition(token, "LinkKagari");
        Record("Token Link material cannot supply a grave monster",
            (int)Get(linked, "GraveAceMonsters") == 0);

        object fuel = BaseState();
        Set(fuel, "HandHornet", true);
        Set(fuel, "HandLinkageFuelId", 52340444);
        object activated = Transition(fuel, "ActivateHornet");
        Record("Spent Hornet cannot also be set as the same Linkage fuel",
            (int)Get(activated, "HandLinkageFuelId") == 0);
        Set(fuel, "HandLinkage", true);
        object set = Transition(fuel, "SetLinkageFuel");
        Record("Hornet committed as fuel is no longer available as a token starter",
            !(bool)Get(set, "HandHornet") && (bool)Get(set, "FieldFuel"));

        object battle = BaseState();
        Set(battle, "Turn1", false);
        SetExtra(battle, "Bridge");
        Set(battle, "BattleStarterAttack", 1500);
        Set(battle, "HandEngage", true);
        Set(battle, "HandWidow", true);
        Set(battle, "LemnisgateLive", true);
        Set(battle, "GraveSpells", 3);
        Set(battle, "GraveAceMonsters", 2);
        Check("Prepared 8000 line searches Linkage before more setup", battle,
            "ActivateEngage", 9726840);
        Set(battle, "HandLinkage", true);
        int damage = (int)PlannerType.GetMethod("GetPreparedBattleDamage", Flags)
            .Invoke(null, new[] { battle });
        Set(battle, "DeckRoze", false);
        int missingRoze = (int)PlannerType.GetMethod("GetPreparedBattleDamage", Flags)
            .Invoke(null, new[] { battle });
        Record("OTK projection needs both Raye and Roze access", damage == 8000 && missingRoze == 0);
        Set(battle, "DeckRoze", true);
        Set(battle, "MainOther", 1);
        Record("Blocked Main Zone invalidates the prepared Linkage battle line",
            (int)PlannerType.GetMethod("GetPreparedBattleDamage", Flags)
                .Invoke(null, new[] { battle }) == 0);

        object followUp = BaseState();
        Set(followUp, "HandHornet", true);
        int available = (int)PlannerType.GetMethod("GetFollowUpValue", Flags)
            .Invoke(null, new[] { followUp });
        Set(followUp, "ExtraZero", false);
        Set(followUp, "ExtraKagari", false);
        Set(followUp, "ExtraBridge", false);
        Set(followUp, "ExtraShizuku", false);
        Record("Next-turn starter value requires an available Extra Deck route",
            available > 0 && (int)PlannerType.GetMethod("GetFollowUpValue", Flags)
                .Invoke(null, new[] { followUp }) == 0);
    }

    private static object FixtureCard(Assembly assembly, int id, string location)
    {
        Type cardType = assembly.GetType("WindBot.Game.ClientCard", true);
        Type locationType = cardType.GetProperty("Location").PropertyType;
        object card = Activator.CreateInstance(cardType,
            new object[] { 0, Enum.Parse(locationType, location), 0, 1 });
        cardType.GetProperty("Id", Flags).SetValue(card, id, null);
        cardType.GetProperty("Type", Flags).SetValue(card, 2, null); // synthetic Spell metadata
        return card;
    }

    private static void CheckAlternatePrints(Assembly assembly)
    {
        int[] prints = { 32807848, 37351134, 26077389, 9726841, 38817296, 71599346, 98338153,
            8491309, 63288574, 90673289 };
        int[] originals = { 32807846, 37351133, 26077387, 9726840, 38817295, 71599345, 98338152,
            8491308, 63288573, 90673288 };
        MethodInfo normalize = ExecutorType.GetMethod("ArtworkDescription", Flags);
        for (int i = 0; i < prints.Length; i++)
        {
            object card = DatabaseFixtureCard(assembly, prints[i], i < 7 ? "Hand" : "Extra");
            int id = (int)card.GetType().GetMethod("GetNonAltartCode").Invoke(card, null);
            int desc = (int)normalize.Invoke(null, new object[] { prints[i] * 16 + 2 });
            Record("Artwork selection and effect index " + prints[i], id == originals[i] &&
                desc == originals[i] * 16 + 2 && (int)Get(card, "Id") == prints[i]);
        }
        Record("Unknown effect description remains unknown", (int)normalize.Invoke(null, new object[] { -1 }) == -1);
    }

    private static void CheckZeroSearchCallback(Assembly assembly)
    {
        object duel = Activator.CreateInstance(assembly.GetType("WindBot.Game.Duel", true));
        Array fields = (Array)duel.GetType().GetProperty("Fields").GetValue(duel, null);
        for (int i = 0; i < fields.Length; i++)
            fields.GetValue(i).GetType().GetMethod("Init").Invoke(fields.GetValue(i),
                new object[] { 0, 0, i });
        object executor = Activator.CreateInstance(ExecutorType, new object[] { null, duel });
        object deckEngage = FixtureCard(assembly, 63166095, "Deck");
        object graveEngage = FixtureCard(assembly, 63166095, "Grave");
        IList offered = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(deckEngage.GetType()));
        // Deliberately put grave first: the old planner override bypassed location ordering.
        offered.Add(graveEngage);
        offered.Add(deckEngage);
        object bot = fields.GetValue(0);
        object knownOwnDeck = Activator.CreateInstance(typeof(List<>).MakeGenericType(
            assembly.GetType("YGOSharp.OCGWrapper.NamedCard", true)));
        bot.GetType().GetMethod("SetInitialDeck").Invoke(bot, new[] { knownOwnDeck });
        IList grave = (IList)bot.GetType().GetProperty("Graveyard").GetValue(bot, null);
        grave.Add(graveEngage);
        grave.Add(FixtureCard(assembly, 98338152, "Grave"));
        grave.Add(FixtureCard(assembly, 52340444, "Grave"));
        FieldInfo pending = ExecutorType.GetField("StrategicSearchTargetPending", Flags);
        MethodInfo select = ExecutorType.GetMethod("SelectZeroSearch", Flags);
        pending.SetValue(executor, 63166095);
        IList selected = (IList)select.Invoke(executor, new object[] { offered, 1, 1 });
        Record("Zero selection callback honors Deck preference despite a planned Engage ID",
            selected.Count == 1 && selected[0] == deckEngage && (int)pending.GetValue(executor) == 0);
        grave.Add(FixtureCard(assembly, 9726840, "Grave"));
        pending.SetValue(executor, 63166095);
        selected = (IList)select.Invoke(executor, new object[] { offered, 1, 1 });
        Record("Next Zero callback re-evaluates grave threshold and clears its pending target",
            selected.Count == 1 && selected[0] == graveEngage && (int)pending.GetValue(executor) == 0);

        duel.GetType().GetProperty("Turn").SetValue(duel, 1, null);
        PropertyInfo phase = duel.GetType().GetProperty("Phase");
        phase.SetValue(duel, Enum.Parse(phase.PropertyType, "Main1"), null);
        object hornet = FixtureCard(assembly, 52340444, "Hand");
        IList hand = (IList)bot.GetType().GetProperty("Hand").GetValue(bot, null);
        hand.Add(hornet);
        hand.Add(FixtureCard(assembly, 98338152, "Hand"));
        object main = duel.GetType().GetProperty("MainPhase").GetValue(duel, null);
        ((IList)main.GetType().GetProperty("ActivableCards").GetValue(main, null)).Add(hornet);
        MethodInfo hornetHandler = ExecutorType.GetMethod("HornetDronesEffect", Flags);
        Record("Actual Hornet handler respects planner hold without any Extra Deck exit",
            !(bool)hornetHandler.Invoke(executor, null));

        object shizuku = FixtureCard(assembly, 90673288, "Extra");
        shizuku.GetType().GetProperty("Type", Flags).SetValue(shizuku, 0x4000021, null);
        ((IList)bot.GetType().GetProperty("ExtraDeck").GetValue(bot, null)).Add(shizuku);
        Record("Observed resource change retires hold and permits a completed Hornet route",
            (bool)hornetHandler.Invoke(executor, null));

        CheckLivePlannerDispatch(assembly);
    }

    private static void CheckLivePlannerDispatch(Assembly assembly)
    {
        object duel = Activator.CreateInstance(assembly.GetType("WindBot.Game.Duel", true));
        Array fields = (Array)Get(duel, "Fields");
        for (int i = 0; i < fields.Length; i++)
            fields.GetValue(i).GetType().GetMethod("Init").Invoke(fields.GetValue(i),
                new object[] { 0, 0, i });
        object bot = fields.GetValue(0);
        object knownDeck = Activator.CreateInstance(typeof(List<>).MakeGenericType(
            assembly.GetType("YGOSharp.OCGWrapper.NamedCard", true)));
        bot.GetType().GetMethod("SetInitialDeck").Invoke(bot, new[] { knownDeck });
        duel.GetType().GetProperty("Turn").SetValue(duel, 1, null);
        PropertyInfo phase = duel.GetType().GetProperty("Phase");
        phase.SetValue(duel, Enum.Parse(phase.PropertyType, "Main1"), null);
        object executor = Activator.CreateInstance(ExecutorType, new object[] { null, duel });
        IList hand = (IList)Get(bot, "Hand");
        object raye = FixtureCard(assembly, 26077387, "Hand");
        object roze = FixtureCard(assembly, 37351133, "Hand");
        hand.Add(raye);
        hand.Add(roze);
        IList extra = (IList)Get(bot, "ExtraDeck");
        object kagari = FixtureCard(assembly, 63288573, "Extra");
        kagari.GetType().GetProperty("Type", Flags).SetValue(kagari, 0x4000021, null);
        extra.Add(kagari);
        ((IList)Get(bot, "Graveyard")).Add(FixtureCard(assembly, 63166095, "Grave"));
        object main = Get(duel, "MainPhase");
        IList summons = (IList)Get(main, "SummonableCards");
        summons.Add(roze);
        Record("Live Roze handler executes its offered route even with Raye in hand",
            (bool)ExecutorType.GetMethod("RozeSummon", Flags).Invoke(executor, null));
        Record("Live Raye handler does not compete with the recommended Roze route",
            !(bool)ExecutorType.GetMethod("RayeSummon", Flags).Invoke(executor, null));

        summons.Clear();
        object linkage = FixtureCard(assembly, 9726840, "Hand");
        hand.Add(linkage);
        ((IList)Get(main, "ActivableCards")).Add(linkage);
        object zero = FixtureCard(assembly, 76072561, "Extra");
        zero.GetType().GetProperty("Type", Flags).SetValue(zero, 0x4000021, null);
        extra.Add(zero);
        ((Array)Get(bot, "SpellZone")).SetValue(FixtureCard(assembly, 34433770, "SpellZone"), 0);
        MethodInfo setCard = ExecutorType.GetMethod("SetCard", Flags);
        object activate = Enum.Parse(setCard.GetParameters()[0].ParameterType, "Activate");
        setCard.Invoke(executor, new[] { activate, linkage, (object)0, (object)(-1) });
        MethodInfo handler = ExecutorType.GetMethod("LinkageEffect", Flags);
        Record("Live Linkage handler completes its fuel route despite a retained Raye",
            (bool)handler.Invoke(executor, null));

        IList chain = (IList)Get(duel, "CurrentChain");
        IList info = (IList)Get(duel, "CurrentChainInfo");
        object snapshot = Activator.CreateInstance(assembly.GetType("WindBot.Game.ChainInfo", true),
            new[] { linkage, (object)0, (object)0 });
        chain.Add(linkage);
        info.Add(snapshot);
        phase.SetValue(duel, Enum.Parse(phase.PropertyType, "Battle"), null);
        Record("Live Linkage rejects a second own copy while the first is unresolved",
            !(bool)handler.Invoke(executor, null));
        // Protocol owns these lists; the fixture simulates the next chain window.
        chain.Clear();
        info.Clear();
        ExecutorType.GetMethod("OnChainEnd", Flags).Invoke(executor, null);
        Record("Linkage reservation does not prohibit a subsequent Battle Phase chain",
            (bool)handler.Invoke(executor, null));
        chain.Add(linkage);
        info.Add(Activator.CreateInstance(assembly.GetType("WindBot.Game.ChainInfo", true),
            new[] { linkage, (object)1, (object)0 }));
        Record("Opponent Linkage is not treated as our unresolved summon reservation",
            (bool)handler.Invoke(executor, null));

        // Match utility.lua SelectSameCount: only equal Spell/monster counts
        // offer finish; the callback receives only still-unselected candidates.
        IList pool = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(raye.GetType()));
        foreach (int id in new[] { 98338152, 98338152, 9726840 })
            pool.Add(FixtureCard(assembly, id, "Grave"));
        foreach (int id in new[] { 63288573, 90673288, 76072561 })
        {
            object monster = FixtureCard(assembly, id, "Grave");
            monster.GetType().GetProperty("Type", Flags).SetValue(monster, 0x4000021, null);
            pool.Add(monster);
        }
        ExecutorType.GetField("LemnisgateRecyclePairCount", Flags).SetValue(executor, 2);
        MethodInfo recycle = ExecutorType.GetMethod("SelectLemnisgateRecycleCards", Flags);
        int spells = 0, monsters = 0;
        for (int click = 0; click < 6; click++)
        {
            int minimum = spells == monsters && spells > 0 ? 0 : 1;
            IList picked = (IList)recycle.Invoke(executor, new object[] { pool, minimum, 1 });
            if (picked.Count == 0) break;
            object card = picked[0];
            if (((int)Get(card, "Type") & 2) != 0) spells++;
            else monsters++;
            pool.Remove(card);
        }
        Record("Lemnisgate incremental prompt stops after exactly two balanced pairs",
            spells == 2 && monsters == 2 && pool.Count == 2);

        chain.Clear();
        info.Clear();
        phase.SetValue(duel, Enum.Parse(phase.PropertyType, "Main1"), null);
        IList grave = (IList)Get(bot, "Graveyard");
        grave.Clear();
        foreach (int id in new[] { 98338152, 9726840, 63288573, 90673288 })
            grave.Add(DatabaseFixtureCard(assembly, id, "Grave"));
        object lemn = DatabaseFixtureCard(assembly, 34433770, "Hand");
        setCard.Invoke(executor, new[] { activate, lemn, (object)0, (object)(-1) });
        MethodInfo lemnHandler = ExecutorType.GetMethod("LemnisgateEffect", Flags);
        Record("Actual Lemnisgate handler holds with two recycle pairs but no opponent cards",
            !(bool)lemnHandler.Invoke(executor, null));
        object enemy = fields.GetValue(1);
        object drain = DatabaseFixtureCard(assembly, 82732705, "SpellZone");
        drain.GetType().GetProperty("Controller").SetValue(drain, 1, null);
        ((Array)Get(enemy, "SpellZone")).SetValue(drain, 0);
        Record("Actual Lemnisgate handler accepts two pairs against a public floodgate",
            (bool)lemnHandler.Invoke(executor, null) &&
            (int)ExecutorType.GetField("LemnisgateRecyclePairCount", Flags).GetValue(executor) == 2);
        IList bounces = (IList)Activator.CreateInstance(pool.GetType());
        bounces.Add(lemn);
        bounces.Add(drain);
        IList returned = (IList)ExecutorType.GetMethod("SelectLemnisgateBounceTargets", Flags)
            .Invoke(executor, new object[] { bounces, 1, 1 });
        Record("Actual Lemnisgate return callback chooses the opponent floodgate, not itself",
            returned.Count == 1 && returned[0] == drain);
        ((Array)Get(enemy, "SpellZone")).SetValue(null, 0);
        object token = DatabaseFixtureCard(assembly, 52340445, "MonsterZone");
        ((Array)Get(bot, "MonsterZone")).SetValue(token, 0);
        grave.Add(DatabaseFixtureCard(assembly, 63166095, "Grave"));
        lemn = DatabaseFixtureCard(assembly, 34433770, "Grave");
        setCard.Invoke(executor, new[] { activate, lemn, (object)0, (object)(-1) });
        Record("Actual Lemnisgate GY handler preserves itself when a normal Main Phase Link is free",
            !(bool)lemnHandler.Invoke(executor, null));
        int[] priority = (int[])ExecutorType.GetMethod("GetLemnisgateExtraDeckPriority", Flags)
            .Invoke(executor, null);
        Record("Profitable GY Link selects the valued Kagari route first", priority[0] == 63288573);
        grave.Clear();
        Record("Actual Lemnisgate GY handler holds the same token without recovery payoff",
            !(bool)lemnHandler.Invoke(executor, null));

        duel.GetType().GetProperty("Player").SetValue(duel, 1, null);
        phase.SetValue(duel, Enum.Parse(phase.PropertyType, "Battle"), null);
        extra.Add(DatabaseFixtureCard(assembly, 12421694, "Extra"));
        object attacker = DatabaseFixtureCard(assembly, 89631139, "MonsterZone");
        attacker.GetType().GetProperty("Controller").SetValue(attacker, 1, null);
        ((Array)Get(enemy, "MonsterZone")).SetValue(attacker, 0);
        Record("Actual Lemnisgate GY handler accepts a token conversion against an incoming 3000 attack",
            (bool)lemnHandler.Invoke(executor, null));
        priority = (int[])ExecutorType.GetMethod("GetLemnisgateExtraDeckPriority", Flags)
            .Invoke(executor, null);
        Record("Opponent Battle Phase grave Link prioritizes Kaina's attack stop", priority[0] == 12421694);
        ((Array)Get(enemy, "MonsterZone")).SetValue(null, 0);
        Record("Same grave Link is held after the opposing threat disappears",
            !(bool)lemnHandler.Invoke(executor, null));

        object negated = DatabaseFixtureCard(assembly, 63288573, "MonsterZone");
        negated.GetType().GetProperty("Controller").SetValue(negated, 1, null);
        negated.GetType().GetProperty("Disabled", Flags).SetValue(negated, 1, null);
        chain.Add(negated);
        info.Add(Activator.CreateInstance(assembly.GetType("WindBot.Game.ChainInfo", true),
            new[] { negated, (object)1, (object)0 }));
        Record("Actual Ash handler holds against a disabled on-field Kagari effect",
            !(bool)ExecutorType.GetMethod("AshBlossomEffect", Flags).Invoke(executor, null));
    }

    private static object DatabaseFixtureCard(Assembly assembly, int id, string location)
    {
        Type cardType = assembly.GetType("WindBot.Game.ClientCard", true);
        Type locationType = cardType.GetProperty("Location").PropertyType;
        object card = Activator.CreateInstance(cardType,
            new object[] { id, Enum.Parse(locationType, location), 0, 1 });
        object data = Get(card, "Data");
        // ClientCard receives dynamic stats from engine QUERY packets, not its
        // constructor. Populate the public, unmodified printed stats here.
        foreach (string name in new[] { "Type", "Attack", "Defense", "Attribute", "Race", "Level" })
            cardType.GetProperty(name, Flags).SetValue(card, Get(data, name), null);
        if (((int)Get(card, "Type") & 0x4000000) != 0)
            cardType.GetProperty("LinkCount", Flags).SetValue(card, Get(data, "Level"), null);
        return card;
    }

    private static string FirstKind(object plan)
    {
        IList steps = (IList)Get(plan, "Steps");
        return steps.Count == 0 ? "None" :
            Get(Get(steps[0], "Action"), "Kind").ToString();
    }

    private static int FirstTarget(object plan)
    {
        IList steps = (IList)Get(plan, "Steps");
        return steps.Count == 0 ? 0 :
            (int)Get(Get(steps[0], "Action"), "SearchTarget");
    }

    private static string[] RouteKinds(object plan)
    {
        return ((IList)Get(plan, "Steps")).Cast<object>()
            .Select(step => Get(Get(step, "Action"), "Kind").ToString())
            .ToArray();
    }

    private static void Check(string name, object state, string expectedKind,
        int expectedTarget, params string[] requiredKinds)
    {
        var watch = Stopwatch.StartNew();
        object plan = Plan(state);
        watch.Stop();
        string actualKind = FirstKind(plan);
        int actualTarget = FirstTarget(plan);
        string[] routeKinds = RouteKinds(plan);
        bool passed = actualKind == expectedKind &&
            (expectedTarget == 0 || actualTarget == expectedTarget) &&
            requiredKinds.All(routeKinds.Contains);
        Results.Add(new Dictionary<string, object>
        {
            { "name", name },
            { "passed", passed },
            { "expectedKind", expectedKind },
            { "actualKind", actualKind },
            { "expectedTarget", expectedTarget },
            { "actualTarget", actualTarget },
            { "routeKinds", routeKinds },
            { "elapsedMs", watch.ElapsedMilliseconds },
            { "expanded", Get(plan, "Expanded") },
            { "timedOut", Get(plan, "TimedOut") }
        });
        Console.WriteLine((passed ? "PASS " : "FAIL ") + name + ": " +
            actualKind + (actualTarget == 0 ? string.Empty : " -> " + actualTarget) +
            " (" + watch.ElapsedMilliseconds + " ms)");
    }

    private static void CheckForbiddenFirstTarget(string name, object state,
        string expectedKind, int forbiddenTarget)
    {
        var watch = Stopwatch.StartNew();
        object plan = Plan(state);
        watch.Stop();
        string actualKind = FirstKind(plan);
        int actualTarget = FirstTarget(plan);
        bool passed = actualKind == expectedKind && actualTarget != forbiddenTarget;
        Results.Add(new Dictionary<string, object>
        {
            { "name", name },
            { "passed", passed },
            { "expectedKind", expectedKind },
            { "actualKind", actualKind },
            { "forbiddenTarget", forbiddenTarget },
            { "actualTarget", actualTarget },
            { "elapsedMs", watch.ElapsedMilliseconds },
            { "expanded", Get(plan, "Expanded") },
            { "timedOut", Get(plan, "TimedOut") }
        });
        Console.WriteLine((passed ? "PASS " : "FAIL ") + name + ": " +
            actualKind + (actualTarget == 0 ? string.Empty : " -> " + actualTarget));
    }

    private static void CheckCancellation()
    {
        using (var cancellation = new CancellationTokenSource())
        {
            cancellation.Cancel();
            var watch = Stopwatch.StartNew();
            object plan = PlannerType.GetMethod("Plan", Flags).Invoke(null,
                new[] { BaseState(), (object)cancellation.Token });
            watch.Stop();
            bool passed = ((IList)Get(plan, "Steps")).Count == 0 &&
                watch.ElapsedMilliseconds < 500;
            Results.Add(new Dictionary<string, object>
            {
                { "name", "cancelled search returns no actions" },
                { "passed", passed },
                { "elapsedMs", watch.ElapsedMilliseconds },
                { "expanded", Get(plan, "Expanded") },
                { "timedOut", Get(plan, "TimedOut") }
            });
            Console.WriteLine((passed ? "PASS " : "FAIL ") +
                "cancelled search returns no actions (" +
                watch.ElapsedMilliseconds + " ms)");
        }
    }

    private static void CheckUltimateSkyPolicy(string name, int threatId,
        int observedScore, bool botTurn, int previousOwnCardId, bool expectedNegate)
    {
        const int threshold = 3600;
        int actualScore = (int)ExecutorType.GetMethod(
            "GetUltimateSkyChainPriority", Flags).Invoke(null, new object[]
            {
                threatId,
                observedScore,
                botTurn,
                previousOwnCardId
            });
        bool actualNegate = actualScore >= threshold;
        bool passed = actualNegate == expectedNegate;
        Results.Add(new Dictionary<string, object>
        {
            { "name", name },
            { "passed", passed },
            { "expectedNegate", expectedNegate },
            { "actualNegate", actualNegate },
            { "actualScore", actualScore },
            { "threshold", threshold }
        });
        Console.WriteLine((passed ? "PASS " : "FAIL ") + name + ": score=" +
            actualScore + "/" + threshold + " negate=" + actualNegate);
    }

    private static void CheckUltimateSkyOptionLatch()
    {
        bool selected = (bool)ExecutorType.GetMethod(
            "ShouldSelectUltimateSkyChainMode", Flags).Invoke(null,
            new object[] { true, false });
        Results.Add(new Dictionary<string, object>
        {
            { "name", "Ultimate Sky option keeps the accepted chain-negate mode" },
            { "passed", selected },
            { "pending", true },
            { "liveReevaluation", false },
            { "selectedChainMode", selected }
        });
        Console.WriteLine((selected ? "PASS " : "FAIL ") +
            "Ultimate Sky option keeps the accepted chain-negate mode");
    }

    private static void CheckZeroQuickPolicy(string name, bool canResolveExit,
        bool escapingRemoval, bool preemptiveRemoval, bool preventingLethal,
        bool losingZeroInBattle, int destroyScore, int minimumDestroyScore,
        bool expectedActivate)
    {
        bool actualActivate = (bool)ExecutorType.GetMethod(
            "ShouldActivateZeroQuickEffect", Flags).Invoke(null, new object[]
            {
                canResolveExit,
                escapingRemoval,
                preemptiveRemoval,
                preventingLethal,
                losingZeroInBattle,
                destroyScore,
                minimumDestroyScore
            });
        bool passed = actualActivate == expectedActivate;
        Results.Add(new Dictionary<string, object>
        {
            { "name", name },
            { "passed", passed },
            { "expectedActivate", expectedActivate },
            { "actualActivate", actualActivate },
            { "destroyScore", destroyScore },
            { "minimumDestroyScore", minimumDestroyScore }
        });
        Console.WriteLine((passed ? "PASS " : "FAIL ") + name +
            ": activate=" + actualActivate);
    }

    private static void CheckLemnisgatePolicy(string name, int usefulBounces,
        int maximumPairs, int expectedPairs)
    {
        int actualPairs = (int)ExecutorType.GetMethod(
            "GetLemnisgateRecyclePairCount", Flags).Invoke(null, new object[]
            {
                usefulBounces,
                maximumPairs
            });
        bool passed = actualPairs == expectedPairs;
        Results.Add(new Dictionary<string, object>
        {
            { "name", name },
            { "passed", passed },
            { "expectedPairs", expectedPairs },
            { "actualPairs", actualPairs },
            { "usefulBounces", usefulBounces },
            { "maximumPairs", maximumPairs }
        });
        Console.WriteLine((passed ? "PASS " : "FAIL ") + name +
            ": pairs=" + actualPairs);
    }

    private static void CheckLemnisgateOption(string name, int option,
        bool usefulBounce, bool usefulGraveLink, bool expectedChoice)
    {
        bool actualChoice = (bool)ExecutorType.GetMethod(
            "ShouldSelectLemnisgateOptionalEffect", Flags).Invoke(null,
            new object[] { option, usefulBounce, usefulGraveLink });
        bool passed = actualChoice == expectedChoice;
        Results.Add(new Dictionary<string, object>
        {
            { "name", name },
            { "passed", passed },
            { "option", option },
            { "expectedChoice", expectedChoice },
            { "actualChoice", actualChoice }
        });
        Console.WriteLine((passed ? "PASS " : "FAIL ") + name +
            ": choice=" + actualChoice);
    }

    private static void CheckLemnisgateNet(string name, int bounceValue,
        int recycleCost, bool expectedActivate)
    {
        bool actualActivate = (bool)ExecutorType.GetMethod(
            "ShouldActivateLemnisgateForNetValue", Flags).Invoke(null,
            new object[] { bounceValue, recycleCost });
        bool passed = actualActivate == expectedActivate;
        Results.Add(new Dictionary<string, object>
        {
            { "name", name },
            { "passed", passed },
            { "bounceValue", bounceValue },
            { "recycleCost", recycleCost },
            { "expectedActivate", expectedActivate },
            { "actualActivate", actualActivate }
        });
        Console.WriteLine((passed ? "PASS " : "FAIL ") + name +
            ": activate=" + actualActivate);
    }

    private static void CheckLemnisgateTempoWindow(string name,
        int enemyFieldCount, bool expectedWindow)
    {
        bool actualWindow = (bool)ExecutorType.GetMethod(
            "HasLemnisgateTempoWindow", Flags).Invoke(null,
            new object[] { enemyFieldCount });
        bool passed = actualWindow == expectedWindow;
        Results.Add(new Dictionary<string, object>
        {
            { "name", name },
            { "passed", passed },
            { "enemyFieldCount", enemyFieldCount },
            { "expectedWindow", expectedWindow },
            { "actualWindow", actualWindow }
        });
        Console.WriteLine((passed ? "PASS " : "FAIL ") + name +
            ": window=" + actualWindow);
    }

    private static void CheckLemnisgateReturnCount(string name,
        int recyclePairs, int expectedReturns)
    {
        int actualReturns = (int)ExecutorType.GetMethod(
            "GetLemnisgateReturnCount", Flags).Invoke(null,
            new object[] { recyclePairs });
        bool passed = actualReturns == expectedReturns;
        Results.Add(new Dictionary<string, object>
        {
            { "name", name },
            { "passed", passed },
            { "recyclePairs", recyclePairs },
            { "expectedReturns", expectedReturns },
            { "actualReturns", actualReturns }
        });
        Console.WriteLine((passed ? "PASS " : "FAIL ") + name +
            ": returns=" + actualReturns);
    }

    private static void CheckLemnisgateGraveLinkValue(string name,
        int planValue, int materialCost, bool expectedUse)
    {
        bool actualUse = (bool)ExecutorType.GetMethod(
            "ShouldUseLemnisgateGraveLinkForValue", Flags).Invoke(null,
            new object[] { planValue, materialCost });
        bool passed = actualUse == expectedUse;
        Results.Add(new Dictionary<string, object>
        {
            { "name", name },
            { "passed", passed },
            { "planValue", planValue },
            { "materialCost", materialCost },
            { "expectedUse", expectedUse },
            { "actualUse", actualUse }
        });
        Console.WriteLine((passed ? "PASS " : "FAIL ") + name +
            ": use=" + actualUse);
    }

    private static void CheckAshHold(string name,
        bool effectGuaranteedNegated, bool expectedHold)
    {
        bool actualHold = (bool)ExecutorType.GetMethod(
            "ShouldHoldAshAgainstGuaranteedNegation", Flags).Invoke(null,
            new object[] { effectGuaranteedNegated });
        bool passed = actualHold == expectedHold;
        Results.Add(new Dictionary<string, object>
        {
            { "name", name },
            { "passed", passed },
            { "expectedHold", expectedHold },
            { "actualHold", actualHold }
        });
        Console.WriteLine((passed ? "PASS " : "FAIL ") + name +
            ": hold=" + actualHold);
    }

    private static void CheckKainaBridge(string name, bool needsBridge,
        bool kainaAvailable, bool kainaAlreadyUsed, bool expectedPrefer)
    {
        bool actualPrefer = (bool)ExecutorType.GetMethod(
            "ShouldPreferKainaBridge", Flags).Invoke(null,
            new object[] { needsBridge, kainaAvailable, kainaAlreadyUsed });
        bool passed = actualPrefer == expectedPrefer;
        Results.Add(new Dictionary<string, object>
        {
            { "name", name },
            { "passed", passed },
            { "expectedPrefer", expectedPrefer },
            { "actualPrefer", actualPrefer }
        });
        Console.WriteLine((passed ? "PASS " : "FAIL ") + name +
            ": prefer=" + actualPrefer);
    }

    private static void CheckLemnisgateMirrorPenalty(string name,
        bool mirrorObserved, bool aceLink, bool zero, bool disabled,
        bool rayeOrRozeReady, int expectedPenalty)
    {
        int actualPenalty = (int)ExecutorType.GetMethod(
            "GetLemnisgateMirrorReturnPenalty", Flags).Invoke(null,
            new object[]
            {
                mirrorObserved,
                aceLink,
                zero,
                disabled,
                rayeOrRozeReady
            });
        bool passed = actualPenalty == expectedPenalty;
        Results.Add(new Dictionary<string, object>
        {
            { "name", name },
            { "passed", passed },
            { "expectedPenalty", expectedPenalty },
            { "actualPenalty", actualPenalty }
        });
        Console.WriteLine((passed ? "PASS " : "FAIL ") + name +
            ": penalty=" + actualPenalty);
    }

    private static void CheckSharkChainBranch(string name, bool botTurn,
        bool mainPhase, bool emptyMainZone, bool threeSpells,
        bool targetCanRevive, bool canConvert, bool expectedRevive)
    {
        bool actualRevive = (bool)ExecutorType.GetMethod(
            "ShouldReviveSharkChainTarget", Flags).Invoke(null, new object[]
            {
                botTurn,
                mainPhase,
                emptyMainZone,
                threeSpells,
                targetCanRevive,
                canConvert
            });
        bool passed = actualRevive == expectedRevive;
        Results.Add(new Dictionary<string, object>
        {
            { "name", name },
            { "passed", passed },
            { "expectedRevive", expectedRevive },
            { "actualRevive", actualRevive }
        });
        Console.WriteLine((passed ? "PASS " : "FAIL ") + name +
            ": revive=" + actualRevive);
    }

    private static void CheckWidowMirrorHold(string name, bool mirrorObserved,
        bool idleChain, bool targetIsRaye, bool targetDisabled, bool emergency,
        bool expectedHold)
    {
        bool actualHold = (bool)ExecutorType.GetMethod(
            "ShouldHoldWidowForMirrorRaye", Flags).Invoke(null, new object[]
            {
                mirrorObserved,
                idleChain,
                targetIsRaye,
                targetDisabled,
                emergency
            });
        bool passed = actualHold == expectedHold;
        Results.Add(new Dictionary<string, object>
        {
            { "name", name },
            { "passed", passed },
            { "expectedHold", expectedHold },
            { "actualHold", actualHold }
        });
        Console.WriteLine((passed ? "PASS " : "FAIL ") + name +
            ": hold=" + actualHold);
    }

    private static int Main(string[] args)
    {
        if (args.Length != 2 && args.Length != 3)
        {
            Console.Error.WriteLine("Usage: SkyStrikerPlannerChecks.exe WindBot.exe report.json [cards.cdb]");
            return 2;
        }

        try
        {
            Assembly assembly = Assembly.LoadFrom(Path.GetFullPath(args[0]));
            ExecutorType = assembly.GetType(
                "WindBot.Game.AI.Decks.SkyStriker2026Executor", true);
            StateType = ExecutorType.GetNestedType("SkyStrategicState", Flags);
            PlannerType = ExecutorType.GetNestedType("SkyStrategicPlanner", Flags);

            // Warm the planner separately from bounded behavior assertions.
            Plan(BaseState());
            CheckPlanningHorizon(assembly);
            if (args.Length == 3)
            {
                Environment.SetEnvironmentVariable("PATH", Path.GetDirectoryName(Path.GetFullPath(args[0])) +
                    Path.PathSeparator + Environment.GetEnvironmentVariable("PATH"));
                assembly.GetType("YGOSharp.OCGWrapper.NamedCardsManager", true)
                    .GetMethod("Init").Invoke(null, new object[] { Path.GetFullPath(args[2]) });
                CheckAlternatePrints(assembly);
                CheckZeroSearchCallback(assembly);
            }

            object engageOnly = BaseState();
            Set(engageOnly, "HandEngage", true);
            Check("Engage finds the missing starter", engageOnly,
                "ActivateEngage", 52340444, "LinkZero", "ResolveZeroSearch");

            object rayeOnly = BaseState();
            Set(rayeOnly, "HandRaye", true);
            Check("Raye starts the Zero setup", rayeOnly, "NormalRaye", 0,
                "RayeTagZero", "ResolveZeroSearch");

            object establishedEngage = BaseState();
            Set(establishedEngage, "HandEngage", true);
            Set(establishedEngage, "HandRaye", true);
            Check("Established Engage converts access into interaction",
                establishedEngage, "ActivateEngage", 98338152, "RayeTagZero");

            object lemnisgateEngage = BaseState();
            Set(lemnisgateEngage, "HandEngage", true);
            Set(lemnisgateEngage, "HandRaye", true);
            Set(lemnisgateEngage, "HandWidow", true);
            Set(lemnisgateEngage, "GraveSpells", 2);
            Set(lemnisgateEngage, "GraveAceMonsters", 1);
            Set(lemnisgateEngage, "EnemyField", 1);
            Set(lemnisgateEngage, "LemnisgateLive", true);
            Check("Engage values a live Lemnisgate package", lemnisgateEngage,
                "ActivateEngage", 34433770, "RayeTagZero");

            object emptyFieldLemnisgate = BaseState();
            Set(emptyFieldLemnisgate, "HandEngage", true);
            Set(emptyFieldLemnisgate, "HandRaye", true);
            Set(emptyFieldLemnisgate, "HandWidow", true);
            Set(emptyFieldLemnisgate, "GraveSpells", 2);
            Set(emptyFieldLemnisgate, "GraveAceMonsters", 1);
            CheckForbiddenFirstTarget(
                "Engage does not search Lemnisgate into an empty opposing field",
                emptyFieldLemnisgate, "ActivateEngage", 34433770);

            object hornetOnly = BaseState();
            Set(hornetOnly, "HandHornet", true);
            Check("Hornet starts the Kagari bridge route", hornetOnly,
                "ActivateHornet", 0, "LinkKagari", "LinkBridge", "LinkZero");

            object mainTwoHornet = BaseState();
            Set(mainTwoHornet, "Main1", false);
            Set(mainTwoHornet, "HandHornet", true);
            Set(mainTwoHornet, "HandRoze", true);
            Check("Main Phase 2 does not invent the Hornet setup route",
                mainTwoHornet, "NormalRoze", 0);

            object ultimateLinkage = BaseState();
            Set(ultimateLinkage, "HandUltimate", true);
            Set(ultimateLinkage, "HandLinkage", true);
            Set(ultimateLinkage, "EnemyMonsters", 1);
            Set(ultimateLinkage, "EnemyField", 1);
            Check("Ultimate Sky converts dead Linkage into Zero", ultimateLinkage,
                "ActivateUltimateLinkage", 0, "ResolveZeroSearch");

            object setFuelLinkage = BaseState();
            Set(setFuelLinkage, "HandLinkage", true);
            Set(setFuelLinkage, "HandLinkageFuelId", 34433770);
            Check("Planner sets expendable fuel before Linkage",
                setFuelLinkage, "SetLinkageFuel", 34433770,
                "ActivateLinkage", "ResolveZeroSearch");

            object expensiveFuelLinkage = BaseState();
            Set(expensiveFuelLinkage, "HandLinkage", true);
            Set(expensiveFuelLinkage, "HandLinkageFuelId", 75105429);
            Set(expensiveFuelLinkage, "HandLinkageFuelCost", 20000);
            Check("Planner rejects Linkage when the only fuel loses more value",
                expensiveFuelLinkage, "None", 0);

            object deterministicBeforePot = BaseState();
            Set(deterministicBeforePot, "HandEngage", true);
            Set(deterministicBeforePot, "HandPot", true);
            Check("Deterministic Engage precedes Pot risk", deterministicBeforePot,
                "ActivateEngage", 52340444, "LinkZero");

            object pairClearance = BaseState();
            Set(pairClearance, "NormalAvailable", false);
            Set(pairClearance, "MainRaye", 1);
            Set(pairClearance, "MainRoze", 1);
            Check("Raye and Roze clear both Main Zones", pairClearance,
                "LinkZero", 0, "ResolveZeroSearch");

            CheckCancellation();

            CheckUltimateSkyPolicy("Ultimate Sky preserves itself against a low-value hand effect",
                99999999, 1600, true, 0, false);
            CheckUltimateSkyPolicy("Ultimate Sky stops Maxx C on the bot turn",
                23434538, 1600, true, 0, true);
            CheckUltimateSkyPolicy("Ultimate Sky protects Engage from Ash Blossom",
                14558127, 1600, true, 63166095, true);
            CheckUltimateSkyPolicy("Ultimate Sky still stops an independently dangerous grave effect",
                99999998, 4200, false, 0, true);
            CheckUltimateSkyOptionLatch();

            CheckZeroQuickPolicy("Zero escapes a target without requiring next-turn clearance",
                true, true, false, false, false, 0, 4800, true);
            CheckZeroQuickPolicy("Zero pre-empts the mirror Zero resolution window",
                true, false, true, false, false, 0, 4800, true);
            CheckZeroQuickPolicy("Zero destroys a valuable threat without a clearance gate",
                true, false, false, false, false, 5100, 4800, true);
            CheckZeroQuickPolicy("Zero holds against a low-value idle field",
                true, false, false, false, false, 1100, 3600, false);
            CheckZeroQuickPolicy("Zero cannot spend itself without both summon resources",
                false, true, true, true, true, 9000, 3600, false);

            CheckLemnisgatePolicy("Lemnisgate refuses a one-pair no-bounce recycle",
                0, 1, 0);
            CheckLemnisgatePolicy("Lemnisgate cannot stage itself by wasting one pair",
                0, 1, 0);
            CheckLemnisgatePolicy("Lemnisgate spends two pairs for one useful bounce",
                1, 2, 2);
            CheckLemnisgatePolicy("Lemnisgate spends three pairs for two useful bounces",
                2, 3, 3);
            CheckLemnisgateOption("Lemnisgate option 1 accepts a useful return",
                1, true, false, true);
            CheckLemnisgateOption("Lemnisgate option 1 refuses a targetless return",
                1, false, true, false);
            CheckLemnisgateOption("Lemnisgate option 2 follows the grave-Link plan",
                2, false, true, true);
            CheckLemnisgateNet("Lemnisgate rejects a negative resource exchange",
                3000, 2600, false);
            CheckLemnisgateNet("Lemnisgate accepts a material positive exchange",
                5200, 2400, true);
            CheckLemnisgateNet("Lemnisgate rejects targetless grave-Link staging",
                0, -3000, false);
            CheckLemnisgateTempoWindow(
                "Lemnisgate cannot activate into an empty opposing field", 0, false);
            CheckLemnisgateTempoWindow(
                "Lemnisgate may evaluate a public opposing field", 1, true);
            CheckLemnisgateReturnCount(
                "Lemnisgate one recycle pair cannot return a card", 1, 0);
            CheckLemnisgateReturnCount(
                "Lemnisgate two recycle pairs earn one return", 2, 1);
            CheckLemnisgateReturnCount(
                "Lemnisgate three recycle pairs earn two returns", 3, 2);
            CheckLemnisgateGraveLinkValue(
                "Lemnisgate GY Link accepts a positive conversion", 5600, 2100, true);
            CheckLemnisgateGraveLinkValue(
                "Lemnisgate GY Link rejects a thin material trade", 3500, 2500, false);
            CheckLemnisgateMirrorPenalty(
                "Lemnisgate does not return a disabled mirror Ace into a ready Raye",
                true, true, false, true, true, 8800);
            CheckLemnisgateMirrorPenalty(
                "Lemnisgate keeps Zero available as a genuine threat target",
                true, true, true, false, true, 0);

            CheckSharkChainBranch("Shark Cannon steals resolving Raye for an immediate route",
                true, true, true, true, true, true, true);
            CheckSharkChainBranch("Shark Cannon only banishes without a conversion route",
                true, true, true, true, true, false, false);
            CheckSharkChainBranch("Shark Cannon does not invent a steal on the opponent turn",
                false, true, true, true, true, true, false);

            CheckWidowMirrorHold("Widow holds against an idle mirror Raye that can tag",
                true, true, true, false, false, true);
            CheckWidowMirrorHold("Widow may answer Raye inside a live chain",
                true, false, true, false, false, false);

            CheckAshHold("Ash holds when the field effect is guaranteed negated",
                true, true);
            CheckAshHold("Ash remains available when a monster paid itself as cost",
                false, false);
            CheckKainaBridge("Hornet bridge prefers Kaina over Amatsu",
                true, true, false, true);

            bool passed = Results.All(result => (bool)result["passed"]);
            var report = new Dictionary<string, object>
            {
                { "purpose", "Offline SkyStriker2026 bounded route planner plus Ultimate Sky, Zero, Lemnisgate field/GY value, Shark Cannon, mirror Widow, Ash preservation and Kaina bridge policy regression; not engine legality or strength evidence" },
                { "checks", Results },
                { "callbackDatabase", args.Length == 3 ? Path.GetFullPath(args[2]) : null },
                { "passed", passed }
            };
            File.WriteAllText(Path.GetFullPath(args[1]),
                new JavaScriptSerializer().Serialize(report));
            return passed ? 0 : 1;
        }
        catch (Exception error)
        {
            Console.Error.WriteLine(error.GetBaseException());
            return 2;
        }
    }
}
