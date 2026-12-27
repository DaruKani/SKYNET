"""Compile and run the reviewed Standard prompt harnesses alongside a WindBot build."""
import argparse
from concurrent.futures import ThreadPoolExecutor
from datetime import datetime
from pathlib import Path
import shutil
import subprocess
import tempfile

import bot_tool


ROOT = bot_tool.ROOT
# Each harness takes the English CDB, optionally followed by the YDK and a report path.
DATABASE_ONLY = {"Angelechy", "BES", "ClownCrew", "Elfnote", "Exosister", "Invoked", "Lunalight", "Mitsurugi",
                 "Odion", "Ogdoadic", "Pumpking", "Rikka", "SacredBeastFiendsmith", "Vampire", "VanquishSoul",
                 "WhiteForest", "WhiteForestAzamina", "Yummy"}
WITH_DECK = {"AncientGear", "ChaosRitual", "Chimera", "CubicVajra", "CyberDragonFusion", "DarkMagician", "DoomZ",
             "FireKing", "FlameSwordsman", "GemKnight", "Memento", "RaiseMoon", "Springans", "Tachyon",
             "TimeWizard", "Umi"}
WITH_REPORT = {"BE2025", "Shaddoll2025"}


def run_case(deck, compiler, build, database, output):
    source = "PumpkingDeltaChecks.cs" if deck == "Pumpking" else deck + "Checks.cs"
    harness = ROOT / "Tools/Executors" / deck / source
    log = output / (deck + ".log")
    try:
        with tempfile.TemporaryDirectory(dir=output) as temp, log.open("wb") as stream:
            work = Path(temp)
            for item in ("WindBot.exe", "WindBot.exe.config"):
                shutil.copyfile(build / item, work / item)
            for folder in ("Dialogs", "x86", "x64"):
                if (build / folder).is_dir():
                    shutil.copytree(build / folder, work / folder)
            # Keep database handles, decks and client state separate across parallel runs.
            (work / "Decks").mkdir()
            ydk = work / "Decks" / f"AI_{deck}.ydk"
            shutil.copyfile(ROOT / "Decks" / ydk.name, ydk)
            db = work / "cards.cdb"
            shutil.copyfile(database, db)
            subprocess.run([compiler, "/nologo", "/langversion:6", "/r:WindBot.exe",
                            "/r:System.Web.Extensions.dll", "/out:check.exe", str(harness)],
                           cwd=work, stdout=stream, stderr=subprocess.STDOUT, check=True, timeout=60)
            args = bot_tool.runtime_command(work / "check.exe") + [str(db)]
            if deck in WITH_DECK or deck in WITH_REPORT:
                args.append(str(ydk))
            if deck in WITH_REPORT:
                args.append(str(output / (deck + ".json")))
            subprocess.run(args, cwd=work, stdout=stream, stderr=subprocess.STDOUT, check=True, timeout=120)
        return True
    except (OSError, ValueError, subprocess.SubprocessError) as error:
        print(f"{deck} failed ({error}). See {log}", flush=True)
        return False


def main():
    suites = sorted(DATABASE_ONLY | WITH_DECK | WITH_REPORT)
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--configuration", choices=["Debug", "Release"], default="Debug")
    parser.add_argument("--deck", choices=suites, action="append", help="Repeat to limit the run")
    parser.add_argument("--compiler", help="Path to the Visual Studio C# compiler")
    args = parser.parse_args()
    compiler = bot_tool.find_compiler(args.compiler)
    build = ROOT / "bin" / args.configuration
    database = ROOT.parent / "DeckWorkshop/Data/standard/cards.cdb"
    if not compiler or not (build / "WindBot.exe").is_file() or not database.is_file():
        parser.error("Build WindBot and check the C# compiler and Standard database paths.")
    base = ROOT.parent / "Artifacts/executor-scenarios"
    base.mkdir(parents=True, exist_ok=True)
    output = Path(tempfile.mkdtemp(dir=base, prefix=datetime.now().strftime("%Y%m%d-%H%M%S-")))
    print(output, flush=True)
    decks = list(dict.fromkeys(args.deck or suites))
    with ThreadPoolExecutor(max_workers=3) as pool:
        results = list(pool.map(lambda name: run_case(name, compiler, build, database, output), decks))
    print(f"{args.configuration} passed {sum(results)} of {len(results)} suites.")
    return int(not all(results))


if __name__ == "__main__":
    raise SystemExit(main())
