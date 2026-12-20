"""Isolated script-backed decision fixtures; artificial setup/termination, not wins.

The fixture adds one test-only setup card. All real card Lua entries are copied
unchanged. Legal offers and subsequent resolution come from the selected server.
"""
import argparse
import json
from pathlib import Path
import shutil
import sqlite3
from types import SimpleNamespace
import zipfile
from skystriker_native_checks import load_module


def main():
    p = argparse.ArgumentParser(description=__doc__)
    for key in ('bot-exe', 'data-root', 'server', 'output-dir'):
        p.add_argument('--' + key, type=Path, required=True)
    subset = p.add_mutually_exclusive_group()
    subset.add_argument('--power-only', action='store_true')
    subset.add_argument('--fallen-only', action='store_true')
    subset.add_argument('--board-only', action='store_true')
    subset.add_argument('--feedback-only', action='store_true')
    a = p.parse_args()
    root = a.output_dir.resolve()
    root.mkdir(parents=True, exist_ok=False)
    repo = Path(__file__).resolve().parents[4]
    smoke = load_module('recovery_smoke', repo / 'SKYNET/Tools/Skynet/native_smoke.py')
    decks = load_module('recovery_decks', repo / 'WindBot/Tools/fixture_deck.py')
    binary = a.bot_exe.resolve(strict=True)
    shutil.copytree(binary.parent, root / 'runtime')
    setup = Path(__file__).with_name('skystriker_recovery_fixture.lua').read_text(encoding='utf-8')
    results = {'kind': 'native offers/resolution; artificial initial state and termination; not strength',
               'binarySha256': smoke.digest(binary), 'fixtureSha256': smoke.digest(Path(__file__).with_name('skystriker_recovery_fixture.lua')),
               'sourceScriptSha256': smoke.digest(a.data_root / 'script.zip'), 'cases': []}
    for number, name in enumerate(('duster-snow', 'ultimate-lumina', 'ultimate-michael',
                                 'multi-attacker-lethal', 'lemn-free-battle', 'ultimate-mill-hold',
                                 'power-lethal', 'power-draw', 'power-hold', 'power-disable',
                                 'fallen-winda', 'fallen-short', 'fallen-protected',
                                 'lemn-chaos-max', 'zero-set', 'rank-v-clear', 'pilot-clear', 'roze-recover',
                                 'amatsu-battle', 'burn-reflection', 'power-defense', 'power-preserve'), 1):
        if ((a.power_only and number not in (7, 8, 9, 10, 21, 22)) or (a.fallen_only and not 11 <= number <= 13)
                or (a.board_only and not 14 <= number <= 15) or (a.feedback_only and not 16 <= number <= 20)):
            continue
        case = root / name
        inputs = case / 'inputs'
        inputs.mkdir(parents=True)
        shutil.copy2(a.server, inputs / 'ygoserver.dll')
        shutil.copy2(a.data_root / 'script.zip', inputs / 'script.zip')
        shutil.copy2(a.data_root / 'locales/en-US/cards.cdb', inputs / 'cards.cdb')
        fixture_id = 99999990
        with sqlite3.connect(inputs / 'cards.cdb') as db:
            assert not db.execute('select 1 from datas where id=?', (fixture_id,)).fetchone()
            db.execute('insert into datas select ?,ot,alias,setcode,type,atk,def,level,race,attribute,category from datas where id=89631139', (fixture_id,))
            db.execute('update datas set type=33 where id=?', (fixture_id,))
            columns = [r[1] for r in db.execute('pragma table_info(texts)')]
            values = [fixture_id, 'Recovery Fixture', 'Test-only initial state; not a real card.'] + [''] * (len(columns) - 3)
            db.execute('insert into texts values (' + ','.join('?' for _ in values) + ')', values)
        with zipfile.ZipFile(inputs / 'script.zip', 'a') as z:
            sample = next(n for n in z.namelist() if n.endswith('c38817295.lua'))
            prefix = sample[:-len('c38817295.lua')]
            z.writestr(prefix + 'c99999990.lua', setup.replace('CASE_ID', str(number)))
        with zipfile.ZipFile(a.data_root / 'script.zip') as original_scripts, zipfile.ZipFile(inputs / 'script.zip') as fixture_scripts:
            assert all(original_scripts.read(n) == fixture_scripts.read(n) for n in original_scripts.namelist())
        target = inputs / 'target.ydk'
        other = inputs / 'opponent.ydk'
        decks.write_deck(target, [fixture_id, 51227866, 98338152, 98829635, 38817295, 26077387] + [89631139] * 34, [])
        decks.write_deck(other, [18144506, 55623480, 80280944, 95503687, 77558536] + [89631139] * 35, [4779823])
        if number == 5:
            decks.write_deck(target, [fixture_id] + [89631139] * 39, [63288573])
            decks.write_deck(other, [89631139] * 40, [41462083])
        if 7 <= number <= 9:
            decks.write_deck(target, [fixture_id] + [89631139] * 30 +
                             [26077389, 37351134, 9726841, 98338153, 71599346, 63166095, 34433770, 26077389, 37351134],
                             [63288574, 76072561] if number == 8 else [])
            decks.write_deck(other, [89631139] * 40, [])
        if number == 10:
            decks.write_deck(target, [fixture_id] + [89631139] * 29 +
                             [26077389, 37351134, 9726841, 98338153, 71599346, 63166095, 34433770, 26077389, 37351134, 9726841],
                             [63288574, 76072561, 8491309])
            decks.write_deck(other, [89631139] * 38 + [95503687, 77558536], [])
        if number == 14:
            decks.write_deck(target, [fixture_id] + [89631139] * 36 + [34433770, 98338152, 51227866],
                             [76072561, 90673288])
            decks.write_deck(other, [89631139] * 39 + [55410871], [])
        if number == 15:
            decks.write_deck(target, [fixture_id] + [89631139] * 37 + [26077387, 37351133], [76072561])
            decks.write_deck(other, [89631139] * 39 + [18144506], [])
        if number in (16, 17):
            extra = [63288573, 75147529, 63013339] if number == 16 else [8491308]
            pilot = 37351133 if number == 16 else 26077387
            decks.write_deck(target, [fixture_id] + [89631139] * 36 + [pilot, 63166095, 98338152], extra)
            decks.write_deck(other, [89631139] * 40, [31386180] if number == 16 else [])
        if number == 18:
            decks.write_deck(target, [fixture_id] + [89631139] * 33 +
                             [37351133, 63166095, 98338152, 51227866, 34433770, 98338152], [8491308, 63288573])
            decks.write_deck(other, [89631139] * 40, [])
        if number in (21, 22):
            decks.write_deck(target, [fixture_id] + [89631139] * 35 + [23434538, 10045474, 98338153, 71599346], [])
            decks.write_deck(other, [89631139] * 40, [])
        if number == 20:
            decks.write_deck(target, [fixture_id] + [89631139] * 36 + [98338152, 51227866, 34433770], [90673288])
            decks.write_deck(other, [89631139] * 39 + [2851070], [])
        if number == 19:
            decks.write_deck(target, [fixture_id] + [89631139] * 39, [25072579])
            decks.write_deck(other, [89631139] * 40, [])
        if 11 <= number <= 13:
            # The setup takes cards from deck after the two opening draws.
            main = [fixture_id] + [89631139] * 20 + [26077389, 9726841, 34433770, 30271097,
                63166095, 63166095, 9726841, 37351134, 70368879, 70368879, 71599346, 20508881,
                20508881, 32807848, 30271097, 26077389, 37351134, 26077389, 98338153]
            decks.write_deck(target, main, [75147529, 90673289, 76072561, 76072561,
                63288574, 8491309, 87746184, 78397661])
            decks.write_deck(other, [89631139] * 38 + [97518132, 21011044], [94977269])
        original = smoke.launch
        def launch(command, cwd, log):
            if 'Name=SkynetQA' in command:
                command = ['Hand=3' if s == 'Hand=1' else s for s in command]
            return original(command, cwd, log)
        smoke.launch = launch
        settings = SimpleNamespace(server=inputs / 'ygoserver.dll', timeout=35,
            bot_exe=root / 'runtime' / binary.name, opponent_exe=root / 'runtime' / binary.name,
            policy='SkyStriker2026', opponent_policy='Lightsworn', policy_seed=20261108,
            train=False, policy_group='recovery-fixture', model=None, agent=None,
            opponent_agent=None, shadow=False, explain=False)
        duel = smoke.run_duel(settings, case, 1, target, other)
        smoke.launch = original
        log = (case / 'duel-01/client-0.log').read_text(encoding='utf-8', errors='replace')
        if number == 1:
            trigger = "(1 's Harpie's Feather Duster activate effect"
            response = "(0 's Sky Striker Mecha - Shark Cannon activate effect"
            outcome = "(1 's Fairy Tail - Snow from Grave move to Removed)"
        elif number in (2, 3):
            trigger = "(1 's " + ('Lumina, Lightsworn Summoner' if number == 2 else 'Michael, the Arch-Lightsworn') + " activate effect"
            response = "(0 's Ultimate Sky activate effect"
            outcome = "(MonsterZone 's " + ('Lumina, Lightsworn Summoner' if number == 2 else 'Michael, the Arch-Lightsworn') + " become target)"
        if number <= 3:
            checks = {'trigger observed': trigger in log, 'response after trigger': trigger in log and response in log and log.index(response) > log.index(trigger),
                  'expected target/outcome observed': outcome in log,
                  'no protocol/runtime error': not any(x in log for x in ('Tick Error', 'MSG_RETRY', 'Invalid card selection'))}
        else:
            checks = {'no protocol/runtime error': not any(x in log for x in ('Tick Error', 'MSG_RETRY', 'Invalid card selection'))}
            if number == 4:
                checks.update({'Raye attacks': '(Sky Striker Ace - Raye direct attack!!)' in log,
                               'Roze attacks': '(Sky Striker Ace - Roze direct attack!!)' in log,
                               'Upstart not activated': "(0 's Upstart Goblin activate effect" not in log,
                               'actual damage reduces LP to zero': '(1 got damage , LifePoint left = 0)' in log})
            elif number == 5:
                checks.update({'Lemnisgate retained': "(0 's Sky Striker Special Maneuver - Lemnisgate! activate effect" not in log,
                               'known 3000 attacker battles blocker': "(0 's Blue-Eyes White Dragon attack  1 's Thousand Dragon)" in log,
                               'actual damage reduces LP to zero': '(1 got damage , LifePoint left = 0)' in log})
            elif number == 14:
                bounce = "(0 's Sky Striker Special Maneuver - Lemnisgate! activate effect"
                after = log.partition(bounce)[2].partition("Lemnisgate! from SpellZone move to Grave")[0]
                # The public move hides the name on entering the opponent's hand.
                checks.update({'two pairs spent': 'Lemnisgate: recycle pairs=2' in log and
                               after.count("from Grave move to Extra") == 2 and after.count("from Grave move to Deck") == 2,
                               'Chaos MAX returned': "Blue-Eyes Chaos MAX Dragon from Deck move to MonsterZone" in log
                               and "MonsterZone 's Blue-Eyes Chaos MAX Dragon become target" in after
                               and "(1 's UnKnowCard from MonsterZone move to Hand)" in after})
            elif number == 15:
                split = "(0 's Sky Striker Ace = Zero activate effect"
                after = log.partition(split)[2]
                checks.update({'both pilots summoned': all('Sky Striker Ace - ' + name + ' from Deck move to MonsterZone'
                                                            in after for name in ('Raye', 'Roze')),
                               'set card destroyed after split': "Harpie's Feather Duster from SpellZone move to Grave" in after})
            elif number in (16, 17):
                after = log.partition('(Go to Main2)')[2].partition('(Go to End)')[0]
                pilot = 'Roze' if number == 16 else 'Raye'
                before, engage, _ = after.partition("(0 's Sky Striker Mobilize - Engage! activate effect")
                checks.update({'Engage activated in Main 2': bool(engage),
                               'pilot used': pilot + ' from MonsterZone move to Grave' in before,
                               'links after battle': before.count('from Extra move to MonsterZone') >=
                               (2 if number == 16 else 1)})
                if number == 16:
                    checks['Tiras used'] = 'Tiras, Keeper of Genesis from MonsterZone move to Grave' in before
            elif number == 18:
                after = log.partition('Hayate from Extra move to MonsterZone')[2]
                after = after.partition('Engage! from Deck move to Grave')[2]
                checks['Hayate mills, Kagari recovers Engage'] = 'Engage! from Grave move to Hand' in after
                checks['recovered Engage activated'] = 'Engage! activate effect' in after
            elif number in (21, 22):
                before, _, after = log.partition('(Go to End)')
                power = "(0 's Power of the Duelist activate effect"
                checks['set Power before passing'] = 'Power of the Duelist from Hand move to SpellZone' in before
                checks['no premature activation'] = power not in before
                if number == 21:
                    attack = after.partition('Blue-Eyes White Dragon direct attack!!')[2]
                    checks['banished attacking monster'] = power in attack and (
                        "Blue-Eyes White Dragon from MonsterZone move to Removed" in attack.partition(power)[2])
                    checks['no damage'] = '(0 got damage' not in after
                else:
                    checks['no uncovered declaration with board'] = power not in after and (
                        'Blue-Eyes White Dragon attack' in after and 'Maxx "C" from Deck move to MonsterZone' in after)
            elif number == 20:
                after = log.partition('Reflect Bounder from Deck move to MonsterZone')[2]
                checks.update({'Shizuku present': 'Shizuku from Extra move to MonsterZone' in log,
                               'survives turn': '(Go to Draw)' in after,
                               'avoids fatal attack': 'Shizuku attack' not in after})
            elif number == 19:
                after = log.partition('Amatsu activate effect')[2]
                checks['attack trigger resolves without Raye'] = (
                    'Amatsu from MonsterZone move to Grave' in after and
                    'Blue-Eyes White Dragon from MonsterZone move to Grave' in after)
            elif number in (12, 13):
                checks.update({'public Winda present': "El Shaddoll Winda from Extra move to MonsterZone" in log,
                               'Fallen offered': "30271097@Hand" in log,
                               'no invented lethal opening': "Fallen opening target=" not in log})
                if number == 13:
                    checks['held destruction against protected Winda'] = "The Fallen & The Virtuous activate effect" not in log
                else:
                    checks['two pairs cannot return two cards'] = 'Lemnisgate: recycle pairs=3' not in log
            elif number == 11:
                ariel = "(1 's Naelshaddoll Ariel from MonsterZone move to Grave)"
                bounce = "(0 's Sky Striker Special Maneuver - Lemnisgate! activate effect"
                attacks = [line.split("] ")[-1] for line in log.splitlines() if "direct attack!!" in line]
                sequence = ["Sky Striker Ace - Raye", "Sky Striker Ace - Hayate",
                            "Sky Striker Ace - Kagari", "Sky Striker Ace = Zero"]
                checks.update({'four direct attacks': attacks == [f"({c} direct attack!!)" for c in sequence],
                               'Fallen destroyed Ariel before Lemnisgate': ariel in log and bounce in log
                               and log.index(ariel) < log.index(bounce) and "The Fallen & The Virtuous activate effect" in log,
                               'target predicted': 'Fallen opening target=Naelshaddoll Ariel pairs=3' in log,
                               'Winda selected for return': "(MonsterZone 's El Shaddoll Winda become target)" in log.split(bounce)[-1],
                               'Schism selected for return': "(SpellZone 's Shaddoll Schism become target)" in log.split(bounce)[-1],
                               'monster and trap returned': "from MonsterZone move to Extra" in log.split(bounce)[-1]
                               and "from SpellZone move to Hand" in log.split(bounce)[-1],
                               'battle lethal': '(1 got damage , LifePoint left = 0)' in log and log.count('(Go to Draw)') == 3})
            elif number >= 7:
                effect = "(0 's Power of the Duelist activate effect"
                if number == 7:
                    checks.update({'banish to lethal': effect in log and '[SkyStriker2026:Power] mode=2' in log,
                                   'enemy removed': "(1 's Blue-Eyes White Dragon from MonsterZone move to Removed)" in log,
                                   'won in battle': '(1 got damage , LifePoint left = 0)' in log})
                elif number == 8:
                    checks.update({'used draw mode': effect in log and '[SkyStriker2026:Power] mode=3' in log,
                                   'three attributes': 'confirmed=Dark,Light,Fire' in log,
                                   'drew two': '(0 draw 2 card)' in log,
                                   'discarded one': "(0 's Blue-Eyes White Dragon from Hand move to Grave)" in log,
                                   'board survived': 'Sky Striker Ace - Kagari' in log.split('(Go to Draw)')[-1]
                                   and 'Sky Striker Mecha - Widow Anchor' in log.split('(Go to Draw)')[-1],
                                   'end phase reached': log.count('(Go to Draw)') >= 4})
                elif number == 10:
                    checks.update({'used disable mode': effect in log and '[SkyStriker2026:Power] mode=4' in log,
                                   'four confirmed': 'confirmed=Dark,Light,Fire,Wind' in log,
                                   'both disabled and own board survived': duel.get('result') == 'win',
                                   'end phase reached': log.count('(Go to Draw)') >= 4})
                else:
                    checks.update({'declined unsafe activation': effect not in log,
                                   'power set in Main 2': 'Power of the Duelist from Hand move to SpellZone'
                                   in log.partition('(Go to Main2)')[2].partition('(Go to End)')[0],
                                   'end phase reached': log.count('(Go to Draw)') >= 4})
            else:
                checks.update({'Lumina effect exercised': "(1 's Lumina, Lightsworn Summoner activate effect" in log,
                               'Ultimate preserved on insignificant mill': "(0 's Ultimate Sky activate effect" not in log})
        if number == 2:
            checks['Raiden not revived'] = "(1 's Raiden, Hand of the Lightsworn from Grave move to MonsterZone)" not in log
        if number == 3:
            checks['Raye not banished'] = "(0 's Sky Striker Ace - Raye from MonsterZone move to Removed)" not in log
        row = {'name': name, 'duel': duel, 'checks': checks, 'passed': duel['status'] == 'passed' and all(checks.values())}
        results['cases'].append(row)
        results['passed'] = all(r['passed'] for r in results['cases'])
        (root / 'result.json').write_text(json.dumps(results, indent=2), encoding='utf-8')
        print(name, 'PASS' if row['passed'] else 'FAIL', checks, flush=True)
    return 0 if results['passed'] else 1


if __name__ == '__main__':
    raise SystemExit(main())
