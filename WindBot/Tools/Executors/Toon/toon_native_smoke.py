"""Isolated, no-shuffle Toon scenarios. Requires Python 3.11+ and a Debug build."""
import argparse
from pathlib import Path
import subprocess
import sys

ROOT = Path(__file__).resolve().parents[4]
BOT = ROOT / "WindBot"
DECK = BOT / "Decks/AI_Toon.ydk"
SMOKE = ROOT / "SKYNET/Tools/Skynet/native_smoke.py"


def opening(path, hand, remove=()):
    main, extra = DECK.read_text(encoding="utf-8-sig").split("!side", 1)[0].split("#main", 1)[1].split("#extra", 1)
    tail = list(map(int, main.split()))
    for code in hand:
        tail.remove(code)
    # In control-only cases replace Warlock (and optionally Box) with a vanilla.
    cards = hand + [89631139 if code in remove else code for code in tail]
    path.write_text("#main\n" + "\n".join(map(str, cards)) + "\n#extra" +
                    extra + "!side\n", encoding="ascii")


def reduced_deck(path, cards):
    extra = DECK.read_text(encoding="utf-8-sig").split("#extra", 1)[1].split("!side", 1)[0]
    main = cards + [89631139] * (40 - len(cards))
    path.write_text("#main\n" + "\n".join(map(str, main)) + "\n#extra" + extra + "!side\n", encoding="ascii")


def require_order(log, events, context):
    for event in events:
        _, found, log = log.partition(event)
        if not found:
            raise RuntimeError(f"{context}: missing event {event}")


def check_ash_recovery(directory):
    # The two Toon clients have the same five opening cards in different orders.
    # Inspect the actual first player in each game, independent of lobby seat.
    events = ("0 's Funny Dark Rabbit activate effect", "1 's Ash Blossom & Joyous Spring activate effect",
              "Toon burn interrupted: 45536531", "0 's Toon Bookmark activate effect",
              "0 's Perfect Toon World from Deck move to Hand", "0 's Perfect Toon World from Hand move to SpellZone",
              "0 's Animimicat from Hand move to MonsterZone", "0 's Funny Dark Rabbit from Removed move to MonsterZone",
              "0 's Funny Dark Rabbit activate effect", "1 got damage , LifePoint left = 0")
    for game in ("duel-01", "duel-02"):
        logs = [p.read_text(encoding="utf-8", errors="replace") for p in (directory / game).glob("client-*.log")]
        opening = [log.split("(Go to Draw)", 2)[1] for log in logs if "(Go to Draw)" in log]
        first = [turn for turn in opening if events[0] in turn]
        if len(first) != 1:
            raise RuntimeError(f"{game}: expected one turn-one Rabbit activation")
        require_order(first[0], events, f"{game} turn one")
        print(f"{game}: verified Bookmark recovery and turn-one lethal through Ash", flush=True)


def check_lost_world(directory):
    # Only one seat has the Table opening. Locate its own turn-one log by
    # observed actions so the assertion does not depend on client numbering.
    turns = []
    for path in directory.glob("duel-*/client-*.log"):
        game = path.read_text(encoding="utf-8", errors="replace").split("(Go to Draw)")
        if len(game) < 2:
            continue
        first_effect = next((line for line in game[1].splitlines() if " activate effect" in line), "")
        if "0 's Toon Table of Contents activate effect" in first_effect:
            turns.append(game[1:])
    if len(turns) != 1 or len(turns[0]) < 3:
        raise RuntimeError("Expected one Table opening that reaches turn three")
    first, second, third = turns[0][:3]
    require_order(first, ("0 's Perfect Toon World activate effect",
                          "1 's Ghost Ogre & Snow Rabbit activate effect",
                          "0 's Perfect Toon World from SpellZone move to Grave",
                          "0 's Animimicat activate effect",
                          "0 's Animimicat from MonsterZone move to Grave",
                          "0 's Funny Dark Rabbit from Deck move to MonsterZone",
                          "0 's Perfect Toon World from Deck move to SpellZone",
                          "0 's Dark-Eyes Illusionist Faceless Mage activate effect",
                          "0 's Animimicat from Hand move to MonsterZone",
                          "0 's Funny Dark Rabbit from Removed move to MonsterZone",
                          "0 's Evil Box from Hand move to MonsterZone",
                          "0 's Toon Terror from Hand move to SpellZone", "(Go to End)"), "recovery turn one")
    require_order(second, ("0 's Animimicat activate effect", "0 's Toon Terror activate effect",
                           "0 's Ash Blossom & Joyous Spring activate effect"), "control turn two")
    require_order(third, ("0 's Blue-Eyes Toon Ultimate Dragon from Extra move to MonsterZone",
                          "Blue-Eyes Toon Ultimate Dragon direct attack",
                          "1 got damage , LifePoint left = 0"), "battle turn three")
    print("Verified World recovery, Cat/Terror/Ash interaction and Ultimate lethal", flush=True)


def check_fresh_blue(directory):
    logs = [p.read_text(encoding="utf-8", errors="replace") for p in (directory / "duel-01").glob("client-*.log")]
    turns = [log.split("(Go to Draw)")[2] for log in logs if log.count("(Go to Draw)") >= 2]
    plays = [turn for turn in turns if "0 's Animimicat activate effect" in turn]
    if len(plays) != 1:
        raise RuntimeError("Expected Cat to bring out Blue on turn two")
    turn = plays[0]
    require_order(turn, ("0 's Blue-Eyes Toon Dragon from Deck move to MonsterZone",
                         "0 's Toon Table of Contents activate effect",
                         "0 's Blue-Eyes Toon Dragon from Deck move to Hand",
                         "0 's Blue-Eyes Toon Ultimate Dragon from Extra move to MonsterZone",
                         "(Go to BattleStart)", "Blue-Eyes Toon Ultimate Dragon direct attack",
                         "1 got damage , LifePoint left = 3500"), "fresh Blue turn two")
    for material in ("Blue-Eyes Toon Dragon from Hand", "Blue-Eyes Toon Dragon from MonsterZone",
                     "Funny Dark Rabbit from MonsterZone"):
        if f"0 's {material} move to Deck" not in turn:
            raise RuntimeError(f"Expected Ultimate material {material}")
    if "Blue-Eyes Toon Dragon direct attack" in turn or "0 's Animimicat from MonsterZone move" in turn:
        raise RuntimeError("Unexpected Blue attack or loss of Cat")
    print("Verified fresh Blue into Ultimate for 4500 while keeping Cat", flush=True)


def check_last_world(directory):
    plays = []
    for path in (directory / "duel-01").glob("client-*.log"):
        turns = path.read_text(encoding="utf-8", errors="replace").split("(Go to Draw)")
        if len(turns) >= 3 and "0 's Perfect Toon World activate effect" in turns[2]:
            plays.append(turns[2])
    if len(plays) != 1:
        raise RuntimeError("Expected a turn-two World search against Rabbit")
    require_order(plays[0], ("0 's Animimicat from Deck move to Hand",
                             "0 's Animimicat from Hand move to MonsterZone",
                             "1 's Funny Dark Rabbit from MonsterZone move to Grave",
                             "0 's Blue-Eyes Toon Dragon from Deck move to MonsterZone",
                             "0 's Animimicat from MonsterZone move to Deck",
                             "0 's Blue-Eyes Toon Ultimate Dragon from Extra move to MonsterZone",
                             "0 's Toon Terror from Hand move to SpellZone",
                             "Blue-Eyes Toon Ultimate Dragon direct attack",
                             "1 got damage , LifePoint left = 3500"), "last World turn two")
    print("Verified Cat removal, Blue into Ultimate and set Terror with no World left in deck", flush=True)


def check_cannon_fusion(directory):
    # The first player has one Ultimate and a spent Rabbit on turn three.
    # The second Blue must come from World before Cannon can join the fusion.
    turns = []
    for path in directory.glob("duel-*/client-*.log"):
        game = path.read_text(encoding="utf-8", errors="replace").split("(Go to Draw)")
        if len(game) >= 4 and "0 's Blue-Eyes Toon Ultimate Dragon from Extra" in game[1]:
            turns.append(game[3])
    if len(turns) != 1:
        raise RuntimeError("Expected one turn-three Cannon fusion position")
    require_order(turns[0], ("0 's Perfect Toon World activate effect",
                             "0 's Blue-Eyes Toon Dragon from Deck move to Hand",
                             "Toon Ultimate: projected battle lethal",
                             "0 's Toon Cannon Soldier from Hand move to Deck",
                             "0 's Blue-Eyes Toon Ultimate Dragon from Extra move to MonsterZone",
                             "Blue-Eyes Toon Ultimate Dragon direct attack",
                             "1 got damage , LifePoint left = 3500",
                             "Blue-Eyes Toon Ultimate Dragon direct attack",
                             "1 got damage , LifePoint left = 0"), "Cannon fusion turn three")
    print("Verified World search, Cannon as material and both Ultimate attacks", flush=True)


def check_mind_scan(directory):
    # One fixed opening gives the second player Table and Rabbit. Mind
    # preempts the spell in Standby and Cat handles Rabbit in Main.
    matched = []
    for path in directory.glob("duel-*/client-*.log"):
        turns = path.read_text(encoding="utf-8", errors="replace").split("(Go to Draw)")
        if len(turns) < 3 or "0 's Animimicat activate effect" not in turns[2]:
            continue
        turn = turns[2]
        if "1 's Funny Dark Rabbit from Hand move to MonsterZone" not in turn:
            continue
        if "Toon Mind Scan declares 45536531" in turn:
            raise RuntimeError("Mind Scan named the same Rabbit that Cat removed")
        if "1 's Toon Table of Contents activate effect" in turn:
            require_order(turn, ("(Go to Standby)", "Toon Mind Scan declares 89997728",
                                 "(Go to Main1)", "0 's Animimicat activate effect",
                                 "1 's Funny Dark Rabbit from MonsterZone move to Grave",
                                 "1 's Toon Table of Contents activate effect",
                                 "1 's Toon Table of Contents from SpellZone move to Grave"), "Mind Scan turn two")
            matched.append("Table")
        else:
            require_order(turn, ("Toon Mind Scan declares 72921536", "0 's Animimicat activate effect",
                                 "1 's Funny Dark Rabbit from MonsterZone move to Grave",
                                 "1 's Animimicat from Hand move to MonsterZone",
                                 "1 's Animimicat activate effect",
                                 "Toon holds Toon Terror: Mind Scan covers 72921536",
                                 "Toon holds Ash Blossom & Joyous Spring: Mind Scan covers 72921536"),
                          "Mind Scan reverse opening")
            if "0 's Toon Terror activate effect" in turn or "0 's Ash Blossom & Joyous Spring activate effect" in turn:
                raise RuntimeError("Spent a second negate on the covered Cat")
            if len(turns) < 4:
                raise RuntimeError("Expected a follow-up turn with Terror still set")
            followup = turns[3]
            require_order(followup, ("1 's Mind Scan activate effect", "0 's Toon Terror activate effect",
                                     "1 's Mind Scan from SpellZone move to Grave",
                                     "Toon Mind Scan declares 72921536", "(Go to BattleStart)"),
                          "saved Terror and new declaration")
            if "0 's Animimicat activate effect" in followup:
                raise RuntimeError("Activated our own Cat under the resolved declaration")
            matched.append("Cat")
    if sorted(matched) != ["Cat", "Table"]:
        raise RuntimeError("Expected different turn-two declarations across both seats")
    print("Verified Mind Scan, Cat tribute, saved Terror and Ash, and turn-three Terror response", flush=True)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--server", type=Path, required=True)
    parser.add_argument("--data-root", type=Path, required=True)
    parser.add_argument("--output-dir", type=Path, required=True)
    args = parser.parse_args()
    out = args.output_dir.resolve()
    out.mkdir(parents=True, exist_ok=False)
    (out / "passive.ydk").write_text("#main\n" + "89631139\n" * 40 + "#extra\n!side\n", encoding="ascii")
    opening(out / "rabbit.ydk", [45536531, 14558127, 23434538, 94145021, 59438930])
    opening(out / "replay.ydk", [21296502, 14558127, 72921536, 53094821, 45536531])
    opening(out / "pressure.ydk", [45536531, 53183600, 53183600, 72921536, 59438930, 14558127], [29436665])
    opening(out / "control.ydk", [45536531, 72921536, 34298391, 89997728, 14558127, 59438930], [29436665])
    opening(out / "link.ydk", [45536531, 72921536, 21296502, 53094821, 59438930, 34298391], [29436665, 8915275])
    opening(out / "interrupted.ydk", [45536531, 91500017, 72921536, 14558127, 53094821])
    opening(out / "ash.ydk", [14558127, 45536531, 72921536, 53094821, 91500017])
    opening(out / "lost-world.ydk", [89997728, 72921536, 14558127, 53183600, 8915275])
    opening(out / "ogre.ydk", [59438930, 45536531, 72921536, 53094821, 91500017])
    reduced_deck(out / "fresh-blue.ydk", [45536531, 72921536, 89997728, 42141493, 14558127,
                                          23434538, 7293697, 53094821, 53183600, 53183600])
    reduced_deck(out / "single-rabbit.ydk", [45536531])
    reduced_deck(out / "last-world.ydk", [7293697, 53183600, 53094821, 89631139, 89631139,
                                         89631139, 72921536, 45536531, 53183600])
    reduced_deck(out / "cannon.ydk", [79875176, 53183600, 53183600, 21296502, 7293697,
                                      89631139, 45536531, 45536531])
    for name, opponent, games in [("fresh-blue", "single-rabbit", 1),
                                  ("interrupted", "ash", 2), ("lost-world", "ogre", 2),
                                  ("rabbit", "passive", 2), ("replay", "passive", 2),
                                  ("pressure", "passive", 1), ("control", "link", 2),
                                  ("last-world", "single-rabbit", 1),
                                  ("cannon", "passive", 2), ("original", "replay", 2)]:
        deck = DECK if name == "original" else out / (name + ".ydk")
        print(name, "vs", opponent, flush=True)
        subprocess.run([sys.executable, str(SMOKE), "--server", str(args.server),
                        "--data-root", str(args.data_root), "--bot-exe", str(BOT / "bin/Debug/WindBot.exe"),
                        "--policy", "Toon", "--opponent-policy", "Toon", "--games", str(games),
                        "--deck", str(deck), "--opponent-deck", str(out / (opponent + ".ydk")),
                        "--timeout", "35", "--output-dir", str(out / name)], check=True)
        if name == "fresh-blue":
            check_fresh_blue(out / name)
        elif name == "interrupted":
            check_ash_recovery(out / name)
        elif name == "lost-world":
            check_lost_world(out / name)
        elif name == "last-world":
            check_last_world(out / name)
        elif name == "cannon":
            check_cannon_fusion(out / name)
        elif name == "control":
            check_mind_scan(out / name)


if __name__ == "__main__":
    main()
