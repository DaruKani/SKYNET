"""Measure every Shaddoll five-card opening on a local native host, with a fixed remaining deck."""
import argparse
from concurrent.futures import ThreadPoolExecutor
import csv
import json
import math
from pathlib import Path
import os
import msvcrt
from collections import Counter
from itertools import combinations_with_replacement
from queue import Queue, Empty
from threading import Event
import re
import shutil
import sqlite3
import sys
import time

from shaddoll_native_checks import ROOT, fixture_deck, native_smoke, zone

DECK = ROOT / "WindBot/Decks/AI_Shaddoll2025.ydk"
BOT = ROOT / "WindBot/bin/Debug/WindBot.exe"
BOARD = re.compile(r"\[Shaddoll/BOARD\] turn=(\d+) field=([0-9:,]*) end")
# Location and acceptable position bits. Extra bodies are allowed.
TARGET = {
    8852158: (4, 5), 97518132: (4, 5), 30328508: (4, 8),
    34950192: (8, 5), 6417578: (8, 10), 21011044: (8, 10),
}


def contains(field, code, location, positions, from_schism=False):
    return any(card == code and loc == location and pos & positions and not disabled
               and (not from_schism or schism)
               for card, loc, pos, disabled, schism in field)


def score(text, expected, names):
    boards = BOARD.findall(text)
    if [turn for turn, _ in boards] != ["1", "2"]:
        raise ValueError("Missing or duplicate turn boundary")
    first, second = [[list(map(int, item.split(":"))) for item in cards.split(",") if item]
                     for turn, cards in boards]
    log = "\n".join(line.partition("] ")[2] for line in text.splitlines())
    hand = zone(log, "Hand", "Bot Spell")
    if hand != sorted(names[c] for c in expected):
        raise ValueError("Initial hand differs from scheduled deck")
    opening, follow = log.split("[Shaddoll/BOARD] turn=1", 1)
    follow = follow.split("[Shaddoll/BOARD] turn=2", 1)[0]
    missing = [names[c] for c, spec in TARGET.items() if not contains(first, c, *spec)]
    el = opening.rfind("El Shaddoll Fusion from Hand move to SpellZone")
    schism = opening.rfind("Shaddoll Schism from Hand move to SpellZone")
    winda = (contains(second, 94977269, 4, 5, True) and contains(second, 30328508, 4, 8)
             and len(re.findall(r"\[Shaddoll/RESOLVED\] 21011044 -> \d+ Grave>Removed", follow)) >= 2
             and "Squamata change position to FaceUp" not in follow)
    actions = re.findall(r"\(0 's (.+?) activate effect from ", opening)
    moves = re.findall(r"\[Shaddoll/RESOLVED\] (\d+) -> (\d+) (\w+>\w+)", opening)
    return dict(hand=hand, turnOne=first, turnTwo=second, missing=missing, board=not missing,
                inOrder=not missing and 0 <= el < schism, followup=not missing and winda,
                actions=actions, route=[f"{names.get(int(owner), owner)} -> {names.get(int(card), card)} {move}"
                                       for owner, card, move in moves])


def play(directory, room, inputs, deck, names):
    directory.mkdir()
    fixture_deck.write_deck(directory / "hand.ydk", deck["main"], deck["extra"])
    logs = []
    clients = []

    def start(command, cwd, label):
        path = directory / (label + ".log")
        logs.append(path.open("w", encoding="utf-8"))
        clients.append(native_smoke.launch(command, cwd, logs[-1]))
        return path

    def wait_for(read):
        while time.monotonic() < deadline:
            value = read()
            if value:
                return value
            if any(p.poll() is not None for p in clients):
                raise RuntimeError("Process exited before observation")
            time.sleep(.04)
        raise TimeoutError("Opening exceeded 40 seconds")

    try:
        deadline = time.monotonic() + 40
        server = start([sys.executable, str(Path(native_smoke.__file__).resolve()), "--server-child",
                        "--server", str(inputs / "ygoserver.dll"), "--server-args",
                        "0 0 0 0 5 T T 8000 5 1 0 0"], room / "server", "server")
        port = wait_for(lambda: native_smoke.find_port(server))

        def bot(policy, path, hand, label):
            return start([str(inputs / "bot/WindBot.exe"), "Name=" + label, "Deck=" + policy, "DeckFile=" + str(path),
                          "DbPath=" + str(inputs / "cards.cdb"), "Host=127.0.0.1", "Port=" + str(port),
                          "Version=4962", "Hand=" + str(hand), "Chat=false", "Debug=true"],
                         room / label, label)

        target = bot("Shaddoll2025", directory / "hand.ydk", 3, "SkynetQA")
        wait_for(lambda: b"started." in target.read_bytes())
        bot("OldSchool", inputs / "other.ydk", 2, "OpponentQA")
        wait_for(lambda: b"[Shaddoll/BOARD] turn=2 " in target.read_bytes())
        text = target.read_text(encoding="utf-8", errors="replace")
        if re.search("Tick Error|Run Error|Unhandled Exception|Duel retry", text, re.I):
            raise RuntimeError("Protocol or runtime error")
        return score(text, deck["main"][:5], names)
    finally:
        # This is a two-turn observation. Only retire these fixture children.
        for process in reversed(clients):
            native_smoke.retire(process)
        for stream in logs:
            stream.close()


def openings(main):
    """One ordered representative per multiset, retaining every physical draw weight."""
    counts = Counter(main)
    for hand in combinations_with_replacement(sorted(counts), 5):
        need = Counter(hand)
        weight = math.prod(math.comb(counts[c], n) for c, n in need.items())
        if weight:
            yield hand, weight


def fixed_deck(deck, hand):
    # Stable partition: move the earliest requested copies to the front.
    # Preserve the YDK order within both groups, including the remaining 35.
    need = Counter(hand)
    front, rest = [], []
    for code in deck["main"]:
        if need[code]:
            front.append(code)
            need[code] -= 1
        else:
            rest.append(code)
    if sorted(front) != list(hand):
        raise ValueError("Hand is not part of this deck")
    return dict(main=front + rest, extra=deck["extra"])


def write_json(path, data):
    temporary = path.with_suffix(".tmp")
    temporary.write_text(json.dumps(data, indent=2), encoding="utf-8")
    temporary.replace(path)


def worker(args, index, deck, names, pending, outbox, stop):
    inputs = args.output / "inputs"
    room = args.session / f"room-{index}"
    server = room / "server"
    try:
        (server / "Data/locales/zh-CN").mkdir(parents=True)
        shutil.copy2(inputs / "script.zip", server / "Data/script.zip")
        shutil.copy2(inputs / "cards.cdb", server / "cards.cdb")
        for label in ("SkynetQA", "OpponentQA"):
            native_smoke.stage_bot(inputs / "bot/WindBot.exe", room / label)
        while not stop.is_set() and not (args.output / "PAUSE").exists():
            try:
                i, hand, weight = pending.get_nowait()
            except Empty:
                break
            case = fixed_deck(deck, hand)
            row = {"id": i, "codes": list(hand), "weight": weight, "errors": []}
            for attempt in range(2):
                folder = args.session / f"sample-{i:05d}-{attempt}"
                try:
                    row.update(play(folder, room, inputs, case, names))
                    row["log"] = (folder / "SkynetQA.log").relative_to(args.output).as_posix()
                    break
                except (ValueError, IndexError, RuntimeError, TimeoutError, OSError) as exc:
                    row["errors"].append(str(exc))
            outbox.put(row)
    finally:
        outbox.put(None)


def run(args, manifest, deck, names, cases):
    root = args.output
    results = root / "results"
    results.mkdir(exist_ok=True)
    pending = Queue()
    outbox = Queue()
    stop = Event()
    totals = dict(complete=0, measuredWeight=0, board=0, inOrder=0, followup=0, retries=0)
    failed = []

    def count(row):
        totals["complete"] += 1
        totals["measuredWeight"] += row["weight"]
        totals["retries"] += len(row["errors"])
        for key in ("board", "inOrder", "followup"):
            if row[key]:
                totals[key] += row["weight"]

    for i, (hand, weight) in enumerate(cases):
        path = results / f"{i:05d}.json"
        if path.exists():
            row = json.loads(path.read_text(encoding="utf-8"))
            if row["codes"] != list(hand) or row["weight"] != weight or row["id"] != i:
                raise ValueError(f"Wrong checkpoint {path}")
            count(row)
        else:
            pending.put((i, hand, weight))

    started = time.monotonic()
    before = totals["complete"]

    def progress():
        rate = (totals["complete"] - before) / max(.001, time.monotonic() - started)
        remaining = len(cases) - totals["complete"]
        data = dict(totals, total=len(cases), totalWeight=manifest["totalWeight"], failed=failed,
                    casesPerSecond=round(rate, 3), secondsLeft=round(remaining/rate) if rate else None,
                    pid=os.getpid(), session=args.session.name)
        write_json(root / "progress.json", data)
        print(f"{totals['complete']}/{len(cases)} measured, {len(failed)} unresolved", flush=True)

    progress()
    if not pending.empty():
        with ThreadPoolExecutor(max_workers=args.workers) as pool:
            jobs = [pool.submit(worker, args, i, deck, names, pending, outbox, stop) for i in range(args.workers)]
            active = len(jobs)
            try:
                while active:
                    row = outbox.get()
                    if row is None:
                        active -= 1
                    elif "board" in row:
                        write_json(results / f"{row['id']:05d}.json", row)
                        count(row)
                    else:
                        write_json(args.session / f"failed-{row['id']:05d}.json", row)
                        failed.append(row["id"])
                        if len(failed) >= 10:
                            stop.set()
                    if totals["complete"] % 50 == 0 or totals["complete"] - before == 1:
                        progress()
                for job in jobs:
                    job.result()
            finally:
                stop.set()
                progress()
    if totals["complete"] != len(cases) or totals["measuredWeight"] != manifest["totalWeight"]:
        raise SystemExit("Incomplete, no percentage published. Resume the same output after checking progress.json.")
    with (root / "openings.csv").open("w", newline="", encoding="utf-8-sig") as output:
        writer = csv.writer(output)
        writer.writerow(["ID", "Hand", "Weight", "Board", "Set order and board", "Board and Winda",
                         "Missing", "Activations", "Resolved moves", "Log"])
        for i in range(len(cases)):
            r = json.loads((results / f"{i:05d}.json").read_text(encoding="utf-8"))
            writer.writerow([i, " / ".join(r["hand"]), r["weight"], r["board"], r["inOrder"], r["followup"],
                             " / ".join(r["missing"]), " > ".join(r["actions"]), " | ".join(r["route"]), r["log"]])
    report = dict(manifest, **totals)
    report["weightedRates"] = {k: totals[k]/totals["measuredWeight"] for k in ("board", "inOrder", "followup")}
    write_json(root / "report.json", report)
    print(json.dumps(report, indent=2))


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    for name in ("data-root", "server", "output"):
        parser.add_argument("--" + name, type=lambda s: Path(s).resolve(), required=True)
    parser.add_argument("--workers", type=int, default=4)
    parser.add_argument("--resume", action="store_true")
    args = parser.parse_args()
    if not 1 <= args.workers <= 8:
        parser.error("Use 1 to 8 workers")
    deck = fixture_deck.read_deck(DECK)
    cases = list(openings(deck["main"]))
    total = sum(w for _, w in cases)
    if (len(cases), total) != (64510, 658008) or total != math.comb(len(deck["main"]), 5):
        raise ValueError("Unexpected Shaddoll2025 deck distribution")
    assets = [(args.server, "ygoserver.dll"), (args.data_root / "script.zip", "script.zip"),
              (args.data_root / "locales/en-US/cards.cdb", "cards.cdb")]
    root = args.output
    root.mkdir(parents=True, exist_ok=args.resume)
    inputs = root / "inputs"
    if not args.resume:
        inputs.mkdir()
        (inputs / "bot").mkdir()
        for name in ("WindBot.exe", "WindBot.exe.config"):
            shutil.copy2(BOT.parent / name, inputs / "bot" / name)
        for name in ("x86", "x64", "Dialogs"):
            shutil.copytree(BOT.parent / name, inputs / "bot" / name)
        for src, filename in assets:
            shutil.copy2(src, inputs / filename)
        native_smoke.write_fixture(inputs / "other.ydk", 89631139)
    if (root / "PAUSE").exists():
        parser.error("Remove the PAUSE marker before resuming")
    manifest = dict(hands=len(cases), totalWeight=total, ordering="YDK stable partition, earliest copies",
                    sha256={p.name: native_smoke.digest(p) for p in
                            [DECK, inputs / "bot/WindBot.exe", Path(__file__), Path(native_smoke.__file__),
                             inputs / "cards.cdb", inputs / "script.zip", inputs / "ygoserver.dll", inputs / "other.ydk"]})
    if args.resume:
        if json.loads((root / "inputs.json").read_text(encoding="utf-8")) != manifest:
            parser.error("Resume requires the same deck, bot, scripts, database and host")
    else:
        write_json(root / "inputs.json", manifest)
    db = sqlite3.connect((inputs / "cards.cdb").as_uri() + "?mode=ro", uri=True)
    try:
        names = {c: db.execute("SELECT name FROM texts WHERE id=?", (c,)).fetchone()[0]
                 for c in set(deck["main"] + deck["extra"])}
    finally:
        db.close()
    args.session = root / f"run-{time.time_ns()}"
    args.session.mkdir()
    with (root / "runner.lock").open("a+b") as lock:
        lock.seek(0)
        msvcrt.locking(lock.fileno(), msvcrt.LK_NBLCK, 1)
        run(args, manifest, deck, names, cases)


if __name__ == "__main__":
    main()
