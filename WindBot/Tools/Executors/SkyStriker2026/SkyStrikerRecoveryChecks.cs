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
    private static Fixture Ultimate(int id, int offset, out ClientCard sky)
    {
        var f = new Fixture();
        var own = f.Add(26077387, 0, CardLocation.MonsterZone, 0);
        var monster = f.Add(id, 1, CardLocation.MonsterZone, 0);
        f.Add(80280944, 1, CardLocation.MonsterZone, 1); // observed Giant Rex
        sky = f.Add(38817295, 0, CardLocation.SpellZone);
        sky.Position = (int)CardPosition.FaceDownDefence;
        var target = id == 95503687 ? f.Add(77558536, 1, CardLocation.Grave) : own;
        f.Chain(monster, offset, target);
        return f;
    }
    private static void Run()
    {
        Check("Set one Power alongside Widow and Imperm", "Daru T1, alternate artwork", "True", () =>
        {
            var f = new Fixture(1, 0);
            f.Add(76072561, 0, CardLocation.MonsterZone, 5);
            f.Add(98338153, 0, CardLocation.SpellZone, 1);
            f.Add(10045474, 0, CardLocation.SpellZone, 2);
            var power = f.Add(71599346, 0, CardLocation.Hand);
            f.Duel.MainPhase.SpellSetableCards.Add(power);
            if (f.AI.OnSelectIdleCmd(f.Duel.MainPhase).Action != MainPhaseAction.MainAction.SetSpell) return false;
            f.Add(71599345, 0, CardLocation.SpellZone, 3);
            return f.AI.OnSelectIdleCmd(f.Duel.MainPhase).Action != MainPhaseAction.MainAction.SetSpell;
        });
        Check("Power waits until Main 2 and preserves fifth slot", "after battle only", "True", () =>
        {
            var f = new Fixture(3, 0);
            f.Duel.MainPhase.SpellSetableCards.Add(f.Add(71599346, 0, CardLocation.Hand));
            if (f.AI.OnSelectIdleCmd(f.Duel.MainPhase).Action == MainPhaseAction.MainAction.SetSpell) return false;
            f.Duel.Phase = DuelPhase.Main2;
            if (f.AI.OnSelectIdleCmd(f.Duel.MainPhase).Action != MainPhaseAction.MainAction.SetSpell) return false;
            for (int i = 0; i < 4; i++) f.Add(10045474, 0, CardLocation.SpellZone, i);
            return f.AI.OnSelectIdleCmd(f.Duel.MainPhase).Action != MainPhaseAction.MainAction.SetSpell;
        });
        Check("Power defends lethal with other cards at risk", "Daru T2, no inherited attributes", "True", () =>
        {
            var f = new Fixture(2);
            f.Duel.Phase = DuelPhase.Battle;
            f.Duel.Fields[0].LifePoints = 1700;
            f.Duel.Fields[0].UnderAttack = true;
            var power = f.Add(71599346, 0, CardLocation.SpellZone);
            power.Position = (int)CardPosition.FaceDownDefence;
            f.Add(98338153, 0, CardLocation.SpellZone, 1);
            var attacker = f.Add(4881365, 1, CardLocation.MonsterZone);
            f.Duel.Fields[1].BattlingMonster = attacker;
            if (f.Offer(power) != 0) return false;
            var other = f.Add(89631139, 1, CardLocation.MonsterZone, 1);
            return f.Bot.OnSelectCard(
                new List<ClientCard> { other, attacker }, 1, 1, HintMsg.Remove, false).Single() == attacker;
        });
        Check("Power counts only this turn's resolved attributes", "opponent turn with a board", "True", () =>
        {
            var f = new Fixture(2);
            var power = f.Add(71599346, 0, CardLocation.SpellZone);
            power.Position = (int)CardPosition.FaceDownDefence;
            var raye = f.Add(26077389, 0, CardLocation.Grave);
            var zero = f.Add(76072561, 0, CardLocation.MonsterZone, 5);
            f.Add(89631139, 1, CardLocation.MonsterZone);
            foreach (var c in new[] { raye, zero })
            {
                if (!f.Bot.OnPreActivate(c)) return false;
                f.Bot.OnChaining(0, c);
                f.Chain(c, 1);
                f.Bot.OnChainSolved(1);
                f.Duel.CurrentChain.Clear();
                f.Duel.CurrentChainInfo.Clear();
                f.Bot.OnChainEnd();
                if (c == raye && f.Handler("PowerEffect", power)) return false;
            }
            if (!f.Handler("PowerEffect", power)) return false;
            f.Duel.Turn++;
            f.Bot.OnNewTurn();
            return !f.Handler("PowerEffect", power);
        });
        Check("Widow answers Queen below protected Alligator", "Daru T2, chain links 1 and 2", "True", () =>
        {
            var f = new Fixture(2);
            var queen = f.Add(26311506, 1, CardLocation.MonsterZone);
            var knight = f.Add(4881365, 1, CardLocation.MonsterZone, 1);
            var widow = f.Add(98338153, 0, CardLocation.SpellZone);
            widow.Position = (int)CardPosition.FaceDownDefence;
            foreach (int id in new[] { 63166095, 20508881, 38817296 }) f.Add(id, 0, CardLocation.Grave);
            f.Chain(queen, 0);
            f.Chain(knight, 1);
            if ((bool)Call(f.Bot, "IsWidowTarget", knight) || f.Offer(widow) != 0) return false;
            return f.AI.GetSelectedCards().Select(new List<ClientCard> { knight, queen }, 1, 1).Single() == queen &&
                f.Bot.OnSelectYesNo(98338152 * 16);
        });
        Check("Queen protection is conditional", "field effect and public codes", "True", () =>
        {
            var f = new Fixture(2);
            var queen = f.Add(26311506, 1, CardLocation.MonsterZone);
            var knight = f.Add(4881365, 1, CardLocation.MonsterZone, 1);
            var other = f.Add(23434538, 1, CardLocation.MonsterZone, 2);
            if ((bool)Call(f.Bot, "CanTargetWithMonsterEffect", knight) ||
                !(bool)Call(f.Bot, "CanTargetWithMonsterEffect", other)) return false;
            Set(queen, "Disabled", 1);
            return (bool)Call(f.Bot, "IsWidowTarget", knight);
        });
        Check("Zero removes direct attacker on Wizard", "Daru T2, non-targeting trade", "True", () =>
        {
            var f = new Fixture(2);
            var zero = f.Add(76072561, 0, CardLocation.MonsterZone, 5);
            f.Add(26311506, 0, CardLocation.MonsterZone, 2);
            f.Add(26077389, 0, CardLocation.Grave);
            f.Add(37351134, 0, CardLocation.Grave);
            var knight = f.Add(4881365, 1, CardLocation.MonsterZone);
            var rocket = f.Add(4040906, 1, CardLocation.MonsterZone, 1);
            f.Chain(f.Add(40235813, 1, CardLocation.SpellZone), 0);
            if (!f.Handler("ZeroEffect", zero, 1) || !f.Bot.OnSelectYesNo(76072561 * 16 + 2)) return false;
            var cards = new List<ClientCard> { rocket, knight };
            return ((IList<ClientCard>)Call(f.Bot, "SelectZeroDestroyTarget", cards, 1, 1)).Single() == knight &&
                (bool)Call(f.Bot, "ResistsDestruction", rocket);
        });
        Check("Raye recovers value before second Dice", "Daru T2, one banished and one still in GY", "True", () =>
        {
            var f = new Fixture(2);
            var raye = f.Add(26077389, 0, CardLocation.MonsterZone);
            var kagari = f.Add(63288574, 0, CardLocation.Extra);
            var amatsu = f.Add(25072579, 0, CardLocation.Extra, 1);
            f.Add(63166095, 0, CardLocation.Grave);
            f.Add(76630812, 1, CardLocation.Grave);
            f.Chain(f.Add(76630812, 1, CardLocation.Removed), 1, raye);
            f.Duel.ChainTargets.Add(raye);
            if (!f.Handler("RayeEffect", raye)) return false;
            return f.AI.GetSelectedCards().Select(new List<ClientCard> { amatsu, kagari }, 1, 1).Single() == kagari;
        });
        Check("Widow never forced onto Zero", "Blue-Eyes T4, Azure-Eyes summon effect", "True", () =>
        {
            var f = new Fixture(4, 0);
            f.Add(76072561, 0, CardLocation.MonsterZone, 5);
            var azure = f.Add(40908371, 1, CardLocation.MonsterZone);
            var widow = f.Add(98338153, 0, CardLocation.Hand);
            f.Chain(azure, 0);
            f.Bot.OnChainSolved(1);
            f.Duel.CurrentChain.Clear();
            f.Duel.CurrentChainInfo.Clear();
            return !f.Bot.OnPreActivate(widow) && !(bool)Call(f.Bot, "IsWidowTarget", azure);
        });
        Check("Azure-Eyes protects only dragons present at resolution", "Blue-Eyes T4-T5", "True", () =>
        {
            var f = new Fixture(4, 0);
            var azure = f.Add(40908371, 1, CardLocation.MonsterZone);
            var early = f.Add(89631139, 1, CardLocation.MonsterZone, 1);
            f.Chain(azure, 0);
            f.Bot.OnChainSolved(1);
            f.Duel.Turn++;
            var late = f.Add(89631139, 1, CardLocation.MonsterZone, 2);
            bool protectedEarly = !(bool)Call(f.Bot, "CanTargetWithMonsterEffect", early);
            bool lateAllowed = (bool)Call(f.Bot, "CanTargetWithMonsterEffect", late);
            f.Duel.Turn++;
            return protectedEarly && lateAllowed && (bool)Call(f.Bot, "CanTargetWithMonsterEffect", early);
        });
        Check("Negated or standby Azure-Eyes grants no shield", "distinct Lua offsets", "True", () =>
        {
            var f = new Fixture(5);
            var azure = f.Add(40908371, 1, CardLocation.MonsterZone);
            f.Chain(azure, 0);
            f.Duel.NegatedChainIndexList.Add(1);
            f.Bot.OnChainSolved(1);
            f.Chain(azure, 1);
            f.Bot.OnChainSolved(2);
            return (bool)Call(f.Bot, "CanTargetWithMonsterEffect", azure);
        });
        Check("Multirole recycle still needs Shizuku", "intentional self target only", "True", () =>
        {
            var f = new Fixture(3, 0);
            f.Duel.Phase = DuelPhase.End;
            f.Add(24010609, 0, CardLocation.SpellZone);
            var widow = f.Add(98338152, 0, CardLocation.Hand);
            if (f.Bot.OnPreActivate(widow)) return false;
            f.Add(90673288, 0, CardLocation.MonsterZone, 5);
            return f.Bot.OnPreActivate(widow) && f.Handler("WidowAnchorEndPhaseEffect", widow);
        });
        Check("Raye chooses recovery over an unusable Kaina", "Blue-Eyes T5", "True", () =>
        {
            var f = new Fixture(5);
            f.Duel.Phase = DuelPhase.Battle;
            var raye = f.Add(26077387, 0, CardLocation.MonsterZone);
            var kagari = f.Add(63288573, 0, CardLocation.Extra);
            var kaina = f.Add(12421694, 0, CardLocation.Extra);
            f.Add(63166095, 0, CardLocation.Grave);
            f.Chain(f.Add(40908371, 1, CardLocation.MonsterZone), 0);
            f.Bot.OnChainSolved(1);
            f.Duel.CurrentChain.Clear();
            f.Duel.CurrentChainInfo.Clear();
            f.Bot.SetCard(ExecutorType.Activate, raye, raye.Id * 16);
            Call(f.Bot, "RayeSelectTarget");
            return f.AI.GetSelectedCards().Select(new List<ClientCard> { kaina, kagari }, 1, 1).Single() == kagari;
        });
        Check("Zero can remove an activating field with follow-up", "Archfiend T3, no set counter", "True", () =>
        {
            var f = new Fixture(3);
            var zero = f.Add(76072561, 0, CardLocation.MonsterZone, 5);
            f.Add(76072561, 0, CardLocation.Extra);
            f.Add(26077387, 0, CardLocation.Grave);
            f.Add(37351133, 0, CardLocation.Grave);
            var field = f.Add(90764871, 1, CardLocation.SpellZone, 5);
            f.Chain(field, 0);
            return f.Handler("ZeroEffect", zero, 1) && Call(f.Bot, "GetBestZeroDestroyTarget") == field;
        });
        Check("Shifter blocks Linkage through the following turn", "Kashtira T1-T2", "True", () =>
        {
            var f = new Fixture(1);
            var linkage = f.Add(9726841, 0, CardLocation.Hand);
            f.Chain(f.Add(91800273, 1, CardLocation.Grave), 0);
            f.Bot.OnChainSolved(1);
            f.Duel.Turn = 2;
            if (f.Bot.OnPreActivate(linkage)) return false;
            f.Duel.Turn = 3;
            return !(bool)Call(f.Bot, "GraveRedirectActive");
        });
        Check("Arise-Heart redirect ends on removal", "live replacement", "True", () =>
        {
            var f = new Fixture(2, 0);
            f.Add(48626373, 1, CardLocation.MonsterZone);
            if (!(bool)Call(f.Bot, "GraveRedirectActive")) return false;
            f.Duel.Fields[1].MonsterZone[0] = null;
            return !(bool)Call(f.Bot, "GraveRedirectActive");
        });
        Check("Reject lethal reflection only", "Burn T9, 1300 LP", "True", () =>
        {
            var f = new Fixture(9, 0);
            f.Duel.Fields[0].LifePoints = 1300;
            var shizuku = f.Add(90673288, 0, CardLocation.MonsterZone, 5);
            var bounder = f.Add(2851070, 1, CardLocation.MonsterZone, 1);
            var other = f.Add(23434538, 1, CardLocation.MonsterZone, 2);
            if (f.Bot.OnPreBattleBetween(shizuku, bounder) || !f.Bot.OnPreBattleBetween(shizuku, other)) return false;
            bounder.Position = (int)CardPosition.FaceUpDefence;
            return !(bool)Call(f.Bot, "LethalReflection", shizuku, bounder);
        });
        Check("Reserve the fifth spell zone", "Burn T9", "True", () =>
        {
            var f = new Fixture(9, 0);
            f.Duel.Phase = DuelPhase.Main2;
            for (int i = 0; i < 3; i++) f.Add(98338152, 0, CardLocation.SpellZone, i);
            if (!(bool)Call(f.Bot, "CanSetInteraction")) return false;
            f.Add(51227866, 0, CardLocation.SpellZone, 3);
            return !(bool)Call(f.Bot, "CanSetInteraction");
        });
        Check("Avoid stranded link in a three-body cleanup", "no second link available", "False", () =>
        {
            var f = new Fixture(3, 0);
            f.Duel.Phase = DuelPhase.Main2;
            f.Add(63166095, 0, CardLocation.Hand);
            f.Add(63288573, 0, CardLocation.MonsterZone, 5);
            f.Add(31386180, 0, CardLocation.MonsterZone, 1);
            f.Add(37351133, 0, CardLocation.MonsterZone, 2);
            var zeke = f.Add(75147529, 0, CardLocation.Extra);
            f.Duel.MainPhase.SpecialSummonableCards.Add(zeke);
            f.Bot.SetCard(ExecutorType.SpSummon, zeke, -1);
            return Call(f.Bot, "ClearMainZonesAfterBattle");
        });
        Check("Zero escapes Drillbeam before Maxx C", "Apophis T2, both offered", "1", () =>
        {
            var f = new Fixture(2);
            var zero = f.Add(76072561, 0, CardLocation.MonsterZone, 5);
            var maxx = f.Add(23434538, 0, CardLocation.Hand);
            f.Add(26077387, 0, CardLocation.Grave);
            f.Add(37351133, 0, CardLocation.Grave);
            f.Chain(f.Add(29095457, 1, CardLocation.SpellZone), 0, zero);
            f.Duel.ChainTargets.Add(zero);
            return f.AI.OnSelectChain(new[] { maxx, zero },
                new[] { maxx.Id * 16, zero.Id * 16 + 1 }, new[] { false, false });
        });
        Check("Widow takes activating Beryl with no other backrow", "opponent Main, three spells", "True", () =>
        {
            var f = new Fixture(2);
            var widow = f.Add(98338152, 0, CardLocation.SpellZone);
            widow.Position = (int)CardPosition.FaceDownDefence;
            foreach (int id in new[] { 63166095, 51227866, 34433770 })
                f.Add(id, 0, CardLocation.Grave);
            f.Chain(f.Add(63198739, 1, CardLocation.MonsterZone), 0);
            return f.Offer(widow) == 0 && f.Bot.OnSelectYesNo(98338152 * 16);
        });
        Check("Zero takes a set blocker after splitting", "c76072561 offset 2, unknown identity", "True", () =>
        {
            var f = new Fixture(2, 0);
            var set = new ClientCard(0, CardLocation.MonsterZone, 0,
                (int)CardPosition.FaceDownDefence) { Controller = 1 };
            f.Duel.Fields[1].MonsterZone[0] = set;
            var own = f.Add(26077387, 0, CardLocation.MonsterZone);
            if (!f.Bot.OnSelectYesNo(76072561 * 16 + 2)) return false;
            var cards = new List<ClientCard> { own, set };
            var selected = (IList<ClientCard>)Call(f.Bot, "SelectZeroDestroyTarget", cards, 1, 1);
            return selected.Count == 1 && selected[0] == set;
        });
        Check("Zero passes with only our cards", "No opponent field", "False", () =>
        {
            var f = new Fixture(2, 0);
            f.Add(26077387, 0, CardLocation.MonsterZone);
            return f.Bot.OnSelectYesNo(76072561 * 16 + 2);
        });
        Check("Zero keeps a valid planned answer through resolution", "Existing target still live, chain bonus gone", "True", () =>
        {
            var f = new Fixture(5, 1);
            var planned = f.Add(89631139, 1, CardLocation.MonsterZone);
            var other = f.Add(18940556, 1, CardLocation.MonsterZone, 1);
            typeof(SkyStriker2026Executor).GetField("ZeroDestroyTarget", Flags).SetValue(f.Bot, planned);
            if (!f.Bot.OnSelectYesNo(76072561 * 16 + 2)) return false;
            var offered = new List<ClientCard> { other, planned };
            return ((IList<ClientCard>)Call(f.Bot, "SelectZeroDestroyTarget", offered, 1, 1)).Single() == planned;
        });
        Check("Temporary negation permits removal without a redundant negate", "Tyranno and Winda", "True", () =>
        {
            var f = new Fixture(2, 0);
            var tyranno = f.Add(18940556, 1, CardLocation.MonsterZone);
            var winda = f.Add(94977269, 1, CardLocation.MonsterZone, 1);
            Set(tyranno, "Disabled", 1);
            Set(winda, "Disabled", 1);
            return Call(f.Bot, "GetBestTacticalMonsterTarget", true) == null &&
                (int)Call(f.Bot, "GetLemnisgateBounceValue", tyranno) >= 2500 &&
                (int)Call(f.Bot, "GetRemovalThreatScore", winda) > (int)Call(f.Bot, "GetObservedThreatScore", winda);
        });
        Check("Hold Fallen against an equip alone on the opponent turn", "No removal follow-up", "0", () =>
        {
            var f = new Fixture(3, 1);
            var equip = f.Add(89812483, 1, CardLocation.SpellZone);
            equip.SetEquipTarget(f.Add(27268998, 1, CardLocation.MonsterZone));
            return Call(f.Bot, "GetSpellTrapDestructionScore", equip);
        });
        Check("Winda blocks destruction until disabled", "c94977269 e3, e4", "True", () =>
        {
            var f = new Fixture(2, 0);
            var winda = f.Add(94977269, 1, CardLocation.MonsterZone);
            var score = (int)Call(f.Bot, "GetObservedThreatScore", winda);
            if (f.Bot.OnSelectYesNo(76072561 * 16 + 2) ||
                (bool)Call(f.Bot, "IsLiveAzaleaDestroyTarget", winda)) return false;
            Set(winda, "Disabled", 1);
            return f.Bot.OnSelectYesNo(76072561 * 16 + 2) &&
                (bool)Call(f.Bot, "IsLiveAzaleaDestroyTarget", winda) &&
                (int)Call(f.Bot, "GetObservedThreatScore", winda) < score;
        });
        Check("A fresh shield invalidates the previous Zero target", "Max Metalmorph attached after activation", "True", () =>
        {
            var f = new Fixture(2, 0);
            var boss = f.Add(80870883, 1, CardLocation.MonsterZone);
            if (!f.Bot.OnSelectYesNo(76072561 * 16 + 2)) return false;
            var equip = f.Add(89812483, 1, CardLocation.SpellZone);
            equip.SetEquipTarget(boss);
            Set(boss, "Disabled", 1);
            var cards = new List<ClientCard> { boss, equip };
            var selected = (IList<ClientCard>)Call(f.Bot, "SelectZeroDestroyTarget", cards, 1, 1);
            if (selected.Single() != equip || (bool)Call(f.Bot, "CanDestroyWithFallen", boss)) return false;
            Set(equip, "Disabled", 1);
            return (bool)Call(f.Bot, "CanDestroyWithFallen", boss);
        });
        Check("MST strips protection before guessing at a set card", "Max Metalmorph on a monster in Main1", "True", () =>
        {
            var f = new Fixture(2, 0);
            var set = new ClientCard(0, CardLocation.SpellZone, 0,
                (int)CardPosition.FaceDownDefence) { Controller = 1 };
            f.Duel.Fields[1].SpellZone[0] = set;
            var equip = f.Add(89812483, 1, CardLocation.SpellZone, 1);
            equip.SetEquipTarget(f.Add(80870883, 1, CardLocation.MonsterZone));
            if (!f.Handler("MysticalSpaceTyphoonEffect", f.Add(5318639, 0, CardLocation.Hand))) return false;
            return f.AI.GetSelectedCards().Select(new List<ClientCard> { set, equip }, 1, 1).Single() == equip;
        });
        Check("Hu-Li protects its archetype across the field", "Equip on Ni-Ni, c6327734 protects both", "True", () =>
        {
            var f = new Fixture(2, 0);
            var hu = f.Add(6327734, 1, CardLocation.MonsterZone);
            var ni = f.Add(54862960, 1, CardLocation.MonsterZone, 1);
            var equip = f.Add(43527730, 1, CardLocation.SpellZone);
            equip.SetEquipTarget(ni);
            if ((bool)Call(f.Bot, "CanDestroyWithFallen", ni) ||
                (bool)Call(f.Bot, "IsLiveAzaleaDestroyTarget", equip) ||
                Call(f.Bot, "GetBestTacticalMonsterTarget", true) != null ||
                Call(f.Bot, "GetBestZeroDestroyTarget") != hu) return false;
            Set(hu, "Disabled", 1);
            return (bool)Call(f.Bot, "CanDestroyWithFallen", ni) &&
                (bool)Call(f.Bot, "IsLiveAzaleaDestroyTarget", equip);
        });
        Check("Zeke avoids a self-banish when only the opponent is protected", "c75147529 target required", "False", () =>
        {
            var f = new Fixture(2, 0);
            f.Add(55410871, 1, CardLocation.MonsterZone);
            return f.Handler("ZekeEffect", f.Add(75147529, 0, CardLocation.MonsterZone));
        });
        Check("Lemnisgate can return Chaos MAX through protection", "No targeting at field return", "True", () =>
        {
            var f = new Fixture(2, 0);
            var boss = f.Add(55410871, 1, CardLocation.MonsterZone);
            var body = f.Add(89631139, 1, CardLocation.MonsterZone, 1);
            var selected = (IList<ClientCard>)Call(f.Bot, "SelectLemnisgateBounceTargets",
                new List<ClientCard> { body, boss }, 1, 1);
            return selected.Single() == boss && (int)Call(f.Bot, "GetLemnisgateBounceValue", boss) >= 2500 &&
                (int)Call(f.Bot, "GetZeroDestroyScore", boss) == 0;
        });
        Check("Switch objectives as the public board changes", "Same turn, no hidden information", "Survive,BreakBoard,Control,Rebuild,Finish", () =>
        {
            var f = new Fixture(4, 0);
            f.Add(89631139, 1, CardLocation.MonsterZone);
            f.Duel.Fields[0].LifePoints = 2500;
            var goals = new List<object> { Call(f.Bot, "CurrentGoal") };
            f.Duel.Fields[0].LifePoints = 8000;
            goals.Add(Call(f.Bot, "CurrentGoal"));
            f.Duel.Fields[1].MonsterZone[0] = null;
            f.Add(26077387, 0, CardLocation.Hand);
            goals.Add(Call(f.Bot, "CurrentGoal"));
            f.Duel.Fields[0].Hand.Clear();
            goals.Add(Call(f.Bot, "CurrentGoal"));
            goals.Add(Call(f.Bot, "ChooseGoal", true, true, true, false));
            return string.Join(",", goals);
        });
        Check("Reserve live Lemnisgate only with two pairs in Main 2", "Count both grave resources", "False,False,True", () =>
        {
            var f = new Fixture(2, 0);
            f.Add(34433770, 0, CardLocation.Hand);
            f.Add(26077387, 0, CardLocation.Grave);
            f.Add(63166095, 0, CardLocation.Grave);
            var values = new List<object> { Call(f.Bot, "CanSetLemnisgate") };
            f.Duel.Phase = DuelPhase.Main2;
            values.Add(Call(f.Bot, "CanSetLemnisgate"));
            f.Add(37351133, 0, CardLocation.Grave);
            f.Add(9726840, 0, CardLocation.Grave);
            values.Add(Call(f.Bot, "CanSetLemnisgate"));
            return string.Join(",", values);
        });
        Check("Duster: salvage Shark by banishing public Snow", "232745 turn 5; offers reconstructed; Snow public in GY", "0", () =>
        {
            var f = new Fixture(5);
            var shark = f.Add(51227866, 0, CardLocation.SpellZone);
            shark.Position = (int)CardPosition.FaceDownDefence;
            f.Add(55623480, 1, CardLocation.Grave);
            f.Chain(f.Add(18144506, 1, CardLocation.SpellZone), 0);
            return f.Offer(shark);
        });
        Check("Duster: no monster means no profitable Crown or Widow", "232745 turn 5 empty enemy MZ; hypothetical offers are negative robustness only", "-1", () =>
        {
            var f = new Fixture(5);
            f.Chain(f.Add(18144506, 1, CardLocation.SpellZone), 0);
            return f.Offer(f.Add(98829635, 0, CardLocation.SpellZone, 0),
                f.Add(98338152, 0, CardLocation.SpellZone, 1));
        });
        Check("Lumina revival: Ultimate field mode chains before extension", "232745 turn 15 Main1; matching script offset 0", "0", () =>
        {
            ClientCard sky; var f = Ultimate(95503687, 0, out sky);
            return f.Offer(sky);
        });
        Check("Michael banish: protect own MZ body immediately", "232745 turn 15 target Raye; matching script offset 0", "0", () =>
        {
            ClientCard sky; var f = Ultimate(4779823, 0, out sky);
            return f.Offer(sky);
        });
        Check("Lumina end mill is not its revival", "negative variant: offset 1 End Phase, no target", "-1", () =>
        {
            ClientCard sky; var f = Ultimate(95503687, 1, out sky);
            f.Duel.CurrentChainInfo.Last().Targets.Clear();
            f.Duel.Phase = DuelPhase.End;
            return f.Offer(sky);
        });
        Check("Unavailable Crown cannot veto an offered Widow", "dispatcher negative: Crown exists but is absent from legal offers", "0", () =>
        {
            var f = new Fixture();
            var raiden = f.Add(77558536, 1, CardLocation.MonsterZone);
            f.Chain(raiden, 0);
            f.Add(98829635, 0, CardLocation.SpellZone, 0);
            var widow = f.Add(98338152, 0, CardLocation.SpellZone, 1);
            return f.Offer(widow);
        });
        Check("Inconclusive plan is not a veto over Engage", "232745 repeated considered=4; projection cannot price missing targets", "True", () =>
        {
            var f = new Fixture(14, 0);
            f.Add(63288573, 0, CardLocation.MonsterZone, 5);
            var engage = f.Add(63166095, 0, CardLocation.Hand);
            f.Add(98338152, 0, CardLocation.Hand);
            f.Add(77558536, 1, CardLocation.MonsterZone);
            f.Duel.Fields[0].SetInitialDeck(new List<NamedCard> { NamedCard.Get(9726840) });
            f.Duel.MainPhase.ActivableCards.Add(engage);
            return f.Handler("EngageEffect", engage);
        });
        Check("Battle lethal preserves Upstart and Engage", "controlled variant: 2000 attacker vs 1500 LP, empty board", "False/False", () =>
        {
            var f = new Fixture(14, 0);
            f.Duel.Fields[1].LifePoints = 1500;
            var zero = f.Add(76072561, 0, CardLocation.MonsterZone, 5);
            Set(zero, "Attack", 2000);
            var upstart = f.Add(70368879, 0, CardLocation.Hand);
            var engage = f.Add(63166095, 0, CardLocation.Hand);
            return f.Handler("UpstartGoblinEffect", upstart) + "/" +
                f.Bot.OnPreActivate(engage);
        });
        Check("Unknown defense does not manufacture proven lethal", "negative variant: unknown facedown monster", "True", () =>
        {
            var f = new Fixture(14, 0);
            f.Duel.Fields[1].LifePoints = 1500;
            f.Add(76072561, 0, CardLocation.MonsterZone, 5);
            f.Duel.Fields[1].MonsterZone[0] = new ClientCard(0, CardLocation.MonsterZone, 0,
                (int)CardPosition.FaceDownDefence) { Controller = 1 };
            return f.Bot.OnPreActivate(f.Add(63166095, 0, CardLocation.Hand));
        });
        Check("Two attackers prefer battle over a draw", "controlled supported line: Raye + Roze = 3000 vs 2500 LP", "ToBattlePhase", () =>
        {
            var f = new Fixture(14, 0);
            f.Duel.Fields[1].LifePoints = 2500;
            f.Add(26077387, 0, CardLocation.MonsterZone, 0);
            f.Add(37351133, 0, CardLocation.MonsterZone, 1);
            var draw = f.Add(70368879, 0, CardLocation.Hand);
            draw.ActionActivateIndex[draw.Id * 16] = 0;
            f.Duel.MainPhase.ActivableCards.Add(draw);
            f.Duel.MainPhase.ActivableDescs.Add(draw.Id * 16);
            f.Duel.MainPhase.CanBattlePhase = true;
            return f.AI.OnSelectIdleCmd(f.Duel.MainPhase).Action;
        });
        Check("Known blocker plus remaining attacker is lethal", "controlled supported line: 3000 destroys 2500 normal Fusion then 1500 direct vs 2000 LP", "False", () =>
        {
            var f = new Fixture(14, 0);
            f.Duel.Fields[1].LifePoints = 2000;
            var attacker = f.Add(63288573, 0, CardLocation.MonsterZone, 5);
            Set(attacker, "Attack", 3000);
            f.Add(26077387, 0, CardLocation.MonsterZone, 0);
            var defender = f.Add(41462083, 1, CardLocation.MonsterZone);
            Set(defender, "Attack", 2500);
            return f.Handler("UpstartGoblinEffect", f.Add(70368879, 0, CardLocation.Hand));
        });
        Check("Lemnisgate bounce defers to free safe battle", "controlled variant: 3000 Kagari vs 2500 normal Fusion, no enemy backrow", "False", () =>
        {
            var f = new Fixture(14, 0);
            var kagari = f.Add(63288573, 0, CardLocation.MonsterZone, 5);
            Set(kagari, "Attack", 3000);
            f.Add(41462083, 1, CardLocation.MonsterZone); // Thousand Dragon, normal Fusion
            foreach (int id in new[] { 98338152, 51227866, 76072561, 90673288 })
                f.Add(id, 0, CardLocation.Grave);
            return f.Handler("LemnisgateEffect", f.Add(34433770, 0, CardLocation.Hand));
        });
        Check("Lemnisgate GY cannot replace a fresh attacking Kagari for free value", "negative variant: opponent battle, no endangered material; Blue-Eyes weaker than Kagari", "False", () =>
        {
            var f = new Fixture(15);
            f.Duel.Phase = DuelPhase.BattleStart;
            var kagari = f.Add(63288573, 0, CardLocation.MonsterZone, 5);
            Set(kagari, "Attack", 4000);
            f.Add(89631139, 1, CardLocation.MonsterZone);
            f.Add(12421694, 0, CardLocation.Extra);
            return f.Handler("LemnisgateEffect", f.Add(34433770, 0, CardLocation.Grave));
        });
        Check("Lemnisgate GY keeps normal Main Phase link free", "matches existing native lemn-grave fixture", "False", () =>
        {
            var f = new Fixture(14, 0);
            f.Add(52340445, 0, CardLocation.MonsterZone);
            f.Add(63288573, 0, CardLocation.Extra);
            f.Add(63166095, 0, CardLocation.Grave);
            return f.Handler("LemnisgateEffect", f.Add(34433770, 0, CardLocation.Grave));
        });
        Check("Negated monster is not assumed harmless after destruction", "negative: disabled Shaddoll still has unmodeled GY trigger", "True", () =>
        {
            var f = new Fixture(14, 0);
            f.Duel.Fields[1].LifePoints = 100;
            var kagari = f.Add(63288573, 0, CardLocation.MonsterZone, 5);
            Set(kagari, "Attack", 4000);
            var construct = f.Add(20366274, 1, CardLocation.MonsterZone);
            Set(construct, "Disabled", 1);
            return f.Bot.OnPreActivate(f.Add(63166095, 0, CardLocation.Hand));
        });
        // Exercise the printed IDs in the December 19 Main Deck, plus an
        // off-list spell. Engine activation legality is tested separately.
        foreach (int id in new[] { 71599346, 63166095, 98338153, 34433770, 70368879,
            30271097, 32807848, 20508881, 5318639, 38817296, 55144522 })
        {
            Check("Alternate Linkage follows " + id, "pending spell, empty field", "True", () =>
            {
                var f = new Fixture(2, 0);
                f.Add(76072561, 0, CardLocation.Extra);
                var source = f.Add(id, 0, CardLocation.SpellZone);
                var linkage = f.Add(9726841, 0, CardLocation.Hand);
                f.Chain(source, 0);
                return f.Offer(linkage) == 0;
            });
        }
        Check("Send only the offered pending copy", "spell CL1, opponent CL2, alternate Linkage CL3", "True", () =>
        {
            var f = new Fixture(2, 0);
            var source = f.Add(98338153, 0, CardLocation.SpellZone);
            var other = f.Add(98338153, 0, CardLocation.SpellZone, 1);
            var linkage = f.Add(9726841, 0, CardLocation.SpellZone, 2);
            f.Chain(source, 0);
            f.Chain(f.Add(27548199, 1, CardLocation.MonsterZone), 0);
            f.Chain(linkage, 0);
            f.Duel.SolvingChainIndex = 3;
            var cards = new List<ClientCard> { other, source };
            var choice = f.Bot.OnSelectCard(cards, 1, 1, HintMsg.ToGrave, false);
            cards.Remove(source);
            return choice.Single() == source && Call(f.Bot, "PendingLinkageSpell", cards) == null;
        });
        Check("Skip ineligible Linkage sources", "persistent, trap, opposing, negated or resolved", "True", () =>
        {
            var f = new Fixture(2, 0);
            f.Chain(f.Add(35371948, 0, CardLocation.SpellZone, 5), 0);
            f.Chain(f.Add(81674782, 0, CardLocation.SpellZone), 0);
            f.Chain(f.Add(56747793, 0, CardLocation.SpellZone, 1), 0);
            f.Chain(f.Add(10045474, 0, CardLocation.SpellZone, 2), 0);
            f.Chain(f.Add(70368879, 1, CardLocation.SpellZone), 0);
            f.Chain(f.Add(32807848, 0, CardLocation.SpellZone, 3), 0);
            f.Duel.NegatedChainIndexList.Add(6);
            f.Chain(f.Add(63166095, 0, CardLocation.SpellZone, 4), 0);
            f.Duel.SolvingChainIndex = 7;
            return Call(f.Bot, "PendingLinkageSpell", new object[] { null }) == null;
        });
        Check("No spell send with occupied EMZ", "existing Ace must leave first", "True", () =>
        {
            var f = new Fixture(2, 0);
            f.Add(63288574, 0, CardLocation.MonsterZone, 5);
            f.Chain(f.Add(63166095, 0, CardLocation.SpellZone), 0);
            return Call(f.Bot, "PendingLinkageSpell", new object[] { null }) == null;
        });
        Check("Freshly set Linkage is not future battle fuel", "negative: only lethal with a Quick-Play set this turn", "True", () =>
        {
            var f = new Fixture(14, 0);
            f.Duel.Fields[1].LifePoints = 7000;
            f.Add(8491308, 0, CardLocation.MonsterZone, 5);
            f.Add(63288573, 0, CardLocation.Extra);
            f.Add(76072561, 0, CardLocation.Extra);
            f.Add(26077387, 0, CardLocation.Grave);
            f.Add(37351133, 0, CardLocation.Grave);
            var linkage = f.Add(9726840, 0, CardLocation.SpellZone);
            linkage.Position = (int)CardPosition.FaceDownDefence;
            f.Bot.OnMove(linkage, 0, (int)CardLocation.Hand, 0, (int)CardLocation.SpellZone);
            return f.Bot.OnPreActivate(f.Add(63166095, 0, CardLocation.Hand));
        });
        Check("Lemnisgate GY accepts a real defensive timing gain", "positive: opponent Battle; weaker Shizuku converts to legal Kaina", "True", () =>
        {
            var f = new Fixture(15);
            f.Duel.Phase = DuelPhase.BattleStart;
            f.Add(90673288, 0, CardLocation.MonsterZone, 5);
            f.Add(89631139, 1, CardLocation.MonsterZone);
            f.Add(12421694, 0, CardLocation.Extra);
            return f.Handler("LemnisgateEffect", f.Add(34433770, 0, CardLocation.Grave));
        });
        Check("Lemnisgate keeps free battle plan after entering Battle", "native fixture found Main1 hold could become wasteful BattleStart activation", "False", () =>
        {
            var f = new Fixture(3, 0);
            f.Duel.Phase = DuelPhase.BattleStart;
            f.Add(89631139, 0, CardLocation.MonsterZone);
            f.Add(41462083, 1, CardLocation.MonsterZone);
            foreach (int id in new[] { 98338152, 51227866, 76072561, 90673288 })
                f.Add(id, 0, CardLocation.Grave);
            return f.Handler("LemnisgateEffect", f.Add(34433770, 0, CardLocation.Hand));
        });
    }
    private static void LiveChecks()
    {
        Check("Discard preserves the last draw, a second draw frees it", "live Lua and remaining hand", "True", () =>
        {
            var f = new Fixture(2, 0);
            var draw = f.Add(71599346, 0, CardLocation.Hand);
            var other = f.Add(30271097, 0, CardLocation.Hand);
            var offers = new List<ClientCard> { draw, other };
            if (((List<ClientCard>)Call(f.Bot, "OrderDiscardOptions", offers, 1, 1)).First() != other)
                return false;
            f.Add(70368879, 0, CardLocation.Hand);
            return ((List<ClientCard>)Call(f.Bot, "OrderDiscardOptions", offers, 1, 1)).First() == draw;
        });
        Check("Discard keeps a starter plus conversion", "preserve route after paying", "True", () =>
        {
            var f = new Fixture(2, 0);
            f.Add(63288574, 0, CardLocation.Extra);
            var link = f.Add(9726841, 0, CardLocation.Hand);
            var starter = f.Add(26077389, 0, CardLocation.Hand);
            var draw = f.Add(70368879, 0, CardLocation.Hand);
            var offers = new List<ClientCard> { link, starter, draw };
            return ((List<ClientCard>)Call(f.Bot, "OrderDiscardOptions", offers, 1, 1)).First() == draw;
        });
        Environment.SetEnvironmentVariable("SKYSTRIKER_LIVE_LUA", "1");
        Check("CrossTurn V52 snapshot", "regular executor, no lab override", "1351", () =>
        {
            var f = new Fixture();
            return ((System.Collections.IDictionary)typeof(SkyStriker2026Executor)
                .GetField("SkyChoices", Flags).GetValue(f.Bot)).Count;
        });
        Check("Existing public disable changes removal priority", "Game 38, same trap before and after binding", "True", () =>
        {
            var f = new Fixture(3, 0);
            var zero = f.Add(76072561, 0, CardLocation.MonsterZone, 5);
            var trap = f.Add(25542642, 1, CardLocation.SpellZone);
            f.Add(78397661, 0, CardLocation.Extra);
            Set(zero, "Disabled", 1);
            int before = (int)Call(f.Bot, "GetFallenAndVirtuousDestroyScore", trap);
            trap.AddCardTarget(zero);
            int after = (int)Call(f.Bot, "GetFallenAndVirtuousDestroyScore", trap);
            return before < 3500 && after >= 3500 &&
                f.Handler("FallenAndVirtuousEffect", f.Add(30271097, 0, CardLocation.Hand));
        });
        Check("Current target valuation survives an intervening chain", "Game 38, pending public lock", "True", () =>
        {
            var f = new Fixture(3, 0);
            var zero = f.Add(76072561, 0, CardLocation.MonsterZone, 5);
            f.Add(78397661, 0, CardLocation.Extra);
            var trap = f.Add(25542642, 1, CardLocation.SpellZone);
            f.Chain(zero, 0);
            f.Chain(trap, 0, zero);
            var fallen = f.Add(30271097, 0, CardLocation.Hand);
            return f.Offer(fallen) == 0;
        });
        Check("Opponent recovery does not spend an answer on our turn", "same operation, different player", "False/True", () =>
        {
            var f = new Fixture(2, 0);
            var link = f.Chain(f.Add(56651978, 1, CardLocation.Grave), 2);
            object first = Call(f.Bot, "LiveResponse", link);
            f.Duel.Player = 1;
            return first + "/" + Call(f.Bot, "LiveResponse", link);
        });
        Check("Routine Linkage set waits on the first turn", "ordinary set and late fallback differ", "True", () =>
        {
            var f = new Fixture(1, 0);
            f.Add(9726841, 0, CardLocation.Hand);
            var spell = f.Add(98338153, 0, CardLocation.Hand);
            f.Bot.SetCard(ExecutorType.SpellSet, spell, -1);
            return !(bool)Call(f.Bot, "SetUrgentLinkageFuel");
        });
        Check("A target check on the spell is different from a check on its victim", "Linkage source dependency", "True", () =>
        {
            var effect = typeof(SkyStriker2026Executor).GetNestedType("LuaEffect", Flags);
            var entry = Activator.CreateInstance(effect, true);
            var op = effect.GetField("Operation", Flags);
            op.SetValue(entry, "local c=e:GetHandler() if not c:IsRelateToEffect(e) then return end");
            var method = typeof(SkyStriker2026Executor).GetMethod("RequiresSpellOnField", Flags);
            if (!(bool)method.Invoke(null, new[] { entry })) return false;
            op.SetValue(entry, "local tc=Duel.GetFirstTarget() if tc:IsRelateToEffect(e) then return end");
            return !(bool)method.Invoke(null, new[] { entry });
        });
        Check("Self recovery is not removal", "Grave operation", "Recover", () =>
        {
            var f = new Fixture();
            var link = f.Chain(f.Add(56651978, 1, CardLocation.Grave), 2);
            return Call(f.Bot, "ForecastImpact", link);
        });
        Check("Banish cost does not remove our field", "Target in the activating grave", "Recover", () =>
        {
            var f = new Fixture();
            f.Add(90673288, 0, CardLocation.MonsterZone, 5);
            var link = f.Chain(f.Add(17751597, 1, CardLocation.Grave), 0, f.Add(44362883, 1, CardLocation.Grave));
            return Call(f.Bot, "ForecastImpact", link);
        });
        Check("Extra dump and deck search use different groups", "Select from a local group", "Gain", () =>
        {
            var f = new Fixture();
            return Call(f.Bot, "ForecastImpact", f.Chain(f.Add(29948294, 1, CardLocation.SpellZone), 0));
        });
        Check("Multiple possible sources stay possible", "Deck or grave", "Gain, Recover", () =>
        {
            var f = new Fixture();
            return Call(f.Bot, "ForecastImpact", f.Chain(f.Add(1984618, 1, CardLocation.SpellZone), 0));
        });
        Check("Draw grant is not a draw now", "Registered operation", "DeferredDraw", () =>
        {
            var f = new Fixture(2, 0);
            return Call(f.Bot, "ForecastImpact", f.Chain(f.Add(42141493, 1, CardLocation.Hand), 0));
        });
        Check("Same operation changes response with board", "Only a monster is exposed", "False/True", () =>
        {
            var f = new Fixture(2, 0);
            var link = f.Chain(f.Add(44146295, 1, CardLocation.MonsterZone), 0);
            var empty = Call(f.Bot, "LiveResponse", link);
            f.Add(90673288, 0, CardLocation.MonsterZone, 5);
            return empty + "/" + Call(f.Bot, "LiveResponse", link);
        });
        Check("New field activation and subsequent effect", "Public transition and target", "Gain/LockTarget", () =>
        {
            var f = new Fixture();
            var field = f.Add(35371948, 1, CardLocation.SpellZone, 5);
            f.Bot.OnMove(field, 1, (int)CardLocation.Hand, 1, (int)CardLocation.SpellZone);
            f.Bot.OnChaining(1, field);
            var link = new ChainInfo(field, 1, 0);
            f.Duel.CurrentChainInfo.Add(link);
            f.Duel.CurrentChain.Add(field);
            var opening = Call(f.Bot, "ForecastImpact", link);
            f.Bot.OnChainEnd();
            f.Duel.CurrentChainInfo.Clear();
            f.Duel.CurrentChain.Clear();
            var target = f.Add(30271097, 0, CardLocation.SpellZone);
            target.Position = (int)CardPosition.FaceDownDefence;
            f.Bot.OnChaining(1, field);
            return opening + "/" + Call(f.Bot, "ForecastImpact", f.Chain(field, 1, target));
        });
        Check("No observed activation remains ambiguous", "Description zero in isolation", "Unknown", () =>
        {
            var f = new Fixture();
            var c = f.Add(35371948, 1, CardLocation.SpellZone, 5);
            var link = new ChainInfo(c, 1, 0);
            f.Duel.CurrentChainInfo.Add(link);
            return Call(f.Bot, "ForecastImpact", link);
        });
        Check("Set from deck depends on available space", "Same link on two boards", "True/False", () =>
        {
            var f = new Fixture();
            var link = f.Chain(f.Add(30741503, 1, CardLocation.MonsterZone), 0,
                f.Add(57835716, 1, CardLocation.Removed));
            var available = Call(f.Bot, "LiveResponse", link);
            for (int i = 0; i < 5; i++) f.Add(25542642, 1, CardLocation.SpellZone, i);
            return available + "/" + Call(f.Bot, "LiveResponse", link);
        });
        Check("Continuous target belongs to the affected player", "Compare the two controllers", "Disable/Unknown", () =>
        {
            var f = new Fixture();
            var trap = f.Add(25542642, 1, CardLocation.SpellZone);
            var link = new ChainInfo(trap, 1, 0);
            f.Duel.CurrentChainInfo.Add(link);
            link.Targets.Add(f.Add(90673288, 0, CardLocation.MonsterZone, 5));
            var ours = Call(f.Bot, "ForecastImpact", link);
            link.Targets.Clear();
            link.Targets.Add(f.Add(30741503, 1, CardLocation.MonsterZone, 6));
            return ours + "/" + Call(f.Bot, "ForecastImpact", link);
        });
        Check("Alternate printing uses base operation", "Script missing for alternate art", "LoadGrave", () =>
        {
            var f = new Fixture();
            var link = new ChainInfo(f.Add(81439174, 1, CardLocation.SpellZone), 1, 0);
            f.Duel.CurrentChainInfo.Add(link);
            return Call(f.Bot, "ForecastImpact", link);
        });
        Check("Movement belongs to its resolving link", "No cost or cross-link leakage", "True", () =>
        {
            var f = new Fixture();
            var first = f.Chain(f.Add(56651978, 1, CardLocation.Grave), 2);
            var last = f.Chain(f.Add(17751597, 1, CardLocation.Grave), 0);
            var seen = (System.Collections.IDictionary)typeof(SkyStriker2026Executor).GetField("observations", Flags).GetValue(f.Bot);
            Call(f.Bot, "ObserveMovement", 1, CardLocation.Deck, 1, CardLocation.Hand);
            if (seen.Count != 0) return false;
            f.Duel.SolvingChainIndex = 2;
            Call(f.Bot, "ObserveMovement", 1, CardLocation.Grave, 1, CardLocation.Hand);
            if (seen.Contains(first) || Convert.ToString(seen[last]) != "Recover") return false;
            f.Bot.OnChainSolved(2);
            return seen.Count == 0;
        });
    }


    private static object Read(object target, string name)
    {
        return target.GetType().GetField(name, Flags).GetValue(target);
    }

    private static System.Collections.IList Project(Fixture f)
    {
        object state = Call(f.Bot, "CaptureSkyStrategicState");
        return (System.Collections.IList)Call(f.Bot, "ProjectOfferedLinks", state);
    }

    private static void RouteChecks()
    {
        Check("Vision protects last Linkage before attack planning", "draw phase with Zero", "True", () =>
        {
            var f = new Fixture(3, 0);
            f.Duel.Phase = DuelPhase.Draw;
            f.Add(76072561, 0, CardLocation.MonsterZone, 5);
            var vision = f.Add(20508881, 0, CardLocation.Hand);
            if (!f.Handler("RadiantTyphoonVisionEffect", vision)) return false;
            var link = f.Add(9726841, 0, CardLocation.Hand);
            if (f.Handler("RadiantTyphoonVisionEffect", vision) ||
                !(bool)Call(f.Bot, "IsLastBattleLinkage", link)) return false;
            f.Add(9726841, 0, CardLocation.Hand);
            return !(bool)Call(f.Bot, "IsLastBattleLinkage", link);
        });
        Check("Zero waits for our resolving Linkage", "battle replacement before split", "True", () =>
        {
            var f = new Fixture(3, 0);
            f.Duel.Phase = DuelPhase.Battle;
            var zero = f.Add(76072561, 0, CardLocation.MonsterZone, 5);
            zero.Attacked = true;
            f.Add(26077389, 0, CardLocation.Grave);
            f.Add(37351134, 0, CardLocation.Grave);
            f.Chain(f.Add(9726841, 0, CardLocation.SpellZone), 0);
            if (f.Handler("ZeroEffect", zero, 1)) return false;
            var vision = f.Add(20508881, 0, CardLocation.SpellZone, 1);
            if (f.Handler("RadiantTyphoonVisionEffect", vision)) return false;
            f.Chain(vision, 0);
            if (f.Handler("ZeroEffect", zero, 1)) return false;
            f.Duel.CurrentChain.Clear();
            f.Duel.CurrentChainInfo.Clear();
            return f.Handler("ZeroEffect", zero, 1);
        });
        Check("Shared material filter preserves pending access", "quiet field then disabled", "True", () =>
        {
            var f = new Fixture(1, 0);
            var source = f.Add(90673289, 0, CardLocation.MonsterZone, 5);
            f.Duel.Fields[0].SetInitialDeck(new List<NamedCard> { NamedCard.Get(63166095) });
            f.Add(98338153, 0, CardLocation.Grave);
            f.Add(98338153, 0, CardLocation.Hand);
            f.Bot.GetType().GetField("ShizukuSummoned", Flags).SetValue(f.Bot, true);
            if (Call(f.Bot, "MaterialsForAmatsuSummon") != null ||
                Call(f.Bot, "MaterialsForKagariSummon") != null ||
                !(bool)Call(f.Bot, "PreserveEndPhaseAccess", source)) return false;
            Set(source, "Disabled", 1);
            return !(bool)Call(f.Bot, "PreserveEndPhaseAccess", source);
        });
        Check("An offered search can make another draw unnecessary", "no invented offers or LP", "True", () =>
        {
            var f = new Fixture(2, 0);
            f.Duel.MainPhase.CanBattlePhase = true;
            f.Duel.Fields[0].SetInitialDeck(new List<NamedCard> { NamedCard.Get(26077389), NamedCard.Get(9726841) });
            var engage = f.Add(63166095, 0, CardLocation.Hand);
            var draw = f.Add(70368879, 0, CardLocation.Hand);
            foreach (int id in new[] { 76072561, 63288574, 8491309 })
                f.Add(id, 0, CardLocation.Extra);
            if ((bool)Call(f.Bot, "ProjectStarterLethal", false)) return false;
            f.Duel.MainPhase.ActivableCards.Add(engage);
            if (!(bool)Call(f.Bot, "ProjectStarterLethal", false) ||
                f.Handler("UpstartGoblinEffect", draw) || f.Duel.Fields[0].GetMonsterCount() != 0)
                return false;
            f.Duel.Fields[1].LifePoints = 10000;
            return !(bool)Call(f.Bot, "ProjectStarterLethal", false);
        });
        Check("Pending search protects the next action's zone", "opposing response reopens evaluation", "True", () =>
        {
            var f = new Fixture(2, 0);
            f.Duel.Phase = DuelPhase.Battle;
            var source = f.Add(76072561, 0, CardLocation.MonsterZone, 5);
            var body = f.Add(37351134, 0, CardLocation.Hand);
            f.Bot.GetType().GetField("StrategicSearchTargetPending", Flags).SetValue(f.Bot, 9726840);
            f.Chain(source, 0);
            if (!(bool)Call(f.Bot, "AwaitBattleContinuation") || f.Handler("RozeEffect", body)) return false;
            f.Chain(f.Add(10045474, 1, CardLocation.SpellZone), 0, source);
            if ((bool)Call(f.Bot, "AwaitBattleContinuation")) return false;
            f.Bot.OnChainEnd();
            return (int)Read(f.Bot, "StrategicSearchTargetPending") == 0;
        });
        Check("Raye searches the missing Battle Linkage", "Zero search consumes split", "True", () =>
        {
            var f = new Fixture(2, 0);
            f.Duel.Fields[1].LifePoints = 8000;
            var raye = f.Add(26077389, 0, CardLocation.MonsterZone);
            Set(raye, "Attack", 1500);
            foreach (int id in new[] { 76072561, 63288574, 8491309 })
                f.Add(id, 0, CardLocation.Extra);
            f.Duel.Fields[0].SetInitialDeck(new List<NamedCard> { NamedCard.Get(9726841) });
            var route = Call(f.Bot, "GetBattleRoute", false);
            var steps = ((System.Collections.IEnumerable)Read(route, "Steps")).Cast<object>()
                .Select(step => (string)Read(step, "Kind")).ToArray();
            Console.WriteLine("Battle search damage=" + Read(route, "Damage") + " steps=" +
                string.Join(",", steps) + " search=" + Call(f.Bot, "CanSearchBattleLinkage") +
                " Raye=" + raye.GetNonAltartCode() + " reason=" + Read(route, "Reason"));
            return (bool)Read(route, "Lethal") && steps.Contains("zero-search") &&
                !steps.Contains("zero-exit") && steps.Count(step => step == "linkage") == 2;
        });
        Check("Main exit cannot swallow an offered Battle attack", "native exam stale main packet", "Attack", () =>
        {
            var f = new Fixture(3, 0);
            var zero = f.Add(76072561, 0, CardLocation.MonsterZone, 5);
            f.Duel.MainPhase.CanBattlePhase = true;
            f.Duel.MainPhase.CanEndPhase = true;
            f.AI.OnSelectIdleCmd(f.Duel.MainPhase);
            f.Duel.Phase = DuelPhase.BattleStart;
            f.Bot.OnNewPhase();
            var battle = new BattlePhase { CanEndPhase = true, CanMainPhaseTwo = true };
            battle.AttackableCards.Add(zero);
            return f.AI.OnSelectBattleCmd(battle).Action;
        });
        Check("Widow projects a controlled material with Roze", "Tiras to Zeke, then free Engage", "True", () =>
        {
            var f = new Fixture(3, 0);
            var tiras = f.Add(31386180, 1, CardLocation.MonsterZone);
            var roze = f.Add(37351134, 0, CardLocation.Hand);
            f.Add(63166095, 0, CardLocation.Hand);
            for (int i = 0; i < 3; ++i) f.Add(70368879, 0, CardLocation.Grave);
            f.Duel.Phase = DuelPhase.Main2;
            if ((int)Call(f.Bot, "ProjectControlExit", tiras) != 0) return false;
            f.Add(75147529, 0, CardLocation.Extra);
            if ((int)Call(f.Bot, "ProjectControlExit", tiras) != 75147529 ||
                !(bool)Call(f.Bot, "CanImmediatelyUseControlledMonster", tiras, false)) return false;
            if (tiras.Controller != 1 || Project(f).Count != 0) return false;
            f.Duel.Fields[1].MonsterZone[0] = null;
            f.Duel.Fields[0].MonsterZone[0] = tiras;
            tiras.Controller = 0;
            ((List<ClientCard>)Read(f.Bot, "ControlledEnemyCards")).Add(tiras);
            f.Duel.MainPhase.SummonableCards.Add(roze);
            if (f.AI.OnSelectIdleCmd(f.Duel.MainPhase).Action != MainPhaseAction.MainAction.Summon) return false;
            var g = new Fixture(3, 0);
            g.Duel.Phase = DuelPhase.Main2;
            var controlled = g.Add(31386180, 0, CardLocation.MonsterZone);
            ((List<ClientCard>)Read(g.Bot, "ControlledEnemyCards")).Add(controlled);
            g.Add(37351134, 0, CardLocation.MonsterZone, 1);
            g.Add(63166095, 0, CardLocation.Hand);
            var zeke = g.Add(75147529, 0, CardLocation.Extra);
            g.Duel.MainPhase.SpecialSummonableCards.Add(zeke);
            var links = Project(g);
            if (links.Count != 1 || (int)Read(Read(links[0], "After"), "MainOther") != 0) return false;
            g.AI.OnSelectIdleCmd(g.Duel.MainPhase);
            return Read(Read(g.Bot, "committedRoute"), "Offer") == zeke;
        });
        Check("Modern Link pairs use the same candidates without reserving targets", "visible threat and 2 materials", "True", () =>
        {
            foreach (int id in new[] { 75147529, 63013339, 98462037 })
            {
                var f = new Fixture(4, 0);
                f.Duel.Phase = DuelPhase.Main2;
                f.Add(89631139, 1, CardLocation.MonsterZone);
                f.Add(26077389, 0, CardLocation.MonsterZone, 0);
                f.Add(25072579, 0, CardLocation.MonsterZone, 5);
                for (int i = 0; i < (id == 98462037 ? 4 : 1); i++)
                    f.Add(70368879, 0, CardLocation.Grave);
                var link = f.Add(id, 0, CardLocation.Extra);
                f.Duel.MainPhase.SpecialSummonableCards.Add(link);
                var moves = Project(f);
                if (moves.Count != 1 || Read(f.Bot, "AzaleaDestroyTarget") != null ||
                    (int)Read(Read(moves[0], "After"), "MainRaye") != 0) return false;
                f.AI.OnSelectIdleCmd(f.Duel.MainPhase);
                var chosen = Read(f.Bot, "committedRoute");
                if (chosen == null || Read(chosen, "Offer") != link) return false;
            }
            return true;
        });
        Check("Every Alter printing binds its registered actions", "40 main / 15 extra, no side, hypothetical offers", "True", () =>
        {
            var f = new Fixture(3, 0);
            var main = f.Duel.MainPhase;
            var cards = new List<ClientCard>();
            var location = CardLocation.Hand;
            foreach (string line in File.ReadAllLines("Decks/AI_SkyStriker2026.ydk"))
            {
                if (line.Trim() == "!side") break;
                if (line.Trim() == "#extra") location = CardLocation.Extra;
                int id;
                if (!int.TryParse(line, out id)) continue;
                ClientCard card = f.Add(id, 0, location);
                cards.Add(card);
                main.ActivableCards.Add(card);
                main.ActivableDescs.Add(id * 16);
                if (location == CardLocation.Extra) main.SpecialSummonableCards.Add(card);
                else if (card.IsMonster()) main.SummonableCards.Add(card);
                else main.SpellSetableCards.Add(card);
            }
            Type planner = f.Bot.GetType().GetNestedType("SkyStrategicPlanner", Flags);
            var handlers = (List<CardExecutor>)Read(f.Bot, "skyHandlers");
            var branches = ((System.Collections.IEnumerable)planner.GetMethod("BindMain", Flags)
                .Invoke(null, new object[] { handlers, main })).Cast<object>().ToList();
            foreach (var card in cards)
            {
                var matches = branches.Where(b => Read(b, "Offer") == card)
                    .Select(b => (CardExecutor)Read(b, "Handler")).Where(h => h.CardId > 0).ToList();
                if (!matches.Any(h => h.Type == ExecutorType.Activate)) return false;
                if (handlers.Any(h => h.CardId > 0 && card.IsOriginalCode(h.CardId) &&
                    !matches.Contains(h))) return false;
            }
            return cards.Count == 55 && cards.Select(c => c.Id).Distinct().Count() == 30 &&
                Read(f.Bot, "committedRoute") == null && f.Bot.Executors.Count == handlers.Count;
        });
        Check("Closing plan reserves a slot and does not count duplicate Power", "T1 offers", "True", () =>
        {
            var f = new Fixture(1, 0);
            f.Add(98338153, 0, CardLocation.SpellZone, 0);
            f.Add(98338153, 0, CardLocation.SpellZone, 1);
            foreach (int id in new[] { 71599346, 71599346, 10045474 })
                f.Duel.MainPhase.SpellSetableCards.Add(f.Add(id, 0, CardLocation.Hand));
            f.Duel.MainPhase.CanEndPhase = true;
            f.AI.OnSelectIdleCmd(f.Duel.MainPhase);
            object plan = Read(f.Bot, "StrategicPlan");
            var sets = ((System.Collections.IEnumerable)Read(plan, "ClosingSets")).Cast<object>().ToList();
            return sets.Count == 2 && (string)Read(sets[0], "Name") == "CanSetInteraction" &&
                (string)Read(sets[1], "Name") == "SetPower" && Read(plan, "Selected") == sets[0];
        });
        Check("Battle and end are separate guarded exits", "no imaginary attacker on the second prompt", "True", () =>
        {
            foreach (bool attacker in new[] { true, false })
            {
                var f = new Fixture(4, 0);
                if (attacker) f.Add(89631139, 0, CardLocation.MonsterZone);
                f.Duel.MainPhase.CanBattlePhase = true;
                f.Duel.MainPhase.CanEndPhase = true;
                f.AI.OnSelectIdleCmd(f.Duel.MainPhase);
                object selected = Read(Read(f.Bot, "StrategicPlan"), "Selected");
                if (selected == null || (string)Read(selected, "Name") !=
                    (attacker ? "FinishMainForBattle" : "FinishMainForEnd")) return false;
            }
            return true;
        });
        Check("Only an offered backrow Engage can enter the root", "set spell is not in hand", "True", () =>
        {
            var f = new Fixture(2, 0);
            var engage = f.Add(63166095, 0, CardLocation.SpellZone);
            if ((bool)Read(Call(f.Bot, "CaptureSkyStrategicState"), "HandEngage")) return false;
            f.Duel.MainPhase.ActivableCards.Add(engage);
            if (!(bool)Read(Call(f.Bot, "CaptureSkyStrategicState"), "HandEngage")) return false;
            f.Bot.OnSelectChain(new ClientCard[0]);
            return !(bool)Read(Call(f.Bot, "CaptureSkyStrategicState"), "HandEngage");
        });
        Check("TY-PHON is conditional on the visible threat", "alternate extra route in Main 2", "True", () =>
        {
            var f = new Fixture(4, 0);
            f.Duel.Phase = DuelPhase.Main2;
            f.Add(89631139, 1, CardLocation.MonsterZone);
            f.Add(25072579, 0, CardLocation.MonsterZone, 5);
            var typhon = f.Add(93039339, 0, CardLocation.Extra);
            f.Duel.MainPhase.SpecialSummonableCards.Add(typhon);
            f.Duel.MainPhase.CanEndPhase = true;
            f.AI.OnSelectIdleCmd(f.Duel.MainPhase);
            object selected = Read(Read(f.Bot, "StrategicPlan"), "Selected");
            return Read(selected, "Offer") == typhon && (string)Read(selected, "Name") == "SuperStarslayerTyphonSummon";
        });
        Check("Roze plus an existing Link projects Zero and frees the MMZ", "Games 5/16/17/18/20/23/27", "True", () =>
        {
            foreach (int id in new[] { 63288574, 25072579, 90673289, 12421694 })
            {
                var f = new Fixture(4, 0);
                f.Duel.Phase = DuelPhase.Main2;
                var roze = f.Add(37351134, 0, CardLocation.MonsterZone, 0);
                var link = f.Add(id, 0, CardLocation.MonsterZone, 5);
                var zero = f.Add(76072561, 0, CardLocation.Extra);
                f.Duel.MainPhase.SpecialSummonableCards.Add(zero);
                var moves = Project(f);
                if (moves.Count != 1) return false;
                var after = Read(moves[0], "After");
                if (Read(Read(moves[0], "Action"), "Kind").ToString() != "LinkZero" ||
                    (int)Read(after, "MainRoze") != 0 || !(bool)Read(after, "GraveRoze") ||
                    !(bool)Read(after, "PendingZeroSearch") || (int)Read(after, "GraveAceMonsters") != 2 ||
                    f.Duel.Fields[0].MonsterZone[0] != roze || f.Duel.Fields[0].MonsterZone[5] != link ||
                    (bool)Read(f.Bot, "ZeroSummoned")) return false;
                f.AI.OnSelectIdleCmd(f.Duel.MainPhase);
                var chosen = Read(f.Bot, "committedRoute");
                if (chosen == null || Read(chosen, "Offer") != zero) return false;
            }
            return true;
        });
        Check("Offered Link rotations share material checks", "Kagari, Hayate, Amatsu, Kaina, Shizuku", "True", () =>
        {
            foreach (var pair in new[] { new[] {63288574, 25072579}, new[] {25072579, 90673289},
                new[] {12421694, 90673289}, new[] {8491309, 63288574}, new[] {90673289, 63288574},
                new[] {25072579, 12421694}, new[] {63288574, 8491309} })
            {
                var f = new Fixture(4, 0);
                if (pair[1] != 8491309) f.Duel.Phase = DuelPhase.Main2;
                f.Add(pair[0], 0, CardLocation.MonsterZone, 5);
                f.Add(63166095, 0, CardLocation.Grave);
                f.Add(89631139, 1, CardLocation.MonsterZone);
                var link = f.Add(pair[1], 0, CardLocation.Extra);
                if (Project(f).Count != 0) return false;
                f.Duel.MainPhase.SpecialSummonableCards.Add(link);
                var moves = Project(f);
                if (moves.Count != 1 || (bool)Read(f.Bot, "KagariSummoned") ||
                    (bool)Read(f.Bot, "ShizukuSummoned") || (bool)Read(f.Bot, "HayateSummoned") ||
                    (bool)Read(f.Bot, "KainaSummoned")) return false;
                f.AI.OnSelectIdleCmd(f.Duel.MainPhase);
                var chosen = Read(f.Bot, "committedRoute");
                if (chosen == null || Read(chosen, "Offer") != link) return false;
            }
            return true;
        });
        Check("Raye quick window cannot reuse idle normal summon", "Game 8 T1", "True", () =>
        {
            var f = new Fixture(1, 0);
            var raye = f.Add(26077389, 0, CardLocation.MonsterZone);
            f.Add(76072561, 0, CardLocation.Extra);
            f.Duel.MainPhase.SummonableCards.Add(f.Add(37351134, 0, CardLocation.Hand));
            f.Bot.OnSelectChain(new[] { raye });
            var state = Call(f.Bot, "CaptureSkyStrategicState");
            object route = Call(f.Bot, "GetStrategicRecommendation");
            return (int)Read(state, "RootActionMask") == (1 << 7) &&
                route != null && Read(route, "Kind").ToString() == "RayeTagZero" &&
                Project(f).Count == 0;
        });
        Check("Quick Linkage reuses set card, then idle prompt refreshes", "Game 28 T1", "True", () =>
        {
            var f = new Fixture(1, 0);
            var quick = f.Add(9726841, 0, CardLocation.Hand);
            f.Add(98338153, 0, CardLocation.SpellZone);
            f.Add(76072561, 0, CardLocation.Extra);
            f.Bot.OnSelectChain(new[] { quick });
            var route = Call(f.Bot, "GetStrategicRecommendation");
            if (route == null || Read(route, "Kind").ToString() != "ActivateLinkage") return false;
            f.Duel.MainPhase = new MainPhase();
            f.Duel.MainPhase.ActivableCards.Add(f.Add(63166095, 0, CardLocation.Hand));
            return (int)Call(f.Bot, "CurrentRootMask") == (1 << 2);
        });
        Check("Physical copies and effect descriptions remain distinct", "one main command, two descriptions", "True", () =>
        {
            var f = new Fixture(3, 0);
            var power = f.Add(71599346, 0, CardLocation.Hand);
            var second = f.Add(71599346, 0, CardLocation.Hand);
            foreach (var card in new[] { power, power, second })
            {
                f.Duel.MainPhase.ActivableCards.Add(card);
                f.Duel.MainPhase.ActivableDescs.Add(10 + f.Duel.MainPhase.ActivableDescs.Count);
            }
            f.Duel.MainPhase.SpellSetableCards.Add(power);
            f.Duel.MainPhase.CanEndPhase = true;
            f.AI.OnSelectIdleCmd(f.Duel.MainPhase);
            var rows = ((System.Collections.IEnumerable)Read(f.Bot, "promptRoutes")).Cast<object>().ToList();
            var modes = rows.Where(r => (string)Read(r, "Name") == "PowerEffect").ToList();
            return modes.Count == 3 && modes.Select(r => (int)Read(r, "Description")).SequenceEqual(new[] {10,11,12}) &&
                Read(modes[2], "Offer") == second && rows.Any(r => (string)Read(r, "Name") == "SetPower") &&
                rows.Any(r => (string)Read(r, "Name") == "FinishMainForEnd");
        });
    }

    public static int Main(string[] args)
    {
        NamedCardsManager.Init(Path.GetFullPath(args[0]));
        Run();
        RouteChecks();
        if (args.Contains("--live-lua")) LiveChecks();
        File.WriteAllText(args[1], new JavaScriptSerializer().Serialize(new {
            kind = "observed-state-dispatcher; not engine legality", checks = Results,
            passed = Failures == 0, failures = Failures }));
        return Failures == 0 ? 0 : 1;
    }
}
