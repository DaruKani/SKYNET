# Deck Workshop

[Workspace](../README.md) · [Arena setup](../Arena/README.md#start) · [WindBot authoring](../WindBot/Guides/ExecutorAuthoring.md)

Inspect a `.ydk` in Arena, follow card effects into the Lua scripts and download a text report. Both **Standard** and **Rush** work offline after setup. Standard also supports deck editing, opening-hand comparisons and C# starter generation. Playing a challenge needs a compatible duel host.

## Open the workshop

With Node.js 24 on Windows, double-click [Skynet Arena.cmd](<../Arena/Skynet Arena.cmd>). For a manual launch on Windows or Linux, start in the **workspace root**.

```sh
cd Arena
npm ci
npm run build
npm start
```

Open [Deck Workshop](http://127.0.0.1:3000/#workshop).

1. Choose **Explore the RDA deck** to load The Crimson King. For your own list, select Standard or Rush, drop or paste the `.ydk` and choose **Analyze deck**.
2. Select a card. In **Effect map**, open an effect or callback to compare the numbered Lua with the printed text and database prompts.
3. **Lua references** shows literal card IDs. **Related cards** shows up to 24 static matches, prioritizing deck members, named IDs and archetypes. **Text report** saves text and Lua for the whole deck.

![Power Vice Dragon in the Crimson King deck, with Lua callbacks and card details](Images/rda-workshop.png)

For Standard, [compare lists and opening hands](../Arena/README.md#compare-lists-and-opening-hands) or [prepare a challenge](../Arena/README.md#try-a-list-in-a-challenge). The original file stays unchanged.

## Integrate a Standard starter

Enter a unique executor name and select **Generate starter**. The [RDA template](../WindBot/Templates/RdaPlannerExecutor.cs.template) produces a `Test` registration with its model disabled. Finish the decisions and prompts before publishing the bot.

| Download | Destination |
| --- | --- |
| `<Name>Executor.cs` | `WindBot/Game/AI/Decks/` |
| `.ydk` | `WindBot/Decks/`, using the exported filename |
| Manifest, report and instructions | `Artifacts/<Name>/<run>/` for the registered deck |

The [WindBot project](../WindBot/WindBot.csproj) includes `*Executor.cs` and deck lists automatically. Keep reusable tests and launchers in `WindBot/Tools/Executors/<Name>/`. Follow [registration and packaging](../WindBot/Guides/ExecutorAuthoring.md#register-and-package-the-whole-executor), then [build and check](../WindBot/README.md#build-and-check-on-windows-or-linux) with your deck file, registration and a fresh output directory. That check covers SQLite, card IDs and registration. [Test the actual plays](../WindBot/Guides/ExecutorAuthoring.md#test-correctness-before-comparing-strength) with matching server scripts.

## Limits and validation

The analyzer reads Lua without executing it. Dynamic helpers, cloned effects, branches and prompt order can be incomplete. Related cards are leads to investigate. The analysis cannot verify combos, banlist legality or playing strength. Rush executor generation is disabled.

Limit each deck to 32 KiB and 200 card copies. The analyzer reads up to 256 KiB per script and 4 MiB of Lua in total. Check the analysis notes for missing cards, ambiguous scripts, alias fallback and source limits.

## Included data and provenance

| Local snapshot | Cards | Lua files including helpers | Source files under `Data/` |
| --- | ---: | ---: | --- |
| `Data/standard/` | 15,250 | 13,719 | `locales/en-US/cards.cdb`, `script.zip` |
| `Data/rush/` | 4,264 | 3,972 | `locales/en-US/rush_cards.cdb`, `rush_scripts.zip` |

Both snapshots come from [MDPro4_Data at `2f7690a3`](https://github.com/ElderLich/MDPro4_Data/commit/2f7690a3f5417f5d2c90056e6f1ed33eb6a66ad7) on 2026-12-27. Each contains a tracked `cards.cdb`, extracted `scripts/` and original archive metadata and licenses. Edison is excluded. The [provenance receipt](data-provenance.json) records the source files, hashes and historical Deck Compiler references. Keep the original file bytes and attribution.

### Prepare Standard data for the duel host

Run the remaining commands from the **workspace root** with Python 3.9 or later. Use `python3` on Linux. Choose a new output directory for each run.

```sh
python DeckWorkshop/prepare_runtime.py --output Artifacts/DeckWorkshop/standard-01
python -m unittest discover -s DeckWorkshop -p test_prepare_runtime.py -v
```

Point WindBot at the exported `locales/en-US/cards.cdb`. Give the host the same database and `script.zip`. The exporter writes `data-receipt.json` and leaves the installed game alone. SQLite backup and ZIP packaging can change file hashes, so compare rows and archive contents when checking an export.

### Verify or refresh the snapshots

Verify the tracked files offline with the bundled receipt.

```sh
python DeckWorkshop/import_data.py verify
```

For a refresh, import the selected data into a separate directory for review.

```sh
python DeckWorkshop/import_data.py import --data-root 'D:/YourGame/Data' --output Artifacts/DeckWorkshop/refresh-01
python DeckWorkshop/import_data.py verify --output Artifacts/DeckWorkshop/refresh-01
```

Compare files and provenance before replacing snapshots. Record the verified source commit in `sourceRevision`. Keep `compilerReference` if the original inputs are unavailable, or use `--compiler-root` to refresh their hashes. Recheck [preferred printings](#preferred-standard-printings), [rebuild the indexes](#relatedcards-integration) and restart Arena.

## Preferred Standard printings

[overframes.json](overframes.json) maps 103 base IDs to preferred printings from `MDPro4_Data/Data/CID_Data/Overframe_Art.json` at the revision above. Prefer those IDs in new or revised decks. Compare the underlying card in the executor and preserve the host's raw ID in protocol messages. Never guess a printing by adding one to a card number.

On refresh, verify that each printing returns its base ID from `SELECT alias FROM datas WHERE id = ?` in the Standard database and passes [NamedCard.IsAltartAlias](../WindBot/YGOSharp.OCGWrapper/NamedCard.cs). Art availability depends on the client installation.

## RelatedCards integration

[The imported parser](RelatedCards/provenance.json) builds static indexes for Standard and Rush. Use the wrapper below to rebuild both tracked `Relations/*.json.gz` files after refreshing the snapshots. It supplies explicit paths and shared constants for Rush without executing Lua.

```sh
python DeckWorkshop/build_relations.py
python -m unittest discover -s DeckWorkshop/RelatedCards/tests -v
```
