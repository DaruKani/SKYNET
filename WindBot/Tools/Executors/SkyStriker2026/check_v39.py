#!/usr/bin/env python3
"""Build and execute focused SkyStriker C# projection checks. Never starts a duel."""
import argparse
import hashlib
import json
import os
from pathlib import Path
import subprocess
import sys
from datetime import datetime

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[2]
REPO = ROOT.parent

def sha(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()

def main():
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument("--msbuild")
    p.add_argument("--database", type=Path, default=REPO / "DeckWorkshop/Data/standard/cards.cdb")
    p.add_argument("--refresh-kb", type=Path)
    p.add_argument("--output", type=Path, default=REPO / "Artifacts" / ("sky-v39-" + datetime.now().strftime("%Y%m%d-%H%M%S")))
    p.add_argument("--verify-only", action="store_true")
    a = p.parse_args()
    database = a.database.resolve(strict=True)
    output = a.output.resolve()
    output.mkdir(parents=True, exist_ok=False)
    compiler = Path(os.environ["WINDIR"]) / "Microsoft.NET/Framework64/v4.0.30319/csc.exe"
    if not compiler.is_file():
        raise FileNotFoundError(str(compiler))
    build = [sys.executable, str(HERE / "build_skystriker.py")]
    if a.msbuild:
        build += ["--msbuild", a.msbuild]
    if a.verify_only:
        build.append("--verify-only")
    if a.refresh_kb:
        build += ["--refresh-kb", str(a.refresh_kb.resolve(strict=True))]
    subprocess.run(build, check=True, cwd=REPO)
    results = {"head": subprocess.check_output(["git", "rev-parse", "HEAD"], cwd=REPO, text=True).strip(),
               "source_sha256": sha(ROOT / "Game/AI/Decks/SkyStriker2026Executor.cs"),
               "database_sha256": sha(database),
               "generated_kb_sha256": sha(ROOT / "Knowledge/cards.generated.json"),
               "reviewed_kb_sha256": sha(ROOT / "Knowledge/cards.json"),
               "cases": {}, "duels_started": 0}
    for config in ("Debug", "Release"):
        runtime = ROOT / "bin" / config
        bot = runtime / "WindBot.exe"
        harness = runtime / "SkyStrikerV39Checks.exe"
        report = output / (config + ".json")
        log = output / (config + ".log")
        # Keep the executable next to WindBot so Assembly.Load and native
        # SQLite use the same runtime. Remove only this harness afterwards.
        if harness.exists():
            raise FileExistsError(str(harness))
        try:
            subprocess.run([str(compiler), "/nologo", "/target:exe", "/platform:x64",
                            "/r:System.Core.dll", "/r:System.Web.Extensions.dll",
                            "/r:" + str(bot), "/out:" + str(harness),
                            str(HERE / "SkyStrikerRecoveryChecks.cs")], check=True)
            with log.open("w", encoding="utf-8") as stream:
                proc = subprocess.run([str(harness), str(database), str(report), "--v39-only"],
                                      cwd=runtime, stdout=stream, stderr=subprocess.STDOUT,
                                      timeout=180, check=False)
            print(log.read_text(encoding="utf-8", errors="replace"), flush=True)
            data = json.loads(report.read_text(encoding="utf-8")) if report.exists() else {}
            results["cases"][config] = {"binary_sha256": sha(bot), "exit_code": proc.returncode,
                                        "passed": proc.returncode == 0 and data.get("passed") is True,
                                        "report": report.name, "log": log.name}
        finally:
            if harness.exists():
                harness.unlink()
        (output / "result.json").write_text(json.dumps(results, indent=2) + "\n", encoding="utf-8")
    passed = all(results["cases"].get(c, {}).get("passed") for c in ("Debug", "Release"))
    print("OFFLINE V39:", "PASS" if passed else "FAIL", "results:", output, flush=True)
    return 0 if passed else 1

if __name__ == "__main__":
    sys.exit(main())
