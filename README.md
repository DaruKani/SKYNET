# MDPro4 Duel AI

**WindBot** plays a chosen deck using its own C# executor. **SKYNET** experiments with a policy shared across decks. Use **Arena** to compare builds or explore a deck in **Deck Workshop**.

| What do you want to do? | Start here |
| --- | --- |
| See what changed and which WindBot updates landed | [Project changelog](CHANGELOG.md) · [WindBot import history](WindBot/AGENTS.md#review-windbot-updates) |
| Play against an existing bot | [Build WindBot and select a deck](WindBot/README.md#build-and-check-on-windows-or-linux) |
| Write or improve a deck executor | [Authoring guide](WindBot/Guides/ExecutorAuthoring.md) · [Starter prompt](WindBot/Guides/ExecutorAuthoring.md#copyable-starter-prompt) · [RDA template](WindBot/Templates/RdaPlannerExecutor.cs.template) |
| Understand the cards in a `.ydk` file | [Explore Deck Workshop](DeckWorkshop/README.md) |
| Collect training episodes or evaluate a candidate | [Run SKYNET](SKYNET/README.md#build-and-run) · [Training workflow](SKYNET/README.md#can-it-teach-itself) |
| Compare two bots or investigate a loss | [Set up Arena](Arena/README.md) · [Read WindBot duel traces](WindBot/Guides/ExecutorAuthoring.md#duel-traces) |

## First visit? Open the example deck

On Windows, install Node.js 24 and double-click [Skynet Arena.cmd](<Arena/Skynet Arena.cmd>). On first launch it installs dependencies and builds the dashboard. Open [Deck Workshop on localhost](http://127.0.0.1:3000/#workshop) and select **Explore the RDA deck**. Choose a card, then an effect in the center graph to see the Lua that implements it. The sample works offline once the dashboard and bundled data are installed. [Linux and manual setup](Arena/README.md#start)

[![Deck Workshop showing Power Vice Dragon in the Crimson King deck, its effect graph, and the card inspector](DeckWorkshop/Images/rda-workshop.png)](DeckWorkshop/README.md)

Workshop can analyze Standard and Rush decks. For Standard decks it can also export a single C# executor starter. The starter enters WindBot under a `Test` registration with its model disabled until you implement the card decisions. [Export and integrate a starter](DeckWorkshop/README.md#integrate-a-standard-starter)

## Build the bots

From the repository root, use a Visual Studio Developer PowerShell with the .NET Framework 4.8 targeting pack installed.

```powershell
msbuild WindBot/WindBot.sln /p:Configuration=Release /p:Platform="Any CPU"
msbuild SKYNET/Skynet.sln /p:Configuration=Release /p:Platform="Any CPU"
```

| Build output | Use it for |
| --- | --- |
| `WindBot/bin/Release/WindBot.exe` | Join a compatible duel host with a registered deck. [Run and check WindBot](WindBot/README.md) |
| `WindBot/BotWrapper/bin/Release/Bot.exe` | Launch a normal bot through the game's English roster. [Launcher layout](WindBot/README.md#botwrapper) |
| `SKYNET/bin/Release/SKYNET.exe` | Run the general policy or a frozen expert. [SKYNET options and examples](SKYNET/README.md) |

## From a build to a match

[Check the deck offline](WindBot/README.md#build-and-check-on-windows-or-linux), then [join a duel](WindBot/README.md#join-a-duel) with matching card data and scripts. To compare builds, configure both agents and a [dedicated Arena server](Arena/README.md#normal-windbot-setup). SKYNET training is opt-in.

## Where files belong

- [WindBot executors](WindBot/Game/AI/Decks/), [deck checks](WindBot/Tools/Executors/) and [Solo rosters](WindBot/BotWrapper/bot.conf) live together under `WindBot/`. [Card databases and Lua scripts](DeckWorkshop/README.md#included-data-and-provenance) live under `DeckWorkshop/`.
- Save local results in `Artifacts/<Deck>/<run>/` and session prompts in `Handoff/`. Arena keeps settings and history in `Arena/data/` by default.

## Following a pull request

Open **Checks** on a PR for job logs, test results and Windows packages. [Validation runs](https://github.com/ElderLich/SKYNET/actions/workflows/test-build.yml) · [Contributing](CONTRIBUTING.md) · [Workspace instructions](AGENTS.md)

WindBot and SKYNET retain the original WindBot/YGOSharp attribution. [License](LICENSE)
