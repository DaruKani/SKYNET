# SS-RL-055 — Opponent-turn Game8 continuation is a conditional interaction plan

Reference: https://game8.jp/yugioh-masterduel/424029 (opponent-turn continuation, updated 2026-12-04).
Do not confuse an opponent Main Phase with the executor's own-turn Main predicate.

## Goal and decisions
- Preserve Zero and live backrow while the opponent has not committed a meaningful play. Do not spend Zero simply because a chain or monster exists.
- When a legal split answers a committed material/engine threat, pending removal, or dangerous attack, compare it with Anchor, Fallen and other offered responses. Count the removal as material denial, not as an automatic negate.
- After Zero actually summons the two pilots, use Lemnisgate only against meaningful legal targets. Recycle three pairs for two useful bounces when available; prefer two pairs for one useful bounce and preserve scarce engine resources.
- After the recycle actually resolves and the pilots remain on the field, Raye can tag Amatsu before a future opponent monster activation. Do not claim that a tag chained to an already activated effect can rewrite that effect retroactively.
- When the native Lemnisgate grave trigger is offered on the Amatsu summon, retain it for Raye's revival unless there is a survival emergency. When the opponent destroys Amatsu and Raye's revival is actually offered, use a legal revival edge.
- Once Raye and Roze are actually present and the native grave trigger is offered, prefer a legal Raye+Roze -> Zeke edge that removes a real public threat. Bind the actual materials, zone and banish target. Do not use the grave trigger without a worthwhile legal continuation.
- Release the reference line on changed resources, locks, negation, missing native offers or higher-priority survival decisions. Guided Beam and the existing reaction portfolio remain in use.

## Regression and acceptance
SkyStrikerOpeningRegression.cs exercises the actual reaction candidate generator and native-trigger Action Model with the Game8 board inventory, empty opponent field (Pass), two publicly known threats (six recycled cards, two bounces), quiet Amatsu window, preservation of the grave trigger before revival, and a legal Zeke witness after revival. The fixture advances by explicit observed-state changes, not a mock duel engine.

This is not an end-to-end engine replay. Compile and run the regression, then use a real controlled duel/replay to verify the core offers, chain timing, selections, Amatsu effect replacement, Raye revival, Zeke material/target prompts and actual resolutions before declaring the opponent-turn line validated.
