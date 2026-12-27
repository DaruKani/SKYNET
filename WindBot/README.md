# WindBot

[Workspace](../README.md) / **WindBot** &nbsp;·&nbsp; [Deck reference](Guides/DeckReference.md) &nbsp;·&nbsp; [Executor authoring](Guides/ExecutorAuthoring.md) &nbsp;·&nbsp; [Arena](../Arena/README.md)

WindBot plays a chosen deck using its registered C# executor. Start with a local build and a registration check. To watch it play, connect the same build to a compatible MDPro4 or YGOPro duel host.

## Build and check on Windows or Linux

Run these commands from the **workspace root**, the directory containing `WindBot/`. On Linux use `python3` in place of `python`.

| Platform | Build prerequisites |
| --- | --- |
| Windows | Python 3.8+, Visual Studio or Build Tools with .NET desktop build tools and the .NET Framework 4.8 targeting pack. The launcher discovers MSBuild. |
| Linux | Python 3.8+, Mono development tools with a recent C# compiler, MSBuild or xbuild, 4.8 reference assemblies and `libsqlite3.so.0`. The project uses Mono's SQLite mapping in `WindBot.exe.config`. [Mono reference profiles](https://www.mono-project.com/docs/about-mono/compatibility/) · [dllmap](https://www.mono-project.com/docs/advanced/pinvoke/dllmap/) |

```powershell
python WindBot/Tools/bot_tool.py doctor --database DeckWorkshop/Data/standard/cards.cdb
python WindBot/Tools/bot_tool.py build --configuration Release
python WindBot/Tools/bot_tool.py check --configuration Release --database DeckWorkshop/Data/standard/cards.cdb --deck WindBot/Decks/AI_TheCrimsonKing.ydk --registration TheCrimsonKing --output Artifacts/first-rda-check
```

A successful check loads native SQLite, finds the deck's cards in the selected database, and confirms the exact compiled registration. Open `Artifacts/first-rda-check/report.json` for the receipt. Use a new output directory on each run.

The solution produces `WindBot/bin/Release/WindBot.exe` and `WindBot/BotWrapper/bin/Release/Bot.exe`. Omit `--configuration` on **build** to compile Debug and Release. **Check** and **run** default to Debug, so pass the configuration you built. An explicitly selected frozen executable can be supplied with `--bot-exe`. [Portable launcher](Tools/bot_tool.py) · [Visual Studio solution](WindBot.sln)

## Join a duel

Start a compatible duel host and open a room. In this example it listens on port 7911 and uses the same Standard database and scripts. Replace the database, protocol version or room password if your host uses different settings.

```powershell
python WindBot/Tools/bot_tool.py run --configuration Release --database DeckWorkshop/Data/standard/cards.cdb --deck TheCrimsonKing --host 127.0.0.1 --port 7911
```

`--deck` takes the exact registration name, such as `TheCrimsonKing`. `--deck` on **check** takes the path to a `.ydk` file. The native client can fall back to a random Normal executor for an unknown name, so confirm the registration when trying a new deck. The launcher sets the working directory to the selected runtime. [Bot roster](BotWrapper/bot.conf) · [Deck lists](Decks/) · [Executors](Game/AI/Decks/)

## Find a deck or write your own

| Goal | Open |
| --- | --- |
| Work on Shaddoll 2025, Blue-Eyes 2025, Witchcraft, Sky Striker, Voiceless, Metalmorph, Destiny Board or the RDA planner | [Deck reference and exact check commands](Guides/DeckReference.md) |
| Run one of the eight MDPro4 Rush bots or investigate memory growth across rematches | [Rush registrations, checks and launch command](Guides/DeckReference.md#rush-duel) |
| Create an executor from a deck list | [Deck Workshop](../DeckWorkshop/README.md) · [RDA C# scaffold](Templates/RdaPlannerExecutor.cs.template) |
| Implement a decision, prompt or recovery route | [Authoring guide](Guides/ExecutorAuthoring.md) · [Copyable starter prompt](Guides/ExecutorAuthoring.md#copyable-starter-prompt) |
| Check imported decks and previously measured matchups | [Source revisions and results](Guides/DeckReference.md#executor-origins) |

Keep each deck's implementation in one registered `Game/AI/Decks/*Executor.cs` file, its `.ydk` in `Decks/`, and its fixtures and launchers in `Tools/Executors/<deck>/`. The folder name matches the registration exactly. A generated starter registers as `Test` and needs implemented card effects and prompt handling before it can play its intended strategy. [Executor tools](Tools/Executors/) · [Contributor instructions](AGENTS.md)

## Toon FTK / OTK (experimental)

`Deck=Toon` loads the custom `Decks/AI_Toon.ydk` and is registered as
`Test`. Use a compatible custom/offline room, card database and scripts.
The executor follows the [Toon FTK guide](https://www.ygocombo.com/guides/toon-ftk/)
and uses a bounded, deck-local burn planner, with control and battle
fallbacks when immediate lethal is unavailable. Only engine-offered legal
actions are executed; a predicted lethal is not a guaranteed duel result.

From the WindBot root, after building Debug, run the observed-state
regression harness with the matching database:

```bat
Tools\Executors\Toon\Test-ToonFTK.bat "PATH_TO_CARDS.CDB"
```

The limited-Table #320 fixture holds the remaining Table and checks the
Bookmark search. The World reset checks distinguish the limited route
from the three-Table #43 route, which saves the reset during Magician's
search. See [Toon routes and validation](Guides/DeckReference.md#toon)
for the native scenarios, test results and limits.

### Toon Extra Deck options

The normal burn line takes priority. With battle available the bot projects
direct damage, including Ultimate and a possible Main Phase 2 Cannon finish.
Control can turn a spent Rabbit into Ultimate for pressure or recovery while
retaining an interruption. Spare bodies can make I:P into S:P or Dharc.
The last-resort Tornado, Exciton, S:P and Zeus lines retain their separate
resource checks. The bot has no dedicated Karmael, Ophion or Dark Rebellion
route and does not plan Zeus's optional overlay refill.

## Audit executor registrations offline

See [guide openings and prompt checks](Guides/DeckReference.md#guide-openings-and-prompt-checks) for the grouped card check, offline suites and native duel commands. The [Arena comparison table](Guides/DeckReference.md#existing-bot-comparisons-in-arena) separates each revised bot by opponent.

From the workspace root, use the build prerequisites above and the versioned
Standard and Rush databases in `DeckWorkshop/Data/`. No duel host is needed.

```powershell
python WindBot/Tools/test_executor_coverage.py
python WindBot/Tools/executor_coverage.py --focus Umi CyberDragonFusion Shaddoll2025
```

The [audit](Tools/executor_coverage.py) builds an isolated Release client, constructs
each registered executor and checks every fixed YDK against the cards loaded by
WindBot. `Artifacts/coverage/coverage.md` and `coverage.json` cover all registrations.
Optional `--focus` takes exact `Deck=` names and also writes `focus.md`. Manual
executors have no fixed list. Alternate artworks and Overframes retain their printed
IDs and count under the identity WindBot uses for matching.

Read the **Activate** column separately from other actions. The audit distinguishes
deck predicates, shared predicates, unconditional registrations and missing exact
handlers. It lists wildcard actions and overrides separately. A gap can be a
passive card, material, a target or a callback decision. The audit never invokes
predicates or tests gameplay. Use [duel traces](#duel-traces) to inspect actual choices.

## Duel traces

To inspect a decision, start a compatible room. From the workspace root, set an absolute trace directory and database path **before** entering the runtime directory. The native client loads its deck and dialogs from the working directory.

```powershell
$traceDir = [IO.Path]::GetFullPath((Join-Path $PWD 'Artifacts/shaddoll-traces'))
$cardDb = (Resolve-Path 'DeckWorkshop/Data/standard/cards.cdb').Path
Push-Location WindBot/bin/Release
try {
    .\WindBot.exe Deck=Shaddoll2025 Host=127.0.0.1 Port=7911 "DbPath=$cardDb" "TraceData=$traceDir"
} finally { Pop-Location }

python WindBot/Tools/analyze_traces.py --traces "$traceDir" --output Artifacts/shaddoll-trace-summary.json --decisions-csv Artifacts/shaddoll-decisions.csv
```

The optional JSONL capture records public observations and the executor's responses to supported idle-command, card, select/unselect and chain prompts. The analyzer summarizes choices, fallbacks, capture completion and duel results. Battle, tribute, sum and other uncovered prompt types have limited or no decision detail. Arena can tag traces by room, participant and match order. [Trace analyzer](Tools/analyze_traces.py) · [Arena](../Arena/README.md)

## Command-line options

When launching `WindBot.exe` directly, pass `Key=Value` arguments. Quote the entire argument when a path or value contains spaces.

| Option | Purpose |
| --- | --- |
| `Deck`, `DeckFile`, `Name`, `Dialog` | Select a registered executor, optionally override its card list, and set its nickname and dialog stem. `DeckFile` changes cards while retaining the selected executor's decisions. |
| `DeckCode` | Load an in-memory list from [Deck Workshop](../Arena/README.md#try-a-list-in-a-challenge). Takes priority over `DeckFile`. Use URL-encoded `deckcode` over HTTP. A malformed override fails the launch. |
| `Host`, `Port`, `HostInfo`, `Version` | Set the duel server, port, room password and protocol version. |
| `DbPath`, `Config` | Set the card database or load additional options from a file. Command-line values take precedence. |
| `Debug`, `LogPath`, `Chat` | Enable detailed diagnostics, append a log to an explicit path, or control bot chat. Use a Debug build for movement and start/result messages. |
| `GoFirst` | Use `GoFirst=True` or HTTP `gofirst=true` to choose first when offered. False leaves the choice to the executor. |
| `Seed` | Set a nonzero integer (HTTP `seed`) for the standalone bot’s random decisions. Zero chooses a fresh seed. This leaves the duel engine and opponent independent. |
| `UsePreErrataEffects` | Leave this off for the bundled scripts. On a host running historical scripts, `UsePreErrataEffects=True` enables matching decisions in supported classic decks. [Classic card effects](#classic-card-effects) |
| `Hand` | Force the rock-paper-scissors choice for a fixture. Use 1 for scissors, 2 for rock or 3 for paper. |
| `TraceData`, `TraceRoom`, `TraceMatchOrder` | Enable structured capture in an absolute, non-root directory and optionally identify the room and match order. Capture is off by default. |
| `ServerMode`, `ServerPort`, `ServerBindAddress` | Start the HTTP launcher, choose its port and select the local address it listens on. |

### Classic card effects

The duel host runs the card scripts. To reproduce the 2008 Cat Synchro combinations, the host needs the original effects of Rescue Cat and Dark Strike Fighter. The 2009 Blackwing lines depend on the older effects of Goyo Guardian and Brionac, Dragon of the Ice Barrier. The command-line flag only changes the bot’s decisions. It does not install scripts or change the host’s rules.

## Server mode

An Arena participant can be a locally managed WindBot server or one you start yourself. From the Release output directory, start the launcher with a database matching the duel host. The port here serves HTTP launch requests. The `port` in a launch request belongs to the duel room.

```powershell
.\WindBot.exe ServerMode=True ServerPort=2399 "DbPath=D:/YourGame/Data/locales/en-US/cards.cdb"
```

The default listener is `127.0.0.1`. To reach a remote WindBot from Arena, set `ServerBindAddress` to the machine's local network IP and configure that address in Arena. Limit access to the intended clients. The launcher uses TCP directly and needs no Windows HTTP URL reservation.

With the launcher and room running, open this URL to start one client.

```text
http://127.0.0.1:2399/?name=WindBot&deck=TheCrimsonKing&host=127.0.0.1&port=7911
```

Required query parameters are `name`, `host` and `port`. Optional parameters include `deck`, `dialog`, `version`, `password`, `hand`, `chat` and `debug`. Local trace launches also accept `tracedata`, `traceroom` and `traceorder`. The duel host must already be running. [Arena participant setup](../Arena/README.md#participant-modes)

### Discover bots

With ServerMode running, open `http://127.0.0.1:2399/bots.json` or `/bots` on
the configured listener. GET returns the normal registrations in a `windbots`
array with deck, dialog, name and format. Rated decks also include an integer
`aiLevel` from the English Solo roster embedded at build time. Rebuild and restart
the server after changing the roster. HEAD checks availability. Neither
starts a client. Use GET on `/runbot` or `/` to launch a bot. Success confirms
launch acceptance only. [Remote Arena setup](../Arena/README.md#remote-roster-discovery)

From the workspace root, test the Release build on an ephemeral loopback port.

```powershell
python WindBot/Tools/check_http.py --exe WindBot/bin/Release/WindBot.exe --database DeckWorkshop/Data/standard/cards.cdb
```

## Sync the MDPro4 Solo bots

Run from the workspace root with Python 3.8 or later. By default the script uses sibling checkouts named `MDPro4` and `MDPro4_Data`.

```powershell
python WindBot/Tools/sync_mdpro4.py --dry-run
python WindBot/Tools/sync_mdpro4.py
python WindBot/Tools/sync_mdpro4.py --check
```

| Source in WindBot | Destination |
| --- | --- |
| Compiled `Game/` sources and the session settings they use | `MDPro4/Assets/Scripts/Windbot/`. The embedded launcher retains its Unity database and expansion loading. Existing Unity asset GUIDs are preserved. |
| `Decks/*.ydk` and `Dialogs/*.json` | `Data/Windbot/Decks/` and `Data/Windbot/Dialogs/` in **both** checkouts. |
| `BotWrapper/bot.conf` (English) and `BotWrapper/locales/<locale>/bot.conf` (other languages) | `Data/locales/<locale>/bot.conf` in **both** checkouts. Destination-only menu entries and comments are retained. |

For checkouts elsewhere, pass `--game-root "D:/path/to/MDPro4" --data-root "D:/path/to/MDPro4_Data"`. Both arguments take the repository root. Preview lists pending files. Apply updates them in place. Check exits with `0` when both destinations match, `1` for pending updates and `2` for an error. The sync leaves destination-only assets in place and treats equivalent UTF-8 BOMs and line endings as the same text.

**When adding a playable bot**, add its English entry and a translated entry in every maintained locale. Keep the exact executor name, gameplay options and mode flags in each entry. Use an existing dialog filename with its exact capitalization. Validation reports the missing locale or resource before publishing. To check your changes without either companion checkout, run `python -m unittest discover -s WindBot/Tools/Sync`. [English roster](BotWrapper/bot.conf) · [Localized rosters](BotWrapper/locales/) · [Sync script](Tools/sync_mdpro4.py)

Use the same menu order in every language. Put Standard entries before `# Rush Support Start` and Rush entries inside the final block ending at `# Rush Support End`. Give each fixed deck a difficulty or specialty group. The sync checks these rules and keeps installation-specific bots in the corresponding section.

To withhold an unfinished bot, register it as `NotFinished`, add its ID and reason to `SOLO_EXCLUSIONS`, and remove its entries from every roster. Sync removes previously published entries for those IDs. Raise Moon is a playable Standard deck after its draw, response and Xyz review. [Solo roster exclusions](Tools/Sync/rosters.py)

### Solo difficulty

Standard random draft uses the `AI_LV1` through `AI_LV5` groups in each roster.
**Expert** uses LV5, including the experimental Toon FTK deck. Raising a level
changes matchmaking and the label shown in Arena. The executor plays the same
way. Keep `[Deck]` registration eligibility separate from these menu flags.
[Promotion evidence](Guides/DeckReference.md#solo-level-review)

### Executor names across imports

Use the local name for `Deck=`, `<Name>Executor.cs` and `AI_<Name>.ydk` when applying upstream changes. Older `Deck=` commands still select the same bot. Only the local registration enters the random pool. An explicit `DeckFile` path still needs to point to a real file.

| Upstream or former name | Local name | Solo deck |
| --- | --- | --- |
| `Agents1103` | `Agents` | Agents (2011) |
| `Chaos408` | `Chaos` | Chaos (2004) |
| `GoodStuff506` | `ClassicGoodStuff` | Classic Good Stuff (2007) |
| `HeroBeat1103` | `HeroBeat` | HERO Beat (2011) |
| `LSixSamurai` | `LegendarySixSamurai` | Legendary Six Samurai |
| `Monarch506` | `Monarch` | Monarch (2007) |
| `Neko` | `Yummy` | Yummy |
| `RitualArt506` | `AdvancedRitualArt` | Advanced Ritual Art (2007) |
| `SirokamiDarkMagician` | `DarkMagicianTheDragonKnight` | Dark Magician the Dragon Knight |
| `SixSamurai506` | `SixSamurai` | Six Samurai (2007) |
| `Zombie506` | `ZombieSwarm` | Zombie Swarm (2007) |
| `ST1732` | `Cyberse` | Cyberse |

Keep [launch aliases](Game/AI/DecksManager.cs) and [sync migrations](Tools/Sync/rosters.py) together. The sync replaces old Solo entries, keeps the Unity asset GUID and retires known copies of the old source and deck files. Preview reports locally edited files or conflicting metadata for manual reconciliation. The sync tests above check the aliases against the shipped registrations and resources.

Bakura's Destiny Board list uses unrestricted rules. The bundled Standard database and scripts now include Dark Necrofear, the Ruler of Demise (`90249148`). Use the same Standard snapshot on the bot and duel host. [Bakura setup](Guides/DeckReference.md#bakura--destiny-board)

## Review WindBot updates

The [import receipt](executor-provenance.json) now records **49 accepted revisions** and **11 remaining skips**. Check windbot_sync.reconsidered for the separate roster discovery, Arena trace viewer and in-memory challenge adaptations before consulting the historical 46 imports and 14 skips from the [60-commit review](https://github.com/IceYGO/windbot/compare/dec0535...9be8d61). The review reached [9be8d61](https://github.com/IceYGO/windbot/commit/9be8d61ec5bed6f69b6cfd6325c45f16caef5ce4) on 27 December 2026. [Cat Synchro](https://github.com/IceYGO/windbot/commit/b67791dc6907a015cca7894f624903e65035bb33) was the last executor addition. An earlier Ashtra description was reconciled after the release notes. Resume from the reviewed upstream tip, even if a local fix or an earlier port landed later.

For the next review, use Git and PowerShell from the workspace root with a current read-only sibling checkout of [IceYGO/windbot](https://github.com/IceYGO/windbot). Compare its local `master` with the remote SHA before listing new changes.

```powershell
$sync = (Get-Content -Raw WindBot/executor-provenance.json | ConvertFrom-Json).windbot_sync
git -C ../windbot ls-remote origin refs/heads/master
git -C ../windbot rev-parse master
git -C ../windbot log --reverse --oneline "$($sync.last_reviewed)..master"
git log --first-parent --format="%h %s %(trailers:key=WindBot-Upstream,valueonly)" --grep="^WindBot-Upstream:"
```

1. Check each diff against local gameplay, traces, launch options and the [executor name map](#executor-names-across-imports). Leave `52f273f` out. Keep the local Voiceless Voice executor and deck intact, including in mixed updates.
2. Port each accepted revision in its own commit with its original author, a descriptive body, a full `WindBot-Upstream:` trailer and a [changelog entry](../CONTRIBUTING.md#record-each-change). Commit local improvements separately.
3. Build both configurations, run the affected checks and [preview the Solo sync](#sync-the-mdpro4-solo-bots). Record the range, source-to-local mappings, adaptations and skip reasons in a new `windbot_sync.reviews` entry. Update the tip fields only after accounting for the whole range.

The Solo menus place Gravekeepers, Evilswarm and Graydle in the local anti-meta group. These are provisional menu choices. The original PR snapshots in the receipt describe the first imports. See [executor origins](Guides/DeckReference.md#executor-origins) for current names and deck sizes.

## BotWrapper

`Bot.exe` integrates with the game's normal bot menu. Deploy `bot.conf` beside it, with `WindBot.exe`, its DLLs, configuration, decks and dialogs in a sibling `WindBot/` subdirectory. A solution build leaves the two executable outputs separate. [BotWrapper source](BotWrapper/) · [English roster](BotWrapper/bot.conf)

The repository includes the selected MDPro4 dialogs and roster. `Dialogs/default.json` is a byte-identical copy of `Universal.EN.json`. The resource receipt records the upstream revision, import paths and hashes. [Resource provenance](resource-provenance.json)

## Validation and credits

**Solo dialog compatibility.** The MDPro4 Unity player loads bot speech with Newtonsoft.Json. The standalone WindBot executable loads it with the .NET Framework serializer. To exercise the Unity code path locally with PowerShell 7, run `pwsh -NoProfile -File WindBot/Tools/Test-UnityDialogs.ps1` from the workspace root. This is also the macOS dialog check on pull requests. It compiles the production reader with the Unity symbol, uses PowerShell's JSON.NET assembly and opens every shipped dialog. A packaged macOS player opening a Solo lobby is a separate release check.

| Evidence | What it checks |
| --- | --- |
| Build and runtime check | The bot compiles, loads the database, finds the supplied cards and registration. |
| Focused executor checks | Particular decisions, target selections and lifecycle resets on specified inputs. |
| Native scripted fixtures | Actual host offers, prompt sequence and observed outcomes for the selected opening. |
| Frozen Arena matches | Results against the recorded opponents with the recorded settings. Keep match counts and individual duels separate. |

Multiple effects can queue selections in one chain. When debugging a wrong target, verify which effect owns the prompt and whether a queued selection was left behind. [Selection contract](Guides/ExecutorAuthoring.md#route-each-prompt-at-its-actual-stage)

The client uses [YGOSharp.Network](YGOSharp.Network/) for packet framing, [OCGWrapper](YGOSharp.OCGWrapper/) for card records and [shared enums](YGOSharp.OCGWrapper.Enums/) for protocol constants. See the [Mono.Data.Sqlite source notes](ThirdParty/Mono.Data.Sqlite/README.md) and [bundled SQLite hashes](ThirdParty/sqlite/README.md).

WindBot derives from the YGOPro/WindBot ecosystem and retains its original attribution. [License](LICENSE) · [YGOPro](https://github.com/Fluorohydride/ygopro) · [YGOSharp](https://github.com/IceYGO/ygosharp) · [SRVPro](https://github.com/mycard/srvpro) · [Upstream WindBot Arena](https://github.com/mercury233/windbot-arena) · [Original template generator](https://mercury233.me/windbot/gen.html)
