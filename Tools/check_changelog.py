"""Require a release note for completed changes, including imports and merges."""

import argparse
import re
import subprocess


DECK_PATH = re.compile(
    r"WindBot/(?:Game/AI/Decks/[^/]+Executor\.cs|Decks/AI_[^/]+\.ydk|"
    r"Tools/Executors/[^/]+/.+|Guides/DeckReference\.md)"
)


def git(*args):
    return subprocess.check_output(["git", *args], encoding="utf-8")


def has_entry(*revisions):
    diff = git("diff", "--no-ext-diff", "--no-color", "-U0", *revisions, "--", "CHANGELOG.md")
    return bool(re.search(r"^\+-\s+\S", diff, re.MULTILINE))


def deck_only(*revisions):
    paths = git("diff", "--no-renames", "--name-only", "-z", *revisions, "--").rstrip("\0").split("\0")
    return all(DECK_PATH.fullmatch(path) for path in paths)


def recorded(sha):
    revisions = (sha + "^1", sha)
    if has_entry(*revisions):
        return True
    parents, message = git("show", "-s", "--format=%P%n%B", sha).split("\n", 1)
    return (len(parents.split()) == 1 and message.startswith("WIP: ")
            and "WindBot-Upstream:" not in message and deck_only(*revisions))


def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--staged", action="store_true")
    parser.add_argument("--bot-wip", action="store_true", help="Check staged deck work for a WIP: commit")
    parser.add_argument("--pr-merge", metavar="REV", help="Warn if the proposed PR merge lacks a release note")
    parser.add_argument("revisions", nargs="*", metavar="REV")
    args = parser.parse_args(argv)
    if args.staged and not args.revisions and not args.pr_merge:
        if args.bot_wip:
            if not deck_only("--cached"):
                parser.error("--bot-wip requires only executor, YDK, deck reference or deck-specific tool changes")
            return 0
        missing = [] if has_entry("--cached") else ["staged changes"]
    elif not args.staged and not args.bot_wip and len(args.revisions) == 2:
        base, tip = args.revisions
        commits = git("rev-list", "--first-parent", f"{base}..{tip}").splitlines()
        missing = [sha for sha in commits if not recorded(sha)]
        if args.pr_merge and not missing and not has_entry(args.pr_merge + "^1", args.pr_merge):
            print("::warning file=CHANGELOG.md::Creating a merge commit would fail validation on main. "
                  "Add a CHANGELOG.md bullet before merging, or rebase the eligible WIP commits.")
    else:
        parser.error("use --staged [--bot-wip] or supply BASE HEAD")
    for label in missing:
        print(f"{label} needs a new bullet in CHANGELOG.md")
    return int(bool(missing))


if __name__ == "__main__":
    raise SystemExit(main())
