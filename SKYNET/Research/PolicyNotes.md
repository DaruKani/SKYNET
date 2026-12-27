# SKYNET policy, experiments and research

[SKYNET quick start](../README.md) · [Workspace](../../README.md) · [Evaluation receipts](../Catalog/expert-baselines.json)

Run commands from **`SKYNET/`**. Keep each run under **`../Artifacts/SKYNET/<run>/`**. Benchmark figures apply only to the listed models, opponents and settings.

| Topic | Read |
| --- | --- |
| Decisions that ship today | [Bootstrap staples](#bootstrap-card-coverage) · [Swordsoul](#shared-swordsoul-route-and-decision-explanations) · [Chimera](#chimera-as-the-second-teaching-deck) |
| Expert source and evaluation | [Executor imports](#reuse-existing-executors-without-inheriting-every-bug) · [Recorded checks](#recorded-validation) · [Arena comparisons](#recorded-arena-comparisons) |
| Research and future work | [Strategy authoring](#friendly-strategy-authoring) · [Neural policy](#path-to-a-neural-player) · [YGO Agent inspection](#ygo-agent-useful-research-explicit-integration-limits) |

## How SKYNET chooses a move

The general policy scores legal offers using shared card rules and nine adjustable
weights. For example, an effect that discards and searches needs rules for both
choices. The policy can favor a search that completes a route and a discard that
protects the next play. Each server prompt supplies the current legal options.

The Swordsoul and Chimera modules reassess observed resources after interruptions.
They do not simulate future states. New effects require checking cost, timing,
selection and reset behavior against the matching Lua and actual prompts.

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
  --output Artifacts/SKYNET/catalog-review/sources.json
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
mode has no ranked-policy explanation. Fresh episodes now use `skynet-policy-v7`;
older episodes must be recollected, not relabeled. Learning is still optional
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
frozen evaluation. Open **Candidate output** to inspect the chosen route and
declined effects.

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
Future learning cohorts must use fresh v7 episodes, followed by separate frozen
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

### Friendly strategy authoring

SKYNET currently accepts a `.ydk` and uses the general policy. The proposed
optional profile would let a player see gaps in effect coverage, choose supported
packages and adjust priorities such as preserving a starter for the next turn.
The binary does not yet load strategy profiles. Unusual mechanics still need
reviewed C# behavior.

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
  --workspace-root .. --output ../Artifacts/SKYNET/inspection/vocabulary.json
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

For the [native smoke example](../README.md#verify-a-change) with shadow capture
enabled, select one actual client file. The examples below use the first seat
in the first duel.

```powershell
$capture = Get-ChildItem ../Artifacts/SKYNET/smoke-01/duel-01/client-0/shadow -Filter *.jsonl -File |
  Select-Object -First 1 -ExpandProperty FullName
python Tools/Skynet/ygo_agent_shadow.py `
  --workspace-root .. --source-root Research/ygo-agent --capture $capture `
  --output ../Artifacts/SKYNET/smoke-01/shadow-report.json
```

The mapper checks the pinned encoder contract, card visibility, vocabulary,
action order, raw response indices and feature limits. It never executes imported
code or loads a model. Twelve Python regression tests and eighteen local C#
scratch assertions covered the original main-phase capture boundaries.

Audit ordinary card-selection demonstrations independently of the YGO Agent
mapper:

```powershell
python Tools/Skynet/inspect_demonstrations.py --capture $capture `
  --output ../Artifacts/SKYNET/smoke-01/demonstration-audit.json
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

1. Extend Tenyi, interruption and Extra Deck coverage using pinned expert sources.
   Review costs, selections, resets and restrictions together.
2. Test interruptions, mandatory prompts, moved sources, rejected candidates and
   simultaneous duels. Keep fixed-order correctness checks separate from shuffled
   comparisons against frozen experts in both seats.
3. Test [optional priorities](#friendly-strategy-authoring) on a changed list.
   Keep general play available without a custom profile.
4. Finish public observation and prompt recording before training on reviewed
   demonstrations. Evaluate candidates on held-out decks and opponents in
   [Arena](../../Arena/README.md#configure-a-skynet-comparison). Report coverage,
   failures, latency and per-matchup results.
