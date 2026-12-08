#!/usr/bin/env python3
"""Extract reproducible public-state decision evidence; candidates are NOT misplay labels."""
import argparse
from collections import Counter, defaultdict
import hashlib
import json
from pathlib import Path
import re
import zipfile

DUEL = re.compile(r'/seat-\d+-SkyStriker2026/Duel-\d+\.log$')
ACCEPT = re.compile(r'#\d+ accept (\w+) card=(\d+)')
RANK = re.compile(r'planner ranked offer rank=(\d+) (\w+) card=(\d+).*? objective=(\w+)')
FIELD = re.compile(r'(?:^| )([A-Za-z][A-Za-z0-9]*)=([^ ]*)')
SKY = {63166095, 9726840, 34433770, 52340444, 98338152}
LINK = {63288573, 8491308, 90673288, 76072561, 75147529, 63013339, 98462037, 25072579}
KEY = SKY | {32807846, 26077387, 37351133, 98829635, 24299458, 30271097, 65681983}
TRIO = {32807846, 26077387, 63166095}

def ids(value):
    return [int(s.split('@', 1)[0]) for s in value.split(',') if s.split('@', 1)[0].isdigit()]

def fields(line):
    return dict(FIELD.findall(line))

def audit(path):
    counts, samples = Counter(), defaultdict(list)
    def mark(key, member, line_no, line, **facts):
        counts[key] += 1
        if len(samples[key]) < 12:
            samples[key].append(dict(member=member, line=line_no, text=line, **facts))
    with zipfile.ZipFile(path) as z:
        names = sorted(n for n in z.namelist() if DUEL.search(n))
        for member in names:
            own_turn = None
            prev_link = None
            recent_accept = None
            last_rank = None
            prior_goal = None
            hostile_chain = None
            checked_trio = set()
            for ln, line in enumerate(z.read(member).decode('utf-8', errors='replace').splitlines(), 1):
                d = fields(line)
                if 'UNMODELED_ROOT ' in line:
                    mark('unmodeled_root', member, ln, line)
                if 'UNMODELED_ACTION ' in line:
                    mark('unmodeled_action', member, ln, line)
                if 'KB revision mismatch' in line:
                    mark('kb_revision_mismatch', member, ln, line)
                if 'BFS depth limit=' in line and 'limited=True' in line:
                    mark('bfs_limited', member, ln, line)
                if 'chainAdd ' in line:
                    prev_link = None
                    if d.get('player') == '1':
                        hostile_chain = d.get('card')
                        prior_goal = None
                if 'chainEnd' in line or '(Chain End' in line:
                    hostile_chain = None
                if ' attack ' in line or 'direct attack!!' in line:
                    prev_link = None
                rank = RANK.search(line)
                if rank:
                    last_rank = (rank.group(2), int(rank.group(3)), rank.group(4), ln)
                if 'planner ranked result' in line and 'accepted=False' in line:
                    mark('ranked_rejected', member, ln, line, rank=last_rank)
                match = ACCEPT.search(line)
                if match:
                    kind, card = match.group(1), int(match.group(2))
                    hand, gy = ids(d.get('hand', '')), ids(d.get('gy', ''))
                    turn, phase = d.get('turn'), d.get('phase')
                    if turn != own_turn:
                        prev_link, prior_goal, own_turn = None, None, turn
                    if TRIO.issubset(hand) and card in TRIO and phase == 'Main1' and turn not in checked_trio:
                        checked_trio.add(turn)
                        mark('trio_first_' + str(card), member, ln, line)
                    if kind == 'SpSummon' and card in LINK:
                        if card == 63288573 and not SKY.intersection(gy):
                            mark('kagari_no_sky_spell_pre_summon', member, ln, line)
                        if prev_link and prev_link[0] in ids(d.get('field', '')):
                            mark('consecutive_link_candidate', member, ln, line, previous=prev_link)
                        prev_link = (card, ln)
                    else:
                        prev_link = None
                    if kind == 'Activate' and card in (14558127, 65681983) and hostile_chain == '70368879':
                        mark('response_to_upstart', member, ln, line)
                    if kind == 'Activate' and card == 23434538 and phase == 'Draw' and d.get('enemyHandCount') == '0':
                        mark('maxx_empty_hand_draw_phase', member, ln, line)
                    if last_rank and last_rank[:2] == (kind, card):
                        if prior_goal == 'Win' and last_rank[2] not in ('Win', 'ContestedWin'):
                            mark('win_goal_downgrade_candidate', member, ln, line, rank=last_rank)
                        prior_goal = last_rank[2]
                    recent_accept = (card, d, ln)
                if 'select chain=' in line and d.get('player') == '0':
                    chosen, offered = ids(d.get('chosen', '')), ids(d.get('offered', ''))
                    if d.get('source') == '9726840' and d.get('hint') == '504' and KEY.intersection(chosen):
                        mark('linkage_key_fuel_candidate', member, ln, line, acceptance=recent_accept, alternatives=offered)
                    if d.get('source') == '30271097' and d.get('hint') == '502' and '@SpellZone:' in d.get('chosen', ''):
                        mark('fallen_backrow_candidate', member, ln, line, acceptance=recent_accept)
                if 'spell column=' in line:
                    counts['spell_column_choices'] += 1
                    if d.get('column') in d.get('negated', '').split(','):
                        mark('selected_known_negated_column', member, ln, line)
    return {'schema': 1, 'source': path.name, 'sha256': hashlib.sha256(path.read_bytes()).hexdigest(),
            'duel_logs': len(names), 'counts': dict(sorted(counts.items())),
            'examples': dict(sorted(samples.items())),
            'limitations': ['Counts are diagnostic candidates, not confirmed misplays.',
                            'Observed accepted actions do not establish unseen legal choices or full native replay state.',
                            'Consecutive links may be deliberate materials; pre-summon grave state is not post-trigger state.']}

def main():
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument('archive', type=Path); p.add_argument('--output', type=Path, required=True)
    p.add_argument('--baseline', type=Path)
    args = p.parse_args()
    report = audit(args.archive)
    if args.baseline:
        old = json.loads(args.baseline.read_text(encoding='utf-8'))
        report['comparison_per_100_duels'] = {k: round(100 * report['counts'].get(k, 0) / max(1, report['duel_logs']) - 100 * old['counts'].get(k, 0) / max(1, old['duel_logs']), 3) for k in sorted(report['counts'].keys() | old['counts'].keys())}
    args.output.parent.mkdir(parents=True, exist_ok=True)
    args.output.write_text(json.dumps(report, indent=2, ensure_ascii=False), encoding='utf-8')
    print(json.dumps({k: report[k] for k in ('source', 'sha256', 'duel_logs', 'counts')}, indent=2))

if __name__ == '__main__':
    main()
