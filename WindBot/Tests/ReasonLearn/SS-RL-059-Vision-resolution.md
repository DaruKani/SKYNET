# SS-RL-059 — Radiant Typhoon Vision is a draw-then-discard effect

Reference: https://www.db.yugioh-card.com/yugiohdb/card_search.action?cid=21829&ope=2&request_locale=en

Draw two, then discard an eligible Radiant Typhoon or Quick-Play Spell; if none is present after drawing, discard the entire hand. Do not describe the discard as an activation cost or invent the drawn cards. The current deck has no separate Radiant Typhoon main-deck monster engine. A known eligible Quick-Play card after activation permits a conservative draw projection; otherwise the reference planner explicitly prunes the unproven draw instead of treating it as an unsupported effect or a guaranteed plus. Keep the actual native discard selection.

This is a conservative decision policy, not enumeration of all random draw outcomes. A future recovery search may evaluate the full-hand-loss risk, but it must not pretend an unknown draw is a guaranteed engine.
