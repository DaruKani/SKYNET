# SS-RL-058 — Keep effect availability separate from combat restrictions

Zero's shared once-per-turn is separate from the ability to summon two monsters simultaneously. A group-summon lock prohibits split; it does not by itself prohibit Zero's search. Represent the two facts separately in the battle state and cache key. Recheck negated Raye, Roze, Zero, Kagari, Hayate and Linkage effects; count only currently available set Linkage copies and legal hand spell space.

A face-up attack-position Normal Monster with equal effective ATK may be removed by a mutual battle destruction. Simulate both losses, zero damage, and grave inventory. Bind against actual legal attack/target offers. Do not certify equal-ATK trades involving unmodeled floaters or destruction protection. A face-up defender gives no battle damage without piercing; never guess hidden DEF. Unknown or unsupported responses remain conditional.

Regression: actual turn-two hand, 1–5 blockers, face-up DEF, unknown DEF, equal-ATK trade. Keep all prior Game8 assertions.
