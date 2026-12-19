"""Real MDPro4 script-backed Sky Striker regression fixtures, not a strength test.

Inputs are explicit and copied to a new output directory. The tested deck's card
multiset is preserved; opponents are deliberately synthetic no-deck-check decks.
No installed game files are edited. Core RNG seed is not controllable here.
"""
import argparse
from collections import Counter
import importlib.util
import json
from pathlib import Path
import re
import random
import shutil
import sqlite3
from types import SimpleNamespace

RAYE, ROZE, ENGAGE, LINKAGE = 26077387, 37351133, 63166095, 9726840
LEMN, HORNET, ASH, DROLL, CROWN = 34433770, 52340444, 14558127, 94145021, 98829635
ZERO, KAGARI, HAYATE, UPSTART = 76072561, 63288573, 8491308, 70368879
BLUE_EYES = 89631139
VISION, DESIRES, ANCHOR, TALENT, FALLEN = 20508881, 35261759, 98338152, 25311006, 30271097
HARPIE = 17101624
# Fixed draws are test inputs only. Keep the full Sky Striker card multiset.
BRICK = [LEMN, ANCHOR, DROLL, DESIRES, TALENT]
# The ten cards following the Vision miss pay Desires in the host.
MISS = [VISION, ASH, 73642296]
BANISH = [CROWN, CROWN, 24299458, 24299458, 24299458, ASH, UPSTART, UPSTART, 23434538, 65681983]
DRAWS = {
    "vision-starter": [VISION, RAYE, FALLEN],
    "vision-desires-starter": MISS + BANISH + [RAYE, FALLEN],
    "vision-both-miss": MISS + BANISH + [ANCHOR, FALLEN, RAYE],
}
SCENARIOS = {
    "raye-only-otk": ([RAYE, ASH, DROLL, CROWN, 23434538], [BLUE_EYES] * 40, False),
    "raye-linkage-otk": ([RAYE, LINKAGE, ASH, DROLL, CROWN], [BLUE_EYES] * 40, False),
    "linkage-fuel-otk": ([LINKAGE, LEMN, ASH, DROLL, CROWN], [BLUE_EYES] * 40, False),
}


DEFAULT_SCENARIOS = ",".join(SCENARIOS)
for draw_case in DRAWS:
    SCENARIOS[draw_case] = (BRICK, [HARPIE] + [BLUE_EYES] * 39, False)


def load_module(name, path):
    spec = importlib.util.spec_from_file_location(name, path)
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


def inspect(path, names, name, opening):
    lines = [re.sub(r"^\[[^\]]+\] ", "", s) for s in
             path.read_text(encoding="utf-8", errors="replace").splitlines()]
    checks = []
    historical_route = {}
    def check(label, passed):
        checks.append({"name": label, "passed": bool(passed)})
    begin = lines.index("*********Bot Hand*********") if "*********Bot Hand*********" in lines else -1
    end = lines.index("*********Bot Spell*********", begin) if begin >= 0 else -1
    observed = Counter(lines[begin + 1:end]) if begin >= 0 else Counter()
    check("configured opening observed", observed == Counter(names[c] for c in opening))
    turn, moves, acts, attacks = 0, [], [], []
    turn_two_draws = []
    for index, line in enumerate(lines):
        if line == "(Go to Draw)": turn += 1
        if turn == 2 and re.fullmatch(r"\([01] draw \d+ card\)", line):
            turn_two_draws.append(line)
        m = re.fullmatch(r"\(([01]) 's (.+) from (\w+) move to (\w+)\)", line)
        if m: moves.append((index, turn, *m.groups()))
        a = re.fullmatch(r"\(([01]) 's (.+) activate effect from (\w+)\)", line)
        if a: acts.append((index, turn, *a.groups()))
        if "direct attack!!" in line: attacks.append((index, turn, line))
    def moved(code, before, after, player="0", at=None):
        return any(p == player and n == names[code] and b == before and a == after and
                   (at is None or t == at) for _, t, p, n, b, a in moves)
    check("no engine retry or runtime error", not any(re.search(
        r"MSG_RETRY|Duel retry|Invalid card selection|Fail to select|Tick Error|Run Error|Unhandled Exception", s, re.I) for s in lines))
    check("bot plays second", turn_two_draws[:1] == ["(0 draw 1 card)"])
    attack_names = [s for _, t, s in attacks if t == 2]
    if name in DRAWS:
        check("one public Harpie", any("phase turn=2 phase=Main1" in line and
              re.search(rf"enemy={HARPIE}@MonsterZone:\d+ enemyHandCount=", line) for line in lines))
        spells = [n for _, t, p, n, _ in acts if p == "0" and t == 2]
        plays = [n for _, t, p, n, b, a in moves if t == 2 and p == "0" and b == "Hand" and
                 a in ("SpellZone", "MonsterZone")]
        check("Vision before any set", plays[:1] == [names[VISION]] and spells[:1] == [names[VISION]])
        check("discard Lemnisgate", moved(LEMN, "Hand", "Grave", at=2))
        check("keep Anchor available", not moved(ANCHOR, "Hand", "Grave", at=2))
        check("Desires only after missing", spells.count(names[DESIRES]) == int(name != "vision-starter"))
        check("draws resolved", turn_two_draws.count("(0 draw 2 card)") ==
            (1 if name == "vision-starter" else 2))
        expected = [VISION] + ([] if name == "vision-starter" else [DESIRES]) + [FALLEN]
        check("draw then clear", spells[:len(expected)] == [names[c] for c in expected])
        cleared = next((i for i, t, p, n, b, a in moves if t == 2 and p == "1" and n == names[HARPIE]
                        and b == "MonsterZone" and a == "Grave"), None)
        if name == "vision-both-miss":
            check("no invented pilot", not moved(RAYE, "Hand", "MonsterZone", at=2))
            check("defense follows both draws and removal",
                  plays == [names[c] for c in expected + [ANCHOR]] and cleared is not None and
                  any("phase turn=2 phase=End" in s and f"backrow={ANCHOR}@" in s for s in lines))
            return {"passed": all(c["passed"] for c in checks), "checks": checks, "turns": turn}
        first_attack = next((i for i, t, _ in attacks if t == 2), None)
        check("Harpie cleared before first attack",
              cleared is not None and first_attack is not None and cleared < first_attack)
        check("summon the drawn pilot", moved(RAYE, "Hand", "MonsterZone", at=2))
    check("Zero summoned during lethal turn", moved(ZERO, "Extra", "MonsterZone", at=2))
    check("Kagari summoned during lethal turn", moved(KAGARI, "Extra", "MonsterZone", at=2))
    check("at least four attacks on turn two", len(attack_names) >= 4)
    check("opponent defeated on turn two", any(
        "(1 got damage , LifePoint left = 0)" in s for s in lines) and turn == 2)
    if name == "raye-only-otk":
        check("hold Maxx C on an empty opposing turn", not any(
            t == 1 and p == "0" and n == names[23434538] for _, t, p, n, _ in acts))
        check("Raye attacks before Zero", attack_names[:2] == [
            '(' + names[c] + ' direct attack!!)' for c in (RAYE, ZERO)])
    if name == "linkage-fuel-otk":
        check("Kagari attacks before Zero", attack_names[:2] == [
            '(' + names[c] + ' direct attack!!)' for c in (KAGARI, ZERO)])
        check("Raye and Roze attack after Zero", all(
            '(' + names[c] + ' direct attack!!)' in attack_names[2:]
            for c in (RAYE, ROZE)))
    return {"passed": all(c["passed"] for c in checks), "checks": checks, "turns": turn,
            "historical_route_observations": historical_route}


def audit_mirror(path, names):
    """Observable regressions only; do not infer legality or strength from a win."""
    lines = [re.sub(r"^\[[^\]]+\] ", "", s) for s in
             path.read_text(encoding="utf-8", errors="replace").splitlines()]
    failures, lemma_returns = [], []
    pending_linkage, pairs, recycled, turns, order = False, None, 0, 0, None
    recommendation = None
    for index, line in enumerate(lines, 1):
        if line == "(Go to Draw)":
            turns += 1
        if turns == 2 and order is None and re.fullmatch(r"\([01] draw 1 card\)", line):
            order = "second" if line.startswith("(0") else "first"
        if "route=" in line:
            recommendation = line.split("route=", 1)[1].split(" > ", 1)[0]
        if line == "(Go to End)" and recommendation and recommendation.startswith(
                ("Normal Raye", "Normal Roze", "Pot of Desires", "Linkage fuel")):
            failures.append({"line": index, "reason": "unexecuted recommended root: " + recommendation})
        if re.match(r"\([01] 's .+ (?:activate effect|from )", line) or line.startswith("(Go to "):
            recommendation = None
        if line == "(0 's %s activate effect from SpellZone)" % names[LINKAGE]:
            if pending_linkage:
                failures.append({"line": index, "reason": "duplicate unresolved own Linkage"})
            pending_linkage = True
        if line == "(0 's %s from SpellZone move to Grave)" % names[LINKAGE]:
            pending_linkage = False
        match = re.search(r"Lemnisgate: recycle pairs=(\d+), useful bounces=(\d+)", line)
        if match:
            pairs, useful = map(int, match.groups())
            recycled = 0
            if pairs < 2 or useful < 1:
                failures.append({"line": index, "reason": "Lemnisgate without a payable bounce"})
        if pairs is not None and re.fullmatch(r"\(0 's .+ from Grave move to (?:Extra|Deck)\)", line):
            recycled += 1
        if pairs is not None and line == "(0 's %s from SpellZone move to Grave)" % names[LEMN]:
            lemma_returns.append({"line": index, "pairs": pairs, "returnedCards": recycled})
            if recycled != 2 * pairs:
                failures.append({"line": index, "reason": "Lemnisgate returned a different number than planned"})
            pairs = None
        if re.search(r"MSG_RETRY|Duel retry|Invalid card selection|Fail to select|Tick Error|Run Error|Unhandled Exception", line, re.I):
            failures.append({"line": index, "reason": line})
    return {"passed": not failures, "failures": failures, "turnOrder": order,
            "lemnisgateReturns": lemma_returns}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    for arg in ("bot-exe", "data-root", "server", "deck", "output-dir"):
        parser.add_argument("--" + arg, type=Path, required=True)
    parser.add_argument("--scenarios", default=DEFAULT_SCENARIOS)
    parser.add_argument("--mirror-games", type=int, default=0, help="Even count; paired, fixed deck permutations")
    parser.add_argument("--seed", type=int, default=20261107)
    args = parser.parse_args()
    chosen = [s for s in args.scenarios.split(",") if s]
    if set(chosen) - SCENARIOS.keys(): parser.error("unknown scenario")
    if args.mirror_games < 0 or args.mirror_games % 2: parser.error("mirror-games must be nonnegative and even")
    if not chosen and not args.mirror_games: parser.error("select at least one test")
    repo = Path(__file__).resolve().parents[4]
    smoke = load_module("sky_native_smoke", repo / "SKYNET/Tools/Skynet/native_smoke.py")
    deck_tools = load_module("sky_deck_tools", repo / "WindBot/Tools/fixture_deck.py")
    for attr in ("bot_exe", "data_root", "server", "deck"):
        setattr(args, attr, getattr(args, attr).resolve(strict=True))
    root = args.output_dir.resolve()
    root.mkdir(parents=True, exist_ok=False)
    shutil.copytree(args.bot_exe.parent, root / "runtime")
    inputs = root / "inputs"
    inputs.mkdir()
    for src, dst in [(args.server, "ygoserver.dll"), (args.data_root / "script.zip", "script.zip"),
                     (args.data_root / "locales/en-US/cards.cdb", "cards.cdb"), (args.deck, "source.ydk")]:
        shutil.copy2(src, inputs / dst)
    with sqlite3.connect((inputs / "cards.cdb").as_uri() + "?mode=ro", uri=True) as db:
        names = dict(db.execute("select id,name from texts"))
    deck = deck_tools.read_deck(args.deck)
    source_files = [Path(__file__).resolve(), Path(deck_tools.__file__), Path(smoke.__file__),
                    repo / "WindBot/Game/AI/Decks/SkyStriker2026Executor.cs"]
    result = {"format": "skystriker-native-v1", "coreSeed": None, "noShuffle": True,
              "noDeckCheck": True, "binarySha256": smoke.digest(root / "runtime" / args.bot_exe.name),
              "deckPermutationSeed": args.seed,
              "sourceHashes": {str(p.relative_to(repo)): smoke.digest(p) for p in source_files},
              "inputHashes": {p.name: smoke.digest(p) for p in inputs.iterdir()}, "scenarios": [], "mirror": []}
    original_launch = smoke.launch
    for name in chosen:
        opening, opponent, first = SCENARIOS[name]
        case = root / name
        shutil.copytree(inputs, case / "inputs")
        remaining = list(deck["main"])
        for code in opening: remaining.remove(code)
        # Fix the top of the remaining deck without revealing it to the bot.
        fixed = DRAWS.get(name, [73642296])
        for code in fixed:
            remaining.remove(code)
        remaining = fixed + remaining
        target = case / "inputs/target.ydk"
        other = case / "inputs/opponent.ydk"
        deck_tools.write_deck(target, opening + remaining, deck["extra"])
        deck_tools.write_deck(other, opponent, [])
        def launch(command, cwd, log):
            # Win RPS so Sky Striker chooses second against the dummy.
            if not first and "Name=SkynetQA" in command:
                command = ["Hand=3" if arg == "Hand=1" else arg for arg in command]
            return original_launch(command, cwd, log)
        smoke.launch = launch
        settings = SimpleNamespace(server=inputs / "ygoserver.dll", timeout=90,
            bot_exe=root / "runtime" / args.bot_exe.name, opponent_exe=root / "runtime" / args.bot_exe.name,
            policy="SkyStriker2026", opponent_policy="MokeyMokey" if name in DRAWS else "SkyStriker2026",
            policy_seed=20261107,
            train=False, policy_group="skystriker-fixture:" + name, model=None,
            agent=None, opponent_agent=None, shadow=False, explain=False)
        duel = smoke.run_duel(settings, case, 1, target, other)
        trace = inspect(case / "duel-01/client-0.log", names, name, opening)
        row = {"name": name, "duel": duel, "trace": trace,
               "passed": duel["status"] == "passed" and trace["passed"]}
        result["scenarios"].append(row)
        result["passed"] = all(r["passed"] for r in result["scenarios"])
        (root / "result.json").write_text(json.dumps(result, indent=2) + "\n", encoding="utf-8")
        print(name + ": " + ("PASS" if row["passed"] else "FAIL") + " " + "; ".join(
            c["name"] for c in trace["checks"] if not c["passed"]), flush=True)
    smoke.launch = original_launch
    mirror = root / "mirror"
    if args.mirror_games:
        shutil.copytree(inputs, mirror / "inputs")
    for number in range(1, args.mirror_games + 1):
        paths = []
        for side in range(2):
            cards = list(deck["main"])
            random.Random(args.seed + ((number - 1) // 2) * 2 + side).shuffle(cards)
            path = mirror / "inputs" / ("duel-%02d-side-%d.ydk" % (number, side))
            deck_tools.write_deck(path, cards, deck["extra"])
            paths.append(path)
        settings = SimpleNamespace(server=inputs / "ygoserver.dll", timeout=90,
            bot_exe=root / "runtime" / args.bot_exe.name, opponent_exe=root / "runtime" / args.bot_exe.name,
            policy="SkyStriker2026", opponent_policy="SkyStriker2026", policy_seed=args.seed,
            train=False, policy_group="skystriker-mirror", model=None,
            agent=None, opponent_agent=None, shadow=False, explain=False)
        duel = smoke.run_duel(settings, mirror, number, *paths)
        audits = [audit_mirror(mirror / ("duel-%02d" % number) / ("client-%d.log" % side), names)
                  for side in range(2)]
        target_log = (number - 1) % 2
        row = {"duel": duel, "deckHashes": [smoke.digest(p) for p in paths], "audits": audits,
               "designatedClientLog": "client-%d.log" % target_log,
               "designatedTurnOrder": audits[target_log]["turnOrder"],
               "turnOrderSource": "inferred from public turn-two draw, not lobby seat",
               "passed": duel["status"] == "passed" and all(a["passed"] for a in audits)}
        result["mirror"].append(row)
        result["passed"] = all(r["passed"] for r in result["scenarios"] + result["mirror"])
        (root / "result.json").write_text(json.dumps(result, indent=2) + "\n", encoding="utf-8")
        print("mirror %d: %s" % (number, "PASS" if row["passed"] else "FAIL"), flush=True)
    return 0 if result["passed"] else 1


if __name__ == "__main__":
    raise SystemExit(main())
