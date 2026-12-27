"""Verify fixed hands, ordered moves and next-draw boards in native WindBot duels.

Use a Debug build of WindBot, 64-bit Python 3.11+ and a trusted, compatible
server DLL. Release builds omit the duel lifecycle records used by native_smoke.
The checked-in opening fixtures use English Standard card names. Only the main
deck order changes. The matching YDK's real printings and Extra Deck are kept.
"""
import argparse
from collections import Counter
import concurrent.futures
import filecmp
import json
from pathlib import Path
import re
import shutil
import sqlite3
import sys
from types import SimpleNamespace

import bot_tool


TOOLS = Path(__file__).resolve().parent
ROOT = TOOLS.parents[1]
DECKS = TOOLS.parent / "Decks"
sys.path.insert(0, str(ROOT / "SKYNET/Tools/Skynet"))
import native_smoke as smoke


def prepare_deck(source, target, case, names):
    lines = source.read_text(encoding="utf-8-sig").splitlines()
    start, stop = lines.index("#main") + 1, lines.index("#extra")
    main = [int(x) for x in lines[start:stop] if x.strip() and not x.startswith("#")]
    if len(case["hand"]) != 5 or not 40 <= len(main) <= 60:
        raise ValueError(f"{source.name} requires five opening cards and a Standard main deck")
    opening = []
    for name in case["hand"] + ([case["draw"]] if "draw" in case else []):
        printing = next((code for code in main if names[code] == name), None)
        if printing is None:
            raise ValueError(f"{source.name} has no remaining copy of {name}")
        main.remove(printing)
        opening.append(printing)
    target.write_text("\n".join(["#main", *map(str, opening + main), *lines[stop:]]) + "\n", encoding="utf-8")


def check_trace(log, case):
    # The target client's own cards are always controller 0, on either seat.
    text = re.sub(r"^\[[^\]]+\] ", "", log, flags=re.MULTILINE)
    hand = re.search(r"\*Bot Hand\*+\n(.*?)\*+Bot Spell", text, re.DOTALL)
    if not hand or Counter(hand.group(1).strip().splitlines()) != Counter(case["hand"]):
        raise ValueError("The target did not draw the specified five cards")
    turn, marker, after = text.partition("(Go to End)")
    # OldSchool and a going-second profile can both elect to go second.
    # A sixth card in our next Draw Phase identifies the latter's opening.
    second_draw = after.partition("(Go to Standby)")[0]
    if "(Go to Draw)\n(0 draw 1 card)" in second_draw:
        hand = re.search(r"\*Bot Hand\*+\n(.*?)\*+Bot Spell", second_draw, re.DOTALL)
        if ("draw" not in case or not hand
                or Counter(hand.group(1).strip().splitlines()) != Counter(case["hand"] + [case["draw"]])):
            raise ValueError("Unexpected draw before the target's first Main Phase")
        turn, marker, after = after.partition("(Go to End)")
    if not marker:
        raise ValueError("Opening End Phase missing")
    moves = iter(re.findall(r"^\(0 's (.*?) from \w+ move to (\w+)\)$", turn, re.MULTILINE))
    if not case["moves"] or not case["board"]:
        raise ValueError("An opening must check moves and a board")
    for name, zone in case["moves"]:
        if (name, zone) not in moves:
            raise ValueError(f"Missing ordered move of {name} to {zone} on the opening turn")
    next_draw = after.partition("(Go to Standby)")[0]
    if case.get("spells"):
        # Delayed Sets resolve after the first End Phase marker.
        spells = re.search(r"\*Bot Spell\*+\n(.*?)\*+Bot Monster", next_draw, re.DOTALL)
        if not spells:
            raise ValueError("Next Draw Phase Spell/Trap snapshot missing")
        missing = Counter(case["spells"]) - Counter(spells.group(1).strip().splitlines())
        if missing:
            raise ValueError(f"Missing Spells/Traps at next Draw Phase: {dict(missing)}")
    snapshot = re.search(r"\*Bot Monster\*+\n(.*?)\*+Finish", next_draw, re.DOTALL)
    if not snapshot:
        raise ValueError("Next Draw Phase monster snapshot missing")
    board = [line.strip() for line in snapshot.group(1).splitlines() if line.strip()]
    missing = Counter(case["board"]) - Counter(board)
    if missing:
        raise ValueError(f"Missing monsters at next Draw Phase: {dict(missing)}")
    return board


def remove_server_copies(directory):
    """Keep the original inputs and any server files changed during the duel."""
    for relative in ("cards.cdb", "Data/script.zip"):
        copy = directory / "server" / relative
        original = directory.parent / "inputs" / copy.name
        try:
            if filecmp.cmp(original, copy, shallow=False):
                copy.unlink()
        except OSError as error:
            # A locked staging file must not turn a verified opening into a failure.
            print(f"Skipped cleanup of {copy}: {error}", file=sys.stderr)


def run_case(number, name, case, args, folder, names):
    source = DECKS / f"AI_{name}.ydk"
    fixture = folder / "inputs" / f"opening-{number:02d}.ydk"
    result = {"executor": name, "opening": case["name"], "passed": False}
    try:
        prepare_deck(source, fixture, case, names)
        result.update(deckSha256=smoke.digest(source), fixtureSha256=smoke.digest(fixture))
        duel = SimpleNamespace(bot_exe=args.bot_exe, opponent_exe=args.bot_exe, server=args.server,
                               timeout=args.timeout, policy=name, opponent_policy="OldSchool",
                               policy_seed=76, agent=None, opponent_agent=None, train=False,
                               explain=False, model=None, shadow=False, policy_group="offline")
        row = smoke.run_duel(duel, folder, number, fixture, DECKS / "AI_OldSchool.ydk")
        result["duel"] = row
        if row["status"] != "passed":
            raise ValueError(row.get("error", "Duel did not complete"))
        directory = folder / f"duel-{number:02d}"
        logs = {p.name: p.read_text(encoding="utf-8", errors="replace") for p in directory.glob("*.log")}
        for path, log in logs.items():
            failure = re.search(r"MSG_RETRY|Invalid card selection|Fail to select|script error|lua error|stack traceback",
                                log, re.IGNORECASE)
            if failure:
                raise ValueError(f"{path} reported {failure.group()}")
        result["board"] = check_trace(logs[f"client-{(number - 1) % 2}.log"], case)
        result["passed"] = True
        if row["serverExitCode"] == 0 and not row["forcedCleanup"]:
            remove_server_copies(directory)
    except (OSError, KeyError, ValueError) as error:
        result["error"] = str(error)
    return result


def main():
    files = {path.parent.name: path for path in sorted((TOOLS / "Executors").glob("*/openings.json"))}
    parser = argparse.ArgumentParser(description=__doc__)
    for key in ("bot-exe", "server", "database", "scripts"):
        parser.add_argument("--" + key, type=lambda s: Path(s).resolve(strict=True), required=True)
    parser.add_argument("--deck", choices=sorted(files), action="append", help="repeat to select specific decks")
    parser.add_argument("--timeout", type=int, default=40, help="seconds per duel")
    args = parser.parse_args()
    version = json.loads((ROOT / "DeckWorkshop/data-provenance.json").read_text(encoding="utf-8-sig"))
    provenance = version["formats"]["standard"]
    decks = list(dict.fromkeys(args.deck or files))
    cases = [(name, case) for name in decks
             for case in json.loads(files[name].read_text(encoding="utf-8-sig"))]
    if not cases or args.timeout < 1:
        parser.error("Choose at least one opening and a positive timeout")
    report = {"duels": [], "botSha256": smoke.digest(args.bot_exe), "serverSha256": smoke.digest(args.server),
              "harnessSha256": smoke.digest(Path(smoke.__file__)), "opponentSha256": smoke.digest(DECKS / "AI_OldSchool.ydk")}
    folder = bot_tool.new_artifact_directory("openings", decks)
    inputs = folder / "inputs"
    inputs.mkdir()
    print(folder, flush=True)
    for source, dest, key in [(args.database, "cards.cdb", "databaseSha256"), (args.scripts, "script.zip", "archiveSha256")]:
        shutil.copyfile(source, inputs / dest)
        report[key] = smoke.digest(inputs / dest)
        if report[key] != provenance[key]:
            parser.error(f"{source} does not match the repository's Standard {key}")
    db = sqlite3.connect((inputs / "cards.cdb").as_uri() + "?mode=ro", uri=True)
    try:
        names = dict(db.execute("SELECT id, name FROM texts"))
    finally:
        db.close()
    with concurrent.futures.ThreadPoolExecutor(max_workers=3) as pool:
        futures = [pool.submit(run_case, number, name, case, args, folder, names)
                   for number, (name, case) in enumerate(cases, 1)]
        for future in futures:
            result = future.result()
            report["duels"].append(result)
            print(result["executor"], result["opening"], result.get("error", "passed"), flush=True)
            (folder / "report.json").write_text(json.dumps(report, indent=2) + "\n", encoding="utf-8")
    return 0 if all(case["passed"] for case in report["duels"]) else 1


if __name__ == "__main__":
    raise SystemExit(main())
