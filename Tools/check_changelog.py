"""Require a new root changelog bullet for every first-parent update."""

import argparse
import re
import subprocess


def git(*args):
    return subprocess.check_output(["git", *args], encoding="utf-8")


def has_entry(*revisions):
    diff = git("diff", "--no-ext-diff", "--no-color", "-U0", *revisions, "--", "CHANGELOG.md")
    return bool(re.search(r"^\+-\s+\S", diff, re.MULTILINE))


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--staged", action="store_true")
    parser.add_argument("revisions", nargs="*", metavar="REV")
    args = parser.parse_args()
    if args.staged and not args.revisions:
        missing = [] if has_entry("--cached") else ["staged changes"]
    elif not args.staged and len(args.revisions) == 2:
        base, tip = args.revisions
        commits = git("rev-list", "--first-parent", f"{base}..{tip}").splitlines()
        missing = [sha for sha in commits if not has_entry(sha + "^1", sha)]
    else:
        parser.error("use --staged or supply BASE HEAD")
    for label in missing:
        print(f"{label} needs a new bullet in CHANGELOG.md")
    return int(bool(missing))


if __name__ == "__main__":
    raise SystemExit(main())
