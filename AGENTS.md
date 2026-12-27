# MDPro4 AI workspace contributor instructions

## Project boundaries

This repository has three independent source folders:

- `WindBot/`: the normal WindBot project restored from the explicitly selected
  `windbot-elder` checkout. Preserve `WindBot.sln`, `WindBot.csproj`, `WindBot.exe`,
  `BotWrapper`, namespaces, executor registrations and deck names. Read its own
  `AGENTS.md` before changing the normal bot. Keep only registered executor
  files in `WindBot/Game/AI/Decks/`. Keep deck-specific runtime helpers in the
  owning executor file and its developer tools in `WindBot/Tools/Executors/<deck>/`.
  Use the exact registered deck name for the tools folder.
- `SKYNET/`: the existing experimental training AI. Read `SKYNET/AGENTS.md` for
  policy, legality, hidden information, training and evidence requirements. Its
  solution is `SKYNET/Skynet.sln`, output `SKYNET.exe`. The normal WindBot collection
  is not automatically part of SKYNET's policy or training.
- `Arena/`: the comparison dashboard and dedicated-server tools. Read
  `Arena/AGENTS.md` before changing it. Bootstrap/process tools live in `Arena/Tools`.

`DeckWorkshop/` supplies the versioned card databases, Lua snapshots, provenance
and preparation tools used by Arena’s Deck Workshop. Its [guide](DeckWorkshop/README.md)
explains which inputs work offline and which require a compatible duel host.

These folders share this repository's Git history, not compiled C# source or
mutable duel state. Do not merge the two agents' decision/callback lifecycles.
Expedition gameplay, progression and campaign content remain outside scope.
The retired `LegacyWindBot/` and `Files for MDPro4/` folders are preserved in the
local `Artifacts/retired-local-folders-20261102/historical-folders.zip` archive.
Use `WindBot/` for current normal-bot source. Historical archives and existing root
build/artifact folders are not current build inputs or publication payloads.

## Runtime data and safety

The user selected dialogs from
`D:\Programs\GitHub\MDPro4_Data\Data\Windbot\Dialogs` and the English bot roster
from `D:\Programs\GitHub\MDPro4_Data\Data\locales\en-US\bot.conf`.
Both projects contain versioned dialog copies; `default.json` aliases the supplied
`Universal.EN.json`. The maintained English Solo roster lives in
`WindBot/BotWrapper/bot.conf` and other languages in `WindBot/BotWrapper/locales/`.
Add new playable bots to every language and publish through the
[WindBot sync workflow](WindBot/README.md#sync-the-mdpro4-solo-bots).
Preserve original names and record provenance when refreshing these copies.

Use explicitly configured card databases and duel servers. Never inspect hidden
opponent identities, fabricate legal responses, kill unrelated processes, or
overwrite external game settings. Preserve the WindBot/YGOSharp licenses and
attribution. Do not automatically compile downloaded or source-indexed research.
External repositories are read-only references unless separately authorized.

Keep working prompts, resume instructions and short progress tables in the
ignored root `Handoff/` folder. Leave downloaded `Combo Sheets/` in place.
Treat past handoffs as context unless the owner explicitly resumes one.
Keep local run evidence under `Artifacts/<Deck>/<run>/` using the exact
registration. Use `Artifacts/Batches/<run>/` for comparisons across decks
and `Artifacts/<project>/<run>/` for shared tools. Keep existing run IDs,
frozen inputs and test receipts intact when resuming.

## Validation and collaboration

Use agents to help on each task. Give them independent checks or distinct edit
scopes, then review the combined result before staging.

Build classic C# projects with Visual Studio/MSBuild for .NET Framework 4.8.
Keep C# 6 compatibility for legacy Mono. Use four spaces, Allman braces and
UTF-8/CRLF for C#; avoid unrelated formatting. New C# source needs project inclusion.
The removed standalone Tests project must not be restored.

From this workspace root, use the applicable checks:

```powershell
msbuild WindBot/WindBot.sln /p:Configuration=Debug /p:Platform="Any CPU"
msbuild WindBot/WindBot.sln /p:Configuration=Release /p:Platform="Any CPU"
msbuild SKYNET/Skynet.sln /p:Configuration=Debug /p:Platform="Any CPU"
msbuild SKYNET/Skynet.sln /p:Configuration=Release /p:Platform="Any CPU"
python SKYNET/Tools/Skynet/test_learning.py
python SKYNET/Tools/Skynet/test_ygo_agent_inspection.py
python SKYNET/Tools/Skynet/test_ygo_agent_shadow.py
python SKYNET/Tools/Skynet/test_demonstrations.py
python Arena/Tools/test_arena_process_owner.py
```

For Arena, run `npm test` and `npm run build` from `Arena/`. Report builds,
regressions, protocol smoke tests and real duel outcomes as separate evidence;
none proves competitive playing strength. Keep training opt-in and evaluation
frozen; no automatic checkpoint promotion.

Commit each independent change, bug fix or feature separately. Give every
commit a clear title and a body describing what changed and why. Add a concise
root `CHANGELOG.md` entry for each completed change, import and merge. Keep
unfinished bot work in local progress records and use the
[deck-only WIP convention](CONTRIBUTING.md#record-each-change) for its commits.
Announce the bot change once, when complete.
Port each accepted WindBot source commit in its own local commit. Include its full
`WindBot-Upstream:` SHA in the commit body and describe any local adaptations.
Keep local follow-up improvements separate. Record skipped revisions and the
last reviewed tip in [the WindBot receipt](WindBot/executor-provenance.json).
Follow [the import workflow](WindBot/AGENTS.md#review-windbot-updates) and
preserve the listed exclusions during later ports.

Preserve user changes and use explicit staged paths. Push completed updates to
the private SKYNET repository unless the owner reserves the push. Companion
game commits remain local unless asked.
Use the root [README](README.md) to direct readers to each project. Update the
owning guide with prerequisites, working directory, exact commands and actual
limits. When moving a section, update its inbound links and heading fragments. Do not add standalone design documents unless requested. Read
`AGENTS.local.md` and `AGENTS.user.md` when present.
