"""Offline contract tests. Synthetic rows here are never training receipts."""
from copy import deepcopy
from pathlib import Path
from tempfile import TemporaryDirectory
import unittest
import uuid

import sky_lab as lab


def fixture(i):
    start = dict.fromkeys(lab.FIELDS, 0)
    start.update(lp=8000, enemy_lp=8000, hand=6, blockers=1)
    games = []
    for pick, mode in enumerate(("reference", "alternative")):
        choice = dict(a="Activate.123.0", b="Summon.234.-1", ctx="body.bare.raye.low.quiet",
                      start=start.copy(), top=80, alt=64, public=lab.digest(str(i)), pick=pick)
        end = start.copy()
        if pick:
            end.update(enemy_lp=0, blockers=0, hand=3)
        games.append(dict(choice=choice, mode=mode, model=lab.SOURCE, match=str(uuid.uuid4()),
                          end=end, turn=2 if pick else 6, result="win"))
    return dict(index=i, games=games)


class LabTests(unittest.TestCase):
    def test_intervention_requires_equal_public_state_and_offer(self):
        for key, value in (("public", lab.digest("different")), ("top", 81), ("a", "Battle"),
                           ("ctx", "wall.back.link.low.reply"), ("start", {})):
            p = fixture(1)
            self.assertTrue(lab.matched(p))
            p["games"][1]["choice"][key] = value
            self.assertFalse(lab.matched(p))
        p["games"][0]["choice"] = None
        self.assertFalse(lab.matched(p))

    def test_utility_measures_turn_two_even_if_both_win(self):
        a, b = fixture(1)["games"]
        self.assertGreater(lab.utility(b), lab.utility(a))
        b["turn"] = 4
        before = lab.utility(b)
        b["end"]["hand"] += 1
        self.assertGreater(lab.utility(b), before)
        b["result"] = "draw"
        self.assertGreater(lab.utility(b), 0)
        b["result"] = "loss"
        self.assertLess(lab.utility(b), 0)

    def test_training_requires_repeated_matches(self):
        pairs = [fixture(i) for i in range(8)]
        weights, counts = lab.fit(pairs)
        self.assertEqual(lab.fit(pairs)[0], weights)
        self.assertEqual(counts["Summon.234.-1"], 8)
        self.assertGreater(weights["Summon.234.-1"], 0)
        self.assertLess(weights["Activate.123.0"], 0)
        self.assertTrue(all(abs(v) <= 2000 for v in weights.values()))
        pairs[-1]["games"][0]["choice"] = None
        with self.assertRaises(ValueError):
            lab.fit(pairs)

    def test_identity_depends_on_deck_and_weights(self):
        model = dict(deck=lab.digest("hero"), weights={"Battle": 1, "Activate.123.0": -1})
        version = lab.identity(model)
        self.assertEqual(version, lab.identity(deepcopy(model)))
        model["weights"]["Battle"] = 2
        self.assertNotEqual(version, lab.identity(model))
        model["weights"]["Battle"] = 1
        model["deck"] = lab.digest("other")
        self.assertNotEqual(version, lab.identity(model))

    def test_parse_checks_draw_and_stopped_process(self):
        receipt = dict(status="passed", targetSeat=1, forcedCleanup=[], exitCodes=[0, 0],
                       serverExitCode=0, result="draw", matchId=str(uuid.uuid4()))
        log = (f"SKYLAB_BEGIN {lab.FORMAT} {lab.POLICY} {lab.SOURCE} measure\n"
               "SKYLAB_END 2 3 500,500,0,0,0,0,0,0,0\nSKYNET_RESULT 2\nSKYNET_END\n")
        self.assertEqual(lab.parse(log, receipt, "measure", lab.SOURCE)["result"], "draw")
        for bad in (dict(forcedCleanup=["server"]), dict(status="timeout"), dict(result="loss")):
            with self.assertRaises(ValueError):
                lab.parse(log, dict(receipt, **bad), "measure", lab.SOURCE)
        with self.assertRaises(ValueError):
            lab.parse(log.replace("SKYNET_END", ""), receipt, "measure", lab.SOURCE)

    def test_bad_offer_and_score_rejected(self):
        for k, v in (("alt", float("nan")), ("top", 4000), ("a", "unknown"), ("pick", 1)):
            row = fixture(1)["games"][0]
            row["choice"][k] = v
            with self.assertRaises(ValueError):
                lab.validate_game(row, "reference", lab.SOURCE)

    def test_collection_fences_and_unique_publication(self):
        with TemporaryDirectory() as root:
            f = Path(root)
            meta = dict(format=lab.FORMAT, policy=lab.POLICY, source=lab.SOURCE, stage="collection",
                        deck=lab.digest("hero"), run=uuid.uuid4().hex, rounds=1, orderSeed=12,
                        groups={k: lab.digest(k) for k in {**lab.TRAIN, **lab.HOLDOUT}})
            lab.write_new(f / "manifest.json", meta)
            with self.assertRaises(ValueError):
                lab.write_new(f / "manifest.json", {})
            with self.assertRaises(ValueError):
                lab.checked_pairs(f)
            for i, key in enumerate(lab.TRAIN, 1):
                group = meta["groups"][key]
                orders = [lab.digest(str(i)), lab.digest(str(i + 100))]
                name = lab.digest("|".join((meta["run"], group, *orders)))
                p = dict(fixture(i), opponent=key, group=group, orders=orders, id=name, seed=12 + i * 2)
                p.update({k: meta[k] for k in ("run", "source", "stage", "policy", "format", "deck")})
                path = f / "pairs" / (name + ".json")
                lab.write_new(path, p)
            self.assertEqual(len(lab.checked_pairs(f)[1]), len(lab.TRAIN))
            for changes in (dict(stage="evaluation"), dict(opponent="Frog"), dict(index=1),
                            dict(policy="obsolete"), dict(group=meta["groups"]["Frog"])):
                path.unlink()
                lab.write_new(path, dict(p, **changes))
                with self.assertRaises(ValueError):
                    lab.checked_pairs(f)


if __name__ == "__main__":
    unittest.main()
