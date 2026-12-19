# SKYNET

<img src="Branding/skynet-logo.png" width="160" align="right" alt="SKYNET project logo">

SKYNET is the experimental duel player in this workspace. Give it a deck list and it scores the legal actions offered by the duel server using shared card knowledge. The general policy can reuse a supported effect across decks. For an unfamiliar card it can still make basic plays, but it declines optional effects it does not understand.

[Workspace](../README.md) · [Policy and research notes](Research/PolicyNotes.md) · [Compare players in Arena](../Arena/README.md)

## Build and run

Run these commands from **`SKYNET/`** in a Visual Studio Developer PowerShell with the .NET Framework 4.8 targeting pack. The help command works before you set up a duel host. Python 3.11+ is needed for the development tools.

```powershell
msbuild Skynet.sln /p:Configuration=Release /p:Platform="Any CPU"
.\bin\Release\SKYNET.exe --help
```

Start a compatible duel host and open a room. This example uses the bundled Standard database and the Vanguard research deck. Supply the database, protocol version and room password used by your host.

```powershell
.\bin\Release\SKYNET.exe Agent=skynet "DeckFile=Decks/AI_Skynet.ydk" `
  "DbPath=../DeckWorkshop/Data/standard/cards.cdb" Host=127.0.0.1 Port=7911 `
  PolicyTraining=false Explain=true
```

Each process joins one room. `HostInfo` carries the password, `Version` overrides the protocol version, and `Name` sets the display name. `Explain=true` prints ranked choices and reasons for supported general-policy decisions. Chat and training default to off. [Runtime options](Program.cs) · [Bundled data](../DeckWorkshop/README.md#included-data-and-provenance)

## Choose a player

| Player | Deck to try | What to expect |
| --- | --- | --- |
| `Agent=skynet` | [Vanguard](Decks/AI_Skynet.ydk), [Swordsoul](Decks/AI_SkynetSwordsoul.ydk), [Chimera](Decks/AI_SkynetChimera.ydk) | One shared policy with reviewed staples, selected Swordsoul Synchro routes and Chimera Fusion routes. It reassesses available resources after interruptions. |
| `Agent=skynet` | [Sky Striker 2026](../WindBot/Decks/AI_SkyStriker2026.ydk) | [Sky Striker battle routes](Research/PolicyNotes.md#sky-striker-battle-routes) activate when the tracked starting deck contains Raye and Linkage. |
| `Agent=expert-oldschool` | [OldSchool](Decks/AI_ExpertOldSchool.ydk) | A small, frozen deck executor for integration comparisons. |
| `Agent=expert-swordsoul` | [Swordsoul–Tenyi](Decks/AI_ExpertSwordsoul.ydk) | A reviewed full-deck executor with its own action, selection and lifecycle logic. |

Set `DeckFile` to the matching list when switching players. Each expert owns the entire duel and rejects training and model overrides. To write a normal deck-specific executor, use WindBot. [Effect coverage and known gaps](Research/PolicyNotes.md#bootstrap-card-coverage) · [Expert review receipts](Catalog/expert-baselines.json) · [WindBot authoring](../WindBot/Guides/ExecutorAuthoring.md)

### Run Sky Striker

From `SKYNET/`, use the Release build above with an open local room and a matching English MDPro4 database. Adjust the installation path, version and port for your host. Only the deck list comes from WindBot.

```powershell
$game = 'D:/Games/MDPro4'
$deck = (Resolve-Path ../WindBot/Decks/AI_SkyStriker2026.ydk).Path
.\bin\Release\SKYNET.exe Agent=skynet Name=SkyStrikerAI "DeckFile=$deck" `
  "DbPath=$game/Data/locales/en-US/cards.cdb" Host=127.0.0.1 Port=7911 `
  Version=4962 PolicyTraining=false Explain=true
```

For offline checks, use 64-bit Windows Python 3.11+, a compatible native server, `Data/script.zip` and `Data/locales/en-US/cards.cdb` from the same installation. Build both Debug clients from `SKYNET/` and choose fresh output directories on each run.

```powershell
msbuild Skynet.sln /p:Configuration=Debug /p:Platform="Any CPU"
msbuild ../WindBot/WindBot.sln /p:Configuration=Debug /p:Platform="Any CPU"
$game = 'D:/Games/MDPro4'
$inputs = @('--skynet','bin/Debug/SKYNET.exe','--windbot','../WindBot/bin/Debug/WindBot.exe',
  '--deck','../WindBot/Decks/AI_SkyStriker2026.ydk','--data-root',"$game/Data",
  '--server',"$game/MDPro4_Data/Plugins/x86_64/ygoserver.dll")
python Tools/Skynet/sky_striker_checks.py @inputs --output ../Artifacts/sky-cases
python Tools/Skynet/sky_striker_checks.py @inputs --pairs 3 --order-seed 20261219 --output ../Artifacts/sky-pairs
```

The first command checks 12 fixed turn sequences in detailed Debug logs. Add `--cases zero-wall roze-linkage swords` to focus on removal, recovery and attack locks. The second swaps players across pairs of main deck orders against WindBot's `SkyStriker2026`. A completed loss counts as a completed protocol run. Inspect `report.json` for results, input hashes and failed checks. Both modes use isolated rooms with deck checks and host shuffling off. The order seed controls Python's shuffle only. The native duel RNG is unknown. Neither mode trains a model.

### Train Sky Striker separately

[SkyLab](Tools/Skynet/sky_lab.py) is an opt-in offline experiment for the
Sky Striker 2026 deck. It can change **one** choice on turn two. See the
[paired trials and limits](Research/PolicyNotes.md#sky-striker-offline-trials)
before using a candidate. A standard SKYNET run ignores these files.

Use Windows x64, Python 3.11+ with SQLite, an NTFS output directory and the
matching native host and data described above. From a Visual Studio Developer
PowerShell in `SKYNET/`, build the .NET Framework 4.8 clients once.

```powershell
msbuild Skynet.sln /p:Configuration=Release /p:Platform="Any CPU"
msbuild ../WindBot/WindBot.sln /p:Configuration=Debug /p:Platform="Any CPU"
python Tools/Skynet/test_sky_lab.py
$env:MDPRO4_ROOT = 'D:\Games\MDPro4'
.\Tools\Skynet\Run-SkyLab.cmd
```

The launcher creates a fresh `../Artifacts/sky-lab-*` directory. It runs
15 rounds against eight training decks and ten rounds against four held-out
decks, with six isolated pairs at a time. Each pair uses two duels. Allow
space for local copies of the database and scripts for both stages and each
worker. The default game folder is `D:\Games\MDPro4`. Set `MDPRO4_ROOT` for
the launchers or pass `--data` and `--server` to the Python room commands.

To specify the initial order seed and output directory, use this equivalent
pipeline from `SKYNET/`. Choose new output paths for every invocation.

```powershell
python Tools/Skynet/sky_lab.py run --output ../Artifacts/sky-trial --rounds 15 --eval-rounds 10 --workers 6 --order-seed 29000490
```

To keep data collection, offline training and frozen evaluation separate,
run the following instead. Keep the input files and builds unchanged between
collection and evaluation. Training reads the saved collection entirely offline.

```powershell
$lab = 'Tools/Skynet/sky_lab.py'
python $lab collect --output ../Artifacts/sky-data --rounds 15 --order-seed 29000490
python $lab train --collection ../Artifacts/sky-data --output ../Artifacts/sky-model.json
python $lab evaluate --model ../Artifacts/sky-model.json --output ../Artifacts/sky-eval --eval-rounds 10 --order-seed 29000490
```

Inspect `candidate.decisions.csv` for the two plays, net damage, remaining
blockers, hand, field and opposing activations. The weights table records
feature support. In `evaluation/`, `summary.json` compares both policies,
`games.csv` includes every pair and `decisions.csv` includes only matching
decisions. Filter on `changed=True` to find overrides. An incomplete run cannot
train. A rejected duel leaves a diagnostic under `rejected/`. Start a fresh
collection after correcting its cause. There is no automatic promotion.

To try a **specific** candidate, open a local version 4962 room on port 7911.
Drag its JSON onto `Tools/Skynet/Play-SkyLab.cmd` or run the command below.
Choose the second seat to exercise the turn-two decision. Append `--check`
to check paths without connecting.

```powershell
.\Tools\Skynet\Play-SkyLab.cmd ..\Artifacts\sky-trial\candidate.json
```

This passes `SkyModel=<absolute JSON path>` for frozen play. The model cannot
be combined with general training, a general policy model or expert mode.
Omit it to return to standard play. Use `SkyLab=reference`, `alternative`
or `measure` only with the isolated collection and evaluation tools.

For legacy Sky Striker roster reports, compare the same opponent, round and
order seeds using the diagnostic command. It creates no training examples.

```powershell
python Tools/Skynet/sky_lab.py audit --old ../Artifacts/sky-levels-861f61f9/report.json --new ../Artifacts/v9-final-base/report.json --output ../Artifacts/sky-audit
```

## Can it teach itself?

The learner adjusts **nine weights** that influence the general policy's choices. Card rules, material selection and prompt handling come from reviewed code. A new weight file can change the ranking of supported actions. Adding support for a new effect requires implementing and checking its decisions.

1. **Collect completed duels.** Start the bot once per room against an explicitly configured opponent. Give each stable deck-and-opponent group its own `PolicyGroup`. Use the same source model across groups and collect enough distinct groups for the training and holdout partitions.

   ```powershell
   .\bin\Release\SKYNET.exe "DbPath=../DeckWorkshop/Data/standard/cards.cdb" `
     "DeckFile=Decks/AI_Skynet.ydk" Host=127.0.0.1 Port=7911 `
     PolicyTraining=true PolicyData=Training PolicySeed=42 PolicyGroup=vanguard-vs-dragon
   ```

2. **Train a candidate offline.** Run the trainer on the collected episodes. It checks the policy revision and source model and excludes held-out groups from the update.

   ```powershell
   python Tools/Skynet/train.py --episodes Training --output Models/local/candidate-001.json
   ```

3. **Play fresh, frozen matches.** Use the original deck and opponents with `PolicyTraining=false`. Run the candidate with `PolicyModel=Models/local/candidate-001.json` and compare with the original model across both seats. Policy sampling and the duel core have separate random-number generators. Leave the CSV's `seed` empty and supply a unique `matchId` when the core seed is unknown.

   ```powershell
   python Tools/Skynet/evaluate.py Artifacts/evaluation/results.csv
   ```

The evaluator reads a CSV with `model,opponent,seed,seat,result,matchId`, where seats are `0` and `1` and results are `win`, `loss` or `draw`. It summarizes each opponent and model. Promoting a candidate is a separate decision. Interrupted duels supply no terminal training label. [Trainer](Tools/Skynet/train.py) · [Evaluator](Tools/Skynet/evaluate.py) · [Recorded comparisons](Research/PolicyNotes.md#recorded-arena-comparisons)

## Install into MDPro4

On Windows, build Release and select the game directory explicitly. The installer copies SKYNET's executable, libraries, decks, dialogs, logo and license into `Data/Skynet/` and writes a hash manifest there.

```powershell
.\Tools\Skynet\Install-MDPro4.ps1 -GameRoot 'D:/YourGame' -Configuration Release
```

The game build must already include the SKYNET Solo host adapter and its call sites. In a compatible build, select **ocgcore → SKYNET** in Solo, then choose the opponent's deck. The adapter uses the game's locale database and starts the bot with training disabled. [Installer](Tools/Skynet/Install-MDPro4.ps1) · [Adapter source](Tools/Skynet/SoloSelector.Skynet.cs)

## Verify a change

Run the Debug build as well as Release, then check the offline tools.

```powershell
msbuild Skynet.sln /p:Configuration=Debug /p:Platform="Any CPU"
python Tools/Skynet/test_learning.py
python Tools/Skynet/test_ygo_agent_inspection.py
python Tools/Skynet/test_ygo_agent_shadow.py
python Tools/Skynet/test_demonstrations.py
```

With a compatible Windows server DLL and matching data, run a fixed-order native smoke test into a fresh output directory. Its results establish that the chosen clients can complete those duels. Use fresh shuffled matches to compare playing strength.

```powershell
python Tools/Skynet/native_smoke.py `
  --server 'D:/YourGame/Assets/Plugins/Windows/ygoserver.dll' `
  --data-root 'D:/YourGame/Data' --bot-exe bin/Release/SKYNET.exe `
  --deck Decks/AI_Skynet.ydk --opponent-deck Decks/AI_Skynet.ydk `
  --games 2 --output-dir Artifacts/qa/my-run
```

## Source and research

| Area | Where to look |
| --- | --- |
| Legal offers, policy scores and prompt ownership | [Decision adapter](Game/SkynetDecisionAdapter.cs) · [Strategy](Game/AI/Strategy/) · [Experts](Game/AI/Experts/) |
| Demonstrations and observation encoding | [Shadow capture](Game/AI/Shadow/) · [Learning tools](Tools/Skynet/) · [Pinned YGO Agent research](Research/ygo-agent/README.md) |
| Measured results, unsupported effects and future work | [Policy notes and experiment records](Research/PolicyNotes.md) · [Executor source catalog](Catalog/executor-sources.json) |
| Contribution rules and attribution | [Contributor guide](AGENTS.md) · [WindBot/YGOSharp license](LICENSE) · [YGO Agent upstream receipt](Research/ygo-agent/UPSTREAM.json) · [Arena upstream receipt](../Arena/UPSTREAM.json) |

SKYNET retains the WindBot/YGOSharp transport attribution. Third-party imports retain their own notices. The owner supplied the SKYNET branding. The bundled card databases and Lua snapshots have separate provenance. [Data origins](../DeckWorkshop/README.md#included-data-and-provenance)
