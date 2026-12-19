"""Offline regressions for the fixed-opening comparison."""
from pathlib import Path
import tempfile
import unittest

from check_combo_line import compare, read_events


class ComboLineTests(unittest.TestCase):
    def difference(self, events):
        expected = ["activate", "select Squamata", "set El Fusion", "set Schism"]
        return next((s for s in compare(expected, list(enumerate(events, 20))) if not s["passed"]), None)

    def test_same_board_wrong_order(self):
        result = self.difference(["activate", "select Squamata", "set Schism", "set El Fusion"])
        self.assertEqual((result["step"], result["line"]), (3, 22))

    def test_wrong_target(self):
        result = self.difference(["activate", "select Grysta", "set El Fusion", "set Schism"])
        self.assertEqual(result["expected"], "select Squamata")
        self.assertEqual(result["actual"], "select Grysta")

    def test_missing_or_extra_event(self):
        events = ["activate", "select Squamata", "set El Fusion", "set Schism"]
        self.assertIsNone(self.difference(events))
        self.assertIsNone(self.difference(events[:-1])["actual"])
        self.assertIsNone(self.difference(events + ["extra"])["expected"])

    def test_log_boundary(self):
        lines = ["(0 draw 5 card)", "(1 draw 5 card)", "(Go to Draw)",
                 "*********Bot Hand*********", "A", "*********Bot Spell*********",
                 "Plan: B", "(0 's A from Hand move to Grave)", "(Go to End)",
                 "(Go to Draw)", "(0 's B from Hand move to Grave)"]
        with tempfile.TemporaryDirectory() as temp:
            path = Path(temp) / "client-0.log"
            path.write_text("\n".join("[time] " + s for s in lines), encoding="utf-8")
            self.assertEqual(read_events(path), (["A"], [(8, "A from Hand move to Grave"), (9, "Go to End")]))
            lines[0], lines[1] = lines[1], lines[0]
            path.write_text("\n".join(lines), encoding="utf-8")
            with self.assertRaises(ValueError):
                read_events(path)


if __name__ == "__main__":
    unittest.main()
