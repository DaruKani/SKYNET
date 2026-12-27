"""Replay the public post-Storm position with an isolated MDPro4 server.

The setup card constructs the observed board and ends the fixture at End Phase.
Use the default hold-response branch or --respond to let the Test opponent
chain DPE through the normal dispatcher. Fixture termination is artificial.
"""

import argparse
from collections import Counter
import importlib.util
import json
from pathlib import Path
import re
import shutil
import sqlite3
from types import SimpleNamespace
import zipfile


def load_module(name, path):
    spec = importlib.util.spec_from_file_location(name, path)
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


def fixture_main(main, harpie, synthetic_storm):
    """Keep the supplied list unchanged and front-load only the requested opening."""
    opening = ([1984618, 44649322, 92919429, 92919429, 80044027, 1984618] if harpie
               else [81260679, 84550369, 52105192, 79912449, 14532163, 27204311])
    remaining = list(main)
    if synthetic_storm:
        # Replace two Ash Blossoms and Maxx "C" in the private fixture only.
        if len(remaining) != 40 or Counter([14558127, 14558127, 23434538]) - Counter(remaining):
            raise ValueError("--synthetic-storm requires the bundled 40-card AI_Mikanko.ydk")
        for card in (14558127, 14558127, 23434538):
            remaining.remove(card)
        remaining.extend((52105192, 14532163, 27204311))
    missing = Counter(opening) - Counter(remaining)
    if missing:
        raise ValueError("missing opening cards " + str(dict(missing)) +
                         ". For the bundled AI_Mikanko.ydk, choose --harpie or --synthetic-storm.")
    for card in opening:
        remaining.remove(card)
    return opening + remaining


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    for name in ("bot-exe", "server", "data-root", "deck", "output-dir"):
        parser.add_argument("--" + name, type=Path, required=True)
    parser.add_argument("--baseline", type=Path)
    parser.add_argument("--respond", action="store_true")
    parser.add_argument("--harpie", action="store_true",
                        help="Replay the Diviner/Nadir hand into Cyber Slash and Amazoness Augusta")
    parser.add_argument("--synthetic-storm", action="store_true",
                        help="Stage the post-Storm opening using the bundled Diviner list")
    args = parser.parse_args()
    if args.harpie and (args.respond or args.synthetic_storm):
        parser.error("--respond and --synthetic-storm apply only to the post-Storm scenario")
    repo = Path(__file__).resolve().parents[4]
    smoke = load_module("mikanko_smoke", repo / "SKYNET/Tools/Skynet/native_smoke.py")
    decks = load_module("mikanko_deck", repo / "WindBot/Tools/fixture_deck.py")
    try:
        deck = decks.read_deck(args.deck)
        main_cards = fixture_main(deck["main"], args.harpie, args.synthetic_storm)
    except (OSError, ValueError) as error:
        parser.error(str(error))
    root = args.output_dir.resolve()
    root.mkdir(parents=True, exist_ok=False)
    inputs = root / "inputs"
    inputs.mkdir()
    source_db = args.data_root / "locales/en-US/cards.cdb"
    source_scripts = args.data_root / "script.zip"
    shutil.copy2(source_db, inputs / "cards.cdb")
    shutil.copy2(source_scripts, inputs / "script.zip")
    fixture = Path(__file__).with_name("mikanko_continuation_fixture.lua")
    fixture_id = 99999990
    with sqlite3.connect(inputs / "cards.cdb") as db:
        db.execute(
            "insert into datas select ?,ot,alias,setcode,type,atk,def,level,race,attribute,category "
            "from datas where id=89631139", (fixture_id,))
        db.execute("update datas set type=33 where id=?", (fixture_id,))
        columns = db.execute("pragma table_info(texts)").fetchall()
        values = [fixture_id, "Mikanko fixture", "Test-only initial state."] + [""] * (len(columns) - 3)
        db.execute("insert into texts values (" + ",".join("?" for _ in columns) + ")", values)
    with zipfile.ZipFile(inputs / "script.zip", "a") as archive:
        example = next(name for name in archive.namelist() if name.endswith("c60461804.lua"))
        setup = "local HARPIE_SCENARIO = %s\n" % str(args.harpie).lower()
        archive.writestr(example[:-len("c60461804.lua")] + "c%d.lua" % fixture_id,
                         setup + fixture.read_text(encoding="utf-8"))
    with zipfile.ZipFile(source_scripts) as original, zipfile.ZipFile(inputs / "script.zip") as staged:
        if any(original.read(name) != staged.read(name) for name in original.namelist()):
            raise RuntimeError("Existing card scripts differ from the selected host")

    target = inputs / "target.ydk"
    other = inputs / "opponent.ydk"
    decks.write_deck(target, main_cards, deck["extra"])
    enemy_extra = [63261835, 23965033] if args.harpie else [60461804]
    decks.write_deck(other, [fixture_id] + [89631139] * 4 + [24094653] + [89631139] * 34, enemy_extra)

    report = {
        "fixtureSha256": smoke.digest(fixture), "deckSha256": smoke.digest(args.deck), "harpie": args.harpie,
        "syntheticStorm": args.synthetic_storm, "stagedDeckSha256": smoke.digest(target),
        "scriptsSha256": smoke.digest(source_scripts), "databaseSha256": smoke.digest(source_db),
        "serverSha256": smoke.digest(args.server), "runs": {},
    }
    for label, executable in (("baseline", args.baseline), ("candidate", args.bot_exe)):
        if executable is None:
            continue
        case = root / label
        shutil.copytree(inputs, case / "inputs")
        settings = SimpleNamespace(
            server=args.server.resolve(), timeout=40, bot_exe=executable.resolve(),
            opponent_exe=args.bot_exe.resolve(), policy="Mikanko",
            opponent_policy="Test" if args.respond else "Zoodiac",
            policy_seed=20261116, train=False, policy_group="post-storm", model=None,
            agent=None, opponent_agent=None, shadow=False, explain=False,
        )
        # Test chooses turn order randomly. Retry only setups that failed to
        # reach the selected public state, keeping all receipts for diagnosis.
        for attempt in range(1, 7 if args.respond else 2):
            duel = smoke.run_duel(settings, case, attempt * 2 - 1, target, other)
            log_path = case / ("duel-%02d/client-0.log" % (attempt * 2 - 1))
            log = log_path.read_text(encoding="utf-8", errors="replace") if log_path.is_file() else ""
            if duel["status"] != "passed" or "(0 draw 1 card)" in log or not args.respond:
                break
        activated = log.split("(0 draw 1 card)", 1)
        first_turn = activated[-1].split("(Go to End)", 1)[0]
        main = first_turn.split("(Go to Main1)", 1)
        main_log = main[-1]
        checks = {
            "setup exposed DPE": "Destroyer Phoenix Enforcer" in log,
            "DPE present and unspent at Main1": len(activated) == 2 and
                "Destroyer Phoenix Enforcer from Extra move to MonsterZone" in activated[0] and
                "Destroyer Phoenix Enforcer activate effect" not in activated[0] + main[0],
            "Noble activated from Spell Zone": bool(re.search(
                r"0 's .*Noble Twins activate effect from SpellZone", main_log)),
            "equipped body or Ohime established": bool(re.search(
                r"0 's .*?(Hu-Li|Ha-Re|Ohime).*?move to MonsterZone", main_log)),
            "no Noble discarded from hand": not bool(re.search(
                r"0 's .*Noble Twins from Hand move to Grave", main_log)),
            "no fixture card reused in Main1": "Mikanko fixture" not in main_log,
            "no invalid response": bool(log) and not bool(re.search(
                r"Invalid card selection|Duel retry|Tick Error|Run Error|Unhandled Exception", log)),
        }
        if args.harpie:
            nadir = main_log.find("Nadir Servant activate effect")
            water = main_log.find("Mikanko Water Arabesque activate effect")
            checks = {
                "reconstructed live board": len(main) == 2 and "Cyber Slash Harpie Lady from Extra move to MonsterZone" in activated[0],
                "Nadir precedes Water": nadir >= 0 and (water < 0 or nadir < water),
                "N'tss removes Cyber Slash": "Elder Entity N'tss activate effect" in main_log and
                    "Cyber Slash Harpie Lady from MonsterZone move to Grave" in main_log,
                "Ceremony's Ohime established": bool(re.search(r"0 's .*Ohime .*from Hand move to MonsterZone", main_log)),
                "no invalid response": checks["no invalid response"],
            }
        elif args.respond:
            checks["DPE actually responded in Main1"] = bool(re.search(
                r"1 's .*Destroyer Phoenix Enforcer activate effect from MonsterZone", main_log))
        report["runs"][label] = {
            "binarySha256": smoke.digest(executable), "duel": duel, "checks": checks,
            "clientLog": str(log_path.relative_to(root)) if log_path.is_file() else None,
        }
        (root / "result.json").write_text(json.dumps(report, indent=2), encoding="utf-8")
        print(label, duel["status"], checks, flush=True)
    candidate = report["runs"]["candidate"]
    return 0 if candidate["duel"]["status"] == "passed" and all(candidate["checks"].values()) else 1


if __name__ == "__main__":
    raise SystemExit(main())
