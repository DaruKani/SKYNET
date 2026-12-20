"""Pair a pinned WindBot checkpoint with one isolated board-policy build."""
import argparse
from collections import Counter
from concurrent.futures import ThreadPoolExecutor, as_completed
from contextlib import closing
import json
from pathlib import Path
import sqlite3
import time

import sky2026_train as m
from sky2026_offline import fresh_orders


def save(path, value):
    m.publish(path, json.dumps(value, indent=2, sort_keys=True).encode())


def panel(db, state, main, args):
    # Original outcomes only stratify the replay panel. Both arms play again.
    buckets = Counter()
    jobs = []
    for seed, deck in db.execute("SELECT seed,deck FROM hands ORDER BY seed"):
        if deck not in m.TRAIN or m.LEVEL[deck] != 3:
            continue
        outcome = m.games(db, seed)[0]["result"]
        if outcome not in ("win", "loss") or buckets[deck, outcome] >= args.per_group:
            continue
        jobs.append(dict(seed=seed, deck=deck, group=outcome))
        buckets[deck, outcome] += 1
    used = {n for n, in db.execute("SELECT DISTINCT seed FROM games")}
    used.update(j["seed"] for j in state["jobs"])
    for path in args.exclude_plan:
        used.update(j["seed"] for j in json.loads(path.read_text(encoding="utf8"))["jobs"])
    count = args.fresh * len(m.LEVELS) if args.fresh_level else args.fresh
    jobs.extend(dict(j, group="fresh") for j in fresh_orders(main, used, count, args.seed)
                if not args.fresh_level or m.LEVEL[j["deck"]] == args.fresh_level)
    return jobs


def summarize(jobs, pairs):
    counters = {}
    for job, (a, b) in zip(jobs, pairs):
        win, trial = a["result"] == "win", b["result"] == "win"
        group = job["group"]
        for label in (group, group + "-LV" + str(m.LEVEL[job["deck"]])):
            counts = counters.setdefault(label, Counter())
            counts.update(pairs=1, prior=int(win), trial=int(trial), gained=int(trial and not win),
                          lost=int(win and not trial), priorOTK=int(a["otk"]), trialOTK=int(b["otk"]),
                          boardTrace=int(bool(b["board"])))
    return counters


def compare(args):
    trial = m.BOT
    try:
        compare_build(args, trial)
    finally:
        m.BOT = trial


def compare_build(args, trial):
    root, out = args.reference.resolve(), args.out.resolve()
    session = root / "Artifacts/Sky2026-CrossTurn"
    m.check(root != m.ROOT and session not in out.parents and out != session, "Use a separate build and output")
    # Only the Sky seat changes. The opposing client stays on the reference build.
    m.BOT = root / "WindBot/bin/Debug/WindBot.exe"
    files, decks, manifest = m.inputs(args.game.resolve())
    files["source"] = root / "WindBot/Game/AI/Decks/SkyStriker2026Executor.cs"
    manifest["hashes"]["source"] = m.host.digest(files["source"])
    out.mkdir(parents=True, exist_ok=True)
    with closing(sqlite3.connect((session / "history.db").as_uri() + "?mode=ro", uri=True)) as db:
        db.execute("BEGIN")
        state = m.read_state(db)
        m.check(manifest == state["manifest"], "Reference inputs changed")
        if (out / "plan.json").exists():
            plan = json.loads((out / "plan.json").read_text())
            m.check(plan["manifest"] == manifest and plan["cycle"] == args.cycle, "Different reference")
        else:
            m.check(args.arm == "prior" and state["leader"] == args.cycle, "Freeze the leader first")
            plan = dict(manifest=manifest, cycle=args.cycle, rules=state["leaderHash"],
                        jobs=panel(db, state, decks[m.NAME][0], args))
            save(out / "plan.json", plan)
    (out / "cache").mkdir(exist_ok=True)
    for key in ("db", "script"):
        cache = out / "cache" / files[key].name
        if not cache.exists():
            cache.hardlink_to(session / "cache" / files[key].name)
        m.check(m.host.digest(cache) == manifest["hashes"][key], "Cache mismatch")
    model = out / "rules.txt"
    m.publish(model, (m.folder(session, args.cycle) / "rules.txt").read_bytes())
    m.check(m.host.digest(model) == plan["rules"], "Rule hash mismatch")
    jobs = plan["jobs"]
    m.check(jobs and len({j["seed"] for j in jobs}) == len(jobs) and all(
        j["group"] in ("win", "loss", "fresh") and
        j["deck"] in (m.TEST if j["group"] == "fresh" else m.TRAIN) for j in jobs), "Invalid panel")
    bot = m.BOT if args.arm == "prior" else trial
    source = files["source"] if args.arm == "prior" else m.SOURCE
    fingerprint = dict(bot=m.host.digest(bot), source=m.host.digest(source), plan=m.host.digest(out / "plan.json"))
    save(out / args.arm / "build.json", fingerprint)

    def play(job):
        path = out / args.arm / (str(job["seed"]) + ".json")
        if not path.exists():
            start = time.monotonic()
            audit = []
            row = m.play(files, decks, out, job["seed"], job["deck"], "wind26", model, plan["rules"],
                         bot=bot, board_trace=audit)
            row.update(job=job, board=audit, seconds=round(time.monotonic() - start, 3))
            save(path, row)
        return read(args.arm, job)

    def read(arm, job):
        row = json.loads((out / arm / (str(job["seed"]) + ".json")).read_text())
        m.check(row["job"] == job and row["version"] == plan["rules"], "Foreign receipt")
        return row

    errors = []
    with ThreadPoolExecutor(max_workers=args.workers) as pool:
        tasks = {pool.submit(play, job): job for job in jobs}
        for i, future in enumerate(as_completed(tasks), 1):
            try:
                future.result()
            except Exception as exc:
                errors.append((tasks[future]["seed"], str(exc)))
            if i % 20 == 0:
                print(i, "/", len(jobs), "invalid", len(errors), flush=True)
    m.check(not errors, f"Invalid rooms. Repeat the same arm to retry {errors[:5]}")
    m.check(all(m.host.digest(f) == manifest["hashes"][k] for k, f in files.items()) and
            m.host.digest(bot) == fingerprint["bot"] and m.host.digest(source) == fingerprint["source"],
            "Runtime changed")
    save(out / args.arm / "complete.json", fingerprint)
    if args.arm == "trial":
        m.check(json.loads((out / "prior/complete.json").read_text())["plan"] == fingerprint["plan"],
                "Run the reference arm first")
        pairs = [(read("prior", job), read("trial", job)) for job in jobs]
        summary = summarize(jobs, pairs)
        save(out / "comparison.json", summary)
        print(json.dumps(summary))


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("arm", choices=["prior", "trial"])
    parser.add_argument("--reference", type=Path, required=True)
    parser.add_argument("--out", type=Path, required=True)
    parser.add_argument("--game", type=Path, default=Path("D:/Games/MDPro4"))
    parser.add_argument("--cycle", type=int, default=52)
    parser.add_argument("--workers", type=int, default=6)
    parser.add_argument("--per-group", type=int, default=3)
    parser.add_argument("--fresh", type=int, default=50)
    parser.add_argument("--fresh-level", type=int, choices=m.LEVELS)
    parser.add_argument("--seed", type=int, default=1872000011)
    parser.add_argument("--exclude-plan", type=Path, action="append", default=[])
    args = parser.parse_args()
    m.check(1 <= args.workers <= 10 and 0 <= args.per_group <= 20 and 10 <= args.fresh <= 500 and
            args.fresh % 10 == 0 and 1 <= args.seed < 2000000000, "Invalid panel size or seed")
    compare(args)
