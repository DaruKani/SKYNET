# SKYNET

<img src="Branding/skynet-logo.png" width="160" align="right" alt="SKYNET project logo">

SKYNET is an experimental duel bot. It scores legal moves offered by the server, reuses supported effects across decks and skips unfamiliar optional effects. Training is off by default.

[Choose a player](#choose-a-player) · [Install into MDPro4](#install-into-mdpro4) · [Training](#can-it-teach-itself) · [Compare in Arena](../Arena/README.md#configure-a-skynet-comparison) · [Workspace](../README.md)

## Build and run

Run all commands on this page from **`SKYNET/`**. Use Visual Studio Developer PowerShell with the .NET Framework 4.8 targeting pack. The Python tools require Python 3.11 or later.

```powershell
msbuild Skynet.sln /p:Configuration=Release /p:Platform="Any CPU"
.\bin\Release\SKYNET.exe --help
```

MSBuild puts the executable and its resources in **`SKYNET/bin/Release/`** even when you build from the workspace root. The help command works offline.

To play, open a room on a compatible duel host. This example uses the Vanguard deck and [bundled Standard database](../DeckWorkshop/README.md#included-data-and-provenance). Match the database and protocol version to the host.

```powershell
.\bin\Release\SKYNET.exe Agent=skynet "DeckFile=Decks/AI_Skynet.ydk" `
  "DbPath=../DeckWorkshop/Data/standard/cards.cdb" Host=127.0.0.1 Port=7911 `
  PolicyTraining=false Explain=true
```

Each process joins one room. Use `HostInfo` for the password, `Version` for the protocol and `Name` for your display name. `Explain=true` prints the general policy's ranked choices and reasons. [Runtime options](Program.cs)

## Choose a player

| Player | Deck to try | What to expect |
| --- | --- | --- |
| `Agent=skynet` | [Vanguard](Decks/AI_Skynet.ydk), [Swordsoul](Decks/AI_SkynetSwordsoul.ydk), [Chimera](Decks/AI_SkynetChimera.ydk) | One shared policy with reviewed staples, selected Swordsoul Synchro routes and Chimera Fusion routes. It reassesses available resources after interruptions. |
| `Agent=expert-oldschool` | [OldSchool](Decks/AI_ExpertOldSchool.ydk) | A small, frozen deck executor for integration comparisons. |
| `Agent=expert-swordsoul` | [Swordsoul–Tenyi](Decks/AI_ExpertSwordsoul.ydk) | A reviewed full-deck executor with its own action, selection and lifecycle logic. |

Change `DeckFile` with `Agent`. Both experts reject training and model overrides. To write your own deck executor, follow the [WindBot guide](../WindBot/Guides/ExecutorAuthoring.md). [Supported effects](Research/PolicyNotes.md#bootstrap-card-coverage) · [Expert review receipts](Catalog/expert-baselines.json)

## Can it teach itself?

The general policy can adjust **nine weights** that rank supported moves. New effects, material choices and prompt handling still need code and tests.

1. **Collect completed duels.** Start one process per room. Give each deck and opponent pairing a stable `PolicyGroup`. Use one source model and enough distinct groups for both training and holdout. Interrupted duels supply no training outcome.

   ```powershell
   .\bin\Release\SKYNET.exe "DbPath=../DeckWorkshop/Data/standard/cards.cdb" `
     "DeckFile=Decks/AI_Skynet.ydk" Host=127.0.0.1 Port=7911 `
     PolicyTraining=true PolicyData=Training PolicySeed=42 PolicyGroup=vanguard-vs-dragon
   ```

2. **Train a candidate offline.** The trainer checks the policy revision and source model, then excludes held-out groups. Choose a new filename on a drive that supports hard links.

   ```powershell
   python Tools/Skynet/train.py --episodes Training --output Models/local/candidate-001.json
   ```

3. **Play fresh, frozen matches.** Set `PolicyTraining=false`. Compare the original model with `PolicyModel=Models/local/candidate-001.json` across both seats using the same deck and opponents. Save the results in a CSV and summarize them.

   ```powershell
   python Tools/Skynet/evaluate.py ../Artifacts/SKYNET/evaluation/results.csv
   ```

Use columns `model,opponent,seed,seat,result,matchId`, seats `0` or `1`, and results `win`, `loss` or `draw`. If the duel core's seed is unknown, leave it empty and supply a unique `matchId`. `PolicySeed` controls the bot's own sampling. Promotion is manual. [Trainer](Tools/Skynet/train.py) · [Evaluator](Tools/Skynet/evaluate.py) · [Recorded comparisons](Research/PolicyNotes.md#recorded-arena-comparisons)

## Install into MDPro4

Use a Windows game build with the [SKYNET Solo adapter](Tools/Skynet/SoloSelector.Skynet.cs) already integrated. After building Release, select the game directory explicitly.

```powershell
.\Tools\Skynet\Install-MDPro4.ps1 -GameRoot 'D:/YourGame' -Configuration Release
```

The [installer](Tools/Skynet/Install-MDPro4.ps1) copies the runtime and a hash manifest into `Data/Skynet/`. In Solo, select **ocgcore → SKYNET** and choose the opponent's deck. The game uses its locale database and disables training.

## Verify a change

Run the Debug build as well as Release, then check the offline tools.

```powershell
msbuild Skynet.sln /p:Configuration=Debug /p:Platform="Any CPU"
python Tools/Skynet/test_learning.py
python Tools/Skynet/test_ygo_agent_inspection.py
python Tools/Skynet/test_ygo_agent_shadow.py
python Tools/Skynet/test_demonstrations.py
```

For a fixed-order smoke test, supply a compatible Windows server DLL, matching data and a new run directory. This checks duel completion. Use fresh shuffled matches for strength comparisons.

```powershell
python Tools/Skynet/native_smoke.py `
  --server 'D:/YourGame/Assets/Plugins/Windows/ygoserver.dll' `
  --data-root 'D:/YourGame/Data' --bot-exe bin/Release/SKYNET.exe `
  --deck Decks/AI_Skynet.ydk --opponent-deck Decks/AI_Skynet.ydk `
  --games 2 --output-dir ../Artifacts/SKYNET/smoke-01
```

## Source and research

| Area | Where to look |
| --- | --- |
| Legal offers, policy scores and prompt ownership | [Decision adapter](Game/SkynetDecisionAdapter.cs) · [Strategy](Game/AI/Strategy/) · [Experts](Game/AI/Experts/) |
| Demonstrations and observation encoding | [Shadow capture](Game/AI/Shadow/) · [Learning tools](Tools/Skynet/) · [Pinned YGO Agent research](Research/ygo-agent/README.md) |
| Measured results, unsupported effects and future work | [Policy notes and experiment records](Research/PolicyNotes.md) · [Executor source catalog](Catalog/executor-sources.json) |
| Contribution rules and attribution | [Contributor guide](AGENTS.md) · [WindBot/YGOSharp license](LICENSE) · [YGO Agent upstream receipt](Research/ygo-agent/UPSTREAM.json) · [Arena upstream receipt](../Arena/UPSTREAM.json) |

SKYNET retains the WindBot/YGOSharp transport attribution. Third-party imports retain their own notices. The owner supplied the SKYNET branding. The bundled card databases and Lua snapshots have separate provenance. [Data origins](../DeckWorkshop/README.md#included-data-and-provenance)
