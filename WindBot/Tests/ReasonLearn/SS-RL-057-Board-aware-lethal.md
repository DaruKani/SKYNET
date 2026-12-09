# SS-RL-057 — Going second: verify the lethal goal before a control endpoint

Observed: SkyStriker2026-2026-12-09-16-15-23-04-16087.log, HEAD 338c5968, turn 2. Our six cards: Roze x2, Raye, Droplet, Talent, Vision. Opponent: one face-up Mokey Mokey (300 ATK), no backrow, four unknown hand cards.

Actual: Normal Raye -> optional Roze -> Link Zero -> Engage -> set Droplet -> Engage into Drones. Attack for 1700 and pass. Win only on turn 4. The search completed without a node/time limit. The previous reference OTK gate rejected ANY enemy field, and portfolio search projected combat only on the highest heuristic endpoint for each root.

Expected: Normal Raye, decline optional Roze, enter Battle, clear Mokey with Raye (1200), tag Zero and obtain Linkage, attack (2000), Linkage/Kagari/recover/attack (2500), Linkage/Hayate/attack (2500). Total 8200 if uninterrupted. The 300 damage cost is real, not an assumed empty field. Do not activate a redundant spell or convert Raye/Roze in Main1.

Implementation:
- Reference battle starter uses the public board and production Finish transitions. Unknown hand count alone is not a known counter. Public negation, unknown sets, floodgates, leave triggers, and draw pressure retain the contested planning path.
- A simple legal removal plus preparation may be evaluated before selecting a nonlethal fallback. Never steal a Normal Monster with Widow Anchor.
- Guided Beam stays in place. Probe diverse intermediate battle-ready states before control rank discards them, retain proven lethal goals, and do not continue spending through a safe lethal endpoint. Keep contested alternatives when interaction remains.
- Re-evaluate stale nonlethal suffixes after a real Main1 state change. Optional Roze is declined when the unchanged public board already has a proven lethal.
- Test the actual hand and board, 1–5 normal blockers, face-up DEF, unknown DEF, and a legal Fallen clear of Blue-Eyes before Raye. Test production models, not a hardcoded damage number alone.

Acceptance: compile and pass the new suite, then reproduce a controlled live duel. A bounded witness is conditional on actual engine offers and opponent responses; absence of a witness is not a mathematical proof that no OTK exists.
