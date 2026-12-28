# Contributing a WindBot executor

An executor tells WindBot which legal move to make and how to answer the prompts that follow. If you found a bad move or a crash while playing, you can report it without writing code. [Choose an issue form](https://github.com/ElderLich/SKYNET/issues/new/choose)

## Prepare the deck

1. Create a branch from the latest `main`. If you use a fork, open your pull request against `ElderLich/SKYNET:main`.
2. For a new executor, start from the RDA template. For a fix, edit the existing executor and preserve its `Deck=` registration. Use the card script and a concrete duel position to decide what the bot should do. [Executor template](WindBot/Templates/RdaPlannerExecutor.cs.template) · [Authoring guide](WindBot/Guides/ExecutorAuthoring.md)
3. Keep deck logic in `WindBot/Game/AI/Decks/<Name>Executor.cs`. For example, `[Deck("MyDeck", "AI_MyDeck")]` pairs `Deck=MyDeck` with `WindBot/Decks/AI_MyDeck.ydk`. Keep checks in `WindBot/Tools/Executors/MyDeck/` and results in a fresh `Artifacts/MyDeck/<run>/` folder.
4. When the bot is ready for Solo, add it to the English roster and all ten translated rosters. Match the registration, difficulty or specialty flags, and menu order. Reference an installed dialog by its exact name in each locale. Put Standard entries before `# Rush Support Start` and Rush entries between that marker and `# Rush Support End`. [English roster](WindBot/BotWrapper/bot.conf) · [Translations](WindBot/BotWrapper/locales/) · [Solo publishing guide](WindBot/README.md#sync-the-mdpro4-solo-bots)

## Check your change locally

Run these commands from the repository root. On Linux, use `python3`. The build command compiles Debug and Release. [Build prerequisites](WindBot/README.md#build-and-check-on-windows-or-linux)

```sh
python WindBot/Tools/bot_tool.py build
python WindBot/Tools/test_bot_tool.py
python -m unittest discover -s WindBot/Tools/Sync
```

Then check that the compiled registration and every card in your deck load. This example uses The Crimson King. Substitute your registration and deck file, use `DeckWorkshop/Data/rush/cards.cdb` for Rush, and choose a fresh output directory for each run.

```sh
python WindBot/Tools/bot_tool.py check --configuration Release --suite runtime --registration TheCrimsonKing --deck WindBot/Decks/AI_TheCrimsonKing.ydk --database DeckWorkshop/Data/standard/cards.cdb --output Artifacts/TheCrimsonKing/contributor-check
```

For a gameplay change, also exercise the move or prompt you changed. A short account of the starting position, the offered choices and the bot's actual response gives reviewers something they can reproduce. [Deck-specific checks and examples](WindBot/Guides/DeckReference.md)

## Record each change

Make one commit per change, bug fix or feature. Give it a clear title and a
body explaining the change and its purpose. For a completed update, add one
concise bullet under the latest date in the root [changelog](CHANGELOG.md).
Describe what players or maintainers can do. Record completed tools, files and
features independently of any unfinished bot that uses them.

**Unfinished bot work** can use a subject such as `WIP: Check Umi opening hands`.
Keep its progress in the local run folder. Use this exception only for changes
confined to executor source, AI deck lists, deck-specific tools and the deck
reference. Check these commits with `python Tools/check_changelog.py --staged --bot-wip`.
When the bot change is complete, use a regular commit with one release note.

Imports and merges always need an entry. Link the source of each import and
keep one upstream revision per commit with the full SHA in a `WindBot-Upstream:`
trailer. Commit local follow-up fixes separately.

Run these checks with Git and Python from the repository root. The first checks
the staged entry. The second checks every commit on the branch since its base.

```sh
python Tools/check_changelog.py --staged
python Tools/check_changelog.py origin/main HEAD
```

CI checks the first-parent history of PR branches and pushes to main.
A deck-only `WIP:` branch can pass while its proposed merge lacks a release
note. If CI warns about this, add a bullet to the PR before using **Create a
merge commit**. **Rebase and merge** preserves the individual `WIP:` commits
without creating a merge commit.

## Open the pull request and follow its checks

Push your branch and open a PR to `main`. In the PR template, name the executor, explain the change players will see, and list the checks you ran. Link the issue if you are fixing a report. For an imported executor or deck list, credit the author and identify the source revision.

Open the PR's **Checks** tab for live progress. The workflow **Summary** links to the Windows builds and offline tests, Arena tests, legacy Mono builds, and macOS Solo dialog check. If one fails, open its log, fix the first failing step, and push to the same branch to start a fresh run. With GitHub CLI, run `gh pr checks --watch` from your PR branch to follow it in the terminal. [Validation runs](https://github.com/ElderLich/SKYNET/actions/workflows/test-build.yml)
