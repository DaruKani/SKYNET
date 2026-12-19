"""Check Shaddoll's actual opening and follow-up in isolated MDPro4 duels."""
import argparse
from concurrent.futures import ProcessPoolExecutor
import csv
import json
import sqlite3
from pathlib import Path
import shutil
import sys
from types import SimpleNamespace
from unittest.mock import patch

ROOT = Path(__file__).resolve().parents[4]
sys.path[:0] = [str(ROOT / "WindBot/Tools"), str(ROOT / "SKYNET/Tools/Skynet")]
import fixture_deck
import native_smoke

SCHEIREN = [77723643, 84192580, 572850, 51023024, 4939890]
MILL = [30328508, 34950192, 61345801]
CASES = {
    "lev": [34950192, 14558127, 23434538, 94145021, 97268402],
    "lev-scheiren": [572850, 34950192, 61345801, 95515789, 84192580],
    "lev-hedgehog": [34950192, 6498706, 4939890, 95515789, 21011044],
    "lev-hedgehog-wendi": [34950192, 4939890, 51023024, 94145021, 97268402],
    "lev-hedgehog-ariel": [34950192, 4939890, 97518132, 94145021, 97268402],
    "ash-void": [28985331, 1498449, 30328508, 42141493, 61345801],
    "passive": SCHEIREN + MILL,
    "schism-lock": [21011044, 572850, 23912837, 4939890, 14558127, 94145021, 61345801, 84192580],
    "dance": [97268402, 44394295, 51023024, 28985331, 95515789, 61345801, 61345801],
    "k9-knight": [28985331, 1498449, 84192580, 77723643, 4939890],
    "k9-draw": SCHEIREN + MILL,
    "k9-mill": SCHEIREN + [97268402] + MILL,
}
WENDIK = "Reeshaddoll Wendikuruhu"
WINDA = "El Shaddoll Winda"
MESH = "El Shaddoll Meshachrer"
GRYSTA = "Tohushaddoll Grysta"
SQUAMATA = "Shaddoll Squamata"
EL = "El Shaddoll Fusion"
SCHISM = "Shaddoll Schism"


def opening_matrix():
    main = fixture_deck.read_deck(ROOT / "WindBot/Decks/AI_Shaddoll2025.ydk")["main"]
    lev = 34950192
    traps = [14558127, 23434538, 94145021, 97268402, 84192580, 42141493]
    cases = {}
    for card in dict.fromkeys(main):
        fillers = [c for c in traps if c != card]
        cases[f"single-{card}"] = [card] + fillers[:4]
        cases[f"lev-{card}"] = [lev, card] + fillers[:3]
    for card in [3717252, 95072744, 77723643, 30328508, 97518132, 51023024, 4939890]:
        cases[f"void-{card}"] = [61345801, card] + traps[:3]
    return cases


def check_matrix_board(first, second, row):
    monsters = row["monstersAfterTurnOne"]
    spells = row["spellsAfterTurnOne"]
    row["controlCore"] = (WENDIK in monsters and SCHISM in spells and EL in spells and
                          any(card in monsters for card in [GRYSTA, SQUAMATA, "Shaddoll Dragon"]))
    row["referenceBoard"] = (
        all(card in monsters for card in [WENDIK, "Naelshaddoll Ariel", SQUAMATA])
        and all(card in spells for card in ["Lev Shaddoll Fusion", SCHISM, EL])
        and "Ariel change position to FaceUp" in first
        and SQUAMATA + " from Removed move to MonsterZone" in first
        and SQUAMATA + " change position to FaceUp" not in first
        and 0 <= first.rfind(EL + " from Hand move to SpellZone") < first.rfind(SCHISM + " from Hand move to SpellZone"))
    after_schism = second.partition(SCHISM + " activate effect")[2].partition(WINDA + " from Extra move to MonsterZone")
    row["windaFollowup"] = (bool(after_schism[1]) and after_schism[0].count("from Grave move to Removed") >= 2
                            and WINDA in row["monstersAfterTurnTwo"]
                            and SQUAMATA in row["monstersAfterTurnTwo"]
                            and SQUAMATA + " change position to FaceUp" not in second)


def ordered(log, *events):
    offset = 0
    for event in events:
        pos = log.find(event, offset)
        if pos < 0:
            raise ValueError(f"Missing or out of order: {event}")
        offset = pos + len(event)


def zone(turn, name, end):
    cards = turn.split("*********Bot " + name + "*********", 1)[1].split("*********" + end, 1)[0]
    return sorted(s.strip() for s in cards.splitlines() if s.strip())


def verify(case, path, row):
    lines = path.read_text(encoding="utf-8", errors="replace").splitlines()
    text = "\n".join(line.partition("] ")[2] for line in lines)
    first, second, third = text.split("(Go to Draw)")[1:4]
    row["opening"] = zone(first, "Hand", "Bot Spell")
    row["monstersAfterTurnOne"] = zone(second, "Monster", "Finish")
    row["spellsAfterTurnOne"] = zone(second, "Spell", "Bot Monster")
    row["monstersAfterTurnTwo"] = zone(third, "Monster", "Finish")
    row["events"] = [s for s in (first + second).splitlines() if s.startswith("(")]
    if case not in CASES:
        check_matrix_board(first, second, row)
        return
    if case == "ash-void":
        ordered(first, "Void Unleashing activate effect from SpellZone",
                "Ash Blossom & Joyous Spring activate effect from Hand",
                MESH + " from Extra move to MonsterZone", MESH + " activate effect from MonsterZone",
                "Lev Shaddoll Fusion from Deck move to Hand", "Dracotail Faimena activate effect from Hand",
                WINDA + " from Extra move to MonsterZone")
        if WINDA not in row["monstersAfterTurnOne"] or SQUAMATA not in row["monstersAfterTurnOne"]:
            raise ValueError("Lost Winda or the revived Squamata after Ash stopped Void")
        if "Lev Shaddoll Fusion" not in row["spellsAfterTurnOne"]:
            raise ValueError("Mesh search did not lead to a live Lev")
        return
    if case == "dance":
        ordered(second, "Forbidden Spell Dance activate effect", "Effect Veiler activate effect",
                "Alluring Dance activate effect from Hand", SCHISM + " activate effect",
                WINDA + " from Extra move to MonsterZone", "Alluring Dance from Hand move to MonsterZone",
                "Confirm 1's Hand card: Amazoness Fighter - Instant Kill Dance")
        if WINDA not in row["monstersAfterTurnTwo"] or WENDIK not in row["monstersAfterTurnTwo"]:
            raise ValueError("Lost the lock or the Flip engine")
        if "Instant Kill Dance from Hand move to MonsterZone" in second:
            raise ValueError("Fighter still extended through Winda")
        return
    if case == "k9-knight":
        ordered(first, "Infernoid Evil activate effect from Grave", '"Ripper" activate effect from MonsterZone',
                "Faimena activate effect from Hand", "Apkallone from Extra move to MonsterZone",
                "Wendi from Deck move to Hand", "Hedgehog from Grave move to MonsterZone",
                "Apkallone from MonsterZone move to Grave", WENDIK + " from Extra move to MonsterZone",
                SCHISM + " from Deck move to Hand", "Wendi from Hand move to Grave",
                "Wendi activate effect from Grave", "Ariel from Deck move to MonsterZone",
                "Ariel change position to FaceUpDefence", "Hedgehog change position to FaceDownDefence",
                GRYSTA + " from Removed move to MonsterZone", SCHISM + " from Hand move to SpellZone")
        board = first.partition("[Shaddoll/BOARD] turn=1 field=")[2].partition(" end")[0]
        positions = {tuple(slot.split(":")[:3]) for slot in board.split(",")}
        if not {("4939890", "4", "8"), ("95072744", "4", "8"), ("8852158", "4", "4"),
                ("21011044", "8", "10")}.issubset(positions):
            raise ValueError("Expected face-down Hedgehog and Grysta, face-up Wendikuruhu and set Schism")
        ordered(second, SCHISM + " activate effect", WINDA + " from Extra move to MonsterZone",
                WENDIK + " activate effect", '"Ripper" change position to FaceDownDefence')
        return
    if case == "schism-lock":
        ordered(first, "Scheiren activate effect from Hand", 'Maxx "C" activate effect from Hand',
                "Ash Blossom & Joyous Spring activate effect from Hand", "Scheiren from Hand move to MonsterZone",
                "Hedgehog from Hand move to Grave", "Droll & Lock Bird from Deck move to Grave",
                "Void Unleashing from Deck move to Grave", "Purulia from Deck move to Grave",
                "Wendi from Deck move to Hand", "Wendi from Hand move to MonsterZone")
        board = ["Reeshaddoll Wendi", "Tearlaments Scheiren"]
        if row["spellsAfterTurnOne"] != sorted([SCHISM, "Resh Shaddoll Incarnation"]):
            raise ValueError("Missing Schism or Resh")
        ordered(second, "Reinforcement of the Army activate effect", SCHISM + " activate effect",
                WINDA + " from Extra move to MonsterZone", "Go to End")
        for move in ("572850 MonsterZone>Removed", "4939890 Grave>Removed"):
            if "[Shaddoll/RESOLVED] 21011044 -> " + move not in second:
                raise ValueError("Wrong Schism material: expected " + move)
        if (row["monstersAfterTurnTwo"] != sorted(["Reeshaddoll Wendi", WINDA]) or
                "Wendi change position" in second or "51023024:4:8:0:0" not in second.partition("[Shaddoll/BOARD] turn=2")[2]):
            raise ValueError("Expected Winda with Wendi still set")
    elif case == "lev-scheiren":
        check_matrix_board(first, second, row)
        ordered(first, MESH + " from Extra move to MonsterZone", "Void Unleashing activate effect",
                MESH + " from MonsterZone move to Grave", "Construct from Extra move to MonsterZone",
                WENDIK + " from Extra move to MonsterZone")
        if not row["referenceBoard"] or not row["windaFollowup"]:
            raise ValueError("Expected Lev control board followed by Schism Winda")
        return
    elif case.startswith("lev-hedgehog"):
        check_matrix_board(first, second, row)
        if case == "lev-hedgehog":
            ordered(first, "Lev Shaddoll Fusion from Hand move to SpellZone",
                    "Apkallone from Extra move to Grave", SQUAMATA + " from Hand move to Grave",
                    GRYSTA + " from Deck move to Grave", MESH + " from Extra move to MonsterZone",
                    "Void Unleashing from Deck move to Hand", MESH + " from MonsterZone move to Grave",
                    "Construct from Extra move to MonsterZone", "Incarnation from Deck move to Grave",
                    "Void Unleashing activate effect", "Confirm 0's Hand card: " + SCHISM,
                    "Hedgehog from Hand move to Grave", "Ariel from Deck move to Hand")
            for event in ("51023024 Deck>Hand", "6417578 Deck>Hand", "4939890 Hand>Grave"):
                if "[Shaddoll/RESOLVED] 61345801 -> " + event not in first:
                    raise ValueError("Wrong Void resolution: " + event)
        ordered(first, "Wendi from Hand move to Grave", WENDIK + " from Extra move to MonsterZone",
                EL + " from Grave move to Hand", "Ariel from Hand move to MonsterZone",
                "Ariel change position to FaceUp", SQUAMATA + " from Removed move to MonsterZone",
                EL + " from Hand move to SpellZone", SCHISM + " from Hand move to SpellZone", "Go to End")
        if not row["referenceBoard"] or not row["windaFollowup"]:
            raise ValueError("Drawn Hedgehog lost the Lev board or Winda follow-up")
        for turn, log in ((1, first), (2, second)):
            snapshot = log.partition(f"[Shaddoll/BOARD] turn={turn} field=")[2].partition(" end")[0]
            if "30328508:4:8:0:0" not in snapshot:
                raise ValueError(f"Squamata is not set at end of turn {turn}")
        return
    elif case == "lev":
        ordered(first, "Lev Shaddoll Fusion from Hand move to SpellZone",
                "Apkallone from Extra move to Grave", SQUAMATA + " from Hand move to Grave",
                GRYSTA + " from Deck move to Grave", MESH + " from Extra move to MonsterZone",
                "Void Unleashing from Deck move to Hand", MESH + " from MonsterZone move to Grave",
                "Construct from Extra move to MonsterZone", "Hedgehog from Deck move to Grave",
                "Wendi from Deck move to Hand", "Void Unleashing from Hand move to SpellZone",
                EL + " from Hand move to SpellZone", WENDIK + " from Extra move to MonsterZone",
                EL + " from Grave move to Hand", "Ariel change position to FaceUp",
                SQUAMATA + " from Removed move to MonsterZone", EL + " from Hand move to SpellZone",
                SCHISM + " from Hand move to SpellZone", "Go to End")
        board = [WENDIK, SQUAMATA, "Naelshaddoll Ariel"]
        if row["spellsAfterTurnOne"] != sorted([EL, SCHISM, "Lev Shaddoll Fusion"]):
            raise ValueError("Lev or one of the two backrow cards is missing")
        ordered(second, SCHISM + " activate effect", "from Grave move to Removed",
                "from Grave move to Removed", WINDA + " from Extra move to MonsterZone", "Go to End")
        if row["monstersAfterTurnTwo"] != sorted(board + [WINDA]) or any(
                s in second for s in [SQUAMATA + " change position", EL + " activate effect",
                                      SQUAMATA + " from MonsterZone"]):
            raise ValueError("Schism failed to preserve the quiet-turn control board")
    else:
        ordered(first, "Scheiren activate effect from Hand", "Scheiren from Hand move to MonsterZone")
        if case.startswith("k9"):
            ordered(first, "Izuna activate effect from Hand", "Purulia activate effect from Hand",
                    "Izuna from Hand move to MonsterZone", "(0 draw 1 card)", "Scheiren from Hand move",
                    "Lupis from Deck move to Grave", GRYSTA + " from Deck move to Grave")
        if case == "k9-draw":
            ordered(first, SQUAMATA + " from Hand move to Grave", GRYSTA + " activate effect from Grave",
                    MESH + " from Extra move to MonsterZone", "Lev Shaddoll Fusion from Deck move to Hand",
                    "Infernoid Evil activate effect", '"Ripper" activate effect',
                    MESH + " from MonsterZone move to Grave", WINDA + " from Extra move to MonsterZone")
            ordered(first, WINDA + " from Extra move to MonsterZone", "Shaddoll Dragon from Hand move to MonsterZone")
            ordered(third, "Shaddoll Dragon activate effect from MonsterZone", '"Ripper" become target',
                    "from MonsterZone move to Extra")
            row["turnThreeEvents"] = [s for s in third.splitlines() if s.startswith("(")]
            board = ["Tearlaments Scheiren", WINDA, "Shaddoll Dragon"]
        else:
            ordered(first, "Wendi from Hand move to Grave", SQUAMATA + " from Deck move to Grave",
                    GRYSTA + " from Deck move to MonsterZone", GRYSTA + " from Deck move to Grave",
                    GRYSTA + " from Grave move to Removed", "Wendi from Grave move to Removed",
                    WENDIK + " from Extra move to MonsterZone", "Shaddoll Dragon from Hand move to MonsterZone")
            if case == "k9-mill":
                ordered(first, WENDIK + " activate effect", '"Ripper" from Extra move to MonsterZone',
                        '"Ripper" change position to FaceDown')
            board = ["Tearlaments Scheiren", GRYSTA, WENDIK, "Shaddoll Dragon"]
        if "Ariel from Deck move to Grave" in first:
            raise ValueError("Ariel displaced control")
    if row["monstersAfterTurnOne"] != sorted(board):
        raise ValueError(f"Expected turn-one monsters {sorted(board)}")


def run_case(args, case, opening):
    root = args.output / case
    inputs = root / "inputs"
    inputs.mkdir(parents=True)
    for source in [args.data_root / "script.zip", args.data_root / "locales/en-US/cards.cdb", args.server]:
        shutil.copy2(source, inputs / source.name)
    deck = fixture_deck.read_deck(ROOT / "WindBot/Decks/AI_Shaddoll2025.ydk")
    for card in opening:
        deck["main"].remove(card)
    target, other = inputs / "target.ydk", inputs / "other.ydk"
    fixture_deck.write_deck(target, opening + deck["main"], deck["extra"])
    k9 = case.startswith("k9")
    lock = case == "schism-lock"
    dance = case == "dance"
    ash = case == "ash-void"
    if ash:
        fixture_deck.write_deck(other, [14558127] + [89631139] * 39, [])
    elif dance:
        fixture_deck.write_deck(other, [70612015, 17101624] + [89631139] * 35 +
                                [44618916, 5059914, 5059914], [])
    elif lock:
        fixture_deck.write_deck(other, [23434538, 32807846] + [89631139] * 37 + [28985331], [])
    elif k9:
        fixture_deck.write_deck(other, [92248362] + [89631139] * 38 + [91025875], [27420823])
    else:
        fixture_deck.write_deck(other, [89631139] * 40, [])
    settings = SimpleNamespace(
        server=inputs / args.server.name, timeout=70, bot_exe=args.bot_exe,
        opponent_exe=args.opponent_exe if k9 or lock or dance or ash else args.bot_exe, policy="Shaddoll2025",
        opponent_policy=("AshFixture" if ash else "DanceFixture" if dance else "SchismFixture" if lock
                         else "K9Fixture" if k9 else "OldSchool"), policy_seed=1, train=False,
        policy_group=case, model=None, agent=None, opponent_agent=None, shadow=False, explain=False)
    launch = native_smoke.launch

    def go_first(command, cwd, log):
        # Seat 0 plays scissors against paper. Only the local smoke runner is patched.
        if "Name=SkynetQA" in command:
            command = ["Hand=3" if item == "Hand=1" else item for item in command]
            command.append("TraceData=" + str(root / "trace"))
        if ash and "Name=OpponentQA" in command:
            command.append("AshTarget=61345801")
        return launch(command, cwd, log)

    with patch.object(native_smoke, "launch", go_first):
        row = native_smoke.run_duel(settings, root, 1, target, other)
    row["inputs"] = {p.name: native_smoke.digest(p) for p in inputs.iterdir() if p.is_file()}
    row["linePassed"] = False
    row["handIds"] = opening[:5]
    try:
        verify(case, root / "duel-01/client-0.log", row)
        database = sqlite3.connect((inputs / "cards.cdb").as_uri() + "?mode=ro", uri=True)
        try:
            names = [database.execute("SELECT name FROM texts WHERE id=?", (c,)).fetchone()[0] for c in opening[:5]]
        finally:
            database.close()
        row["openingBySlot"] = names
        if sorted(names) != row["opening"]:
            raise ValueError("Observed hand differs from the fixed opening")
        row["linePassed"] = True
    except (OSError, IndexError, ValueError) as exc:
        row["lineError"] = str(exc)
    return row


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    for name in ("data-root", "server", "bot-exe", "opponent-exe", "output"):
        parser.add_argument("--" + name, type=lambda s: Path(s).resolve(), required=True)
    parser.add_argument("--matrix", action="store_true", help="Measure reference-board coverage with fixed hands")
    args = parser.parse_args()
    args.output.mkdir(parents=True)
    report = {"bot": native_smoke.digest(args.bot_exe), "fixture": native_smoke.digest(args.opponent_exe),
              "cases": {}}
    cases = opening_matrix() if args.matrix else CASES
    with ProcessPoolExecutor(max_workers=4 if args.matrix else 1) as workers:
        pending = {case: workers.submit(run_case, args, case, hand) for case, hand in cases.items()}
        for case, job in pending.items():
            row = job.result()
            report["cases"][case] = row
            if args.matrix:
                row["observed"] = row.pop("linePassed")
                row["expectedFullLine"] = not case.startswith("single-") or case in ("single-34950192", "single-28985331")
                if row["observed"] and row["expectedFullLine"] and not (row["referenceBoard"] and row["windaFollowup"]):
                    row["lineError"] = "Reference opening or Schism follow-up missing"
                print(case, row["status"], row.get("lineError", row.get("referenceBoard")), flush=True)
            else:
                print(case, row["status"], row.get("lineError", "line passed"), flush=True)
            (args.output / "report.json").write_text(json.dumps(report, indent=2), encoding="utf-8")
    if args.matrix:
        with (args.output / "coverage.csv").open("w", newline="", encoding="utf-8-sig") as output:
            writer = csv.writer(output)
            writer.writerow(["Case", "Card", "Hand", "Reference board", "Winda with Squamata kept", "Error"])
            for case, row in report["cases"].items():
                names = row.get("openingBySlot", ["", ""])
                writer.writerow([case, names[0 if case.startswith("single-") else 1], " / ".join(names),
                                 row.get("referenceBoard"), row.get("windaFollowup"),
                                 row.get("lineError", row.get("error", ""))])
    return int(any(r["status"] != "passed" or "lineError" in r for r in report["cases"].values()))


if __name__ == "__main__":
    raise SystemExit(main())
