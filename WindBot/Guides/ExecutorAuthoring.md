# Writing and improving WindBot executors

[WindBot quick start](../README.md) · [Deck reference](DeckReference.md) · [Deck Workshop](../../DeckWorkshop/README.md)

A WindBot executor decides which offered action to take and answers the prompts that follow it. Start with one opening, interruption or failed decision you can reproduce. The sections below follow that decision from the card script to a duel.

| Stage | What to do |
| --- | --- |
| **1 · Establish the expected play** | Match the deck list, card text and host Lua. Record one outcome and one counterexample. [Start with one observable behavior](#start-with-one-observable-behavior) |
| **2 · Implement the decision** | Use the [RDA scaffold](../Templates/RdaPlannerExecutor.cs.template) for a new deck. Trace who accepts the offer, answers each prompt and resets the state. [Dispatcher](#keep-the-dispatcher-contract-intact) · [Prompt stages](#route-each-prompt-at-its-actual-stage) |
| **3 · Package the deck** | Keep the deck's runtime logic in its registered executor file and its checks under `Tools/Executors/<deck>/`. [Registration and packaging](#register-and-package-the-whole-executor) |
| **4 · Check the outcome** | Build, run focused checks, observe the host's actual prompts, then compare frozen builds. [Registration audit](#audit-executor-registrations-offline) · [Duel traces](#duel-traces) · [Match evidence](#test-correctness-before-comparing-strength) |

## Copyable starter prompt

Use this template when asking someone to build or improve a deck. Replace the bracketed inputs with the actual list and format. The optional three-person split assigns implementation, card review and testing to different people.

<details>
<summary>Show the copyable request and the variation for an existing executor</summary>

```text
Create a new normal WindBot executor for [DECK NAME] in this workspace.

Inputs:
- Deck list: [path to .ydk, or the exact Main/Extra/Side list]
- Registration: Deck="[NAME]", deck file="AI_[NAME]"
- Format/rules and banlist: [intended format, or explicitly unrestricted]
- Combo notes: [opening hands, routes, desired end boards; optional]
- Reference executor/replays: [explicit paths or links; optional]
- Test data/host: [configured cards.cdb, loaded scripts and compatible server;
  reuse this workspace's recorded configuration if these are already available]
- Arena opponents: TheCrimsonKing and Swordsoul, plus [optional other opponents]

Implement and validate the executor. Spawn three agents for implementation,
independent card and prompt review, and Arena testing.
Coordinate file ownership and review their work together before accepting it.

1. Read the root and WindBot contributor instructions, applicable local/user
   instructions, WindBot/Guides/ExecutorAuthoring.md and the executor skill if
   available. Work in WindBot, preserving the separate SKYNET training project.
   Inspect existing implementations before creating a duplicate. Preserve user
   changes and the supplied deck list; propose deck changes separately.
   Resolve inputs from the supplied files and current workspace configuration.
   Ask only for essential missing inputs; state any remaining assumptions.

2. Start new executors from WindBot/Templates/RdaPlannerExecutor.cs.template
   and the live TheCrimsonKingExecutor. Reuse their separation of observations,
   deck-specific prediction/search and execution of actual legal offers.
   Implement this deck's effects explicitly; copying RDA priorities is not card
   coverage. For an existing executor, preserve its working behavior and make
   bounded changes rather than forcing a full rewrite. Preserve the baseline
   source, executable and resources before building any candidate.

3. Read every supplied card's text and the matching scripts loaded by the host.
   Check IDs, effect descriptions, costs, targets, prompt order, once-per-turn
   rules, summon/material restrictions and locks. Reuse relevant DefaultExecutor
   or maintained executor behavior with its callbacks and reset lifecycle.
   Record exact source revisions and distinguish implemented effects, inherited
   behavior, intentional non-use and unsupported effects.

4. Implement the supplied combos plus practical opening, going-second, recovery
   and follow-up decisions. If no combo notes are supplied, derive a bounded set
   of representative routes from the actual deck and scripts. Replan from the
   observed state after interruption. Test relevant Ash, Veiler/Imperm, Droll,
   removal and negation timings, including costs already paid and lost materials.
   If a line cannot legally recover, choose and explain its best available
   fallback. Do not assume every hand can reach the same end board.

5. Follow the guide's legal-offer, hidden-information and callback contracts.
   Give each prompt one owner, use the correct activation/resolution context,
   handle mandatory triggers, and reset per-duel/turn/chain state correctly.
   Rejected candidates must not mutate selections or usage flags. Keep planner
   predictions separate from client state and bound the complete search lifetime.
   Preserve C# 6 and the repository's formatting/project inclusion conventions.

6. Keep the registered executor and all its deck-specific runtime code together
   in Game/AI/Decks/<Name>Executor.cs. Put deck-specific checks and launchers
   in Tools/Executors/<deck>/ using the exact registration name.
   Package the completed executor with its .ydk, an English BotWrapper/bot.conf
   entry and a translated entry under BotWrapper/locales for each other language.
   Select an existing dialog in that language. Preserve existing names. For a completed new
   executor use [Deck("NAME", "AI_NAME")], which defaults to Normal; verify the
   compiled registration and resources. Normal is a registration category, not
   evidence that all effects or matchups have been tested.

7. Build Debug and Release Any CPU. Add focused checks for changed decisions,
   prompt stages, rejected offers, interruption and resets. Use native Lua-backed
   fixtures to verify actual opening hands, intermediate moves and end boards
   for the supported combos and recovery cases. Do not count model replay or
   process completion as combo proof. Arena does not inject combo hands.

8. Run a completion pilot, then aim for at least 20 best-of-three matches per
   opponent per version. For an existing executor, compare baseline and candidate
   with identical decks, database/scripts, settings and frozen opponents. For a
   brand-new executor without an older version, report an initial benchmark,
   not an invented before/after improvement. Freeze learning and RDA memory;
   verify that in logs. Test both play orders where supported and record actual
   first-player distributions. Do not claim the unknown core RNG was seeded.
   Read Arena's instructions before operating it.

9. Inspect losses and failed prompts, make targeted corrections, and rerun the
   relevant checks. Keep comparison results tied to their exact tested binaries.
   Separate code fixes from deck changes. Do not promote a candidate with an
   unresolved material regression merely because its unit checks pass. Preserve
   the previous working version and explain rejected changes and uncertainty.

10. Update existing documentation with supported routes, unverified effects,
    reproducible commands and actual limits. Save exact source/binary/deck/data
    identities, logs and test receipts in Artifacts/<Deck>/<run>/ using the exact
    registration. Keep unfinished progress and the next step there. Add a bot
    changelog entry only when its change is complete. Record completed feature
    or tooling changes independently. Report builds, focused checks, native
    scenarios and Arena matches separately, including failures, disconnects,
    exclusions and sample sizes. Follow this repository's commit/push
    instructions. Finish with the result, evidence and remaining gaps.
    Mark blocked or untested requirements as open.
```

For an improvement request, replace the opening sentence with:

```text
Improve the existing [DECK NAME] executor at [SOURCE PATH]. Preserve its names
and deck list. Investigate [failed replay/decision, missing cards or new combos],
and compare the changes against its current working version.
```

</details>

## Use the RDA structure for new executors

Start new work from the maintained
[RDA planner scaffold](../Templates/RdaPlannerExecutor.cs.template). The live
[TheCrimsonKingExecutor](../Game/AI/Decks/TheCrimsonKingExecutor.cs) is the complete
RDA reference. It separates observed state, deck-specific planning, and the
execution of legal offers. Fill in the new deck's card semantics and callback lifecycle explicitly;
copying RDA's cards, target priorities or simulated scores does not implement
another deck. The scaffold has no `[Deck]` registration or card model and is not
compiled into the bot until it is deliberately completed and integrated.

The model is a prediction. After every actual response, reconcile with observed
state and replan as needed. Its search must share one deadline including queue
wait and all phases, respect cancellation, and cap nodes/frontier resources.
Keep state immutable or isolated per search. Preserve short tactical handlers
for decisions that do not need a planner. Existing imported executors remain
available; convert them only as a bounded, measured change.

[Invoke-RdaPlannerChecks.ps1](../Tools/Executors/TheCrimsonKing/Invoke-RdaPlannerChecks.ps1) runs fixed-hand
model and scheduling checks with explicit binary, database and deck inputs and
a unique output directory. Those checks establish behavior of the RDA model and
its lifetime limits. They do not execute Lua or prove a stronger duel player.

## Start with one observable behavior

For a new executor, identify the actual `.ydk`, supported rule set, each important
card's matching Lua script, and the source revision being imported. For a repair,
start with the failed decision and its following prompts. Record an expected
action or board outcome and a counterexample, such as an interrupted search or
an unavailable material. A published executor or a high win count is useful
evidence, not proof that all of its branches are correct.

Check the [card identity rules](../AGENTS.md#card-identity-and-names) before
matching materials or effects. Alternate printings share an effective ID.
Use `CurrentCode` for a material's current name and the chain's activation
snapshot for the identity that activated an effect.

Search the numeric card ID in [DefaultExecutor](../Game/AI/DefaultExecutor.cs),
then in a relevant [deck executor](../Game/AI/Decks). Reuse the complete behavior:
registration order, handler, targets/materials/options, fields, and lifecycle
resets. Do not copy a large helper family without its callers.

Use the configured `cards.cdb` and the scripts actually loaded by the test host.
Check prompt order and legality against the matching Lua script.
`Util.GetStringId(cardId, offset)` encodes a prompt-string offset; it is not a
printed effect number. Verify the script call using that value, and the matching
`texts.str{offset + 1}` when needed. A description of `-1` is unknown context,
not permission to assume effect zero.

## Keep the dispatcher contract intact

| Owner | Contract to verify |
| --- | --- |
| [DecksManager](../Game/AI/DecksManager.cs) | A unique `[Deck("ExternalName", "AI_FileName", "Level")]` registers an executor and selects `Decks/AI_FileName.ydk`. `Normal` enters the default random pool; `Test` does not. |
| [GameAI](../Game/GameAI.cs) | Ordered `AddExecutor` handlers compete over offered candidates; the first accepted action wins. Reordering handlers changes behavior. |
| [Executor](../Game/AI/Executor.cs) | `Card`, `Type`, `ActivateDescription` and `CurrentTiming` describe the currently evaluated candidate. They are not later callback context. |
| [GameBehavior](../Game/GameBehavior.cs) | Parses authoritative protocol state and encodes responses. A deck executor must not parse packets or rewrite this state to make its plan succeed. |
| [ClientField](../Game/ClientField.cs) | Use `HasInDeck` and `GetCardCountInDeck` for own-deck identities. `Bot.Deck` contains hidden slots; only its count is usable directly. |

Evaluate strategic suitability, not a second copy of engine legality. A legal
option may still be strategically bad. Conversely, mandatory effects and mandatory
selection counts need a valid response even when the outcome is undesirable.

Only queue a selection or mark a use once the handler accepts the action. Rejected
handlers must not leave pending selections or consumed resources behind. A
`SpellSet` handler accepts the current `Card`; `AI.SelectCard(otherCard)` does not
change which candidate is being set. Phase changes and surrender may have no
card context.

Treat unknown opponent `Id == 0` and `Data == null` as normal. Do not infer the
identity of a hidden slot, or query an engine's private state. Read dynamic attack,
level, position and location from current observations, not immutable database
definitions. Per-duel mutable state belongs to the executor instance.

## Route each prompt at its actual stage

| Stage | Reliable source context |
| --- | --- |
| New link in `OnChaining(player, card)` | Use the callback arguments. The new link is appended after this callback. |
| Activation cost or target selection | `Duel.GetCurrentChainCard()` while the chain is being built; check controller, identity, hint and actual candidate locations. |
| Effect resolution | `Duel.GetCurrentSolvingChainInfo()`; prefer its `ActivatePlayer`, `IsActivateCode`, `ActivateLocation` and other activation snapshots. |
| Non-chain prompt | Callback arguments plus explicitly maintained, narrowly scoped state for that actual prompt. |

See [Duel](../Game/Duel.cs) and [ChainInfo](../Game/ChainInfo.cs). During resolution,
the newest chain card may be a different effect. Do not fall back to
`Util.GetLastChainCard()` or the executor's candidate `Card` to guess ownership.
Use `RelatedCard` only when a live object comparison is actually needed.
If ownership is unknown, return the base/null fallback instead of inventing it.

Mandatory triggers can bypass activation handlers. Put their required choices in
the callback that receives the actual prompt. For each effect with several
prompts, verify the Lua hint, candidate zones, option values, and order of requests.
Give an effect either a matching preselection queue or a callback that owns that
prompt; a callback response does not consume a duplicate queued selection.

Return distinct objects from the offered candidate list. Respect `min`/`max`;
an empty cancellation is allowed only when the prompt is cancelable. Use
`Util.CheckSelectCount(preferred, cards, min, max)` when its fill/truncate behavior
matches the intended policy; it is not a substitute for choosing a meaningful
fallback order. The helper cannot prove a strategy, and the dispatcher still
validates the result. Return an offered option's index for `OnSelectOption`.

`OnSelectPlace` must return a legal bitmask intersecting its `available` argument.
Calling `AI.SelectPlace` inside that override affects a future queued preference,
not the current response. Inspect [GameAI.OnSelectPlace](../Game/GameAI.cs) when
testing placement. Do not copy zone logic for a different controller or zone type.

## Keep state small and tied to observed events

An accepted activation is not a resolved effect. A cost may already be paid even
if the effect is later negated. Model those states separately when the distinction
changes a later decision. Clear temporary prompt context when consumed or retired;
clear per-chain state at chain end and per-turn state at the correct new turn.
Call the base hook when overriding lifecycle behavior it owns.

[DefaultExecutor](../Game/AI/DefaultExecutor.cs) already owns player-hint tracking,
Infinite Impermanence zone-hint tracking, and their relevant resets. Reuse these
facts instead of introducing a second predictive tracker by default. Do not clear
protocol-owned lists such as `Duel.LastChainTargets` from a deck hook merely to
hide stale context; trace the producer and consumer first.

For combos, use current board/resource facts to decide whether an available action
advances the route. Re-evaluate after interruption. Record only the missing state
that cannot be recovered from observations. A bounded planner is a separate design
choice requiring explicit state, cancellation and resource limits; mutable
WindBot predicates cannot be evaluated as if they were pure planner scores.

## Register and package the whole executor

Pair the unique `[Deck]` registration with its `.ydk`. Add roster entries when ready for Solo.
`Game/AI/Decks/*Executor.cs` compiles automatically. Keep each executor's
deck-specific planner, state and callback code together in its registered file.
`Decks/*.ydk` and `Dialogs/*.json` copy to the output at build time. Place maintained checks,
fixture inputs and launchers in `Tools/Executors/<deck>/` and write generated
receipts to `Artifacts/<Deck>/<run>/` with a fresh run name. Preserve the exact
registration in both paths. Use `Artifacts/Batches/<run>/` for multi-deck comparisons.

Maintain the English roster and every localized roster together. Each entry selects
the exact registered `Deck` and an existing dialog stem such as `Universal.EN`.
Translate the heading and description and retain the same gameplay flags across languages.
Use the same order in every menu. Place Standard entries before `# Rush Support Start`
and Rush entries inside the final block ending at `# Rush Support End`.
Assign a difficulty or specialty group. Standard levels `AI_LV1` through `AI_LV5`
control random Solo matchmaking, with LV5 in Expert. The executor's registration
level controls the standalone random pool and HTTP discovery separately.
[Review the promotion evidence](DeckReference.md#solo-level-review).

For a withheld bot, set `NotFinished` and record its ID and reason in
[`SOLO_EXCLUSIONS`](../Tools/Sync/rosters.py). Remove its entries from every
roster. Sync also removes those entries from previously published menus.
[English roster](../BotWrapper/bot.conf) · [Localized rosters](../BotWrapper/locales/) · [Sync and validation commands](../README.md#sync-the-mdpro4-solo-bots)

Build from the workspace root with Visual Studio/MSBuild:

```powershell
msbuild WindBot/WindBot.sln /t:Build /p:Configuration=Debug /p:Platform="Any CPU"
msbuild WindBot/WindBot.sln /t:Build /p:Configuration=Release /p:Platform="Any CPU"
```

Use C# 6-compatible code and the current .NET Framework 4.8 APIs. Follow the
project's Allman braces and four-space indentation. Build only the explicitly
selected and reviewed import; a source inventory is not compilation approval.

### Check Solo and server integration

From the workspace root, test the rosters without companion checkouts, exercise
the Unity dialog reader with PowerShell 7 or check HTTP launches on an ephemeral
loopback port after a Release build.

```powershell
python -m unittest discover -s WindBot/Tools/Sync
pwsh -NoProfile -File WindBot/Tools/Test-UnityDialogs.ps1
python WindBot/Tools/check_http.py --exe WindBot/bin/Release/WindBot.exe --database DeckWorkshop/Data/standard/cards.cdb
```

The Unity check reads every dialog with JSON.NET. The standalone client uses
the .NET Framework serializer. Opening a Solo lobby in a packaged player is a
separate release check. See [dialog provenance](../resource-provenance.json)
for the source of `default.json` and its identical `Universal.EN.json`.

## Audit executor registrations offline

From the workspace root, use the [build prerequisites](../README.md#build-and-check-on-windows-or-linux)
and the bundled Standard and Rush databases. No host is required.

```powershell
python WindBot/Tools/test_executor_coverage.py
python WindBot/Tools/executor_coverage.py --focus Kairyu-Shin CyberDragonFusion Shaddoll_2025 --output Artifacts/WindBot/coverage-example
```

The [audit](../Tools/executor_coverage.py) builds an isolated Release client,
constructs every registration and checks each fixed YDK against the cards
WindBot loads. `coverage.md` and `coverage.json` cover the full registry.
`--focus` adds `focus.md` for the named decks. Omit `--output` to create a fresh
`Artifacts/WindBot/coverage-<unique>/` directory. Manual executors have no fixed list.
Alternate artwork and Overframes retain their printed IDs and count together
under the effective identity.

Read **Activate** separately from other actions. The report lists deck-specific,
shared, unconditional and missing exact handlers, plus wildcard actions and
overrides. A missing handler may represent a passive card, material, target or
callback. The audit never invokes predicates. Use [prompt checks](DeckReference.md#guide-openings-and-prompt-checks)
or a [duel trace](#duel-traces) to inspect decisions.

## Duel traces

After a Release build, open a compatible Standard room. From the workspace root,
choose a fresh run directory and resolve the database before entering the client
directory. Capture is optional and requires an absolute, non-root path.

```powershell
$run = Join-Path $PWD 'Artifacts/Shaddoll_2025/trace-example'
$cardDb = (Resolve-Path 'DeckWorkshop/Data/standard/cards.cdb').Path
Push-Location WindBot/bin/Release
try {
    .\WindBot.exe Deck=Shaddoll_2025 Host=127.0.0.1 Port=7911 "DbPath=$cardDb" "TraceData=$run/traces"
} finally { Pop-Location }

python WindBot/Tools/analyze_traces.py --traces "$run/traces" --output "$run/summary.json" --decisions-csv "$run/decisions.csv"
```

[Analyze the JSONL](../Tools/analyze_traces.py) for observed choices, fallbacks,
completion and results. The client captures idle commands, card selection,
select/unselect and chain decisions. Battle, tribute, sum and other prompts
have limited or no detail. [Arena](../../Arena/README.md#structured-duel-traces)
can associate captures with a participant, `TraceRoom` and `TraceMatchOrder`.
Local HTTP launches use `tracedata`, `traceroom` and `traceorder`. Only loopback
requests may set a trace directory.

## Test correctness before comparing strength

| Evidence | What it establishes | What it does not establish |
| --- | --- | --- |
| Debug/Release build and registration check | APIs, resources and names integrate. | Prompt correctness or strength. |
| Focused C# fixture in `Tools/Executors/<deck>/` | A specified decision/prompt/reset produces the expected result. | Full Lua resolution or engine legality. |
| Controlled native duel with matching scripts/CDB | Actual offers and prompt sequence complete for that scenario. | General coverage or a reproducible core RNG seed. |
| Frozen Arena comparison | Observed results against recorded opponents and settings. | Correctness of an individual combo or a universal win rate. |

For a callback regression, instantiate the executor and actual client-state types
with explicit inputs. Exercise the accepted action and its prompt through the
dispatcher when practical; testing a private helper alone can miss selection
queues or fallback behavior. Include the interrupted/canceled path and the reset
before a second duel, turn or chain. Use real `ClientCard` candidates from the
fixture, and an explicitly configured database for metadata-dependent checks.

A useful combo fixture specifies the opening hand or board, offered actions,
the expected intermediate result, the final resource/board goal, and one result
that must not happen. Include interruption at a relevant step. Synthetic state
and offered candidates are test inputs, not evidence that a native engine would
offer the same actions. Do not add hidden opponent identities to the bot's view.

[Arena](../../Arena/README.md) currently schedules matches and collects rankings.
Its UI does not inject arbitrary hands or board states, and it does not assert
combo milestones. Use focused fixtures for those checks, then use Arena to assess
the working executor across opponents and both play orders. The existing
[native smoke tool](../../SKYNET/Tools/Skynet/native_smoke.py) can run explicitly
selected executable/deck inputs in isolated processes, using no-shuffle fixtures;
it is a completion check, not an arbitrary-board scenario editor. Its policy seed
is not a duel/core seed. The host's RNG seed remains unknown.

Preserve the previous binary and its decks/dialogs as a separate baseline before
building a candidate. Record source revision, executable hash, deck hashes,
CDB/script version, host/protocol settings, seat, timeouts, completion and disconnect
counts, and the server-reported result. Run a small completion pilot before a
larger frozen comparison. Investigate stalled prompts and bad selections before
tuning priorities from win rates. Arena's best-of-three match totals are not
individual-duel totals. A successful process exit is not a win.

Report exactly what ran, which fixtures passed, and which behaviors remain
unverified. Do not promote a checkpoint or claim a stronger executor from a
build or protocol smoke test alone.
