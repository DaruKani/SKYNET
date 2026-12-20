"""Train the registered WindBot SkyStriker2026 executor in isolated native rooms."""
import argparse
from concurrent.futures import ThreadPoolExecutor, wait, FIRST_COMPLETED
from contextlib import closing, contextmanager
import hashlib
import html
import json
import os
from pathlib import Path
import random
import re
import shutil
import signal
import sqlite3
import sys
import tempfile
import time
from types import SimpleNamespace
import uuid
import zlib

import sky2026_transfer as transfer

ROOT = Path(__file__).resolve().parents[4]
sys.path.insert(0, str(ROOT / "SKYNET/Tools/Skynet"))
import native_smoke as host  # Only the isolated process and room harness.

BOT = ROOT / "WindBot/bin/Debug/WindBot.exe"
SOURCE = ROOT / "WindBot/Game/AI/Decks/SkyStriker2026Executor.cs"
NAME = "SkyStriker2026"
TRAINING_DECK = ROOT / "WindBot/Decks/AI_SkyStriker2026.ydk"
DEFAULT_OUTPUT = ROOT / "Artifacts/Sky2026-CrossTurn"
TARGETS = {1: 100, 2: 100, 3: 75, 4: 50, 5: 50}
LEVELS = tuple(TARGETS)
# These opponents never supply training votes, including in pre-ladder sessions.
HOLDOUT = {"Frog", "Horus", "Dragunity", "HeroBeat1103", "Orcust", "Odion",
           "Swordsoul", "Labrynth", "ChaosRitual"}
VERSION = "wind26-cross-turn-v4"
EMPTY = hashlib.sha256(b"").hexdigest()


def check(ok, why):
    if not ok:
        raise ValueError(why)


def roster():
    # Resolve the Solo Deck= argument to the executor's actual YDK basename.
    registry = {}
    for path in SOURCE.parent.glob("*.cs"):
        for name, file in re.findall(r'^\s*\[Deck\(\s*"([^"]+)"\s*,\s*"AI_([^"]+)"',
                                     path.read_text(encoding="utf-8-sig"), re.M):
            check(name not in registry, f"Duplicate deck registration {name}")
            registry[name] = file
    conf = (ROOT / "WindBot/BotWrapper/bot.conf").read_text(encoding="utf-8-sig")
    standard, marker, _ = conf.partition("# Rush Support Start")
    check(marker, "Missing Rush boundary")
    levels = {}
    for block in re.split(r"^!", standard, flags=re.M)[1:]:
        _, command, _, flags = block.splitlines()[:4]
        matches = re.findall(r"\bAI_LV([1-5])\b", flags)
        if not matches:
            continue
        deck_arg = re.search(r"\bDeck='([^']+)'", command)
        check(len(matches) == 1 and deck_arg, f"Ambiguous level or deck: {command}")
        name = deck_arg.group(1)
        if name == NAME:
            continue
        check(name in registry and name not in levels, f"Missing or duplicate Solo registration: {name}")
        levels[name] = int(matches[0])
    train = {k: registry[k] for k in levels if k not in HOLDOUT}
    test = {k: registry[k] for k in levels if k in HOLDOUT}
    check(test.keys() == HOLDOUT, "Missing evaluation deck")
    for group in train, test:
        check(set(levels[k] for k in group) == set(LEVELS), "Every level needs training and evaluation")
    return levels, train, test


LEVEL, TRAIN, TEST = roster()


def sha(text):
    return hashlib.sha256(text.encode()).hexdigest()


def publish(path, data, mutable=False):
    """Only publish fully written bytes. Checkpoints are immutable on resume."""
    path.parent.mkdir(parents=True, exist_ok=True)
    if not mutable and path.exists():
        check(path.read_bytes() == data, f"Conflicting checkpoint {path}")
        return
    temp = path.with_suffix("." + uuid.uuid4().hex + ".tmp")
    try:
        with temp.open("xb") as f:
            f.write(data)
            f.flush()
            os.fsync(f.fileno())
        if mutable:
            os.replace(temp, path)
        else:
            path.hardlink_to(temp)
    finally:
        temp.unlink(missing_ok=True)


def deck(name):
    path = TRAINING_DECK if name == NAME else ROOT / f"WindBot/Decks/AI_{name}.ydk"
    text = path.read_text(encoding="utf-8-sig").split("#main")[1].split("!side")[0]
    main, extra = [p.split() for p in text.split("#extra")]
    check(40 <= len(main) <= 60 and len(extra) <= 15 and
          all(re.fullmatch(r"[1-9]\d{0,8}", k) for k in main + extra), f"Bad deck {path}")
    return main, extra


def inputs(game):
    files = dict(bot=BOT, source=SOURCE, trainingDeck=TRAINING_DECK,
                 server=game / "MDPro4_Data/Plugins/x86_64/ygoserver.dll",
                 script=game / "Data/script.zip", db=game / "Data/locales/en-US/cards.cdb")
    decks = {k: deck(v) for k, v in {NAME: NAME, **TRAIN, **TEST}.items()}
    ids = {k: sha(",".join(sorted(m)) + "|" + ",".join(sorted(e))) for k, (m, e) in decks.items()}
    check(len(set(ids.values())) == len(ids), "Training and evaluation decks overlap")
    return files, decks, dict(format=VERSION, targets=[TARGETS[v] for v in LEVELS],
                              levels=[[k, v] for k, v in LEVEL.items()], holdout=sorted(TEST),
                              hashes={k: host.digest(p) for k, p in files.items()},
                              decks=ids, orders={k: sha(str(d)) for k, d in decks.items()}, coreSeed=None)


def snapshot(raw):
    values = [int(v) for v in raw.split(",")]
    check(len(values) == 9 and all(0 <= v <= (10000000 if i < 2 else 4096)
                                   for i, v in enumerate(values)), "Invalid public state")
    return values


def parse(log, receipt, mode, version):
    check(receipt["status"] == "passed" and receipt["exitCodes"] == [0, 0] and
          receipt["serverExitCode"] == 0 and not receipt["forcedCleanup"] and
          receipt["result"] in ("win", "loss", "draw"), receipt.get("error", "No authoritative outcome"))
    check(re.findall(r"SKY26_BEGIN ([^\r\n]+)", log) == [version + " " + mode], "Wrong executor or rules")
    check(not re.search(r"MSG_RETRY|Invalid card selection|Fail to select|Tick Error|Run Error", log, re.I),
          "Invalid duel response")
    # The per-turn snapshots are taken before the draw. Retain the dedicated
    # end-of-turn-two boundary so older, verifiable logs still parse.
    checkpoints = []
    step_turns = []
    for event, fields in re.findall(r"SKY26_(TURN|STEP) ([^\r\n]+)", log):
        if event == "TURN":
            number, player, raw = fields.split()
            check(int(number) == len(checkpoints) + 1 and player in ("0", "1"), "Bad turn sequence")
            checkpoints.append(dict(turn=int(number), player=int(player), state=snapshot(raw)))
        else:
            step_turns.append(len(checkpoints))
    # The executor emits SKY26_END on NEW_TURN 3, even if its Draw Phase is skipped.
    opening_log, boundary, later = log.partition("SKY26_END ")
    turns = opening_log.split("(Go to Draw)")[1:]
    check(len(turns) <= 2 and not re.search(r"\[SkyStriker2026:[^\r\n]*? turn=(?:[3-9]|\d{2,})\b", opening_log),
          "Missing turn boundary")
    turn = len(turns)
    state = None
    if boundary:
        check(turn == 2 and "SKY26_END " not in later and (checkpoints or "SKY26_STEP " not in later),
              "Invalid turn boundary")
        state = snapshot(later.partition("\n")[0].strip())
        phases = re.findall(r"\(Go to (\w+)\)", later)
        # Only the first Draw Phase after the snapshot can belong to turn three.
        turn = 3 + phases[1:].count("Draw")
        for n in re.findall(r"\[SkyStriker2026:[^\r\n]*? turn=(\d+)\b", later):
            turn = max(turn, int(n))
    # A genuine first-turn defeat (e.g. Toon) has no turn-two draw.
    # Verify the public opening deal and the authoritative terminal result.
    if checkpoints:
        turn = len(checkpoints)
        check(checkpoints[0]["player"] == 1 and (turn < 2 or checkpoints[1]["player"] == 0),
              "Wrong starting player")
        check(bool(boundary) == (turn >= 3) and (turn < 3 or checkpoints[2]["state"] == state),
              "Missing turn boundary")
    if turn == 1:
        opening = re.findall(r"\(([01]) draw 5 card\)", log.split("(Go to Draw)", 1)[0])
        check(opening == ["1", "0"] and receipt["result"] == "loss" and
              "(0 got damage , LifePoint left = 0)" in turns[0] and "SKY26_STEP " not in log,
              "Unverified first-turn loss")
    elif not checkpoints:
        check(len(turns) >= 2 and "(0 draw 1 card)" in turns[1], "Expected WindBot to play second")
    steps = []
    baseline = mode.split("-")[0] == "wind26base"
    for raw in re.findall(r"SKY26_STEP ([^\r\n]+)", log):
        node, ctx, pick, choices, start = raw.split()
        choices = list(map(int, choices.split(",")))
        check(re.fullmatch("[0-9a-f]{64}", node) and re.fullmatch(r"[a-zA-Z0-9.]{1,140}", ctx)
              and 2 <= len(choices) <= 12 and len(set(choices)) == len(choices)
              and all(0 < c < 1000000000 for c in choices) and int(pick) in choices
              and len(ctx.split(".")) == 9 and int(ctx.split(".")[-1]) in (choices if baseline else choices[:1])
              and len(steps) < 64, "Bad branch")
        number = step_turns[len(steps)] or 2
        player = checkpoints[number - 1]["player"] if checkpoints else 0
        if checkpoints:
            phase = ctx.split(".")[1]
            check(2 <= step_turns[len(steps)] <= 6 and
                  (number == 2 and phase in ("main", "battle") or phase.startswith("foe" if player else "own")),
                  "Choice outside learning window")
        steps.append(dict(node=node, ctx=ctx, pick=int(pick), offers=choices, state=snapshot(start),
                          turn=number, player=player))
    result = receipt["result"]
    second = log.split("SKY26_TURN 2 ", 1)[1] if checkpoints and turn == 2 else (
        turns[1] if len(turns) == 2 else "")
    otk = turn == 2 and result == "win" and "(1 got damage , LifePoint left = 0)" in second
    return dict(mode=mode.replace("wind26base", "wind26", 1), version=version, match=receipt["matchId"],
                checkpoints=checkpoints[:7], steps=steps, result=result,
                turn=turn, otk=otk, end=state)


def score(row):
    if row["otk"]:
        return 5.0 - .002 * len(row["steps"])
    result = {"win": 1, "loss": -1, "draw": 0}[row["result"]]
    if not row["end"]:
        return result
    own, enemy, hand, mons, back, blockers, traps, _, _ = row["end"]
    # A win always outweighs pressure or merely surviving more turns. Compare
    # remaining public boards at the end of our turn and on our next opportunity.
    def position(s):
        own, enemy, hand, mons, back, blockers, traps, _, _ = s
        return (.18 * min(own / 8000, 1) - .18 * min(enemy / 8000, 1)
                + .025 * min(9, hand + mons + back) - .04 * min(10, blockers + traps))
    value = position(row["end"])
    for point in row.get("checkpoints", []):
        if point["turn"] >= 4:
            value += .5 ** (point["turn"] - 3) * (position(point["state"]) +
                       (.12 if point["player"] == 0 and point["state"][0] > 0 else 0))
    return result + max(-.45, min(.45, value))


def command(steps):
    return "wind26" + "".join(f"-{s['node'][:24]}.{s['pick']}" for s in steps if s["pick"] != s["offers"][0])


def forks(games):
    """Only compare a child that replayed its entire parent's prefix."""
    valid = {}
    for g in games:
        steps = g["steps"]
        if command(steps) != g["mode"]:
            continue
        index = max((i for i, s in enumerate(steps) if s["pick"] != s["offers"][0]), default=-1)
        if index >= 0:
            parent = valid.get(command(steps[:index]))
            if not parent:
                continue
            ref = parent[0]["steps"]
            if (len(ref) <= index or ref[:index] != steps[:index] or
                    ref[index] != dict(steps[index], pick=steps[index]["offers"][0])):
                continue
        valid[g["mode"]] = (g, index)
    return valid


def window(step):
    return 0 if step.get("turn", 2) == 2 else 1 if step.get("player") else 2


def next_mode(games, rejected=(), probes=None):
    if not games:
        return None if "wind26" in rejected else "wind26"
    options = []
    seen = {g["mode"] for g in games}.union(rejected)
    valid = forks(games)
    visits = [0, 0, 0]
    for row, last in valid.values():
        if last >= 0:
            visits[window(row["steps"][last])] += 1
    for row, last in valid.values():
        if row["otk"]:
            return None
        for i, s in enumerate(row["steps"]):
            if i <= last:
                continue
            for j, pick in enumerate(s["offers"][1:]):
                mode = command(row["steps"][:i] + [dict(s, pick=pick)])
                if mode not in seen:
                    # Alternate building deeper continuations and trying sibling routes.
                    # Spend the next visit on the least explored available window.
                    # A missing enemy response must not consume a follow-up slot.
                    lane = window(s)
                    suggested = probes is not None and probes.get(s["ctx"]) == pick
                    rank = (-visits[lane], -lane, suggested, bool(last >= 0) == (len(games) % 2 == 0),
                            s["state"][-1] > 0,
                            pick in (9726840, 26077387, 8491308, 76072561), score(row), -i, -j)
                    options.append((rank, mode))
    return max(options)[1] if options else None


class OpponentRetry(ValueError):
    """Only the opponent received a verified protocol rejection."""


def verify_clients(room, receipt, target_log):
    if (receipt.get("status") != "failed" or receipt.get("forcedCleanup") or
            receipt.get("error") != "Client did not complete exactly one real duel: client-0.log" or
            re.search(r"MSG_RETRY|Invalid card selection|Fail to select|Tick Error|Run Error|Exception",
                      target_log, re.I)):
        return
    path = room / "duel-02/client-0.log"
    if path.is_file():
        reason = re.search(r"Got MSG_RETRY\. Last message is (\w+)", path.read_text(encoding="utf8", errors="replace"))
        if reason:
            raise OpponentRetry("Opponent MSG_RETRY " + reason[1])


def play(files, decks, root, seed, opponent, mode, model, version, bot=None, board_trace=None):
    with tempfile.TemporaryDirectory(dir=root, prefix="room-") as room:
        room = Path(room)
        source = room / "inputs"
        source.mkdir()
        for k, name in (("db", "cards.cdb"), ("script", "script.zip")):
            os.link(root / "cache" / name, source / name)
        paths = []
        for n, key in enumerate((NAME, opponent)):
            cards, extra = decks[key]
            order = cards.copy()
            random.Random(seed + n).shuffle(order)
            path = source / f"{n}.ydk"
            path.write_text("\n".join(["#main", *order, "#extra", *extra, "!side", ""]), encoding="ascii")
            paths.append(path)
        cfg = SimpleNamespace(server=files["server"], timeout=105, bot_exe=bot or BOT, opponent_exe=BOT,
                              private_cached_inputs=True, policy=NAME, opponent_policy=opponent, policy_seed=seed - 2,
                              policy_group=VERSION, agent=None, opponent_agent=None, train=False,
                              model=None, shadow=False, explain=False, sky_lab=mode, sky_model=model)
        receipt = host.run_duel(cfg, room, 2, *paths)
        log = room / "duel-02/client-1.log"
        target = log.read_text(encoding="utf8", errors="replace") if log.exists() else ""
        if board_trace is not None:
            board_trace.extend(re.findall(r"SKY26_BOARD ([^\r\n]+)", target))
        if "SKY26_BEGIN " + version + " " + mode in target:
            verify_clients(room, receipt, target)
        return parse(target, receipt, mode, version)


def database(db):
    db.executescript("""
        CREATE TABLE IF NOT EXISTS state(id INTEGER PRIMARY KEY CHECK(id=1), body TEXT NOT NULL);
        CREATE TABLE IF NOT EXISTS baseline(id INTEGER PRIMARY KEY CHECK(id=1), digest TEXT, rules TEXT);
        CREATE TABLE IF NOT EXISTS revisit(seed INTEGER PRIMARY KEY, deck TEXT);
        CREATE TABLE IF NOT EXISTS games(seed INTEGER, arm INTEGER, match TEXT UNIQUE, data BLOB NOT NULL,
            PRIMARY KEY(seed, arm));
        CREATE TABLE IF NOT EXISTS hands(seed INTEGER PRIMARY KEY, deck TEXT, last INTEGER, depth INTEGER,
            solved INTEGER, firstkill INTEGER, priority REAL);
        CREATE INDEX IF NOT EXISTS review ON hands(priority DESC,last,seed);
        CREATE TABLE IF NOT EXISTS evidence(seed INTEGER, exact TEXT, broad TEXT, choice INTEGER, gain REAL,
            kill INTEGER, cycle INTEGER, PRIMARY KEY(seed,exact,choice));
        CREATE INDEX IF NOT EXISTS broad_votes ON evidence(broad,choice);
        CREATE TABLE IF NOT EXISTS history(cycle INTEGER PRIMARY KEY, result TEXT NOT NULL);
    """)


def inherit(db, source, manifest, seed):
    # A new build must never resume a partially played old branch. Import
    # the selected rules and a queue of difficult TRAINING orders only.
    path = source.resolve()
    check((path / "history.db").is_file(), "Missing prior history")
    with closing(sqlite3.connect((path / "history.db").as_uri() + "?mode=ro", uri=True)) as old:
        old.execute("BEGIN")
        state = read_state(old)
        check(state["status"] in ("paused", "finished"), "Pause the previous trainer before import")
        expected = state["manifest"]
        check(expected["format"] in ("wind26-lv1-5-v2", "wind26-lv1-5-fallen-v3") and
              all(expected[key] == manifest[key] for key in ("levels", "holdout", "decks", "orders")) and
              all(expected["hashes"][key] == manifest["hashes"][key]
                  for key in ("trainingDeck", "db", "script", "server")), "Incompatible deck or engine")
        check(seed > state["seed"] + (state["round"] + 1) * 1000, "Choose a fresh seed range")
        cycle = state["leader"]
        rules = (folder(path, cycle) / "rules.txt").read_text(encoding="ascii").splitlines()
        check(sha("\n".join(rules)) == state["leaderHash"] and len(rules) <= 4096 and
              len({r.split(":")[0] for r in rules}) == len(rules) and
              all(re.fullmatch(r"[xg][0-9a-f]{64}:[1-9]\d{0,8}", r) for r in rules), "Bad prior checkpoint")
        if cycle:
            result = json.loads(old.execute("SELECT result FROM history WHERE cycle=?", (cycle,)).fetchone()[0])
            check(result["ahead"] and result["candidate"] == state["leaderHash"], "Unverified leader")
        db.execute("INSERT INTO baseline VALUES(1,?,?)", (state["leaderHash"], "\n".join(rules)))
        count = 0
        for order, opponent in old.execute("SELECT seed,deck FROM hands WHERE solved=0 ORDER BY seed"):
            check(opponent in TRAIN and state["seed"] < order < seed, "Unexpected historical order")
            first = games(old, order)[0]
            if first["result"] == "loss" and first["version"] == EMPTY:
                db.execute("INSERT INTO revisit VALUES(?,?)", (order, opponent))
                count += 1
        return dict(leader=cycle, digest=state["leaderHash"], rules=len(rules), orders=count,
                    priorDuels=state["total"], priorBuild=expected["hashes"]["bot"])


def baseline(db):
    row = db.execute("SELECT digest,rules FROM baseline WHERE id=1").fetchone()
    if not row:
        return EMPTY, []
    check(sha(row[1]) == row[0], "Damaged inherited rules")
    return row[0], row[1].splitlines()


def games(db, seed):
    return [json.loads(zlib.decompress(b)) for b, in db.execute(
        "SELECT data FROM games WHERE seed=? ORDER BY arm", (seed,))]


def put_game(db, seed, arm, row):
    db.execute("INSERT INTO games VALUES(?,?,?,?)", (seed, arm, row["match"],
               zlib.compress(json.dumps(row, separators=(",", ":")).encode())))


def update_hand(db, seed, opponent, rows, cycle, rejected=()):
    # Revisits extend this hand. Replace its votes instead of counting it twice.
    expected = baseline(db)[0]
    check(opponent in TRAIN and rows and all(g["version"] == expected for g in rows), "Invalid training episode")
    valid = forks(rows)
    db.execute("DELETE FROM evidence WHERE seed=?", (seed,))
    solved = any(g["otk"] for g, _ in valid.values())
    base = rows[0]
    if base["otk"]:
        for s in base["steps"]:
            db.execute("INSERT OR IGNORE INTO evidence VALUES(?,?,?,?,?,?,?)",
                       (seed, s["node"], sha(s["ctx"]), s["pick"], 0., 1, cycle))
    for mode, (row, i) in valid.items():
        if i < 0:
            continue
        parent = valid[command(row["steps"][:i])][0]
        best = max((g for k, (g, _) in valid.items() if k == mode or k.startswith(mode + "-")), key=score)
        s = row["steps"][i]
        db.execute("INSERT INTO evidence VALUES(?,?,?,?,?,?,?)", (seed, s["node"], sha(s["ctx"]),
                   s["pick"], score(best) - score(parent), int(best["otk"]), cycle))
    priority = 0
    if not solved and len(rows) < 13 and next_mode(rows, rejected):
        priority = 1 + 3 * (base["result"] == "loss") + int(bool(base["end"] and base["end"][-1])) - len(rows) / 16
    db.execute("INSERT OR REPLACE INTO hands VALUES(?,?,?,?,?,?,?)",
               (seed, opponent, cycle, len(rows), int(solved), int(base["otk"]), priority))


def fit(db, limit=4096):
    # Aggregate all rounds, with one vote per encounter per possible continuation.
    rules = {}
    shared = db.execute("""
        WITH per_hand AS (
            SELECT seed,broad,choice,avg(gain) AS reward FROM evidence GROUP BY seed,broad,choice
        )
        SELECT broad,choice,avg(reward) AS avg_gain FROM per_hand
        WHERE broad NOT IN (SELECT broad FROM evidence WHERE kill=1 AND gain=0)
        GROUP BY broad,choice HAVING count(*)>=3 AND min(reward)>=0 AND avg_gain>=0.15
            AND sum(reward>0.075)>=2 ORDER BY avg_gain DESC,broad,choice LIMIT 512""")
    for key, choice, _ in shared:
        rules.setdefault("g" + key, choice)
    for node, choice, _ in db.execute("""
            SELECT exact,choice,avg(gain) AS benefit FROM evidence GROUP BY exact,choice
            HAVING benefit>0.075 ORDER BY max(kill) DESC, benefit DESC, max(cycle) DESC, exact, choice LIMIT 4096"""):
        if len(rules) == limit:
            break
        rules.setdefault("x" + node, choice)
    return [f"{k}:{v}" for k, v in sorted(rules.items())]


def fit_with_transfer(db, cache=None):
    # Use only completed training arms. Trial pairs never appear in hands.
    expected_version, inherited = baseline(db)
    if cache is None:
        cache = {}

    def samples():
        for seed, opponent, depth in db.execute("SELECT seed,deck,depth FROM hands ORDER BY seed"):
            check(opponent in TRAIN and 1 <= depth <= 13, "Invalid training hand")
            if seed not in cache or cache[seed][0] != depth:
                rows = games(db, seed)[:depth]
                check(len(rows) == depth and all(row["version"] == expected_version for row in rows),
                      "Incomplete or foreign training data")
                cache[seed] = depth, transfer.observations(forks(rows), command, score)
            yield seed, opponent, cache[seed][1]

    probes = {}
    choices, report = transfer.learn(samples(), probes)
    original = fit(db)
    # Preserve existing exact and more specific shared rules. The existing
    # executor checks availability before applying any of the expanded keys.
    shared = {line.split(":")[0] for line in original if line.startswith("g")}
    added = []
    accepted = []
    for group in report:
        active = []
        for ctx in group["contexts"]:
            key = "g" + sha(ctx)
            if key not in shared and len(added) + len(shared) < 1024:
                added.append(f"{key}:{choices[ctx]}")
                active.append(ctx)
        if active:
            accepted.append(dict(group, contexts=active))
    # Keep the highest-benefit exact choices when the table fills up.
    retained = fit(db, 4096 - len(added)) if len(original) + len(added) > 4096 else original
    combined = {line.split(":")[0]: line for line in retained + added}
    # New matched evidence wins conflicts. Retain inherited shared rules first.
    for rule in inherited:
        if len(combined) >= 4096:
            break
        combined.setdefault(rule.split(":")[0], rule)
    rules = sorted(combined.values())
    return rules, dict(method="cross-turn", inherited=len(inherited), orders=len(cache), expanded=len(added),
                       original=len(original), groups=accepted, probes=probes)


def folder(root, cycle):
    return root / "rounds" / f"{cycle:05d}"


def export(root, cycle, rules):
    check(len(rules) <= 4096 and all(re.fullmatch(r"[xg][0-9a-f]{64}:[1-9]\d{0,8}", r) for r in rules),
          "Invalid training output")
    text = SOURCE.read_text(encoding="utf8")
    start, end = "            // SKY2026_RULES_BEGIN\n", "            // SKY2026_RULES_END"
    check(text.count(start) == text.count(end) == 1, "Missing source anchors")
    body = "".join('            "' + rule + '",\n' for rule in rules)
    code = text.split(start)[0] + start + body + end + text.split(end)[1]
    path = folder(root, cycle)
    publish(path / SOURCE.name, code.replace("\n", "\r\n").encode())
    publish(path / "rules.txt", "\n".join(rules).encode("ascii"))
    return sha("\n".join(rules))


def plan(db, state, evaluate=False):
    n = state["round"]
    level = state["level"]
    count = state["tests"] if evaluate else state["hands"]
    visit = (n - 1) // len(LEVELS)
    pool = [k for k in TRAIN if LEVEL[k] == level]
    # Rotate each level separately. A long LV4 roster continues on the next visit.
    if evaluate:
        groups = {v: [k for k in TEST if LEVEL[k] == v] for v in LEVELS}
        def opponent(i):
            index = (n - 1) * count + i
            group = groups[LEVELS[index % len(LEVELS)]]
            return group[(index // len(LEVELS)) % len(group)]
    else:
        def opponent(i):
            return pool[(visit * count + i) % len(pool)]
    start = state["seed"] + n * 1000 + (1000000000 if evaluate else 0)
    jobs = [dict(seed=start + 2 * i, deck=opponent(i),
                 limit=2 if evaluate else 2 + min(level, 3), replay=False) for i in range(count)]
    if not evaluate:
        slots = ",".join("?" for _ in pool)
        for seed, key in db.execute(f"""SELECT seed,deck FROM revisit
                WHERE deck IN ({slots}) AND NOT EXISTS (SELECT 1 FROM hands WHERE hands.seed=revisit.seed)
                ORDER BY seed""", pool):
            if "wind26" in state.get("rejectedBranches", {}).get(str(seed), {}):
                continue
            jobs.append(dict(seed=seed, deck=key, limit=5, replay=False, inherited=True))
            if len(jobs) >= count + max(1, count // 4):
                break
        quota = max(1, count // 4)
        targeted, regular = [], []
        for seed, key, depth in db.execute(f"""SELECT seed,deck,depth FROM hands
                WHERE priority>0 AND deck IN ({slots})
                ORDER BY priority DESC,last,seed LIMIT 64""", pool):
            job = dict(seed=seed, deck=key, limit=min(13, depth + 2), replay=True)
            if state.get("probes") and len(targeted) < quota // 2:
                rows = games(db, seed)[:depth]
                blocked = state.get("rejectedBranches", {}).get(str(seed), {})
                if next_mode(rows, blocked, state["probes"]) != next_mode(rows, blocked):
                    targeted.append(job)
                    continue
            regular.append(job)
            if len(regular) >= quota and len(targeted) >= quota // 2:
                break
        jobs.extend((targeted + regular)[:quota])
    return jobs


def grade(level, wins, total):
    pct = TARGETS[level]
    required = (total * pct + 99) // 100
    return dict(target=pct, required=required, short=max(0, required - wins),
                passed=total > 0 and wins >= required)


def first_change(pair):
    # Count a decision only when the same public history reached the same offer.
    for left, right in zip(pair[0]["steps"], pair[1]["steps"]):
        if left != right:
            return right if left == dict(right, pick=left["pick"]) else None
    return None


def matched_change(pair):
    return first_change(pair) is not None


def summarize(db, state):
    choices = [dict(wins=0, otk=0, draws=0) for _ in range(2)]
    windows = [dict(offered=0, used=0, changed=0, winDelta=0, otkDelta=0) for _ in range(3)]
    changed = overrides = wins_delta = kills_delta = 0
    by_level = {}
    for job in state["jobs"]:
        pair = games(db, job["seed"])
        check(job["deck"] in TEST and len(pair) == 2 and
              [g["version"] for g in pair] == [state["leaderHash"], state["candidate"]], "Invalid comparison")
        bucket = by_level.setdefault(str(LEVEL[job["deck"]]), dict(hands=0, prior=0, trial=0, otk=0))
        bucket["hands"] += 1
        bucket["prior"] += int(pair[0]["result"] == "win")
        bucket["trial"] += int(pair[1]["result"] == "win")
        bucket["otk"] += int(pair[1]["otk"])
        for stats, row in zip(choices, pair):
            stats["wins"] += int(row["result"] == "win")
            stats["draws"] += int(row["result"] == "draw")
            stats["otk"] += int(row["otk"])
        overrides += any(s["pick"] != s["offers"][0] for s in pair[1]["steps"])
        for lane, data in enumerate(windows):
            options = [s for s in pair[1]["steps"] if window(s) == lane]
            data["offered"] += int(bool(options))
            data["used"] += int(any(s["pick"] != s["offers"][0] for s in options))
        change = first_change(pair)
        if change is not None:
            changed += 1
            win = int(pair[1]["result"] == "win") - int(pair[0]["result"] == "win")
            kill = int(pair[1]["otk"]) - int(pair[0]["otk"])
            wins_delta += win
            kills_delta += kill
            data = windows[window(change)]
            data["changed"] += 1
            data["winDelta"] += win
            data["otkDelta"] += kill
    for label, bucket in by_level.items():
        bucket.update(grade(int(label), bucket["trial"], bucket["hands"]))
    meets_targets = all(by_level.get(str(v), {}).get("passed", False) for v in LEVELS)
    prior, new = choices
    improves = (new["wins"] >= prior["wins"] and new["otk"] >= prior["otk"] and
                (new["wins"] > prior["wins"] or new["otk"] > prior["otk"]) and
                wins_delta >= 0 and kills_delta >= 0 and wins_delta + kills_delta > 0 and
                all(b["trial"] >= min(b["prior"], b["required"]) for b in by_level.values()) and
                state["candidate"] != state["leaderHash"])
    return dict(cycle=state["round"], candidate=state["candidate"], previous=state["leader"],
                prior=prior, trial=new, byLevel=by_level, meetsTargets=meets_targets,
                hands=state["tests"], overrides=overrides, ahead=improves,
                matchedChanges=changed, matchedWinDelta=wins_delta, matchedOtkDelta=kills_delta,
                training=state["training"], windows=windows, promoted=False)


def fit_round(root, db, state, cache=None):
    wins = kills = branches = recovered = 0
    responses = followups = long_wins = 0
    verified = gained = lost = 0
    for job in state["jobs"]:
        rows = games(db, job["seed"])
        rejected = state.get("rejectedBranches", {}).get(str(job["seed"]), {})
        if not rows and "wind26" in rejected:
            continue
        valid = forks(rows)
        check(rows and rows[0]["mode"] == "wind26", "No valid reference")
        previous = db.execute("SELECT depth FROM hands WHERE seed=?", (job["seed"],)).fetchone()
        old_modes = {g["mode"] for g in rows[:previous[0]]} if previous else set()
        update_hand(db, job["seed"], job["deck"], rows, state["round"], rejected)
        solved = any(g["otk"] for g, _ in valid.values())
        recovered += int(solved and not rows[0]["otk"])
        branches += len(valid) - 1
        for row, i in valid.values():
            if i < 0:
                continue
            step = row["steps"][i]
            if row["mode"] not in old_modes and state.get("probes", {}).get(step["ctx"]) == step["pick"]:
                parent = valid[command(row["steps"][:i])][0]
                verified += 1
                gained += int(row["result"] == "win" and parent["result"] != "win")
                lost += int(row["result"] != "win" and parent["result"] == "win")
            responses += int(step.get("player") == 1)
            followups += int(step.get("turn", 2) > 2 and step.get("player") == 0)
        if not job["replay"]:
            long_wins += int(rows[0]["result"] == "loss" and not solved and
                             any(g["result"] == "win" and g["turn"] > 2 for g, _ in valid.values()))
            wins += any(g["result"] == "win" for g, _ in valid.values())
            kills += int(solved)
    rules, transfer_stats = fit_with_transfer(db, cache)
    state["probes"] = transfer_stats["probes"]
    publish(folder(root, state["round"]) / "transfer.json", json.dumps(transfer_stats, indent=2).encode())
    state["candidate"] = export(root, state["round"], rules)
    state["training"] = dict(wins=wins, otk=kills, branches=branches, recovered=recovered, rules=len(rules),
                             verified=verified, gained=gained, lost=lost,
                             responses=responses, followups=followups, longWins=long_wins,
                             patterns=len(transfer_stats["groups"]), expanded=transfer_stats["expanded"],
                             replay=sum(j["replay"] for j in state["jobs"]), level=state["level"])
    state["phase"] = "test"
    state["jobs"] = plan(db, state, True)


def end_round(root, db, state):
    row = summarize(db, state)
    publish(folder(root, state["round"]) / "result.json", json.dumps(row, indent=2).encode())
    db.execute("INSERT INTO history VALUES(?,?)", (state["round"], json.dumps(row)))
    if row["ahead"]:
        state["leader"] = state["round"]
        state["leaderHash"] = state["candidate"]
    state["round"] += 1
    state["level"] = LEVELS[(state["round"] + state.get("firstLevel", 1) - 2) % len(LEVELS)]
    state["phase"] = "train"
    state["jobs"] = plan(db, state)


def read_state(db):
    row = db.execute("SELECT body FROM state WHERE id=1").fetchone()
    return json.loads(row[0]) if row else None


def save(db, state):
    db.execute("INSERT OR REPLACE INTO state VALUES(1,?)", (json.dumps(state, allow_nan=False),))


@contextmanager
def exclusive(root):
    import msvcrt
    with (root / "lock").open("a+b") as f:
        f.seek(0)
        try:
            msvcrt.locking(f.fileno(), msvcrt.LK_NBLCK, 1)
        except OSError:
            raise SystemExit("Another SkyStriker2026 trainer owns this session.")
        try:
            yield
        finally:
            f.seek(0)
            msvcrt.locking(f.fileno(), msvcrt.LK_UNLCK, 1)


def task(root, state, job, rows):
    if len(rows) >= job["limit"]:
        return None
    if state["phase"] == "train":
        check(job["deck"] in TRAIN, "Holdout leaked into training")
        mode = next_mode(rows, state.get("rejectedBranches", {}).get(str(job["seed"]), {}), state.get("probes"))
        if not mode:
            return None
        prior = state.get("inherited")
        if prior:
            model = folder(root, 0) / "rules.txt"
            check(host.digest(model) == prior["digest"], "Damaged baseline")
            return mode.replace("wind26", "wind26base", 1), model, prior["digest"]
        return mode, None, EMPTY
    check(job["deck"] in TEST, "Bad evaluation group")
    cycle = state["round"] if rows else state["leader"]
    version = state["candidate"] if rows else state["leaderHash"]
    path = folder(root, cycle) / "rules.txt" if cycle or state.get("inherited") else None
    if path:
        check(host.digest(path) == version, "Modified checkpoint")
    return "wind26", path, version


def record_failure(state, failures, job, mode, exc):
    seed = job["seed"]
    history = failures.setdefault(seed, [])
    history.append(exc)
    state["errors"] += 1
    state["diagnostic"] = f"seed {seed}: {exc}"[:320]
    # Never replace a holdout pair, a Sky error or a general host failure.
    if (state["phase"] != "train" or job["deck"] not in TRAIN or len(history) != 3 or
            not all(isinstance(e, OpponentRetry) and str(e) == str(exc) for e in history)):
        return
    blocked = state.setdefault("rejectedBranches", {})
    if sum(v["round"] == state["round"] for modes in blocked.values() for v in modes.values()) >= 3:
        return
    key = mode.replace("wind26base", "wind26", 1)
    blocked.setdefault(str(seed), {})[key] = dict(deck=job["deck"], round=state["round"], reason=str(exc))
    failures.pop(seed)
    state.pop("diagnostic")
    print("Quarantined training branch", seed, job["deck"], key, exc, flush=True)


def session_limit(action, initial, duration):
    return min(initial + 7200, duration) if action == "run-2h" else duration


def train(args):
    files, decks, manifest = inputs(args.game)
    root = args.output
    root.mkdir(parents=True, exist_ok=True)
    with exclusive(root), closing(sqlite3.connect(root / "history.db")) as db:
        database(db)
        state = read_state(db)
        if args.inherit:
            check(state is None and args.action == "prepare" and args.inherit.resolve() != root,
                  "Use --inherit only with prepare and a fresh session")
        if state is None:
            check(not (root / "rounds").exists(), "Missing training history")
            state = dict(manifest=manifest, seed=args.seed, hands=args.hands, tests=args.tests,
                         duration=args.days * 86400, elapsed=0, phase="train", level=1, round=1, total=0,
                         leader=0, leaderHash=EMPTY, retries=0, errors=0, status="ready")
            with db:
                if args.inherit:
                    state["inherited"] = inherit(db, args.inherit, manifest, args.seed)
                    state["leaderHash"] = state["inherited"]["digest"]
                    state["level"] = state["firstLevel"] = 3
                state["jobs"] = plan(db, state)
                save(db, state)
        check(state["manifest"] == manifest, "Build, deck or inputs changed. Start a new output folder.")
        for k, name in (("db", "cards.cdb"), ("script", "script.zip")):
            path = root / "cache" / name
            if not path.exists():
                publish(path, files[k].read_bytes())
            check(host.digest(path) == manifest["hashes"][k], "Training cache changed")
        base_hash, base_rules = baseline(db)
        check(base_hash == state.get("inherited", {}).get("digest", EMPTY), "Wrong baseline")
        export(root, 0, base_rules)
        if root == DEFAULT_OUTPUT:
            shortcuts = {"Start-or-Resume-7-Days": "run", "Run-2-Hours": "run-2h", "Pause": "pause",
                         "Play-Leader": "play", "Export-Leader-CS": "export"}
            for name, action in shortcuts.items():
                tool = os.path.relpath(Path(__file__).with_name("Train-SkyStriker2026.cmd"), root)
                data = f'@echo off\r\n"%~dp0{tool}" {action}\r\n'
                publish(root / (name + ".cmd"), data.encode("ascii"))
        if args.action == "prepare":
            if state["status"] == "ready":
                state["status"] = "paused"
            with db:
                save(db, state)
            dashboard(root, db, state)
            print("Prepared", root, "round", state["round"], "level", state["level"], "duels", state["total"])
            return 0
        stop = root / "pause.request"
        stop.unlink(missing_ok=True)
        signal.signal(signal.SIGINT, lambda *_: stop.touch())
        start = time.monotonic()
        initial = state["elapsed"]
        limit = session_limit(args.action, initial, state["duration"])
        end_cycle = state["round"] + args.cycles if args.cycles else None
        pending = {}
        last = 0
        failures = {}
        training_cache = {}
        if "probes" not in state:
            state["probes"] = fit_with_transfer(db, training_cache)[1]["probes"]
        print(f"WindBot {NAME} | {root} | starting round {state['round']}", flush=True)

        def persist(status):
            nonlocal last
            state["elapsed"] = initial + time.monotonic() - start
            state["status"] = status
            if status == "running" and limit < state["duration"]:
                state["pauseAt"] = limit
            else:
                state.pop("pauseAt", None)
            with db:
                save(db, state)
            if time.monotonic() - last >= 5 or status != "running":
                dashboard(root, db, state)
                last = time.monotonic()
                print(status, state["round"], "LV", state["level"], state["phase"], state["total"], "duels", flush=True)

        try:
            with ThreadPoolExecutor(max_workers=args.workers) as pool:
                while True:
                    elapsed = initial + time.monotonic() - start
                    expired = elapsed >= state["duration"]
                    paused = elapsed >= limit or stop.exists() or (end_cycle and state["round"] >= end_cycle)
                    low_disk = shutil.disk_usage(root).free < 3 * 1024**3
                    failed = any(len(attempts) >= 3 for attempts in failures.values())
                    if not (expired or paused or low_disk or failed):
                        for job in state["jobs"]:
                            if len(pending) >= args.workers:
                                break
                            seed = job["seed"]
                            if any(j["seed"] == seed for j, _ in pending.values()):
                                continue
                            rows = games(db, seed)
                            action = task(root, state, job, rows)
                            if action:
                                future = pool.submit(play, files, decks, root, seed, job["deck"], *action)
                                pending[future] = job, action[0]
                    if not pending:
                        if expired or paused or low_disk or failed:
                            status = "error" if failed else "disk-low" if low_disk else "finished" if expired else "paused"
                            persist(status)
                            return int(failed or low_disk)
                        for k, v in files.items():
                            check(host.digest(v) == manifest["hashes"][k], "Runtime changed during a round")
                        for k, name in (("db", "cards.cdb"), ("script", "script.zip")):
                            check(host.digest(root / "cache" / name) == manifest["hashes"][k], "Cache changed during a round")
                        with db:
                            if state["phase"] == "train":
                                fit_round(root, db, state, training_cache)
                            else:
                                end_round(root, db, state)
                            save(db, state)
                        last = 0
                        continue
                    done, _ = wait(pending, timeout=2, return_when=FIRST_COMPLETED)
                    for future in done:
                        job, mode = pending.pop(future)
                        seed = job["seed"]
                        try:
                            row = future.result()
                        except Exception as exc:
                            record_failure(state, failures, job, mode, exc)
                            if "diagnostic" in state:
                                print(state["diagnostic"], flush=True)
                            continue
                        failures.pop(seed, None)
                        with db:
                            put_game(db, seed, len(games(db, seed)), row)
                            if state.get("diagnostic", "").startswith(f"seed {seed}:"):
                                state.pop("diagnostic")
                            state["total"] += 1
                            save(db, state)
                    persist("running")
        except Exception as exc:
            state = read_state(db)
            state["diagnostic"] = str(exc)[:320]
            persist("error")
            raise


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("action", choices=["prepare", "run", "run-2h", "pause", "status", "check", "play", "export"])
    parser.add_argument("--output", type=Path, default=DEFAULT_OUTPUT)
    parser.add_argument("--game", type=Path, default=Path(os.environ.get("MDPRO4_ROOT", "D:/Games/MDPro4")))
    parser.add_argument("--days", type=float, default=7)
    parser.add_argument("--workers", type=int, default=6)
    parser.add_argument("--hands", type=int, default=24)
    parser.add_argument("--tests", type=int, default=20)
    parser.add_argument("--cycles", type=int, default=0, help="Pause after this many rounds (0 for duration)")
    parser.add_argument("--seed", type=int, default=91260211)
    parser.add_argument("--inherit", type=Path, help="Read an earlier paused AltArt/Fallen leader and training orders")
    args = parser.parse_args()
    args.output = args.output.resolve()
    args.game = args.game.resolve()
    check(1 <= args.workers <= 10 and 0 < args.days <= 30 and 4 <= args.hands <= 96 and
          4 <= args.tests <= 96 and args.tests % 4 == 0 and 0 <= args.cycles and
          10 <= args.seed < 500000000, "Invalid worker, duration, seed or sample bounds")
    if args.action == "check":
        print(json.dumps(inputs(args.game)[2], indent=2))
    elif args.action == "pause":
        check((args.output / "history.db").is_file(), "No session")
        (args.output / "pause.request").touch()
        print("Pause requested. Active rooms will finish first.")
    elif args.action in ("play", "export"):
        state, path = selected(args.output)
        check(inputs(args.game)[2] == state["manifest"], "Build or inputs changed")
        if args.action == "export":
            export(args.output, state["leader"], (path / "rules.txt").read_text(encoding="ascii").splitlines())
            target = args.output / "review" / SOURCE.name
            publish(target.with_name("AI_SkyStriker2026.ydk"), TRAINING_DECK.read_bytes(), True)
            publish(target, (path / SOURCE.name).read_bytes(), True)
            print("For manual review:", target)
        else:
            import subprocess
            print("Explicit frozen trial of", path)
            return subprocess.run([str(BOT), "Deck=" + NAME, "Name=SkyStriker2026",
                                   "DeckFile=" + str(TRAINING_DECK),
                                   "DbPath=" + str(args.game / "Data/locales/en-US/cards.cdb"),
                                   "Host=127.0.0.1", "Port=7911", "Version=4962", "Chat=false",
                                   "SkyLab=wind26", "SkyModel=" + str(path / "rules.txt")], cwd=BOT.parent).returncode
    elif args.action == "status":
        with closing(sqlite3.connect((args.output / "history.db").as_uri() + "?mode=ro", uri=True)) as db:
            print(json.dumps(read_state(db), indent=2))
    else:
        return train(args)
    return 0

def dashboard(root, db, state):
    totals = db.execute("SELECT count(*),coalesce(sum(solved),0),coalesce(sum(firstkill),0) FROM hands").fetchone()
    history = [json.loads(s) for s, in db.execute("SELECT result FROM history ORDER BY cycle DESC LIMIT 40")]
    left = max(0, int(state["duration"] - state["elapsed"]))
    duration = f"{left // 3600} ชม. {left // 60 % 60} นาที"
    if state.get("pauseAt") is not None:
        remaining = max(0, int(state["pauseAt"] - state["elapsed"]))
        duration += f" · พักอัตโนมัติใน {remaining // 3600}:{remaining // 60 % 60:02d}:{remaining % 60:02d}"
    label = {"running": "กำลังฝึก", "paused": "พักแล้ว", "disk-low": "พื้นที่ต่ำกว่า 3 GiB",
             "error": "หยุดเพราะพบข้อผิดพลาด", "finished": "ครบเวลา"}[state["status"]]
    phase = "ค้นทางเล่น" if state["phase"] == "train" else "เทียบกับรุ่นนำ"
    def source_link(n):
        return f'<a href="rounds/{n:05d}/SkyStriker2026Executor.cs">รุ่น {n} · C#</a>'
    latest = history[0].get("byLevel", {}) if history else {}
    verdict = ("ผ่านครบ 5 ระดับ" if history[0]["meetsTargets"] else "ยังไม่ผ่านครบ 5 ระดับ") if history else "รอผลสอบ"
    audited = [row for row in history if "windows" in row]
    coverage = []
    for i, title in enumerate(("เทิร์น 2", "ตอบโต้คู่แข่ง", "เทิร์นเราหลังเทิร์น 2")):
        values = [sum(row["windows"][i][key] for row in audited)
                  for key in ("offered", "used", "changed", "winDelta", "otkDelta")]
        coverage.append(f"<tr><th>{title}</th>" + "".join(f"<td>{v}</td>" for v in values) + "</tr>")

    levels = []
    for level in LEVELS:
        def names(group):
            return html.escape(", ".join(k for k in group if LEVEL[k] == level))
        recent = latest.get(str(level))
        scoreline = (f'{recent["prior"]} → {recent["trial"]} / {recent["hands"]} · OTK {recent["otk"]}'
                     if recent else "—")
        mark = ("ผ่าน" if recent["passed"] else f'ขาด {recent["short"]} ชัยชนะ') if recent else "—"
        levels.append(f'<tr><th>LV{level}</th><td>{names(TRAIN)}</td><td>{names(TEST)}</td>'
                      f'<td>{scoreline}</td><td>{TARGETS[level]}% · {mark}</td></tr>')
    queue = html.escape(", ".join(dict.fromkeys(job["deck"] for job in state["jobs"])))
    counts = [sum(row["training"].get(key, 0) for row in audited) for key in ("verified", "gained", "lost")]

    def stat_delta(entry):
        return f'{entry["matchedWinDelta"]:+d} / {entry["matchedOtkDelta"]:+d}'

    rows = []
    for entry in history:
        t = entry["training"]
        def stat(key):
            return str(entry["prior"][key]) + " → " + str(entry["trial"][key])
        stage = "LV" + str(t["level"])
        patterns = (f'<a href="rounds/{entry["cycle"]:05d}/transfer.json">{t["patterns"]} / {t["expanded"]}</a>'
                    if "patterns" in t else "—")
        cells = [source_link(entry["cycle"]), stage, patterns, str(t["branches"]), str(t["replay"]),
                 str(t.get("responses", 0)), str(t.get("followups", 0)), str(t.get("longWins", 0)),
                 str(t["recovered"]), str(entry["hands"]), stat("wins"), stat("otk"),
                 str(entry["overrides"]), str(entry["matchedChanges"]), stat_delta(entry),
                 "ขึ้นนำ" if entry["ahead"] else "คงรุ่นเดิม"]
        rows.append("<tr>" + "".join(f"<td>{c}</td>" for c in cells) + "</tr>")
    prior = state.get("inherited")
    inherited = (f'<p>เริ่มจาก V{prior["leader"]} · {prior["rules"]} กฎ จากประวัติ {prior["priorDuels"]:,} ดูเอล'
                 f' · คิวเดิมที่ยังรอทดลองใหม่ {db.execute("SELECT count(*) FROM revisit WHERE seed NOT IN (SELECT seed FROM hands)").fetchone()[0]} มือ</p>'
                 if prior else "")
    report = f"""<!doctype html><html lang="th"><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<meta http-equiv="refresh" content="12"><title>WindBot · Sky Striker 2026</title>
<style>body{{font:16px/1.6 'Leelawadee UI',sans-serif;background:#eef3f8;color:#173046;
margin:30px auto;max-width:1160px;padding:0 16px}}header{{background:#112b43;color:white;padding:16px 26px;border-radius:15px}}
.levels td:nth-child(2){{white-space:normal;min-width:240px}}h1{{font-size:28px;margin:6px 0}}h2{{font-size:19px}}article{{display:grid;grid-template-columns:repeat(auto-fit,minmax(170px,1fr));gap:12px;margin:18px 0}}
section,aside{{background:#fff;border-radius:12px;padding:15px}}b{{display:block;color:#006958;font-size:26px}}a{{color:#006858}}small{{color:#547087}}
div{{overflow:auto}}table{{width:100%;border-collapse:collapse;font-size:14px}}td,th{{text-align:left;padding:9px;border-bottom:1px solid #dbe4ed;white-space:nowrap}}
th{{background:#e6eff6}}tr:hover{{background:#edfdf6}}</style>
<header>WindBot · SkyStriker2026 · Cross-turn 40/15<h1>{label} · รอบ {state['round']} · ฝึก LV{state['level']} · {phase}</h1>เวลาฝึกที่เหลือ {duration}　|　อัปเดต {time.strftime('%Y-%m-%d %H:%M:%S')}</header>
{inherited}<article><section>ดูเอลใหม่ รวมทดสอบ<b>{state['total']:,}</b></section>
<section>มือฝึกที่สรุปแล้ว<b>{totals[0]:,}</b></section><section>ปิดเทิร์น 2 ได้<b>{totals[1]:,} / {totals[0]:,}</b></section>
<section>มือที่พบ OTK เพิ่ม<b>+{totals[1]-totals[2]:,}</b></section><section>รุ่นนำสำหรับตรวจ<b>{source_link(state['leader'])}</b></section></article>
<aside><h2>Solo LV1–LV5 · {verdict}</h2>
<p>คู่ดวลในขั้นตอนนี้ · {queue}</p>
<p>เทิร์น 2–6 · เมื่อปิดเกมไม่ได้ ฝึกการแก้บอร์ด เก็บการ์ดขัด และเล่นต่อเทิร์นถัดไป จำนวนทางเลือกนับรวมการลองซ้ำในแต่ละรอบ</p>
<div><table class="levels"><tr><th>ระดับ</th><th>คู่ฝึก ({len(TRAIN)})</th><th>คู่สอบ ({len(TEST)})</th>
<th>ผลสอบรอบล่าสุด · ชนะเดิม → ใหม่ / มือ</th><th>เป้าหมาย</th></tr>{''.join(levels)}</table></div>
<p>ฝึกทีละระดับ หมุนคู่ฝึกต่อจากครั้งก่อน สอบข้ามระดับด้วยมือใหม่ ผลสอบไม่ใช้ฝึก</p></aside>
<aside><h2>ใช้บทเรียนในมือสอบ · {len(audited)} รอบที่มีข้อมูลจาก 40 รอบล่าสุด</h2>
<p>ชุดฝึก · มี {len(state.get("probes", {}))} ทางที่เสนอให้ลอง · เทียบทางใหม่กับทางเดิมได้ {counts[0]} ครั้ง
· พลิกมาชนะ {counts[1]} · เสียชัยชนะ {counts[2]} ครั้ง</p>
<p>นับครั้งเดียวต่อมือต่อช่วง ผลชนะและ OTK สุทธินับที่จุดแรกที่เลือกต่างกันบนสถานการณ์เดียวกัน</p>
<div><table><tr><th>ช่วง</th><th>มีตัวเลือกให้เรียน</th><th>ใช้กฎเปลี่ยนคำสั่งเดิม</th><th>เลือกต่างจากรุ่นนำ</th>
<th>ชนะสุทธิ</th><th>OTK สุทธิ</th></tr>{''.join(coverage)}</table></div></aside>
<aside><h2>40 รอบล่าสุด · รุ่นนำเดิม → รุ่นทดลอง</h2>
<div><table><tr><th>ไฟล์</th><th>ระดับ</th><th>รูปแบบ / เงื่อนไขใหม่</th><th>ทางที่เทียบได้</th><th>ฝึกซ้ำ</th><th>ทางเลือกเทิร์นคู่แข่ง</th><th>ทางเลือกเทิร์นถัดมา</th><th>พลิกชนะหลังเทิร์น 2</th><th>OTK เพิ่ม</th><th>มือทดสอบ</th>
<th>ชนะ</th><th>OTK</th><th>มือที่ใช้กฎ</th><th>เปลี่ยนที่จุดเดียวกัน</th><th>ชนะ / OTK ที่เปลี่ยนในคู่นี้</th><th>ผล</th></tr>{''.join(rows)}</table></div>
<p>รุ่น 0 ใช้กฎตั้งต้น {("จากรุ่น " + str(state["inherited"]["leader"])) if state.get("inherited") else "ของบอท"} รุ่นนำใช้สำหรับเปรียบเทียบเท่านั้น ไม่มีการติดตั้งหรือเผยแพร่อัตโนมัติ</p>
<small>ข้อมูลมือฝึกนับครั้งเดียวต่อมือ ผลค้นพบยังไม่ยืนยันว่าจะทำซ้ำได้ในมือใหม่ ความสุ่มของเกมยังมีผล
· เกมที่ปฏิเสธ {state['errors']} · แยกทางฝึกที่คู่แข่งตอบผิดซ้ำ {sum(map(len, state.get('rejectedBranches', {}).values()))}
· {html.escape(state.get("diagnostic", ""))}</small></aside></html>"""
    publish(root / "status.json", json.dumps(state, indent=2).encode(), True)
    publish(root / "Dashboard.html", report.encode("utf8"), True)


def selected(root):
    with closing(sqlite3.connect((root / "history.db").as_uri() + "?mode=ro", uri=True)) as db:
        state = read_state(db)
    path = folder(root, state["leader"])
    check(host.digest(path / "rules.txt") == state["leaderHash"], "Damaged comparison file")
    return state, path


if __name__ == "__main__":
    raise SystemExit(main())
