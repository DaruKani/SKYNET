"""Game8-guided Sky Striker continuation search in isolated native duels."""
from collections import defaultdict
from contextlib import closing
import json
import re
import sqlite3
import sys

import sky_lab as lab
from sky_lab import digest, require

FORMAT = "sky-route-v1"
SELF = sys.modules[__name__]
# Local, fixture-checked branches. These are search priorities, never commands.
RAYE = ("Summon.26077387.", "Deploy.26077387.76072561", "Find.76072561.9726840",
        "Deploy.9726840.63288573", "Find.63288573.9726840", "Deploy.9726840.8491308")
LINK = ("SpellSet.", "Deploy.9726840.63288573", "Find.63288573.9726840",
        "Deploy.9726840.76072561", "Deploy.26077387.8491308")
ACCESS = ("Activate.63166095.", "Activate.32807846.", "Find.63166095.26077387",
          "Find.63166095.9726840", "Find.63166095.52340444", "Find.32807846.26077387")
BREAK = ("Clear.", "Activate.30271097.", "Activate.98338152.", "SpSummon.75147529.",
         "Find.63166095.98338152", "Deploy.9726840.76072561", "Activate.20508881.")
ACTION = re.compile(r"Battle|(?:Summon|SpSummon|SpellSet|Activate)\.[1-9]\d{0,8}\.-?\d{1,10}"
                    r"|(?:Find|Clear|Deploy|Discard|Pay)\.[1-9]\d{0,8}\.(?:[1-9]\d{0,8}|set)")


def parse(log, receipt, mode, version):
    row = lab.parse(log, receipt, mode, version, FORMAT)
    row["steps"] = []
    row["events"] = []
    for kind, data in re.findall(r"SKYROUTE_(STEP|EVENT) ([^\r\n]+)", log):
        if kind == "EVENT":
            row["events"].append([len(row["steps"]), data])
        else:
            node, ctx, pick, offers, state = data.split()
            row["steps"].append(dict(node=node, ctx=ctx, pick=int(pick), offers=offers.split(","),
                                     start=lab.snapshot(state)))
    validate(row, mode, version)
    return row


def validate(row, mode, version):
    require(row["choice"] is None and len(row["steps"]) <= 96 and len(row["events"]) <= 256,
            "Invalid route size or mixed experiment")
    lab.validate_game(row, mode, version)
    seen = set()
    for step in row["steps"]:
        lab.validate_fingerprint(step["node"])
        require(step["node"] not in seen and re.fullmatch(r"(Main|Battle)\.[a-zA-Z0-9.-]{1,300}", step["ctx"]),
                "Invalid route prefix")
        seen.add(step["node"])
        offers = step["offers"]
        require(1 <= len(offers) <= 16 and len(set(offers)) == len(offers) and
                all(ACTION.fullmatch(k) for k in offers), "Bad route offer")
        require(type(step["pick"]) is int and 0 <= step["pick"] < len(offers), "Bad route selection")
        lab.validate_state(step["start"])
    for position, event in row["events"]:
        require(type(position) is int and 0 <= position <= len(row["steps"]) and
                re.fullmatch(r"Response|Attack\.[1-9]\d{0,8}\.(direct|monster)", event), "Invalid event")


def lethal(g):
    return g["result"] == "win" and g["turn"] == 2 and g["end"]["enemy_lp"] == 0


def value(g):
    if not g["steps"]:
        return -10.
    # A real turn-two kill dominates a later victory. Never infer a kill
    # from theoretical ATK. Equal kills prefer fewer actions.
    if lethal(g):
        return 5.0 - len(g["steps"]) * .002
    return lab.utility(dict(g, choice=g["steps"][0]))


def overrides(row):
    return [(i, s["node"][:24], s["pick"]) for i, s in enumerate(row["steps"]) if s["pick"]]


def command(plan):
    return "route" + "".join(f"-{node}.{pick}" for _, node, pick in plan)


def aligned(rows, row):
    # Reject stochastic divergences before the chosen fork, even if both
    # games finished. The prefix hash includes all previous observed offers.
    if command(overrides(row)) != row["mode"]:
        return False
    if not overrides(row):
        return row is rows[0]
    index, _, _ = overrides(row)[-1]
    parent = next((r for r in rows if r["mode"] == command(overrides(row)[:-1])), None)
    if parent is None or len(parent["steps"]) <= index:
        return False
    a, b = parent["steps"], row["steps"]
    return (a[:index] == b[:index] and a[index] == dict(b[index], pick=0)
            and [e for e in parent["events"] if e[0] <= index] == [e for e in row["events"] if e[0] <= index])


def usable(rows):
    valid = []
    for row in rows:
        if aligned(valid or rows[:1], row):
            valid.append(row)
    return valid


def priority(step, key):
    state = step["start"]
    if state["blockers"] and key.startswith(BREAK):
        return 9
    if key.startswith(ACCESS):
        return 8
    starter = step["ctx"].split(".")[2]
    if key.startswith(LINK if starter == "Linkage" else RAYE):
        return 7
    if key.startswith(("Find.", "Deploy.", "Discard.", "Pay.", "Clear.")):
        return 5
    if key.startswith("SpellSet."):
        return 1
    return 4


def next_trial(rows):
    valid = usable(rows)
    if any(lethal(g) for g in valid):
        return None
    tried = {g["mode"] for g in rows}
    options = []
    for g in valid:
        path = overrides(g)
        if len(path) >= 12:
            continue
        after = path[-1][0] + 1 if path else 0
        for i, step in enumerate(g["steps"][after:], after):
            for j, key in enumerate(step["offers"][1:], 1):
                proposal = command(path + [(i, step["node"][:24], j)])
                if proposal in tried:
                    continue
                # Explore a continuation as well as sibling starters. Prefer
                # responses to actual interruptions over speculative back row.
                score = priority(step, key) + 2 * (step["start"]["responses"] > 0)
                depth = len(path)
                focus = depth > 0 if len(rows) % 2 == 0 else depth == 0
                options.append(((focus, score + value(g), -i, -j), proposal))
    return max(options)[1] if options else None


def validate_trials(rows, budget):
    require(type(budget) is int and 1 <= budget <= 12 and 1 <= len(rows) <= budget + 1, "Bad rollout count")
    for i, row in enumerate(rows):
        mode = next_trial(rows[:i]) if i else "route"
        require(mode is not None, "Unexpected branch")
        validate(row, mode, lab.SOURCE)
    require(len(rows) == budget + 1 or next_trial(rows) is None, "Incomplete search")


def key_for(step, pick, exact):
    offers = step["offers"]
    if exact:
        return "x" + digest(step["node"] + "|" + offers[pick])
    return "g" + digest(step["ctx"] + "|" + offers[0] + "|" + offers[pick])


def evidence(rows):
    # Back up the best completed continuation under each tried child.
    # A failed first detour can still lead to a winning second detour.
    valid = usable(rows)
    for child in valid[1:]:
        path = overrides(child)
        i, _, j = path[-1]
        parent = next(g for g in valid if g["mode"] == command(path[:-1]))
        best = max((g for g in valid if overrides(g)[:len(path)] == path), key=value)
        yield child["steps"][i], j, best, value(best) - value(parent)



def demonstrations(folder, meta):
    """Verified Game8 fixtures are teaching examples, never held-out trials."""
    import sky_striker_checks as checks
    doc = lab.load(folder / "report.json")
    for label, key in (("windbot", "windbot"), ("server", "server"), ("database", "cards.cdb"),
                       ("script", "script.zip")):
        require(doc["hashes"][label] == meta["hashes"][key], "Incompatible teaching inputs")
    lab.validate_fingerprint(doc["hashes"]["skynet"])
    rows = []
    seen = set()
    for name, (_, opponent, _, _) in checks.CASES.items():
        if opponent == "skynet":  # First-seat setup is outside turn-two training.
            continue
        entry = doc["cases"][name]
        case = folder / name
        require(lab.deck(case / "inputs/target.ydk")[2] == meta["deck"], "Teaching deck mismatch")
        log = (case / "duel-02/client-1.log").read_text(encoding="utf8", errors="replace")
        require(not entry["failedChecks"] and not checks.verify(name, log), f"Unverified demonstration {name}")
        row = parse(log, entry["duel"], "route", lab.SOURCE)
        require(row["result"] == "win" and row["steps"] and not overrides(row)
                and row["match"] not in seen, "Invalid reference demonstration")
        seen.add(row["match"])
        rows.append(row)
    return rows


def shared_step(step):
    fields = step["ctx"].split(".")
    if step["offers"][0].startswith("Deploy."):
        fields[1] = "Any"
        # Compare post-attack continuations when Linkage is still in hand.
        if fields[0] == "Battle" and fields[2] == "Linkage" and fields[9] == "":
            fields[3] = "Board"
            fields[7] = "Chain"
    elif fields[-1] == "Start" and fields[2] in ("Both", "Linkage"):
        # Draw and removal at entry, conditioned on having Linkage available.
        fields[1] = fields[2] = "Access"
        fields[4] = "Backrow"
        fields[5] = "Pilot"
        fields[7] = "Chain"
    return dict(step, ctx=".".join(fields))


def shared_keys(step, pick):
    contexts = [step["ctx"]]
    if ".Access." in contexts[0]:
        contexts = [contexts[0].replace("Access", opener).replace("Pilot", flag)
                    for opener, flag in (("Both", "raye"), ("Linkage", "link"))]
    for label, values in (("Any", ("Both", "Raye", "Linkage", "Engage", "Rota", "Dig")),
                          ("Board", ("wall", "body", "clear")), ("Chain", ("quiet", "reply")),
                          ("Backrow", ("back", "bare"))):
        if label in contexts[0]:
            contexts = [ctx.replace(label, v) for ctx in contexts for v in values]
    for ctx in contexts:
        yield key_for(dict(step, ctx=ctx), pick, False)


def fit(pairs, rules=None, examples=()):
    samples = defaultdict(list)
    protected = set()
    # Keep demonstrated decisions for equivalent current positions, across
    # different opening hands. Exact successful counterexamples still win.
    for example in examples:
        for step in example["steps"]:
            for j in range(1, len(step["offers"])):
                fields = step["ctx"].split(".")
                if step["offers"][0].startswith("Deploy."):
                    fields[1] = "Any"
                protected.update(shared_keys(dict(step, ctx=".".join(fields)), j))
    contexts = {}
    for pair in pairs:
        games = pair["games"]
        if lethal(games[0]):
            for step in games[0]["steps"]:
                for j in range(1, len(step["offers"])):
                    protected.add(key_for(step, j, False))
        by_hand = defaultdict(list)
        for step, j, best, gain in evidence(games):
            for exact in (True, False):
                state = step if exact else shared_step(step)
                key = key_for(state, j, exact)
                if not exact:
                    contexts[key] = state, j
                by_hand[key].append(gain)
        for key, gains in by_hand.items():
            samples[key].append(sum(gains) / len(gains))

    require(samples, "No matched branch. Increase --rounds or --budget.")
    weights = {}
    for key, gains in samples.items():
        gain = sum(gains) / len(gains)
        if key.startswith("x"):
            # Negative evidence vetoes a generalized rule on this exact prefix.
            weights[key] = min(2000, round(1000 * gain)) if gain > .075 else 0
        elif min(gains) >= 0 and gain >= .15 and sum(v > .075 for v in gains) >= 2:
            step, j = contexts[key]
            keys = set(shared_keys(step, j)) - protected
            for alias in keys:
                weights[alias] = min(1000, round(500 * gain))
            if keys and rules is not None:
                rules.append(dict(context=step["ctx"], baseline=step["offers"][0], candidate=step["offers"][j],
                                  hands=len(gains), meanGain=round(gain, 4)))
    require(0 < len(weights) <= 4096, "Route table too large. Use a smaller collection.")
    return weights


def identity(model):
    return digest("|".join([FORMAT, lab.POLICY, lab.SOURCE, model["deck"]] +
                           [f"{k}={v}" for k, v in sorted(model["weights"].items())]))


def render(game, names):
    events = defaultdict(list)
    for pos, name in game["events"]:
        events[pos].append(name)

    def label(key):
        def card(code):
            return names.get(code, code)
        if "." not in key:
            return key
        action, source, target = key.split(".")
        if action in ("Find", "Deploy", "Discard", "Clear", "Pay"):
            return f"{action} {card(target)} via {card(source)}"
        return action + " " + card(source) + (" " + target if action == "Attack" else "")

    parts = []
    for i, step in enumerate(game["steps"]):
        parts.extend(label(k) for k in events[i])
        parts.append(("*" if step["pick"] else "") + label(step["offers"][step["pick"]]))
    parts.extend(label(k) for k in events[len(game["steps"])])
    return " > ".join(parts)


def card_names(folder, meta):
    db = folder / "inputs/cards.cdb"
    require(lab.host.digest(db) == meta["hashes"]["cards.cdb"], "Database changed")
    with closing(sqlite3.connect(db.resolve().as_uri() + "?mode=ro", uri=True)) as con:
        return {str(i): name for i, name in con.execute("SELECT id, name FROM texts")}


def report(pairs, names, evaluation=False):
    rows = []
    for p in pairs:
        games = p["games"]
        valid = games if evaluation else usable(games)
        for arm, game in enumerate(games):
            steps = game["steps"]
            end = game["end"]
            rows.append(dict(opponent=p["opponent"], seed=p["seed"], arm=arm, aligned=game in valid,
                             starter=steps[0]["ctx"].split(".")[1] if steps else "",
                             changed=len(overrides(game)), result=game["result"], turn=game["turn"],
                             otk=lethal(game), enemy_lp=end["enemy_lp"], blockers=end["blockers"],
                             own_hand=end["hand"], own_field=end["back"] + end["bodies"],
                             responses=end["responses"], utility=round(value(game), 4) if steps else "",
                             route=render(game, names)))
    return rows


def train(folder, path, include, teacher=None):
    require(path.suffix == ".json" and not path.exists(), "Use a new candidate JSON path")
    pairs, runs, orders, matches = [], set(), set(), set()
    base = None
    for source in [folder, *include]:
        meta, group = lab.checked_pairs(source, SELF)
        if base is None:
            base = meta
        require(meta["run"] not in runs and all(base[k] == meta[k] for k in ("groups", "deck", "hashes")),
                "Repeated collection or inconsistent build, deck or groups")
        runs.add(meta["run"])
        for p in group:
            order = tuple(p["orders"])
            require(order not in orders, "Overlapping encounters across collections")
            orders.add(order)
            for game in p["games"]:
                require(game["match"] not in matches, "Repeated training game")
                matches.add(game["match"])
            pairs.append(p)
    rules = []
    examples = demonstrations(teacher, base) if teacher else []
    weights = fit(pairs, rules, examples)
    model = dict(format=FORMAT, policy=lab.POLICY, source=lab.SOURCE, deck=base["deck"], weights=weights,
                 teacher=lab.host.digest(teacher / "report.json") if teacher else None,
                 trainedGroups=sorted({p["group"] for p in pairs}), runs=sorted(runs), hashes=base["hashes"])
    model["version"] = identity(model)
    valid = [g for p in pairs for g in usable(p["games"])]
    summary = dict(version=model["version"], hands=len(pairs), demonstrations=len(examples), duels=len(matches), aligned=len(valid),
                   multipleChanges=sum(len(overrides(g)) > 1 for g in valid),
                   battleChanges=sum(any(s["pick"] and s["ctx"].startswith("Battle.") for s in g["steps"]) for g in valid),
                   afterResponse=sum(any(s["pick"] and s["start"]["responses"] for s in g["steps"]) for g in valid),
                   baselineOTK=sum(lethal(p["games"][0]) for p in pairs),
                   foundOTK=sum(lethal(g) for g in valid), exactPreferences=sum(k[0] == "x" and v > 0 for k, v in weights.items()),
                   transferable=len(rules), promoted=False)
    path.parent.mkdir(parents=True, exist_ok=True)
    if rules:
        lab.table(path.with_suffix(".rules.csv"), rules)
    lab.table(path.with_suffix(".routes.csv"), report(pairs, card_names(folder, base)))
    lab.write_new(path.with_suffix(".summary.json"), summary)
    lab.write_new(path, model)
    print(json.dumps(summary, indent=2), flush=True)
    return model


def evaluate(args, out):
    model = lab.load(args.model)
    require((model["format"], model["policy"], model["source"]) == (FORMAT, lab.POLICY, lab.SOURCE)
            and model["version"] == identity(model), "Incompatible route candidate")
    pairs = lab.run_rooms(args, out, model, SELF)
    meta = lab.load(out / "manifest.json")
    rows = report(pairs, card_names(out, meta), True)
    stats = dict(version=model["version"], hands=len(pairs), promoted=False,
                 changed=sum(bool(overrides(p["games"][1])) for p in pairs),
                 multipleChanges=sum(len(overrides(p["games"][1])) > 1 for p in pairs))
    for arm, name in enumerate(("baseline", "candidate")):
        games = [p["games"][arm] for p in pairs]
        stats[name] = dict(wins=sum(g["result"] == "win" for g in games),
                           losses=sum(g["result"] == "loss" for g in games),
                           draws=sum(g["result"] == "draw" for g in games),
                           otk=sum(lethal(g) for g in games))
    lab.table(out / "routes.csv", rows)
    lab.write_new(out / "summary.json", stats)
    print(json.dumps(stats, indent=2), flush=True)


def replay(args, out):
    """Check that a frozen policy can recover discovered kills without a fork script."""
    model = lab.load(args.model)
    require(model["format"] == FORMAT and model["version"] == identity(model), "Wrong model")
    out.mkdir(parents=True, exist_ok=False)
    inputs = out / "inputs"
    inputs.mkdir()
    sources = {"skynet": args.skynet, "windbot": args.windbot, "server": args.server,
               "script.zip": args.data / "script.zip", "cards.cdb": args.data / "locales/en-US/cards.cdb"}
    require({k: lab.host.digest(v) for k, v in sources.items()} == model["hashes"], "Input change")
    for name in ("script.zip", "cards.cdb"):
        lab.shutil.copy2(sources[name], inputs / name)
    hero = lab.deck(args.deck)
    require(model["deck"] == hero[2], "Deck mismatch")
    jobs = []
    for folder in [args.collection, *args.include]:
        m, pairs = lab.checked_pairs(folder, SELF)
        require(m["run"] in model["runs"] and m["hashes"] == model["hashes"], "Unknown collection")
        for p in pairs:
            games = usable(p["games"])
            if not lethal(games[0]) and any(lethal(g) for g in games):
                jobs.append((dict(m, stage="replay", run=lab.uuid.uuid4().hex), p, games[-1]))

    def worker(job):
        m, p, found = job
        key = p["opponent"]
        opponent = lab.deck(args.opponents / f"AI_{lab.TRAIN[key]}.ydk")
        pair = lab.one_pair(args, out, m, p["index"], key, hero, opponent, model, SELF)
        require(pair["orders"] == p["orders"], "Inputs differ from original encounter")
        ref, trial = pair["games"]
        return dict(seed=p["seed"], opponent=key, index=p["index"], baselineOTK=lethal(ref),
                    modelOTK=lethal(trial), changes=len(overrides(trial)),
                    recoveredPath=overrides(trial) == overrides(found),
                    baselineLP=ref["end"]["enemy_lp"], modelLP=trial["end"]["enemy_lp"])

    with lab.ThreadPoolExecutor(max_workers=args.workers) as pool:
        results = list(pool.map(worker, jobs))
    summary = dict(trainingReplayOnly=True, version=model["version"], results=results)
    lab.write_new(out / "summary.json", summary)
    print(json.dumps(summary, indent=2))


if __name__ == "__main__":
    lab.main(SELF)
