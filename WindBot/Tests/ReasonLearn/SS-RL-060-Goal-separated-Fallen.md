# SS-RL-060 — Goal-separated guided beam and Fallen lifecycle

Observed in V4 log SkyStriker2026-2026-12-09-16-38-36-10-20636: a two-Fallen brick, Smoke Ball/Gigobyte attacks at high LP, two premium Extra Deck resources consumed. Both Fallen copies were drawn, so Albion could not fetch a third. Ecclesia was offered with no enemy field target, which should be a deliberate hold rather than misreported as an unsupported effect. The later Raye OTK was successful and remains a regression.

Rules: https://www.db.yugioh-card.com/yugiohdb/card_search.action?cid=22089&ope=2&request_locale=en and https://www.db.yugioh-card.com/yugiohdb/card_search.action?cid=22144&ope=2&request_locale=en.

- Preserve removal against nonthreatening attacks; actual survival, endangered engine or live opponent threat can justify it.
- Default Albion first when both Extra costs are available; an actual known pilot revival with another retained Fallen can justify Ecclesia first when Albion cannot search. Never invent an additional deck copy.
- Track Albion's pending End Phase search/set and Ecclesia's targeted recycle as actual resource transitions. Retain separate prospective access for the Fallen cycle. Own-field recycle targets are not certified by the conservative opposing-target model.
- On an empty face-up board and a native activation offer in opponent End Phase, restore a known pilot if Ecclesia is in GY and no independent starter is held. No blind activation without an actual offered effect.
- Keep the RDA-style guided beam (depth and widths unchanged), but reserve frontier slots per goal, distinguish first action, target and cost, and use objective proof before heuristic score. Same-goal resource dominance precedes numerical tie breaking.
- Regress the actual brick, harmless direct attacks, lethal exception, Albion deck accounting, Ecclesia inventory/recycle/HOPT, native revival and objective-before-score.

Scope: bounded search, conservative enemy/own-field revival and unknown effect coverage; not a guarantee of complete duel-engine legality or all-match optimality. No new numerical card weights for Fallen.

V5 build log 2026-12-09 17:43: Debug and Release compiled; original low-LP survival assertion failed. Gross danger used a minimum 1500 ATK threshold even when LP was below 1500. Actual lethal damage at the current battle must override conservation, including exactly equal LP and damage. Regression checks 1 LP, damage-1, damage, damage+1 and 8000 LP against the same low-ATK attacker; no original assertion removed. Defence-position damage without known piercing is not certified. Remaining tests after the original failure were not executed in that log.
