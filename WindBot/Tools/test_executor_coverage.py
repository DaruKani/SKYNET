"""Fast checks for coverage accounting. The audit itself runs the compiled registrations."""

from pathlib import Path
import tempfile
import unittest

from executor_coverage import summarize, verify_deck


def printing(raw, effective, zone="main", copies=1):
    return {"printedId": raw, "id": effective, "zone": zone, "copies": copies,
            "name": "Example", "types": ["Monster"]}


class ExecutorCoverageTests(unittest.TestCase):
    def test_group_by_runtime_identity_and_keep_printings(self):
        deck = {
            "registrations": [{"scope": "card", "action": "Activate", "id": 100,
                               "order": 1, "predicate": "dedicated"}],
            "printings": [printing(100, 100), printing(101, 100, copies=2),
                          printing(120099999, 120000001, "side"), printing(120000001, 120000001),
                          printing(102, 102)],
        }
        summarize(deck, {"100": 101})
        self.assertEqual(deck["copies"], 6)
        self.assertEqual(deck["counts"], {"dedicated": 1, "none": 2})
        overframe = deck["cards"][0]["printings"][1]
        self.assertTrue(overframe["overframe"])
        self.assertEqual(overframe["copies"], 2)
        self.assertEqual(deck["cards"][1]["printings"][0]["zone"], "side")
        self.assertEqual(deck["cards"][2]["id"], 102)

    def test_priority_and_activation_are_independent_of_wildcards(self):
        rows = [("wildcard", -1, "Activate", "fallback"), ("control", -1, "Surrender", "dedicated"),
                ("card", 1, "Activate", "shared"), ("card", 1, "Summon", "dedicated"),
                ("card", 1, "Activate", "unconditional"), ("card", 2, "SpellSet", "unconditional"),
                ("card", 4, "Activate", "shared"), ("card", 5, "Activate", "shared")]
        deck = {
            "registrations": [dict(scope=s, id=c, action=a, predicate=p, order=n)
                              for n, (s, c, a, p) in enumerate(rows, 1)],
            "printings": [printing(i, i) for i in range(1, 5)],
        }
        summarize(deck, {})
        self.assertEqual([c["coverage"] for c in deck["cards"]],
                         ["dedicated", "unconditional", "none", "shared"])
        self.assertEqual([c["activation"] for c in deck["cards"]], ["shared", "none", "none", "shared"])
        self.assertEqual(deck["cards"][0]["orders"], [3, 4, 5])
        self.assertEqual(deck["unlistedIds"], [5])

    def test_ydk_load_must_preserve_raw_copies_and_side(self):
        with tempfile.TemporaryDirectory() as tmp:
            path = Path(tmp) / "fixture.ydk"
            path.write_text("#main\n101\n101\n#extra\n2\n!side\n3\n", encoding="utf-8-sig")
            rows = [printing(101, 100, copies=2), printing(2, 2, "extra"), printing(3, 3, "side")]
            verify_deck(path, rows)
            for bad in [rows[:-1], [*rows[:2], printing(3, 3)], [printing(100, 100), *rows[1:]]]:
                with self.assertRaisesRegex(ValueError, "missing"):
                    verify_deck(path, bad)


if __name__ == "__main__":
    unittest.main()
