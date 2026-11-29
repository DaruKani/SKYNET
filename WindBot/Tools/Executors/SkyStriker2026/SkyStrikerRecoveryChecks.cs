using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Web.Script.Serialization;
using WindBot;
using WindBot.Game;
using WindBot.Game.AI;
using WindBot.Game.AI.Decks;
using YGOSharp.OCGWrapper;
using YGOSharp.OCGWrapper.Enums;

// Reconstructed observed-state/dispatcher fixtures, NOT an ocgcore replay.
// Actual Lua-backed companion cases are run separately. No unknown hand or
// facedown identities from the supplied logs are populated in these fixtures.
internal static class SkyStrikerRecoveryChecks
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.Static |
        BindingFlags.Public | BindingFlags.NonPublic;
    private static readonly List<object> Results = new List<object>();
    private static int Failures;
    private sealed class Fixture
    {
        public Duel Duel = new Duel();
        public GameAI AI;
        public SkyStriker2026Executor Bot;
        public Fixture(int turn = 15, int player = 1)
        {
            for (int i = 0; i < 2; i++)
            {
                Duel.Fields[i].Init(0, 0, i);
                Duel.Fields[i].LifePoints = 8000;
                Duel.Fields[i].SetInitialDeck(new List<NamedCard>());
            }
            Duel.Turn = turn;
            Duel.Player = player;
            Duel.Phase = DuelPhase.Main1;
            AI = new GameAI(new GameClient(new WindBotInfo { Name = "RecoveryQA",
                Dialog = "default", Chat = false }), Duel);
            Bot = new SkyStriker2026Executor(AI, Duel);
            AI.Executor = Bot;
        }
        public ClientCard Add(int id, int player, CardLocation location, int zone = 0)
        {
            var c = new ClientCard(id, location, zone, (int)CardPosition.FaceUpAttack);
            c.Controller = player;
            foreach (string p in new[] { "Type", "Attack", "Defense", "Attribute", "Race", "Level" })
                typeof(ClientCard).GetProperty(p).SetValue(c,
                    c.Data.GetType().GetProperty(p).GetValue(c.Data, null), null);
            Set(c, "LinkCount", c.HasType(CardType.Link) ? c.Level : 0);
            Set(c, "ProcCompleted", 1);
            var field = Duel.Fields[player];
            if (location == CardLocation.MonsterZone) field.MonsterZone[zone] = c;
            else if (location == CardLocation.SpellZone) field.SpellZone[zone] = c;
            else if (location == CardLocation.Hand) field.Hand.Add(c);
            else if (location == CardLocation.Grave) field.Graveyard.Add(c);
            else if (location == CardLocation.Extra) field.ExtraDeck.Add(c);
            return c;
        }
        public ChainInfo Chain(ClientCard c, int offset, params ClientCard[] targets)
        {
            var info = new ChainInfo(c, c.Controller, c.Id * 16 + offset);
            foreach (var t in targets) info.Targets.Add(t);
            Duel.CurrentChain.Add(c);
            Duel.CurrentChainInfo.Add(info);
            Duel.LastChainPlayer = c.Controller;
            return info;
        }
        public int Offer(params ClientCard[] cards)
        {
            return AI.OnSelectChain(cards, cards.Select(c => c.Id * 16).ToList(),
                cards.Select(c => false).ToList());
        }
        public bool Handler(string method, ClientCard c, int offset = 0)
        {
            Bot.SetCard(ExecutorType.Activate, c, c.Id * 16 + offset);
            return (bool)Call(Bot, method);
        }
    }
    private static object Call(object o, string method, params object[] args)
    {
        return o.GetType().GetMethod(method, Flags).Invoke(o, args);
    }
    private static void Set(object o, string name, object value)
    {
        o.GetType().GetProperty(name, Flags).SetValue(o, value, null);
    }
    private static void Check(string name, string evidence, string expected, Func<object> run)
    {
        object actual;
        try { actual = run(); }
        catch (Exception e) { actual = "ERROR: " + e.GetBaseException().Message; }
        bool pass = Convert.ToString(actual) == expected;
        if (!pass) Failures++;
        Results.Add(new { name, evidence, expected, actual, passed = pass });
        Console.WriteLine((pass ? "PASS " : "FAIL ") + name + " actual=" + actual);
    }
    private static Fixture Otk()
    {
        var f = new Fixture(2, 0);
        foreach (int id in new[] { 76072561, 63288573, 8491308, 90673288 })
            f.Add(id, 0, CardLocation.Extra);
        f.Add(26077387, 0, CardLocation.Grave);
        f.Add(37351133, 0, CardLocation.Grave);
        return f;
    }
    private static void Run()
    {
        Check("Raye projects 8500", "Game8 / combo 46; clear board", "8500", () =>
        {
            var f = Otk();
            f.Add(26077387, 0, CardLocation.MonsterZone);
            f.Add(9726840, 0, CardLocation.Grave);
            return Call(f.Bot, "RayeDamage");
        });
        Check("Enter battle with Raye", "Game8 / combo 46", "True", () =>
        {
            var f = Otk();
            f.Add(26077387, 0, CardLocation.MonsterZone);
            f.Add(9726840, 0, CardLocation.Grave);
            return Call(f.Bot, "StartBattle");
        });
        Check("Raye does not tag before attack", "Battle timing", "False", () =>
        {
            var f = Otk();
            f.Duel.Phase = DuelPhase.BattleStart;
            return f.Handler("Raye", f.Add(26077387, 0, CardLocation.MonsterZone));
        });
        Check("Linkage opener projects 8000", "Game8", "8000", () =>
        {
            var f = Otk();
            f.Add(9726840, 0, CardLocation.Hand);
            return Call(f.Bot, "LinkageDamage");
        });
        Check("Zero declines search to preserve split", "Shared once-per-turn", "False", () =>
        {
            var f = Otk();
            f.Duel.Phase = DuelPhase.BattleStart;
            var zero = f.Add(76072561, 0, CardLocation.MonsterZone, 5);
            f.Add(9726840, 0, CardLocation.Hand);
            return f.Handler("Zero", zero, 0);
        });
        Check("No battle on turn one", "Game rules", "False", () =>
        {
            var f = Otk();
            f.Duel.Turn = 1;
            return Call(f.Bot, "StartBattle");
        });
    }
    public static int Main(string[] args)
    {
        NamedCardsManager.Init(Path.GetFullPath(args[0]));
        Run();
        File.WriteAllText(args[1], new JavaScriptSerializer().Serialize(new {
            kind = "observed-state-dispatcher; not engine legality", checks = Results,
            passed = Failures == 0, failures = Failures }));
        return Failures == 0 ? 0 : 1;
    }
}
