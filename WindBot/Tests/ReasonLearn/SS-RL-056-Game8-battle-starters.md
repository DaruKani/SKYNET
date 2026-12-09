# SS-RL-056 — Prove the Game8 OTK before unnecessary Main1 conversion

Reference: https://game8.jp/yugioh-masterduel/424029 (Raye and Linkage OTK examples).

## Reason learned
A lethal line that starts with a normal summon or a set spell must be valued through its Battle Phase continuation. An empty monster zone after setting Linkage fuel is a valid battle preparation, not proof that the route failed. The existing finish Action Model has the required summon/attack/search transitions; expose the actual witness and use it for GOAP selection before generic beam expansion on an unobstructed board.

## Reference goals
- Raye opener: preserve normal summon for Raye, attack, tag Zero, recover/search Linkage, attack, Linkage into Kagari, recover Linkage, attack, Linkage into Hayate and attack. Reference base route 8500 damage.
- Linkage opener: set expendable legal fuel (including a spare Linkage if another copy is live), enter battle, summon Kagari and recover Linkage, attack, convert into Zero, attack, preserve Zero's shared HOPT for the split, attack with Raye and Roze, then tag Raye into Hayate for lethal. Reference base route 8000 damage.
- A complete legal modeled lethal is required before selecting a Game8 preparation. No fixed damage shortcut, no optimistic draws, no premature Main1 conversion. Verify the native root; after each real effect, recompute from actual state.
- If public disruption, draw pressure, replacement, locks or insufficient resources invalidate the route, ordinary Guided Beam / recovery planning remains authoritative.

## Regression and acceptance
Tests call production MainRoutes and FinishChoose, assert the native starter and exact ordered witness (with pilot attack order allowed to vary), projected lethal, Battle entry and shared Zero HOPT. Also tests duplicate Linkage fuel and additional first-turn Drones-in-hand opening variant.

Compile the regression against the Release binary and run it before Arena. These are production model/selection checks, not proof of live engine timing or a universal OTK guarantee.
