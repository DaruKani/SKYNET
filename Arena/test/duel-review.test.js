'use strict';

const assert = require('node:assert/strict');
const { test } = require('node:test');
const { gzipSync } = require('node:zlib');
const path = require('node:path');
const { createServer } = require('node:http');
const { createApp } = require('../server/app');
const review = import('../client/src/duel-review.mjs');

function text(...rows) {
    return [{ kind: 'start', agent: 'Sample' }, ...rows].map((row, sequence) => JSON.stringify({
        schema: 'windbot-public-observation-v1', sequence, duelId: 'example', ...row,
    })).join('\n');
}
const card = { controller: 0, location: 2, sequence: 0 };
const observation = {
    global: { turn: 1, phase: 4, isMyTurn: true, myLp: 8000, opLp: 7400 },
    cards: [{ ...card, known: true, code: 1234 }],
};
const idle = {
    kind: 'decision', prompt: 'select_idlecmd', observation,
    offers: [{ id: 0, type: 'activate', card, description: 1234 * 16, wireResponse: 5 },
        { id: 1, type: 'end', wireResponse: 7 }],
    selectedOfferId: 0, selectedWireResponse: 5, decisionSource: 'Activate:Sample.Example',
};
const selection = {
    kind: 'selection', prompt: 'select_card', observation, selectedCandidateIds: [1, 0],
    selection: { min: 2, max: 2, candidates: [
        { id: 0, known: true, code: 1234, card }, { id: 1, known: true, code: 4567, card: { ...card, location: 1 } },
    ] },
};
const end = { kind: 'end', completed: true, outcome: 0 };
const names = new Map([[1234, 'Exemplar'], [4567, 'Search target']]);
const all = { turn: null, category: 'all', query: '' };

test('Duel review reads actual play order across decisions and selections without inferring it from a seat or turn', async () => {
    const { parseTrace } = await review;
    const withOrder = (row, isFirst) => ({ ...row,
        observation: { ...observation, global: { ...observation.global, isFirst } } });
    const gap = { kind: 'unsupported-prompt', prompt: 'select_place' };
    assert.equal(parseTrace(text(gap, idle, withOrder(selection, false), end)).isFirst, false);
    assert.equal(parseTrace(text(withOrder(idle, true), withOrder(selection, true))).isFirst, true);
    assert.equal(parseTrace(text(idle, withOrder(selection, 'false'), end)).isFirst, null);
    assert.equal(parseTrace(text(withOrder(gap, true), idle)).isFirst, null);
    assert.equal(parseTrace(text(withOrder(idle, true), withOrder(selection, false), withOrder(idle, true))).isFirst, null);
});

test('Duel review matches zero-based choices and retains response order for legacy and virtual selections', async () => {
    const { parseTrace, eventTitle, summarize } = await review;
    const doc = parseTrace(text(idle, { ...selection, kind: 'decision' }, end));
    assert.equal(doc.result, 'Win');
    assert.equal(eventTitle(doc.events[0], names), 'Activate · Exemplar');
    assert.equal(eventTitle(doc.events[1], names), 'Select · Search target + Exemplar');
    assert.equal(doc.events[0].phase, 'Main 1');
    assert.deepEqual(summarize(doc.events), [{ turn: 1, player: 'Bot', actions: 1, selections: 1,
        passes: 0, fallbacks: 0, botLP: 8000, opponentLP: 7400 }]);
});

test('Duel review never resolves hidden references, stale slot identities or hidden effect descriptions', async () => {
    const { parseTrace, filterEvents } = await review;
    const hidden = [
        { controller: 1, location: 2, sequence: 0, position: 1 },
        { controller: 1, location: 8, sequence: 1, position: 8 },
        { controller: 1, location: 4, sequence: 1, position: 4, known: false },
        { controller: 1, location: 132, sequence: 2, position: 1 },
        { controller: 0, location: 1, sequence: 0, position: 1 },
    ];
    const cards = hidden.map((ref) => ({ known: true, ...ref, code: 98765, attack: 98765 }));
    const doc = parseTrace(text(
        { ...idle, observation: { ...observation, cards }, offers: hidden.map((ref, id) => ({
            id, type: 'activate', card: ref, description: 98765,
        })) },
        { ...selection, selection: {
            chain: [{ index: 1, activation: hidden[0], code: 98765, description: 98765 }],
            candidates: cards.slice(0, -1).map((entry, id) => ({ ...entry, card: entry, id, description: 98765 })),
        } },
        { ...selection, selectedCandidateIds: [0], selection: {
            candidates: [{ id: 0, card, known: false, code: 98765, description: 98765 }],
        } },
        end,
    ));
    assert.doesNotMatch(JSON.stringify(doc), /98765/);
    assert.equal(doc.events[2].choices[0].code, null);
    assert.deepEqual(filterEvents(doc.events, names, { ...all, query: '98765' }), []);
});

test('Duel review differentiates passes, empty windows, default choices and unsupported prompts', async () => {
    const { parseTrace, filterEvents, summarize } = await review;
    const pass = { ...selection, prompt: 'select_chain', cancelled: true, selectedCandidateIds: [], selectedWireResponse: -1 };
    const { events } = parseTrace(text(idle, pass, { ...pass, selection: { candidates: [] } },
        { ...idle, decisionSource: 'fallback:main-phase-end', selectedOfferId: 1 },
        { ...selection, responseSource: 'legal-fallback' },
        { kind: 'unsupported-prompt', prompt: 'SelectBattleCmd', unsupported: ['prompt-not-captured'] }));
    const ids = (category, query = '', turn = null) => filterEvents(events, names, { category, query, turn }).map((row) => row.sequence);
    assert.deepEqual(ids('choices'), [1, 2, 4, 5]);
    assert.deepEqual(ids('actions'), [1, 4]);
    assert.deepEqual(ids('passes'), [2]);
    assert.deepEqual(ids('fallbacks'), [4, 5]);
    assert.deepEqual(ids('gaps'), [6]);
    assert.deepEqual(ids('gaps', '', 1), []);
    assert.deepEqual(ids('all', 'target'), [2, 5]);
    assert.deepEqual(ids('all', '#4'), [4]);
    assert.equal(summarize(events)[0].passes, 1);
    assert.equal(summarize(events)[0].fallbacks, 2);
});

test('Card usage counts duplicate offers only once, separates chain passes and skips material prompts', async () => {
    const { parseTrace, reviewCards } = await review;
    const { events } = parseTrace(text(
        { ...idle, offers: [...idle.offers, { ...idle.offers[0], id: 2 }] },
        selection,
        { ...selection, prompt: 'select_chain', cancelled: true, selectedCandidateIds: [] }, end,
    ));
    assert.deepEqual(reviewCards(events), [
        { code: 1234, offered: 2, chosen: 1, passes: 1, first: 1, firstPass: 3 },
        { code: 4567, offered: 1, chosen: 0, passes: 1, first: 3, firstPass: 3 },
    ]);
});

test('Duel review accepts interrupted captures without inferring wins and rejects broken boundaries', async () => {
    const { parseTrace } = await review;
    assert.equal(parseTrace(text({ kind: 'outcome', outcome: 0 })).result, 'Incomplete');
    assert.equal(parseTrace(text({ ...end, completed: false })).result, 'Incomplete');
    assert.equal(parseTrace(text({ ...end, outcome: 1 })).result, 'Loss');
    assert.equal(parseTrace(text({ ...end, outcome: 2 })).result, 'Draw');
    for (const bad of ['', '{}', text(end, end), text({ ...end, duelId: 'other' }), text({ ...end, sequence: 2 }),
        text({ ...idle, observation: {} }), text({ ...idle, offers: [null] }), text({ ...idle, offers: [{ id: 0 }, { id: 0 }] }),
        text({ ...idle, unsupported: [1] }), text() + '\n{', 'x'.repeat(1024 * 1024 + 1)]) {
        assert.throws(() => parseTrace(bad));
    }
});

test('Duel review reads plain and compressed local files within bounded expanded size', async () => {
    const { readTrace } = await review;
    const data = '\ufeff' + text(idle, end);
    for (const file of [new File([data], 'one.jsonl'), new File([gzipSync(data)], 'one.jsonl.gz')]) {
        assert.equal((await readTrace(file)).events.length, 1);
    }
    await assert.rejects(readTrace(new File([data], 'other.txt')), /Choose/);
    await assert.rejects(readTrace(new File([data], 'bad.jsonl.gz')), /compression/);
    await assert.rejects(readTrace(new File([gzipSync(Buffer.alloc(16 * 1024 * 1024 + 1))], 'large.jsonl.gz')), /16 MiB/);
});

test('Duel review name index accepts only fixed Workshop formats and exposes only ID/name pairs', async (context) => {
    const server = createServer(createApp({ rootDir: path.resolve(__dirname, '..') }, {}, {}));
    await new Promise((resolve) => server.listen(0, '127.0.0.1', resolve));
    context.after(() => new Promise((resolve) => server.close(resolve)));
    const url = 'http://127.0.0.1:' + server.address().port + '/api/workshop/card-names?format=';
    for (const format of ['standard', 'rush']) {
        const response = await fetch(url + format);
        assert.equal(response.status, 200);
        const rows = await response.json();
        assert.ok(rows.length && rows.every((row) => row.length === 2 && Number.isInteger(row[0]) && typeof row[1] === 'string'));
    }
    for (const unsupported of ['', '../standard', 'standard&format=rush']) {
        assert.equal((await fetch(url + unsupported)).status, 400);
    }
});
