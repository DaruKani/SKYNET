# SS-RL-054 — Uninterrupted Game8 opening must be a GOAP contract

## Evidence
- Source: https://game8.jp/yugioh-masterduel/424029 (Engage one-card opening).
- Failure replay: SkyStriker2026-2026-12-09-15-28-37-73-6924.log, turn 1, lines 134–143, 164–166, 186–209, 229–261.
- Build: ac1afc47335734d61ad5bea1498565de800b6120.
- Hand: Engage, Linkage, Raye, Roze, Pot of Desires; opponent has no field or resolved interruption.
- Old plan: Normal Raye -> tag Shizuku -> Engage/Drones search -> Kagari using Shizuku -> Amatsu -> Hayate -> Linkage/Zero; actual play diverged because Drones bypassed the plan in a quiet chain window.
- Ended with Zero + Lemnisgate, only two GY spells and no Anchor. A win against Mokey Mokey does not make this a correct combo.

## Reason learned
GOAP must select the concrete endboard and its enabling resources before search. The reference opening was previously only a ranking hint. Recovery bonuses overwhelmed the marginal cost of Extra Deck cards and extra steps. A high-scoring partial route is not a valid opening substitute.

## Executable policy
1. On an uninterrupted first turn, fit the COMPLETE Game8 line through the native offered root and production Action Model.
2. Engage -> Hornet Drones -> Token -> Kagari (recover Engage) -> Engage (search Linkage) -> Hayate -> Linkage (send Hayate, summon Zero; search Engage from Deck) -> Engage (search Lemnisgate and draw) -> set Lemnisgate.
3. If Linkage is already available, the second Engage searches Widow Anchor instead when missing; set Anchor as well. Do not duplicate a card already available when a better legal search exists.
4. Do not consume Normal Summon, hand pilots, Shizuku, Amatsu, Camellia or Zeke to reach the same endboard. Do not activate hand Roze just to increase body count or activate Desires for unnecessary speculative draws.
5. Require Zero in EMZ, actual set Lemnisgate, Kagari and Hayate in GY, at least three Sky Striker spells in GY; confirm pilot access and the three recycle pairs for two bounces. Unknown draws may create a conditional plan; verify the observed draw before claiming the split is live.
6. Stop once the opening contract is reached. No generic beam score may replace a complete safe reference line. If a required native offer disappears, a real interruption resolves or an actual resource is unavailable, release the contract and repair from observed state; never pretend the original combo resolved.
7. Quiet fast-effect Drones/Raye and optional hand Roze must not bypass a selected opening plan.

## Regression
WindBot/Tests/SkyStrikerOpeningRegression.cs calls the compiled executor's MainRoutes, production RouteEdges and FitGame8Opening with the exact logged hand and the one-card opener. Checks ordered actions, search variants, three Extra cards spent, four GY spells, one unknown draw, preserved normal/tag/hand pilots, actual backrow, completed-goal Pass, and release under resolved draw/search locks. The local build verifier runs it before a Rebuild duel. This is an offline model/selection regression, not a replacement for engine replay or live opponent-turn verification.

## Scope
Reference-route precedence is implemented for an uninterrupted opening with a legal complete model witness. Other hands, disrupted openings and later turns still use the existing fallback planner. Full opponent-turn follow-up of the Game8 line remains a separate engine replay acceptance condition. Do not mark this case passed without executing the compiled test.
