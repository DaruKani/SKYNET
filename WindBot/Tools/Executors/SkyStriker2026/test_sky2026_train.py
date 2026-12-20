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
    def test_board_comparison_separates_replays_and_fresh_orders(self):
        import sky2026_compare_board as board
        from types import SimpleNamespace
        args = SimpleNamespace(per_group=1, fresh=10, seed=1880000011, fresh_level=3, exclude_plan=[])
        for seed, result in enumerate(("loss", "win", "loss")):
            row = dict(game(seed), result=result)
            m.put_game(self.db, seed, 0, row)
            m.update_hand(self.db, seed, "Mikanko", [row], 1)
        jobs = board.panel(self.db, {"jobs": []}, m.deck(m.NAME)[0], args)
        self.assertEqual([j["seed"] for j in jobs[:2]], [0, 1])
        self.assertEqual(len(jobs), 12)
        self.assertTrue(all(j["deck"] in m.TEST and m.LEVEL[j["deck"]] == 3 for j in jobs[2:]))
        played = [dict(game(1), result="loss", board=[]), dict(game(1), board=["2 zero-destroy set"])]
        stats = board.summarize(jobs, [played] * len(jobs))
        self.assertEqual(stats["fresh"]["gained"], 10)
        self.assertEqual(stats["loss"]["pairs"], 1)
        args.per_group = 0
        self.assertEqual(board.panel(self.db, {"jobs": []}, m.deck(m.NAME)[0], args), jobs[2:])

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

    def test_quarantine_only_one_training_branch_after_three_matching_retries(self):
        parent = game(1)
        mode = m.next_mode([parent])
        job = dict(seed=9, deck="Burn", limit=3)
        state = dict(round=1, phase="train", errors=0)
        failures = {}
        for _ in range(3):
            self.assertEqual(m.task(None, state, job, [parent])[0], mode)
            m.record_failure(state, failures, job, mode.replace("wind26", "wind26base"),
                             m.OpponentRetry("Opponent MSG_RETRY SelectUnselect"))
        self.assertFalse(failures)
        m.save(self.db, state)
        other = m.task(None, m.read_state(self.db), job, [parent])
        self.assertIsNotNone(other)
        self.assertNotEqual(other[0], mode)
        self.assertFalse(m.games(self.db, job["seed"]))
        self.assertIsNone(m.next_mode([], {"wind26"}))
        self.assertEqual(m.task(None, state, dict(job, seed=10), [parent])[0], mode)

    def test_sky_failures_and_evaluation_are_not_skipped(self):
        for phase, deck, exc in [("train", "Burn", ValueError("failure")),
                                 ("test", "Frog", m.OpponentRetry("retry"))]:
            state = dict(round=1, phase=phase, errors=0)
            failures = {}
            for _ in range(3):
                m.record_failure(state, failures, dict(seed=9, deck=deck), "wind26", exc)
            self.assertEqual(len(failures[9]), 3)
            self.assertNotIn("rejectedBranches", state)

    def test_retry_requires_clean_target_and_opponent_log(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            log = root / "duel-02/client-0.log"
            log.parent.mkdir()
            receipt = dict(status="failed", error="Client did not complete exactly one real duel: client-0.log")
            m.verify_clients(root, receipt, "ready")
            log.write_text("Got MSG_RETRY. Last message is SelectUnselect")
            m.verify_clients(root, receipt, "Tick Error")
            with self.assertRaises(m.OpponentRetry):
                m.verify_clients(root, receipt, "ready")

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

    def test_cross_turn_markers_keep_later_win_out_of_otk(self):
        receipt = dict(status="passed", exitCodes=[0, 0], serverExitCode=0, forcedCleanup=False,
                       result="win", matchId="fixture")
        snap = "8000,6100,3,1,2,2,1,3,1"
        ctx = "widow100.foeMain1Control.body.back.none.other.low.reply.1"
        log = (f"SKY26_BEGIN {m.EMPTY} wind26\nSKY26_TURN 1 1 {snap}\n(Go to Draw)\n"
               f"SKY26_TURN 2 0 {snap}\n(Go to Draw)\n(0 draw 1 card)\n"
               f"SKY26_END {snap}\nSKY26_TURN 3 1 {snap}\n(Go to Standby)\n"
               f"SKY26_STEP {m.sha('chain')} {ctx} 2 1,2 {snap}\n"
               f"SKY26_TURN 4 0 {snap}\n(Go to Draw)\n(1 got damage , LifePoint left = 0)")
        result = m.parse(log, receipt, "wind26", m.EMPTY)
        self.assertFalse(result["otk"])
        self.assertEqual(result["turn"], 4)
        self.assertEqual((result["steps"][0]["turn"], result["steps"][0]["player"]), (3, 1))
        for wrong in [log.replace("TURN 4", "TURN 5"), log.replace("TURN 3 1", "TURN 3 0"),
                      log.replace("SKY26_END", "missing"), log.replace(" 2 1,2 ", " 3 1,2 ")]:
            with self.assertRaises(ValueError):
                m.parse(wrong, receipt, "wind26", m.EMPTY)

    def test_search_budget_visits_reaction_and_followup(self):
        a = game(10)
        a["steps"].extend([dict(step("react"), turn=3, player=1), dict(step("next"), turn=4, player=0)])
        rows = [a]
        for i in range(3):
            mode = m.next_mode(rows)
            self.assertIn(a["steps"][i]["node"][:24], mode)
            child = deepcopy(a)
            child["mode"] = mode
            choices = dict(v.split(".") for v in mode.split("-")[1:])
            for choice in child["steps"]:
                choice["pick"] = int(choices.get(choice["node"][:24], choice["offers"][0]))
            rows.append(child)
        self.assertEqual(len(m.forks(rows)), 4)

    def test_survival_credit_is_bounded_and_loses_to_wins(self):
        a = game(3)
        b = deepcopy(a)
        b["checkpoints"] = [dict(turn=4, player=0, state=[7200, 4000, 4, 1, 2, 0, 0, 4, 0])]
        self.assertGreater(m.score(b), m.score(a))
        b["result"] = "loss"
        self.assertLess(m.score(b), m.score(a))
        self.assertLess(m.score(a), m.score(game(3, True)))

    def test_followup_is_not_starved_when_no_response_is_offered(self):
        a = game(10)
        b = fork(a, False)
        a["steps"].append(dict(step("later"), turn=4, player=0))
        self.assertIn(a["steps"][1]["node"][:24], m.next_mode([a, b]))

    def test_inherited_choices_are_baseline_and_exploration_can_reverse_them(self):
        rule = "x" + m.sha("legacy") + ":2"
        digest = m.sha(rule)
        self.db.execute("INSERT INTO baseline VALUES(1,?,?)", (digest, rule))
        self.assertEqual(m.fit_with_transfer(self.db)[0], [rule])
        parent = game("legacy")
        parent.update(version=digest, result="loss")
        parent["steps"][0].update(offers=[2, 1], pick=2)
        child = deepcopy(parent)
        child["steps"][0]["pick"] = 1
        child.update(mode=m.command(child["steps"]), result="win", match="new")
        for i, row in enumerate((parent, child)):
            m.put_game(self.db, 30, i, row)
        m.update_hand(self.db, 30, "Burn", [parent, child], 1)
        self.assertEqual(m.fit_with_transfer(self.db)[0], [rule[:-1] + "1"])
        with self.assertRaises(ValueError):
            m.update_hand(self.db, 30, "Burn", [game(1)], 2)

    def test_archived_orders_are_replayed_only_against_training_decks(self):
        self.db.executemany("INSERT INTO revisit VALUES(?,?)", [(22, "Rank V"), (25, "Frog")])
        state = dict(round=1, level=2, hands=8, tests=20, seed=50000)
        jobs = m.plan(self.db, state)
        self.assertEqual([j["seed"] for j in jobs if j.get("inherited")], [22])
        self.assertFalse(any(j.get("inherited") for j in m.plan(self.db, state, True)))
        m.update_hand(self.db, 22, "Rank V", [game(22, True)], 1)
        self.assertFalse(any(j.get("inherited") for j in m.plan(self.db, state)))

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

    def test_replay_targets_only_half_the_slots_and_keeps_holdout_frozen(self):
        for seed in range(4):
            a = game(seed)
            if seed >= 2:
                a["steps"][0]["ctx"] = "zero.ownMain1Control.wall.back.none.other.low.quiet.1"
            m.put_game(self.db, seed, 0, a)
            m.update_hand(self.db, seed, "Burn", [a], 1)
        state = dict(round=1, hands=8, tests=20, level=1, seed=1200)
        original = m.plan(self.db, state, True)
        state["probes"] = {a["steps"][0]["ctx"]: 3}
        self.assertEqual([j["seed"] for j in m.plan(self.db, state) if j["replay"]], [2, 0])
        self.assertEqual(m.plan(self.db, state, True), original)

    def test_quarantined_opener_has_no_training_vote(self):
        state = dict(round=1, hands=8, tests=20, level=1, seed=1200,
                     jobs=[dict(seed=1, deck="Burn", replay=False), dict(seed=2, deck="Burn", replay=False)],
                     rejectedBranches={"1": {"wind26": {}}})
        m.put_game(self.db, 2, 0, game(2))
        with tempfile.TemporaryDirectory() as temp:
            m.fit_round(Path(temp), self.db, state)
        self.assertEqual(self.db.execute("SELECT seed FROM hands").fetchall(), [(2,)])
        self.assertFalse(m.games(self.db, 1))
        self.assertEqual(state["phase"], "test")

    def paired_hands(self, n=6):
        for seed in range(n):
            a = game(seed)
            a["steps"][0]["ctx"] = "engage.main.wall.bare.none.other.low.quiet.1"
            b = fork(a)
            for i, row in enumerate((a, b)):
                m.put_game(self.db, seed, i, row)
            m.update_hand(self.db, seed, ["Burn", "Rank V"][seed % 2], [a, b], 1)

    def test_shared_choice_reaches_unseen_context_and_respects_hand(self):
        self.paired_hands()
        rules, report = m.fit_with_transfer(self.db)
        self.assertEqual((report["orders"], report["expanded"]), (6, 4))
        self.assertEqual(len(report["groups"]), 1)
        ctx = "engage.main.body.bare.none.other.low.quiet.1"
        self.assertIn("g" + m.sha(ctx) + ":2", rules)
        for wrong in [ctx.replace("other", "raye"), ctx.replace("none", "link"),
                      ctx.replace("body", "clear"), ctx.replace("main", "battle"),
                      ctx.replace("bare", "back"),
                      ctx.replace("engage", "zero"), ctx[:-1] + "3"]:
            self.assertNotIn("g" + m.sha(wrong) + ":2", rules)

    def test_training_only_and_no_partial_replays(self):
        self.paired_hands(5)
        cache = {}
        expected = m.fit_with_transfer(self.db, cache)
        self.assertEqual(expected[1]["expanded"], 0)
        m.put_game(self.db, 1, 2, game(111))
        m.put_game(self.db, 900, 0, game(900))
        self.assertEqual(m.fit_with_transfer(self.db), expected)
        self.db.execute("UPDATE hands SET deck='Frog' WHERE seed=1")
        with self.assertRaises(ValueError):
            m.fit_with_transfer(self.db, cache)

    def test_generalization_vetoes_and_support(self):
        key = "engage.main.body.back.none.other.low.quiet.1"
        positive = (key, 2, 1, 0, 2)
        votes = [(i, "Burn", (set(), [positive])) for i in range(6)]
        self.assertFalse(m.transfer.learn(votes)[0])
        votes[-1] = (5, "Rank V", ({key}, [positive]))
        adverse = key.replace("low", "three")
        votes.append((6, "Burn", (set(), [(adverse, 2, -1, 0, -2)])))
        picks, report = m.transfer.learn(votes)
        self.assertNotIn(key, picks)
        self.assertNotIn(adverse, picks)
        self.assertEqual(report[0]["orders"], 7)
        repeated = [(i, str(i), (set(), [positive] * 20)) for i in range(2)]
        self.assertFalse(m.transfer.learn(repeated)[0])

    def test_gains_cannot_depend_on_one_opponent(self):
        hands = {i: ("Burn", 1, 0, 2.0) for i in range(5)}
        hands[5] = ("Rank V", 0, 0, 0.0)
        self.assertFalse(m.transfer.stable_across_decks(hands))
        hands[5] = ("Rank V", 0, 1, 3.0)
        self.assertTrue(m.transfer.stable_across_decks(hands))

    def test_local_search_requires_support_without_crossing_protected_contexts(self):
        ctx = "zero.ownMain1Control.body.bare.none.other.low.quiet.63166095"
        a = ctx.replace("body", "wall")
        b = ctx.replace("bare", "back")
        samples = [(i, ["Burn", "Rank V"][i % 2], (set(), [(source, 9726840, 1, 0, 2)]))
                   for i, source in enumerate([a, b, b, a])]
        hints = {}
        picks, report = m.transfer.learn(samples, hints)
        self.assertNotIn(ctx, picks)
        self.assertEqual(hints[ctx], 9726840)
        direct = [(4, "Burn", (set(), [(ctx, 9726840, 1, 0, 2)])),
                  (5, "Rank V", (set(), [(ctx, 9726840, 1, 0, 2)]))]
        self.assertNotIn(ctx, m.transfer.learn(samples + direct[:1])[0])
        picks, report = m.transfer.learn(samples[:2] + direct)
        self.assertEqual(picks[ctx], 9726840)
        self.assertEqual(report[0]["method"], "neighbor")
        for variant in ("body clear", "none link", "Control BreakBoard", "ownMain1 foeMain1"):
            self.assertNotIn(ctx.replace(*variant.split()), picks)
        self.assertFalse(m.transfer.learn(samples[:3])[0])
        self.assertNotIn(ctx, m.transfer.learn(samples + [(5, "Burn", ({ctx}, []))])[0])
        bad = (5, "Burn", (set(), [(ctx, 9726840, -1, 0, -2)]))
        self.assertNotIn(ctx, m.transfer.learn(samples + [bad])[0])

    def test_probe_only_prioritizes_untried_training_options(self):
        a = game(6)
        ctx = a["steps"][0]["ctx"]
        default = m.next_mode([a])
        self.assertNotEqual(m.next_mode([a], probes={ctx: 3}), default)
        self.assertEqual(m.next_mode([a], probes={ctx: 777}), default)
        tried = m.next_mode([a], probes={ctx: 3})
        self.assertEqual(m.next_mode([a], {tried}, {ctx: 3}), default)

    def test_automatic_round_refit_and_frozen_comparison(self):
        self.paired_hands()
        with tempfile.TemporaryDirectory() as temp:
            state = dict(round=1, seed=1000, hands=6, tests=20, level=1,
                         jobs=[dict(seed=i, deck=["Burn", "Rank V"][i % 2], replay=False)
                               for i in range(6)])
            m.fit_round(Path(temp), self.db, state)
            p = m.folder(Path(temp), 1)
            self.assertEqual(state["phase"], "test")
            self.assertEqual(state["training"]["patterns"], 1)
            self.assertEqual(state["candidate"], m.host.digest(p / "rules.txt"))
            self.assertTrue((p / "transfer.json").exists())
            self.assertEqual({j["deck"] for j in state["jobs"]}, set(m.TEST))

    def test_transfer_refresh_after_resume(self):
        self.paired_hands()
        cache = {}
        m.fit_with_transfer(self.db, cache)
        a = m.games(self.db, 0)[0]
        c = fork(a)
        c["steps"][0]["pick"] = 3
        c["mode"] = m.command(c["steps"])
        m.put_game(self.db, 0, 2, c)
        m.update_hand(self.db, 0, "Burn", m.games(self.db, 0), 2)
        self.assertEqual(m.fit_with_transfer(self.db, cache), m.fit_with_transfer(self.db))
        self.assertEqual(cache[0][0], 3)

    def test_offline_freeze_preserves_history_and_uses_only_committed_hands(self):
        import sky2026_offline as offline
        self.paired_hands()
        with tempfile.TemporaryDirectory() as temp:
            session = Path(temp) / "session"
            out = Path(temp) / "review"
            m.export(session, 0, [])
            m.save(self.db, dict(manifest={}, leader=0, leaderHash=m.EMPTY, jobs=[], round=2,
                                 total=12, status="paused"))
            self.db.commit()
            path = session / "history.db"
            saved = sqlite3.connect(path)
            self.db.backup(saved)
            saved.close()
            digest = m.host.digest(path)
            main = m.deck(m.NAME)[0]
            with self.assertRaises(ValueError):
                offline.freeze(session, out, {"other": 1}, main, 10, 700, [])
            plan = offline.freeze(session, out, {}, main, 10, 700, [])
            self.assertEqual(plan["training"]["orders"], 6)
            self.assertEqual(m.host.digest(path), digest)
            self.assertEqual(plan["candidate"], m.host.digest(m.folder(out, 1) / "rules.txt"))
            self.assertFalse((out / "history.db").exists())

    def test_offline_split_is_fresh_balanced_and_reserved(self):
        import sky2026_offline as offline
        main = m.deck(m.NAME)[0]
        jobs = offline.fresh_orders(main, [100, 102], 20, 100)
        self.assertEqual({j["deck"] for j in jobs}, set(m.TEST))
        self.assertEqual([sum(m.LEVEL[j["deck"]] == level for j in jobs) for level in m.LEVELS], [4] * 5)
        seen = {h for n in (100, 102) for h in offline.opening(main, n)}
        for job in jobs:
            hand = offline.opening(main, job["seed"])
            self.assertTrue(seen.isdisjoint(hand))
            seen.update(hand)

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
        self.assertEqual(summary["windows"][0], dict(offered=1, used=1, changed=1, winDelta=0, otkDelta=1))
        self.assertEqual(summary["windows"][2]["offered"], 0)


if __name__ == "__main__":
    unittest.main()
