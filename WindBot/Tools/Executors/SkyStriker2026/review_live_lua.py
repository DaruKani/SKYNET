"""Rank public Sky decision traces for human review without changing the policy."""
import argparse
import json
import re
from collections import Counter
from pathlib import Path


ADD = re.compile(r"chainAdd index=(\d+) player=(\d) card=(\d+) location=(\w+)")
RESULT = re.compile(r"live result link=(\d+) card=(\d+) negated=(True|False) possible=(.+?) movement=([\w, ]+)")
TURN = re.compile(r"\b(?:QA_TURN |turn start=|phase turn=|SKY26_TURN )(\d+)")
MOVES = {"Gain", "Recover", "Develop", "LoseField", "LoadGrave", "LoseHand", "SetFromDeck"}


def classify(negated, possible, movement):
    if negated:
        return "negated", []
    if possible == "Unassessed":
        return "no_forecast", []
    observed = MOVES.intersection(movement.split(", "))
    if not observed:
        return "no_movement_evidence", []
    missing = sorted(observed.difference(possible.split(", ")))
    if missing:
        return ("unknown_with_movement" if possible == "Unknown" else "additional_movement"), missing
    return "movement_covered", []


def review(paths):
    counts = Counter()
    groups = {}
    for path in paths:
        turn = None
        chain = {}
        with path.open(encoding="utf-8-sig", errors="replace") as stream:
            for number, line in enumerate(stream, 1):
                event = TURN.search(line)
                if event and turn != int(event[1]):
                    turn = int(event[1])
                    chain.clear()
                event = ADD.search(line)
                if event:
                    index, player, card, zone = event.groups()
                    index = int(index)
                    if index == 1:
                        chain.clear()
                    chain[index] = (player, card, zone, number)
                    continue
                event = RESULT.search(line)
                if not event:
                    continue
                index, card, negated, possible, movement = event.groups()
                index = int(index)
                status, missing = classify(negated == "True", possible, movement.strip())
                counts[status] += 1
                if not missing:
                    continue
                source = chain.get(index)
                if source and source[:2] != ("1", card):
                    source = None
                reply = chain.get(index + 1) if source else None
                zone = source[2] if source else None
                key = (card, zone, possible, tuple(missing))
                if key not in groups:
                    groups[key] = dict(card=int(card), zone=zone, forecast=possible,
                                       check_movements=missing, count=0, examples=[])
                group = groups[key]
                group["count"] += 1
                if len(group["examples"]) < 3:
                    group["examples"].append(dict(
                        path=str(path), turn=turn, link=index, result_line=number,
                        activation_line=source[3] if source else None,
                        immediate_reply=int(reply[1]) if reply and reply[0] == "0" else None))
    return dict(files=len(paths), links=sum(counts.values()), counts=dict(counts),
                review=sorted(groups.values(), key=lambda g: -g["count"]))


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("logs", type=Path, nargs="+",
                        help="Sky client log or folder containing client-0.log files for Sky in seat 0")
    parser.add_argument("--out", type=Path, required=True)
    args = parser.parse_args()
    paths = sorted({p.resolve() for arg in args.logs for p in
                    (arg.rglob("client-0.log") if arg.is_dir() else [arg])})
    if not paths:
        parser.error("No Sky client logs found")
    report = review(paths)
    if not report["links"]:
        parser.error("No live result lines. Check the selected logs, Debug and script configuration.")
    args.out.parent.mkdir(parents=True, exist_ok=True)
    with args.out.open("x", encoding="utf-8") as output:
        json.dump(report, output, ensure_ascii=False, indent=2)
        output.write("\n")
    print(report["files"], "files,", report["links"], "links,", report["counts"])


if __name__ == "__main__":
    main()
