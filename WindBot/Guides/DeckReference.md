# WindBot deck reference

[WindBot quick start](../README.md) · [Write an executor](ExecutorAuthoring.md) · [Registered sources](../Game/AI/Decks/) · [Deck-specific tools](../Tools/Executors/)

Look up a deck by its exact registration. Commands on this page run from the **workspace root**. Use a fresh output directory for each check. Each example selects its card database explicitly. In native examples, replace `D:/YourGame` with the installation whose database, scripts and server you intend to test.

| Deck or topic | What you can check |
| --- | --- |
| [The Crimson King](#the-crimson-king) | RDA planner scheduling, fixed hands and frozen memory settings |
| [Toon](#toon) | FTK priority, burn damage and interruption recovery |
| [Rush Duel](#rush-duel) | Eight registrations, card effects, prompt allocations and rematch cleanup |
| [Metalmorph and Odion](#personal-executor-checks) | Effect selection, prompt ownership and the rejected Odion candidate |
| [Witchcraft 2026](#witchcraft-2026-executor) | Planner, graveyard effects and fixed-opening guide |
| [Voiceless](#voiceless-voice-routes-and-recovery) | Ritual setup and recovery after interruption |
| [Sky Striker 2026](#sky-striker-2026-executor) | Planner, battle, recovery and mirror fixtures |
| [Destiny Board](#bakura--destiny-board) | Bakura's prerelease database overlay and native scenarios |
| [Blue-Eyes 2025](#blue-eyes-2025) | Spirit revival targets, Tyrant Dragon trap selection and callback checks |
| [Shaddoll 2025](#shaddoll-2025-executor) | Lev/Void routes, quick Fusions, suite and match records |
| [Import provenance](#executor-origins) · [Recorded comparisons](#recorded-validation-and-arena-results) | Revisions, tested binaries and opponent-specific results |

## Toon

Use the experimental `Toon` registration with the supplied three-Table
`AI_Toon.ydk`. Build with Visual Studio MSBuild for .NET Framework 4.8.
The isolated smoke runner needs 64-bit Python 3.11+, a compatible Windows
x64 MDPro4 server and its matching Data directory, including `script.zip`
and `locales/en-US/cards.cdb`. From the workspace root, run the following
commands with a fresh output directory and your installed game paths.

```powershell
msbuild WindBot/WindBot.sln /p:Configuration=Debug /p:Platform="Any CPU"
msbuild WindBot/WindBot.sln /p:Configuration=Release /p:Platform="Any CPU"
WindBot/Tools/Executors/Toon/Test-ToonFTK.bat "D:/YourGame/Data/locales/en-US/cards.cdb"
python WindBot/Tools/Executors/Toon/toon_native_smoke.py --server "D:/YourGame/MDPro4_Data/Plugins/x86_64/ygoserver.dll" --data-root "D:/YourGame/Data" --output-dir Artifacts/toon-validation
```

The executor keeps the opening burn plan first. If Ash stops Funny Dark
Rabbit, the next idle menu determines whether Rabbit can still place
Perfect Toon World. With no placement available, the bot can spend a
search spell such as Toon Bookmark to get World and use the extra Normal
Summon on Animimicat. Only a confirmed placement counts toward the loop.

On battle turns the bot checks
whether Ultimate and the remaining attackers can finish, including an
available Cannon line. It checks LP and the actual summon offers again in
Main Phase 2. Control can spend Rabbit while retaining Cat, recover Eyes
for Mind Scan, or set a drawn Mind Scan. I:P can turn spare monsters into
S:P on the opposing turn. Dharc requires a visible DARK revival prospect.
These are local decisions. They cannot predict future responses or guarantee
the projected damage.

The native runner uses isolated no-shuffle, no-deck-check games, alternating
the requested seats in each pair. The first pair recreates the 09:53
opening of December 19. Both Toon clients start with Rabbit, Bookmark,
Animimicat, Ash and Terror in different orders. The runner checks the first
player's log for Ash stopping Rabbit, Bookmark finding World, Cat entering
play, Rabbit returning and activating again, and lethal damage before the
next Draw Phase. The opponent is another Toon client with the same build.

The Rabbit and December 19 replay openings
face a passive deck of Blue-Eyes White Dragons. The replay case reproduces
the opening hand only. The pressure and control decks replace Warlock with
a vanilla monster, and the Link opponent also replaces Box. Those changes
exist only in generated fixtures. The last pair uses the original deck order
against the replay opening. Check each `result.json` for completion and
input hashes, then inspect the client logs for turn order and actual plays.
The core RNG seed is unknown.

On 2026-12-19 Debug and Release built successfully. The Debug executor
passed 105/105 observed-state checks. All eleven native games completed
without forced cleanup. Both interrupted openings recovered through Ash
and dealt 8000 on turn one. Against the passive opponent each of the two
openings burned 8000 on turn one going first and on turn two going second.
The pressure case won after converting a spent Rabbit into Ultimate.
Control split its two games against Link. One showed I:P into S:P removing
the opposing Rabbit. The other showed Mind Scan naming Rabbit and 7500
battle damage followed by Cannon for 500. The original order lost twice
against the replay opening. Dharc and Formation protection were checked
with observed-state fixtures only. These fixed games do not measure
competitive strength.

## Rush Duel

The MDPro4 roster has eight Rush registrations. Pass the exact name to `--deck`. Each loads its matching `WindBot/Decks/AI_<registration>.ydk` file.

| MDPro4 roster group | WindBot registrations |
| --- | --- |
| `AI_RD1` | `RushDragonDragears` |
| `AI_RD2` | `BusterBlader`, `DinocarriageDynarmix`, `Mituzi`, `SaikyoBattleFlag`, `TheLegend` |
| `AI_RD3` | `Excutie`, `ObsidianMagical` |

Build WindBot and run the offline checks for all eight decks together. The suite loads every listed card, exercises the effect callbacks and records allocated bytes over 12,000 prompts per deck. It also checks that completed duel objects can be collected and that a failed launch releases the client.

```powershell
python WindBot/Tools/bot_tool.py build --configuration Release
python WindBot/Tools/bot_tool.py check --suite rush --configuration Release --database DeckWorkshop/Data/rush/cards.cdb --deck-dir WindBot/Decks --output Artifacts/rush-check
```

Open `Artifacts/rush-check/report.json` for the per-deck results and the hashes of the executable and card database. To compare builds, repeat the check with `--bot-exe` pointing at a frozen executable and a fresh output directory. The allocation measurement covers the WindBot thread answering the prompts.

To play, open a room on a compatible host configured with **Rush rules, cards and scripts**. Substitute its address and port in this example.

```powershell
python WindBot/Tools/bot_tool.py run --configuration Release --database DeckWorkshop/Data/rush/cards.cdb --deck SaikyoBattleFlag --host 127.0.0.1 --port 7911
```

**November 2026 memory check.** Four failed deck launches left four room connections open in the original build. The fix rejected all four before connecting. Across 12,000 synthetic prompts per deck, Release allocations fell from 866 bytes per prompt for Mituzi and 1,004 for the other decks to 134 for all eight. Both builds released all tracked executors, duels and AI instances after 32 simulated duel lifetimes per deck.

The repaired Debug build finished 24 duels on a native MDPro4 Rush host, eight with fixed deck order and 16 shuffled. Every deck played first and second. Both clients recorded all 24 endings, and each batch finished with zero established room connections. During the 16 shuffled games the persistent WindBot worker used 39.44–39.93 MB of private memory after games.

MDPro4's Solo launcher can run its own embedded WindBot on a thread inside the game. That copy needs the fixes integrated into the game build. The measurements above cover this repository's standalone WindBot. For a report from Solo play, record the MDPro4 version, deck, process memory before and after each rematch, and whether a launch failed.

## Executor origins

These imports use the English `Universal.EN` dialog. Dark Magician the Dragon Knight takes its name from card `41721210`. The deck runs three copies and the executor lists it first among its usual Fusion targets. The import receipt uses its upstream name, Sirokami Dark Magician.

| Roster name | `Deck=` | Source |
| --- | --- | --- |
| Dark Magician the Dragon Knight | `DarkMagicianTheDragonKnight` | [PR #296](https://github.com/IceYGO/windbot/pull/296), pinned `12d5270` |
| Raise Moon (development only) | `RaiseMoon` | [PR #297](https://github.com/IceYGO/windbot/pull/297), pinned `12a1d1b` |
| Metalmorph | `Metalmorph` | Supplied personal source and deck |
| Odion | `Odion` | Supplied personal source and deck |
| Bakura - Destiny Board | `DestinyBoard` | Workspace implementation; unrestricted, selected prerelease Necrofear |

For Solo random draft, Bakura and Dragon Knight start at `AI_LV2`. Bakura won four of its 80 recorded final-version matches. Dragon Knight has a recorded completion against OldSchool and limited matchup evidence. Metalmorph and Odion start at `AI_LV3` based on their mixed results against RDA and Swordsoul. These are provisional menu tiers. [Recorded match comparisons](#recorded-validation-and-arena-results)

The pinned upstream revisions were unreviewed at import. The
[upstream receipt](../executor-provenance.json) records exact revisions, script
evidence, local compatibility changes and focused checks. The
[personal-executor receipt](../personal-executor-provenance.json) records the supplied
files and fixes. Metalmorph's obsolete `100256007` and Odion's `100257013` were
mapped to released cards `76636978` and `27118421`, respectively, using the selected
database and matching Lua scripts. Both `.ydk` files and their handlers use those IDs.

The personal executors have a follow-up script and callback audit described below.
Coverage is bounded; large untested branches remain. Sirokami's upstream combo gate is disabled in its submitted code.
RaiseMoon's optional lexical script helper accepts `SHENGYUE_SCRIPT_DIR` or a
runtime-local `script/` directory, with bounded reads; it does not inspect an
engine's private state or extract `script.zip`. Its guesses are not rule simulation.

## The Crimson King

The live RDA planner now shares one monotonic deadline across background queueing,
search-slot wait, route search and post-processing. Cancellation retires waiting
work, and concurrency/node/candidate caps bound resource use. Three fixed model
hands (Soul, Bone, and Power Vice + Darkness) retain the baseline's exact final
boards, scores and step counts. This establishes those model regressions, not
full rules correctness or a higher win rate.

The import receipts retain their original compatibility checks and native pilots.
Those pilots establish completion for the recorded binaries, not current
competitive strength. Run the checks and compare frozen builds after each
behavior change.

Run the maintained checks from the workspace root with explicit inputs:

```powershell
.\WindBot\Tools\Executors\TheCrimsonKing\Invoke-RdaPlannerChecks.ps1 `
  -BotExecutable WindBot/bin/Release/WindBot.exe `
  -Database 'DeckWorkshop/Data/standard/cards.cdb' `
  -Deck WindBot/Decks/AI_TheCrimsonKing.ydk `
  -OutputDirectory Artifacts/rda-checks-my-change
```

Use a new output directory for each receipt. Combo fixtures exercise specific
hands, expected actions, interruptions and resets. Native fixtures then verify
actual script prompts. [Arena](../../Arena/README.md) compares preserved baseline and
candidate binaries across opponents; its current UI does not inject hands or
assert combo milestones. Keep match results separate from fixed-hand model tests.
RDA has its own local opponent memory. For a fixed-opponent benchmark, create an
empty `WindBot_knowledge/TheCrimsonKing_knowledge.json.off` file beside **each
participating executable** before launching any clients. This existing marker
disables both collection and memory-based decisions. Verify the trace reports
`memory: disabled, deciding without it`; a frozen executable alone does not freeze
RDA's policy when its memory file keeps changing. Keep normal play's memory
settings separate from these isolated benchmark runtimes.

Use a **Debug** normal WindBot build with the existing `native_smoke.py` verifier:
the original client's start/result markers are compiled out in Release, so a
Release duel cannot satisfy that tool's completion assertions. Arena uses the
server's ranking API and can compare Release binaries.

## Personal executor checks

Metalmorph retains its supplied deck list, registration and strategic priorities.
Its maintained checks exercise real WindBot dispatch and selection callbacks
against the selected card database. **Odion retains its original executor.** Its
attempted callback/effect fixes passed 16 focused checks but scored worse in Arena,
so the broad candidate was rejected. Its source, patch, harness and receipts remain
in local `Artifacts/executor-review-20261102/rejected-odion/` for investigation.

Metal Illusionist distinguishes its summon tutor from its race
change, Flame uses the actual replacement prompt, and Time Engine answers its
resolution benefits without re-running activation logic. Fullmetal chooses burn
damage using original ATK. Max/Flame, Phoenix and Accesscode selections follow
the scripts' actual cost/target/resolution prompts without duplicate queues.
Callback identity comes from accepted actions or immutable chain snapshots.

```powershell
.\WindBot\Tools\Executors\Metalmorph\Invoke-MetalmorphChecks.ps1 `
  -BotExecutable WindBot/bin/Debug/WindBot.exe `
  -Database 'DeckWorkshop/Data/standard/cards.cdb' `
  -Deck WindBot/Decks/AI_Metalmorph.ydk `
  -OutputDirectory Artifacts/metalmorph-checks-my-change
```

Use fresh output directories. These synthetic checks establish dispatch, prompts
and state behavior; real Lua-backed duels and Arena results are separate evidence.
The [personal-executor receipt](../personal-executor-provenance.json) retains source
origins, exact script hashes and before/after validation.

## Witchcraft 2026 executor

`Deck=Witchcraft2026` uses a normal registration eligible for random selection and loads
`Decks/AI_Witchcraft2026.ydk` (40 Main / 15 Extra / 7 Side). The original
`Witchcraft` executor/deck remain unchanged. Imported from the selected deck and
implementation at `DaruKani/SKYNET` revision `94a977b2`; no external game files
or databases are bundled by this addition.

The RDA-style planner separates observations, resource-checked predictions and
actual engine offers. It compares guide routes, alternatives and stopping, then
commits one action and replans. Limits are 180 ms, depth 30, beam 64, 5,000 nodes
and 256 candidates per expansion. The guide uses Walpurgis, the low-Witch ladder,
Marka/Dragoon, Terracottan/Pupils/Rilliona, Vice and Edel revival. Fieldless
Lacrima/Maid access and interrupted-route recovery are modeled separately.

The 2026-12-19 integration brings the Witchcraft changes from `2bd701ab`,
`3f864d92`, `9d501955` and `8882f526` into the single-file executor on
`af05bf32`. It retains the upstream Celebration pair scan and its tie,
single-choice and cancellation behavior. Maid Genni can move the exact
threatened Spellcaster out of the way of an offered targeted interruption,
including Veiler or Imperm on Terracottan during the bot's Main Phase.
The planner accounts for selected face-up summon and activation restrictions
and checks resources before crediting a usable negate under draw pressure.

After Maxx "C" or Fuwalos resolves, the planner tracks successful summon
groups across replans. Fuwalos counts groups involving Deck or Extra Deck
summons. Rilliona can choose a hand-only group. Visible lethal pressure can
justify one base draw penalty for a defensive upgrade. Further draws remain
increasingly expensive. This estimate uses visible ATK and cannot guarantee survival.

The executor's `OpponentAwareness` helper records reviewed public effects and observed usage;
unknown identities, costs and outcomes remain uncertain. Chain forecasts separate
removal from negation, preserve paid costs and reselect actual resolution targets.
They are bounded predictions, not a full opponent simulator or win probabilities.

GY handling covers the 15 applicable identities in this selected list: Seed,
Pittore, Potterie, Schmietta, Genni, Marka, Distortion, Madame Rilliona,
Despian Luluwalilith, Creation, Unveiling, Bystreet, Confusion, Celebration and
Side-deck Draping. Seed returns an exact Spell-containing hand subset and stops
prediction at the unknown draw; Pittore chooses from the actual post-draw hand.
Potterie checks the empty hand; Distortion tracks GY age and discards at resolution.
Genni supports copied Fusion/destruction, recruit/send, Unveiling and bounce,
sharing its copy limit and paying banishes before selecting materials.
Marka/Rilliona/Luluwalilith use real engine-offered triggers. Luluwalilith has
**no qualifying recruit in the current Main Deck**; its native fixture uses
Effect Veiler only as a test input. Lacrima has no own GY activation.

The planner checks the opponent's face-up Dragunity Lord - Georgius and its
actual face-up Dragunity Equip cards on each observation. While the lock is
active, it excludes monster activations in the GY from every projected step.
GY Spells, Traps and material use remain available. Debug logs show
`gy-monster-lock` with the source and Equip slots. A later Luin re-equip
is handled when observed. The planner does not predict that optional chain.
For Genni copying Celebration, a mode must be available without Genni at
activation. Genni can then be selected as banished material after paying cost.

Known limits: heuristic draw valuation, finite action coverage, partial public
effect profiles, aggregated same-name model resources, no automatic side decking,
and no guarantee of a globally optimal line. Pittore deliberately passes with a
nonempty all-non-Witch hand. Draping copy evaluates one useful public S/T target.
Unmodeled Link/Synchro routes and hidden opponent responses are not invented.

Run these commands from the workspace root. The first joins a compatible room
already listening on the specified host and port.

```powershell
WindBot\Tools\Executors\Witchcraft2026\Run-Witchcraft2026.bat 127.0.0.1 7911 "DeckWorkshop\Data\standard\cards.cdb"
WindBot\Tools\Executors\Witchcraft2026\Run-Witchcraft2026.bat --build-only
./WindBot/Tools/Executors/Witchcraft2026/Invoke-Witchcraft2026PlannerChecks.ps1 -BotExecutable WindBot/bin/Debug/WindBot.exe -Database DeckWorkshop/Data/standard/cards.cdb -OutputDirectory Artifacts/witch-planner
./WindBot/Tools/Executors/Witchcraft2026/Invoke-WitchcraftOpponentChecks.ps1 -BotExecutable WindBot/bin/Debug/WindBot.exe -Database DeckWorkshop/Data/standard/cards.cdb -OutputDirectory Artifacts/witch-opponent
./WindBot/Tools/Executors/Witchcraft2026/Invoke-Witchcraft2026NativeChecks.ps1 -BotExecutable WindBot/bin/Debug/WindBot.exe -Python python -ServerLibrary D:/YourGame/MDPro4_Data/Plugins/x86_64/ygoserver.dll -DataRoot D:/YourGame/Data -OutputDirectory Artifacts/witch-guide -AllowVerifiedLethal
python WindBot/Tools/Executors/Witchcraft2026/witchcraft_grave_native.py --scenario seed --core D:/YourGame/MDPro4_Data/Plugins/x86_64/ocgcore.dll --database D:/YourGame/Data/locales/en-US/cards.cdb --scripts D:/YourGame/Data/script.zip --output Artifacts/witch-seed.json
foreach ($case in 'georgius-equipped','georgius-bare','genni-celebration-short','genni-celebration') {
    python -B WindBot/Tools/Executors/Witchcraft2026/witchcraft_grave_native.py --scenario $case --core D:/YourGame/MDPro4_Data/Plugins/x86_64/ocgcore.dll --database D:/YourGame/Data/locales/en-US/cards.cdb --scripts D:/YourGame/Data/script.zip --output "Artifacts/witch-$case.json"
}
```

Use fresh receipt paths, Python 3.11+ and the installed scripts and CDB selected
for the native host. Both 2026 Windows launchers build Debug, accept a CDB as
their third argument and a room password as their fourth. With the CDB omitted
they use the bundled `DeckWorkshop/Data/standard/cards.cdb`. Each launch writes a
timestamped decision log under `Artifacts/executor-logs/`.

On 2026-12-19, the Georgius update passed 106/106 planner and 134/134
opponent/GY checks for both Debug and Release with the installed MDPro4 English
CDB (use `D:/YourGame/Data/locales/en-US/cards.cdb` for `-Database`). The
same opponent/GY suite failed 11 checks on `52f811e4`. The turn-three
fixture reconstructs the relevant public Equip and Witchcrafter resources
from session 101256. It does not replay the whole duel. The installed core
passed 50 assertions in 24 grave scenarios. Debug passed 14/14 RDA checks.
Two fixed-opening Debug duels against passive Default using the installed
host passed 44/44 strict guide milestones. These runs did not measure Arena strength.

Upstream-based branch validation (2026-11-15): Debug/Release builds; 90/90 planner,
119/119 opponent/GY and 14/14 RDA regression assertions. Full-bot guide: two
completed wins against passive Default, **39/44 strict milestones**, with a
separately verified early lethal in duel 1. Strict misses are retained, not
renamed passes. The earlier source-runtime run reached 44/44; bounded scheduling
can select a shorter win. Native GY fixture drivers pass 43/43 assertions across
21 scenarios, verifying mechanics separately from executor strategy. No Arena
strength comparison is claimed.

## Voiceless Voice routes and recovery

`Deck=Voiceless` loads `Decks/AI_Voiceless.ydk`. Its 40-card main deck includes
Blessing; the nine-card Extra Deck includes Linkuriboh and Secure Gardna. The executor uses the RDA structure of
observed state, isolated card transitions, bounded search and actual-offer
execution. It does not run Lua inside its planner or share SKYNET training state.

The five supplied routes are implemented with these minimum starters (assuming
the required remaining deck/Extra Deck cards and no initial restrictions):

| Starter | Own-turn route | Opponent-turn follow-up |
| --- | --- | --- |
| Lo | Barrier, Saffira, Skull Guardian, then Dyna Mondo | Revive Skull, revive Lo and place Radiance. |
| Diviner | Send Trias, Tribute Diviner, recruit Lo, then the Dyna route | Revive Skull/Lo and place Radiance. |
| Lo plus an extra Spell | Establish Skull, Link Lo into Linkuriboh, summon Dragon Sage | Respond with Sage to summon Sauravis, revive Lo and place Radiance. |
| Pre-Preparation plus a suitable Level 7+ LIGHT tribute | Prayers summons Skull; find Lo, Barrier and Dragon Sage | Sage supplies the second Ritual, Lo and Radiance. |
| Lo plus Skull Guardian | Barrier finds Blessing; Linkuriboh sends Lo to GY; Blessing recovers Lo; Secure Gardna triggers the Ritual Summon | Blessing responds to a non-Ritual summon with Sauravis; Lo returns and places Radiance. |

Blessing does not perform Link Summons itself. Opponent-turn effects are
conditional opportunities, not disruption already available at the end of our
turn. The planner compares current protection with those opportunities and
replans from actual card locations, negation, effect usage and observed search
locks. It supports alternatives after interruptions instead of advancing an
unchecked fixed combo counter. Search is synchronous, capped at 100 ms, 2,048
expanded states, beam width 128 and depth 24, with cancellation and a bounded
per-duel cache. This is a model of the supported routes, not a complete duel
simulator or an arbitrary ritual-material solver; the server still owns legality.

Location/effect-specific handlers and script-stage selection callbacks cover Lo,
Barrier, Saffira, Skull Guardian, Prayers, Diviner/Trias, Blessing, Dragon Sage,
Sauravis, Radiance and the three Link routes. Single optional triggers with an
unknown description use observed summon context. Selection and effect-use state
reset at their actual chain/phase/turn boundaries. Existing names remain. Voiceless now uses the default `Normal` registration and
can enter the normal random-deck pool. The measured scenarios do not imply
exhaustive card, matchup or tag-duel coverage.

Run focused dispatcher/prompt checks from the workspace root:

```powershell
.\WindBot\Tools\Executors\Voiceless\Invoke-VoicelessChecks.ps1 `
  -BotExecutable WindBot/bin/Debug/WindBot.exe `
  -Database 'DeckWorkshop/Data/standard/cards.cdb' `
  -Deck WindBot/Decks/AI_Voiceless.ydk `
  -OutputDirectory Artifacts/voiceless-focused-my-change
```

Run the five real-engine routes, Ash/Droll recovery, Veiler protection and a
resolved-Veiler recovery on the next own turn (nine scenarios):

```powershell
python WindBot/Tools/Executors/Voiceless/voiceless_native_checks.py `
  --bot-exe WindBot/bin/Debug/WindBot.exe `
  --opponent-exe D:/YourFrozenBot/Debug/WindBot.exe `
  --data-root D:/YourGame/Data `
  --server D:/YourGame/MDPro4_Data/Plugins/x86_64/ygoserver.dll `
  --deck WindBot/Decks/AI_Voiceless.ydk `
  --output-dir Artifacts/voiceless-native-my-change
```

Both commands require fresh output directories. The native runner takes explicit
host/opponent inputs, forces the fixture play order through rock-paper-scissors,
verifies the observed opening hand, and asserts actual moves and board milestones
through the opponent's next turn. The resolved-Veiler case instead checks the
next own turn: its opening has no surviving extender, so recovery uses the
fixture's known Saffira draw rather than inventing a first-turn continuation.
Interruption assertions require an ordered, incomplete-board-to-recovery sequence
and check the stopped search/placement; the separate protection case checks
Skull Guardian answering Veiler. Its no-shuffle/no-deck-check fixtures and
scripted opponent deck lists are correctness tests, not legal-format strength
comparisons. Core RNG is not seeded or claimed reproducible. The supplied native
DLL and frozen baseline are local ignored artifacts; select your own equivalent
paths on another machine. Use a Debug client for its authoritative result logs.

Exact source/script/deck hashes and separate focused, native and Arena evidence
are recorded in [voiceless-provenance.json](../voiceless-provenance.json).

## Sky Striker 2026 executor

`Deck=SkyStriker2026` is a separate normal registration using
`Decks/AI_SkyStriker2026.ydk` (40 Main / 15 Extra / 15 Side). The original
`SkyStriker` executor/deck remain unchanged. Imported from the tested
implementation at `DaruKani/SKYNET` revision `94a977b2`, with a distinct roster
entry. No dependency on the separate Witchcraft executor is required.

On `SkyStriker-Rebuild`, V12 uses a **25-second decision budget**. One
Main Phase 1 traversal checks OTK preparations and ranks fallback plans.
It checks short lines in breadth order through four actions, then expands
ranked batches of 64, keeping deferred nodes for later. The first witness
can be longer than another possible line. Battle plans prefer fewer lethal
steps, then lower resource loss.

V12 retains the shorter 1,500 ms search in Main Phase 1 after turn one when
the opponent has at least 6,000 LP, four or more monsters and at least
seven cards on the field, and we have at most one monster. It still tests
lethal damage while ranking ways to survive and remove threats. This
heuristic can miss longer wins. The time limit applies to each decision,
so a turn with multiple prompts can take longer.

The planner schedules defensive sets after development and defers them
when a profitable attack is available. A set can enable Linkage after
Amatsu clears itself, or supply an immediate payment. Linkage adds to
Kagari's projected Spell count when all available back-row fuel is known
to be Spells.

V12 handles generic trigger descriptions (-1 in SelectEffectYn and 0 in
SelectChain) according to the card and the event. Amatsu checks the
actual battle pair and a quiet chain. Our attack must match its planned
sacrifice. On defense it evaluates an incoming attack. Azalea separates
the targeted summon effect from non-targeting battle destruction. Zero
and Zeke check their summon windows. Vision can reset after MST destroys
it, including during our Main Phase. These handlers require a host offer.

Camellia can activate from the graveyard to send a targetable opposing
monster to the graveyard. The executor checks for space on the opposing
field and prefers a face-up threat or a body stronger than Camellia.
It avoids known leave-field and graveyard triggers. The opponent may use
the 1,500 ATK Link before its scheduled return. This decision is made at
the trigger window and does not simulate all future uses of the Link.

Zero and Lemnisgate reserve their planned removals while their chain links
are pending. Zero rechecks the current field after the pilots arrive and
can switch to another opposing card. An explicit pass or self-destruction
in an offensive combo can still be intentional. A pending TX wipe threatens
set Fallen without targeting it. Chaining Fallen to destroy TX removes
the body but the wipe can still resolve.

The reaction planner waits for a pending removal before spending another
optional answer, with exceptions for danger, threatened cards and new
opposing links. It checks the affected slots for MST, Twin Twisters and
Cosmic Cyclone, and recognizes TX, Feather Duster and Heavy Storm without
individual targets. A threatened Fallen can trade for a compatible face-up
card even if the card is a low-priority threat. The handler still checks
for a payable Extra Deck cost, opposing protection and adverse triggers.

Each traversal compares the complete modeled state before scoring and
expanding it. An exact local ID represents each inventory or group of flags.
Different orders that converge share one continuation. The first path keeps
its offered action, costs and targets. New observations, changed legal
offers and separate recovery scenarios can require a new search. The battle
cache reuses only completed results with equivalent search horizons. Both
tables grow with distinct states until the search ends. The audit tracks
`preparations`, `expanded`, `duplicates` and `combatHits`.

For battle-eligible idle commands the planner scores immediate moves and checks
modeled adverse outcomes before expanding deeper OTK preparations. It
shares identical failure states within the decision and looks ahead up to
three actions with a guided width of six per failure. An immediate lethal
can stop the comparison early. The recovery check covers the selected
first action. Zero branches means no modeled interruption of that action.
It does not establish that the rest of a line is safe. Each saved response
must fit the current public state and the next native offer.

After a quiet spell set or normal summon, the planner can replay a nonlethal suffix
when the predicted state and public board match. It rechecks the steps,
the objective and the improvement over stopping. A chain invalidates this
shortcut. A matching adverse outcome can supply a separate recovery line.
Other changes require fresh planning. A long new decision can still use
the full budget.

Harpie Lady Sisters TX (27533198) can destroy opposing spells and traps.
While this effect is available the planner keeps Forbidden Droplet off
the exposed back row. It can also retain Droplet against K9-17 Ripper
(27420823) with material while developing Roze or a graveyard response.
Both decisions use public information. The chain handler requires a real
activation offer and binds costs and monsters to current choices.

V10 uses public confirmations to distinguish a known set from an
unidentified spell/trap. A card moving away or being shuffled among sets
invalidates the slot association. A hand shuffle keeps confirmed counts
without retaining positions. The planner checks these public resources
again before following a saved action.

- A confirmed 5059914 can summon before returning a newly committed
  monster. The model charges the normal summon, returns the pilot to hand
  and waits for observation of the new opposing body. It does not assume
  the opposing deck contains an eligible summon.
- Dominus Purge (97045738) can interrupt a draw or search. The model
  accounts for the negate, not all subsequent destruction or restrictions.
  K9-17 Izuna (92248362) can extend after a hand or graveyard pilot effect.
  The new board needs a fresh observation.
- When a set spell/trap is unknown or its effect is unsupported, the
  immediate-action check also evaluates losing the committed resources
  without the payoff. One such scenario per move covers the uncertainty
  even with multiple sets. It affects ranking but cannot consume an enemy
  card or supply a replayable response. It does not enumerate simultaneous
  interruptions, predict the identity of a set or prove a win through it.

The audit records confirmed set IDs with their slots, public hand IDs,
the number of uncertain sets and the interruption checks on the selected
move. Unknown sets remain anonymous.

Main and battle command handlers share one monotonic clock per prompt,
including retries. Search stops cooperatively at 24.5 seconds, leaving 0.5
seconds to rank completed lines and bind the selected offer. This leaves
another 5 seconds in a 30-second window for client and network overhead.
The budget cannot bound operating system pauses, network latency or server
timers. No search worker continues after a response.

Raye/Roze access, Zero setup, Engage/Kagari recovery, Linkage battle extension,
Lemnisgate field/GY conversion and the Fallen/Dogma/Ecclesia package have
offered-card callbacks. Side-card handlers do not imply automatic side decking.

A log entry with `timeout=True` means the search was incomplete. The executor
uses the best completed route or holds when no route improves on stopping.
Only `OTK search model exhausted` reports exhaustion of the projected graph.
The RDA-style portfolio retains node and edge limits. The executor
rechecks offers and chain outcomes. A rejected initial step is excluded for
that prompt. A `ContestedWin` represents enough projected damage on a success
branch. Hidden cards, interruptions, unsupported effects, unknown draws and
future native offers can change the result. A search miss applies only to
the executor's action and battle models.

For the offline Rebuild checks, run from the repository root in PowerShell with
Python 3.11+, Git, Visual Studio MSBuild and .NET Framework 4.8. The build helper
uses the versioned standard database for a missing runtime database. Set
`SKYSTRIKER_TEST_DELAY` for the regression that deliberately waits 4.1 seconds
inside a prompt. Set `SKYSTRIKER_TEST_DEADLINE` to test the production clock.
Without that switch the room and stress fixtures use 1.2 and 1.5 seconds respectively. Use a fresh
output directory for each recovery run.

```powershell
$env:SKYSTRIKER_TEST_DELAY = '1'
$env:SKYSTRIKER_TEST_DEADLINE = '1'
python WindBot/Tools/Executors/SkyStriker2026/build_skystriker.py --msbuild "C:\Program Files\Microsoft Visual Studio\2022\Community\MSBuild\Current\Bin\MSBuild.exe"
Remove-Item Env:SKYSTRIKER_TEST_DELAY, Env:SKYSTRIKER_TEST_DEADLINE
./WindBot/Tools/Executors/SkyStriker2026/Invoke-SkyStrikerRecoveryChecks.ps1 -BotExecutable WindBot/bin/Release/WindBot.exe -CardDatabase DeckWorkshop/Data/standard/cards.cdb -OutputDirectory Artifacts/sky-v12-recovery -RebuildSearchOnly
```

The integrated four-deck branch also checks the optional Lemnisgate
return prompt at index 1 from `c34433770.lua` and retains index 2 for
compatibility. The Rebuild checks include two declines and a useful return.

For a native Rebuild check, run this command at the repository root after
the Debug build with Python 3.11+, a compatible 64-bit MDPro4 server,
English card database and `Data/script.zip`. Use a fresh output directory.

```powershell
python -B WindBot/Tools/Executors/SkyStriker2026/skystriker_recovery_native.py --rebuild --bot-exe WindBot/bin/Debug/WindBot.exe --server D:/YourGame/MDPro4_Data/Plugins/x86_64/ygoserver.dll --data-root D:/YourGame/Data --output-dir Artifacts/sky-rebuild-native
```

These three fixtures test direct attacks by both pilots, retaining Lemnisgate
when battle already wins, and chaining a threatened Fallen to Feather Duster
by paying Albion and removing a monster. The isolated setup card assigns
the board to its owner at Standby and ends the fixture after its observation
window. Read `result.json` for the actual checks. The resulting win count
has no competitive meaning. Without `--rebuild` the tool retains its older
six cases including Shark Cannon and Ultimate Sky, both outside this list.
The unfiltered reflection suite also references removed planner methods.
Report those results separately from the current Rebuild checks.

On 2026-12-19, SS-RL-067 exercised the GameAI yes/no and chain
dispatchers with explicit and generic descriptions. It also checked
selection of Fallen's cost and target, passing over a pending Zero split,
and responding when an opponent added TX above Zero. With Ripper and a
set card present, the simulated TX response selected Albion and TX.
Debug and Release builds passed. With both timing switches enabled,
Release passed 308 assertions. SS-RL-062 and SS-RL-065 each returned
in 24,501 ms. The pressure case used 1,500 ms. Both focused recovery
checks passed, including a contested Branded line in 661 ms.
These checks supply prompt data offline. V12 has no live duel result yet.

On 2026-12-19, V10 lost the local duel against Daru at 10:48:40. It
projected 8,300 damage, declined Amatsu's description -1 and took 300
damage. On turn three Lemnisgate returned Augusta before Zero resolved.
Zero declined its optional destruction. Four turn-four decisions each used
about 24.5 seconds.

SS-RL-066 reconstructs the unknown defender, the two Engage copies after
Ash, Amatsu's attack and both selection prompts. It checks Linkage fuel,
Zero searching Linkage, Kagari recovering it and Hayate finishing. With
the sent Spell included the projection is 3,000 + 2,900 + 2,500. The
test supplies the resolved board between callbacks. It also checks late
sets, split recovery, TX and a pressure fixture using substitute monsters.
Both V11 configurations built. Release passed 254 assertions with both
timing switches. The pressure fixture returned two candidates in 1,500 ms.
SS-RL-062 returned in 24,500 ms and SS-RL-065 in 24,501 ms. Both focused
recovery checks passed. The Branded fixture found a contested line in
587 ms. These are offline checks. V11 has no live duel result yet.

On 2026-12-19, SS-RL-065 corrected the reconstructed V8 duel. V8 logged
a public confirmation of 5059914 at 09:40:01 and its activation from slot 3
at 09:42:52. Slot 1 stayed unknown. Izuna and Purge were confirmed in hand
at 09:40:44 and 09:41:34. The corrected offline fixture keeps those facts
and assumes one Ripper material. Both V10 configurations built. With both
test switches enabled, Release passed 225 assertions. The room decision
used 24,501 ms and selected The Fallen & The Virtuous against TX, retaining
Droplet. The search timed out without proving the absence of an OTK.
The separate stress test returned in 24,502 ms. Both focused recovery
checks passed, including a contested Branded line in 710 ms. A separate
short run with the added synthetic shuffle packet passed 225 assertions
and verified the controller conversion, slot swap and cleared identities.
The V10 live result is recorded above with SS-RL-066.

On 2026-12-19, the V8 room duel against Daru ended in a loss. V8 set
Droplet before summoning Roze. Those two decisions took 24,512 and
24,501 ms. TX destroyed the set card. The original V9 fixture used
the recorded six-card hand and three public monsters but incorrectly
treated both sets as unknown.
It supplies the public monster type for TX, absent from the bundled
database, and assumes Ripper has one material for the live negate test.
It exercises a hypothetical live Droplet chain with
The Fallen & The Virtuous as cost, a short recovery after a back-row
wipe, and a separate quiet continuation with a changed-board control.
Both V9 configurations built and Release passed 211 assertions with both
switches enabled. The production SS-RL-062 deadline test returned in
24,501 ms. Both focused checks passed, including a contested Branded line
in 707 ms. SS-RL-064 uses 1.2 seconds for the reconstructed room opening.
A separate offline run of that fixture with the full search window and
installed MDPro4 scripts returned at 24,514 ms. It selected Normal Roze
with Droplet still in hand. No modeled response covered the actual bounce
from the previously confirmed set card. The separate simulated chain checks response
binding, not the opponent's decision to activate TX. No V9 live duel was run.

On 2026-12-19, V8 built in Debug and Release. SS-RL-063 checked two
quick-play sets in either order and all five-set permutations. The latter
expanded 31 distinct nonempty subsets once each and skipped 49 duplicate
transitions. The tests also check a spent normal summon, cache retention
past 32,000 entries and reuse of solved battle continuations.
With both switches enabled, Release passed 198 assertions. The reconstructed
SS-RL-062 position skipped 320,306 duplicate preparations and reused 341,167
battle results. Search timed out and the dispatcher accepted the fallback
at 24,501 ms. Peak working set for the test process was 365 MiB. Both focused
recovery checks passed, including a contested Branded win in 804 ms. These
measurements are from offline fixtures before the V8 room duel above.

On 2026-12-19, SS-RL-062 exercised the V7 timeout in Release. The V6 room log
ended after 186.502 seconds on one decision. The offline stress fixture uses
the recorded bot hand, field, graveyard and spent actions, with two visible
Blue-Eyes blockers in place of the two public monsters missing from the
versioned database. V7 returned an accepted fallback in 24,504 ms and passed
190 assertions with both test switches enabled. The focused recovery checks
also passed in Release. This timing is from a reconstructed position.
No V7 live duel was run.

Earlier V6 Debug and Release builds succeeded and the delayed Release regression
passed 181 assertions. SS-RL-061 covers Engage into Raye after the old limits,
Fallen clearing Blue-Eyes, a rejected summon with Linkage backup, blocked
battle entry and a nonlethal hand. Both focused recovery checks passed in
Debug and Release. In the reconstructed Branded position, Springans Kitt
searches on summon and Mirrorjade's destruction resolves in the End Phase.
The route through Engage, Lemnisgate as fuel, Linkage into Zero and Widow
Anchor was contested. The Release fixture took 1,226 ms in one run. These are offline model and dispatch checks.

For a live room use the logging launcher. The full native wrapper requires a
compatible external installation and includes historical recovery fixtures.

```powershell
WindBot\Tools\Executors\SkyStriker2026\Run-SkyStriker2026-logging-fixed.bat 127.0.0.1 7911 "DeckWorkshop\Data\standard\cards.cdb"
./WindBot/Tools/Executors/SkyStriker2026/Test-SkyStriker2026.ps1 -Python python -DataRoot D:/YourGame/Data -Server D:/YourGame/MDPro4_Data/Plugins/x86_64/ygoserver.dll -OutputDirectory Artifacts/sky-native -MirrorGames 2
```

Use fresh receipt paths, Python 3.11+ and explicitly selected compatible CDB,
scripts and duel server. The test wrapper builds Debug/Release, runs focused
checks, recovery fixtures, fixed-opening native scenarios and the requested even
number of mirror games. Its seed controls fixture deck permutations, **not** the
unknown core RNG. Runtime inputs, logs and result receipts stay under ignored
`Artifacts/`; no external scripts or game settings are edited.

The logging launcher writes its Debug decision log under
`WindBot/Tools/Executors/SkyStriker2026/logs/`.

Upstream-based branch validation (2026-11-15): Debug/Release builds and focused
92/92 planner/policy plus 18/18 recovery assertions. Native scripted recovery
passes 6/6 cases; five fixed-opening scenarios and two paired mirror games pass
their behavior/completion audits (designated client: one win, one loss).
These checks are not a frozen Arena comparison or a competitive-strength claim.
Normal registration is a selection category, not a certification of playing skill.

## Mikanko executor

`Deck=Mikanko` loads `WindBot/Decks/AI_Mikanko.ydk` (40 Main / 15 Extra).
The executor ranks legal action offers using public board state and own resources,
supports Noble Twins, Diviner, Ohime and Ceremony–Sanaki recovery, protects
established control boards and plans reflection/Double-Edged Sword OTKs.
Its opt-in callback reassesses the engine's actual legal attack-target offers
and cancels unprofitable attacks when permitted.

Opening references: [Game8](https://game8.jp/yugioh-masterduel/548939)
and [Konami](https://www.yugioh-card.com/japan/products/ttp1/).

```powershell
python WindBot/Tools/bot_tool.py build --configuration Release
python WindBot/Tools/bot_tool.py check --configuration Release --database DeckWorkshop/Data/standard/cards.cdb --deck WindBot/Decks/AI_Mikanko.ydk --registration Mikanko --output Artifacts/mikanko-check
.\WindBot\Tools\Executors\Mikanko\Invoke-MikankoChecks.ps1 -BotExecutable WindBot/bin/Release/WindBot.exe -Database DeckWorkshop/Data/standard/cards.cdb -Deck WindBot/Decks/AI_Mikanko.ydk -OutputDirectory Artifacts/mikanko-focused-checks
```

Development Arena evidence (2026-11-30): six randomized runs, 780 matches across
revisions. The final run recorded 110/150 match wins and 245/370 duel wins
against 30 decks, with no invalid attack-target, invalid card-selection, tick,
run, or Battle Phase loop warnings in the Mikanko logs. Sixteen target replans
and two intentional attack cancellations were logged. The 90 synthetic checks
and this upstream-based integration still require fresh build and execution;
the randomized runs are not a fixed-seed comparison.

## Recorded validation and Arena results

The loss-analysis update preserves all three deck lists. Voiceless now targets
live effects beneath graveyard chain links, coordinates Ash with an available
Droll against opening Gaia, and preserves the Skull/Lo core and direct attacks
when considering S:P. The previous three-match RDA/Swordsoul results lacked
usable decision traces; new diagnostic duels supplied the concrete findings.

The accepted combined build passes Debug/Release and C# 6 compilation, **70 focused
checks** (39 Voiceless, 31 Metalmorph), the 22 preserved import checks,
and all **nine native Voiceless combo/recovery scenarios**. Two paired interaction
fixtures also demonstrated the new Chixiao and Gaia responses; the RDA fixture
still lost after the corrected response. These establish behavior, not guaranteed
wins through every interruption.

The Arena comparison uses preserved revision `363f7eb` against candidate Debug
`8ff56a0c`, identical deck lists, the same database/scripts and frozen opponents.
The accepted build `7516a6ab` restores original Odion and promotes Voiceless to
`Normal`. Voiceless decision code differs from the measured candidate only in its
registration attribute; Metalmorph source is identical. Builds and all checks above
were rerun. The Arena runs retain their original binary identity.
RDA memory collection and decisions are disabled and verified in the traces.
Scores below are authoritative server **best-of-three match** wins-losses, not
individual duel counts.

| Executor | Opponent | Original W-L | Candidate W-L | Decision |
| --- | --- | --- | --- | --- |
| Voiceless | RDA | 12-8 | 15-5 | Accept fixes |
| Voiceless | Swordsoul | 9-11 | 12-8 | Accept fixes |
| Metalmorph | RDA | 0-6 | 1-5 | Accept fixes |
| Metalmorph | Swordsoul | 0-6 | 4-2 | Accept fixes |
| Odion | RDA | 0-6 | 0-6 | Retain original |
| Odion | Swordsoul | 9-11 | 2-18 | Retain original |

All **156 scored matches / 312 clients** completed with zero recorded flees, client
errors or forced client cleanup. Thirty-four diagnostic matches with evolving RDA
memory or a misnamed memory marker are excluded from this comparison.

Voiceless and Metalmorph improved in these samples. Odion's candidate fell from
9-11 to 2-18 against Swordsoul despite passing its prompt checks. Three controlled
opening pairs did not isolate a causal regression, and two pairs diverged in
unseeded Swordsoul choices before changed Odion actions. That uncertainty does not
justify promotion: the accepted source retains original Odion. Its existing
TY-PHON material-reservation policy and Metalmorph's willingness to tribute a
fresh Synchro interaction remain known tactical limits for separate testing.

Shuffled draws were not paired, the core RNG seed is unknown, and first-turn
choices were not forced. This no-deck-check pool and the sample sizes do not
establish a universal or legal-format win rate. RDA's broad removal boards and
repeated interruptions still beat supported Voiceless routes. The local comparison
uses task-owned loopback HTTP-to-CLI adapters because Windows rejected the normal
server's wildcard URL reservation; real frozen clients and SRVPro rankings are
used without changing Windows ACLs.

Exact inputs, per-run results, confidence intervals, trace findings and separate
validation receipts are retained in [Voiceless provenance](../voiceless-provenance.json),
[personal-executor provenance](../personal-executor-provenance.json) and local
`Artifacts/executor-review-20261102/`.

## Bakura / Destiny Board

`Deck=DestinyBoard` loads `Decks/AI_DestinyBoard.ydk`: the selected Bakura-focused
40-card Main / 15-card Extra Deck, using unrestricted/custom rules. It includes
three Pot of Greed and Graceful Charity, two Evil Lord - Zorc (`73320394`), and
two prerelease Dark Necrofear, the Ruler of Demise (`100268007`). This list is not
legal under ordinary tournament banlists. The original Necrofear, Curse, both
Dark Spirits, Spirit Shield and full Board package retain the Bakura theme.

Prepare the selected prerelease data without changing your installed game:

```sh
python DeckWorkshop/prepare_runtime.py --expansion DeckWorkshop/Expansions/bakura-prerelease --output Artifacts/bakura-data
python WindBot/Tools/bot_tool.py build
python WindBot/Tools/bot_tool.py check --suite runtime --database Artifacts/bakura-data/locales/en-US/cards.cdb --deck WindBot/Decks/AI_DestinyBoard.ydk --registration DestinyBoard --output Artifacts/bakura-runtime-check
python WindBot/Tools/bot_tool.py check --suite destiny-board --database Artifacts/bakura-data/locales/en-US/cards.cdb --deck WindBot/Decks/AI_DestinyBoard.ydk --output Artifacts/bakura-decision-check
```

Use `python3` on Linux and follow the Mono prerequisites above. Output directories
must be new. The bot and duel host must load the same prepared CDB; the host must
also load the prepared `script.zip`. The base Workshop catalog remains released
Standard; the optional prerelease snapshot and its provenance are under
`DeckWorkshop/Expansions/bakura-prerelease/`. The exporter refuses future ID
collisions rather than silently replacing a released card.

For an explicitly configured compatible duel server, replace host/port/version
with its actual settings:

```sh
python WindBot/Tools/bot_tool.py run --database Artifacts/bakura-data/locales/en-US/cards.cdb --deck DestinyBoard --host 127.0.0.1 --port 7911 --debug
```

The deck uses a small synchronous RDA-style boundary between observations,
material/board evaluation, and the server's legal offers. It does not execute Lua
inside the client or predict a favorable die roll. Extra Deck evaluations share
a bounded deadline; each decision is reconsidered after actual moves and chains.

Opening and recovery routes include:

- Tour Guide recruits Doomdog Octhros, then Cherubini sends Rhino. Octhros finds
  Ruler and Rhino sends another Fiend, establishing the three-Fiend GY threshold.
- Zorc discards itself and Rhino, searches Ruler, then Rhino supplies the third
  Fiend. Ruler's own summon counts these cards without banishing them.
- Dark Spirits and Muckraker revive legal Fiends. Original Necrofear cannot be
  revived before its proper summon; the new Ruler has a different restriction.
- Sentence advances missing later letters without consuming the naturally due
  I/N. Board's progress belongs to each Board instance, survives turn changes,
  and resets when that card leaves or is reset.
- Zorc's adverse die roll can destroy Ruler for its return/control/burn sequence,
  or select an immune Sanctuary message. Ruler needs an eligible opposing monster;
  Rhino and Cherubini protection can prevent intentional destruction.

The Extra Deck has purposes beyond simply summoning the largest available card:

| Card | Intended timing / role |
| --- | --- |
| Cherubini (2) | Early graveyard setup; use its mill before spending it as material. |
| Muckraker (2) | Revival with expendable discard; account for its Fiend-only lock and prohibition on Link material during its Link Summon turn. |
| Darius → Deus Machinex | Alternate two-Level-3 Fiend route; preserve Darius's battle opportunity when useful, then overlay. Machinex absorbs a monster; it does not negate that activation. |
| Dingirsu | Rank-8 non-targeting removal and destruction protection for Board. |
| Hope Harbinger | Rank-8 Spell interaction when holding bodies is less useful. |
| Dharc | Exploit an eligible opposing DARK monster in the GY. |
| Phoenix / Unicorn | Backrow destruction / broader shuffling with a worthwhile discard. |
| S:P Little Knight | Removal and temporary banishing; preserve useful direct attacks when its summon effect would forbid them. |
| Unchained Soul Rage Abominator | Opposing-turn disruption, potentially destroying Ruler for its follow-up trigger. |
| Unchained Abomination | Repeat destruction when the field presents useful targets. |
| Underworld Goddess | Remove an opposing monster through its legal material procedure when sufficient expendable effect monsters exist. |

Spirit Messages are protected from ordinary material, tribute, discard and
replacement preferences. Backrow/monster capacity, imminent Board wins, graveyard
fuel and retained interaction affect whether another summon is worthwhile.
A late A/L may be discarded to retain protection when Board remains accessible
and a retained Sentence or Mastery supplies a recovery route. The naturally due
letter and the fourth missing letter of an imminent win remain protected; the
choice also accounts for known negation and banishment effects. Phoenix keeps a
live Ruler recovery plan when its only payoff is probing unknown backrow.
Because the client does not observe the engine's pending-destruction flags,
Muckraker deliberately declines optional destruction replacement while message
monsters exist; Cherubini declines it while any Board/message exists. This avoids
accepting a replacement whose later mandatory payment might sacrifice the win
condition. Dingirsu's overlay-based destruction protection remains available.
Unrelated archetype branches with no supporting cards (such as Darius's Dark
Contract effect or Machinex's Pendulum setup) are intentionally declined.

Run reproducible native scenarios against the explicitly selected native host
using Debug builds (movement assertions need debug traces):

```sh
python WindBot/Tools/Executors/DestinyBoard/destiny_board_native_checks.py --bot-exe WindBot/bin/Debug/WindBot.exe --opponent-exe /path/to/frozen/WindBot.exe --data-root Artifacts/bakura-data --server /path/to/ygoserver.dll --deck WindBot/Decks/AI_DestinyBoard.ydk --output-dir Artifacts/bakura-native
```

On Linux, supply a compatible Linux native duel library in `--server` and Mono
on PATH (or pass `--mono /path/to/mono`). A Windows `ygoserver.dll` cannot run on
Linux. The recorded native scenarios were executed on Windows; the Mono launch
path has not been exercised in this workspace.

The native tool uses no-shuffle/no-deck-check fixture decks and records actual
opening hands and intermediate moves. Its core RNG seed is unknown. Focused
checks establish specified decisions, native scenarios establish those observed
routes, and Arena results measure only the recorded matchups. Exact validation
and source identities are recorded in `destiny-board-provenance.json`.

Validated the final executor with Debug/Release and C# 6 builds, 63 focused
checks, and 10 real-script native scenarios containing 66 assertions. These
include actual natural/accelerated Board wins, Muckraker revival and Fiend lock,
Darius into Machinex, four interruption cases, and Ruler control plus 1000 burn.
Windows runtime checks loaded the database, all 55 deck copies and registration.

The frozen Arena comparison completed 20 best-of-three matches per opponent
for each version. Scores below are match wins-losses:

| Frozen opponent | Initial v7 | Final v8 |
| --- | --- | --- |
| TheCrimsonKing | 0-20 | 0-20 |
| Swordsoul | 0-20 | 0-20 |
| Odion | 3-17 | 2-18 |
| Metalmorph | 0-20 | 2-18 |

Both 80-match runs completed with zero client errors, nonzero exits, forced
cleanup or flees; all frozen runtime hashes remained unchanged. The final v8
policy retains protection when a late letter is recoverable and preserves a
live Ruler against speculative Phoenix removal; the 40/15 list is unchanged.
These results still show a weak matchup profile for this thematic deck. Unknown
core RNG, unpaired draws and only 20 matches per opponent do not establish a
reliable improvement or tournament strength. Pilot runs are excluded. Exact
inputs, observed first-player counts and separate evidence are in
[Destiny Board provenance](../destiny-board-provenance.json); detailed local logs
remain under `Artifacts/destiny-board-implementation-20261102/`.

## Blue-Eyes 2025

`Deck=BE2025` selects the 40 Main / 15 Extra / 14 Side list. PR #4 moved Blue-Eyes Tyrant Dragon into the starting Extra Deck and one copy of Spirit with Eyes of Blue to the Side Deck. The reviewed configuration registers in the launcher as `AI_LV4`. [Deck](../Decks/AI_BE2025.ydk) · [Executor](../Game/AI/Decks/BE2025Executor.cs)

Spirit tributes itself for cost, so a full row at activation can still produce a legal summon. At resolution it chooses among the offered Blue-Eyes monsters. It can revive a Normal Blue-Eyes from the Graveyard to save a hand copy. For an Effect Monster such as Jet Dragon, summoning from the hand preserves its effects and ability to attack. Tyrant Dragon ranks the offered settable Traps and can prefer interruption when True Light is already on the field. [Spirit script](../../DeckWorkshop/Data/standard/scripts/c42097666.lua) · [Tyrant Dragon script](../../DeckWorkshop/Data/standard/scripts/c11443677.lua)

```powershell
python WindBot/Tools/bot_tool.py check --suite be-2025 --configuration Release --database DeckWorkshop/Data/standard/cards.cdb --deck WindBot/Decks/AI_BE2025.ydk --output Artifacts/be-2025-check
```

The merged binary passed 6 of 11 focused cases. The repaired Debug and Release executors passed all 11. [BE2025 harness](../Tools/Executors/BE2025/BE2025Checks.cs)

## Shaddoll 2025 executor

`Deck=Shaddoll2025` selects a 40 Main / 15 Extra / 9 Side list. Its game-one Extra Deck contains El Shaddoll Anoyatyllis. El Shaddoll Grysta and the Link Monster Shaddoll Construct are in the Side Deck. Tohushaddoll Grysta is a different card with a different role in the Lev route. [List](../Decks/AI_Shaddoll2025.ydk) · [Executor](../Game/AI/Decks/Shaddoll2025Executor.cs) · [Focused harness](../Tools/Executors/Shaddoll2025/Shaddoll2025Checks.cs)

The executor checks each planned action against the current engine menu.
The main opening search uses a beam of up to 64 states, retaining alternatives
by starter and possible interruption. The limits are 90 modeled actions,
12,000 candidates and a 450 ms expansion budget. The smaller Lev/Meshachrer
planner keeps up to 128 states per step and visits up to 6,000 states.
Neither search guarantees an optimal line. The opening search reuses a
matching next step only to break a tie after observing the planned summon.
Changed offers and negations clear dependent choices. Scheiren stops at the
unknown mill and the executor evaluates the actual send, draw and graveyard
before choosing the next action.

Lev can start with Apkallone, then discard Squamata to send Grysta. Armageddon
Knight sends Squamata directly. Both routes can reach Meshachrer. With Knight,
Meshachrer can find Lev and Lev can send Infernoid Evil for Void. With Lev
already active, Meshachrer can find Void directly. Void with a Shaddoll
monster can find Lev and Schism, leaving Meshachrer to find El Fusion.
These routes need a discard and the relevant targets still available.
When Wendi is already in hand, Construct can supply a DARK for Schism.
Ariel drawn in the opener can be set from hand if the Normal Summon remains.

The Combo Sheet regression preserves Wendikuruhu, Ariel and face-down
Squamata, with face-up Lev and set El Fusion and Schism. On the opponent's
turn, the Schism fixture makes Winda from available GY materials and leaves
Squamata set for Wendikuruhu. This retains the Construct-to-Schism and
opponent-turn Winda priorities in the [Game8 guide](https://game8.jp/yugioh-masterduel/425525).
The guide's example uses an Artemis Link line and a different list. The fixture
uses the local Shaddoll2025 deck and its recorded Lev route.

### Run the checks

From the repository root, use Python 3, Visual Studio MSBuild for .NET Framework
4.8, and the versioned Standard card database. Use a fresh output path for each
receipt.

```powershell
python WindBot/Tools/bot_tool.py build --configuration Release
python WindBot/Tools/bot_tool.py check --suite runtime --configuration Release --database DeckWorkshop/Data/standard/cards.cdb --deck WindBot/Decks/AI_Shaddoll2025.ydk --registration Shaddoll2025 --output Artifacts/shaddoll-runtime
python WindBot/Tools/bot_tool.py check --suite shaddoll-2025 --configuration Release --database DeckWorkshop/Data/standard/cards.cdb --deck WindBot/Decks/AI_Shaddoll2025.ydk --output Artifacts/shaddoll-focused
```

The first check verifies SQLite, the card IDs and the compiled registration. The second exercises the executor through synthetic choices and callbacks. Read its `report.json` for individual decisions, failures and the state reached by the Lev fixture. A shuffled match can end before the bot sees the opening that a fixed-hand fixture tests.

The room regressions reconstruct two opponent Main Phase decisions. Schism
breaks equal scores in favor of Winda when no active lock or urgent persistent
Spell/Trap needs a different response. It rechecks the offered targets and
materials, including an Apkallone fallback when Winda is absent. Faimena can
commit a legal Fusion for defense at the Main Phase 1 end prompt when our
monster field is empty and a visible attacker has positive ATK. The test uses
Cartesia and Shaddoll Dragon for Granguignol. The prompt does not guarantee
that the opponent will enter battle or that the defender will survive.

The focused checks also cover decisions observed in the LV2 and LV3 Arena logs.
When Knight leaves before its send resolves, try a hand-only Winda while
keeping the set Grysta. With Deployment instead, Cartesia can fuse into
Construct even after Maxx "C" if the only body is an unsupported set.
Going second, a set back row alone no longer defers the Faimena opener.
On an empty monster field, the last set decision allows 1600 extra damage
over the visible ATK total for another attacker. With a larger LP margin,
only a spare duplicate is considered against 2500 or more visible ATK.
These are heuristics. Scheiren can use a spare monster under visible lethal.

Compare attack and defence on summon and reposition when the visible text
indicates reflected damage. For repeat attacks costing one Xyz material,
count one repeat per remaining material. If a target
would take lethal reflected damage, a legal quick Fusion into Winda may
spend a protected Flip engine piece to remove the exposure. The estimate
compares individual attackers and assumes they can keep attacking. It omits
unknown responses and combined attacks. Equip protection and burn detection
depend on English card text. When Apkallone resolves on the opposing turn
and Faimena lacks materials, Wendi can set a DARK Flip for a later offer.

The native `lev-scheiren` case fixes the Lightsworn game-three opening
(Scheiren, Lev, Void, Cartesia, Purulia) against the passive test opponent.
Scheiren must leave Mesh for the Lev tribute. The check requires the reference
board on turn one and Winda via Schism on turn two. This reproduces the
opening hand only, without replaying the Arena opponent or its decisions.
Low-deck guards reserve a draw for selected effects such as Beast and Scheiren.
They cannot prevent a loss from mandatory draws in a prolonged stalemate.
These are reconstructed prompts. Use a fresh Arena run to measure match results.

The Lev fixture offers both banished Squamata and Tohushaddoll Grysta
while Wendi supplies a copyable Flip effect in the Graveyard. It also presents
Schism first on the set menu and checks that El Shaddoll Fusion is set first,
then Schism. In two no-shuffle native first-turn checks on 2026-12-19, Lev,
Ash Blossom, Maxx "C", Droll and Effect Veiler reached the recorded board
with Squamata face-down. Those runs used a passive synthetic opponent.

### Fixed-hand native checks

From the repository root on Windows, use 64-bit Python 3.11 or later and
a compatible MDPro4 server DLL, script archive and English database. Change
the two input paths below for your installation. The test uses the compiled
Debug executor and a harness-only opponent. It starts isolated loopback
duels with deck validation and shuffling disabled. Choose fresh outputs.

```powershell
python WindBot/Tools/bot_tool.py build --configuration Debug
python WindBot/Tools/bot_tool.py check --suite shaddoll-2025 --configuration Debug --database DeckWorkshop/Data/standard/cards.cdb --deck WindBot/Decks/AI_Shaddoll2025.ydk --output Artifacts/shaddoll-debug
$native = @(
    'WindBot/Tools/Executors/Shaddoll2025/shaddoll_native_checks.py',
    '--data-root', 'D:/Games/MDPro4/Data',
    '--server', 'D:/Games/MDPro4/MDPro4_Data/Plugins/x86_64/ygoserver.dll',
    '--bot-exe', 'WindBot/bin/Debug/WindBot.exe',
    '--opponent-exe', 'Artifacts/shaddoll-debug/Shaddoll2025Checks.exe'
)
python -B @native --output Artifacts/shaddoll-native
python -B @native --matrix --output Artifacts/shaddoll-matrix
```

The default checks read actual movements, activations and board snapshots
from the English Debug log. They check the Lev line through turn two and
Scheiren with a passive opponent or a scripted Izuna, Lupis and Ripper.
Purulia changes the draw order. The two Scheiren/K9 cases separately check drawing
Squamata and milling it after drawing Veiler. In the draw case, the test
continues through the third turn and checks Dragon returning Ripper to
the Extra Deck after the fallback Winda. The opponent has only the
specified K9 effects and vanilla filler. The Georgius/Luin and Baronne
position is a synthetic offer test in the focused harness.

The `ash-void` case reuses the opening Knight, Faimena, Squamata,
Fuwalos and Void. The scripted opponent uses Ash Blossom on Void.
Mesh must search Lev before Faimena uses it for Winda. The check
requires Squamata, Winda and Lev after the turn. It isolates that
opening and does not replay the full Arena match.

The `dance` case opens Veiler, Shaddoll Fusion, Wendi, Knight and Cartesia.
Two copies of Void follow so the first is searched and Beast draws the
second. The opponent Normal Summons Amazoness Spellcaster and chains
Alluring Dance from hand to Veiler. Schism's optional Fusion prompt
confirms the activation already in progress. Make Winda before Alluring
Dance resolves. The opponent must find Fighter but cannot summon it
while the lock holds. Both Winda and Wendikuruhu must survive turn two.
This fixture scripts only those opening interactions.

Shaddoll reads English descriptions from the configured card database.
It separates field actions from hand and Graveyard clauses, checks visible
costs and recognizes some once-per-turn slots from public activation
descriptions. An unresolved lower link takes priority over a speculative
field activation. Debug logs show face-up choices under `NEGATE-OPTIONS`
with card ID, zone index, score and a marker for pending links.

Apkallone also tracks public Monster Zone activations per opposing copy
without a knowledge file or effect text. The trace prints `observed=`
with the effect descriptions seen this turn, or `unseen`. Even a negated
activation counts as observed. A hand effect that summons its user does
not count. The copy history resets on a new turn, a face-down reset,
a control change or leaving the Monster Zone. Matching once-per-turn
slots can still be shared across copies when the text specifies that limit.

Observation is a ranking signal. It cannot prove a monster has exhausted
every effect. A new pending link can still take priority. The focused checks
swap the activating copy on two identical blank-text monsters and verify
the selected object, including when the server supplies no effect index.

When choosing a Fusion, Shaddoll now evaluates what Apkallone could
negate on the next chain. The current chain resolves first. Winda has
priority against incoming summons when its materials are available.
A persistent negate, removal effect or floodgate can still justify
Apkallone. After the Fusion, the actual negate uses the host's legal
targets. The focused checks include a set Schism absent from the
current offer and a spare copy of an already set Flip monster.

On the prepared Lev board, Schism can answer a public hand effect that
Special Summons its user before that effect resolves. This includes Main
Phase effects without the Quick Effect label. If the first summon has left
the field, another pending summon can reopen the window, including a
Spell that summons up to a specified number of Tokens. The focused checks
exercise the chain offer, confirmation, Fusion and material choices on
both the two-Squamata board and the Grysta variant. The host still
determines legal offers and whether the summon resolves.

When Squamata is already set and there is a Flip effect to copy, Ariel
prefers Grysta to a second Squamata. Wendikuruhu selects one copy per
main-deck Shaddoll name unless the prompt requires additional cards.

Dragon remembers an opponent's confirmed set Spell/Trap across chains.
It forgets the reveal when that copy leaves, changes controller or is
shuffled. Debug `DRAGON-OPTIONS` lines show the zone index, score and
whether the set was revealed. Unknown sets outrank revealed support
unless the public text indicates a disruption. This is a priority
estimate and cannot establish what is in the opponent's hand or Extra Deck.

Schism reevaluates public Link arrows at Fusion selection and again
before sending a monster. The parser recognizes numeric tiers such as
`2+:` under the English "number of monsters it points to" wording.
The focused harness changes the occupied zones during a simulated chain.
It checks the WATER send with one arrow occupied and Shekhinaga with an
EARTH send and a Shaddoll card in hand after the board fills. These are
callback tests and do not replay the opponent's scripts.

To check that text drives the decision, the focused harness swaps the
descriptions on two otherwise identical offers. It also varies the Xyz
material count without changing the text. It uses isolated descriptions
for cards missing from the offline database. The turn-four regression
retains the real seven-card target menu. A separate check offers two
simultaneous Graveyard triggers against a visible direct-response negate.
It expects Construct before Beast so the recovery is the lower link.
If Winda leaves, Schism rechecks the legal materials for a replacement
on the next eligible opposing Main Phase prompt that turn.

This is a rule-based reader. It does not train on duel logs. Unfamiliar
wording, localized databases, ambiguous description indices and effects
with multiple conditions can yield an incomplete assessment. The server
still supplies the legal offers. Hidden cards are not used to decide
whether an opponent has the required materials.
The tests do not estimate a win rate or cover all card scripts.

The `k9-knight` case opens Armageddon Knight, Dracotail Faimena,
Mulcharmy Purulia, Shaddoll Dragon and Shaddoll Hedgehog. Ripper answers
Infernoid Evil. After Mesh revives Hedgehog face-up, Lev tributes
Apkallone for Wendikuruhu. Search Schism and discard Wendi by effect to
set Ariel. Flip Ariel, turn Hedgehog face-down and recover Grysta
face-down. The test reads the end-of-turn positions and requires Schism
into Winda and Wendikuruhu turning Ripper face-down on the following turn.
This opponent does not chain Ghost Ogre to Schism. The focused suite
also checks that Lev prefers Construct when a face-up Hedgehog is the
only Flip and there is no route to set one.

The `lev-hedgehog` check starts with Lev, Fusion Deployment, Hedgehog,
Cartesia and Schism. The only Hedgehog is in hand. Resolve Construct's
send before the next idle action. Send Incarnation, reveal Schism for
Void, take Wendi and El Fusion, and discard Hedgehog to find Ariel.
Wendi and Construct make Wendikuruhu. Recover El Fusion and set Ariel
from hand so it can return the banished Squamata face-down. Set El Fusion
before Schism. The two related cases start with Wendi or Ariel in hand
alongside Lev and Hedgehog. Hold the first flip for Ariel when the board
is quiet and the Normal Set remains available. All three checks allow
extra bodies and require the six-card board, followed by Schism into
Winda using two graveyard materials while Squamata stays set. These are
fixed openings against a passive opponent. They do not measure the rate
against interaction.

The `schism-lock` case starts with Schism, Scheiren, Resh, Hedgehog and Ash.
The scripted opponent chains Maxx "C" to Scheiren and uses Reinforcement
of the Army on the next turn. After Ash, the fixed mill is Droll, Void and
Purulia. The native check requires Schism to banish the on-field Scheiren
and graveyard Hedgehog for Winda while leaving Wendi set. This covers the
opening and lock window only. It does not replay the subsequent opposing
combo or establish a win. Separate focused checks cover the lower chain
link's pending graveyard target, forced materials, and Wendi's choice
between removal under pressure and drawing on a quiet board.

The focused suite also reconstructs the Battle Phase chain of Amazoness
Dramatic Rescue, our El Shaddoll Fusion and Rakshasa Formation. Chain
Resh to revive a properly summoned Winda in face-up Defense before the
two opposing summons resolve. Count separate known summon effects on
the chain. One effect that summons multiple monsters still counts once.
Keep Resh in hand while a face-up, enabled Triangle Ecstasy can clear the
back row. Track the use separately per copy and turn. The offline checks
supply public IDs and types for opponent cards missing from the standard
database. These prompt checks cover decisions only. Formation may still
take control of Winda.

The matrix plays 55 hands against a passive opponent, with up to four
simultaneous servers. It tests each of 24 distinct Main Deck names with
four hand traps, each name with Lev and three hand traps, and each of seven
Shaddoll monsters with Void and three hand traps. Read `coverage.csv` for
individual hands and `report.json` for card IDs, input hashes and events.
The reference check allows additional bodies, requires Ariel to flip and
return Squamata, and checks the El Fusion then Schism set order. The
follow-up checks Schism into Winda from the graveyard while keeping
Squamata unflipped. The expected positive cases are Lev and Knight in
the first group and all hands in the other two groups. A missing positive
case, wrong opening or failed duel returns a nonzero exit code. A missed
board in an exploratory hand does not prove that no legal line exists.
These fixed hands measure specific continuations. They do not estimate
random-hand consistency or match strength.

### Weighted opening census

Use the same Windows, Python 3.11+, Debug build, English card data and
MDPro4 server as the fixed-hand checks. Run these commands at the repository
root with a fresh output folder. Allow several hours and multiple GB of free
space for 64,510 local two-turn fixtures. Keep the machine awake.

```powershell
python WindBot/Tools/bot_tool.py build --configuration Debug
$opening = @(
    'WindBot/Tools/Executors/Shaddoll2025/shaddoll_opening_rate.py',
    '--data-root', 'D:/Games/MDPro4/Data',
    '--server', 'D:/Games/MDPro4/MDPro4_Data/Plugins/x86_64/ygoserver.dll',
    '--workers', '8', '--output', 'Artifacts/opening-all'
)
python -B @opening
```

The runner groups the 40 physical cards by ID, iterates every legal
five-card multiset and moves the earliest matching copies to the front
in YDK order. The remaining 35 retain their relative order. For a hand
with k copies of a card present n times in the deck, its weight includes
the factor C(n,k). Multiplying those factors over names and summing over
all hands gives C(40,5) = 658,008. Each hand is played once against a
passive opponent with the native host's shuffle disabled. The bot goes
first. The runner retires only its fixture processes after turn two.

The Debug log records actual moves under `[Shaddoll/RESOLVED]`, milestones
and two `[Shaddoll/BOARD]` snapshots before the following draw. A board
entry records card ID, zone, position, disabled flag and Schism origin.
The runner checks for face-up Wendikuruhu, Ariel and Lev, face-down
Squamata, and set El Fusion and Schism. Additional cards are allowed.
The `board` rate counts those positions regardless of starter. The separate
`inOrder` rate also requires the last El Fusion placement before Schism.
The `followup` rate requires that first board plus Schism making Winda
with two graveyard materials and keeping Squamata face-down through turn two.
All three use the same denominator. This measures the current executor for
one fixed deck order per hand. It does not average over mill outcomes,
opposing interruptions, or other possible decisions by a player.

Read `Artifacts/opening-all/progress.json` for progress. Its board counts are
weighted and the prefix of the enumeration is not representative. The final
`report.json` and `openings.csv` require all hands and the complete weight.
Per-hand files in `results/` record the five IDs, positions, activation order,
resolved moves, missing pieces and relative path to the native log. The
output also contains a frozen copy of the test executable and host inputs.
Keep it local.

To pause, create a file named `PAUSE` in the output folder and wait for the
workers to finish their current cases. After the runner exits, remove the
marker and run `python -B @opening --resume` from the same PowerShell session.
For a later session define `$opening` again. Resume checks the input hashes
and hand IDs, skips completed hands and retries unresolved cases. Keep the
same runner and deck until the census finishes.

### Compare one interruption on identical hands

From the repository root, reuse the Debug census inputs and the Debug
focused harness compiled above. This separate run leaves the census and
the production executor unchanged. It requires the same Python and host
versions as the census.

```powershell
python -B WindBot/Tools/Executors/Shaddoll2025/shaddoll_ash_checks.py --census Artifacts/opening-all --bot-exe WindBot/bin/Debug/WindBot.exe --opponent-exe Artifacts/shaddoll-debug/Shaddoll2025Checks.exe --output Artifacts/shaddoll-ash
```

The 14 cases use four fixed hands. Each control holds Ash. The paired tests
activate it at one specified public link, then check whether the expected
search or send actually occurred. Meshachrer can search through Ash. With
Lev and Knight, lead Knight to keep Lev available if Knight or Squamata
is stopped. In the latter case Apkallone can search and discard Grysta
directly. With Ariel in hand, leading Lev preserves the Normal Set instead.
If Void and Wendi remain after Apkallone is stopped, keep a standalone
Squamata and use the graveyard for Winda. This fallback does not count
as the full board. These cases do not estimate the frequency of opposing
interruptions or the match win rate.

### Routes covered by the review

| Decision | What to look for in a replay |
| --- | --- |
| Lev starter | Which monster Lev sends from the Extra Deck, whether Meshachrer gets its search before being tributed, and whether Construct and Hedgehog leave a legal reveal for Void. |
| Fusion setup | The offered Fusion target, the actual materials selected, and whether the bot keeps a defensive Fusion or Schism for the opponent's turn. |
| Opponent interaction | The timing of Winda, which face-up card Apkallone can still negate after resolution, and whether Squamata and Wendikuruhu retain a usable flip effect. |
| Recovery | Which continuation remains after a search is negated, a material leaves play, or a Fusion target is unavailable. |

Tournament provenance for this exact list is unconfirmed. The deck database entry and strategy profile document related Shaddoll builds, and the Belen result used a different shell. The deck's scripts and the host's actual offers determine legal play. [Konami deck database](https://www.db.yugioh-card.com/yugiohdb/member_deck.action?cgid=417886d4321be901de816ca475c25137&dno=6&request_locale=en) · [TW03 profile](https://ygorganization.com/cdp_shaddolltw03/) · [Belen result](https://ygoprodeck.com/tournament/belen-wcq-regional-5175) · [Lev combo](https://www.masterduelmeta.com/combo/6a6d325cb3d5c9618637712e) · [Shaddoll guide](https://www.masterduelmeta.com/articles/guides/shaddoll-pancakes)

### Checks after the PR #4 review

Using the same deck, Standard database and 85 original checks, the earlier PR revision `8282a5e6` passed 84 and the merged version (`31f3c5ee`) passed 58. The repaired executor and fixtures pass all 85 plus two new negative cases. The changes cover Schism's prompt, Granguignol's requirement for Cartesia plus a LIGHT or DARK monster, legal material setups and chain-end cleanup. The executor retains the newer material, battle and flip-control decisions.

In a two-seat, fixed-order native comparison against the same frozen BE2025, the merged and repaired Shaddoll builds each went 2–0. A separate two-seat compatibility check with repaired BE2025 against frozen Shaddoll went 0–2. All six duels completed. The core RNG seed was unavailable.

With **shuffling enabled**, both Shaddoll versions played 20 individual duels against the same frozen BE2025, ten in each room seat. The engine, scripts, database and both deck files had identical hashes across versions. All 40 duels completed without a retry.

| Shaddoll version | Room seat 0 | Room seat 1 | Total wins–losses |
| --- | ---: | ---: | ---: |
| Merged (`31f3c5ee`) | 1–9 | 5–5 | 6–14 |
| Repaired | 2–8 | 5–5 | 7–13 |

The one-duel difference is too small to establish a strength change. Both versions lost more often than they won against this opponent. These figures count native duels. The Arena reports below count best-of-three matches where indicated.

### Historical match reports

The contributor recorded these runs across several deck lists and executor revisions. Counts labeled “Arena” are match results. Counts from client traces are individual duels. Compare each figure only with its recorded deck, opponents and version. Statements about the “current” or “next” policy below describe the revision under discussion.

<details>
<summary>Read the original run IDs, results and replay observations</summary>

Broad challenge run `77fa0384-9f9f-46b7-9172-9548647d0fe3` completed 183
single-match Arena entries across 61 Standard opponents with no recorded
disconnects. Shaddoll2025 went 66-117 (36.1%); excluding the three mirror
entries it went 64-116 (35.6%). Its trace tree contains 874 captures, 873 of
them complete. After normalizing the older writer's mislabeled card callbacks,
the analyzer recovers 22,939 selection rows instead of reporting zero. The same
evidence found 20 accepted Faimena activations, all on the bot's own turn; 15
ended in losses, and several selected Granguignol without creating immediate
control. That correlation motivated preserving Faimena for a verified
opponent-turn Winda or Apkallone line. It does not prove the policy will improve
the next randomized sample, so this update is committed before any new Arena
run.

Arena run `517f9b9a-61be-43c8-ba7f-30055724bbb7` used the current 40/15/9 list
and completed three Normal-level matches against `Lightsworn`: Shaddoll2025 won
2–1, all three results were observed and the Shaddoll client recorded no
disconnects. This is a functional regression sample, not an estimate of matchup
win rate or competitive strength.

Scheduler-fix run `da97e47f-5c46-447e-b3c8-578b3024fd51` expanded the smoke
matrix to 30 Normal-level games before the temporary Grysta/Anoyatyllis Extra Deck swap.
Shaddoll2025 went 1–4 against Blue-Eyes, 0–5 against Chaos-MAX, 2–3 against Dark
Magician, 2–3 against Mathmech, 5–0 against Salamangreat and 4–1 against Sky
Striker, with no Shaddoll disconnects. The later run
`2e3b4c81-d8d1-4d16-a3ba-7be06f03d567` completed another 18 observed games:
0–3 Blue-Eyes, 0–3 Chaos-MAX, 0–3 Dark Magician, 3–0 Mathmech, 0–3
Salamangreat and 1–2 Sky Striker, again with no Shaddoll disconnects, but used
the mistaken El Shaddoll Grysta game-one swap and is superseded by the restored
list. These
results show that the launch/runtime path is stable and that the combo scheduler
regression is covered, but they also show unresolved matchup weakness and high
small-sample variance; they are not evidence of competitive strength.

Combo-Sheet correction run `1e840c39-f0bb-4f82-8836-20e200ae7c44` used the
restored game-one Extra Deck and the executor that records Wendikuruhu, Ariel,
Squamata, El Shaddoll Fusion and Schism correctly. It completed one Normal-level
game each against Blue-Eyes, Dark Magician and Sky Striker: Shaddoll2025 went
0–3 with zero disconnects. This older run predated structured per-action traces,
so it proves runtime completion only and does not show that Lev was drawn or that
the deterministic combo occurred.

Quick-Fusion chain-guard run `7c0cdc0b-b92d-4eb5-b6ea-d12f3f9ac91b`
completed one Normal-level game against Lightsworn: Shaddoll2025 won 1–0 with
zero disconnects. This confirms the corrected build completed a real Lua-backed
duel; the exact logged Void opening remains covered by the deterministic
chain-lifecycle regression.

Final trace-backed validation run `7875ea0c-30ed-4f08-82f4-40d398a38cae`
completed three Normal-level Arena match entries against Blue-Eyes with no
Shaddoll disconnects. Arena recorded three match wins, representing eight
underlying duels (6–2). The shuffled sample contained one opening Lev route and
that trace selected Apkallone, Squamata, Tohushaddoll Grysta, Meshachrer, Void,
Construct, Hedgehog, Wendi and Schism in order. Across the run, the analyzer also
observed the complete prepared control shell (Wendikuruhu, Ariel, revived
Squamata, Schism and recovered El Shaddoll Fusion) in a real Lua-backed duel.
This small successful sample verifies execution and traceability, not an expected
Blue-Eyes win rate.

Completed run `f07d557f-7b67-4927-98c7-366eb2005067` recorded 486 underlying
duels across 200 Arena entries. Shaddoll2025 went 325–161 by duel and 151–49 by
Arena result. The two weak Arena matchups were Blue-Eyes at 3–17 and Orcust at
8–12. The prepared control shell was observed in 46 duels and went 40–6; with El
Shaddoll Fusion also observed it went 37–4. This supports preserving the core Lev
route while correcting its response policy rather than replacing the route.

Against the bundled legacy Blue-Eyes bot, Shaddoll2025 went 12–34 by individual
duel. Twenty-three of the 34 losses showed Number 38: Hope Harbinger Dragon
Titanic Galaxy and twenty-one showed Blue-Eyes Spirit Dragon. The list also uses
cards outside current tournament legality because Arena deck checks are disabled.
The traces exposed three correctable policies: set Schism fired before the first
opposing Special Summon, Schism kept selecting Winda while a LIGHT spell negate
remained face-up, and Ariel valued generic grave bodies above live Orcust/Dragon
recursion. Timing, legal material counting, adaptive Schism targets and grave
priorities now have focused regressions. This run predates those corrections and
is not a post-fix win-rate result.

Completed post-timing run `3d471151-ffb4-4bad-89e7-446ea571169a` recorded 488
underlying duels across 200 Arena entries. Shaddoll2025 went 313–175 by duel and
140–60 by Arena result. Blue-Eyes improved from the preceding run's 3–17 Arena
result to 12–8 and Orcust finished 10–10, but Dark Magician fell from 15–5 to
5–15; Rank V finished 14–6 and Salamangreat 17–3. The Dark Magician losses
exposed Dark Magical Circle in 30 of 33 duels, Dark Magician in 29, Eternal Soul
in 28 and Magician Navigation in 24. Rank V losses exposed Tiras in 11 of 22
duels and Cyber Dragon Infinity in nine. Those public observations now drive a
capability-based correction instead of a matchup-name switch: visible repeatable
control can open the delayed Schism window; Apkallone is preferred against live
negate, removal, recursion or protection engines; and Dragon/Ariel score field
and grave capabilities before card-specific fallbacks. These changes have
compiled callback regressions. The completed run remains diagnosis, not proof of
improvement.

Capability-policy run `800a8951-99d7-4ec8-8fbf-c078d7f7f88a` is the first
post-change Arena evidence. It recorded 477 completed underlying duels across 200
Arena entries: 292–185 by duel and 130–70 by Arena result, down from 70% to 65%
by Arena result. Blue-Eyes regressed from 12–8 to 2–18, while Dark Magician
improved from 5–15 to 11–9; Rank V was 12–8, Orcust 10–10 and Salamangreat 15–5.
The prepared control shell remained strong when reached (33–9, or 28–7 when El
Shaddoll Fusion was also observed), but it appeared in 42 duels instead of 49,
and opening Lev fell from 175 to 141 observations. That draw mix explains part
of the aggregate movement, not the Blue-Eyes collapse. Source and trace review
found that the first capability parser treated repeatable removal on a face-up
monster as a one-shot effect; Blue-Eyes Alternative White Dragon therefore fell
below the live-engine threshold after the older name-specific score was removed.
It also allowed Schism to consume the floodgate branch before a ready El Shaddoll
Fusion could establish Apkallone. The parser now recognizes once-per-turn
monster interaction as a repeatable permanent capability, and the prepared
control shell gives El Shaddoll Fusion the first answer to such a threat while
retaining Schism for Winda. The focused compiled regression covers that exact
decision. No Arena run has been made after this correction, so the change is not
yet a win-rate claim.

Completed run `6751fceb-69b3-43d3-80fe-b5e11ec335e6` recorded 464 completed
underlying duel traces across 200 single-match Arena entries: 306–158 by duel
trace and 140–60 by Arena result. The Arena matchup results were Blue-Eyes 2–18,
Dark Magician 6–14, Orcust 12–8, Salamangreat 14–6, Lightsworn 15–5, Rank V
16–4, Toadally Awesome 16–4, Dragunity 19–1, MathMech 20–0 and Mokey Mokey King
20–0. The prepared control shell was still positive globally at 39–10 in 49
observations, but it went only 1–7 against Blue-Eyes. Opening Lev went 4–17
against Blue-Eyes, and a first-turn Winda went 0–7 there; against Dark Magician,
first-turn Winda went 2–10.

Trace order exposed the timing defect rather than a missing combo route. El
Shaddoll Fusion was firing on resolving one-shot setup Spells such as Trade-In,
The Melody of Awakening Dragon, Cards of Consonance, Dragon Shrine, Pot of
Desires and Upstart Goblin. Apkallone's summon trigger begins only after that
chain resolves, when those Normal Spells are already in the GY, so the bot spent
El Fusion and its materials without negating the effect and before Blue-Eyes
Alternative White Dragon, Hope Harbinger, Dark Magical Circle or Eternal Soul
became the real target. Opponent-turn Fusion timing now distinguishes transient
chain cards from persistent face-up threats, preserves Schism for Winda, and
retains a no-Schism Winda fallback. The compiled suite covers Trade-In versus
Dark Magical Circle, the prepared Alternative branch and the fallback after an
opposing Special Summon. No Arena run has been made after this timing correction.

Completed run `551ef82e-ec51-4d57-a15d-9c6b3808d932` recorded 476 completed
underlying duel traces across 200 single-match Arena entries: 316–160 by duel
trace and 142–58 by Arena result (71%). The Arena matchup results were Blue-Eyes
6–14, Orcust 10–10, Rank V 12–8, Dark Magician 13–7, Salamangreat 14–6,
Toadally Awesome 15–5, Lightsworn 16–4, MathMech 17–3, Dragunity 19–1 and Mokey
Mokey King 20–0. The prepared control shell went 40–6, or 39–5 when El Shaddoll
Fusion was also observed, and opening Lev went 117–43. This confirms that the
core route remained productive after the one-shot Spell timing fix.

The next run, `81781204-441c-473d-82f4-cf14da400c61`, exposed that the first
summon-denial correction was itself incomplete. It recorded 475 completed
Shaddoll duel traces and fell from 316–160 to 295–180. Blue-Eyes fell from 20–30
to 13–35 by duel trace and Dark Magician from 29–18 to 16–32, while Orcust
improved from 24–26 to 34–17. Schism activations increased from 417 to 457 and
El Shaddoll Fusion activations fell from 71 to 57, confirming that the new rule
was consuming too many response windows rather than improving the core combo.

The trace order supplies the rules-level cause. In a Blue-Eyes loss, Alternative
White Dragon was Special Summoned, Schism then made Winda, and Blue-Eyes White
Dragon was still Special Summoned afterward. Winda only limits summons made
while it is face-up; making it after the first summon does not retroactively
consume the opponent's permitted summon. The corrected policy now establishes
Winda before the first summon whenever Schism has a legal Shaddoll plus DARK
material pair. The deterministic Lev route also leaves revived Squamata
face-down so a live Wendikuruhu keeps its position-change interaction. If the
first summon has already happened, Schism removes the visible material with a
same-Attribute Fusion instead: Construct for a LIGHT
Alternative or Rank V extender, and Winda for a DARK material that Schism can
also send. Dark Magical Circle still routes to El Fusion/Apkallone. The compiled
regressions cover all of these branches and prove that the recorded Lev board's
Wendikuruhu effect is legally activatable.

The later targeted Blue-Eyes run
`7b1fc6be-ab7a-49f7-a85e-6a673554d165` recorded 245 completed underlying duels
across 100 Arena entries and went 85–160. Blue-Eyes Spirit Dragon appeared in
147 duels; Shaddoll won 28 of those (19.0%) versus 57 of 98 without Spirit
(58.2%). Number 38: Hope Harbinger appeared in 149 duels; Shaddoll won 20
(13.4%) versus 65 of 96 without it (67.7%). The Spirit chain-order regression
had no practical opportunity in this sample: no captured Shaddoll chain choice
contained multiple simultaneous own Graveyard triggers while a live Spirit was
already face-up. First-end observations instead showed Schism set in 185 duels,
but the prior policy required the complete Wendikuruhu/Flip shell before making
Winda ahead of the first opposing summon. The executor now uses any legal
Schism-to-Winda material pair for that pre-summon lock and preserves the last
face-down Flip body for Wendikuruhu. This correction has focused compiled
coverage but has not yet been rerun in Arena.

</details>


### SkyStriker2026 battle-first rewrite (2026-11-29)

The existing registration now uses the supplied 40/15/0 list, with MDPro4 cosmetic metadata omitted. The new executor replaces the previous deck-specific planner rather than layering new rules on it. It prioritizes Raye → Zero search → Linkage/Kagari → Linkage/last Ace and Linkage + set fuel → Kagari → Zero (hold shared HOPT) → Raye/Roze → Raye tag. It also attempts the Engage/Kagari/Shizuku end-phase Linkage control route. Sources: [Game8](https://game8.jp/yugioh-masterduel/424029), [YgoCombo 46](https://www.ygocombo.com/combo/46/), [YgoCombo 38](https://www.ygocombo.com/combo/38/). Combo 49 and 50 could not be retrieved; Roze conversion is a derived route, not a verified replay. Damage estimates are bounded to an empty board or one visible beatable monster, not a complete simulator. The legacy planner/recovery checks under `Tools/Executors/SkyStriker2026` target the replaced implementation; their previous results do not validate this rewrite. Debug/Release builds and fixed-opening native fixtures (empty board Raye, one weak monster Raye, Linkage plus fuel, Roze plus Linkage, and first-turn Engage) must be run before claiming the rewrite works. No Arena or shared engine changes.


### SkyStriker2026 v2 — Dragunity replay (2026-11-29)

Observed Debug log: `SkyStriker2026-2026-11-29-23-16-16-95-29604.log`. V1 built and won on turn four (six attacks; opponent LP 8000 → 0), but lost its first OTK attempt to Dimensional Prison, converted Shizuku before its search, tributed Zero into Stardust Dragon/Assault Mode on unrelated Dragon Ravine activation, and spent four grave resources bouncing a replayable field spell. V2 preserves the successful battle conversion and corrects targeted Raye evasion, activation accounting at the pre-append `OnChaining` hook, Zero defensive timing, Shizuku search preservation, and Lemnisgate bounce value. Crown proactively addresses the verified self-tribute omni-negate (61257789) on the opponent's turn only; Crown prevents monster responses and grants its target protection, so do not treat it as a general OTK board breaker. Ten observed-state cases were added to the existing recovery harness. V2 is committed but not built or replay-tested here. Use the existing configured test launcher; verify the original replay opening/order and the successful turn-four extension separately. No deck, Arena, or shared engine changes in this replay fix.


### SkyStriker2026 v3 — V2 Dragunity replay (2026-11-29)

Observed `SkyStriker2026-2026-11-29-23-27-12-60-31747.log`: V2 Debug build succeeded, escaped two Dimensional Prison activations and searched with Shizuku at End Phase. Turn 3 CL1 Assault Teleport, CL2 Fallen, CL3 Lemnisgate wasted two disruptions and bounced own Shizuku; opponent still drew two. V3 filters transient Spell/Trap removal, excludes targets covered by pending own removal, rechecks optional Lemnisgate bounce at resolution, prefers Kagari on interrupted Battle Phase conversion, defers Upstart when Kagari recovery is available, and accepts engine-legal Droll offers after opponent effect draws. Eight observed-state regression fixtures added. V2 won turn four, but opening hand differs from V1; no controlled performance comparison. V3 fixtures and build not executed in this environment. No deck or shared engine/Arena changes.


### SkyStriker2026 v4 — V3 engine preservation (2026-11-29)

V3 Debug built and won turn 12 in `SkyStriker2026-2026-11-29-23-52-22-86-3910.log`. End Phase Shizuku -> Linkage -> Zero search and Zero response to Scrap Dragon worked. Turn 4 converted live Zero into TY-PHON to bounce one unknown set monster despite Raye/Linkage in hand, blocking the Main Monster Zone. V4 limits TY-PHON to bounce lethal or last-resort visible threats without live recovery; offers Azalea recovery with Raye/Roze if legal, measured attack into unknown set defense using public ATK/LP, expansion from old Shizuku, Mirror Force Raye revival setup, and avoids unnecessary Desires. It also prevents blind own-chain stacking, reserves already-covered opposing targets, prioritizes cost-free Anchor when legal, and limits duplicate HOPT sets. Fourteen additional decision fixtures are committed; no V4 build or native replay executed here. No shared core, deck, or Arena changes. Verify with actual replay and identical seeds before asserting improvement.


### SkyStriker2026 v7 — direct-damage planner polish (2026-11-30)

V6 Debug build succeeded and won turn 3 in `SkyStriker2026-2026-11-30-00-24-54-31-10284.log`. Actual direct damage was boosted Zero 3000, Raye 1500, Roze 1500, fresh Zero 2000. Before split the model reported 7700 rather than 8000; its snapshot incorrectly removed the previous-turn Zero name from available Extra Deck summons. V7 separates name availability from currently occupied bodies while retaining the per-turn summon mask; also tracks the actual remaining Linkage count and excludes disabled Raye/Zero effects from projections. Engage search can prioritize a known Linkage extension before battle; Lemnisgate compares four-card and six-card recycling outcomes when at most one enemy monster would be removed, keeping the smaller set if lethal is already available. Five observed-state regression fixtures added. Predictions assume successful legal actions and do not inspect unknown opponent cards or assume a draw. The model is still an open-board finishing search, not full opponent-board/Main Phase planning. V7 Debug/Release, regression harness and native duel replay have not run in this environment; use the existing SkyStriker2026 check runner with configured DB/host and identical opening states. No deck or shared runtime/Arena changes.


V7.1: The V6 log `SkyStriker2026-2026-11-30-00-43-41-63-13964.log` showed proactive Droplet discarding Vision before Fallen removed the same Crystal Wing. Prefer available single-card Fallen removal against one face-up blocker, retaining Droplet as a fallback or reactive negate. Known live tribute omni-negate with a spare monster cost is an exception. This is a strategic preference, not a universal destructibility/negate model. Two decision fixtures added; V7.1 build and runtime validation not run here.


### SkyStriker2026 v8 — threat and resource timing (2026-11-30)

Three V7 logs (00:46:33, 00:47:38, 00:48:44) built and won, but showed a destruction-negate bait on Stardust, premature removal of idle Dragon Ravine, Droplet on ordinary Assault Beast, and Main2 Lemnisgate recycling four cards to return a replayable set backrow. V8 builds on V7.1: uses existing WindBot public-card battle immunity/danger/floodgate classifiers plus selected verified disruptor IDs, estimates accessible battle power before proactive removal, and prioritizes committed opposing effects. Own-turn Lemnisgate is reserved for Main1 meaningful removal or a modeled lethal opening; otherwise set it for opponent commitment. Bounce targets are rechecked during resolution, and last GY attribute/recovery cards get higher preservation value. Six new observed-state tests and one revised idle-field expectation. Threat classifications and attainable power are conservative heuristics, not a complete card-effect simulator. V8 build, decision harness and native duels remain unverified here. No deck, shared core, or Arena changes.


### SkyStriker2026 v9 — situational links and rescue (2026-11-30)

The V8 ordinary Blue-Eyes log (00:59:57) built and won turn 5 but lost four set spells to Feather Duster, spent Lemnisgate GY on a targetless Zeke, and consumed Zero while Alternative blocked battle. V9 recognizes pending Duster and targeted MST/Twin Twisters/Cosmic Cyclone to rescue threatened set cards with Lemnisgate when two or three recycle pairs exist. GY activation now requires a meaningful opponent-turn Zeke removal opportunity; empty opposing boards preserve the GY resource. Situational Azalea/Camellia/Zeke handlers precede Zero and Link-1 material conversion; Camellia requires a follow-up Link-1 and relevant enemy, Azalea prefers four or more GY spells, Zeke can convert a borrowed Anchor monster. Seven observed-state checks added; no V9 build, fixtures or engine duel execution in this environment. Link choices remain heuristic and actual offered legal summons/materials govern the response. No deck, shared core or Arena changes.


### SkyStriker2026 v10 — interruption and control planning (2026-12-01)

V9 Arena challenge archive `run-20261130-213410-Challenge-SkyStriker2026-4f753d6f344a.zip` contains 809 non-mirror client duel results (424 wins, 385 losses); 46 losses contain at least one logged attack/split projection below remaining enemy LP. This is correlation, not proof that each conversion caused the loss. BE2025 room M#498985862 duel 1 spends Vision and Drones on two spell-only Droplets into separate monster negates before losing Engage; ordinary Blue-Eyes room M#498986087 duel 2 spends split and Linkage despite projected 7700 versus 8000 LP and ultimately loses. V10 protects independent starters and at least one duplicate starter, uses affordable monster costs to block monster responses, estimates selected script-verified spell-negate availability from public chain observations, and uses lower-value spell bait before high-value breakers when possible. Known open-board nonlethal routes preserve Zero split and Linkage; Raye can convert for recovery instead of damage. The bounded finish search models hand Roze after an Ace summon, a single visible safely battle-removable blocker, and caches equivalent search states per root query. Talent can select non-targeted control for immediate lethal or a Zeke material route. ROTA avoids redundant search after normal summon, defensive Raye tag considers survival, and Roze GY activation avoids some self-blocking cases. Ten additional observed-state fixtures are included. V10 compilation, fixtures and live duels have not been executed in this environment; the model does not simulate arbitrary card effects, unknown cards, all monster-response categories, or complete multi-monster endboards. No deck, Arena, or shared engine changes in this update. Compare frozen V9 and V10 on the same opponents and matched seeds where supported before promoting.


### SkyStriker2026 v11 — battle safety and proactive control (2026-12-01)

Reviewed the LV3–4 V10 Arena archive `run-20261201-104600-Challenge-SkyStriker2026-82174a276abe.zip`, specifically Enneacraft M#456779314 duel 1 (three attacks into unknown 2500 DEF, 2500 self-inflicted damage, then held Crown/Anchor during enemy battle), Yubel M#456779068 duel 2 (Kagari attack into Yubel under Nightmare Pain), Witchcraft2026 M#456779067 duels 1–2, Kashtira M#456779052 duel 1 and Ryzeal M#456779059 duels 1–2. V11 limits unknown-defense probes per turn, checks script-verified battle protection, favors Hayate when direct attacks are available, and no longer treats static hand routes as lethal through an occupied board. Visible attack pressure enables Crown attack prevention, Anchor control, Droplet reduction, and defensive Linkage/Zero decisions; public card effect classifications distinguish engine hubs from ordinary attackers. Prefer Amatsu only for appropriate field-monster interaction and Raye recovery; allow emergency TY-PHON when a stalled engine and visible pressure justify it. Retain existing Arena logging and open-board planner. Added 11 observed-state checks and updated two probe fixtures to include actual unknown set defenders. This is a bounded heuristic policy, not an arbitrary Lua effect simulator; the pressure estimate is not a guaranteed next-turn lethal prediction. Compilation, fixture execution and V11 Arena runs have not been performed in this environment. Compare against frozen V10 on the same LV3–4 opponents with identical seeds where available.
