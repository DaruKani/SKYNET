'use strict';

const assert = require('node:assert/strict');
const test = require('node:test');
const selection = import('../client/src/deck-selection.mjs');
const decks = [
    { value: 'RDA', currentLabel: 'The Crimson King', aiLevel: 5 },
    { value: 'OldSchool', currentLabel: 'Old School', aiLevel: 1 },
    { value: 'Toon', currentLabel: 'Toon FTK', aiLevel: null },
];

test('Deck search works on either name without changing the catalog or bulk choices', async () => {
    const { bulkSelection, filterDecks } = await selection;
    assert.deepEqual(filterDecks(decks, ' crimson '), [decks[0]]);
    assert.deepEqual(filterDecks(decks, 'rda'), [decks[0]]);
    assert.deepEqual(filterDecks(decks, 'unknown'), []);
    assert.equal(filterDecks(decks, ''), decks);
    assert.deepEqual([...bulkSelection(decks)], ['RDA', 'Toon']);
    assert.deepEqual([...bulkSelection(decks, ' RDA ')], ['Toon']);
});

test('Preview rejects empty bulk challenges, undersized rankings and invalid match counts', async () => {
    const { bulkSelection, selectionSummary } = await selection;
    const opponents = bulkSelection(decks.slice(0, 2), 'RDA');
    assert.match(selectionSummary('challenge', opponents.size, 20).issue, /opponent/);
    assert.match(selectionSummary('ranking', 1).issue, /two/);
    for (const count of [0, null, 2.5, 10001]) {
        assert.ok(selectionSummary('regression', 1, count).issue);
    }
    assert.equal(selectionSummary('challenge', 1, 1).summary, '1 match total');
    assert.equal(selectionSummary('regression', 3, 20).summary, '60 matches total');
    assert.match(selectionSummary('tag', 1).summary, /until stopped/);
    assert.match(selectionSummary('ranking', 2).summary, /until stopped/);
});
