"""Contract checks for the SkyStriker2026 offline tool. No real receipts."""
from copy import deepcopy
from pathlib import Path
import sqlite3
import tempfile
import unittest
import uuid

import sky2026_train as m


def step(key):
    return dict(node=m.sha(key), ctx="link.battle.body.bare.none.other.low.quiet.1",
                state=[8000, 8000, 6, 0, 0, 1, 0, 0, 0], offers=[1, 2, 3], pick=1)


def game(seed, otk=False):
    s = step(str(seed))
    return dict(mode="wind26", match=str(uuid.uuid4()), version=m.EMPTY, steps=[s], result="win",
                end=s["state"].copy(), turn=2 if otk else 6, otk=otk)


def fork(parent, kill=True):
    g = deepcopy(parent)
    g["steps"][-1]["pick"] = 2
    g.update(match=str(uuid.uuid4()), otk=kill, mode=m.command(g["steps"]))
    return g


class TrainingTests(unittest.TestCase):
    def setUp(self):
        self.db = sqlite3.connect(":memory:")
        m.database(self.db)
        self.addCleanup(self.db.close)

    def test_credit_across_two_changes(self):
        a = game(1)
        b = fork(a, False)
        b["steps"].append(step("later"))
        c = fork(b)
        m.update_hand(self.db, 10, "Burn", [a, b, c], 1)
        self.assertEqual(len(m.fit(self.db)), 2)
        self.assertIsNone(m.next_mode([a, b, c]))

    def test_stops_repeated_branches(self):
        a = game(1)
        b = fork(a, False)
        self.assertNotEqual(m.next_mode([a, b]), b["mode"])
        self.assertIsNone(m.next_mode([game(2, True)]))

    def test_wrong_prefix_excluded(self):
        a = game(1)
        b = fork(a)
        b["steps"][0]["state"][1] = 9999
        self.assertEqual(list(m.forks([a, b])), ["wind26"])
        m.update_hand(self.db, 10, "Burn", [a, b], 1)
        self.assertEqual(m.fit(self.db), [])

    def test_replay_not_double_counted(self):
        a = game(1)
        for i in range(4):
            m.update_hand(self.db, 10, "Burn", [a, fork(a)], i)
        self.assertEqual(len(m.fit(self.db)), 1)
        self.assertEqual(self.db.execute("SELECT count(*) FROM hands").fetchone()[0], 1)

    def test_gains_need_distinct_hands(self):
        for i in range(3):
            a = game(i)
            m.update_hand(self.db, i, "Burn", [a, fork(a)], 1)
        self.assertEqual(len(m.fit(self.db)), 4)
        m.update_hand(self.db, 42, "Burn", [game(42, True)], 2)
        self.assertFalse(any(s.startswith("g") for s in m.fit(self.db)))

    def test_holdout_and_bad_receipts(self):
        with self.assertRaises(ValueError):
            m.update_hand(self.db, 3, "Frog", [game(2)], 1)
        with self.assertRaises(ValueError):
            m.parse("", dict(status="failed"), "wind26", m.EMPTY)
        self.assertFalse(set(m.TEST) & set(m.TRAIN))

    def test_turn_one_ftk_loss_is_counted_once_without_search(self):
        receipt = dict(status="passed", exitCodes=[0, 0], serverExitCode=0, forcedCleanup=False,
                       result="loss", matchId="fixture")
        log = (f"SKY26_BEGIN {m.EMPTY} wind26\n(1 draw 5 card)\n(0 draw 5 card)\n"
               "(Go to Draw)\n(0 got damage , LifePoint left = 0)")
        row = m.parse(log, receipt, "wind26", m.EMPTY)
        self.assertEqual((row["result"], row["turn"], row["otk"]), ("loss", 1, False))
        self.assertIsNone(m.next_mode([row]))
        with self.assertRaises(ValueError):
            m.parse(log.replace("1 draw", "0 draw"), receipt, "wind26", m.EMPTY)
        with self.assertRaises(ValueError):
            m.parse(log.replace("left = 0", "left = 1"), receipt, "wind26", m.EMPTY)

    def parse_duel(self, tail, result="win"):
        receipt = dict(status="passed", exitCodes=[0, 0], serverExitCode=0, forcedCleanup=False,
                       result=result, matchId="fixture")
        log = (f"SKY26_BEGIN {m.EMPTY} wind26\n(Go to Draw)\n(Go to Draw)\n(0 draw 1 card)\n" + tail)
        return m.parse(log, receipt, "wind26", m.EMPTY)

    def test_ryzeal_turn_three_skips_draw(self):
        tail = ("(Go to End)\nSKY26_END 8000,5700,2,1,0,1,1,5,1\r\n(Go to Standby)\n"
                "[SkyStriker2026:offers] turn=3 phase=Standby chain=0\n(0 got damage , LifePoint left = 0)")
        row = self.parse_duel(tail, "loss")
        self.assertEqual((row["turn"], row["result"], row["otk"]), (3, "loss", False))
        self.assertEqual(row["end"], [8000, 5700, 2, 1, 0, 1, 1, 5, 1])

    def test_turn_three_win_is_never_turn_two_otk(self):
        lethal = "(1 got damage , LifePoint left = 0)"
        self.assertTrue(self.parse_duel(lethal)["otk"])
        for phases, turn in [("", 3), ("(Go to Draw)", 3), ("(Go to Standby)", 3),
                             ("(Go to Standby)\n(Go to Draw)", 4), ("(Go to Draw)\n(Go to Draw)", 4),
                             ("[SkyStriker2026:offers] turn=4 phase=Main1", 4)]:
            row = self.parse_duel(f"SKY26_END 8000,5700,2,1,0,1,1,5,1\n{phases}\n{lethal}")
            self.assertEqual((row["turn"], row["otk"]), (turn, False))

    def test_invalid_turn_boundaries_rejected(self):
        marker = "SKY26_END 8000,5700,2,1,0,1,1,5,1\n"
        for tail in ["(Go to Draw)", "[SkyStriker2026:offers] turn=3 phase=Standby",
                     marker * 2, "SKY26_END 0,1\n", "(Go to Draw)\n" + marker]:
            with self.assertRaises(ValueError):
                self.parse_duel(tail)

    def test_two_hour_pause_respects_existing_history_and_total(self):
        budget = 7 * 86400
        self.assertEqual(m.session_limit("run-2h", 0, budget), 7200)
        self.assertEqual(m.session_limit("run-2h", 8200.5, budget), 15400.5)
        self.assertEqual(m.session_limit("run-2h", budget - 60, budget), budget)
        self.assertEqual(m.session_limit("run", 1234, budget), budget)

    def test_persistent_resume(self):
        row = game(1)
        with tempfile.TemporaryDirectory() as temp:
            path = Path(temp) / "history.db"
            db = sqlite3.connect(path)
            m.database(db)
            with db:
                m.put_game(db, 10, 0, row)
                m.save(db, dict(jobs=[10]))
            db.close()
            db = sqlite3.connect(path)
            try:
                self.assertEqual(m.read_state(db)["jobs"], [10])
                self.assertEqual(m.games(db, 10), [row])
                with self.assertRaises(sqlite3.IntegrityError):
                    m.put_game(db, 10, 0, row)
            finally:
                db.close()

    def test_csharp_export_is_reproducible_and_bounded(self):
        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp)
            sample = ["x" + m.sha("test") + ":2"]
            self.assertEqual(m.export(root, 1, sample), m.export(root, 1, sample))
            text = (m.folder(root, 1) / m.SOURCE.name).read_text(encoding="utf8")
            self.assertIn(sample[0], text)
            self.assertIn('[Deck("SkyStriker2026", "AI_SkyStriker2026")]', text)
            with self.assertRaises(ValueError):
                m.export(root, 2, ['"bad source'])
            with self.assertRaises(ValueError):
                m.export(root, 1, [])

    def test_level_and_disjoint_orders(self):
        state = dict(level=1, tests=20, hands=24, seed=1200, round=1)
        train = m.plan(self.db, state)
        test = m.plan(self.db, state, True)
        self.assertFalse({j["seed"] for j in train} & {j["seed"] for j in test})
        self.assertEqual({m.LEVEL[j["deck"]] for j in train}, {1})
        self.assertEqual({j["deck"] for j in test}, set(m.TEST))

    def test_solo_levels_and_schedule_coverage(self):
        self.assertEqual([sum(v == level for v in m.LEVEL.values()) for level in m.LEVELS], [7, 12, 14, 31, 4])
        self.assertNotIn(m.NAME, m.LEVEL)
        self.assertNotIn("RushDragonDragears", m.LEVEL)
        self.assertEqual(m.TRAIN["Level VIII"], "Level8")
        self.assertEqual(m.LEVEL["TheCrimsonKing"], 5)
        state = dict(tests=20, hands=24, seed=1200)
        seen = set()
        for n in range(1, 11):
            level = (n - 1) % 5 + 1
            state.update(round=n, level=level)
            jobs = m.plan(self.db, state)
            self.assertEqual(len(jobs), 24)
            self.assertEqual(jobs, m.plan(self.db, state))
            self.assertEqual({m.LEVEL[j["deck"]] for j in jobs}, {level})
            self.assertLessEqual(max(j["limit"] for j in jobs), 5)
            seen.update(j["deck"] for j in jobs)
            self.assertEqual({j["deck"] for j in m.plan(self.db, state, True)}, set(m.TEST))
        self.assertEqual(seen, set(m.TRAIN))

    def test_replay_obeys_level(self):
        for seed, name in enumerate(["Burn", "Rank V", "TheCrimsonKing"]):
            m.update_hand(self.db, seed, name, [game(seed)], 1)
        for level, name in [(1, "Burn"), (2, "Rank V"), (5, "TheCrimsonKing")]:
            state = dict(level=level, hands=24, seed=1200, round=level)
            self.assertEqual([j["deck"] for j in m.plan(self.db, state) if j["replay"]], [name])

    def test_targets_are_per_level_and_round_up(self):
        for level, required in enumerate((4, 4, 3, 2, 2), 1):
            self.assertTrue(m.grade(level, required, 4)["passed"])
            self.assertFalse(m.grade(level, required - 1, 4)["passed"])
            self.assertEqual(m.grade(level, required - 1, 4)["short"], 1)
            self.assertFalse(m.grade(level, 0, 0)["passed"])
        self.assertEqual(m.grade(3, 10, 14)["required"], 11)

    def test_alternate_prints_preserved_and_side_excluded(self):
        main, extra = m.deck(m.NAME)
        self.assertEqual((len(main), len(extra)), (40, 15))
        self.assertEqual(main.count("26077389"), 3)
        self.assertEqual(main.count("71599346"), 2)
        self.assertNotIn("98829635", main)
        self.assertEqual(extra.count("63288574"), 2)
        self.assertNotIn("63288573", extra)

    def test_random_win_without_changed_decision_never_leads(self):
        a, b = game(1), game(1, True)
        b["version"] = m.sha("random")
        m.put_game(self.db, 1, 0, a)
        m.put_game(self.db, 1, 1, b)
        state = dict(jobs=[dict(seed=1, deck="Frog")], leader=0, leaderHash=m.EMPTY,
                     candidate=b["version"], round=1, tests=1, training={})
        self.assertFalse(m.summarize(self.db, state)["ahead"])
        b["steps"][0].update(pick=2, node=m.sha("different"))
        self.assertFalse(m.matched_change([a, b]))

    def test_rank_only_on_wins_or_kills_without_regression(self):
        seed = 41
        a, b = game(seed), game(seed, True)
        b["steps"][0]["pick"] = 2
        b["version"] = m.sha("new")
        m.put_game(self.db, seed, 0, a)
        m.put_game(self.db, seed, 1, b)
        state = dict(jobs=[dict(seed=seed, deck="Frog")], leader=0, leaderHash=m.EMPTY,
                     candidate=b["version"], round=1, tests=1, training={})
        summary = m.summarize(self.db, state)
        self.assertEqual(summary["byLevel"]["1"], dict(hands=1, prior=1, trial=1, otk=1, target=100, required=1, short=0, passed=True))
        self.assertTrue(summary["ahead"])
        self.assertFalse(summary["promoted"])


if __name__ == "__main__":
    unittest.main()
