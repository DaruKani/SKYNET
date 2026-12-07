#!/usr/bin/env python3
"""Developer entry point: refresh official KB before building, or watch for updates."""
import argparse
import os
from pathlib import Path
import subprocess
import sys
import time

HERE = Path(__file__).resolve().parent

def main():
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument("--root", type=Path)
    p.add_argument("--official", type=Path)
    p.add_argument("--watch", action="store_true")
    p.add_argument("--interval", type=float, default=3)
    p.add_argument("--check", action="store_true")
    p.add_argument("command", nargs=argparse.REMAINDER)
    a = p.parse_args()
    official = a.official or ((a.root or Path(os.environ["MDPRO4_ROOT"])) / "Data" / "script.zip" if a.root or os.environ.get("MDPRO4_ROOT") else HERE.parents[1] / "DeckWorkshop/Data/standard/scripts")
    if not official.exists():
        p.error("specify --official archive/directory, --root or MDPRO4_ROOT with Data/script.zip")
    if a.watch and (a.command or a.check):
        p.error("--watch cannot be combined with a build command or --check")
    cmd = [sys.executable, str(HERE / "build_kb.py"), "--official", str(official), "--output", str(HERE / "cards.generated.json")]
    if a.check: cmd.append("--check")
    if not a.watch:
        subprocess.run(cmd, check=True)
        build = a.command[1:] if a.command[:1] == ["--"] else a.command
        if build: subprocess.run(build, check=True)
        return
    previous = None
    try:
        while True:
            try:
                paths = [HERE / "build_kb.py"] + (sorted(official.rglob('*.lua')) if official.is_dir() else [official])
                signature = tuple((str(x), x.stat().st_mtime_ns, x.stat().st_size) for x in paths)
                if signature != previous or not (HERE / "cards.generated.json").exists():
                    subprocess.run(cmd, check=True)
                    previous = signature
            except (OSError, subprocess.CalledProcessError) as exc:
                print("KB refresh failed; retrying:", exc, file=sys.stderr)
            time.sleep(max(1, a.interval))
    except KeyboardInterrupt:
        pass

if __name__ == "__main__":
    main()
