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
    for name, opponent, games in [("rabbit", "passive", 2), ("replay", "passive", 2),
                                  ("pressure", "passive", 1), ("control", "link", 2),
                                  ("original", "replay", 2)]:
        deck = DECK if name == "original" else out / (name + ".ydk")
        print(name, "vs", opponent, flush=True)
        subprocess.run([sys.executable, str(SMOKE), "--server", str(args.server),
                        "--data-root", str(args.data_root), "--bot-exe", str(BOT / "bin/Debug/WindBot.exe"),
                        "--policy", "Toon", "--opponent-policy", "Toon", "--games", str(games),
                        "--deck", str(deck), "--opponent-deck", str(out / (opponent + ".ydk")),
                        "--timeout", "35", "--output-dir", str(out / name)], check=True)


if __name__ == "__main__":
    main()
