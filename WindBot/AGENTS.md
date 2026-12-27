# Normal WindBot contributor instructions

This folder preserves the normal WindBot executor architecture. Its solution is
`WindBot.sln`, its main output is `WindBot.exe`, and `BotWrapper` builds `Bot.exe`.
The enclosing workspace's SKYNET-specific policy and training constraints apply
to the separate training project, not to replacing this executor registry.

For new executors, use the RDA-first structure in
`Templates/RdaPlannerExecutor.cs.template` and the current `TheCrimsonKingExecutor`
as the reference. Read `Guides/ExecutorAuthoring.md` for current API contracts and
the combo-fixture/Arena workflow. Implement each deck's card model and prompt
handling explicitly; the template itself provides no card coverage. Existing
executors remain supported and do not need wholesale rewrites for narrow fixes.

- Keep one registered `*Executor.cs` file per executor in `Game/AI/Decks/`.
  Put its deck-specific planner, tactics, state and helper types in the same file.
  Group larger implementations by responsibility. Preserve `[Deck]` names,
  `AddExecutor` priority and the selection/callback lifecycle.
- Put maintained launchers, regression harnesses and native fixtures specific to one
  deck in `Tools/Executors/<deck>/`. Use the exact `Deck=` registration for the
  folder name and create it only when needed. Keep cross-deck tools in
  `Tools/` and generated logs, binaries and receipts in a fresh ignored
  `Artifacts/<Deck>/<run>/` directory. Use the exact registration for `<Deck>`.
  Use `Artifacts/Batches/<run>/` for multi-deck comparisons and
  `Artifacts/WindBot/<run>/` for shared checks.
- Read only information provided to this client. Unknown opponent cards are
  valid. Query remaining own-deck cards with `HasInDeck`/`GetCardCountInDeck`.
- Use the server's offered cards and response indices. Respect selection bounds,
  cancellation, chain activation/resolution context, and per-duel reset events.
- For Standard decks being added or revised, prefer [Overframe printings](../DeckWorkshop/README.md#preferred-standard-printings) in the YDK when available. Compare the effective card identity in decisions.
- For new or revised Standard executors, group the complete YDK in a nested
  `CardId` class. Declare one `public const int` per identity with the English
  card name beside it. Separate Monsters, Spell Cards, Trap Cards, Extra Deck
  and Side Deck with blank lines. Omit empty sections. Put tokens and other
  references last. From the workspace root, run `python WindBot/Tools/check_card_ids.py Yummy`
  with the changed registrations in place of `Yummy`. Check actual decisions
  separately with the [registration audit](Guides/ExecutorAuthoring.md#audit-executor-registrations-offline).
- For Rush decks, use English card identifiers from the matching card ID in
  `DeckWorkshop/Data/rush/cards.cdb` and write comments in English. Alternate
  printings can delegate to the original card in their Rush Lua script. Keep
  shared Rush decisions in `Game/AI/RushExecutor.cs` and run the cross-deck
  [Rush checks](Guides/DeckReference.md#rush-duel) when changing them.
- Keep protocol parsing and shared client state in their existing owners.
- Follow the enclosing workspace's C# 6, four-space/Allman, and UTF-8/CRLF rules.
- New core source requires explicit project inclusion. Deck executors, enum
  files, deck resources, and dialogs already use project wildcards.
- Build Debug and Release Any CPU using Visual Studio/MSBuild. Runtime checks
  require an explicitly selected card database and a compatible duel host.
- Use `Tools/Executors/TheCrimsonKing/Invoke-RdaPlannerChecks.ps1` for RDA scheduling and model regressions.
  Preserve a baseline runtime before changing planner policy; compare actual
  script-backed duels separately from model replay and Arena match rankings.
- Maintain the English `BotWrapper/bot.conf` and `BotWrapper/locales/<locale>/bot.conf`
  together. Add every new playable bot to each language with translated display text,
  matching difficulty or specialty groups and an installed dialog. Keep the same
  order in every language. Put Standard bots before `# Rush Support Start` and
  every Rush bot inside the final block ending at `# Rush Support End`.
  Record withheld registrations in `SOLO_EXCLUSIONS`. Preserve resource provenance and
  intentional names. Use [the sync workflow](README.md#sync-the-mdpro4-solo-bots)
  when publishing to the game and companion Data checkouts.
- Keep build, connection and launch instructions in [the README](README.md).
  Update the [deck reference](Guides/DeckReference.md) for deck-specific commands,
  reviewed decisions and dated results. Put reusable authoring contracts in the
  [executor authoring guide](Guides/ExecutorAuthoring.md). Preserve attribution.
  Keep unfinished bot progress in the local run folder. Add a bot to the
  [workspace changelog](../CHANGELOG.md) when its change is complete. Record
  finished tool, documentation and feature updates independently.

## Architecture and ownership

WindBot is an automated YGOPro client using the YGOPro/YGOSharp/SRVPro protocol.
It is a classic, non-SDK .NET Framework 4.8 solution with Any CPU and x86 targets.
`WindBot.csproj` builds the client as `WindBot.exe`;
`BotWrapper/BotWrapper.csproj` builds the external game launcher as `Bot.exe`.
Use Visual Studio/MSBuild rather than assuming modern SDK tools or APIs.

The normal runtime path is:

1. `Program.cs` reads arguments/configuration, initializes `cards.cdb` and the
   deck registry, then starts a single client or the HTTP server.
2. `Game/GameClient.cs` connects, joins the room and forwards packets.
3. `Game/GameBehavior.cs` parses messages, updates `Duel`, `ClientField` and
   `ClientCard`, asks `GameAI` for decisions, and validates/encodes responses.
4. `Game/GameAI.cs` dispatches legal offers to the executor in priority order.
5. `Game/AI/DecksManager.cs` discovers unique `[Deck]` registrations and constructs
   a separate executor for each duel.
6. `Game/AI/Executor.cs` defines callbacks and the ordered `CardExecutor` list;
   deck implementations normally inherit `DefaultExecutor`.

HTTP server requests have independent clients, duel state and executors. Keep
mutable duel state on instances. Shared search infrastructure must be bounded
and synchronized; it must never contain another duel's mutable card state.

- `Game/`: protocol-driven duel state and main/battle phase action models.
- `Game/AI/`: shared decisions, selection helpers and card extensions.
- `Game/AI/Decks/`: one source file containing each registered deck's implementation.
- `Game/AI/Enums/`: genuinely shared card classifications.
- `YGOSharp.Network/`: framed TCP messages and CTOS/STOC transport.
- `YGOSharp.OCGWrapper/` and `.Enums/`: database models and protocol/rule enums.
- `Decks/`, `Dialogs/` and `BotWrapper/`: runtime decks, dialogs and launcher.

Do not put deck exceptions into protocol parsing. Promote a helper into
`DefaultExecutor`, `AIUtil`, `CardExtension` or shared enums only when it has
real cross-deck use. Keep card definitions separate from dynamic duel properties.

## Ordered decisions and bounded planning

`GameAI` traverses registered handlers first, then offered candidates; the first
matching handler returning `true` wins. Registration order is behavior. Put
specific urgent handlers before general fallbacks. `AddExecutor(type, cardId)`
accepts matching offers at deck level. Shared checks such as OnPreActivate
still run. Register this way only if no extra deck-specific condition is needed.
Phase changes and surrender can have no card context.

The engine owns legality. Decide whether an offered action is worthwhile and
which offered targets to use. Check strategic restrictions such as resource
conflicts, negation and lethal LP costs where needed. Never fabricate actions.
Rejected candidates must not leave selections, usage flags or resource changes.
Accepted activation, paid cost and successful resolution are distinct events.

The client cannot execute future Lua resolution or see the engine's private
state. An RDA-style model is an explicitly implemented prediction. Reconcile it
with authoritative observations after responses and interruptions; never write
predictions into protocol-owned state. Use one deadline across queueing and all
search phases, with cancellation and node/frontier/memory limits. Retire plans
when their duel, turn or relevant observed state changes.

## Context, effects and hidden information

`SetCard` sets `Type`, `Card`, `ActivateDescription` and `CurrentTiming` for the
candidate currently being evaluated. Only the handler and its synchronous helpers
may rely on those fields. Selection and lifecycle callbacks must use their own
arguments, chain snapshots or narrowly maintained prompt state.

- `Bot`/`Enemy` are local `Duel.Fields[0]`/`Fields[1]`; use existing player-number
  conversion rather than assuming the bot occupies a particular server seat.
- Unknown identities (`Id == 0`, `Data == null`, `Name == null`) are normal.
  Never inspect or infer hidden opponent identities from slots or private state.
- `Bot.Deck` contains hidden placeholders. Read its count when appropriate, but
  use `HasInDeck`/`GetCardCountInDeck` for own-deck identities. An inactive tag
  teammate's deck is not a queryable source of card identities.
- Prefer existing field/card/helper APIs over repeated scans and raw bit masks.
  Read current levels, types, positions and negation from observed dynamic state.
- `Util.GetStringId(id, offset)` and Lua `aux.Stringid` encode `id * 16 + offset`.
  Offset zero corresponds to `texts.str1`; it is a prompt-string offset, not an
  effect paragraph number. Check the matching Lua call and database text.
- A description of `-1` means unknown. Distinguish effects by reliable location,
  event and phase context when available; do not silently interpret it as effect
  zero or use `ActivateDescription` to answer an effect's later option prompt.
- Compare CurrentCode for current card names, including effects that change
  a name. Compare the activation snapshot when the question concerns a past link.
- Maintain turn, chain, summon-attempt and usage state at the corresponding
  lifecycle hook, including `OnMove` when necessary. Preserve relevant base hooks.
  Do not clear `CurrentChain`, chain targets or other protocol-owned collections
  merely to hide stale callback context.

## Card identity and names

Use the non-alternate artwork ID for executor registrations, effect IDs,
card constants and deck counts. Use these comparisons for different questions.

| Question | Comparison |
| --- | --- |
| Which card implements this effect? | ClientCard.Id or IsCode(id). Alternate art shares the ID. Tokens also match their rule name via IsCode. |
| Does this material currently have the required name? | CurrentCode, including temporary renaming. Lua Card.IsCode generally asks this question. |
| What is the original name for a negate? | OriginalCodeRule, or ActivateOriginalCodeRule on the chain snapshot. Use HasInDeckByOriginalCodeRule to check the deck by that name. |
| Which card activated? | ChainInfo.IsActivateCode(id) uses ActivateId. RelatedCard can change after activation. |
| Which exact printing was sent? | RawId, ActivateRawId and RawOverlays preserve the wire values. Prefer OverlayCount and Overlays for decisions. |

An alias can represent artwork or a distinct script with the same rule name.
Use Game/CardIdentity.cs and the configured database. Keep Alias and
IsOriginalCode available for older local executors.

## Selection ownership

Selection queues are not inherently bound to a unique effect/chain link. Their
order must match the actual script's cost, target, material and resolution
prompts. Use the scripts loaded by the configured host, not an unpinned online
copy or printed text alone.

For predictable prompts, queue `SelectCard` before `SelectNextCard`/`SelectThirdCard`
only when accepting the action. For contextual prompts, use the matching callback.
Choose one owner for each prompt; returning a callback selection while leaving a
duplicate preselection queued can contaminate a later effect.

- Inside OnChaining(player, card), use those arguments for the new link.
  GameBehavior appends it after this callback. GetCurrentChainCard() still
  points at the previous link or returns null on the first link.
- At activation/cost/target time, identify the latest chain card with
  `GetCurrentChainCard`, and check its controller plus the actual hint/zones.
- During resolution, use `GetCurrentSolvingChainInfo` and its activation snapshot
  (`ActivatePlayer`, `IsActivateCode`, `ActivateLocation`, description). Use
  `RelatedCard` only when a live reference is needed. The newest chain link is
  not necessarily the link currently resolving.
- Mandatory triggers can bypass activation handlers and `OnSelectChain`, notably
  a single forced offer. Their actual selection callbacks must work without
  flags or queues that would have been set by an activation predicate.
- Return distinct objects from the offered list, respecting `min`/`max`. Empty
  cancellation requires `cancelable == true`. If a prompt is not owned by this
  effect, return the appropriate base/null fallback.
- Return an offered option's index from `OnSelectOption`. `OnSelectPlace` returns
  a mask intersecting `available`; queuing a future place is not that response.
- The accepted `SpellSet` candidate is the card being set; selecting a different
  card does not change it. Material choices must also obey the actual offered
  candidates and server constraints.

## Registration, core changes and validation

Keep `[Deck("ExternalName", "AI_FileName", "Level")]` unique and paired with
`Decks/AI_FileName.ydk`. Only `Level == "Normal"` enters the default random pool;
`Easy`, `NotFinished` and `Test` registrations are explicit choices. Update the
localized rosters and dialogs with the completed executor, keeping the original
resource provenance. Run the roster checks before publishing.

Review Solo difficulty after each executor improvement. Compare actual shuffled
Arena matches against several opponents, including the previous version where
available. Record opponent mix, sample sizes and limitations in the deck guide.
Promote the bot when the evidence supports it. Keep the same difficulty in
every locale and verify the corresponding random pool and catalog. A passing
opening, file length or card count alone cannot establish a higher level.

Deck, enum, `.ydk` and dialog globs already exist. Other new core source requires
explicit project inclusion. Read registration order, overrides and relevant
neighboring implementations before modifying an executor. Avoid unrelated
reordering or formatting. Use database fields rather than duplicating static
card data, except IDs and necessary strategic classifications.

Protocol changes require evidence for field order, integer width, controller
conversion and response encoding. Check enums, message registration, state
updates and response paths together. Preserve enum bitwise semantics. Review
multiple callers and fallback behavior when shared AI or selection code changes.

Build Debug and Release Any CPU for executor changes. Use `Debug=True` for action
and movement logs, recording the phase, chain, offered candidates and selected
handler. Runtime checks need the selected `cards.cdb`, SQLite libraries, decks
and dialogs. There is no standalone Tests project; do not restore one. Focused
harnesses, native Lua-backed fixtures and Arena comparisons establish different
facts; do not substitute a compilation or process exit for gameplay evidence.

Use C# 6 for new code: no local functions, tuple types, inline out declarations,
pattern matching or default literals. LINQ, lambdas, `?.` and `??` are available.
Use UTF-8/CRLF, four spaces and Allman braces; preserve unrelated existing BOMs.
Keep helpers purposeful. Preserve user changes, use explicit staged paths and
follow the enclosing workspace's commit/push instructions. Update existing docs
instead of adding unsolicited standalone design documents. Read applicable
`AGENTS.local.md` and `AGENTS.user.md` when present.

## Review WindBot updates

Use the [import receipt](executor-provenance.json) as the review cursor. Begin at
`windbot_sync.last_reviewed`, even if an earlier revision was ported later.
Read `reconsidered` alongside historical skips. The roster discovery, masked
Arena traces and in-memory challenge adaptations have separate local commits.

From the workspace root with Git and PowerShell, check that the read-only sibling
[IceYGO/windbot](https://github.com/IceYGO/windbot) checkout's local `master`
matches the remote tip before listing new changes.

```powershell
$sync = (Get-Content -Raw WindBot/executor-provenance.json | ConvertFrom-Json).windbot_sync
git -C ../windbot ls-remote origin refs/heads/master
git -C ../windbot rev-parse master
git -C ../windbot log --reverse --oneline "$($sync.last_reviewed)..master"
git log --first-parent --format="%h %s %(trailers:key=WindBot-Upstream,valueonly)" --grep="^WindBot-Upstream:"
```

1. Compare each diff against local gameplay, traces, launch options and
   [executor names](#executor-names-across-imports). Respect `excluded_commits`
   and `preserve_local_paths`. Leave `52f273f` out, preserve the local Blue-Eyes
   work and keep the Voiceless Voice executor and deck intact in mixed commits.
2. Port each accepted revision in its own local commit. Keep its original author,
   full `WindBot-Upstream:` SHA and a description of local adaptations. Follow
   the [changelog rules](../CONTRIBUTING.md#record-each-change). Keep local
   improvements in separate commits.
3. Build Debug and Release, run the affected checks and [preview the Solo sync](README.md#sync-the-mdpro4-solo-bots).
   Record the range, source-to-local mappings, adaptations and skip reasons in
   `windbot_sync.reviews`. Update the tip fields after accounting for the whole range.

### Executor names across imports

Look up former names in [`DeckAliases`](Game/AI/DecksManager.cs) and
[`RENAMED_DECKS`](Tools/Sync/rosters.py). Apply patches to the current
`<Name>Executor.cs` and `AI_<Name>.ydk`. Old `Deck=` values resolve to the
current registration without a second random-pool entry. Explicit `DeckFile`
paths still need an existing file.

Keep both maps in sync. The Solo migration preserves Unity asset GUIDs and
retires only known copies of the old source and deck. Reconcile local edits
or metadata conflicts reported by the preview. From the workspace root,
run `python -m unittest discover -s WindBot/Tools/Sync` to check both maps
against the shipped registrations and resources.

## Guidance origin

The detailed architecture and callback guidance above is translated and adapted
from the user-selected `D:/Programs/GitHub/windbot/AGENTS.md` (last recorded file
commit `3ac567cad95d0b2d3cedaefa14937e1660e72e33`, imported file SHA-256
`6261d7e4c834ae8bc96a2af3bf20c0140ddad1b2a4e04cad6a1567cfd6c15d27`).
Reviewed the changes through IceYGO/windbot
444050497e72df91b46ffc71a1144f19290faa46 for callback timing and card identity.
This version retains our RDA planning, separate SKYNET/Arena ownership, explicit
resource imports, validation tools and repository commit/push requirements.
