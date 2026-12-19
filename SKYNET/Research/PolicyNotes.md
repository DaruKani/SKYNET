# SKYNET policy, experiments and research

[SKYNET quick start](../README.md) · [Workspace](../../README.md) · [Evaluation receipts](../Catalog/expert-baselines.json)

Use this reference to inspect a supported route, reproduce a recorded experiment or see what a proposed learning feature still requires. Run its commands from **`SKYNET/`**. Benchmark figures belong to the listed models, opponents and settings.

| Topic | Read |
| --- | --- |
| Decisions that ship today | [Bootstrap staples](#bootstrap-card-coverage) · [Swordsoul](#shared-swordsoul-route-and-decision-explanations) · [Chimera](#chimera-as-the-second-teaching-deck) · [Sky Striker](#sky-striker-battle-routes) / [route search](#sky-striker-route-search) / [offline trials](#sky-striker-offline-trials) |
| Expert source and evaluation | [Executor imports](#reuse-existing-executors-without-inheriting-every-bug) · [Recorded checks](#recorded-validation) · [Arena comparisons](#recorded-arena-comparisons) |
| Research and future work | [Strategy authoring](#friendly-strategy-authoring) · [Neural policy](#path-to-a-neural-player) · [YGO Agent inspection](#ygo-agent-useful-research-explicit-integration-limits) |

## Revised architecture: knowledge, plans and learning

The policy scores legal actions and can learn nine shared residual weights. The
shared Swordsoul module connects Emergence, Mo Ye, Taia, Longyuan, Chixiao and
Chengying, including costs, searches, materials and interruption. It re-evaluates observed resources
after each prompt. A second shared module covers the core Chimera searches,
two-material Fusions, graveyard protection and recovery. Neither module searches
simulated future states. The broader card
representation and configurable planning layers below remain work in progress.

The table describes the **target architecture**; the shipped subset is listed below:

| Layer | Responsibility |
| --- | --- |
| Card reference and representation | Load configured CDB text/base data and associate verified script/source evidence; represent effects so knowledge can transfer between cards |
| Reusable effect knowledge | Preserve reviewed executor decisions, prompt handling, targets, materials, restrictions and lifecycle state as shared modules |
| Situational strategy and planning | Choose goals from the board and resources, compare supported sequences, account for public threats and replan after interruption |
| Optional deck profiles | Let users customize goals, packages, priorities and routes without writing another large executor |
| Learned policy/value | Learn contextual action, target and route preferences from expert demonstrations and real duels |
| Protocol boundary | Execute only current legal offers and actual prompt candidates; keep hidden identities unavailable |

For example, a shared effect module knows that an effect discards a card and then
searches. The strategy layer decides which search completes a useful line and
which discard preserves follow-up. The planner compares that line with a safer
alternative. Learning can improve that comparison from outcomes. The next actual
server message remains authoritative if an interruption changes the position.

Broad card coverage needs both knowledge reuse and generalization. Card text and
script analysis can provide representations or propose modules, but do not prove
that costs, timing or rulings were interpreted correctly. Tested patterns can
transfer to other cards; unusual effects still need review. The goal is to reduce
manual work per card and remove mandatory per-deck programming, not to promise
perfect play of every unseen card. The current unknown-effect exclusion is a
bootstrap limitation, not the intended final architecture.

### Reuse existing executors without inheriting every bug

The local archive contains **83 executor source files**. The active shared
`DefaultExecutor` also retains useful tactical and lifecycle knowledge. Existing
code is a source of implementations, expert demonstrations and comparison
opponents; it is not automatically correct.

Prioritize recently maintained implementations with strong prompt/lifecycle
handling and measured results. Verify upstream history rather than copied file
timestamps. For example, upstream Labrynth and Swordsoul both received a
[September 2026 correction](https://github.com/IceYGO/windbot/commit/ba2f37cb1fa8bd53eab227970f4fd0a692a91fe6),
and Albaz received an
[August 2026 redirect-check update](https://github.com/IceYGO/windbot/commit/5b01279577eadfe513e1428ff7f263c6c29fb0eb).
Those dates describe upstream changes; they do not establish that our local copies
are identical or fully reviewed. Older code remains useful where its behavior is
verified. Review quality and observed play take precedence over age.

Two supported migration directions are intended:

- **Reviewed expert packs:** port a selected complete executor into an explicit
  compatibility mode, preserving its ordered decisions, callbacks and state.
  One decision owner must retain the subsequent prompts. This can preserve expert
  play while shared modules are developed.
- **Shared effect modules:** move complete behavior, including its dependencies
  and resets, into a pure proposal / commit / prompt interface. Keep deck goals
  separate so the same effect knowledge works across deck lists.

Two complete expert modes are implemented: `Agent=expert-oldschool` for the small
integration baseline and `Agent=expert-swordsoul` for a modern Swordsoul–Tenyi
comparison. Each retains one ordered decision owner, its callbacks and instance
state. The modern expert includes its upstream 40/15 deck and five focused fixes
to cost selection, resolution ownership and usage tracking. Its executor and
deck were verified against pinned upstream revision
`ba2f37cb1fa8bd53eab227970f4fd0a692a91fe6`.
The [review receipt](../Catalog/expert-baselines.json) records source/script hashes,
corrections, 38 focused assertions and native completion fixtures. This is a
bounded review, not proof that every inherited branch is correct or optimal.

Expert mode is frozen and rejects `PolicyModel` and `PolicyTraining`. Exactly
one policy owns the whole duel's decisions and selection callbacks. Choosing a
different `.ydk` does not teach that expert additional cards.

Never call arbitrary legacy `bool` handlers as competing scores. They can mutate
state or queue selections even when returning false. The Swordsoul boss-selection
sequence, for example, accumulates candidates through several ordered handlers.
Blind extraction would change its meaning. Expert demonstration data likewise
needs quality checks; imitation must not turn a known bug into a training target.

[`Catalog/executor-sources.json`](../Catalog/executor-sources.json) now indexes the
83 archived files and the shared helper, with hashes, registration-line excerpts
and overridden hooks. Every entry is marked `source-only` and `unreviewed`.
This is a lexical index, not dependency analysis or a runtime card catalog.
The former `../LegacyWindBot/` folder has been retired. Its files are preserved
under their original paths inside the local, ignored
`Artifacts/retired-local-folders-20261102/historical-folders.zip` at the workspace root.
All 83 archived executor hashes still match the catalog. The catalog preserves
the workspace-relative paths and hashes recorded before the folder split;
those paths identify historical sources, not current filesystem dependencies,
and entries have not been relabeled as reviewed. The same distinction applies
to historical source paths in `Catalog/expert-baselines.json`.

To generate a fresh index of the current normal WindBot sources at a new output
path, run from `SKYNET/`:

```powershell
python Tools/Skynet/catalog_sources.py `
  --workspace-root .. `
  --executor-dir WindBot/Game/AI/Decks `
  --shared-source WindBot/Game/AI/DefaultExecutor.cs `
  --output SKYNET/Artifacts/catalog-review.json
```

The tool reads only explicitly selected workspace sources, caps file count/size,
does not search archives/parents/siblings and never runs the indexed code.

### Shared Swordsoul route and decision explanations

Use `DeckFile=Decks/AI_SkynetSwordsoul.ydk` with `Agent=skynet`. The included
40-card research deck has three Chixiao and three Chengying in its Extra Deck and uses the same
shared policy as other decks; it does not register a deck-specific executor.

The shared routes now include:

- **Emergence → Mo Ye or Taia → token + level-four Wyrm → Chixiao.** Mo Ye
  reveals an actual offered hand resource; Taia banishes a graveyard resource
  and mills at resolution. Chixiao searches follow-up or negates a visible enemy
  monster effect, subject to the core's shared once-per-turn restriction.
- **Longyuan + discard → token + level-six Wyrm → Chengying.** Longyuan's
  resolution-stage token choice and graveyard burn are handled separately.
  Chengying uses actual materials, can replace destruction by banishing an
  offered graveyard card, and handles its separate non-targeting field and
  graveyard banish selections.
- **Resource-aware searches and costs.** Preserve an unused starter where
  possible, prefer redundant discards, and stop searching an already committed
  extension. Actual legal offers remain authoritative after interruption.

The module checks current material properties and abandons unsupported routes
when resources disappear or change. Selection state belongs to the accepted
action and duel instance, never a static cache or a speculative proposal.

This is bounded shared coverage, not full Swordsoul/Tenyi play. Tenyi effects,
Blackout, Baronne and broader Extra Deck routes, flexible level manipulation and
Emergence's banished level change remain unsupported by the general policy.
After an additional normal summon becomes available, search preferences remain
conservative about starters already committed this turn.
The pre-summon reveal estimate cannot know whether a hand card is
already public; the core's actual activation and reveal offers remain decisive.
Reviewed executor and deployed-script provenance is in
[the existing review receipt](../Catalog/expert-baselines.json).

Pass `Explain=true` to print the selected ranked action, up to four alternatives
and four excluded offers, their reasons, baseline/residual/total scores and the
policy revision. In **Arena → Settings → Agents**, enable **Decision explanations**
for the candidate, save, then click the visible **Candidate output** button beneath
the candidate address. The panel also has an **Open agent settings** shortcut.
Start a new duel after enabling explanations. The panel contains recent session
output; restarting Arena clears it, and selecting history does not reload old logs. Output
is capped at 128 decisions per duel and 480 characters per line. Hidden opponent
identities are redacted. Explanation reads do not sample RNG or queue selections;
2,200 paired seeded choices remained identical with diagnostics enabled.

These are explanations of the implemented scoring rules, not generated thoughts
or complete traces of every battle/selection callback. Default is off; expert
mode has no ranked-policy explanation. Fresh episodes now use `skynet-policy-v9`. Collect
new episodes for training and preserve the original revision of older records. Learning is still optional
and offline, and this strategy update uses frozen built-in weights.

Validation for this expansion: Debug/Release Any CPU builds, 226 shared-route
and staple assertions, 38 expert assertions, 13 learning tests and 139 Arena
tests passed. Fixed-order native fixtures exercise both host seats and actual
cost, token, Synchro, burn and banish prompts. Frozen shuffled comparisons are
recorded below and in [the review receipt](../Catalog/expert-baselines.json).
The earlier v3 compact-route result against v2 remains historical evidence in
that receipt; it is not a result for this expansion. No weights were trained or promoted.

The v4 expansion completed two new, shuffled comparisons:

| Opponent | Identical deck on both sides | Matches | SKYNET W–L | Recorded disconnects |
| --- | --- | ---: | ---: | ---: |
| Frozen v3 general policy | Expanded 40/6 research deck | 20 | 19–1 | 0 |
| Reviewed Swordsoul–Tenyi expert | Upstream 40/15 deck | 20 | 0–20 | 0 |

These are best-of-three **matches**, with frozen built-in weights and unknown
core RNG seeds. Approximate 95% Wilson intervals for SKYNET's match win rates
are 76.4–99.1% and 0–16.1%, respectively. Both host seats were exercised.
The first result supports added route coverage; the second shows the general
policy remains far behind the complete expert on the broader list.

The modern run completed 41 individual duels. Its explanations explicitly
decline unsupported Maxx "C", Impermanence, Called by the Grave, Veiler, Crossout,
Ecclesia and Tenyi effects. Repeated offer mentions are diagnostics, not distinct
missed opportunities or proof of each loss's cause. The practical next batch is
reusable interruption/protection handling, then Ecclesia/Tenyi and broader Extra
Deck routes, alongside complete demonstration capture for neural learning.
Learning weights cannot recover actions excluded by the current coverage gate.
No clients or native rooms remained after either experiment.

### Chimera as the second teaching deck

Use [`Decks/AI_SkynetChimera.ydk`](../Decks/AI_SkynetChimera.ydk) with
`Agent=skynet` and `Explain=True`. This is a 40-card, eight-card Extra Deck
diagnostic list with supported staples and simple filler; it is not a competitive
Fiendsmith list or a claim of current Master Duel banlist legality.

The initial teaching examples come from Drident's
[Chimera guide](https://www.masterduelmeta.com/articles/guides/chimera-drident)
and the supplied
[combo collection](https://www.masterduelmeta.com/combos-and-counters?combosDeckType=661816a0288bf27b775a21f3#combos):

- [Mirror opening](https://www.masterduelmeta.com/combo/6a1eb1cf58dfb7813369b373):
  recruit Big-Winged Berfomet, obtain Gazelle and Chimera Fusion, make King of
  Phantom Beasts, then prepare Coatl in the graveyard and recover Fusion.
- [Gazelle opening](https://www.masterduelmeta.com/combo/6a26974ad1e2883b1dd41a26):
  find the missing spell/material, make fusion Berfomet when the available races
  require it, and use its Deck-to-graveyard effect to establish protection.

The module works from actual hands, tracked own-deck counts and offered choices.
It changes searches when Fusion is already held, handles successive material
prompts, preserves a healthy boss, and can use a replacement Fusion when a
visible enemy effect targets it. Mirror and Coatl negates use the actual enemy
chain; random hand removal remains entirely the core's operation. Each reviewed
effect was checked against the deployed Lua script.

These are coded, reusable strategy rules available across deck lists. Combo
examples define desired behavior and regression cases; they are not a neural
training file that the bot automatically understands. The current learner can
adjust nine general action-scoring weights after completed duels. It cannot
invent missing effects or learn complete material/target strategies from those
weights. The separate demonstration recorder is groundwork for a richer model.

This scope excludes Fiendsmith, Azamina, Hecahands, Chimera the Illusion Beast
and Nightmare Apprentice effects. It does not yet
track a resolved Maxx "C" or Mulcharmy effect to optimize summon counts; the
linked low-summon lines serve as examples, not proof of hand-trap awareness.
An interrupted opener may correctly stop when no independent resources remain.

Guardian Chimera is now an additional Fusion choice. A bounded search compares
three distinct current card names, using both hand and field, and checks whether
potential draws and non-targeting removal justify the resources. It avoids
counting visible nonpersistent Spell/Trap cards as future trigger targets. The
server supplies legal materials and destruction choices; the strategy does not
simulate resolution or promise that an opponent's response will fail.

Interruption checks distinguish escaping a targeted effect by chaining Fusion
from recovering after the effect actually negates the opener. The generic policy
now uses the queried disabled bit as a veto only for field effects: this server
can retain that bit after a monster moves to the graveyard. It leaves the server
snapshot unchanged and evaluates the separately offered graveyard effect. This
is not general recognition of off-field negation such as Called by the Grave.

Replacing the last face-up King-name monster loses Mirror/Coatl's protection
enabler. Guardian is a valuable body to preserve, but is not that enabler; a
King-name monster in the graveyard can still enable Fusion's recovery. Illusion
Beast remains deferred because its repeated attacks and mutual battle-destruction
prevention require dedicated battle decisions.

Initial core validation: Debug and Release builds passed, alongside 335 focused C# 6
assertions (71 new Chimera checks). Six controlled native duels verified Mirror,
Coatl and Gazelle openings from both seats, including Monster Reborn resource
preservation. These fixed-order fixtures verify routes, not competitive strength.
Hashes, script provenance and scope are recorded in
[the validation catalog](../Catalog/expert-baselines.json).

For Arena, add a **Chimera Core** deck profile pointing to this `.ydk`, select
**SKYNET · general policy**, and enable **Decision explanations**. Arena runs
frozen evaluation. Use **Candidate output** above the experiment controls to
inspect the chosen route and declined effects. The local Arena profile is saved
as **Chimera Core** with explanations enabled.

The first frozen Arena evaluations on October 20, 2026 produced:

| Comparison | Chimera match wins/losses | Disconnects |
| --- | ---: | ---: |
| v5 versus frozen v4, identical diagnostic Chimera 40/6 list | 20 / 0 | 0 |
| v5 Chimera versus reviewed Swordsoul Tenyi expert, different 40/6 and 40/15 lists | 2 / 8 | 0 |

These are best-of-three matches with shuffled decks, unrestricted rules and
unknown core RNG seeds. The first result measures newly supported effects
against a weak older policy. The second measures the entire matchup, including
different decks; its 95% Wilson interval is approximately 5.7%–51.0%, so ten
matches do not establish a precise win rate. Arena shows the Swordsoul expert as
**challenger** in that experiment: its displayed 8–2 corresponds to Chimera's
2–8. All match processes retired and the room list was empty afterward.

Windows, Mono and Arena CI passed for implementation commit `ae913a5`. Results,
participant/deck hashes and native receipts are in the validation catalog.
No learned model was trained or promoted. The Guardian expansion uses policy v6.
Future learning cohorts must use fresh episodes from the current policy revision, followed by separate frozen
evaluation of any candidate weights.

The v6 expansion passed Debug/Release builds, 404 focused C# 6 assertions and
13 learning-tool tests. Six accepted native duels verified, from both seats:
Guardian's three materials followed by draw-two/destroy-one; chaining Fusion to
escape Veiler; and recovering with Gazelle's graveyard search after Veiler truly
negated its field effect. These had no forced cleanup, captured selection
fallbacks or hidden-identity violations. A two-destruction fixture did not reach
Guardian, so that branch has synthetic checks but no accepted native coverage.

The subsequent frozen v6 Arena evaluations produced:

| Comparison | Chimera match wins/losses | Disconnects |
| --- | ---: | ---: |
| v6 versus frozen v5, identical diagnostic Chimera 40/8 list | 6 / 14 | 0 |
| v6 Chimera versus reviewed Swordsoul Tenyi expert, different 40/8 and 40/15 lists | 3 / 17 | 0 |

These results do **not** demonstrate stronger play. The same-deck result is a
regression signal; its 95% Wilson interval is 14.5%–51.9%. The modern matchup's
interval is 5.2%–36.0%, with different decks and unknown, unpaired core seeds.
Passing route tests establishes supported behavior, not competitive quality.
Windows, Mono and Arena CI passed for implementation commit `df81fda`.

One observed limitation deserves a fresh comparison: SKYNET searched Mirror
with Coatl, then conserved Mirror beside an established Guardian while allowing
a generic attacker to be summoned. Developing a complementary King/protection
route may help, but the bounded log does not prove that choice caused the losses.
Frozen v5 remains preserved; no learned checkpoint was trained or promoted.
Both experiments completed with empty rooms and no remaining duel processes.

Policy v7 addresses that follow-up limitation. Beside a healthy Guardian and
without an existing King-name Fusion, Mirror or Gazelle can develop King when
the remaining reviewed searches and visible resources support it. Coatl avoids
counting Guardian as expendable material when choosing the missing piece. The
Fusion choice and successive material prompts preserve Guardian and use the
spare Beast/Fiend pair; an enemy link still targeting Guardian takes priority
over this development goal, including while our Fusion is resolving.
An available Mirror recruit or useful, unspent Gazelle search precedes an
immediate King Fusion, so the bot does not skip that setup merely because a
material pair is already in hand.

Search-use flags are committed only for accepted effects and reset each turn.
The route conserves an already established King setup, avoids unsupported
Berfomet tribute summons beside Guardian, and declines plans that need missing
deck resources. These are bounded capability estimates; they do not guarantee
that searches resolve or predict every field restriction.

Validation for v7: Debug/Release builds, 455 focused C# 6 checks (51 new) and
13 learning-tool tests passed. Eight native duels covered both seats for the
new Guardian → Mirror → King route, the original Mirror opener, Guardian's
draw-two/destroy-one route, and Gazelle's recovery after resolved Veiler. The
new route retained the original Guardian and left Mirror in the graveyard.
No accepted fixture required forced cleanup or showed a captured selection
fallback or hidden-identity violation. Native fixtures verify these behaviors,
not competitive strength.

The frozen v7 Arena comparisons on October 20, 2026 produced:

| Comparison | v7 Chimera wins/losses | Earlier v6 sample | Disconnects |
| --- | ---: | ---: | ---: |
| Versus frozen v5, identical diagnostic 40/8 list | 12 / 8 | 6 / 14 | 0 |
| Versus reviewed Swordsoul Tenyi expert, different 40/8 and 40/15 lists | 3 / 17 | 3 / 17 | 0 |

Each row is 20 best-of-three matches with frozen heuristic weights, shuffled
decks, unrestricted rules and unknown core seeds. The improved v5 result is
encouraging but not a reliable strength claim: its 95% Wilson interval is
38.7%–78.1%, and the v6/v7 samples are unpaired. The Swordsoul result is unchanged
in this sample (interval 5.2%–36.0%); the modern matchup remains a weakness.
No policy was changed during either run and no model was trained or promoted.
Windows, Mono and Arena CI passed for `47d9bae`. Both experiments retired their
duel processes and left no active runs or rooms. Exact receipts are in the
validation catalog.

### Sky Striker battle routes

The [Sky Striker strategy](../Game/AI/Strategy/SkyStrikerStrategy.cs) uses the shared
ranker and prompt callbacks. It activates only with tracked Raye and Linkage
in the starting list. It chooses from the current offers after each change in
state. There is no recursive search, learned checkpoint or WindBot executor in
this decision path. Use the [run and test commands](../README.md#run-sky-striker).

The [Game8 guide](https://game8.jp/yugioh-masterduel/424029) supplied the
openers. The local English database and Lua archive supplied the effect and
prompt checks. WindBot v14 (`d4df7b9c`) was a gameplay reference. The tests
use the [John list](../../WindBot/Decks/AI_SkyStriker2026.ydk) at `af05bf32`
and the [WindBot opponent](../../WindBot/Game/AI/Decks/SkyStriker2026Executor.cs)
last changed at `94887088`. The list has Fallen and Crown, with no Droplet.

| Opening | Behavior under test |
| --- | --- |
| Raye | Attack before tagging. Zero searches Linkage. Attack with Zero, then Kagari, recover Linkage and finish with Hayate. |
| Linkage plus a spell | Set one payment and enter battle. Kagari returns Linkage. Zero skips the search, attacks and releases for both pilots. Destroy an opposing card when offered. Reserve Raye's tag for another attack. |
| Engage first | Hornet Drones enables Kagari to recover Engage. Find Linkage, convert Hayate to Zero, search Engage and set Lemnisgate. Split on the next turn and bounce a lone set at End Phase. |
| Interruption | After Ash on Reinforcement of the Army, use available Linkage fuel. After Droll resolves, suppress further deck searches and draws. Vision can draw into Fallen to remove a visible blocker before the pilot commits. |

Other conditional responses include Widow Anchor, Ultimate Sky, Crown,
Shark Cannon and Zeke. Kaina targets inform the next turn's attack estimate.
Direct attacks require the host's permission. These rules cover selected
effects and materials. They cannot certify that lethal is impossible or
predict every chain. The setup fixture covers a single return. The full
Amatsu and Zeke follow-up from the guide remains unverified.

**December 19, 2026 frozen checks.** [The runner](../Tools/Skynet/sky_striker_checks.py)
uses 8000 LP, five opening cards, one draw, no host shuffle and no deck check.
Each report includes SHA-256 inputs. The script archive started with
`f854ff916d63`, the database `7aaff9e9bcd7` and the server `7606cc334d03`.

- Eight scripted second-player fixtures finished on turn two. The first-player
  fixture passed its setup, removal and End Phase checks. These are synthetic
  opponents. The War Chief case has a real set trigger and no valid revival
  target. The previous SKYNET v7 build dealt no damage on turn two with
  identical decks, seats and inputs for the original four cases. Those duels
  ended on turns 8, 8, 10 and 10 respectively for `raye-alone`, `raye-linkage`,
  `linkage-fuel` and `harpie-draw`. WindBot v14 already reached turn-two
  lethal on those four hands.
- Debug Explain recorded 364 ranking samples across the nine fixtures.
  Median 0.046 ms, maximum 15.698 ms. This excludes subsequent selections,
  logging the explanation, network and host latency.
- With the same main and extra lists on each side, SKYNET played second
  against WindBot in every game. Three development pairs (`--pairs 3
  --order-seed 20261219`) finished 4 wins and 2 losses. Four separate pairs
  (`--pairs 4 --order-seed 71243`) finished 2 wins and 6 losses. No disconnects.
  The second sample exposes continuing problems against active interference.
  The orders are paired, the native RNG is unknown, and the samples are small.
- Both Any CPU builds passed. The four Python suites passed 40 tests and the
  Arena process helper passed six. Two separate Release Swordsoul versus
  Chimera protocol checks completed. No model was trained or promoted.

**December 19, 2026 v9 review.** The original v8 sweep used frozen weights
and no episode collection. Its 170 games produced 107 wins, 21 turn-two kills
and 45 second turns without a declared attack. In 19 of those 45 games Zero
entered before or during combat. These observations can suggest a change to
test. They cannot attribute a loss to one action.

The v9 changes are hand-authored. Zero can reserve its shared effect to remove
a blocker. Widow Anchor considers whether taking control would lock out Linkage.
Kagari can recover Linkage before Roze occupies a main zone. Vision can find
Mystical Space Typhoon to clear an attack lock. Additional conditional responses
cover Zeke's boost, Camellia, Azalea and TY-PHON. The general trainer can adjust
scores on admitted offers. It cannot add excluded actions, change prompt
selection or invent a route. The console logs are diagnostics, not episodes.

The [offline runner](../README.md#run-sky-striker) passed all 12 fixed cases,
including `roze-linkage`, `zero-wall` and `swords`. The wall case checks
removal and a subsequent attack. The first-player case checks setup. The other
ten check turn-two lethal. Both builds, 40 SKYNET Python checks, six Arena
process checks and two separate Release protocol duels passed.

For the Solo comparison, each non-Rush LV1 through LV3 registration from
`WindBot/BotWrapper/bot.conf` played five games against second-seat SKYNET.
Both sides used their registered main and extra deck contents with no side
changes. The isolated host used no deck check and no shuffle. For each one-based
bot index `i` in roster order and zero-based round `r`, Python shuffled the
two main decks separately with `random.Random(base + 2 * (34*r + i) + side)`,
where side 0 was SKYNET and side 1 was the opponent. Both builds used the
same opening orders for base 861610000. Only Destiny Board used the
[Bakura overlay](../../DeckWorkshop/README.md#optional-bakura-prerelease-overlay).
The host RNG remains unknown. Each result required agreement from both clients.

| Frozen run | LV1 wins | LV2 wins | LV1-2 turn-two kills | LV1-2 no attack on turn two |
| --- | --- | --- | --- | --- |
| v8 original | 30/35 | 46/60 | 18/95 | 23/95 |
| v9 same orders | 34/35 | 52/60 | 25/95 | 11/95 |
| v9 fresh orders, base 271221000 | 34/35 | 51/60 | 26/95 | 8/95 |

On the same 75 LV3 orders v9 won 40 games, compared with 31 for v8.
Across all 170 games, wins increased from 107 to 126, turn-two kills from
21 to 29 and second turns with no attack fell from 45 to 26.

Of the 19 original LV1-2 losses, 14 became wins. Four previous wins became
losses. Additional development games used base 129904000. The original orders
were used during development. Neither sample meets the 95/95 goal. No weights
were trained or promoted.

### Sky Striker route search

[SkyLab route commands](../README.md#train-sky-striker-separately) use
`sky-route-v1` on the frozen V9 policy. The earlier `sky-pair-v1` trainer
remains separate. Turn two is the target. The starting line uses the
Game8-derived Raye, Linkage, and Engage rules above. The search prioritizes
these continuations and actual blockers or responses. It alternates expanding
a previously changed line with trying another branch of the baseline. Each
attempt plays a new isolated duel from the same input orders. A verified
turn-two kill ends expansion. An exhausted budget says nothing about whether
another route exists.

Each fork points to the current public position, own known resources, prior
offers, selections, observed opponent activations and attack declarations.
The client accepts only offers from this prompt. The trainer rejects credit
if the native game diverged before the fork. The next step uses newly observed
state. There is no simulated success for an unresolved card. Search can change
ranked activations, summons, sets, battle entry, selected searches and
recoveries, Raye and Linkage summons, eligible Vision discards, Linkage
payments and face-up removal choices. It records actual attacks and keeps
V9 attack targeting, mandatory prompts, chain handling and unsupported
selections. A response marker records an activation, without assuming a negate.

The search covers Main 1 through battle with up to 96 recorded decisions,
16 options per step and 1 to 12 extra native trials per opening. It compares
each fork with its parent, backing up the best verified continuation to
earlier decisions. A turn-two win with zero opposing LP scores 5 less 0.002
per step. Other outcomes use the utility below. A gain over 0.075 earns an
exact preference. A zero weight vetoes a shared rule on that exact prefix.
Live inference only compares the offered keys with a frozen table. There
are no live rollouts or writes to a checkpoint.

Shared rules need two distinct hands with positive gains over 0.075, no
observed negative mean per hand and at least 0.15 average gain. Link deployment
can share evidence across opening starters. Empty-field battle branches
with Linkage can also share across blockers and response history. Starting
choices with Linkage can pool Raye availability, back row and responses.
These approximations can miss meaningful differences. The verified
second-seat demonstrations protect their choices across corresponding
contexts. Confirmed kills from the reference also block general overrides.
An exact trained preference can still take precedence.

**2026-12-19.** Two collection runs used the eight training decks below.
Base 6230816 used six rounds with four extra trials per hand and base
16329060 used five rounds with five extra trials. Of 353 completed games,
330 matched their intended path including the 88 references. There were
87 trials with multiple changes, 51 with a change in battle and 96 with a
change after an opponent activation. These counts overlap. The first
combined model kept the same result as V9 on 40 fresh hands with zero
overrides. It departed from the expected Zero split in the wall fixture.
The revised fit incorporated 11 verified second-seat demonstrations and
shared evidence across the contexts described above. The 12 fixture checks
passed with the revised model and with the lab disabled. These examples
are development checks.

The revised candidate `d1a7303e8eee` learned 44 exact preferences and two
shared rules. Search found kills on 26 of 88 hands compared with the original
18. An independent frozen replay of just the eight newly discovered kills
recovered all eight. Two needed two changes. Rank V order seed 6230872
changed the opening to Vision and the Fallen target to Wind-Up Soldier,
leaving Tiras for Zero. V9 left 5300 LP and the replay reached zero.

| Frozen comparison, base 38457420 | Wins | Losses | Turn-two kills |
| --- | --- | --- | --- |
| V9 | 78 | 2 | 14 |
| Route candidate | 78 | 2 | 16 |

These were 20 fresh orders per held-out deck from the split below.
The candidate changed three of 80 plays, all choosing Hayate through Raye.
HeroBeat1103 order 48457460 and Frog order 48457470 reached zero from
1000 and 2000 remaining LP respectively. The third, Frog order 48457542,
still finished on turn eight. Core randomness is uncontrolled. The small
number of changed plays limits conclusions. The candidate remains opt-in.

### Sky Striker offline trials

The [original one-choice experiment](../Tools/Skynet/sky_lab.py) collects paired
duels. The `sky-pair-v1` format is separate from general episodes. The V9
heuristic supplies both candidates. At the first eligible unchained Main 1
decision on our second-seat turn two, the lab compares the highest ranked
action and the best distinct supported alternative. Both must score at least
10 and be within 35 points. Keys distinguish our card, action and prompt ID
or battle entry. Mandatory decisions, target selection, costs, chain replies
and all later choices stay with the current policy. A changed action can still
lead to a different board and different follow-up actions.

Each pair has the same input orders and policy seed. Native host shuffling
and deck checks are off. Core randomness remains unknown. The trainer
requires a complete collection, unique game and pair IDs, two agreeing
clients per game and the same decision snapshot, visible board digest, own
hand digest, context, actions and scores across both arms. Hidden opposing
identities are excluded. The digest omits some game history such as prior
effects and graveyard contents. Matching does not guarantee causal attribution.

The fit predicts the utility difference between the two plays with ridge
regression. Win, draw and loss contribute +1, 0 and -1. A turn-two win at
zero enemy LP adds 0.65. Changes from the offer through the turn boundary
or earlier duel end add these terms, each ratio clipped to [-1, 1].

| Measurement | Scale | Weight |
| --- | --- | --- |
| Net opponent LP lost | 8000 | 0.45 |
| Net opponent monster count removed | 3 | 0.18 |
| Own LP change | 8000 | 0.15 |
| Change in hand plus field count | 5 | 0.12 |

Opponent activations count as observations. They need not have interrupted
our play. Each key can have modifiers for the opposing monster strength and
back row, Raye or Linkage in hand, three spells in grave and prior opposing
activation this turn. Features need three observations. The trainer needs
eight matching pairs and stores bounded integer thousandths. Frozen play
switches only when the predicted gain exceeds 0.060 plus 0.003 times the
V9 score gap. Weights describe this sample. They do not prove an optimal
route or teach a new effect, cost payment or target selection.

On 2026-12-19 two independent fits used 15 rounds each against MokeyMokey,
Burn, OldSchool, Rank V, Level VIII, TimeThief, PureWinds and Monarch506.
Each frozen comparison used ten rounds against Frog, Horus, Dragunity and
HeroBeat1103. Each cohort uses a fixed opponent order. For one-based pair
index i, the two main decks use Python order seeds base + 2i and base + 2i + 1.
The evaluation base adds 10,000,000. Each test uses 40 games per policy.

| Collection base | Matched training pairs | Matched test decisions | Changed | V9 wins | Model wins | V9 turn-two kills | Model turn-two kills |
| --- | --- | --- | --- | --- | --- | --- | --- |
| 8202026 | 102/120 | 30 | 9 | 38 | 38 | 5 | 4 |
| 29000490 | 103/120 | 27 | 6 | 37 | 36 | 7 | 6 |

In the first comparison, Frog pair 21 changed Upstart Goblin to Pot of
Desires. V9 won on turn two. The candidate reduced opposing LP by 600
and won on turn six. This is one observation with uncontrolled core RNG.
The second run used the full pipeline after correcting the explanation label
for a lab override. On Frog pairs 5 and 13 the model summoned Raye ahead
of Radiant Typhoon Vision with the same coarse context. Pair 5 went from
a win to a loss. Pair 13 still won and finished two turns earlier. The
context alone could not distinguish those outcomes. Neither candidate
was promoted. The prior 340 roster games supply historical comparisons only.

### Friendly strategy authoring

The planned workflow is: import a `.ydk`, see available effect support and gaps,
choose reusable packages, adjust goals/priorities, run a test and inspect choices.
A future visual editor should produce the same validated profile format. Advanced
contributors can still implement unusual mechanics in C#.

This is an illustrative profile, **not a format loaded by the current binary**:

```json
{
  "name": "My Resonator Deck",
  "deck": "my-resonators.ydk",
  "knowledge": ["common-staples", "resonator-core"],
  "firstPlayerGoal": "establish-interruption",
  "secondPlayerGoal": "clear-threats-and-find-lethal",
  "searchPriority": ["missing-starter", "missing-combo-piece", "follow-up"],
  "preserve": ["unused-interruption", "next-turn-starter"]
}
```

Those choices must refer to implemented capabilities. A goal name alone does not
teach the engine how to achieve it. A deck without a profile should still use the
general policy and shared knowledge.

### RDA planner audit

The supplied Desktop RDA executor and the archived Crimson King executor differ.
Static inspection found useful card/state models, action transitions, route
search, end-board evaluation and replanning against actual observations. These are
strong design references; their simplified transitions are not an ocgcore clone.

| Reported concern | Desktop copy | Newer archived copy |
| --- | --- | --- |
| Script discovery and ZIP reads | Broad ancestor/sibling discovery and unbounded reads under a shared lock | Adds size/count/read caps and explicit `SCRIPTZIP`; unconfigured ancestor/sibling discovery still remains |
| Shared card models | Non-atomic publication and live properties cached globally | Adds locked publication, base CDB properties and per-state dynamic overrides |
| Memory persistence | Failed appends can discard pending records; concurrent compaction | Adds mutex/retry/atomic replacement; mutex-creation failure still permits an uncoordinated fallback |
| Background searches | Dropped tasks continue; deadline checked after a depth | Adds cancellation and a search gate; gate waits and some alternative/synchronous searches remain outside the complete budget |

These are source findings, not reproduced race failures or a measured strength
result. RDA memory records correlations around bad outcomes; it is not a learned
rules engine. Its regex script tags are useful hints, not trusted effect models.

Any port must use explicitly configured inputs, immutable shared definitions,
instance-owned duel state, reliable bounded persistence and one deadline covering
queueing plus all planning phases. Preserve SKYNET's unique completed episode
files. Bring over useful fixed-hand/model fixtures, then separately verify actual
engine behavior and concurrent duels.

## Bootstrap card coverage

The bootstrap library covers Pot of Greed, Raigeki, Dark Hole, Monster Reborn,
Mystical Space Typhoon, Mirror Force, Trap Hole, Fissure, Smashing Ground,
Reinforcement of the Army, Sangan, Hammer Shot, Double Summon, Swords of Revealing
Light and Dimensional Prison: **15 shared staple cards**. The separate shared
Swordsoul module adds six effect cards and their token/material handling; Chimera
adds eight effect cards covering King/Berfomet routes and Guardian removal. Prompt timing was checked
against local `ygopro-scripts` sources; the four staple additions were also compared
with the deployed scripts. Mandatory selections do not depend on an activation
handler having run.

Those four shared staple behaviors reuse reviewed expert ideas across decks:

| Card | Shared behavior and boundary |
| --- | --- |
| Hammer Shot | Compare both fields' highest current ATK in face-up attack position; choose from the actual tied group at resolution |
| Double Summon | Prioritize the spell when two distinct low-level developments are currently offered and two main zones are free; post-normal and tribute-dependent routes remain unsupported |
| Swords of Revealing Light | Respond to a visible battle threat or facedown opposing monster; conserve another copy while an active one remains; MST recognizes its persistent Normal Spell behavior |
| Dimensional Prison | Respond to the observed attacker and conserve duplicate pending answers; the script targets automatically, so no target is preselected |

These are reviewed heuristics, not simulated future resolutions or a complete
immunity model. The policy does not call mutable expert predicates while scoring.

**Unfamiliar cards have limits.** Basic monster play can work, but unknown optional
effects are declined. General extra-deck procedure planning, complex combos and
unreviewed effect target/option choices are not solved. The included Vanguard
starter is an unrestricted research deck, not a current tournament-format deck.

## Path to a neural player

The current learner is a linear residual over nine features. A neural successor
would learn action preferences and outcome estimates from richer card, field,
chain and recent-action representations. It would keep the server's legal-choice
boundary and receive only information available to its player.

The proposed first target is a small specialist model trained from reviewed
executor demonstrations, followed by reinforcement learning against a pool of
frozen opponents and previous models. The existing executors provide teachers
and comparison opponents; they are not assumed to supply optimal labels. Training
and deployment remain separate, with no automatic promotion or self-editing code.

Before training, complete and validate observation and action encoding for the
chosen prompt coverage. The existing YGO Agent shadow mapper currently rejects
legal shuffle offers and cannot certify counter state; target, material and other
prompt families also need coverage. Running a model on an incomplete encoding
would make additional training an unreliable remedy. A first model may own a
clearly specified subset of decisions, with measured expert fallback elsewhere;
its evaluation must report that fallback rate.

There is no established SKYNET time-to-learn-per-deck. Measure decisions/second,
completed duels/hour, prompt coverage, illegal-response rate and frozen win-rate
curves on held-out encounters before projecting a training budget. A first
one-to-two-hour pilot is a proposed resource cap, not a promise of competence.
New combinations of supported cards may transfer existing knowledge; genuinely
new effects require representations, prompt support and validation before
retraining alone can help.

For scale, the pinned [YGO Agent training example](https://github.com/sbl1996/ygo-agent/blob/dbf5142d49aab2e6beb4150788d4fffec39ae3e5/README.md#single-gpu-training)
reports roughly 1,000 environment steps/second on a GTX 1650. Its short Blue-Eyes
run nearly beat random play every time but scored about 3% against a far more
extensively trained model. These are that project's reported results, not a
SKYNET benchmark or a forecast for another deck, GPU or engine.

## Recorded validation

The old standalone C# Tests project was removed. CI builds Debug and Release,
checks the Python tools, and tests/builds Arena. The expert integration also
passed ten local scratch assertions and two native duels, one per seat, against
the general policy on the identical OldSchool deck. Both clients and the server
retired normally in each fixture. Fixed-order duels check completion and
lifecycle behavior; they do not establish playing strength.

The four-card extension passed **79 focused C# assertions**, Debug/Release builds
and **ten native duels** across five fixtures, each run from both seats. Native
logs show the second normal summon and next-turn reset, Hammer Shot's tied
resolution choice, Prison's attacker banish, and Swords expiring before a later
copy activates. The fixtures use deliberately unrestricted, fixed-order decks
to expose those effects; their win/loss counts are not strength measurements.

Earlier local checks covered starter duels, terminal training records and eleven
Unity host launch/connection-retirement assertions. Those receipts are historical;
this update does not claim a fresh Unity session. Dedicated SRVPro match results
are recorded separately from the fixed-order fixture below.

## Recorded Arena comparisons

The first shuffled baseline completed **20 matches: SKYNET 2 wins, OldSchool
18 wins, zero recorded disconnects**. A separate four-match integration pilot
finished 2–2 and is not pooled into that result. Both policies used the same deck,
training was disabled, room host order alternated and no clients/native rooms
remained afterwards. This is an initial unrestricted baseline with unknown core
seeds, not a paired-seed strength or model-promotion test.

After adding the four shared effects, two fresh frozen comparisons completed:

| Updated SKYNET versus | Matches | SKYNET wins | Opponent wins | Disconnects |
| --- | ---: | ---: | ---: | ---: |
| Previous SKYNET executable | 20 | 18 | 2 | 0 |
| Preserved OldSchool expert executable | 20 | 9 | 11 | 0 |

All three comparisons use the identical OldSchool deck and built-in weights.
The updated general policy performed better in these runs, but the expert still
won more matches. These small, independent, unseeded samples are exploratory;
they do not establish broad deck competence or neural learning. No checkpoint was
trained or promoted. All match clients and native rooms retired.

The [evaluation receipt](../Catalog/expert-baselines.json) records engine, client,
script and database hashes. That initial executable lacked the optional effects
of Hammer Shot, Double Summon, Swords of Revealing Light and Dimensional Prison,
which account for ten deck slots. The shared library now supports the bounded
behaviors described above. The initial result does not establish that those
missing effects explained every loss.

The upstream source pin, archive hash and original file hashes are recorded in
[`Arena/UPSTREAM.json`](../../Arena/UPSTREAM.json). These describe the imported base;
subsequent SKYNET changes are tracked by Git.

## YGO Agent: useful research, explicit integration limits

[`Research/ygo-agent/`](../Research/ygo-agent/README.md) contains the pinned
[YGO Agent](https://github.com/sbl1996/ygo-agent) source and original notices.
Its card/action encoders, history-aware Transformer/recurrent policy, masked
legal actions and self-play training are useful foundations for richer strategy
learning than SKYNET's current nine linear weights. Card-text embeddings encode
text offline; they do not provide live language reasoning through every effect.

The import is **research source**, not an activated model. Inspection found:

- The supplied vocabulary has 13,473 entries in `code hasScript` format, while
  inference/embedding readers at this pin expect one integer per line.
- Checkpoint architecture and vocabulary order must match. The inference
  constructor's default embedding size cannot be assumed to match this list.
- Inference limits include 24 legal actions, 160 card rows and 32 history actions;
  some selection prompts are unsupported.
- Public-state masking, legal wire-index mapping, per-duel recurrent state and
  compatible core/script/database versions need an explicit adapter.

Inspect selected decks without importing or executing the research code:

```powershell
python Tools/Skynet/inspect_ygo_agent.py `
  --source-root Research/ygo-agent --deck Decks/AI_Skynet.ydk `
  --output Artifacts/ygo-agent-inspection.json
```

The tool caps reads and counts, hashes inputs and reports vocabulary coverage
separately from compatibility. All 17 unique starter IDs appear in this pin's
list; that does not prove correct card behavior or model support.

An opt-in **shadow capture and offline mapper** is now implemented. Pass
`ShadowData=<absolute directory>` to either policy, or add `--shadow --agent skynet
--opponent-agent expert-oldschool` to the native fixture. Each duel gets its own
JSONL file with detached predecision state, all raw main-phase offers, ordinary
card-selection candidates, the actual wire response and authoritative outcome
events. Selection records include min/max, cancelability, hint, immutable chain
activation facts and the resolving link. Candidate IDs preserve raw wire order,
including duplicate card codes; deck references may be virtual prompt positions.
Whole-deck observations and hidden opponent properties remain masked. An own-deck
card identity explicitly offered for a search is recorded only in that prompt's
candidate list. I/O failures disable capture without changing decisions. Limits
are 4,096 rows, 16 MiB per duel and 1 MiB per row. Other prompt types remain
explicitly unsupported.

```powershell
python Tools/Skynet/ygo_agent_shadow.py `
  --source-root Research/ygo-agent --capture 'Artifacts/qa/client/shadow/duel.jsonl' `
  --output Artifacts/shadow-report.json
```

The mapper checks the pinned encoder contract, card visibility, vocabulary,
action order, raw response indices and feature limits. It never executes imported
code or loads a model. Twelve Python regression tests and eighteen local C#
scratch assertions covered the original main-phase capture boundaries.

Audit ordinary card-selection demonstrations independently of the YGO Agent
mapper:

```powershell
python Tools/Skynet/inspect_demonstrations.py `
  --capture 'Artifacts/qa/client/shadow/duel.jsonl' `
  --output Artifacts/demonstration-audit.json
```

Repeat `--capture` for up to 32 explicit files. The auditor checks raw candidate
IDs against the response bytes, public visibility, prompt constraints and
completed outcomes. It separates policy choices from protocol fallback and
automatic cancellation; incomplete captures contribute no completed policy
selections. A completed capture belongs to one client, so both sides of one duel
produce two captures. This does **not** certify an expert's choices as optimal or
make observations ready for neural training.

The selection update passed Debug/Release builds, eight Python audit regressions,
the twelve existing mapper regressions and 34 local C# scratch assertions.
Two native expert-Swordsoul versus SKYNET duels completed across both host seats
with normal process exits. Their four client captures contained 14 audited
ordinary selections, including 12 expert selections; all had valid wire labels.
This is capture validation, not a strength benchmark. Chain, battle, option,
yes/no, sum and select/unselect prompts still need their own complete recording
and mapping before neural training.

Real native captures exposed concrete blockers: **all 50 captured main-phase
decisions included the legal shuffle action**, which this YGO Agent input schema
cannot encode. The mapper abstained on all 50 instead of dropping that action.
The current client also discards counter query state, so it cannot certify zero
counters. `--allow-incomplete-counter-state` permits explicitly incomplete offline
inspection; it never marks an observation model-ready. Overlays, relationships,
field-only effects and unsupported prompts remain explicit compatibility gaps.
Separately, all 50 selected wire responses matched the captured offers; 4,000
card rows produced feature previews and 3,526 hidden/deck rows kept their private
properties zeroed. These checks do not establish complete live mapping parity.

Only after resolving these gaps, matching a checkpoint and handling the remaining
prompts should bounded frozen inference compete in Arena. No GPU environment,
weights or embeddings have been downloaded, and neural inference is not active.

## Testing and improvement roadmap

Shared staples, readable decision diagnostics, Swordsoul and core Chimera
coverage, and a reviewed modern Swordsoul–Tenyi expert are implemented.
Validation receipts distinguish focused cases from full-duel comparisons.
The next milestones are wider modern effect coverage, complete neural
training observations and clearer user-authored preferences. The following work
is planned:

1. **Choose reviewed expertise.** Compare local and recent upstream versions,
   record provenance, fix known defects and pin the exact baseline. Start with a
   broader Tenyi, interruption and Extra Deck coverage after these Swordsoul routes; use Crimson King's planner as
   architectural input after its remaining resource issues are addressed.
2. **Preserve or port the complete behavior.** Introduce effect/prompt context and
   pure proposal/commit interfaces. Preserve a selected expert executor in a
   separately owned compatibility mode where appropriate. Port costs, selections,
   resets and restrictions together; do not splice stateful handlers into scoring.
3. **Make strategy configurable and observable.** Add the minimal validated profile,
   context-aware goals, a short supported plan and readable explanations. Test a
   changed deck list without another executor class. General play must not depend
   on a custom profile for every deck.
4. **Check equivalence and actual strength.** Test interrupted plans, multiple
   effects, mandatory prompts, moved source cards, rejected candidates leaving no
   state and simultaneous duels. Then compare against the pinned expert using
   real varied matches and both seats. Report coverage, failures, latency and
   per-matchup results. Keep fixed-order correctness fixtures separate.
5. **Learn from expertise and experience.** Collect public-state context, offered
   alternatives, actual actions/targets and completed outcomes. Use reviewed expert
   demonstrations to seed richer policy/value learning, then bounded exploration
   and fresh frozen evaluation on held-out decks/opponents. Nine global weights
   cannot express the full intended strategy system. Card/effect representations
   and generic prompt handling are prerequisites for stronger unseen-card play.

Skynet Arena supplies the experiment UI and native launcher for that work.
Dedicated SRVPro experiments now run locally against both prior general policies
and the pinned modern expert. Wider opponents and held-out deck lists remain
necessary before making competitive-strength claims. The imported YGO Agent supplies a
research reference for contextual learning, with the concrete compatibility
gates above.

Each completed update gets a descriptive commit and its actual validation
results. The project scope is the duel AI and its MDPro4 integration; an Expedition
mode, progression economy and campaign content are outside this roadmap.
