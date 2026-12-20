"""Locate decisions worth reviewing in complete Sky client logs, including wins."""
import argparse
import hashlib
import json
import re
from collections import Counter
from pathlib import Path

TURN = re.compile(r"\bQA_TURN (\d+) ([01])\s*$")
LIVE_TURN = re.compile(r"\bturn start=(\d+) player=([01])\s*$")
LAB_TURN = re.compile(r"\bSKY26_TURN (\d+) ([01]) ")
RULE = re.compile(r"\bSKY26_STEP ([0-9a-f]{64}) (\S+) (\d+) (\d+(?:,\d+)*)(?=\s|$)")
EMBEDDED_RULE = re.compile(r"\brule site=(\w+) normal=(\d+) chosen=(\d+)")
GOAL = re.compile(r":goal\] \d+/[01]/\w+/(\w+)")
PHASE = re.compile(r"\(Go to (\w+)\)")
ACTION = re.compile(r"#\d+ (?:accept|observed) (\w+) card=(\d+)")
LINK = re.compile(r"chainAdd index=(\d+) player=(\d) card=(\d+)")
READ = re.compile(r"live response card=(\d+) possible=(.+?) interrupt=True")
OUTCOME = re.compile(r"live result link=(\d+) card=(\d+) negated=(\w+) possible=(.+?) movement=([\w, ]+)")
DRAW = re.compile(r"\(0 draw (\d+) card\)")
MOVE = re.compile(r"\(0 's .*? from (\w+) move to (\w+)\)")
END = re.compile(r"Duel finished against .*?, result: (Win|Lose|Draw)\s*$")
ATTACK = re.compile(r"\(0 's .*? attack  1 's | direct attack!!\)")
MAINS = {"Main1", "Main2"}
PLAY = {"Activate", "Summon", "SpSummon", "Repos"}


def digest(text):
    return hashlib.sha256(text.encode("utf8")).hexdigest()


def frozen_rules(executor):
    text = executor.read_text(encoding="utf-8-sig")
    body = text.split("// SKY2026_RULES_BEGIN")[1].split("// SKY2026_RULES_END")[0]
    rows = re.findall(r'"([xg][0-9a-f]{64}:\d+)"', body)
    mapping = dict(row.split(":") for row in rows)
    if not rows or len(mapping) != len(rows):
        raise ValueError("Expected a nonempty, unique set of embedded Sky choices")
    return digest("\n".join(rows)), mapping


def audit(path, frozen=None):
    # Event selection does not consult the final result.
    events, totals = [], Counter()
    turn, own, phase = 0, False, None
    previous_link = pending_read = last_set = first_negate = battle = None
    started_main = False
    lock = None
    finish = None
    verified = False
    deck_file = path.parent.parent / "0.ydk"
    remaining = None
    if deck_file.exists():
        parts = deck_file.read_text(encoding="utf-8-sig").partition("#main")[2].partition("#extra")[0]
        remaining = sum(line.strip().isdigit() for line in parts.splitlines()) or None

    def flag(kind, number, **info):
        events.append(dict(kind=kind, turn=turn, line=number, **info))

    def end_turn():
        if battle:
            flag("battle_without_attack", battle)
        if first_negate:
            flag("no_followup_after_negate", first_negate)
        if pending_read:
            flag("no_immediate_reply", **pending_read)

    with path.open(encoding="utf-8-sig", errors="replace") as stream:
        for number, line in enumerate(stream, 1):
            if frozen and "SKY26_BEGIN " in line:
                if verified or line.split("SKY26_BEGIN ", 1)[1].split() != [frozen[0], "wind26"]:
                    raise ValueError(f"{path}:{number} expected one matching frozen model without trials")
                verified = True
            marker = TURN.search(line) or LIVE_TURN.search(line) or LAB_TURN.search(line)
            if marker:
                if turn == int(marker[1]):
                    continue  # A QA and a lab trace can describe the same turn.
                lock = None
                end_turn()
                turn, own = int(marker[1]), marker[2] == "0"
                previous_link = pending_read = last_set = first_negate = battle = phase = None
                started_main = False
                if own:
                    totals["own_turns"] += 1
                continue
            if ":RDA] score=" in line:
                totals["planned_routes"] += 1
                if "battleDamage=0 " in line:
                    totals["no_prepared_damage"] += 1
            if ":plan] outcome=Unmodeled " in line:
                totals["unmodeled_prompts"] += 1
            if ":plan] outcome=NoImprovement " in line:
                totals["no_improvement"] += 1
            if "Linkage pending source=" in line or "Linkage reuse source=" in line:
                totals["linkage_attempts"] += 1
            if "live result link=" in line:
                totals["lua_results"] += 1
            goal = GOAL.search(line)
            if goal:
                totals["goal_" + goal[1]] += 1
            lab = RULE.search(line)
            if frozen and "SKY26_STEP " in line and not lab:
                raise ValueError(f"{path}:{number} malformed choice")
            embedded = EMBEDDED_RULE.search(line)
            if lab or embedded:
                if lab:
                    totals["lab_choices"] += 1
                    node, site, chosen, offers = lab.groups()
                    offered = offers.split(",")
                    normal = offered[0]
                    if frozen:
                        # Replay the recorded offer only. The current planner may
                        # reach a different position or produce different offers.
                        rules = frozen[1]
                        key = "x" + node if "x" + node in rules else "g" + digest(site)
                        choice = rules.get(key)
                        expected = choice if choice in offered else normal
                        if not verified or expected != chosen:
                            raise ValueError(f"{path}:{number} recorded {chosen}, expected {expected}")
                        totals["verified_choices"] += 1
                        if choice in offered:
                            totals["exact_match" if key.startswith("x") else "context_match"] += 1
                else:
                    site, normal, chosen = embedded.groups()
                if normal != chosen:
                    flag("policy_change", number, site=site.split(".")[0], normal=int(normal), chosen=int(chosen))
            if own and "(MonsterZone 's Sky Striker Ace = Zero become target)" in line:
                lock = number
            if own and "TFTV destroy=0 revive=0 activate=False" in line and lock:
                flag("review_removal_after_zero_target", number, target_line=lock)
                lock = None
            marker = END.search(line)
            if marker:
                finish = marker[1]
                continue
            marker = PHASE.search(line)
            if marker:
                phase = marker[1]
                last_set = None
                if own and phase == "BattleStart":
                    totals["battle_entries"] += 1
                    battle = number
                continue
            if remaining is not None:
                draw = DRAW.search(line)
                move = MOVE.search(line)
                if draw:
                    if own and remaining <= 6 and phase != "Draw":
                        flag("thin_deck_draw", number, estimate=remaining, drawn=int(draw[1]))
                    remaining -= int(draw[1])
                if move:
                    remaining += int(move[2] == "Deck") - int(move[1] == "Deck")
            if own and ATTACK.search(line):
                totals["attacks"] += 1
                battle = None
                first_negate = None
            if own and phase in MAINS and "chainResult reportedNegated=True" in line:
                if not first_negate:
                    totals["interrupted_sequences"] += 1
                    first_negate = number
            action = ACTION.search(line)
            if own and action and phase in MAINS:
                kind, card = action[1], int(action[2])
                if not started_main and kind in PLAY.union({"SpellSet", "MonsterSet"}):
                    started_main = True
                    totals["active_main_turns"] += 1
                    if kind in {"SpellSet", "MonsterSet"}:
                        flag("set_first", number, card=card)
                if kind in PLAY:
                    if last_set:
                        flag("play_after_set", last_set[0], set_card=last_set[1],
                             next_action=kind, next_card=card, next_line=number)
                    first_negate = last_set = None
                elif kind in {"SpellSet", "MonsterSet"}:
                    if not last_set:
                        totals["set_groups"] += 1
                        last_set = (number, card)
            link = LINK.search(line)
            if link:
                index, player, card = map(int, link.groups())
                consecutive = previous_link and index == previous_link[0] + 1 and index > 1
                if pending_read and not (consecutive and player == 0):
                    flag("no_immediate_reply", **pending_read)
                pending_read = None
                if consecutive and player == 0 and previous_link[1] == 0:
                    flag("own_successive_links", number, first=previous_link[2], second=card, link=index)
                previous_link = (index, player, card)
            read = READ.search(line)
            if read and previous_link and previous_link[1] == 1 and previous_link[2] == int(read[1]):
                if not pending_read:
                    totals["interrupt_assessments"] += 1
                    pending_read = dict(number=number, card=int(read[1]), possible=read[2])
            outcome = OUTCOME.search(line)
            if outcome:
                if pending_read:
                    flag("no_immediate_reply", **pending_read)
                pending_read = previous_link = None
                if outcome[3] == "False" and outcome[4] == "Unknown" and outcome[5].strip() != "Unknown":
                    flag("unpredicted_movement", number, card=int(outcome[2]), movement=outcome[5].strip())
    end_turn()
    if frozen and not verified:
        raise ValueError("Missing frozen model identity in " + str(path))
    if not turn or not finish:
        raise ValueError("Expected a completed Sky log with turn markers: " + str(path))
    return dict(path=str(path), result=finish, turns=turn, totals=dict(totals), events=events)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("logs", type=Path, nargs="+", help="One or more completed Sky client-0.log paths")
    parser.add_argument("--out", required=True, type=Path)
    parser.add_argument("--executor", type=Path, help="Verify recorded wind26 choices against embedded rules")
    args = parser.parse_args()
    frozen = frozen_rules(args.executor) if args.executor else None
    games = [audit(p, frozen) for p in sorted({p.resolve() for p in args.logs})]
    counts = {}
    for result in ("All", "Win", "Lose", "Draw"):
        group = [g for g in games if result == "All" or g["result"] == result]
        totals = Counter()
        for game in group:
            totals.update(game["totals"])
        counts[result] = dict(games=len(group), totals=dict(totals), events=dict(Counter(
            event["kind"] for game in group for event in game["events"])),
            games_flagged=dict(Counter(kind for game in group for kind in
                                       sorted({e["kind"] for e in game["events"]}))))
    args.out.parent.mkdir(parents=True, exist_ok=True)
    with args.out.open("x", encoding="utf8") as output:
        report = dict(counts=counts, games=games)
        if frozen:
            report.update(model=frozen[0], rules=len(frozen[1]))
        json.dump(report, output, indent=2, ensure_ascii=False)
        output.write("\n")
    print(json.dumps(counts))


if __name__ == "__main__":
    main()
