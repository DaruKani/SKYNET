# Skynet Arena

[Workspace](../README.md) · [WindBot](../WindBot/README.md) · [SKYNET](../SKYNET/README.md) · [Run API](API.md)

Arena saves experiment history and settings on your machine. Choose the task
you want to try after [starting the dashboard](#start).

| Task | What you need |
| --- | --- |
| [Explore a deck](#deck-workshop) | A `.ydk` or the built-in RDA sample |
| [Review decisions](#structured-duel-traces) | A local WindBot trace |
| [Test WindBot](#normal-windbot-setup) or [compare SKYNET](#configure-a-skynet-comparison) | Built agents, matching card data and a dedicated [arena-srvpro server](#dedicated-local-server-windows) |
| [Run Shaddoll against Lightsworn](#shaddoll-2025-one-click-challenge) | Windows, Release WindBot and a prepared server |

## Start

Use Node.js 24. On Windows, double-click **[Skynet Arena.cmd](Skynet%20Arena.cmd)**.
It installs missing dependencies, builds the dashboard and opens
[localhost](http://127.0.0.1:3000). Keep the console open and use **Ctrl+C** to stop it.

For a manual launch on Windows or Linux, run these commands from `Arena/`.
Repeat `npm ci` after changing Node versions or updating the lockfile.

```sh
npm ci
npm run build
npm start
```

To use another port in Windows PowerShell, run `.\Start-SkynetArena.ps1 -Build -Port 3137`.
If Windows reports `EPERM` on `better_sqlite3.node`, close Arena consoles using
this checkout, run `npm ci`, then restart. After an update, rebuild and restart
the backend before refreshing the page.

## Deck Workshop

Open [Deck Workshop](http://127.0.0.1:3000/#workshop). Import or paste a
`.ydk`, or select **Explore the RDA deck**. Pick a card to inspect effects,
Lua and related cards. Standard and Rush both support **Text report**.
You can do this without a bot or server.

Standard also supports tuning, challenges and **Generate starter**. The
starter uses the RDA template, registers as `Test` and starts with its model
disabled. [Implement and validate it](../DeckWorkshop/README.md#integrate-a-standard-starter)
before comparing it. The snapshot excludes Edison.

### Compare lists and opening hands

1. Analyze a Standard deck and open **Tune your deck**. Arena keeps a baseline
   and card roles in this tab until you reload or switch to Rush.
2. In Main, mark useful opening cards as **Starter** and unwanted draws as
   **Avoid**. Choose five or six draws to compare exact opening odds. The
   calculation samples only the Main Deck and ignores combos and opponent plays.
3. Adjust copies or search by name or ID. New copies prefer
   [verified Overframe printings](../DeckWorkshop/README.md#preferred-standard-printings).
   Printings share roles. **Changes only** shows gains and cuts by printing.
4. Save **Draft YDK** or choose **Apply and analyze** to refresh the scripts and
   challenge. Both omit custom comments and leave the original file alone.
   To compare a second file, apply or discard edits, then use **Edit deck**.
   **Set analyzed list as baseline** starts another comparison.

### Try a list in a challenge

Analyze a Standard list with 40–60 Main, up to 15 Extra and up to 15 Side cards.
Choose **Prepare challenge**, a compatible WindBot executor and opponents.
Only the challenger plays this list. Check the host's deck rules and whether
the executor supports the cards. SKYNET has no deck override.

**Play against this executor’s default deck** pairs the candidate with its
installed list, which may differ from the Workshop baseline. WindBot needs
`X-WindBot-DeckCode: 1` on `HEAD /bots.json`. Remote launches require confirmation
because server logs can retain the URL containing your list. Arena stores only
a digest and counts. Save the YDK or deck code if you want to repeat the run.

## Normal WindBot setup

1. Build a Release runtime. From the repository root in Developer PowerShell,
   use the commands below for the bundled Standard snapshot. Use a database
   that matches the scripts on your chosen duel server.

   ```powershell
   msbuild WindBot/WindBot.sln /t:Build /p:Configuration=Release /p:Platform="Any CPU"
   Copy-Item -LiteralPath DeckWorkshop/Data/standard/cards.cdb -Destination WindBot/bin/Release/cards.cdb
   ```

2. In **Settings → Agents**, select the candidate and baseline runtimes. A fresh
   installation points both at `WindBot/bin/Release` and the English
   `WindBot/BotWrapper/bot.conf` on ports 2399 and 2398. To compare versions,
   point the baseline at a separately preserved build. Each runtime needs its
   own decks, dependencies and dialogs.
3. In **Settings → SRVPro**, select a dedicated server and enter its duel port,
   management port and administrative credentials. You can also
   [prepare a dedicated server on Windows](#dedicated-local-server-windows).
4. Choose **Regression**, filter decks by name or executor, and select one.
   Set a small match count. Check the total next to **Start Regression**.
   **Match order & activity** shows launch order. Read
   [results and missing scores](#experiments-and-results) after settlement.

Local WindBot launches directly on Windows and uses Mono on Linux.
[WindBot build and runtime prerequisites](../WindBot/README.md#build-and-check-on-windows-or-linux)

### Remote roster discovery

Choose **Settings → Agents → Remote WindBot**. Enter the host, port and roster
URL, such as `http://127.0.0.1:2399/bots.json` for a server on the Arena host.
Save to fetch it. After upgrading WindBot, use **Refresh catalog** or replace
the pasted JSON. Use `bot.conf` for translated names and custom dialogs.

### Structured duel traces

Under **Settings → Agents → Local WindBot**, enable **Structured duel traces**,
enter an absolute directory below a drive root and start a run. WindBot writes
public observations under `<root>/<experiment>/<room>/<participant>/`.

On Windows, **[Duel Log Arena.bat](Duel%20Log%20Arena.bat)** builds Release,
starts or verifies a [prepared local server](#dedicated-local-server-windows)
and enables tracing for local WindBot participants. Choose the reported server
in Arena. Each launch defaults to a fresh `Artifacts/WindBot/traces-<timestamp>/`
folder. To group one deck's evidence, run from `Arena/` in Command Prompt.

```bat
"Duel Log Arena.bat" -TraceDirectory "%CD%\..\Artifacts\TheCrimsonKing\review-01"
```

Open [Duel review](http://127.0.0.1:3000/#traces) with one or two local
`.jsonl` or `.jsonl.gz` files. Choose Standard or Rush to resolve card names.
Filter by turn, prompt, source or card. **Card usage** finds opportunities
the bot passed. Unknown play order means observations were missing or conflicted.

Files stay in your browser. Each capture is limited to 16 MiB after decompression,
4,096 records and 1 MiB per row. The viewer expects `windbot-public-observation-v1`
and marks gaps in prompt coverage. Hidden cards remain masked.
[Trace format and analysis commands](../WindBot/Guides/ExecutorAuthoring.md#duel-traces)

### Shaddoll 2025 one-click challenge

On Windows, double-click **[Shaddoll 2025 Arena.cmd](Shaddoll%202025%20Arena.cmd)**.
It builds the workspace's normal WindBot Release, supplies the Standard database
if the runtime needs one, and runs Shaddoll's runtime and focused checks.
Receipts go to `Artifacts/Shaddoll2025/launcher-<timestamp>/` in the workspace.
Select this Release runtime and its English catalog as Arena's candidate.
The launcher verifies the dedicated server and starts one best-of-three match
against Lightsworn. Keep the Arena console open until settlement. Results
appear in the dashboard and SQLite.

Both specialized launchers require Python on PATH and a prepared local
runtime in `Arena/Artifacts/arena-server-v2`. To use another prepared runtime,
pass `-ServerRuntime "D:\path\to\runtime"`. Its manifest supplies both ports.
The launchers reuse a matching server profile or add one. They preserve other
server profiles, agent modes and baseline paths. The hidden server supervisor
has its own [stop procedure](#dedicated-local-server-windows).

```bat
"Shaddoll 2025 Arena.cmd" -GamesPerOpponent 3
"Shaddoll 2025 Arena.cmd" -OpponentDeck Lightsworn -SkipBuild -SkipChecks
"Shaddoll 2025 Arena.cmd" -PreflightOnly -SkipBuild -SkipChecks
```

Preflight performs setup and checks the selected server and roster without
creating a run. To select several opponents, use PowerShell. The English MDPro4
roster marks **Normal** entries `AI_LV3`. The runner accepts Standard opponents
at that level.

```powershell
.\Start-Shaddoll2025Arena.ps1 -OpponentDeck @('Lightsworn', 'SkyStriker')
```

## Configure a SKYNET comparison

1. Build `SKYNET/Skynet.sln` in Release. In **Settings → Agents**, select
   **SKYNET** for the candidate and enter its executable and matching database.
2. Create a profile with a unique matchup ID, display name (up to 17
   characters), absolute `.ydk` path, policy and optional frozen model.
3. Set the same matchup ID on the baseline. For a first run, use
   `SKYNET/Decks/AI_ExpertOldSchool.ydk` on both sides, candidate `skynet`,
   and baseline `expert-oldschool`. Another frozen baseline pairs
   `expert-swordsoul` with `SKYNET/Decks/AI_ExpertSwordsoul.ydk`.
4. Configure a dedicated SRVPro and start a small **Regression**. To examine
   general-policy choices, enable **Decision explanations** before the next run
   and open **Candidate output** or **Baseline output**.

Evaluation disables training and chat. Expert policies run their own decision
lifecycle and take no model. Explanations are bounded recent output for the
general policy. Restarting Arena clears this buffer. For research on the compact
Swordsoul route, freeze both binaries and decklists before a comparison.
[SKYNET policies, training and evaluation](../SKYNET/README.md)

## Participant modes

| Mode | What Arena runs | Where to configure the deck |
| --- | --- | --- |
| Local WindBot | An owned HTTP server for that runtime | The runtime's local English `bot.conf` |
| Remote WindBot | Calls a manually managed WindBot HTTP endpoint | Paste its `bot.conf` or supply its catalog URL |
| SKYNET | One owned `SKYNET.exe` per match participant | A native profile with explicit deck and policy paths |

Give two WindBot endpoints distinct addresses or ports. WindBot's HTTP server
defaults to `127.0.0.1`. For **Remote WindBot** on another machine, launch it
there with `ServerMode=true` and `ServerBindAddress=<private-interface-IP>`,
then enter that private address and service port in Arena. Restrict access to
the trusted network because WindBot accepts unauthenticated launch requests.
Structured trace destinations belong to local agents.

Native profiles share capacity by executable path (2–32, default 4). The
stricter active limit wins and the total cap is 32. Arena reserves all seats for
a room together. Its per-process deadline (10–3600 seconds, default 300)
includes queueing and the entire match.

## Experiments and results

| Experiment | Matchup and scoring |
| --- | --- |
| Regression | Candidate versus baseline on a shared deck or profile ID. Win rate divides candidate wins by total wins. |
| Challenge | One challenger versus selected opponents. Bulk selection skips itself. |
| Ranking | Repeatedly samples candidate deck pairs until stopped. |
| Tag smoke test | WindBot-only tag duels. Counts track launches and per-deck appearances. |

Search filters the list only. Selections persist across searches. Level
buttons and **All except LV1** use the whole Standard catalog. In Challenge,
**All except LV1 and challenger** skips the challenger too. Regression checks
exact WindBot names, then [known renames](../WindBot/Game/AI/DecksManager.cs).
SKYNET profile IDs must match exactly.

Select a run in **History** to review its scores or reuse
its setup. Each SRVPro instance runs one experiment at a time. Regression,
Challenge and Ranking count best-of-three matches from cumulative rankings.
Disconnects are reported separately. A generic duel host lacks the management
and ranking APIs Arena needs.

A **missing score** means an opponent or deck fell short of the requested
match count. Extra results elsewhere cannot offset it. Rerun that matchup
and exclude the partial result. [JSON exports and the run API](API.md#run-fields)
report `missingScores` for completed Regression and Challenge runs.

Freeze both builds and decks when comparing changes. Repeat under varied
conditions before drawing conclusions about playing strength.
[SKYNET evaluation inputs](../SKYNET/Catalog/expert-baselines.json)

## Dedicated local server (Windows)

Skip this section if you already have a compatible dedicated server.
The [Duel Log](#structured-duel-traces) and [Shaddoll](#shaddoll-2025-one-click-challenge)
launchers expect a staged runtime in `Arena/Artifacts/arena-server-v2`.

<details>
<summary>Prepare a local server with Python 3.12+, Node.js 24 and explicit MDPro4 inputs</summary>

Arena's explicit bootstrap uses pinned
[arena-srvpro](https://github.com/mercury233/arena-srvpro) commit
`af87d3a8c4269c105144a67221728aa25a747910` and its single locked `deepmerge`
dependency. The recorded source archive has this SHA-256 digest.

```text
c6779f6d7d226bae22fa27f4eb0b860d6d5a27a575b5d430baca158918e24d37
```

The staged runtime includes the upstream source and AGPL-3.0 license.
The bootstrap verifies the complete allowlisted runtime file set before patching
only listener addresses, the native host name and its parent-process guard.

From `Arena/`, use the Visual Studio 2022 C++ toolchain. Supply local source
and data paths. The `npm ci` step requires registry access or cached packages.

1. Export exact MDPro4 server/core commits and reuse dependency sources from an
   explicit previous Windows build candidate. The core must match the selected
   server's `mdpro4/build/windows-server.lock.json`. `build_arena_native.py`
   patches only the isolated copy's native listener from `INADDR_ANY` to
   `INADDR_LOOPBACK`, builds it and writes an input/build receipt.

   ```powershell
   python Tools/build_arena_native.py `
     --server-repository D:/YourSources/mdpro4-ygopro `
     --server-commit 9b65c3fc90a782742a92c3e9afa685aa0eb3feca `
     --core-repository D:/YourSources/mdpro4-ygopro-core `
     --core-commit 25eb27f6292ea407f615958fd5ff1d1db77066dc `
     --dependency-candidate D:/YourBuilds/windows-server-candidate `
     --work-dir Artifacts/arena-native `
     --msbuild 'C:/Program Files/Microsoft Visual Studio/2022/Community/MSBuild/Current/Bin/MSBuild.exe'
   ```

2. Build the owned `SKYNET_DUEL_HOST.exe` with explicit engine and data inputs.
   It accepts twelve native room arguments and lives for the room's lifetime.
   For a trusted installed MDPro4 `ygoserver.dll`, skip step 1 and pass that DLL
   to `-ServerLibrary`. The v3 host permits only IPv4 loopback through the DLL's
   Winsock bind import and redirects wildcard requests to `127.0.0.1`. Its
   receipt pairs the executable and DLL hashes.

   ```powershell
   ./Tools/Build-DuelHost.ps1 `
     -Destination Artifacts/arena-host `
     -ServerLibrary Artifacts/arena-native/source/bin/release/x64/ygoserver.dll `
     -Database D:/YourGame/Data/locales/en-US/cards.cdb `
     -ScriptsArchive D:/YourGame/Data/script.zip
   ```

3. Supply the exact upstream source checkout/archive, then stage a fresh ignored
   runtime. The example uses the source-build receipt. For an installed DLL,
   set `--native-library` to `Artifacts/arena-host/ygoserver.dll` and
   `--native-receipt` to `Artifacts/arena-host/host-receipt.json`. Rebuild an
   older v2 host to use its receipt for new staging.

   ```powershell
   python Tools/arena_server.py prepare `
     --source-root Artifacts/arena-srvpro-source --runtime-dir Artifacts/arena-server-v2 `
     --native-host Artifacts/arena-host/SKYNET_DUEL_HOST.exe `
     --native-library Artifacts/arena-native/source/bin/release/x64/ygoserver.dll `
     --native-receipt Artifacts/arena-native/arena-native-receipt.json `
     --database D:/YourGame/Data/locales/en-US/cards.cdb `
     --scripts D:/YourGame/Data/script.zip
   npm --prefix Artifacts/arena-server-v2 ci --ignore-scripts --no-audit --no-fund
   python Tools/arena_server.py serve `
     --runtime-dir Artifacts/arena-server-v2 --node D:/YourNode/node.exe --minutes 60
   ```

4. In Arena's SRVPro settings, enter host `127.0.0.1`, duel port `17911`,
   management port `17922`, username `skynet-local`, and the generated password
   from that runtime's `config/admin_user.json`. Set at most two concurrent rooms
   for the default four-bot process limit. Keep credentials and runtime files
   outside commits. The dashboard and duel supervisor are separate processes.

</details>

Existing workspace-root `Artifacts/` runtimes still work with explicit paths.
The bootstrap leaves previously staged runtimes in place.

The supervisor accepts authenticated Arena reboots, bounds its duration/restarts
and log size, and uses a private Windows job to retire its process tree on exit
or abrupt supervisor termination. An exclusive lease prevents duplicate owners.
Create `stop.request` inside the selected runtime to stop it. Remove that exact
file explicitly before a later restart. A stale lease after forced termination
requires checking that its recorded supervisor has exited before removing it.
There is no global service, firewall change or installed-game replacement.

This bootstrap enables shuffling and disables deck legality checks for unrestricted
research comparisons. It does not expose the core RNG seed. Record these settings
with results because they affect comparisons. Native hosts reject
`YGOPRO_EXPANSIONS` and `YGOPRO_EXTRA_SCRIPT` overrides so staged input hashes
remain meaningful.

## Local data and hosting

| Variable | Default | Use |
| --- | --- | --- |
| `SKYNET_ARENA_HOST` | `127.0.0.1` | Dashboard and API bind address |
| `SKYNET_ARENA_PORT` | `3000` | HTTP port |
| `SKYNET_ARENA_DATABASE` | `data/arena.sqlite` | SQLite path relative to Arena, or absolute |

The former `WINDBOT_ARENA_*` variables remain fallback aliases. Back up
`data/` to preserve settings and history. Migrations run on startup. The local
console has no built-in login. For shared hosting, use an authenticated reverse
proxy and enable unbuffered SSE. The PM2 example binds to localhost.

## Development

Run these from `Arena/`.

```sh
npm run dev
npm test
npm run build
python Tools/test_arena_process_owner.py
```

The tests cover scheduling with mocked SRVPro responses and check process
ownership with controlled children. A completed match on a compatible dedicated
host provides separate protocol evidence.

Arena derives from [WindBot Arena](https://github.com/mercury233/windbot-arena)
at commit `371e62de0b0b29a8f097f84293e9f8f0f15a7509`. The upstream package
declares MIT. The imported snapshot records its original file hashes.
[Import provenance](UPSTREAM.json) · [Contributor instructions](AGENTS.md)
