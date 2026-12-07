# SKYNET shared card knowledge

`cards.json` schema 1 holds reviewed effect profiles. `observations/` holds replay evidence and strategic hypotheses, not automatic rules. Card IDs identify records; effect descriptions distinguish activations. `sha` is the Git blob SHA-1 of the reviewed Lua source, not a guarantee of the live duel version.

## Runtime
SkyStriker v27 looks for `Knowledge/cards.json` relative to its executable and working directory (including ancestors), or an explicit `SKYNET_KB_PATH` file. Keep the Knowledge directory beside the deployed bot when distributing outside the repository. No MDPro4 path is needed to read the KB. A live script is preferred on a hash mismatch; a matching script can use the reviewed profile. Without a live script, profiles are version-unverified hypotheses and must not prove a continuous restriction or a harmless effect. Script hashes currently use UTF-8 decoded text; BOM or encoding differences can cause conservative mismatches.

## Contribution workflow
1. Record the executor commit, replay filename and exact line range in observations.
2. Review the actual effective Lua script, respecting expansion overrides. Record its provenance and Git blob hash. Distinguish event, activation description, condition, cost, target, operation, scope, duration and usage limit.
3. Add/update the reviewed profile only after checking evidence. Unknown conditions remain unknown. Do not convert replay outcomes into unconditional tactical rules.
4. Test matching and mismatching script versions and a missing script. Verify decisions against actual legal offers. Never inspect unrevealed opponent cards.
5. Other decks may consume the same JSON schema; no other executor has been integrated yet.

The reviewed overlay contains five cards and three replay observations. It is not a complete card database, a Lua VM, or an automatic learning pipeline. Runtime integration is currently SkyStriker-specific; deployment packaging and Android execution have not been validated.

## Bulk official KB (v28)
Run from the repository root:

```sh
python WindBot/Knowledge/build_kb.py --official /path/to/MDPro4/Data/script.zip --output WindBot/Knowledge/cards.generated.json
```

The builder intentionally ignores every expansion and custom script. The generated table is a separate layer from `cards.json`; the reviewed overlay is preferred for matching hashes. V28 reads both tables automatically. Live scripts with different hashes take precedence, including expansion overrides at runtime. No live script is executed by the builder. All generated effects are unreviewed hypotheses; a hash match confirms script identity, not semantic correctness.

The supplied official archive was processed locally: 13,716 unique IDs, 30,506 extracted effect records, 135 IDs with no extracted registrations. All source hashes were verified. The generated JSON (34,270,514 bytes) is distributed separately, not committed through the current connector. Copy it to `WindBot/Knowledge/cards.generated.json` or regenerate it with the command above. The report is in `build-report.json`.
