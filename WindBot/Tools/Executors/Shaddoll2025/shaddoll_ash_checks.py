"""Compare identical Shaddoll openings against a single targeted Ash Blossom."""
import argparse
import json
from pathlib import Path
import re
import shutil
import sqlite3
from unittest.mock import patch

from shaddoll_opening_rate import DECK, fixed_deck, fixture_deck, native_smoke, play

# Same ordered deck and scripted opponent in each pair. Zero holds Ash.
LEV = 34950192
ASH = 14558127
KNIGHT = 28985331
APK = 50907446
MESH = 32467459
SQUAMATA = 30328508
HANDS = {
    "lev": [LEV, ASH, 23434538, 94145021, 97268402],
    "lev-knight": [LEV, KNIGHT, 23434538, 94145021, 97268402],
    "lev-ariel": [LEV, KNIGHT, 97518132, 94145021, 97268402],
    "lev-void": [LEV, 61345801, 51023024, 23434538, 97268402],
}


def compare(args, inputs, room, names, hand, target):
    folder = args.output / f"{hand}-{target}"
    deck = fixed_deck(fixture_deck.read_deck(DECK), sorted(HANDS[hand]))
    original = native_smoke.launch

    def launch(command, cwd, log):
        if "Name=SkynetQA" in command:
            command = [str(args.bot_exe)] + command[1:]
        if "Name=OpponentQA" in command:
            command = [str(args.opponent_exe)] + [
                "Deck=AshFixture" if arg == "Deck=OldSchool" else
                "DeckFile=" + str(args.output / "ash.ydk") if arg.startswith("DeckFile=") else arg
                for arg in command[1:]]
            command.append("AshTarget=" + str(target))
        return original(command, cwd, log)

    with patch.object(native_smoke, "launch", launch):
        row = play(folder, room, inputs, deck, names)
    log = (folder / "SkynetQA.log").read_text(encoding="utf-8", errors="replace")
    links = re.findall(r"\(([01]) 's (.+?) activate effect from ", log.split("[Shaddoll/BOARD]")[0])
    hits = [idx for idx, link in enumerate(links) if link == ("1", names[ASH])]
    if hits and (len(hits) != 1 or hits[0] == 0 or links[hits[0]-1] != ("0", names.get(target))):
        raise RuntimeError(f"Unexpected Ash timing in {folder}")
    row["ash"] = names[target] if hits else "not offered" if target else "held"
    # A chain response alone does not prove disruption. Mesh is unaffected
    # by lower-level opposing monster effects and can still search through Ash.
    opening = log.partition("[Shaddoll/BOARD] turn=1")[0]
    movement = "Deck>Grave" if target in (KNIGHT, SQUAMATA) else "Deck>Hand"
    resolved = re.search(rf"\[Shaddoll/RESOLVED\] {target} -> \d+ {movement}", opening)
    row["effectStopped"] = not bool(resolved) if hits else None
    row["windaFallback"] = (not row["board"] and any(
        c == 94977269 and loc == 4 and pos & 5 and not disabled and origin
        for c, loc, pos, disabled, origin in row["turnTwo"]))
    row["endBoard"] = [names.get(body[0], str(body[0])) for body in row["turnOne"]]
    print(hand, row["ash"], row["board"], row["followup"], row["endBoard"], flush=True)
    return row


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    for name in ("census", "bot-exe", "opponent-exe", "output"):
        parser.add_argument("--" + name, type=lambda s: Path(s).resolve(), required=True)
    args = parser.parse_args()
    inputs = args.census / "inputs"
    room = args.output
    room.mkdir(parents=True)
    (room / "server/Data/locales/zh-CN").mkdir(parents=True)
    shutil.copy2(inputs / "script.zip", room / "server/Data/script.zip")
    shutil.copy2(inputs / "cards.cdb", room / "server/cards.cdb")
    for label in ("SkynetQA", "OpponentQA"):
        native_smoke.stage_bot(inputs / "bot/WindBot.exe", room / label)
    fixture_deck.write_deck(room / "ash.ydk", [ASH] + [89631139] * 39, [])
    db = sqlite3.connect((inputs / "cards.cdb").as_uri() + "?mode=ro", uri=True)
    try:
        names = dict(db.execute("select id,name from texts"))
    finally:
        db.close()
    report = {"bot": native_smoke.digest(args.bot_exe),
              "fixture": native_smoke.digest(args.opponent_exe), "cases": {}}
    # The unopposed Knight route sends Infernoid Evil with Lev and never
    # offers Apkallone. Use the actual points of interaction for each hand.
    targets = {hand: (0, APK, SQUAMATA, MESH) for hand in HANDS}
    targets["lev-knight"] = (0, KNIGHT, SQUAMATA, MESH)
    targets["lev-ariel"] = (0, APK)
    for hand in HANDS:
        for target in targets[hand]:
            row = compare(args, inputs, room, names, hand, target)
            report["cases"][f"{hand}-{target}"] = row
            (room / "report.json").write_text(json.dumps(report, indent=2), encoding="utf-8")
    for hand in HANDS:
        if not report["cases"][f"{hand}-0"]["followup"]:
            raise RuntimeError(f"Control failed for {hand}")
        for target in targets[hand][1:]:
            if report["cases"][f"{hand}-{target}"]["effectStopped"] != (target != MESH):
                raise RuntimeError(f"Unexpected interruption outcome for {hand} at {target}")
    for target in (KNIGHT, SQUAMATA):
        if not report["cases"][f"lev-knight-{target}"]["followup"]:
            raise RuntimeError(f"Lev failed to recover after Ash stopped {target}")
    if not report["cases"][f"lev-void-{APK}"]["windaFallback"]:
        raise RuntimeError("Void lost the standalone Winda fallback")


if __name__ == "__main__":
    main()
