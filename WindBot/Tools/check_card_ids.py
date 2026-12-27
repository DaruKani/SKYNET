"""Verify grouped CardId declarations against the Standard YDK and English CDB."""
import argparse
import json
from pathlib import Path
import re
import sqlite3


BOT = Path(__file__).resolve().parents[1]
WORKSHOP = BOT.parent / "DeckWorkshop"
GROUPS = ("Monsters", "Spell Cards", "Trap Cards", "Extra Deck", "Side Deck", "Other card references")
CONSTANT = re.compile(r"public const int (\w+) = (\d+); // (.+)")
BLOCK = re.compile(r"\bclass CardId\s*\{([^{}]*)\}")


def identity(code, cards):
    # Match NamedCard's alternate artwork rule, including its exception.
    alias = cards[code][0]
    return alias if code != 5405695 and alias and abs(code - alias) < 20 else code


def expected(path, cards, prints):
    section = None
    result = {}
    for line in path.read_text("utf-8-sig").splitlines():
        if line == "#extra":
            section = "Extra Deck"
        elif line == "!side":
            section = "Side Deck"
        elif line.strip().isdigit():
            code = int(line)
            kind = cards[code][1]
            base = identity(code, cards)
            if base in prints and code != prints[base]:
                raise ValueError(f"{code} has an available Overframe {prints[base]}")
            group = section or ("Monsters" if kind & 1 else "Spell Cards" if kind & 2 else "Trap Cards")
            suffix = "" if code == base else f" ({'Overframe' if base in prints else 'art'} {code})"
            result.setdefault(base, (group, cards[base][2] + suffix))
    return result


def check(source, entries, cards):
    block = BLOCK.search(source)
    if not block:
        raise ValueError("Missing CardId block")
    group, previous = None, ""
    seen = set()
    for raw in block[1].splitlines():
        line = raw.strip()
        if line.startswith("// ") and line[3:] in GROUPS:
            if group and (previous or GROUPS.index(group) >= GROUPS.index(line[3:])):
                raise ValueError(f"Check section order and spacing at {line}")
            group = line[3:]
        elif line:
            match = CONSTANT.fullmatch(line)
            if not match:
                raise ValueError(f"Expected one named card constant per line at {line}")
            code = int(match[2])
            base = identity(code, cards)
            if code != base:
                raise ValueError(f"{match[1]} should use {base}. Reserve printing {code} for the YDK.")
            if code in seen:
                raise ValueError(f"Duplicate card {code}")
            seen.add(code)
            wanted = entries.get(code, ("Other card references", cards[code][2]))
            if (group, match[3]) != wanted:
                raise ValueError(f"{match[1]} ({code}) belongs in {wanted[0]} as {wanted[1]}")
        previous = line
    if entries.keys() - seen:
        raise ValueError(f"Missing cards {sorted(entries.keys() - seen)}")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("decks", nargs="*", help="Registration names. Defaults to grouped executors.")
    args = parser.parse_args()
    db = WORKSHOP / "Data/standard/cards.cdb"
    with sqlite3.connect(db.as_uri() + "?mode=ro", uri=True) as conn:
        cards = {i: (alias, kind, name.strip()) for i, alias, kind, name in conn.execute(
            "SELECT d.id,d.alias,d.type,t.name FROM datas d JOIN texts t ON t.id=d.id")}
    prints = {int(k): v for k, v in json.loads((WORKSHOP / "overframes.json").read_text("utf8")).items()}
    folder = BOT / "Game/AI/Decks"
    files = [folder / f"{deck}Executor.cs" for deck in args.decks] or sorted(folder.glob("*Executor.cs"))
    failed = checked = total = 0
    for file in files:
        deck = file.stem.removesuffix("Executor")
        try:
            source = file.read_text("utf-8-sig")
            block = BLOCK.search(source)
            if not args.decks and (not block or not any("// " + group in block[1] for group in GROUPS[:3])):
                continue
            entries = expected(BOT / f"Decks/AI_{deck}.ydk", cards, prints)
            check(source, entries, cards)
            checked += 1
            total += len(entries)
        except (KeyError, OSError, ValueError) as error:
            print(f"{deck} failed ({error})")
            failed += 1
    print(f"Checked {checked} executors with {total} deck identities. Failures {failed}.")
    return int(bool(failed) or not checked)


if __name__ == "__main__":
    raise SystemExit(main())
