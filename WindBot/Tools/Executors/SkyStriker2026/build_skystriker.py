#!/usr/bin/env python3
"""Build both SkyStriker worktree runtimes and verify the compiled executor."""
import argparse
import hashlib
import json
import os
from pathlib import Path
import re
import shutil
import subprocess
import sys
from urllib.error import URLError
from urllib.request import urlopen

ROOT = Path(__file__).resolve().parents[3]
REPO = ROOT.parent
SOURCE = ROOT / "Game/AI/Decks/SkyStriker2026Executor.cs"
DECK = ROOT / "Decks/AI_SkyStriker2026.ydk"
KB_FILES = ("cards.generated.json", "cards.json")
sys.path.insert(0, str(ROOT / "Tools"))
from bot_tool import find_msbuild


def marker():
    source = SOURCE.read_text(encoding="utf-8-sig")
    matches = re.findall(r'Logger\.DebugWriteLine\("(\[SkyStriker2026\] (?:[^"\r\n]+ routes v|rebuild v)\d+[^"\r\n]*)"\)', source)
    if len(matches) != 1:
        raise ValueError("Cannot identify exactly one executor version marker: " + str(SOURCE))
    return matches[0]


def digest(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def verify(runtime, expected):
    exe = runtime / "WindBot.exe"
    if not exe.is_file():
        raise ValueError("Missing executable: " + str(exe))
    data = exe.read_bytes()
    if expected.encode("utf-16-le") not in data:
        raise ValueError("Stale or incorrect executable (version marker missing): " + str(exe))
    if not (runtime / "Decks" / DECK.name).is_file():
        raise ValueError("Missing runtime deck: " + str(runtime / "Decks" / DECK.name))
    if digest(runtime / "Decks" / DECK.name) != digest(DECK):
        raise ValueError("Runtime deck differs from this worktree: " + str(runtime))
    for name in KB_FILES:
        source = ROOT / "Knowledge" / name
        deployed = runtime / "Knowledge" / name
        if not source.is_file() or not deployed.is_file():
            raise ValueError("Required KB missing: " + str(deployed))
        if digest(source) != digest(deployed):
            raise ValueError("Runtime KB differs from this worktree: " + str(deployed))
    print("VERIFIED: " + str(exe), flush=True)
    print("Verified both KB hashes against this worktree.", flush=True)
    print("Executor: " + expected, flush=True)
    print("SHA256: " + hashlib.sha256(data).hexdigest(), flush=True)


def verify_opening_regression(runtime):
    """Run Game8 and board-aware lethal/action legality regressions against the production build."""
    source = ROOT / "Tests/SkyStrikerOpeningRegression.cs"
    if not source.is_file():
        raise ValueError("Missing SS-RL-054/055/056/057/058/059/060/061/062/063/064/065/066/067/068/069 Game8 regression: " + str(source))
    framework = Path(os.environ.get("WINDIR", r"C:\Windows")) / "Microsoft.NET"
    candidates = [framework / arch / "v4.0.30319/csc.exe"
                  for arch in ("Framework64", "Framework")]
    compiler = next((p for p in candidates if p.is_file()), None)
    if compiler is None:
        raise ValueError("C# compiler required to run SS-RL-054/055/056/057/058/059/060/061/062/063/064/065/066/067/068/069 Game8 regression")
    runner = runtime / "SkyStrikerOpeningRegression.exe"
    subprocess.run([str(compiler), "/nologo", "/target:exe",
                    "/reference:" + str(runtime / "WindBot.exe"),
                    "/out:" + str(runner), str(source)],
                   cwd=str(runtime), check=True)
    print("Running SS-RL-054/055/056/057/058/059/060/061/062/063/064/065/066/067/068/069 Game8 regression against compiled Release...", flush=True)
    subprocess.run([str(runner), str(runtime / "cards.cdb"), str(DECK)],
                   cwd=str(runtime), check=True)
    print("VERIFIED: SS-RL-054/055/056/057/058/059/060/061/062/063/064/065/066/067/068/069 Game8 regression passed.", flush=True)


def git_info():
    try:
        head = subprocess.check_output(["git", "-C", str(REPO), "rev-parse", "HEAD"],
                                       text=True).strip()
        branch = subprocess.check_output(["git", "-C", str(REPO), "rev-parse",
                                          "--abbrev-ref", "HEAD"], text=True).strip()
        top = subprocess.check_output(["git", "-C", str(REPO), "rev-parse",
                                       "--show-toplevel"], text=True).strip()
    except (OSError, subprocess.CalledProcessError):
        raise ValueError("Cannot identify git worktree: " + str(REPO))
    if Path(top).resolve() != REPO.resolve():
        raise ValueError("Unexpected git worktree root: " + top)
    print("Worktree: " + top, flush=True)
    print("Branch: " + branch + " / HEAD: " + head, flush=True)
    if branch not in ("Fix-Sky-striker", "SkyStriker-Rebuild"):
        print("NOTE: not a recognized Sky Striker branch; verify this is the intended branch.", flush=True)


def read_api(url):
    with urlopen(url, timeout=3) as response:
        return json.load(response)


def check_arena(url, agent):
    # Read-only: never change Settings, kill a process or touch other worktrees.
    expected = (ROOT / "bin/Release").resolve()
    try:
        settings = read_api(url.rstrip("/") + "/api/settings")["settings"]["windbots"]
    except URLError as exc:
        print("Arena unavailable; runtime settings NOT verified: " + str(exc), flush=True)
        print("Before Challenge, set " + agent + " Runtime Directory to " + str(expected), flush=True)
        return
    except (KeyError, ValueError) as exc:
        raise ValueError("Unexpected Arena settings response: " + str(exc))
    instance = settings[agent]
    print("Arena agent: " + agent + " / mode: " + str(instance.get("mode")), flush=True)
    if instance.get("mode") != "local":
        raise ValueError("Arena agent is not Local WindBot; cannot verify its binary.")
    value = instance.get("runtimeDir") or ""
    actual = Path(value).resolve() if value else None
    print("Arena runtime: " + str(actual), flush=True)
    if actual != expected:
        raise ValueError("Arena runtime mismatch. Set Settings > Agents > " + agent +
                         " > Runtime Directory to " + str(expected))
    status = read_api(url.rstrip("/") + "/api/windbots/" + agent + "/output")
    if status.get("active"):
        raise ValueError("Arena still owns an active WindBot process. Close/restart the Arena "
                         "dashboard before Challenge; do not kill another worktree's process.")
    print("Arena settings match this worktree's Release; no active managed bot reported.", flush=True)
    print("Check the executor version in the first Match.log before a full Challenge.", flush=True)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--msbuild")
    parser.add_argument("--verify-only", action="store_true")
    parser.add_argument("--refresh-kb", type=Path, metavar="OFFICIAL",
                        help="Regenerate official KB from an explicitly selected Lua archive/directory before build")
    parser.add_argument("--check-arena", action="store_true")
    parser.add_argument("--arena-url", default="http://127.0.0.1:3000")
    parser.add_argument("--agent", choices=("current", "old"), default="current")
    args = parser.parse_args()
    git_info()
    expected = marker()
    print("Expected executor: " + expected, flush=True)
    if not (ROOT / "WindBot.sln").is_file():
        raise ValueError("WindBot solution missing: " + str(ROOT))
    if args.refresh_kb:
        if args.verify_only:
            parser.error("--refresh-kb cannot be used with --verify-only")
        subprocess.run([sys.executable, str(ROOT / "Knowledge/build_kb.py"),
                        "--official", str(args.refresh_kb.resolve(strict=True)),
                        "--output", str(ROOT / "Knowledge/cards.generated.json")],
                       cwd=str(ROOT), check=True)
    if not args.verify_only:
        tool = find_msbuild(args.msbuild)
        if not tool:
            raise ValueError("MSBuild not found. Install Visual Studio Build Tools.")
        for configuration in ("Debug", "Release"):
            runtime = ROOT / "bin" / configuration
            print("Rebuilding " + configuration + " in " + str(ROOT), flush=True)
            subprocess.run([tool, str(ROOT / "WindBot.sln"), "/t:Rebuild",
                            "/p:Configuration=" + configuration, "/p:Platform=Any CPU",
                            "/nologo", "/v:minimal"], cwd=str(ROOT), check=True)
            verify(runtime, expected)
            # HTTP server mode needs a local database; keep custom existing databases.
            database = runtime / "cards.cdb"
            if not database.exists():
                source = REPO / "DeckWorkshop/Data/standard/cards.cdb"
                if not source.is_file():
                    raise ValueError("Missing cards database: " + str(source))
                shutil.copy2(str(source), str(database))
                print("Copied missing cards.cdb to " + str(database), flush=True)
    else:
        for configuration in ("Debug", "Release"):
            verify(ROOT / "bin" / configuration, expected)
    if "rebuild v" in expected:
        verify_opening_regression(ROOT / "bin/Release")
    if args.check_arena:
        check_arena(args.arena_url, args.agent)
    else:
        print("Arena Release runtime: " + str(ROOT / "bin/Release"), flush=True)
    return 0


if __name__ == "__main__":
    try:
        sys.exit(main())
    except (OSError, ValueError, subprocess.CalledProcessError, URLError) as exc:
        print("ERROR: " + str(exc), file=sys.stderr, flush=True)
        sys.exit(1)
