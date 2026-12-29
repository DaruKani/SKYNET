# WindBot

[Workspace](../README.md) · [Deck reference](Guides/DeckReference.md) · [Write an executor](Guides/ExecutorAuthoring.md) · [Arena](../Arena/README.md)

WindBot joins a compatible MDPro4 or YGOPro duel room and plays the deck you select. The deck's C# executor chooses the plays. Look up a playable bot's `Deck=` name in the [Solo roster](BotWrapper/bot.conf).

## Build and check on Windows or Linux

Run the following commands from the **workspace root** with Python 3.8 or later. Use `python3` on Linux.

- **Windows** needs Visual Studio or Build Tools with .NET desktop build tools and the .NET Framework 4.8 targeting pack. The [launcher](Tools/bot_tool.py) locates MSBuild.
- **Linux** needs Mono development tools, a recent C# compiler, MSBuild or xbuild, [4.8 reference assemblies](https://www.mono-project.com/docs/about-mono/compatibility/) and `libsqlite3.so.0`. Keep `WindBot.exe.config` beside the binary for [SQLite mapping](https://www.mono-project.com/docs/advanced/pinvoke/dllmap/).

```powershell
python WindBot/Tools/bot_tool.py doctor --database DeckWorkshop/Data/standard/cards.cdb
python WindBot/Tools/bot_tool.py build --configuration Release
python WindBot/Tools/bot_tool.py check --configuration Release --database DeckWorkshop/Data/standard/cards.cdb --deck WindBot/Decks/AI_TheCrimsonKing.ydk --registration TheCrimsonKing --output Artifacts/TheCrimsonKing/first-check
```

The check runs offline. It verifies SQLite loading, the deck's cards and the compiled registration. See `Artifacts/TheCrimsonKing/first-check/report.json` and use a fresh output directory next time.

The [solution](WindBot.sln) builds `WindBot/bin/Release/WindBot.exe` and `WindBot/BotWrapper/bin/Release/Bot.exe`. Omit `--configuration` on `build` to compile Debug and Release. Both `check` and `run` default to Debug and accept `--bot-exe` for a saved build.

## Join a duel

### Windows room launcher

1. Host a room in MDPro4. For a local room, the launcher defaults to `127.0.0.1` and port `7911`.
2. With the [Windows build tools](#build-and-check-on-windows-or-linux) installed, double-click [Launch-Room.bat](Tools/Launch-Room.bat) to build and open the picker. For instant startup after building, open `WindBot/Tools/RoomLauncher/bin/Release/WindBotRoom.exe`. Run the batch file again after source or roster changes.
3. Choose **Standard** or **Rush** to match your room. Search by name or deck ID with **Ctrl+F**, filter by level, or star favorites. **Shuffle** picks from the filtered list. **Local** shows unfinished test decks outside Solo. The picker uses the English roster's fixed decks and the corresponding Deck Workshop database. It skips custom deck prompts.
4. Enter the host, port and optional password. Click **Join room** or press **Enter**. **In room** means the server acknowledged the join. Keep the launcher open during play. Use **Leave** to disconnect one bot. For a tag room, choose another bot and join again.

Each window runs one instance per deck and one format at a time. Disconnect all bots before switching formats. The room must accept the selected cards and protocol `0x1362`. WindBot shortens player names to fit the protocol. Passwords must fit 19 UTF-16 code units and stay in memory. Only favorite deck IDs are saved in `%LOCALAPPDATA%\WindBot\favorites.txt`.

The WPF project builds separately so the normal solution remains portable. To build without opening the window and test room joins from the **workspace root**, run the following in PowerShell. The test uses a loopback listener to check login, deck contents, ready requests and disconnects. It does not play a duel.

```powershell
.\WindBot\Tools\Launch-Room.bat --build-only
powershell.exe -STA -NoProfile -ExecutionPolicy RemoteSigned -File WindBot/Tools/RoomLauncher/Test-RoomLauncher.ps1
```

### Command line

Open a Standard room on a host with matching cards and scripts. Adjust the host and port below. Use `--version` for a different protocol version or `--host-info` for a room password.

```powershell
python WindBot/Tools/bot_tool.py run --configuration Release --database DeckWorkshop/Data/standard/cards.cdb --deck TheCrimsonKing --host 127.0.0.1 --port 7911
```

To switch decks, give `check --deck` a [`.ydk` path](Decks/) and `run --deck` the exact [registration name](Game/AI/Decks/). An unknown name can launch a random `Normal` executor in the standalone client. [Rush Duel setup](Guides/DeckReference.md#rush-duel) uses its own database, scripts and rules.

## Find a deck or write your own

| Goal | Start here |
| --- | --- |
| Find a deck's strategy, checks or match results | [Deck reference](Guides/DeckReference.md) · [Solo difficulty](Guides/DeckReference.md#solo-level-review) |
| Turn a list into a new bot | [Deck Workshop](../DeckWorkshop/README.md) · [RDA template](Templates/RdaPlannerExecutor.cs.template) · [Authoring guide and starter prompt](Guides/ExecutorAuthoring.md#copyable-starter-prompt) |
| Compare bots or inspect decisions | [Arena](../Arena/README.md) · [Executor testing](Guides/ExecutorAuthoring.md#test-correctness-before-comparing-strength) |
| Review upstream changes | [Import workflow](AGENTS.md#review-windbot-updates) · [Import receipt](executor-provenance.json) |

## Command-line options

Run `WindBot.exe` from its output directory so it can find decks and dialogs. Pass `Key=Value` arguments and quote the whole argument if it contains spaces.

| Option | Purpose |
| --- | --- |
| `Deck`, `Name`, `Dialog` | Choose an executor, nickname and dialog filename without `.json`. |
| `DeckFile`, `DeckCode` | Override the cards while keeping the executor. A [Deck Workshop code](../Arena/README.md#try-a-list-in-a-challenge) takes priority over a file. Invalid codes stop the launch. |
| `Host`, `Port`, `HostInfo`, `Version` | Set the duel server, port, room password and protocol version. |
| `DbPath`, `Config` | Supply an existing card database and an optional settings file. Command-line values take priority. |
| `GoFirst`, `Hand` | `GoFirst=True` chooses first when offered. False leaves the choice to the executor. `Hand` fixes scissors (1), rock (2) or paper (3). |
| `Seed` | Set a nonzero integer to seed the bot's random choices. Zero picks a fresh seed. The host and opponent use their own randomness. |
| `Debug`, `LogPath`, `Chat` | Enable diagnostics, append to a log or toggle chat. Build Debug for movement and result logs. See [decision capture](Guides/ExecutorAuthoring.md#duel-traces) for structured output. |

### Classic card effects

Leave `UsePreErrataEffects` off with the bundled scripts. Set `UsePreErrataEffects=True` only when the host runs historical effects. The switch changes decisions in supported classic decks. The host supplies the card effects, including Rescue Cat and Dark Strike Fighter for 2008 Cat Synchro, and Goyo Guardian and Brionac for 2009 Blackwing.

## Server mode

[Arena](../Arena/README.md#participant-modes) can manage WindBot or use a server you start yourself. From `WindBot/bin/Release`, supply a database that matches your duel host.

```powershell
.\WindBot.exe ServerMode=True ServerPort=2399 "DbPath=D:/YourGame/Data/locales/en-US/cards.cdb"
```

The launcher listens on `127.0.0.1` by default. For [remote Arena](../Arena/README.md#remote-roster-discovery), set `ServerBindAddress` to a local network IP and limit access to the intended clients.

### Discover bots

- Open `http://127.0.0.1:2399/bots.json` or `/bots` for the `Normal` registrations. The `windbots` array includes deck, dialog, name, format and, where rated, `aiLevel`. Rebuild and restart after changing the embedded English roster. `HEAD` checks availability.
- With a room open, visit `http://127.0.0.1:2399/runbot?name=WindBot&deck=TheCrimsonKing&host=127.0.0.1&port=7911` to request a client. Here the launcher listens on port 2399 and the duel room uses 7911. HTTP success confirms that the launcher accepted the request.

Both `GET /runbot` and `GET /` require `name`, `host` and `port`. Optional parameters include `deck`, `dialog`, `version`, `password`, `hand`, `chat`, `debug`, `gofirst` and `seed`. Use URL-encoded `deckcode` for a custom list. HTTP rejects `deckfile` and returns 404 for an unknown deck.

## Sync the MDPro4 Solo bots

From the workspace root, preview the changes to the sibling `MDPro4` and `MDPro4_Data` checkouts. Run the second command only when ready to update both, then verify the result.

```powershell
python WindBot/Tools/sync_mdpro4.py --dry-run
python WindBot/Tools/sync_mdpro4.py
python WindBot/Tools/sync_mdpro4.py --check
```

For other locations, add `--game-root "D:/path/to/MDPro4" --data-root "D:/path/to/MDPro4_Data"` to each command. `--check` returns 0 when current, 1 for pending changes or 2 on error.

The [sync script](Tools/sync_mdpro4.py) updates `Assets/Scripts/Windbot/` in the game and `Data/Windbot/` decks and dialogs plus `Data/locales/` rosters in both checkouts. It preserves Unity asset GUIDs, installation-specific entries and comments. See [packaging and roster checks](Guides/ExecutorAuthoring.md#register-and-package-the-whole-executor) before publishing a bot.

## BotWrapper

For the game's external launcher, place [`bot.conf`](BotWrapper/bot.conf) beside `Bot.exe`. Put `WindBot.exe`, its dependencies, configuration, decks and dialogs in a `WindBot/` subdirectory beside `Bot.exe`. The solution leaves these build outputs separate. [BotWrapper source](BotWrapper/) · [Dialog and roster provenance](resource-provenance.json)

## Validation and credits

[Build and gameplay checks](Guides/ExecutorAuthoring.md#test-correctness-before-comparing-strength) · [Contributor instructions](AGENTS.md) · [WindBot history](CHANGELOG.md)

The client uses [YGOSharp.Network](YGOSharp.Network/) for packet framing, [OCGWrapper](YGOSharp.OCGWrapper/) for card records and [shared enums](YGOSharp.OCGWrapper.Enums/) for protocol constants. See the [Mono.Data.Sqlite source notes](ThirdParty/Mono.Data.Sqlite/README.md) and [bundled SQLite hashes](ThirdParty/sqlite/README.md).

WindBot derives from the YGOPro/WindBot ecosystem and retains its original attribution. [License](LICENSE) · [YGOPro](https://github.com/Fluorohydride/ygopro) · [YGOSharp](https://github.com/IceYGO/ygosharp) · [SRVPro](https://github.com/mycard/srvpro) · [Upstream WindBot Arena](https://github.com/mercury233/windbot-arena) · [Original template generator](https://mercury233.me/windbot/gen.html)
