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
