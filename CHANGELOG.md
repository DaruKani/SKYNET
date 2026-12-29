# MDPro4 Duel AI · Changelog

[Play a deck](WindBot/README.md) · [Explore cards](DeckWorkshop/README.md) · [Compare bots](Arena/README.md) · [Train SKYNET](SKYNET/README.md)

**[Latest changes](#latest-changes)** · [2026 highlights](#2026-highlights) · [Inherited WindBot releases](WindBot/CHANGELOG.md)

## Latest changes

### 29 December 2026

- **WindBot** · The [room launcher](WindBot/README.md#windows-room-launcher) has a teal and violet card icon for desktop shortcuts and the taskbar.
- **WindBot** · [Pick bots for a room on Windows](WindBot/README.md#windows-room-launcher), search by deck or level, save favorites and invite multiple bots to a tag room.
- **WindBot checks** · The [standard scenario suite](WindBot/Guides/DeckReference.md#run-the-checks) now tests GateGuardian Fusion materials and MillenniumEXOD life point costs, recovery and finishing plays.

### 28 December 2026

- **WindBot** · [Shaddoll 2025](WindBot/Guides/DeckReference.md#shaddoll-2025-executor) now respects the search deadline when both planner slots are busy, even if a slot opens just after the wait times out.
- **WindBot checks** · The [standard scenario suite](WindBot/Guides/DeckReference.md#run-the-checks) now checks PhantomKnights opening choices and responses to disruption.
- **WindBot** · [Pumpking](WindBot/Guides/DeckReference.md#pumpking) detaches Eldlich the Golden Lord first for Varudras. Stare of the Snake Hair now targets pending monster effects first, then monsters that have yet to activate on the field this turn.
- **Pull requests** · [Release note checks](CONTRIBUTING.md#record-each-change) now warn when a passing PR would fail on `main` if merged with a merge commit.
- **WindBot** · Merged [PR #14](https://github.com/ElderLich/SKYNET/pull/14) for ongoing work on SkyStriker2026 battle planning and response timing.

### 27 December 2026

- **WindBot checks** · The [scenario runner](WindBot/Tools/check_executor_scenarios.py) now runs the MagnetWarrior checks with the registered deck.
- **Blue-Eyes 2025** · [Recover after Kaibaman is negated](WindBot/Guides/DeckReference.md#blue-eyes_2025) with Sage, find Maiden through Deep-Eyes and keep True Light's target through a chain.
- **Dark Magician** · [Keep the Fusion route open](WindBot/Guides/DeckReference.md#darkmagician) before committing to Windwitch, recover with a face-down Apprentice and save Dragoon's negate when Gaze can evade Chains.
- **Arena** · [Regression](Arena/README.md#normal-windbot-setup) matches older rosters to Blue-Eyes 2025, Shaddoll 2025, DarkTimeWizard and Kairyu-Shin.
- **Solo** · Keep spaces in the 2025 display names and use the registered deck IDs for [WindBot](WindBot/Guides/DeckReference.md#shaddoll_2025).
- **Umi Control** · Use [`Kairyu-Shin`](WindBot/Guides/DeckReference.md#kairyu-shin) to launch this deck. Existing `Deck=Umi` commands still work.
- **Dark Time Wizard** · Launch [`DarkTimeWizard`](WindBot/Guides/DeckReference.md#darktimewizard-review-hold) with `Deck=DarkTimeWizard` or `Deck=TimeWizard`. It remains outside Solo.
- **Shaddoll 2025** · Launch [`Shaddoll_2025`](WindBot/Guides/DeckReference.md#shaddoll_2025) in WindBot. Existing `Deck=Shaddoll2025` commands still work.
- **Blue-Eyes 2025** · Launch [`Blue-Eyes_2025`](WindBot/Guides/DeckReference.md#blue-eyes_2025) in WindBot. Existing `Deck=BE2025` commands still work.
- **Arena** · Run Shaddoll matches in [Challenge mode](Arena/README.md#challenge-other-decks). The separate Shaddoll launcher has been retired.
- **Arena** · [Set up a comparison](Arena/README.md#normal-windbot-setup), filter decks without losing selections and preview the match count. All four modes fit on mobile.
- **Duel review** · Filtered exports include actual play order. [Results and history](Arena/README.md#experiments-and-results) flag missing scores per opponent.
- **Deck Workshop** · Read larger card and script labels. [Export a starter](DeckWorkshop/README.md#integrate-a-standard-starter) with deck-specific checks and instructions for all Solo languages.
- **WindBot** · [Build and launch a deck](WindBot/README.md) or go straight to the [RDA authoring guide](WindBot/Guides/ExecutorAuthoring.md) for prompts, traces and diagnostics.
- **Local runs** · Find checks and receipts under `Artifacts/<Deck>/`, shared suites in `Artifacts/Batches/` and [SKYNET packages](SKYNET/README.md#build-and-run) in `Artifacts/SKYNET/`. Successful opening checks discard identical server copies of card data.
- **Contributors** · Keep working prompts in `Handoff/` and [announce bot changes on completion](CONTRIBUTING.md#record-each-change). The expandable history below keeps earlier fixes and individual import links available.

**[21 more Solo opponents](WindBot/CHANGELOG.md#december-2026-solo-deck-guide)** · [16 launch aliases](WindBot/AGENTS.md#executor-names-across-imports) · [Refreshed card library](DeckWorkshop/README.md#included-data-and-provenance)

Try Cat Synchro with Rescue Cat, bring out Amazoness Augusta, or take the rebuilt Blackwing deck for a spin. All eleven menus include the new opponents. Level VIII, Time Thief and Zexal Weapons have moved up to level 3.

<details>
<summary>Earlier changes on 27 December · Solo, tools, clients and deck fixes</summary>

- **Solo** · Add an Expert draft for LV5, promote eight opponents across all 11 languages and document the results behind each change.
- **Arena** · Show the same Solo difficulty in local and remote catalogs, including rated Rush decks.
- **WindBot tools** · [Run the offline prompt suites](WindBot/Guides/DeckReference.md#run-the-checks) in Debug or Release. Inspect native opening milestones and updated Arena results separately.
- **Exosister** · Consider ZEUS after battle when the reset helps more than keeping the existing field.
- **Arena** · [Compare ten existing bots](WindBot/Guides/DeckReference.md#existing-bot-comparisons-in-arena) across 176 matches per side, including the Shaddoll decline and the two opponent breakdowns.
- **WindBot tools** · The grouped card audit checks duplicate printings and decks without Spells.
- **WindBot** · Look up cards by section in the revised executors. The [card ID check](WindBot/Tools/check_card_ids.py) checks English names, deck membership and Overframe printings.
- **Elfnote** · Preserve materials for paired Synchro threats.
- **Chaos Ritual** · Improve opening swaps.
- **Diagnostics** · Redirected logs preserve the different star symbols in Yummy card names.
- **Odion** · Mark can prepare a second Set and search legal back row cards. Verdict recognizes Treasures and Garura can draw from the graveyard.
- **Exosister** · Five checked openings reach Magnifica with Betrayal and Returnia. Three retain Karmael alongside it.
- **Arena** · Regression can compare Yummy with Neko and other renamed WindBot decks across builds.
- **WindBot tools** · [Audit a deck](WindBot/Guides/ExecutorAuthoring.md#audit-executor-registrations-offline) for card-specific and inherited decisions, including alternate artwork.
- **Compatibility** · The former Neko launch name and MDPro4 migration remain supported.
- **WindBot** · Share Fiendsmith continuation logic between hybrid strategies.
- **Upstream** · The [WindBot receipt](WindBot/executor-provenance.json) records 49 ports and 11 skips through `9be8d61`, including three reconsidered changes.
- **Deck Workshop** · Tune copies, measure opening-hand odds against a baseline and challenge the original list with the same executor.
- **WindBot** · New deck planners share checks for offered materials, prompt bounds and visible threats.
- **Card art** · Look up [103 preferred Overframe IDs](DeckWorkshop/README.md#preferred-standard-printings) by base card number.
- **[Duel review](Arena/README.md#structured-duel-traces)** · Compare two recordings, inspect offered actions and export selected decisions locally. [WindBot 6702f8e](https://github.com/IceYGO/windbot/commit/6702f8e53de94c16cb3837b9812512ace9ad12da)
- **Duel client** · A Side Deck size error now reports a deck issue instead of naming a card.
- **Dragon Knight** · A face-down card with cached stats no longer gets picked as a visible threat. Debug logs hide its identity.
- **Duel client** · If the host requires an undo, the bot now returns an offered card and keeps its next planned selection.
- **The Crimson King** · Both printings of Quetzacoatl now match the planned revival without confusing it with the negate.
- **Shaddoll** · A missing database, deck or executable during evidence collection now fails the check.
- **Rush** · Alternate Yamiruler keeps its Trap Hole protection, and different Monster Reborn printings count together.
- **Witchcraft 2026** · The planner sees both alternate-art Link Monsters and can still turn I:P into the offered S:P.
- **Mikanko** · Run the [post-Storm scenario](WindBot/Guides/DeckReference.md#mikanko-executor) with the bundled deck using `--synthetic-storm`.
- **Solo** · The new opponents use familiar card names in the German, Spanish, Italian, Portuguese and both Chinese menus.
- **Documentation** · The SQLite source notes render with their original line spacing.
- **Shaddoll** · Check when to save the last Flip monster, when to summon Winda and when a negate has a live target.
- **[PR #11](https://github.com/ElderLich/SKYNET/pull/11)** · Improve Shaddoll openings, Winda control and recovery.
- **[PR #10](https://github.com/ElderLich/SKYNET/pull/10)** · Give Toon recovery lines and battle finishes after a missed FTK.
- **[PR #9](https://github.com/ElderLich/SKYNET/pull/9)** · Use Witchcrafter protection and graveyard resources in 2026 lines.
- **[PR #8](https://github.com/ElderLich/SKYNET/pull/8)** · Plan Mikanko continuations around Cyber Slash.
- **Bakura** · [Destiny Board](WindBot/Guides/DeckReference.md#bakura--destiny-board) now plays the released Ruler of Demise (`90249148`) directly from Standard data.
- **Workshop** · Explore 15,250 Standard cards and 4,264 Rush cards with [refreshed scripts and relationships](DeckWorkshop/README.md#included-data-and-provenance).
- **Solo** · Choose Chaos, HERO Beat, Monarch and Cyberse by name. [Older launch commands](WindBot/AGENTS.md#executor-names-across-imports) still work.

</details>

<details>
<summary>WindBot imports · Open the individual changes and source commits</summary>

<!-- WindBot imports -->
- [f4b11a5](https://github.com/IceYGO/windbot/commit/f4b11a57fb124a5384839d65f99fffbdb8c4fb49) · [Try a Standard list in Arena](Arena/README.md#try-a-list-in-a-challenge) without replacing the installed deck.
- [be31ca0](https://github.com/IceYGO/windbot/commit/be31ca0d56582f41c1144804dc470664c8d3a6ff) · Load a remote server’s [available bots](Arena/README.md#remote-roster-discovery) from `/bots.json` in Arena.
- [0206175](https://github.com/IceYGO/windbot/commit/0206175923e34c444f0798d90a3de2c07e801ed8) · Identify the Winter Raven cards in all eleven Ashtra menu descriptions.
- [9be8d61](https://github.com/IceYGO/windbot/commit/9be8d61ec5bed6f69b6cfd6325c45f16caef5ce4) · Find the new opponents and the level changes in the [December deck guide](WindBot/CHANGELOG.md#december-2026-solo-deck-guide).
- [de58768](https://github.com/IceYGO/windbot/commit/de58768030f5c4d895b645fd6ea240c09c2b8b45) · [Classic card effects](WindBot/README.md#classic-card-effects) for Rescue Cat, Dark Strike Fighter, Goyo Guardian and Brionac.
- [b67791d](https://github.com/IceYGO/windbot/commit/b67791dc6907a015cca7894f624903e65035bb33) · Add Cat Synchro and its Rescue Cat lines.
- [bbd328b](https://github.com/IceYGO/windbot/commit/bbd328bf460e6828949896cc34cecce85b472724) · Refresh Debris Plant and move three Xyz and Synchro bots to level 3.
- [a7fdc98](https://github.com/IceYGO/windbot/commit/a7fdc98c5a3e8558505abad4eb250385a479d030) · Add Dragon Ruler, Inzektor and Legendary Six Samurai.
- [0fc60dc](https://github.com/IceYGO/windbot/commit/0fc60dcbd59bc0063e7b0038bce39b394b65fbab) · Add Classic Good Stuff, Advanced Ritual Art and Zombie Swarm.
- [46d7157](https://github.com/IceYGO/windbot/commit/46d7157b410fe1f837c8d9914cfe902b623c3c2a) · Seed independent bot workers with system randomness.
- [4440504](https://github.com/IceYGO/windbot/commit/444050497e72df91b46ffc71a1144f19290faa46) · Separate artwork IDs, current names and original rule names.
- [770bebf](https://github.com/IceYGO/windbot/commit/770bebfdc988c2bc1f468010435b2c1607cb5aab) · Keep a discard for Lubellion when choosing Albaz materials.
- [d0b214f](https://github.com/IceYGO/windbot/commit/d0b214fbc4768ef19696bda7ee0356b7abc83108) · Improve Dragon Knight draws and classic deck responses.
- [f5723a3](https://github.com/IceYGO/windbot/commit/f5723a35cf5cfc8ac9d216544c7ca059886a9ef6) · Fall back to printed types when live card data is missing.
- [e4a72fe](https://github.com/IceYGO/windbot/commit/e4a72feb89a2bee064c2d8f3443e6cbd7e84f18c) · Add Amazoness and its Fusion routes to Solo.
- [d3d7184](https://github.com/IceYGO/windbot/commit/d3d71845ac1267b2dddccdf294d39b627e2c70dc) · Use the actual effect source in later selection callbacks.
- [9975d77](https://github.com/IceYGO/windbot/commit/9975d77b4ae1ff087ad21f9032da5d0b6dfae7c2) · Refine Crackdown timing and Link removal priorities.
- [1ce3cc8](https://github.com/IceYGO/windbot/commit/1ce3cc8d8a591af8853db7c3ef2ce67dac5f97cd) · Allow a repeatable random seed for standalone bot choices.
- [36ef576](https://github.com/IceYGO/windbot/commit/36ef5769e84201c883a486563be809e009b4f276) · Support GoFirst for standalone and HTTP launches.
- [c11d08b](https://github.com/IceYGO/windbot/commit/c11d08b55be99dcccd20a2e460c193c863f8571f) · Choose first by default and honor deck-specific opening choices.
- [8c432e4](https://github.com/IceYGO/windbot/commit/8c432e437f75056f543b9b447ece0e04d740279b) · Order fallback selections by hint and card location.
- [1f77b51](https://github.com/IceYGO/windbot/commit/1f77b51eedb62b2d12340e64e8981fd93ded780f) · Clarify WindBot chain timing and activation checks.
- [082e259](https://github.com/IceYGO/windbot/commit/082e259c40c1534fcda4c1bfafe3bd6dcd184422) · Align Solo rule compatibility for the updated deck lists.
- [55cb8f4](https://github.com/IceYGO/windbot/commit/55cb8f4cb6de62bbb7be7307df16078c736f04be) · Add Agents, Six Samurai and five more classic opponents.
- [a4a6a9b](https://github.com/IceYGO/windbot/commit/a4a6a9b7d00e10ecd42ba03577a499e010e5fbf3) · Open six rebuilt decks for Solo and refresh Cyberse and Mathmech.
- [8f850e2](https://github.com/IceYGO/windbot/commit/8f850e2a0c3151fbc43f2b7f9ba6be8d4a898117) · Reserve deck space for Lightsworn mills and revise classic plays.
- [673e1d9](https://github.com/IceYGO/windbot/commit/673e1d92dfefa78cea7544bb901c95d2728f0df1) · Respect Mudragon and Barrier protection on opposing boards.
- [b292a3c](https://github.com/IceYGO/windbot/commit/b292a3c01a792bd76d33cf5de73d12d0b1a1b3be) · Track Salamangreat restrictions and refine material selection.
- [e44ee4e](https://github.com/IceYGO/windbot/commit/e44ee4eb2b475a446d905749c8c5be7ba2f85f5b) · Account for freed zones when summoning from the Extra Deck.
- [6c17d36](https://github.com/IceYGO/windbot/commit/6c17d362cebbfc2af2ed332891f959738400c23d) · Compare current card names when choosing materials.
- [29f3304](https://github.com/IceYGO/windbot/commit/29f33044ba8635926eaa5fc0e3959b305750d0b4) · Restore missing handlers and share Knightmare and Borreload plays.
- [0c56a15](https://github.com/IceYGO/windbot/commit/0c56a15f3590af7f381d633ffde55ea89336ea11) · Avoid protected targets in shared removal and Lightsworn plays.
- [88021f1](https://github.com/IceYGO/windbot/commit/88021f12a73a95d86f0135aa9695499a0c64b49d) · Replan attacks after a battle replay changes the defenders.
- [a79e8cb](https://github.com/IceYGO/windbot/commit/a79e8cb2367b041491d79e86b03fd87f7bbdd9a3) · Share Forbidden Lance and Monster Reborn decisions.
- [3a1084d](https://github.com/IceYGO/windbot/commit/3a1084d22df4132210dc168d7bcf2efdb03c562b) · Improve Rank V targeting and classic Solo plays.
- [5d764a2](https://github.com/IceYGO/windbot/commit/5d764a26e65860fdceddfa10fd6e481cb891e581) · Refine Book of Moon, Torrential Tribute and Dark Hole timing.
- [19fd9a3](https://github.com/IceYGO/windbot/commit/19fd9a3549bbfae040eca93926d3c196a4a421a7) · Recognize targeting protection from other cards on the field.
- [cf3983d](https://github.com/IceYGO/windbot/commit/cf3983dfb90b5dd823df97de1e8ae00474276986) · Preserve activation indexes in both action menus.
- [75c37c2](https://github.com/IceYGO/windbot/commit/75c37c24cdb77f784d061405ac72901863c951a5) · Document the bundled SQLite sources and YGOSharp boundaries.
- [afba8fe](https://github.com/IceYGO/windbot/commit/afba8fe1b90f10c01fd020c052d850351c3e31a5) · Exit promptly when WindBot cannot find its card database.
- [804a012](https://github.com/IceYGO/windbot/commit/804a012fa976a4729ae9abbc7ea021b9a4af819f) · Open quoted database paths without creating missing files.
- [628c6b1](https://github.com/IceYGO/windbot/commit/628c6b148f8e7853b912b51ec4f98d4981c2effe) · Isolate standalone bot randomness by worker thread.
- [5e952a2](https://github.com/IceYGO/windbot/commit/5e952a200e64f95a2b465fc6d7fab282d4c53da2) · Move Ashtra and Labrynth to Solo level 5.
- [9a321ac](https://github.com/IceYGO/windbot/commit/9a321ac73d767f1915ca93bd632cbb0b0a0dce86) · Give Ashtra its Winter Raven opening and recovery lines.
- [8ccba1f](https://github.com/IceYGO/windbot/commit/8ccba1f34f49fd719becab61ec1251fa2b2adff7) · Allow a finishable selection to end before the first pick.
- [84e33f8](https://github.com/IceYGO/windbot/commit/84e33f8db5072d9c4cfd12facf97da945643365d) · Separate Dragon Knight decisions from the older Magician bot.
- [a3f0d72](https://github.com/IceYGO/windbot/commit/a3f0d726b96cffbf1ae43030a10912ff04baff36) · Bring the merged Dark Magician list to Dragon Knight.
- [83134f5](https://github.com/IceYGO/windbot/commit/83134f5fd78de82b8a6a37ae4758b367fdd8450c) · Complete Ashtra’s Lilith package from the merged list.

</details>

## 2026 highlights

### December · More matchups

- **Solo** · Mikanko replans attack targets when the field changes. The experimental Toon FTK bot joins the Classic group. [Mikanko](https://github.com/ElderLich/SKYNET/pull/6) · [Toon](https://github.com/ElderLich/SKYNET/pull/7)
- **WindBot** · Witchcraft finds its best pair without sorting every candidate. The Crimson King launcher supports Unity 6.7 and the sync tool finds the renamed game checkout. [December maintenance](https://github.com/ElderLich/SKYNET/compare/1a0af5c2...af05bf32)

### November · From a deck list to a live duel

| Date | What changed |
| --- | --- |
| 26 Nov | **Solo** gained eleven coordinated menus, translated Rush decks, a safe sync path for game assets and a dedicated Rush section. Dark Magician the Dragon Knight took its current name. Raise Moon stayed available for explicit testing. [Solo sync](WindBot/README.md#sync-the-mdpro4-solo-bots) |
| 26 Nov | **Arena** gained duel traces and a Shaddoll challenge. Rush decisions now use public battle information. Pull requests gained build summaries, packages and issue forms. [Duel traces](WindBot/Guides/ExecutorAuthoring.md#duel-traces) |
| 15–26 Nov | **Community decks** brought Witchcraft 2026, Sky Striker 2026, Blue-Eyes improvements and Shaddoll 2025. [Deck notes and checks](WindBot/Guides/DeckReference.md) |
| 2–3 Nov | **Deck Workshop** made Standard and Rush card text and Lua available offline. A Standard deck can become a C# starter. Bakura brought Destiny Board to Solo. [Open the example](README.md#first-visit-open-the-example-deck) |
| 2 Nov | **WindBot** returned alongside SKYNET and Arena as a separate client. The Crimson King set the planner pattern. Dark Magician, Raise Moon, Metalmorph and Odion joined the collection, followed by Voiceless route and recovery work. [Workspace split](https://github.com/ElderLich/SKYNET/commit/e8f1121d) · [First imports](https://github.com/ElderLich/SKYNET/commit/4e4e7748) |

### October · First experiments

- **20 Oct · SKYNET** began as Asterion. The project introduced a policy for legal choices, opt-in episode capture, offline learning and frozen evaluation. [First commit](https://github.com/ElderLich/SKYNET/commit/a221624a) · [Learning workflow](SKYNET/README.md#can-it-teach-itself)
- **20 Oct · Arena** added native matches, deck profiles, decision explanations and comparison runs. Old School, Swordsoul Tenyi and Chimera supplied early test cases. [Policy notes](SKYNET/Research/PolicyNotes.md) · [October history](https://github.com/ElderLich/SKYNET/compare/a221624a...57abaf7f)

The highlights summarize the repository before per-commit entries began. The [original WindBot changelog](WindBot/CHANGELOG.md) covers the inherited client through Elfnote. Upstream links on newer entries identify the exact source of each port.
