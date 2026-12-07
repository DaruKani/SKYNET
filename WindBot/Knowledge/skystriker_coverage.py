#!/usr/bin/env python3
"""Audit the current SkyStriker deck against the effective official Lua.
This inventory is NOT proof of semantic or runtime coverage. The release check
requires independent case evidence for every registration and named extra mode.
"""
import argparse
from collections import Counter
import hashlib
import json
from pathlib import Path
import sys

from build_kb import analyze, load, sha, source_fingerprint

HERE = Path(__file__).resolve().parent
ROOT = HERE.parent
DECK = ROOT / "Decks/AI_SkyStriker2026.ydk"
EXECUTOR = ROOT / "Game/AI/Decks/SkyStriker2026Executor.cs"

# Additional cases within a single registration, including restrictions and
# dynamic consequences not captured as initial effect registrations.
MODES = {
    26077387: ["tag", "revive", "tribute_then_negate"],
    37351133: ["hand_normal_trigger", "hand_special_trigger", "grave_revive",
               "optional_non_target_negate", "decline_negate"],
    73642296: ["grave_relevant_negate", "hold"],
    14558127: ["deck_effect_negate", "hold"],
    23434538: ["each_special_summon_draw", "opponent_turn", "hold"],
    94145021: ["after_search", "both_players_lock", "hold"],
    35261759: ["banish_ten_draw_two", "negated_after_cost", "deckout_hold"],
    63166095: ["search_monster", "search_spell", "draw_at_three", "below_three"],
    20508881: ["draw_then_discard", "no_eligible_discard", "search_mode",
               "destruction_reset", "independent_mode_limits"],
    25311006: ["draw", "steal", "hand_shuffle", "activation_condition"],
    30271097: ["destroy_extra_cost", "revive_own", "revive_enemy",
               "destroy_own", "negated_after_cost"],
    34433770: ["equal_pairs", "one_pair_no_bounce", "two_pairs_one_bounce",
               "three_pairs_two_bounces", "more_pairs", "own_bounce",
               "opponent_bounce", "decline_bounce", "grave_link_own_turn",
               "grave_link_opponent_turn", "banish_cost"],
    9726840: ["hand", "set", "all_legal_fuel", "send_to_grave_required",
              "light_dark_boost", "extra_deck_lock", "negated_keeps_fuel"],
    52340444: ["token", "three_spell_boost", "tribute_restriction"],
    32807846: ["search_raye", "search_roze", "search_after_normal"],
    70368879: ["draw", "opponent_lp_gain", "hold_for_lethal"],
    65681983: ["declare", "banish_from_deck", "duration", "both_players_same_name"],
    98338152: ["negate", "steal", "decline_steal", "return_at_end",
               "steal_as_material", "below_three"],
    24299458: ["one_target", "multiple_targets", "hand_cost", "field_cost",
               "response_type_lock", "half_attack", "negated_after_cost"],
    98829635: ["enemy_negate", "own_protection", "attack_lock", "immunity",
               "material_lock", "expiry", "monster_response_lock"],
    76072561: ["search_deck", "recover_grave", "decline_search", "split",
               "decline_destroy", "destroy_own", "destroy_enemy", "shared_limit",
               "cannot_link_material", "negated_after_tribute"],
    87746184: ["fusion_if_legal", "sent_this_turn", "add_fallen", "set_fallen"],
    78397661: ["temporary_banish_summon_if_legal", "grave_recycle_fusion",
               "bounce_own", "bounce_enemy", "return_to_field"],
    93039339: ["alternate_summon", "summon_lock", "attack_3000_lock",
               "detach", "bounce_own", "bounce_enemy"],
    98462037: ["summon_destroy_own", "summon_destroy_enemy",
               "send_self_below_four_spells", "battle_banish_spell_cost"],
    75147529: ["banish_enemy", "banish_own", "return_opponent_end",
               "boost_send_spell", "boost_send_monster", "boost_retained"],
    63013339: ["mill_spell", "mill_monster", "four_spell_limit",
               "grave_summon_to_enemy", "send_enemy", "return_control"],
    90673288: ["opponent_attack_defense_reduction", "end_search", "distinct_names"],
    63288573: ["attack_per_spell", "recover", "decline_recover"],
    8491308: ["direct_attack", "battle_mill", "mill_monster", "mill_spell"],
    25072579: ["rewrite_chain", "own_link_destroy", "battle_destroy_both",
               "opponent_turn", "independent_limits"],
}
SYSTEM_CASES = ["own_otk", "own_clear_and_control", "own_survive_and_recover",
                "opponent_interrupt_and_preserve", "opponent_next_otk",
                "actual_legal_roots", "all_selection_modes", "chain_responses",
                "pass_action", "replan_after_resolution", "imperm_columns",
                "no_hidden_information", "kb_automatic_refresh", "live_expansion_override",
                "all_action_routes", "debug_build", "release_build"]

def digest(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()

def deck_ids(path):
    cards = []
    for raw in path.read_text(encoding="utf-8-sig").splitlines():
        if raw.startswith("!side"): break
        if raw.strip().isdigit(): cards.append(int(raw))
    return Counter(cards)

def inventory(deck, official):
    counts = deck_ids(deck)
    scripts, _, _ = load(official)
    rows, required, absent = [], [], []
    for cid, copies in sorted(counts.items()):
        if cid not in scripts:
            absent.append(cid)
            continue
        card = analyze(cid, *scripts[cid])
        effects = []
        for ordinal, effect in enumerate(card["effects"]):
            key = f"{cid}:registration:{ordinal}:{effect['description']}:{effect['code']}"
            required.append(key)
            effects.append(dict(key=key, **effect))
        if not effects: absent.append(cid)
        modes = MODES.get(cid)
        if modes is None: absent.append(cid)
        cases = [f"{cid}:mode:{mode}" for mode in modes or []]
        required.extend(cases)
        rows.append(dict(id=cid,copies=copies,script_sha=card["sha"],
                         effects=effects,required_cases=cases,
                         extraction_warnings=card["unknownReasons"]))
    required.extend("system:"+case for case in SYSTEM_CASES)
    return dict(scope="official-only", deck_sha256=digest(deck),
                official_sha256=source_fingerprint(official),
                deck_cards=sum(counts.values()),unique_cards=len(counts),
                initial_registrations=sum(len(r["effects"]) for r in rows),
                missing_inventory=sorted(set(absent)),cards=rows,
                required_cases=required,
                note="Static extraction is provisional; native verification required.")

def validate(report, evidence_path, executor):
    evidence = {}
    if evidence_path and evidence_path.is_file():
        evidence = json.loads(evidence_path.read_text(encoding="utf-8"))
    expected = dict(deck_sha256=report["deck_sha256"],
                    official_sha256=report["official_sha256"],
                    executor_sha256=digest(executor))
    matches = all(evidence.get(k)==v for k,v in expected.items())
    observed = evidence.get("cases", {}) if matches else {}
    missing = [case for case in report["required_cases"]
               if observed.get(case,{}).get("passed") is not True
               or not observed.get(case,{}).get("native_log_sha256")]
    report["verification"] = dict(expected=expected,evidence_matches=matches,
                                  missing_cases=missing,
                                  passed=matches and not missing and not report["missing_inventory"])
    return report["verification"]["passed"]

def main():
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument("--official",type=Path,required=True)
    p.add_argument("--deck",type=Path,default=DECK)
    p.add_argument("--executor",type=Path,default=EXECUTOR)
    p.add_argument("--evidence",type=Path)
    p.add_argument("--report",type=Path)
    p.add_argument("--inventory-only",action="store_true")
    a=p.parse_args()
    report=inventory(a.deck,a.official)
    passed=validate(report,a.evidence,a.executor)
    if a.report:
        a.report.parent.mkdir(parents=True,exist_ok=True)
        a.report.write_text(json.dumps(report,ensure_ascii=False,indent=2)+"\n",encoding="utf-8")
    print("Deck:",report["deck_cards"],"cards /",report["unique_cards"],"unique IDs")
    print("Extracted initial registrations:",report["initial_registrations"])
    print("Required verification cases:",len(report["required_cases"]))
    print("Missing verification:",len(report["verification"]["missing_cases"]))
    print("Release gate:", "PASS" if passed else "NOT READY")
    return int(bool(report["missing_inventory"]) if a.inventory_only else not passed)

if __name__=="__main__":
    sys.exit(main())
