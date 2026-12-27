# MDPro4 Duel AI · Changelog

[Play a deck](WindBot/README.md) · [Explore cards](DeckWorkshop/README.md) · [Compare bots](Arena/README.md) · [Train SKYNET](SKYNET/README.md)

**[Latest changes](#latest-changes)** · [2026 highlights](#2026-highlights) · [Inherited WindBot releases](WindBot/CHANGELOG.md)

## Latest changes

### 27 December 2026

- Added an emergency [Gem-Knight](WindBot/Guides/DeckReference.md#gemknight) set when no engine play remains and visible attackers threaten lethal.

- Taught [BE2025](WindBot/Guides/DeckReference.md#be2025) to separate True Light activation from its effect, check Necrovalley and reselect lethal targets.

- Added [Clown Crew](WindBot/Guides/DeckReference.md#clowncrew) planning for Ritual costs, draw locks and the Malabarisme recovery line.

- Added [DoomZ](WindBot/Guides/DeckReference.md#doomz) planning for Pendulum zones, equipped monsters and the second Varudras cost, with ordered opening checks.

- Added [Springans](WindBot/Guides/DeckReference.md#springans) material planning and prompt checks for changing Tally-ho costs.

- Added [Invoked](WindBot/Guides/DeckReference.md#invoked) planning for Fusion materials, Aleister battle targets and an emergency set.

- Added [Tachyon](WindBot/Guides/DeckReference.md#tachyon) Rank 8 planning and checks for combined direct damage and emergency sets.

- Added [Ogdoadic](WindBot/Guides/DeckReference.md#ogdoadic) search and recovery with checks for Nauya, Murakumo and Prayers.

- Made [Chimera](WindBot/Guides/DeckReference.md#chimera) weigh Fusion payments and preserve winning attacks across changes to the offered targets.

- Added [Pumpking](WindBot/Guides/DeckReference.md#pumpking) planning for revival costs, Rank 6 choices and attack restrictions after Uni-Zombie resolves.

- Let [Raise Moon](WindBot/Guides/DeckReference.md#raisemoon) plan a second City draw and conserve Zeus materials when the previous wipe is still pending. Added checks for draw locks, tight zones and chain responses.

- Added [GemKnight](WindBot/Guides/DeckReference.md#gemknight) Fusion planning and dispatcher checks that preserve a lethal Shadow attack and avoid spending Fusion when a revival is blocked.

- Updated [SacredBeastFiendsmith](WindBot/Guides/DeckReference.md#sacredbeastfiendsmith) to preserve an in-hand copy when Combined Assault can revive the same Beast, with checks for both offer orders and live protection.

- Taught [RaiseMoon](WindBot/Guides/DeckReference.md#raisemoon) to choose Twinkling effects, plan Showdown attachments and distinguish LP loss from battle damage. An optional 40/15 list and eleven ordered scenarios keep the Standard list available.

- Flagged missing SRVPro scores in [Arena](Arena/README.md#normal-windbot-setup) results, history and exports. A surplus against one opponent can no longer hide a short series against another.

- Taught [DarkMagician](WindBot/Guides/DeckReference.md#darkmagician) when Ice Bell can finish alone, how to recover with tuners already in hand and when Gaze can create a second attack. The Azamina branch has a separate test list.

- Extended [BE2025](WindBot/Guides/DeckReference.md#be2025) with planning for Magia, Spirit and protection, plus separately selectable Primite and Sora lists for the alternate guide lines.

- Added [AncientGear](WindBot/Guides/DeckReference.md#ancientgear) Fusion cost planning, drawn Babel recovery and its own Standard test suite. Recorded the weaker matchups for follow-up.

- Made [VanquishSoul](WindBot/Guides/DeckReference.md#vanquishsoul) plan around the attributes left in hand and align Razen with an opposing Extra Monster Zone without sacrificing a friendly monster.

- Saved Cubic Vajra’s Infinity removal when the only target is an expiring spell or trap. Added regression checks for Feather Duster, persistent cards, a second target and a later threat.

- Gave [WhiteForest](WindBot/Guides/DeckReference.md#whiteforest) and [WhiteForestAzamina](WindBot/Guides/DeckReference.md#whiteforestazamina) independent cost and route decisions with shared Filia checks for hand and set copies. Both suites now run with the Standard scenarios.

- Made [SacredBeastFiendsmith](WindBot/Guides/DeckReference.md#sacredbeastfiendsmith) compare setup costs, preserve lethal attacks and distinguish a live destruction target from a negated activation before detaching again with Varudras.

- Added [CyberDragonFusion](WindBot/Guides/DeckReference.md#cyberdragonfusion) route comparison, two recovery plays found in Arena losses and regression hands for Repair Plant and Regulus.

- Updated [Shaddoll2025](WindBot/Guides/DeckReference.md#shaddoll2025) to remember successful Extra Deck summons and avoid planning illegal Grysta or Lev follow-ups after the summoned card leaves play.

- Taught [RaiseMoon](WindBot/Guides/DeckReference.md#raisemoon) to compare Xyz continuations and preserve the direct attack restriction when a monster changes or arrives later in the turn.

- Added the [Umi planner](WindBot/Guides/DeckReference.md#umi) for lock timing, recovery and legal WATER responses. Covered the normal Penguin summon and a Kraken line against Fossil Dyna.

- Gave [Yummy](WindBot/Guides/DeckReference.md#yummy) a bounded planner for Cupsy Way, Cat and Link choices. Added live Level and Tuner checks and preserved the Neko alias.

- Added [Cubic Vajra](WindBot/Guides/DeckReference.md) search, paid revival and optional Fusion decisions for compatible card data. Preserved the Standard deck and checked thirteen ordered openings with the alternate list.

- Added actual first or second play order to [Arena Duel review](Arena/README.md#structured-duel-traces) and its filtered export. Missing and contradictory order records stay unknown.

- Withheld the new [B.E.S. bot](WindBot/Guides/DeckReference.md#bes-review-hold) from all eleven Solo menus until the Vic Viper list has a complete guide. Its executor and deck remain available by name.

- Withheld [TimeWizard](WindBot/Guides/DeckReference.md#timewizard-review-hold) from all eleven Solo menus until its current list has a complete combo guide. Its deck and explicit launch remain available.

**[21 more Solo opponents](WindBot/CHANGELOG.md#december-2026-solo-deck-guide)** · [11 launch aliases](WindBot/README.md#executor-names-across-imports) · [Refreshed card library](DeckWorkshop/README.md#included-data-and-provenance)

Try Cat Synchro with Rescue Cat, bring out Amazoness Augusta, or take the rebuilt Blackwing deck for a spin. All eleven menus include the new opponents. Level VIII, Time Thief and Zexal Weapons have moved up to level 3.

<!-- newest first -->
- **Sacred Beast Fiendsmith** · Save Varudras material when destroying a friendly card would be the only option after a negate.
- **Cyber Dragon Fusion** · Avoid a second 2,100 LP hit in the train opening and turn stranded Wurm and Nachster into S:P Little Knight.
- **Solo** · Add an Expert draft for LV5, promote eight opponents across all 11 languages and document the results behind each change.
- **Vanquish Soul** · Return the targeted monster and choose damage when Droll prevents drawing.
- **Sacred Beast Fiendsmith** · Protect friendly cards after a Varudras negate and take its destruction trigger on the opposing turn.
- **Arena** · Show the same Solo difficulty in local and remote catalogs, including rated Rush decks.
- **Yummy** · A spare Cupsy can protect Herald, and Marshmao can preserve a hand of interruptions.
- **Blue-Eyes 2025** · The Wishes hand can add Tyrant and set Majesty for the first opposing turn.
- **Rikka** · Test the Petal, Moonlit Waters and Black Princess continuations across eight hands.
- **Ancient Gear** · Extend the existing Fortress and Tanker routes with Ballista and Babeldecker decisions.
- **Vanquish Soul** · Preserve the last FIRE reveal through the Mad Love opening.
- **Invoked** · Choose the Oceanus and Mechaba route when Law or a spare discard is available.
- **White Forest and GMX** · Save the appropriate resources for Azamina Fusion and Report instead of spending them early.
- **DoomZ** · Distinguish setting up Command from using it face up.
- **Darklord and Tenpai** · Recover two missed Darklord openings and preserve later battle extensions.
- **Tachyon** · Add three checked openings and a fallback for stranded Lubellion hands.
- **Springans** · Hold Champion for a useful response and keep a second copy available after Golgonda.
- **WindBot tools** · [Run the offline prompt suites](WindBot/Guides/DeckReference.md#run-the-checks) in Debug or Release. Inspect native opening milestones and updated Arena results separately.
- **Exosister** · Consider ZEUS after battle when the reset helps more than keeping the existing field.
- **Cyber Dragon Fusion** · Two extra hands check Gustav using drawn Convex Knight or Jizukiru.
- **Lunalight** · Recover Gold Leo and keep Perfume Dancer available for Silver Hound after the second Fusion.
- **Clown Crew** · Preserve Flair for Rehearsal and Meteor for a second Tribute Summon. Add a fifth opening without a spare monster.
- **Arena** · [Compare ten existing bots](WindBot/Guides/DeckReference.md#existing-bot-comparisons-in-arena) across 176 matches per side, including the Shaddoll decline and the two opponent breakdowns.
- **Shaddoll 2025** · Preserve live draw effects and recover through Construct when the usual life reserve would block a viable play.
- **Pumpking** · Use Delta of Invitation to revive Eldlich against an active search lock when the token route is unavailable.
- **Angelechy** · Keep Enlisted available for Hyperion and avoid losing the fifth piece needed for Verdict.
- **WindBot tools** · Catch duplicate raw printings in executor constants and include decks without Spells in the grouped audit.
- **WindBot** · Look up cards by section in the revised executors. The [card ID check](WindBot/Tools/check_card_ids.py) checks English names, deck membership and Overframe printings.
- **Gem-Knight** · Armadillo, Nepyrim, Dispersion, Brilliant Fusion and Tract now have tested paths to A Bao A Qu.
- **Cyber Dragon Fusion** · Seven guide openings and a Cyber Emergency start now have native checks for their moves and boards.
- **Opening checks** · Verify key Umi, Time Wizard, Flame Swordsman, Fire King and Memento lines against the native engine.
- **Sacred Beast and Vanquish Soul** · Exercise five hybrid openings and six attribute branches with native board checks.
- **Shaddoll and Elfnote** · Account for spent actions and interruption timing, and preserve the materials for paired Synchro threats.
- **Clown Crew and GMX** · Add a Culinary Confrontation opening and a checked I:P to S:P continuation.
- **Invoked** · Aleister can reach Baronne, Madness, Aeon, I:P and a set Book of the Law.
- **Vampire** · Ghost can set up Voivode and tribute two opposing Zombies while keeping Sucker.
- **Cubic** · Improve Fusion decisions in both builds. The Vajra variant remains an adaptation without the unavailable card.
- **Yummy and Pumpking** · Reuse resources after the first push and plan around removal and search restrictions.
- **Spellcasters and Dragons** · Improve Dark Magician starts, Chaos Ritual swaps and Blue-Eyes 2025 Synchro lines.
- **Diagnostics** · Redirected logs preserve the different star symbols in Yummy card names.
- **Raise Moon** · Play the refactored draw engine in Solo with protected Extra Monster Zone placement, chain-aware removal and bounded Xyz choices.
- **Odion** · Mark can prepare a second Set and search legal back row cards. Verdict recognizes Treasures and Garura can draw from the graveyard.
- **Exosister** · Five checked openings reach Magnifica with Betrayal and Returnia. Three retain Karmael alongside it.
- **Arena** · Regression can compare Yummy with Neko and other renamed WindBot decks across builds.
- **WindBot tools** · [Audit a deck](WindBot/README.md#audit-executor-registrations-offline) for card-specific and inherited decisions, including alternate artwork.
- **Solo** · New Mitsurugi, Lunalight and Rikka decks join Cubic and Cubic Vajra.
- **Solo** · Umi, Time Wizard, Flame Swordsman, Fire King and Memento join the roster.
- **Solo** · Phantom Knights and Magnet Warrior now have dedicated executors.
- **Solo** · Play Vampire, Chimera, Ogdoadic, B.E.S. and Angelechy in all eleven languages.
- **Solo** · Choose White Forest or its Azamina variant, plus Springans, Tachyon, Darklord, Tenpai and DoomZ.
- **Solo** · Eight new strategies include Cyber Dragon Fusion and Sacred Beast Fiendsmith alongside the original bots.
- **Yummy** · The former Neko bot now uses the Sky Striker opening. Old launch commands and the MDPro4 migration are supported.
- **WindBot** · Share Fiendsmith continuation logic between hybrid strategies.
- **Upstream** · The [WindBot receipt](WindBot/executor-provenance.json) now accounts for 49 individual ports and 11 remaining skips.
- **Deck Workshop** · Tune copies, measure opening-hand odds against a baseline and challenge the original list with the same executor.
- **WindBot** · New deck planners share checks for offered materials, prompt bounds and visible threats.
- **Card art** · Look up [103 preferred Overframe IDs](DeckWorkshop/README.md#preferred-standard-printings) by base card number.
- **[Duel review](Arena/README.md#structured-duel-traces)** · Compare two recordings, inspect offered actions and export selected decisions locally. [WindBot 6702f8e](https://github.com/IceYGO/windbot/commit/6702f8e53de94c16cb3837b9812512ace9ad12da)
- **[WindBot import history](WindBot/README.md#review-windbot-updates)** · Look up all 46 ports and 14 skipped revisions through `9be8d61`. Cat Synchro was the last new executor.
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
- **Solo** · Choose Chaos, HERO Beat, Monarch and Cyberse by name. [Older launch commands](WindBot/README.md#executor-names-across-imports) still work.
- **Contributors** · Follow each update here. New commits are checked for a changelog entry in [validation](CONTRIBUTING.md#record-each-change).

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
| 26 Nov | **Arena** gained duel traces and a Shaddoll challenge. Rush decisions now use public battle information. Pull requests gained build summaries, packages and issue forms. [Duel traces](WindBot/README.md#duel-traces) |
| 15–26 Nov | **Community decks** brought Witchcraft 2026, Sky Striker 2026, Blue-Eyes improvements and Shaddoll 2025. [Deck notes and checks](WindBot/Guides/DeckReference.md) |
| 2–3 Nov | **Deck Workshop** made Standard and Rush card text and Lua available offline. A Standard deck can become a C# starter. Bakura brought Destiny Board to Solo. [Open the example](README.md#first-visit-open-the-example-deck) |
| 2 Nov | **WindBot** returned alongside SKYNET and Arena as a separate client. The Crimson King set the planner pattern. Dark Magician, Raise Moon, Metalmorph and Odion joined the collection, followed by Voiceless route and recovery work. [Workspace split](https://github.com/ElderLich/SKYNET/commit/e8f1121d) · [First imports](https://github.com/ElderLich/SKYNET/commit/4e4e7748) |

### October · First experiments

- **20 Oct · SKYNET** began as Asterion. The project introduced a policy for legal choices, opt-in episode capture, offline learning and frozen evaluation. [First commit](https://github.com/ElderLich/SKYNET/commit/a221624a) · [Learning workflow](SKYNET/README.md#can-it-teach-itself)
- **20 Oct · Arena** added native matches, deck profiles, decision explanations and comparison runs. Old School, Swordsoul Tenyi and Chimera supplied early test cases. [Policy notes](SKYNET/Research/PolicyNotes.md) · [October history](https://github.com/ElderLich/SKYNET/compare/a221624a...57abaf7f)

The highlights summarize the repository before per-commit entries began. The [original WindBot changelog](WindBot/CHANGELOG.md) covers the inherited client through Elfnote. Upstream links on newer entries identify the exact source of each port.
