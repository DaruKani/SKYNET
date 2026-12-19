"""Synthetic search trees for route learning. No fixture writes training receipts."""
from copy import deepcopy
import unittest
import uuid

import sky_routes as routes
from sky_routes import lab


def step(label, kind="Deploy", phase="Main"):
    start = dict.fromkeys(lab.FIELDS, 0)
    start.update(lp=8000, enemy_lp=8000, hand=5, blockers=1)
    return dict(node=lab.digest(label), ctx=phase + ".Both.Linkage.wall.bare.link.low.quiet.press..Start",
                start=start, offers=[kind + ".26077387.76072561", kind + ".26077387.8491308"], pick=0)


def line(seed="a"):
    first = step(seed)
    return dict(steps=[first], mode="route", choice=None, model=lab.SOURCE, match=str(uuid.uuid4()),
                events=[], end=first["start"].copy(), result="win", turn=6)


def branch(rows, kill=False):
    mode = routes.next_trial(rows)
    parent = next(r for r in rows if r["mode"] == mode.rsplit("-", 1)[0])
    g = deepcopy(parent)
    node, pick = mode.rsplit("-", 1)[1].split(".")
    fork = next(s for s in g["steps"] if s["node"].startswith(node))
    fork["pick"] = int(pick)
    g.update(mode=mode, match=str(uuid.uuid4()))
    if kill:
        g.update(turn=2)
        g["end"]["enemy_lp"] = 0
    rows.append(g)
    return g


class RouteTests(unittest.TestCase):
    def test_two_step_backup_and_early_stop(self):
        rows = [line()]
        middle = branch(rows)
        middle["steps"].append(step("follow", "Find", "Battle"))
        middle["end"]["enemy_lp"] = 7900
        middle["steps"][1]["start"]["responses"] = 1
        middle["events"] = [[1, "Response"]]
        final = branch(rows, True)
        self.assertEqual(len(routes.overrides(final)), 2)
        self.assertIsNone(routes.next_trial(rows))
        routes.validate_trials(rows, 4)
        weights = routes.fit([dict(games=rows)])
        self.assertEqual(sum(v > 0 for v in weights.values()), 2)

    def test_changed_prefix_excluded(self):
        rows = [line()]
        child = branch(rows, True)
        child["steps"][0]["start"]["hand"] = 4
        self.assertEqual(routes.usable(rows), rows[:1])
        self.assertEqual(list(routes.evidence(rows)), [])

    def test_unmatched_event_disallows_credit(self):
        rows = [line()]
        branch(rows, True)["events"].append([0, "Response"])
        self.assertEqual(routes.usable(rows), rows[:1])

    def test_deduplicate_siblings(self):
        rows = [line()]
        rows[0]["steps"][0]["offers"].append("Deploy.26077387.63288573")
        first = branch(rows)
        second = branch(rows)
        self.assertNotEqual(first["mode"], second["mode"])
        self.assertIsNone(routes.next_trial(rows))

    def test_no_credit_for_incomplete_or_bad_game(self):
        rows = [line()]
        with self.assertRaises(ValueError):
            routes.validate_trials(rows, 2)
        child = branch(rows)
        child["result"] = "disconnected"
        with self.assertRaises(ValueError):
            routes.validate_trials(rows, 1)
        child["result"] = "loss"
        child["steps"][0]["pick"] = -1
        with self.assertRaises(ValueError):
            routes.validate_trials(rows, 1)

    def test_no_switch_when_already_lethal(self):
        g = line()
        g["turn"] = 2
        g["end"]["enemy_lp"] = 0
        self.assertIsNone(routes.next_trial([g]))

    def test_transfer_needs_two_hands_and_protects_known_kill(self):
        pairs = []
        for seed in ("a", "b"):
            rows = [line(seed)]
            branch(rows, True)
            pairs.append(dict(games=rows))
        state = pairs[0]["games"][0]["steps"][0]
        key = routes.key_for(state, 1, False)
        self.assertNotIn(key, routes.fit(pairs[:1]))
        self.assertGreater(routes.fit(pairs)[key], 0)
        original = line("protected")
        original["turn"] = 2
        original["end"]["enemy_lp"] = 0
        self.assertNotIn(key, routes.fit(pairs + [dict(games=[original])]))

    def test_teaching_line_blocks_alias_without_erasing_exact_evidence(self):
        pairs = []
        for seed in ("a", "b"):
            rows = [line(seed)]
            branch(rows, True)
            pairs.append(dict(games=rows))
        demo = line("demo")
        demo["steps"][0]["ctx"] = demo["steps"][0]["ctx"].replace(".Both.", ".Rota.")
        weights = routes.fit(pairs, examples=[demo])
        self.assertFalse(any(k.startswith("g") for k in weights))
        self.assertEqual(sum(v > 0 for v in weights.values()), 2)

    def test_bad_response_context_does_not_reuse_shared_key(self):
        s = step("node")
        other = dict(s, ctx=s["ctx"].replace(".quiet.", ".reply."))
        self.assertNotEqual(routes.key_for(s, 1, False), routes.key_for(other, 1, False))

    def test_legacy_model_identity_is_distinct(self):
        model = dict(deck=lab.digest("main"), weights={"x" + lab.digest("test"): 1})
        self.assertNotEqual(routes.identity(model), lab.identity(model))


if __name__ == "__main__":
    unittest.main()
