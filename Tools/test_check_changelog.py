"""Exercise the release-note policy against temporary Git history."""

from contextlib import redirect_stdout
from io import StringIO
import os
from pathlib import Path
import tempfile
import unittest

from check_changelog import deck_only, git, main, recorded


class ChangelogTests(unittest.TestCase):
    def setUp(self):
        repo = tempfile.TemporaryDirectory()
        self.addCleanup(repo.cleanup)
        self.addCleanup(os.chdir, Path.cwd())
        os.chdir(repo.name)
        git("init", "--quiet", "-b", "main")
        git("config", "user.name", "Test")
        git("config", "user.email", "test@example.invalid")
        git("config", "commit.gpgSign", "false")
        self.stage("CHANGELOG.md", "# Changes\n")
        git("commit", "-qm", "Initial")

    def stage(self, path, text="change\n"):
        Path(path).parent.mkdir(parents=True, exist_ok=True)
        Path(path).write_text(text, encoding="utf-8")
        git("add", "--", path)

    def test_explicit_deck_work_and_completion(self):
        self.assertFalse(deck_only("--cached"))
        for path in ("WindBot/Game/AI/Decks/UmiExecutor.cs", "WindBot/Decks/AI_Umi.ydk",
                     "WindBot/Tools/Executors/Umi/openings.json", "WindBot/Guides/DeckReference.md"):
            self.stage(path)
        self.assertTrue(deck_only("--cached"))
        git("commit", "-qm", "WIP: Umi openings")
        self.assertTrue(recorded("HEAD"))
        git("commit", "--amend", "-qm", "Complete Umi")
        self.assertFalse(recorded("HEAD"))
        self.stage("CHANGELOG.md", "# Changes\n- Complete Umi\n")
        git("commit", "--amend", "--no-edit", "-q")
        self.assertTrue(recorded("HEAD"))

    def test_import_mixed_feature_and_merge_require_entries(self):
        self.stage("WindBot/Decks/AI_Umi.ydk")
        git("commit", "-qm", "WIP: Umi\n\nWindBot-Upstream: " + "1" * 40)
        self.assertFalse(recorded("HEAD"))
        self.stage("WindBot/Decks/AI_Umi.ydk", "update\n")
        self.stage("WindBot/Tools/shared.py")
        self.assertFalse(deck_only("--cached"))
        git("commit", "-qm", "WIP: shared tool")
        self.assertFalse(recorded("HEAD"))
        git("switch", "-qc", "deck")
        self.stage("WindBot/Decks/AI_Umi.ydk", "draft\n")
        git("commit", "-qm", "WIP: Umi")
        git("switch", "-q", "main")
        git("merge", "-q", "--no-ff", "deck", "-m", "WIP: merge")
        self.assertFalse(recorded("HEAD"))

    def test_wip_pr_warns_before_merge_and_push_stays_strict(self):
        base = git("rev-parse", "HEAD").strip()
        git("switch", "-qc", "deck")
        for change in ("plan", "battle"):
            self.stage("WindBot/Game/AI/Decks/SkyStriker2026Executor.cs", change + "\n")
            git("commit", "-qm", "WIP: " + change)
        git("switch", "-q", "main")
        git("merge", "-q", "--no-ff", "deck", "-m", "Merge pull request #14")
        with redirect_stdout(StringIO()) as output:
            self.assertEqual(main([base, "deck", "--pr-merge", "HEAD"]), 0)
        self.assertIn("::warning file=CHANGELOG.md::", output.getvalue())
        with redirect_stdout(StringIO()) as output:
            self.assertEqual(main([base, "HEAD"]), 1)
        self.assertIn("needs a new bullet", output.getvalue())

        self.stage("CHANGELOG.md", "# Changes\n- Merge the SkyStriker work\n")
        git("commit", "--amend", "--no-edit", "-q")
        with redirect_stdout(StringIO()) as output:
            self.assertEqual(main([base, "deck", "--pr-merge", "HEAD"]), 0)
            self.assertEqual(main([base, "HEAD"]), 0)
        self.assertEqual(output.getvalue(), "")


if __name__ == "__main__":
    unittest.main()
