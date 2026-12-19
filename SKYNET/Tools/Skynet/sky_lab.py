"""Paired Sky Striker trials. See SKYNET/README.md for the Windows commands."""
import argparse
from collections import Counter
from concurrent.futures import ThreadPoolExecutor
from contextlib import closing
import csv
import hashlib
import json
import math
from pathlib import Path
import random
import re
import shutil
import sqlite3
import tempfile
from types import SimpleNamespace
import uuid

import native_smoke as host

ROOT = Path(__file__).resolve().parents[3]
FORMAT = "sky-pair-v1"
POLICY = "skynet-policy-v9"
SOURCE = "heuristic-v1"
# Never partition individual games from the same encounter across both stages.
TRAIN = {"MokeyMokey": "MokeyMokey", "Burn": "Burn", "OldSchool": "OldSchool",
         "Rank V": "Rank5", "Level VIII": "Level8", "TimeThief": "Timethief",
         "PureWinds": "PureWinds", "Monarch506": "Monarch506"}
HOLDOUT = {"Frog": "Frog", "Horus": "Horus", "Dragunity": "Dragunity", "HeroBeat1103": "HeroBeat1103"}
FIELDS = ("lp", "enemy_lp", "hand", "bodies", "back", "blockers", "enemy_back", "spells", "responses")


def require(ok, reason):
    if not ok:
        raise ValueError(reason)


def digest(text):
    return hashlib.sha256(text.encode()).hexdigest()


def write_new(path, obj):
    path.parent.mkdir(parents=True, exist_ok=True)
    require(not path.exists(), f"Refusing to replace {path}")
    temp = path.with_name(path.name + "." + uuid.uuid4().hex + ".tmp")
    temp.write_text(json.dumps(obj, sort_keys=True, indent=2, allow_nan=False) + "\n", encoding="utf8")
    # Same-volume link publishes a complete record and fails if another writer won.
    try:
        path.hardlink_to(temp)
    finally:
        temp.unlink()


def load(path):
    require(0 < path.stat().st_size <= 1048576, f"Invalid file size: {path}")
    return json.loads(path.read_text(encoding="utf8"))


def deck(path):
    body = path.read_text(encoding="utf-8-sig").split("#main", 1)[1].split("!side", 1)[0]
    main, extra = [part.split() for part in body.split("#extra", 1)]
    require(40 <= len(main) <= 60 and len(extra) <= 15 and
            all(re.fullmatch("[0-9]{1,9}", x) for x in main + extra), f"Bad deck: {path}")
    return main, extra, digest(",".join(sorted(main + extra)))


def snapshot(text):
    parts = list(map(int, text.split(",")))
    require(len(parts) == len(FIELDS), "Incomplete public state")
    return dict(zip(FIELDS, parts))


def parse(log, receipt, mode, version, schema=FORMAT):
    require(receipt["status"] == "passed" and receipt["targetSeat"] == 1 and not receipt["forcedCleanup"]
            and receipt["exitCodes"] == [0, 0] and receipt["serverExitCode"] == 0, "Incomplete duel")
    require(log.count("SKYNET_END") == 1 and log.count("SKYNET_RESULT") == 1, "Missing terminal outcome")
    tags = {}
    for label, rest in re.findall(r"SKYLAB_(BEGIN|CHOICE|END) ([^\r\n]+)", log):
        require(label not in tags, "Duplicate lab marker")
        tags[label] = rest.split()
    require(tags.get("BEGIN") == [schema, POLICY, version, mode] and "END" in tags, "Check SKYNET build or model")
    result, turn, end = tags["END"]
    require({"0": "win", "1": "loss", "2": "draw"}[result] == receipt["result"], "Result disagreement")
    row = dict(match=receipt["matchId"], result=receipt["result"], turn=int(turn), end=snapshot(end),
               mode=mode, model=version, choice=None)
    if "CHOICE" in tags:
        a, b, ctx, top, alt, pick, start, public = tags["CHOICE"]
        row["choice"] = dict(a=a, b=b, ctx=ctx, top=float(top), alt=float(alt),
                             start=snapshot(start), public=public, pick=int(pick))
    return row


def one_pair(args, out, meta, index, key, hero, opponent, model, routes=None):
    evaluating = model is not None
    seed = meta['orderSeed'] + index * 2
    group = meta["groups"][key]
    pair = dict(format=meta["format"], policy=POLICY, source=SOURCE, deck=hero[2], group=group,
                opponent=key, index=index, seed=seed, run=meta["run"], stage=meta["stage"], games=[])
    with tempfile.TemporaryDirectory(prefix="room-", dir=out) as private:
        room = Path(private)
        inputs = room / "inputs"
        inputs.mkdir()
        for name in ("script.zip", "cards.cdb"):
            shutil.copy2(out / "inputs" / name, inputs / name)
        paths = []
        for side, (main, extra, _) in enumerate((hero, opponent)):
            order = main.copy()
            random.Random(seed + side).shuffle(order)
            path = inputs / f"{side}.ydk"
            path.write_text("\n".join(["#main", *order, "#extra", *extra, "!side", ""]), encoding="utf8")
            paths.append(path)
        pair["orders"] = [host.digest(path) for path in paths]
        limit = 2 if evaluating or not routes else args.budget + 1
        for arm in range(limit):
            if not routes:
                mode = "measure" if evaluating else ("reference", "alternative")[arm]
            else:
                mode = "route" if evaluating or not arm else routes.next_trial(pair["games"])
                if mode is None:
                    break
            version = model["version"] if evaluating and arm else SOURCE
            cfg = SimpleNamespace(server=args.server, timeout=120, bot_exe=args.skynet, opponent_exe=args.windbot,
                                  policy="SKYNET", opponent_policy=key, policy_seed=seed - 2 * arm,
                                  policy_group=group, agent="skynet", opponent_agent=None,
                                  train=False, model=None, shadow=False, explain=False,
                                  sky_lab=mode, sky_model=args.model if evaluating and arm else None)
            number = 2 + 2 * arm
            receipt = host.run_duel(cfg, room, number, *paths)
            path = room / f"duel-{number:02d}" / "client-1.log"
            log = path.read_text(encoding="utf8", errors="replace") if path.exists() else ""
            try:
                if routes:
                    pair["games"].append(routes.parse(log, receipt, mode, version))
                else:
                    pair["games"].append(parse(log, receipt, mode, version))
            except (ValueError, KeyError) as error:
                write_new(out / "rejected" / f"{index}-{arm}.json",
                          {"error": str(error), "receipt": receipt, "last": log[-1500:]})
                raise ValueError(f"Rejected {index}/{arm}. See {out / 'rejected'}") from error
    pair["id"] = digest("|".join([meta["run"], group, *pair["orders"]]))
    write_new(out / "pairs" / (pair["id"] + ".json"), pair)
    return pair


def run_rooms(args, out, model=None, routes=None):
    evaluating = model is not None
    pool = HOLDOUT if evaluating else TRAIN
    count = args.eval_rounds if evaluating else args.rounds
    stage = "evaluation" if evaluating else "collection"
    out.mkdir(parents=True, exist_ok=False)
    (out / "inputs").mkdir()
    sources = {"server": args.server, "skynet": args.skynet, "windbot": args.windbot,
               "cards.cdb": args.data / "locales/en-US/cards.cdb", "script.zip": args.data / "script.zip"}
    for name in ("script.zip", "cards.cdb"):
        shutil.copy2(sources[name], out / "inputs" / name)
    hero = deck(args.deck)
    opponents = {k: deck(args.opponents / f"AI_{v}.ydk") for k, v in {**TRAIN, **HOLDOUT}.items()}
    groups = {k: digest(hero[2] + ":" + d[2]) for k, d in opponents.items()}
    require(len(set(groups.values())) == len(groups), "Encounter overlap between cohorts")
    meta = dict(format=routes.FORMAT if routes else FORMAT, policy=POLICY, source=SOURCE, stage=stage, run=uuid.uuid4().hex,
                deck=hero[2], groups=groups, rounds=count, orderSeed=args.order_seed + (10000000 if evaluating else 0), coreSeed=None,
                hashes={k: host.digest(v) for k, v in sources.items()})
    if routes:
        meta["budget"] = 0 if evaluating else args.budget
    if evaluating:
        require(model["deck"] == hero[2] and set(model["trainedGroups"]).isdisjoint(groups[k] for k in pool),
                "Training and evaluation cohort overlap or deck mismatch")
        require(model["trainedGroups"] and set(model["trainedGroups"]) <= {groups[k] for k in TRAIN},
                "Unknown training groups")
        require(model["hashes"] == meta["hashes"], "Build or duel inputs changed since collection")
        meta["candidate"] = model["version"]
    write_new(out / "manifest.json", meta)
    tasks = [(i, k) for i, k in enumerate(list(pool) * count, 1)]
    print(stage, len(tasks), "pairs", out, flush=True)

    def worker(task):
        i, k = task
        return one_pair(args, out, meta, i, k, hero, opponents[k], model, routes)

    results = []
    with ThreadPoolExecutor(max_workers=args.workers) as threads:
        for pair in threads.map(worker, tasks):
            results.append(pair)
            if len(results) % 8 == 0 or len(results) == len(tasks):
                print(stage, len(results), "/", len(tasks), flush=True)
    return results


def validate_fingerprint(value):
    require(isinstance(value, str) and re.fullmatch("[0-9a-f]{64}", value), "Invalid fingerprint")


def validate_state(state):
    require(isinstance(state, dict) and set(state) == set(FIELDS), "Unknown snapshot schema")
    for k, v in state.items():
        require(type(v) is int and 0 <= v <= (10000000 if k.endswith("lp") else 4096),
                f"Invalid measurement {k}")


def validate_game(row, mode, version):
    require(row["mode"] == mode and row["model"] == version and row["result"] in ("win", "loss", "draw")
            and type(row["turn"]) is int and 1 <= row["turn"] <= 10000, "Invalid completed game")
    require(str(uuid.UUID(row["match"])) == row["match"], "Invalid match ID")
    validate_state(row["end"])
    c = row["choice"]
    if c is None:
        return
    require(row["turn"] >= 2 and type(c["pick"]) is int and c["pick"] in (0, 1), "Invalid decision")
    if mode != "measure":
        require(c["pick"] == int(mode == "alternative"), "Wrong intervention")
    validate_state(c["start"])
    validate_fingerprint(c["public"])
    for key in ("a", "b"):
        require(re.fullmatch(r"Battle|(?:Activate|Summon|SpSummon|SpellSet)\.[1-9]\d{0,8}\.-?\d{1,10}", c[key]),
                "Invalid offer")
    require(c["a"] != c["b"] and re.fullmatch(
        r"(wall|body|clear)\.(bare|back)\.(raye|link|other)\.(three|low)\.(quiet|reply)", c["ctx"]),
        "Invalid action context")
    require(all(type(c[k]) in (int, float) and math.isfinite(c[k]) for k in ("top", "alt")) and
            10 <= c["alt"] <= c["top"] <= 1000 and c["top"] - c["alt"] <= 35, "Invalid rank data")


def checked_pairs(folder, routes=None):
    m = load(folder / "manifest.json")
    require((m["format"], m["policy"], m["source"], m["stage"]) == (routes.FORMAT if routes else FORMAT, POLICY, SOURCE, "collection"),
            "Only fresh SkyLab collection runs can train")
    validate_fingerprint(m["deck"])
    require(set(m["groups"]) == set(TRAIN) | set(HOLDOUT) and
            len(set(m["groups"].values())) == len(m["groups"]), "Missing or overlapping cohorts")
    for value in m["groups"].values():
        validate_fingerprint(value)
    require(type(m["rounds"]) is int and 1 <= m["rounds"] <= 1000, "Invalid rounds")
    seen, matches, orders = set(), set(), set()
    pairs = []
    for path in sorted((folder / "pairs").glob("*.json")):
        p = load(path)
        require(all(p[k] == m[k] for k in ("format", "source", "policy", "deck", "stage", "run")),
                "Mixed source run or policy")
        idx = p["index"]
        require(type(idx) is int and 1 <= idx <= len(TRAIN) * m["rounds"] and idx not in seen,
                "Repeated or invalid pair")
        key = list(TRAIN)[(idx - 1) % len(TRAIN)]
        require(p["opponent"] == key and p["group"] == m["groups"][key] and p["seed"] == m["orderSeed"] + 2 * idx,
                "Holdout or encounter mismatch")
        require(len(p["orders"]) == 2 and tuple(p["orders"]) not in orders, "Duplicate orders")
        for h in p["orders"]:
            validate_fingerprint(h)
        require(path.stem == p["id"] == digest("|".join([m["run"], p["group"], *p["orders"]])),
                "Bad pair identity")
        seen.add(idx)
        orders.add(tuple(p["orders"]))
        if routes:
            routes.validate_trials(p["games"], m["budget"])
        else:
            require(len(p["games"]) == 2, "Unpaired game")
            for row, mode in zip(p["games"], ("reference", "alternative")):
                validate_game(row, mode, SOURCE)
        for row in p["games"]:
            require(row["match"] not in matches, "Repeated match")
            matches.add(row["match"])
        pairs.append(p)
    require(len(seen) == len(TRAIN) * m["rounds"], "Incomplete collection. Do not train on a partial run.")
    return m, sorted(pairs, key=lambda p: p["index"])


def matched(p):
    a, b = (g["choice"] for g in p["games"])
    if a is None or b is None:
        return False
    return all(a[k] == b[k] for k in ("a", "b", "ctx", "top", "alt", "public", "start"))


def utility(game):
    # Only completed, verified pairs get here. Interruption counts are diagnostic.
    start, end = game["choice"]["start"], game["end"]
    def clip(x):
        return max(-1., min(1., x))
    finish = {"win": 1., "draw": 0., "loss": -1.}[game["result"]]
    lethal = game["result"] == "win" and game["turn"] == 2 and end["enemy_lp"] == 0
    pressure = clip((start["enemy_lp"] - end["enemy_lp"]) / 8000)
    removal = clip((start["blockers"] - end["blockers"]) / 3)
    survival = clip((end["lp"] - start["lp"]) / 8000)
    reserve = clip(sum(end[k] - start[k] for k in ("hand", "bodies", "back")) / 5)
    return finish + .65 * lethal + .45 * pressure + .18 * removal + .15 * survival + .12 * reserve


def vector(c):
    v = {}
    for action, sign in ((c["a"], -1), (c["b"], 1)):
        v[action] = sign
        for context in c["ctx"].split("."):
            v[action + ":" + context] = sign
    return v


def fit(pairs):
    # Ridge regression on paired utility differences. Avoid learning from
    # one-off card contexts. Features never include opponent or encounter IDs.
    data = [(vector(p["games"][0]["choice"]), utility(p["games"][1]) - utility(p["games"][0]))
            for p in pairs if matched(p)]
    require(len(data) >= 8, "Need at least eight matched interventions. Increase --rounds.")
    counts = Counter(key for x, _ in data for key in x)
    w = {k: 0. for k in sorted(counts) if counts[k] >= 3}
    require(w, "No repeated features. Increase --rounds.")
    for _ in range(300):
        gradient = {k: 6.0 * w[k] for k in w}
        for x, y in data:
            error = sum(w.get(k, 0.) * sign for k, sign in x.items()) - y
            for k, sign in x.items():
                if k in w:
                    gradient[k] += sign * error
        step = 1.0 / (6.0 + 12 * max(counts.values()))
        for k in w:
            w[k] -= step * gradient[k]
    return {k: max(-2000, min(2000, round(1000 * v))) for k, v in w.items()}, counts


def identity(model):
    raw = "|".join([FORMAT, POLICY, SOURCE, model["deck"]] +
                   [f"{k}={v}" for k, v in sorted(model["weights"].items())])
    return digest(raw)


def train(folder, path):
    require(path.suffix == ".json" and not path.exists(), "Use a new .json candidate path")
    m, pairs = checked_pairs(folder)
    weights, counts = fit(pairs)
    selected = [p for p in pairs if matched(p)]
    model = dict(format=FORMAT, policy=POLICY, source=SOURCE, deck=m["deck"], weights=weights,
                 trainedGroups=sorted({p["group"] for p in selected}), run=m["run"],
                 matched=len(selected), pairs=len(pairs), hashes=m["hashes"])
    model["version"] = identity(model)
    write_decisions(folder, selected, path.with_suffix(".decisions.csv"))
    write_new(path, model)
    evidence = []
    for p in selected:
        a, b = p["games"]
        c = a["choice"]
        evidence.append(dict(opponent=p["opponent"], index=p["index"], baseline=c["a"], alternative=c["b"],
                             context=c["ctx"], reference_result=a["result"], alternative_result=b["result"],
                             baseline_lp=a["end"]["enemy_lp"], alternative_lp=b["end"]["enemy_lp"],
                             delta=round(utility(b) - utility(a), 4)))
    table(path.with_suffix(".evidence.csv"), evidence)
    table(path.with_suffix(".weights.csv"), [dict(feature=k, observations=counts[k], weight=v / 1000)
                                           for k, v in sorted(weights.items(), key=lambda kv: -abs(kv[1]))])
    print("Candidate", path, "matched", len(selected), "of", len(pairs), "weights", len(weights), flush=True)
    return model


def table(path, rows):
    with path.open("x", encoding="utf-8-sig", newline="") as f:
        writer = csv.DictWriter(f, fieldnames=list(rows[0]))
        writer.writeheader()
        writer.writerows(rows)


def write_decisions(folder, pairs, output):
    """Expand action keys and show observed changes, including losses after a good turn two."""
    db = folder / "inputs" / "cards.cdb"
    require(host.digest(db) == load(folder / "manifest.json")["hashes"]["cards.cdb"], "Card DB changed")
    with closing(sqlite3.connect(db.resolve().as_uri() + "?mode=ro", uri=True)) as con:
        def describe(action):
            if action == "Battle":
                return "Battle"
            kind, card, prompt = action.split(".")
            found = con.execute("SELECT name FROM texts WHERE id = ?", (int(card),)).fetchone()
            return f"{kind} {found[0] if found else card} ({prompt})"

        rows = []
        for p in sorted(pairs, key=lambda item: item["index"]):
            if not matched(p):
                continue
            a, b = p["games"]
            c = b["choice"]
            row = dict(index=p["index"], opponent=p["opponent"], changed=bool(c["pick"]),
                       baseline=describe(c["a"]), tested=describe(c["b"] if c["pick"] else c["a"]),
                       context=c["ctx"], delta=round(utility(b) - utility(a), 4))
            for key, game in (("base", a), ("test", b)):
                end = game["end"]
                row.update({key + "_result": game["result"], key + "_turn": game["turn"],
                            key + "_damage_net": c["start"]["enemy_lp"] - end["enemy_lp"],
                            key + "_monsters_left_enemy": end["blockers"], key + "_hand": end["hand"],
                            key + "_field": end["bodies"] + end["back"], key + "_responses": end["responses"]})
            rows.append(row)
        if rows:
            table(output, rows)


def evaluate(args, out):
    m = load(args.model)
    require((m["format"], m["policy"], m["source"]) == (FORMAT, POLICY, SOURCE)
            and m["version"] == identity(m), "Invalid candidate identity")
    pairs = run_rooms(args, out, m)
    rows = []
    for p in pairs:
        a, b = p["games"]
        validate_game(a, "measure", SOURCE)
        validate_game(b, "measure", m["version"])
        require(not a["choice"] or not a["choice"]["pick"], "Reference changed")
        rows.append(dict(opponent=p["opponent"], index=p["index"], matched=matched(p),
                         changed=bool(b["choice"] and b["choice"]["pick"]), baseline=a["result"],
                         candidate=b["result"], baseline_turn=a["turn"], candidate_turn=b["turn"],
                         baseline_lp=a["end"]["enemy_lp"], candidate_lp=b["end"]["enemy_lp"],
                         delta=round(utility(b) - utility(a), 4) if matched(p) else ""))
    metrics = {"version": m["version"], "pairs": len(pairs), "matched": sum(r["matched"] for r in rows),
               "changed": sum(r["changed"] for r in rows), "promoted": False}
    for i, label in enumerate(("baseline", "candidate")):
        g = [p["games"][i] for p in pairs]
        metrics[label] = dict(wins=sum(r["result"] == "win" for r in g),
                              losses=sum(r["result"] == "loss" for r in g),
                              draws=sum(r["result"] == "draw" for r in g),
                              turn_two=sum(r["turn"] == 2 and r["result"] == "win" and
                                           r["end"]["enemy_lp"] == 0 for r in g))
    compared = [r["delta"] for r in rows if r["matched"] and r["changed"]]
    metrics["changedMatched"] = dict(better=sum(d > 0 for d in compared),
                                      equal=compared.count(0), worse=sum(d < 0 for d in compared))
    write_decisions(out, pairs, out / "decisions.csv")
    write_new(out / "summary.json", metrics)
    table(out / "games.csv", rows)
    print(json.dumps(metrics, indent=2))


def audit(old_path, new_path, out):
    """Compare legacy terminal receipts for diagnosis only. Never create trial data."""
    def read_report(path):
        result = {}
        doc = json.loads(path.read_text(encoding="utf-8-sig"))
        for g in doc["games"]:
            key = (g["key"], g["round"], g["seed"])
            require(key not in result and g["duel"]["status"] == "passed" and g["terminal"] and
                    g["end"] in ("W", "L", "D") and not g["notes"], "Duplicate or invalid historical game")
            result[key] = g
        return result
    old, new = read_report(old_path), read_report(new_path)
    require(old and old.keys() == new.keys(), "Reports need matching opponents, rounds and order seeds")
    rows = []
    for key in sorted(old):
        a, b = old[key], new[key]
        require(a["duel"]["matchId"] != b["duel"]["matchId"], "Duplicate historical duel")
        rows.append(dict(opponent=key[0], round=key[1], seed=key[2], before=a["result"], after=b["result"],
                         before_otk=a["otk"], after_otk=b["otk"], before_attacks=a["attacks"],
                         after_attacks=b["attacks"], before_damage=a["damage"], after_damage=b["damage"]))
    summary = {"diagnosticOnly": True, "pairs": len(rows),
               "recovered": sum(r["before"] == "loss" and r["after"] == "win" for r in rows),
               "regressed": sum(r["before"] == "win" and r["after"] == "loss" for r in rows)}
    for k in ("before", "after"):
        summary[k] = dict(wins=sum(r[k] == "win" for r in rows), turn_two=sum(r[k + "_otk"] for r in rows),
                          no_attack=sum(r[k + "_attacks"] == 0 for r in rows),
                          no_damage=sum(not r[k + "_damage"] for r in rows))
    out.mkdir(parents=True, exist_ok=False)
    write_new(out / "summary.json", summary)
    table(out / "historical.csv", rows)
    print(json.dumps(summary, indent=2))

def main(routes=None):
    parser = argparse.ArgumentParser(description=routes.__doc__ if routes else __doc__)
    if routes:
        parser.add_argument("--budget", type=int, choices=range(1, 13), default=4)
        parser.add_argument("--teacher", type=Path)
        parser.add_argument("--include", type=Path, action="append", default=[])
    parser.add_argument("command", choices=["collect", "train", "evaluate", "run", "audit"] + (["replay"] if routes else []))
    parser.add_argument("--output", type=Path, required=True)
    parser.add_argument("--collection", type=Path)
    parser.add_argument("--model", type=Path)
    parser.add_argument("--old", type=Path)
    parser.add_argument("--new", type=Path)
    parser.add_argument("--rounds", type=int, default=10)
    parser.add_argument("--eval-rounds", type=int, default=5)
    parser.add_argument("--workers", type=int, default=6)
    parser.add_argument("--order-seed", type=int, default=4192026)
    parser.add_argument("--skynet", type=Path, default=ROOT / "SKYNET/bin/Release/SKYNET.exe")
    parser.add_argument("--windbot", type=Path, default=ROOT / "WindBot/bin/Debug/WindBot.exe")
    parser.add_argument("--opponents", type=Path, default=ROOT / "WindBot/Decks")
    parser.add_argument("--deck", type=Path, default=ROOT / "WindBot/Decks/AI_SkyStriker2026.ydk")
    parser.add_argument("--data", type=Path, default=Path("D:/Games/MDPro4/Data"))
    parser.add_argument("--server", type=Path, default=Path("D:/Games/MDPro4/MDPro4_Data/Plugins/x86_64/ygoserver.dll"))
    args = parser.parse_args()
    require(1 <= args.workers <= 12 and 1 <= args.rounds <= 1000 and 1 <= args.eval_rounds <= 1000
            and 1 <= args.order_seed < 2000000000, "Check worker, round and seed bounds")
    for name, value in vars(args).items():
        if isinstance(value, Path):
            setattr(args, name, value.resolve())
    out = args.output
    if args.command == "replay":
        require(args.model and args.collection, "Pass --model and --collection")
        routes.replay(args, out)
    elif args.command == "audit":
        require(args.old and args.new, "Pass --old and --new report.json files")
        audit(args.old, args.new, out)
    elif args.command == "collect":
        run_rooms(args, out, routes=routes)
    elif args.command == "train":
        require(args.collection, "Pass --collection directory")
        if routes:
            routes.train(args.collection, out, args.include, args.teacher)
        else:
            train(args.collection, out)
    elif args.command == "evaluate":
        require(args.model, "Pass --model candidate.json")
        (routes.evaluate if routes else evaluate)(args, out)
    else:
        out.mkdir(parents=True, exist_ok=False)
        run_rooms(args, out / "collection", routes=routes)
        args.model = out / "candidate.json"
        if routes:
            routes.train(out / "collection", args.model, args.include, args.teacher)
            routes.evaluate(args, out / "evaluation")
        else:
            train(out / "collection", args.model)
            evaluate(args, out / "evaluation")


if __name__ == "__main__":
    main()
