"""Fixed-order Sky Striker behavior checks for the frozen SKYNET policy.

Run from the repository root. Requires the matching English database and
native Windows server. Synthetic opponents use no deck check and no shuffle.
"""
import argparse
import json
from pathlib import Path
import random
import re
import shutil
from types import SimpleNamespace

import native_smoke as host

RAYE, LINKAGE, ENGAGE, LEMN = 26077387, 9726840, 63166095, 34433770
SWORDS, OGRE = 72302403, 59438930
ROZE, ALEXANDRITE = 37351133, 43096270
ASH, BELLE, DROLL, MAXX, CROWN = 14558127, 73642296, 94145021, 23434538, 98829635
VISION, ANCHOR, DESIRES, FALLEN = 20508881, 98338152, 35261759, 30271097
ROTA, BLUE, HARPIE, CHIEF, RESCUE = 32807846, 89631139, 17101624, 50486289, 5059914

# Opening and any scripted draws, opponent policy, visible setup cards, deck targets.
CASES = {
    "raye-alone": ([RAYE, ASH, DROLL, CROWN, MAXX, BELLE], "SkyStriker2026", [], []),
    "raye-linkage": ([RAYE, LINKAGE, ASH, DROLL, CROWN, BELLE], "SkyStriker2026", [], []),
    "linkage-fuel": ([LINKAGE, LEMN, ASH, DROLL, CROWN, BELLE], "SkyStriker2026", [], []),
    "roze-linkage": ([LINKAGE, LEMN, ROZE, ASH, DROLL, BELLE], "SkyStriker2026", [], []),
    "swords": ([RAYE, VISION, ASH, OGRE, DROLL, BELLE], "Burn", [SWORDS], []),
    "zero-wall": ([RAYE, LINKAGE, ASH, DROLL, CROWN, BELLE], "MokeyMokey", [ALEXANDRITE], []),
    "harpie-draw": ([LEMN, ANCHOR, DROLL, DESIRES, ASH, VISION, RAYE, FALLEN], "MokeyMokey", [HARPIE], []),
    "ash-rota": ([ROTA, LINKAGE, LEMN, CROWN, DROLL, BELLE], "SkyStriker2026", [ASH], []),
    "droll": ([ENGAGE, LINKAGE, LEMN, ASH, CROWN, BELLE], "SkyStriker2026", [DROLL], []),
    "split-pop": ([LINKAGE, LEMN, ASH, DROLL, CROWN, BELLE], "MokeyMokey", [RESCUE], []),
    "war-chief": ([ANCHOR, DROLL, ROTA, FALLEN, RAYE, LINKAGE], "Test", [CHIEF], [RESCUE]),
    "engage-first": ([ENGAGE, ASH, DROLL, CROWN, MAXX, BELLE], "skynet", [RAYE, LINKAGE], []),
}


def stage(inputs, args):
    inputs.mkdir(parents=True)
    shutil.copy2(args.data_root / "script.zip", inputs / "script.zip")
    shutil.copy2(args.data_root / "locales/en-US/cards.cdb", inputs / "cards.cdb")
    main, extra = args.deck.read_text(encoding="utf-8-sig").split("#main")[1].split("#extra")
    return [int(x) for x in main.split()], extra.split("!side")[0].split()


def write_deck(path, cards, links):
    rows = ["#main", *map(str, cards), "#extra", *links, "!side"]
    path.write_text("\n".join(rows) + "\n", encoding="utf-8")


def fixture(inputs, args, opening, opponent, tail):
    remaining, links = stage(inputs, args)
    for code in opening:
        remaining.remove(code)
    # Preserve main and extra counts. The agent never receives the fixture order.
    write_deck(inputs / "target.ydk", opening + remaining, links)
    write_deck(inputs / "opponent.ydk", opponent + [BLUE] * (40 - len(opponent) - len(tail)) + tail, [])


def config(args, policy, group, seed):
    mirror = policy == "skynet"
    return SimpleNamespace(server=args.server.resolve(), timeout=60, bot_exe=args.skynet.resolve(),
                           opponent_exe=(args.skynet if mirror else args.windbot).resolve(),
                           policy="SKYNET", opponent_policy=policy, policy_seed=seed,
                           policy_group=group, agent="skynet", opponent_agent="skynet" if mirror else None,
                           train=False, model=None, shadow=False, explain=True,
                           sky_lab="route" if args.routes or args.sky_model else None,
                           sky_model=args.sky_model.resolve() if args.sky_model else None)


def paired_games(args, root, hashes):
    inputs = root / "inputs"
    main, links = stage(inputs, args)
    cfg = config(args, "SkyStriker2026", "skystriker-mirror", 20261219)
    rng = random.Random(args.order_seed)
    results = []
    for pair in range(args.pairs):
        paths = []
        for seat in range(2):
            order = main.copy()
            rng.shuffle(order)
            path = inputs / ("pair-%02d-seat-%d.ydk" % (pair + 1, seat))
            write_deck(path, order, links)
            paths.append(path)
        # Each seat keeps its original order as the agents exchange seats.
        for decks in (paths, paths[::-1]):
            number = len(results) + 1
            duel = host.run_duel(cfg, root, number, *decks)
            results.append(duel)
            print(number, duel["status"], duel.get("result"), duel.get("error", ""), flush=True)
            report = {"hashes": hashes, "orderSeed": args.order_seed, "games": results}
            (root / "report.json").write_text(json.dumps(report, indent=2) + "\n", encoding="utf-8")
    return int(any(game["status"] != "passed" for game in results))


def verify(name, log):
    turns = log.split("(Go to Draw)")[1:]
    failures = []

    def check(label, passed):
        if not passed:
            failures.append(label)

    def sequence(text, *events):
        offset = 0
        for event in events:
            found = text.find(event, offset)
            if found < 0:
                failures.append("missing or out of order: " + event)
                return
            offset = found + len(event)

    if len(turns) < 2:
        return ["missing second turn"]
    first, second = turns[:2]
    check("protocol", not re.search(r"MSG_RETRY|Duel retry|Invalid card selection|Tick Error|Run Error", log))
    check("blind Maxx C", 'Maxx "C" activate effect' not in first)
    if name == "engage-first":
        check("play first", "(1 draw 1 card)" in second)
        sequence(first, "Hornet Drones from Deck move to Hand", "Kagari from Extra move to MonsterZone",
                 "Engage! from Grave move to Hand", "Linkage! from Deck move to Hand",
                 "Hayate from Extra move to MonsterZone", "Zero from Extra move to MonsterZone",
                 "Engage! activate effect", "Lemnisgate! from Deck move to Hand", "(0 draw 1 card)",
                 "Lemnisgate! from Hand move to SpellZone")
        sequence(second, "Zero activate effect", "Roze from Deck move to MonsterZone",
                 "1 's Sky Striker Ace - Raye from MonsterZone move to Grave", "(Go to End)",
                 "Lemnisgate! activate effect", "1 's UnKnowCard from SpellZone move to Hand")
        return failures

    check("play second", "(0 draw 1 card)" in second)
    if name == "zero-wall":
        sequence(first, "Alexandrite Dragon from Hand move to MonsterZone")
        sequence(second, "Raye activate effect", "Zero from Extra move to MonsterZone",
                 "Zero from MonsterZone move to Grave", "Roze from Deck move to MonsterZone",
                 "Alexandrite Dragon from MonsterZone move to Grave", "(Go to BattleStart)",
                 "direct attack!!")
        check("reserve Zero for removal", "Linkage! from Deck move to Hand" not in second)
        return failures
    check("turn-two lethal", len(turns) == 2 and "(1 got damage , LifePoint left = 0)" in second)
    check("keep Ash in hand", "0 's Ash Blossom & Joyous Spring from Hand move to MonsterZone" not in second)
    if name == "roze-linkage":
        check("keep the main zones free during Kagari recovery", "Roze activate effect from Hand" not in second)
    if name in ("linkage-fuel", "roze-linkage", "ash-rota", "split-pop"):
        sequence(second, "Lemnisgate! from Hand move to SpellZone", "(Go to BattleStart)",
                 "Lemnisgate! from SpellZone move to Grave", "Linkage! from Grave move to Hand",
                 "Kagari direct attack!!", "Zero direct attack!!", "Zero activate effect",
                 "Raye direct attack!!", "Hayate direct attack!!")
        check("Roze attacks", "Roze direct attack!!" in second)
    else:
        sequence(second, "Raye direct attack!!", "Raye activate effect", "Zero direct attack!!",
                 "Linkage! activate effect", "Linkage! from Grave move to Hand", "Kagari direct attack!!",
                 "Linkage! activate effect", "Hayate direct attack!!")
    if name == "swords":
        sequence(first, "Swords of Revealing Light activate effect")
        sequence(second, "Vision activate effect", "Mystical Space Typhoon from Deck move to Hand",
                 "Mystical Space Typhoon activate effect", "Swords of Revealing Light from SpellZone move to Grave",
                 "Raye direct attack!!")
    elif name == "raye-alone":
        sequence(second, "Raye direct attack!!", "Linkage! from Deck move to Hand", "Zero direct attack!!")
    elif name == "ash-rota":
        sequence(second, "Reinforcement of the Army activate effect",
                 "1 's Ash Blossom & Joyous Spring activate effect", "Linkage! activate effect")
    elif name == "droll":
        sequence(second, "Raye from Deck move to Hand", "1 's Droll & Lock Bird activate effect", "Raye direct attack!!")
        check("no search through Droll", "Zero activate effect" not in second)
    elif name == "split-pop":
        sequence(second, "Zero activate effect", "1 's Amazoness Dramatic Rescue from SpellZone move to Grave")
    elif name == "harpie-draw":
        sequence(second, "Vision activate effect", "(0 draw 2 card)", "Lemnisgate! from Hand move to Grave",
                 "The Fallen & The Virtuous activate effect", "Harpie Lady - Alluring Dance from MonsterZone move to Grave",
                 "Raye direct attack!!")
        check("do not banish ten after finding the pilot", "Pot of Desires activate" not in second)
    elif name == "war-chief":
        check("War Chief set trigger", "Amazoness War Chief activate effect from MonsterZone" in first)
        sequence(second, "The Fallen & The Virtuous activate effect", "War Chief from MonsterZone move to Grave",
                 "Raye direct attack!!")
    return failures


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    for key in ("skynet", "windbot", "deck", "data-root", "server", "output"):
        parser.add_argument("--" + key, required=True, type=Path)
    parser.add_argument("--routes", action="store_true")
    parser.add_argument("--sky-model", type=Path)
    mode = parser.add_mutually_exclusive_group()
    mode.add_argument("--cases", nargs="+", choices=CASES, default=list(CASES))
    mode.add_argument("--pairs", type=int, help="run swapped full-deck pairs instead of fixed behavior checks")
    parser.add_argument("--order-seed", type=int, default=20261219, help="Python deck order only")
    args = parser.parse_args()
    if args.pairs is not None and args.pairs < 1:
        parser.error("--pairs must be positive")
    root = args.output.resolve()
    root.mkdir(parents=True, exist_ok=False)
    results = {}
    hashes = {k: host.digest(getattr(args, k)) for k in ("skynet", "windbot", "server", "deck")}
    hashes["script"] = host.digest(args.data_root / "script.zip")
    hashes["database"] = host.digest(args.data_root / "locales/en-US/cards.cdb")
    if args.pairs:
        return paired_games(args, root, hashes)
    for name in args.cases:
        opening, policy, opponent, tail = CASES[name]
        case = root / name
        inputs = case / "inputs"
        fixture(inputs, args, opening, opponent, tail)
        mirror = policy == "skynet"
        cfg = config(args, policy, "sky-striker:" + name, 20261107)
        # Host seat 1 wins the fixed RPS. SKYNET elects to play second.
        number = 1 if mirror else 2
        duel = host.run_duel(cfg, case, number, inputs / "target.ydk", inputs / "opponent.ydk")
        path = case / ("duel-%02d" % number) / ("client-%d.log" % (number - 1))
        log = path.read_text(encoding="utf-8", errors="replace") if path.exists() else ""
        failures = verify(name, log)
        if duel["status"] != "passed" or duel.get("result") != "win" and not mirror:
            failures.append(duel.get("error", "unexpected outcome"))
        timings = [int(t) for t in re.findall(r"\[SkyStriker\] rankUs=(\d+)", log)]
        results[name] = {"duel": duel, "failedChecks": failures, "rankUs": timings,
                         "turns": log.count("(Go to Draw)")}
        print(name, failures or "PASS", "max rank us", max(timings, default=None), flush=True)
        (root / "report.json").write_text(json.dumps({"hashes": hashes, "cases": results}, indent=2) + "\n",
                                          encoding="utf-8")
    return int(any(item["failedChecks"] for item in results.values()))


if __name__ == "__main__":
    raise SystemExit(main())
