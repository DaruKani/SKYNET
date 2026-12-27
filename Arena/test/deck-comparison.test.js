'use strict';

const assert = require('node:assert/strict');
const test = require('node:test');
const { parseYdk, createWorkshop } = require('../server/deck-workshop');
const tuner = import('../client/src/deck-comparison.mjs');

test('Opening odds agree with exhaustive hands, including duplicate draws and disjoint avoid cards', async () => {
    const { openingOdds } = await tuner;
    const main = [1, 1, 1, 2, 2, 3, 4, 5, 6, 7];
    const roles = { 1: 'starter', 2: 'avoid' };
    for (const size of [5, 6]) {
        const odds = openingOdds(main, roles, size);
        const hands = [];
        for (let mask = 0; mask < 2 ** main.length; mask++) {
            const hand = main.filter((id, i) => mask & (1 << i));
            if (hand.length === size) hands.push(hand);
        }
        const check = (actual, predicate) => {
            assert.ok(Math.abs(actual - hands.filter(predicate).length / hands.length) < 1e-12);
        };
        check(odds.opens, cards => cards.includes(1));
        check(odds.drawsUnwanted, cards => cards.includes(2));
        check(odds.clean, cards => cards.includes(1) && !cards.includes(2));
    }
    assert.equal(openingOdds([1, 1, 2], roles, 5).opens, null);
    assert.equal(openingOdds([1, 1, 2, 3, 4], roles, 5).clean, 0);
    assert.equal(openingOdds(main, {}, 5).opens, 0);
    assert.equal(openingOdds(Array(40).fill(1), roles, 6).clean, 1);
});

test('Draft changes keep the baseline, physical print IDs, order and each zone independent', async () => {
    const { changeCopy, compareLists, deckSnapshot, deckYdk, openingOdds } = await tuner;
    const parsed = parseYdk('#main\n1\n3\n1\n4\n5\n#extra\n6\n!side\n1\n');
    const baseline = deckSnapshot({ ...parsed, cards: parsed.entries.map(({ id }) => ({ id, name: String(id) })) });
    const prints = { 1: 2 };
    const added = changeCopy(baseline, 'main', 1, '1', 1, prints);
    assert.deepEqual(added.main, [1, 3, 1, 4, 5, 2]);
    assert.equal(openingOdds(added.main, { 2: 'starter' }, 5, prints).starters, 3);
    const trimmed = changeCopy(added, 'main', 1, '1', -1, prints);
    const moved = changeCopy(trimmed, 'side', 1, '1', 1, prints);
    assert.throws(() => changeCopy(moved, 'extra', 1, '1', -1, prints));
    assert.equal(deckYdk(baseline), parsed.normalizedYdk);
    assert.deepEqual(parseYdk(deckYdk(moved)).sections, { main: [1, 3, 4, 5, 2], extra: [6], side: [1, 2] });
    const rows = compareLists(baseline, moved);
    assert.deepEqual(rows.main[0], { id: 1, name: '1', before: 2, after: 1 });
    assert.deepEqual(rows.main.at(-1), { id: 2, name: '1', before: 0, after: 1 });
    assert.deepEqual(rows.side[0], { id: 1, name: '1', before: 1, after: 1 });
});

test('The bundled Standard list round trips through the tuner without changing its challenge fingerprint', async () => {
    const { deckSnapshot, deckYdk } = await tuner;
    const workshop = createWorkshop();
    const sample = workshop.status().sample;
    const analysis = workshop.analyze(sample);
    const snapshot = deckSnapshot(analysis);
    const ydk = deckYdk(snapshot);
    assert.equal(ydk, analysis.normalizedYdk);
    assert.deepEqual(analysis.overframes, require('../../DeckWorkshop/overframes.json'));
    assert.deepEqual(workshop.analyze({ ...sample, ydk }).challenge, analysis.challenge);
});
