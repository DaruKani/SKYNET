"""Audit live constructor registrations against the bundled WindBot deck lists, offline."""

import argparse
from collections import Counter, defaultdict
from hashlib import sha256
import json
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile

import bot_tool
from Sync.rosters import DECK_ATTRIBUTE

BOT = bot_tool.ROOT
WORKSHOP = BOT.parent / "DeckWorkshop"
KINDS = ("dedicated", "shared", "unconditional", "none")


def digest(path):
    return sha256(path.read_bytes()).hexdigest()


def probe(args, directory):
    """Build fresh binaries. Standard and Rush never share a process or card cache."""
    msbuild = bot_tool.find_msbuild(args.msbuild)
    compiler = bot_tool.find_compiler(args.compiler)
    if not msbuild or not compiler:
        raise ValueError("Install Visual Studio Build Tools or provide --msbuild and --compiler.")
    build = directory / "bin"
    subprocess.run([msbuild, str(BOT / "WindBot.csproj"), "/nologo", "/verbosity:quiet",
                    "/p:Platform=AnyCPU", "/p:Configuration=" + args.configuration,
                    "/p:OutputPath=" + build.as_posix() + "/",
                    "/p:IntermediateOutputPath=" + (directory / "obj").as_posix() + "/"],
                   cwd=BOT, check=True, timeout=300)
    harness = build / "ExecutorCoverage.exe"
    subprocess.run([compiler, "/nologo", "/langversion:6", "/r:System.Web.Extensions.dll",
                    "/r:WindBot.exe", "/out:" + harness.name, str(BOT / "Tools/ExecutorCoverage.cs")],
                   cwd=build, check=True, timeout=60)
    shutil.copyfile(build / "WindBot.exe.config", harness.with_suffix(".exe.config"))
    report = {"configuration": args.configuration, "binarySha256": digest(build / "WindBot.exe"),
              "databaseSha256": {}, "decks": []}
    for mode in ("standard", "rush"):
        db = bot_tool.existing_file(WORKSHOP / "Data" / mode / "cards.cdb")
        report["databaseSha256"][mode] = digest(db)
        raw = directory / (mode + ".json")
        subprocess.run(bot_tool.runtime_command(harness) + [str(db), mode, str(raw)],
                       cwd=build, check=True, timeout=120)
        rows = json.loads(raw.read_text(encoding="utf-8-sig"))
        report["decks"].extend(dict(row, format=mode) for row in rows)
    return report


def verify_deck(path, printings):
    """Deck.Load skips unknown IDs. Require the exact multiset including side cards."""
    expected, actual = Counter(), Counter()
    side = False
    for line in path.read_text(encoding="utf-8-sig").splitlines():
        value = line.strip()
        if not value or value.startswith("#"):
            continue
        if value == "!side":
            side = True
        elif value.isdecimal() and int(value) > 0:
            expected[side, int(value)] += 1
        else:
            raise ValueError(f"{path.name}: invalid card {value!r}")
    for card in printings:
        actual[card["zone"] == "side", card["printedId"]] += card["copies"]
    if actual != expected:
        raise ValueError(f"{path.name}: missing {expected - actual}, unexpected {actual - expected}")


def verify_registry(decks):
    # Source metadata is only an integrity check. Registrations come from the compiled collection.
    expected = Counter()
    for path in (BOT / "Game/AI/Decks").glob("*.cs"):
        for name, stem, level in DECK_ATTRIBUTE.findall(path.read_text(encoding="utf-8-sig")):
            expected[name, None if level == "Manual" else stem + ".ydk", level or "Normal"] += 1
    actual = Counter((d["name"], d["file"], d["level"]) for d in decks)
    if not expected or actual != expected:
        raise ValueError(f"Registry mismatch, missing {expected - actual}, unexpected {actual - expected}")


def classify(entries):
    predicates = {entry["predicate"] for entry in entries}
    return next((kind for kind in KINDS if kind in predicates), "none")


def summarize(deck, overframes):
    """One row per effective identity, retaining each printing, zone, copy and handler order."""
    exact = defaultdict(list)
    for entry in deck["registrations"]:
        if entry["scope"] == "card":
            exact[entry["id"]].append(entry)
    cards = {}
    for raw in deck.pop("printings"):
        code = raw["id"]
        activation = [e for e in exact[code] if e["action"] == "Activate"]
        card = cards.setdefault(code, {
            "id": code, "name": raw["name"], "types": raw["types"], "printings": [],
            "coverage": classify(exact[code]), "activation": classify(activation),
            "orders": [e["order"] for e in exact[code]],
        })
        printing = {key: raw[key] for key in ("zone", "printedId", "copies")}
        printing["overframe"] = overframes.get(str(code)) == raw["printedId"]
        card["printings"].append(printing)
    deck["cards"] = list(cards.values())
    deck["counts"] = dict(Counter(c["coverage"] for c in cards.values()))
    deck["copies"] = sum(p["copies"] for c in cards.values() for p in c["printings"])
    deck["unlistedIds"] = sorted(set(exact) - set(cards))


def handler(entry):
    target = entry["owner"] + "." + entry["method"] if entry["method"] else "unconditional"
    return f'#{entry["order"]} {entry["action"]} `{target}`'


def details(deck):
    yield "## " + deck["name"]
    yield ""
    if deck["file"]:
        yield f'`{deck["executor"]}` · {deck["format"]} · `{deck["file"]}` · {deck["copies"]} copies'
    else:
        yield f'`{deck["executor"]}` · Manual registration without a fixed list'
    entries = deck["registrations"]
    if deck["overrides"]:
        yield ""
        yield "**Declared overrides** " + ", ".join(deck["overrides"])
    for scope, label in (("wildcard", "Wildcard actions"), ("control", "Phase and surrender")):
        items = [handler(e) for e in entries if e["scope"] == scope]
        if items:
            yield ""
            yield f"**{label}** " + " · ".join(items)
    if not deck["cards"]:
        return
    yield ""
    yield "| Card | Effective ID | Printings | All actions | Activate | Exact registrations in priority order |"
    yield "|---|---:|---|---|---|---|"
    for card in deck["cards"]:
        prints = ", ".join(f'{p["zone"]} {p["copies"]}×{p["printedId"]}' + (" (Overframe)" if p["overframe"] else "")
                           for p in card["printings"])
        actions = " · ".join(handler(entries[n - 1]) for n in card["orders"]) or "—"
        name = card["name"].replace("|", "&#124;")
        yield (f'| {name} | {card["id"]} | {prints} | {card["coverage"]} | '
               f'{card["activation"]} | {actions} |')


def markdown(decks):
    total = sum(len(d["cards"]) for d in decks)
    yield "# WindBot executor registration audit"
    yield ""
    yield (f'{len(decks)} executors · {total} card identities counted once per deck · '
           f'{sum(d["copies"] for d in decks)} copies across main, extra and side decks')
    yield ""
    yield ("Each column uses the first applicable category. **Dedicated** means a predicate declared "
           "by this executor, including a lambda. **Shared** means another owner, typically a base class. "
           "**Unconditional** means an exact registration without a predicate. Shared engine checks still apply. "
           "**None** means no exact registration. Activate is evaluated separately from other actions.")
    yield ""
    yield ("Numbers show constructor order, including repeated actions. Wildcards are listed separately. "
           "Executor.DefaultNoExecutor only applies when the action has no exact handler. A card can be "
           "passive, material, a target, or handled in a callback. Check these before treating a gap as a defect. "
           "A registered predicate can still decline every offer. This audit runs no effects or duels.")
    yield ""
    yield "| Executor | Format | IDs | Dedicated | Shared | Unconditional | None | Wildcards |"
    yield "|---|---|---:|---:|---:|---:|---:|---:|"
    for deck in decks:
        name = deck["name"]
        counts = " | ".join(str(deck["counts"].get(kind, 0)) for kind in KINDS)
        wildcards = sum(e["scope"] == "wildcard" for e in deck["registrations"])
        anchor = name.lower().replace(" ", "-")
        yield f'| [{name}](#{anchor}) | {deck["format"]} | {len(deck["cards"])} | {counts} | {wildcards} |'
    for deck in decks:
        yield ""
        yield from details(deck)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--output", type=Path, help="Defaults to a new run under Artifacts/WindBot")
    parser.add_argument("--focus", nargs="+", metavar="DECK", help="Also write focus.md for these Deck= names")
    parser.add_argument("--configuration", choices=["Debug", "Release"], default="Release")
    parser.add_argument("--msbuild")
    parser.add_argument("--compiler")
    args = parser.parse_args()
    output = args.output.resolve() if args.output else bot_tool.new_artifact_directory("coverage")
    output.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory(dir=output) as temp:
        report = probe(args, Path(temp))
    decks = report["decks"]
    verify_registry(decks)
    decks.sort(key=lambda d: d["name"].casefold())
    if args.focus:
        unknown = set(args.focus) - {d["name"] for d in decks}
        if unknown:
            raise ValueError("Unknown Deck= names: " + ", ".join(sorted(unknown)))
    overframes = json.loads((WORKSHOP / "overframes.json").read_text(encoding="utf-8-sig"))
    for deck in decks:
        if deck["file"]:
            path = BOT / "Decks" / deck["file"]
            verify_deck(path, deck["printings"])
            deck["deckSha256"] = digest(path)
        summarize(deck, overframes)
    (output / "coverage.json").write_text(json.dumps(report, ensure_ascii=False, indent=2), encoding="utf-8")
    (output / "coverage.md").write_text("\n".join(markdown(decks)) + "\n", encoding="utf-8")
    if args.focus:
        subset = [d for d in decks if d["name"] in args.focus]
        (output / "focus.md").write_text("\n".join(markdown(subset)) + "\n", encoding="utf-8")
    print(f'{len(decks)} executors, {sum(d["copies"] for d in decks)} copies verified. Reports in {output}')


if __name__ == "__main__":
    try:
        main()
    except (ValueError, OSError, subprocess.SubprocessError) as error:
        sys.exit(str(error))
