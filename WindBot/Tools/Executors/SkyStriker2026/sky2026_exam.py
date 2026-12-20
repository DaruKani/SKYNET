"""Frozen native SkyStriker2026 exam. No side deck, fixed openings or training."""
import argparse
from collections import Counter
from concurrent.futures import ThreadPoolExecutor
import hashlib
import html
import json
import os
from pathlib import Path
import random
import re
import shutil
from types import SimpleNamespace

from sky2026_train import BOT, NAME, LEVEL, TRAIN, TEST, TRAINING_DECK, deck, host, check

GATES = ["MokeyMokey", "MokeyMokeyKing", "Dragunity"]
LV3 = [name for name, level in LEVEL.items() if level == 3]
ROSTER = {**TRAIN, **TEST}
RNG = random.SystemRandom()


def sha(path):
    with path.open("rb") as f:
        return hashlib.file_digest(f, "sha256").hexdigest()


def grade(text, outcome, deck_name):
    turns = list(re.finditer(r"turn start=(\d+) player=([01])", text))
    check(turns and [int(t[1]) for t in turns] == list(range(1, len(turns) + 1)), "Missing turn")
    opening = re.search(r"turn state=1 enemyLP=8000 hand=([\d,]+)", text)
    check(opening and len(opening[1].split(",")) == 5, "Missing own opening")
    hand = opening[1].split(",")
    check(not (Counter(hand) - Counter(deck(NAME)[0])), "Unexpected opening card")
    check("embedded rules=" in text and "SKY26_BEGIN" not in text, "Expected ordinary Alter bot")
    first_attack = 3 if turns[0][2] == "0" else 2
    last = text[turns[-1].start():]
    lp = re.search(r"turn state=\d+ enemyLP=(\d+)", last)
    check(lp is not None, "Missing LP snapshot")
    won = outcome == "win"
    lethal = won and turns[-1][2] == "0" and "(1 got damage , LifePoint left = 0)" in last
    otk = lethal and int(lp[1]) >= 8000
    passed = (lethal and len(turns) == first_attack if deck_name in GATES[:2]
              else otk if deck_name == "Dragunity" else won)
    return dict(hand=hand, firstAttackTurn=first_attack, turns=len(turns),
                lastPlayer=int(turns[-1][2]), lastStartLP=int(lp[1]), otk=otk,
                won=won, passed=passed)


def duel(cfg, target, index):
    path = cfg.out / target / f"{index:02}"
    path.mkdir(parents=True)
    (path / "inputs").mkdir()
    for name in ("cards.cdb", "script.zip"):
        os.link(cfg.out / "inputs" / name, path / "inputs" / name)
    paths = []
    for label, name in (("sky", NAME), ("other", ROSTER[target])):
        main, extra = deck(name)
        RNG.shuffle(main)
        p = path / (label + ".ydk")
        p.write_text("\n".join(["#main", *main, "#extra", *extra, "!side", ""]), encoding="ascii")
        paths.append(p)
    args = SimpleNamespace(server=cfg.server, timeout=150, private_cached_inputs=True,
                           bot_exe=BOT, opponent_exe=BOT, policy=NAME, opponent_policy=target,
                           policy_seed=RNG.randrange(1, 2_000_000_000), train=False,
                           policy_group="alter-exam", agent=None, opponent_agent=None,
                           shadow=False, model=None, explain=False, shuffle=True)
    # The harness alternates seating. Hand= is the RPS throw, not a deck order.
    number = 1 + (index - 1) % 2
    rec = host.run_duel(args, path, number, *paths)
    log = path / f"duel-{number:02}/client-{number-1}.log"
    row = dict(game=index, opponent=target, log=log.relative_to(cfg.out).as_posix(),
               match=rec["matchId"], result=rec.get("result"), status=rec["status"])
    try:
        check(rec["status"] == "passed" and not rec["noShuffle"] and not rec["forcedCleanup"],
              rec.get("error", "Invalid room"))
        text = log.read_text(encoding="utf8", errors="replace")
        check("live Lua archives=" in text and "MSG_RETRY" not in text, "Missing scripts or retry")
        row.update(grade(text, rec["result"], target))
    except ValueError as error:
        row.update(passed=False, status="invalid", error=str(error))
    (path / "check.json").write_text(json.dumps(row, indent=2), encoding="utf8")
    print(target, index, row["status"], row.get("result"), "T", row.get("turns"),
          "PASS" if row.get("passed") else "FAIL", row.get("error", ""), flush=True)
    return row


def report(cfg, summary):
    (cfg.out / "exam.json").write_text(json.dumps(summary, indent=2), encoding="utf8")
    rows = []
    for stage in summary["stages"]:
        for g in stage["games"]:
            rows.append("<tr><td>{}</td><td><a href='{}'>#{}</a></td><td>{}</td><td>{}</td>"
                        "<td>{}</td><td>{}</td><td>{}</td><td>{}</td></tr>".format(
                            html.escape(stage["target"]), html.escape(g["log"]), g["game"],
                            g.get("firstAttackTurn", "?"), g.get("turns", "?"), g.get("lastStartLP", "?"),
                            g.get("result"), "PASS" if g["passed"] else "FAIL",
                            ", ".join(g.get("hand", []))))
    doc = """<!doctype html><meta charset="utf-8"><title>Sky Striker Alter</title>
<style>body{font:16px system-ui;background:#0d1b30;color:#e2ebfa;padding:3vw}td,th{padding:9px;
text-align:left;border-bottom:1px solid #3a4864}a,b{color:#7ee9da}</style>
<h1>Sky Striker Alter · shuffled native exam</h1>"""
    doc += "<p>" + " · ".join(f"{s['target']} <b>{s['hits']}/{cfg.games}</b> {s['verdict']}"
                              for s in summary["stages"]) + "</p>"
    doc += "<p>Both Mokey decks require lethal on the first attack turn. Dragunity requires lethal from 8000+ LP in one turn. LV3 uses wins per deck. Later stages require earlier passes.</p>"
    doc += "<table><tr><th>Deck</th><th>Log</th><th>First attack turn</th><th>End turn</th><th>LP at start of last turn</th><th>Result</th><th>Gate</th><th>Opening five</th></tr>"
    (cfg.out / "index.html").write_text(doc + "".join(rows) + "</table>", encoding="utf8")


def main():
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument("--out", required=True, type=Path)
    p.add_argument("--game", required=True, type=Path)
    p.add_argument("--data", required=True, type=Path)
    p.add_argument("--games", type=int, default=20)
    p.add_argument("--workers", type=int, default=3)
    cfg = p.parse_args()
    check(cfg.games >= 4 and cfg.games % 4 == 0 and 1 <= cfg.workers <= 4, "Bad sample or worker count")
    cfg.out = cfg.out.resolve()
    cfg.server = cfg.game.resolve() / "MDPro4_Data/Plugins/x86_64/ygoserver.dll"
    check(cfg.server.is_file() and BOT.is_file(), "Missing server or Debug binary")
    source = cfg.game / "Deck" / TRAINING_DECK.name
    sections = source.read_text(encoding="utf-8-sig").split("#main")[1].split("!side")[0].split("#extra")
    check([s.split() for s in sections] == list(deck(NAME)), "Main or Extra differs from owner's list")
    check(not cfg.out.exists(), "Use a new exam path")
    inputs = cfg.out / "inputs"
    inputs.mkdir(parents=True)
    for name in ("cards.cdb", "script.zip"):
        shutil.copyfile(cfg.data / name, inputs / name)
    os.environ["SKYSTRIKER_SCRIPT_ZIP"] = str(inputs / "script.zip")
    os.environ["SKYSTRIKER_LIVE_LUA"] = "1"
    summary = dict(bot=sha(BOT), deck=sha(TRAINING_DECK), server=sha(cfg.server),
                   scripts=sha(inputs / "script.zip"), db=sha(inputs / "cards.cdb"),
                   noShuffle=False, training=False, planned=GATES + LV3, games=cfg.games, stages=[])
    report(cfg, summary)
    with ThreadPoolExecutor(max_workers=cfg.workers) as pool:
        for target in GATES + LV3:
            check(sha(BOT) == summary["bot"] and sha(TRAINING_DECK) == summary["deck"], "Build changed")
            games = list(pool.map(lambda i: duel(cfg, target, i), range(1, cfg.games + 1)))
            hits = sum(g["passed"] for g in games)
            valid = all(g["status"] == "passed" for g in games)
            check(sha(BOT) == summary["bot"] and sha(TRAINING_DECK) == summary["deck"], "Build changed")
            minimum = cfg.games if target in GATES else 3 * cfg.games // 4
            verdict = "INVALID" if not valid else "PASS" if hits >= minimum else "FAIL"
            summary["stages"].append(dict(target=target, games=games, hits=hits, minimum=minimum, verdict=verdict))
            report(cfg, summary)
            print(target, hits, "/", cfg.games, verdict, flush=True)
            if not valid or (target in GATES and verdict != "PASS"):
                return 2 if not valid else 1
    return int(any(s["verdict"] != "PASS" for s in summary["stages"]))


if __name__ == "__main__":
    raise SystemExit(main())
