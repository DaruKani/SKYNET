"""Run one fixed opening and compare actual native events with a reviewed line."""
import argparse
from collections import Counter
from itertools import zip_longest
import json
from pathlib import Path
import re
import shutil
import sqlite3
import sys
from types import SimpleNamespace

import analyze_traces
import fixture_deck

TOOLS = Path(__file__).resolve().parent
sys.path.insert(0, str(TOOLS.parents[1] / "SKYNET/Tools/Skynet"))
import native_smoke


def read_events(path):
    lines = [re.sub(r"^\[[^\]]+\] ", "", s) for s in path.read_text(encoding="utf-8-sig").splitlines()]
    start = lines.index("(Go to Draw)")
    if lines.index("(0 draw 5 card)") > lines.index("(1 draw 5 card)"):
        raise ValueError("The tested player went second")
    hand = lines.index("*********Bot Hand*********", start)
    spells = lines.index("*********Bot Spell*********", hand)
    opening = lines[hand + 1:spells]
    events = []
    for number, line in enumerate(lines[start + 1:], start + 2):
        if line.startswith("(") and line.endswith(")"):
            events.append((number, line[1:-1].removeprefix("0 's ")))
            if line in ("(Go to End)", "(Go to Draw)", "(1 got damage , LifePoint left = 0)"):
                break
    return opening, events


def compare(expected, events):
    for step, (want, observed) in enumerate(zip_longest(expected, events), 1):
        number, got = observed or (None, None)
        yield dict(step=step, line=number, expected=want, actual=got, passed=want == got)


def field_check(root, spec):
    files = list((root / "trace").rglob("*.jsonl"))
    if len(files) != 1:
        raise ValueError("Expected exactly one client trace")
    rows = analyze_traces.read_capture(files[0])
    if not rows[-1].get("completed"):
        raise ValueError("Incomplete client trace")
    states = [r for r in rows if r.get("prompt") == "select_idlecmd"
              and r["observation"]["global"]["turn"] == 1]
    if not states or not states[0]["observation"]["global"]["isMyTurn"]:
        raise ValueError("No first-player idle menu")
    row = states[-1]
    if (analyze_traces.selected_offer(row) or {}).get("type") != "end":
        raise ValueError("No observed turn-one end command")
    cards = row["observation"]["cards"]
    actual = sorted([c["code"], c["location"], c["position"]] for c in cards
                    if c["controller"] == 0 and c["location"] in (4, 8))
    expected = sorted(spec["field"])
    emz = spec.get("extraMonsterZone")
    placed = not emz or any(c["controller"] == 0 and c["location"] == 4 and c["sequence"] in (5, 6)
                            and c["code"] == emz for c in cards)
    return dict(sequence=row["sequence"], expected=expected, actual=actual,
                extraMonsterZoneOK=placed, passed=actual == expected and placed)


def audit(root, spec, duel):
    with sqlite3.connect((root / "inputs/cards.cdb").as_uri() + "?mode=ro", uri=True) as db:
        names = dict(db.execute("SELECT id,name FROM texts"))
    want = [names[c] for c in spec["opening"]]
    hand, events = read_events(root / "duel-01/client-0.log")
    steps = list(compare(spec["events"], events))
    first = next((s for s in steps if not s["passed"]), None)
    hand_ok = Counter(hand) == Counter(want)
    field = None
    if "field" in spec:
        try:
            field = field_check(root, spec)
        except (ValueError, KeyError, OSError) as exc:
            field = dict(passed=False, error=str(exc))
    completed = duel["status"] == "passed" and (not spec.get("ftk") or duel.get("result") == "win")
    return dict(expectedHand=want, actualHand=hand, openingOK=hand_ok, steps=steps,
                firstDifference=first, field=field, passed=bool(completed and hand_ok and steps
                and not first and (field is None or field["passed"])))


def run(args, spec, root):
    inputs = root / "inputs"
    inputs.mkdir()
    for src, name in ((args.server, "ygoserver.dll"), (args.data_root / "script.zip", "script.zip"),
                      (args.data_root / "locales/en-US/cards.cdb", "cards.cdb")):
        shutil.copy2(src, inputs / name)
    deck = fixture_deck.read_deck(args.deck)
    top = spec["opening"] + spec.get("next", [])
    if len(spec["opening"]) != 5:
        raise ValueError("Expected five opening cards")
    for card in top:
        deck["main"].remove(card)
    target, other = inputs / "target.ydk", inputs / "opponent.ydk"
    fixture_deck.write_deck(target, top + deck["main"], deck["extra"])
    fixture_deck.write_deck(other, [89631139] * 40, [])
    # Sky Striker chooses second. Let MathMech win RPS and choose second there.
    original = native_smoke.launch

    def launch(command, cwd, log):
        if "Name=SkynetQA" in command:
            command = ["Hand=" + str(spec["hand"]) if x == "Hand=1" else x for x in command]
            command.append("TraceData=" + str(root / "trace"))
        return original(command, cwd, log)

    settings = SimpleNamespace(server=inputs / "ygoserver.dll", timeout=90,
        bot_exe=args.bot_exe, opponent_exe=args.bot_exe, policy=args.registration,
        opponent_policy=spec["opponent"], policy_seed=1, train=False, policy_group="combo-line",
        model=None, agent=None, opponent_agent=None, shadow=False, explain=False)
    native_smoke.launch = launch
    try:
        return native_smoke.run_duel(settings, root, 1, target, other)
    finally:
        native_smoke.launch = original


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--registration", required=True, choices=sorted(
        p.parent.name for p in (TOOLS / "Executors").glob("*/opening.json")))
    for arg in ("bot-exe", "deck", "data-root", "server", "output"):
        parser.add_argument("--" + arg, required=True, type=Path)
    args = parser.parse_args()
    for arg in ("bot_exe", "deck", "data_root", "server"):
        setattr(args, arg, getattr(args, arg).resolve(strict=True))
    root = args.output.resolve()
    root.mkdir(parents=True, exist_ok=False)
    source = TOOLS / "Executors" / args.registration / "opening.json"
    spec = json.loads(source.read_text(encoding="utf-8"))
    report = dict(registration=args.registration, reference=spec["reference"], passed=False,
                  hashes={p.name: native_smoke.digest(p) for p in (args.bot_exe, args.deck, source)})
    try:
        duel = run(args, spec, root)
        report["duel"] = duel
        report["hashes"].update({p.name: native_smoke.digest(p) for p in (root / "inputs").iterdir()})
        report.update(audit(root, spec, duel))
    except (ValueError, OSError, KeyError, sqlite3.Error) as exc:
        report["error"] = str(exc)
    (root / "report.json").write_text(json.dumps(report, indent=2) + "\n", encoding="utf-8")
    print("PASS" if report["passed"] else "FAIL", args.registration, root / "report.json")
    if not report["passed"]:
        if report.get("openingOK") is False:
            print("Opening differs", report["expectedHand"], report["actualHand"])
        elif report.get("error") or report.get("firstDifference"):
            print(report.get("error") or report["firstDifference"])
        elif report.get("field") and not report["field"]["passed"]:
            print(report["field"])
        else:
            print(report["duel"])
    return 0 if report["passed"] else 1


if __name__ == "__main__":
    sys.exit(main())
