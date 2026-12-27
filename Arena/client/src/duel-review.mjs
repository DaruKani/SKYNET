// Public WindBot snapshots only. No path, trace or per-card request leaves the browser.
const LIMIT = 16 * 1024 * 1024;
const PHASES = { 1: 'Draw', 2: 'Standby', 4: 'Main 1', 8: 'Battle start', 16: 'Battle step',
    32: 'Damage', 64: 'Damage calculation', 128: 'Battle', 256: 'Main 2', 512: 'End' };
const ZONES = { 1: 'Deck', 2: 'Hand', 4: 'Monster', 8: 'Spell / trap', 16: 'Graveyard',
    32: 'Banished', 64: 'Extra', 256: 'Field', 512: 'Pendulum' };
const ACTIONS = { summon: 'Summon', spsummon: 'Special summon', reposition: 'Change position',
    mset: 'Set monster', sset: 'Set spell / trap', activate: 'Activate', battle: 'Enter battle',
    end: 'End turn', shuffle: 'Shuffle' };
const PROMPTS = { select_idlecmd: 'Main action', select_card: 'Choose cards',
    select_unselect: 'Select or undo', select_chain: 'Chain response' };
const number = (n) => Number.isSafeInteger(n) ? n : null;
const label = (s) => typeof s === 'string' ? s.slice(0, 200) : '';
const object = (s) => s && typeof s === 'object' && !Array.isArray(s);

export async function readTrace(file) {
    if (!/\.jsonl(\.gz)?$/i.test(file.name)) throw new Error('Choose a WindBot .jsonl or .jsonl.gz file.');
    if (file.size > LIMIT) throw new Error('Choose a capture of 16 MiB or less.');
    let stream = file.stream();
    if (/\.gz$/i.test(file.name)) {
        if (!globalThis.DecompressionStream) throw new Error('Extract the gzip file first in this browser.');
        stream = stream.pipeThrough(new DecompressionStream('gzip'));
    }
    const reader = stream.getReader();
    const decoder = new TextDecoder('utf-8', { fatal: true });
    let text = '';
    let bytes = 0;
    try {
        for (;;) {
            const { done, value } = await reader.read();
            if (done) break;
            bytes += value.byteLength;
            if (bytes > LIMIT) {
                await reader.cancel();
                throw new Error('Trace expands past 16 MiB.');
            }
            text += decoder.decode(value, { stream: true });
        }
        text += decoder.decode();
    } catch (error) {
        if (bytes > LIMIT) throw error;
        throw new Error('Cannot read this file. Check its encoding and compression.');
    }
    return parseTrace(text);
}

function list(value, limit, title) {
    if (value == null) return [];
    if (!Array.isArray(value) || value.length > limit || value.some((entry) => !object(entry))) {
        throw new Error('Invalid ' + title + ' list.');
    }
    return value;
}

function slot(ref) {
    if (!object(ref) || ![0, 1].includes(ref.controller) || !number(ref.location)) return '';
    const overlay = (ref.location & 128) !== 0;
    const zone = ZONES[ref.location & ~128] || 'Zone';
    const index = number(ref.sequence);
    const at = index !== null && index >= 0 ? ' ' + (index + 1) : '';
    return (ref.controller === 0 ? 'Bot · ' : 'Opponent · ') + zone + at + (overlay ? ' · Material' : '');
}

// A search can reveal an own-deck candidate at a virtual index. Never resolve a
// selection through the board or a second recording, even for the same duel.
function visibleCode(card, ref, isCandidate = false) {
    if (card?.known !== true || !object(ref) || !(number(card.code) > 0)) return null;
    if (ref.controller === 0) return isCandidate || ref.location !== 1 ? card.code : null;
    if (ref.controller !== 1 || ![4, 8, 16, 32, 64, 256, 512].includes(ref.location)) return null;
    return ref.location === 16 || [1, 4].includes(card.position) ? card.code : null;
}

function boardState(observation) {
    const cards = list(observation.cards, 512, 'board');
    const counts = list(observation.counts, 2, 'counts');
    return [0, 1].map((side) => ({
        counts: Object.fromEntries(['deck', 'hand', 'monster', 'spell', 'grave', 'banished', 'extra']
            .map((key) => [key, number(counts[side]?.[key])])),
        cards: cards.filter((card) => card.controller === side && card.location !== 1).map((card) => {
            const code = visibleCode(card, card);
            return {
                zone: ZONES[card.location] || 'Zone', slot: number(card.sequence), code,
                position: [1, 2, 4, 8].includes(card.position) ? card.position : 0,
                ...(code && card.location === 4 ? { atk: number(card.attack), def: number(card.defense) } : {}),
                negated: Boolean(code && card.negated),
            };
        }),
    }));
}

function decision(row) {
    const obs = row.observation;
    if (!object(obs?.global)) throw new Error('Missing decision snapshot.');
    const { turn, phase, myLp, opLp, isMyTurn } = obs.global;
    if (number(turn) === null || turn < 0) throw new Error('Missing turn number.');
    // Older builds labeled select_card as a decision, but wrote a selection payload.
    const selecting = row.kind === 'selection' || (row.prompt === 'select_card' && row.selection);
    const sel = selecting ? row.selection : null;
    if (selecting && !object(sel)) throw new Error('Missing selection.');
    const board = boardState(obs);
    const inputs = sel ? list(sel.candidates, 255, 'candidate') : list(row.offers, 4096, 'offer');
    const chosen = sel ? row.selectedCandidateIds ?? [] : row.selectedOfferId == null ? [] : [row.selectedOfferId];
    if (!Array.isArray(chosen) || chosen.length > 255 || chosen.some((id) => number(id) === null)) {
        throw new Error('Invalid selected indexes.');
    }
    const positions = new Map(chosen.map((id, i) => [id, i + 1]));
    const seen = new Set();
    const keys = new Map((obs.cards || []).map((card) => [slot(card), visibleCode(card, card)]));
    const choices = inputs.map((entry) => {
        if (number(entry.id) === null || seen.has(entry.id)) throw new Error('Invalid or repeated choice ID.');
        seen.add(entry.id);
        const location = slot(entry.card);
        const code = sel ? visibleCode(entry, entry.card, true) : (location && keys.get(location)) || null;
        const action = sel ? (row.responseSource === 'forced-undo' ? 'Undo' : 'Select')
            : Object.hasOwn(ACTIONS, entry.type) ? ACTIONS[entry.type] : 'Action';
        return {
            id: entry.id, selected: positions.get(entry.id) ?? null, action, code, location,
            description: code && number(entry.description) >= 0 ? number(entry.description) : null,
            mandatory: entry.forced === true || entry.isMandatory === true,
            wire: number(entry.wireResponse),
        };
    });
    const chain = list(sel?.chain, 512, 'chain').map((link) => {
        const ref = link.activation;
        // Activation visibility is captured at activation time. Do not look up the live slot.
        const code = slot(ref) && ref.location !== 1 && !(ref.controller === 1 && ref.location === 2)
            && number(link.code) > 0 ? link.code : null;
        return { index: number(link.index), resolving: link.index === sel.solvingChainIndex,
            player: number(link.activatePlayer), code, location: slot(ref),
            description: code ? number(link.description) : null };
    });
    const bytes = row.responseBytes ?? [];
    if (!Array.isArray(bytes) || bytes.length > 256 || bytes.some((b) => number(b) === null || b < 0 || b > 255)) {
        throw new Error('Invalid response bytes.');
    }
    const source = label(row.decisionSource) || label(row.responseSource);
    const empty = row.prompt === 'select_chain' && !choices.length;
    return {
        turn, phase: PHASES[number(phase)] || 'Unknown phase',
        player: isMyTurn === true ? 'Bot' : isMyTurn === false ? 'Opponent' : 'Unknown',
        botLP: number(myLp), opponentLP: number(opLp), source, board, choices, chain, bytes,
        selection: sel ? { min: number(sel.min), max: number(sel.max), hint: number(sel.hint), cancelable: sel.cancelable === true } : null,
        prompt: Object.hasOwn(PROMPTS, row.prompt) ? PROMPTS[row.prompt] : label(row.prompt),
        chainWindow: row.prompt === 'select_chain',
        wire: number(row.selectedWireResponse), cancelled: row.cancelled === true,
        fallback: source.startsWith('fallback:') || source === 'legal-fallback',
        pass: row.prompt === 'select_chain' && !empty && row.cancelled === true,
        empty,
    };
}

export function parseTrace(text) {
    let start;
    let end;
    let isFirst = null;
    let conflictingOrder = false;
    const events = [];
    let line = 0;
    let sequence = 0;
    const encoder = new TextEncoder();
    for (const [raw] of text.matchAll(/[^\n]*\n|[^\n]+$/g)) {
        ++line;
        if (!raw.trim()) continue;
        if (sequence >= 4096 || encoder.encode(raw).length > 1024 * 1024) throw new Error('Trace exceeds WindBot capture limits.');
        let row;
        try { row = JSON.parse(raw.trim()); }
        catch { throw new Error('Invalid JSON on line ' + line + '.'); }
        const fail = (why) => { throw new Error('Line ' + line + ' · ' + why); };
        if (row?.schema !== 'windbot-public-observation-v1') fail('Expected a WindBot public observation trace (v1).');
        if (end || row.sequence !== sequence++) fail('Unexpected sequence or record after end.');
        if (!start) {
            if (row.kind !== 'start' || !label(row.duelId)) fail('Expected the start of one duel.');
            start = row;
            continue;
        }
        if (row.duelId !== start.duelId) fail('Mixed duel identifiers.');
        if (row.kind === 'end') { end = row; continue; }
        if (row.kind === 'outcome') continue;
        if (!['decision', 'selection', 'unsupported-prompt'].includes(row.kind)) fail('Unknown record type.');
        const issues = row.unsupported ?? [];
        if (!Array.isArray(issues) || issues.length > 128 || issues.some((x) => typeof x !== 'string')) fail('Invalid coverage notes.');
        const gap = row.kind === 'unsupported-prompt';
        // The first recorded decision may belong to a response on the other player's turn.
        const order = row.observation?.global?.isFirst;
        if (!gap && typeof order === 'boolean') {
            if (isFirst !== null && isFirst !== order) conflictingOrder = true;
            isFirst = order;
        }
        try {
            events.push({ sequence: row.sequence, recordedAt: label(row.recordedAt), issues: issues.map(label), gap,
                ...(gap ? { prompt: label(row.prompt), turn: null, choices: [], chain: [] } : decision(row)) });
        } catch (error) { fail(error.message); }
    }
    if (!start) throw new Error('This trace is empty.');
    const complete = end?.completed === true && [0, 1, 2].includes(end.outcome);
    return {
        duelId: label(start.duelId), agent: label(start.agent) || 'Unknown executor',
        isFirst: conflictingOrder ? null : isFirst,
        room: label(start.roomName), match: number(start.matchOrder), duel: number(start.duelNumber),
        started: label(start.recordedAt), events, result: complete ? ['Win', 'Loss', 'Draw'][end.outcome] : 'Incomplete',
        reason: end ? label(end.reason) : 'End record missing',
    };
}

export function summarize(events) {
    const turns = new Map();
    for (const event of events) {
        if (event.gap) continue; // An unsupported prompt has no recorded turn or snapshot.
        const { turn, player, botLP, opponentLP } = event;
        if (!turns.has(turn)) turns.set(turn, { turn, player, actions: 0, selections: 0, passes: 0, fallbacks: 0 });
        const item = turns.get(turn);
        if (!event.selection) ++item.actions;
        else if (!event.empty) ++item.selections;
        if (event.pass) ++item.passes;
        if (event.fallback) ++item.fallbacks;
        item.botLP = botLP;
        item.opponentLP = opponentLP;
    }
    return [...turns.values()];
}

// Count prompts, not copies or effect IDs. Being offered repeatedly is not evidence
// of a missed play. Targets and material selections are not activation opportunities.
export function reviewCards(events) {
    const cards = new Map();
    for (const event of events) {
        if (event.gap || (event.selection && !event.chainWindow)) continue;
        const offered = new Set(event.choices.map((c) => c.code).filter(Boolean));
        const selected = new Set(event.choices.filter((c) => c.selected).map((c) => c.code));
        for (const code of offered) {
            if (!cards.has(code)) cards.set(code, { code, offered: 0, chosen: 0, passes: 0,
                first: event.sequence, firstPass: null });
            const tally = cards.get(code);
            ++tally.offered;
            if (selected.has(code)) ++tally.chosen;
            if (event.pass) {
                ++tally.passes;
                tally.firstPass ??= event.sequence;
            }
        }
    }
    return [...cards.values()].sort((a, b) => b.passes - a.passes || b.offered - a.offered);
}

export function cardName(code, names) {
    return code ? names.get(code) || '#' + code : 'Hidden';
}

export function eventTitle(event, names) {
    if (event.gap) return event.prompt || 'Uncaptured prompt';
    if (event.empty) return 'No chain options';
    if (event.cancelled) return event.pass ? 'Pass chain' : 'Finish or cancel';
    const picked = event.choices.filter((choice) => choice.selected).sort((a, b) => a.selected - b.selected);
    if (!picked.length) return event.selection ? 'No cards selected' : 'Unmatched response';
    const cards = picked.filter((c) => c.location).map((c) => cardName(c.code, names));
    return [picked[0].action, cards.join(' + ')].filter(Boolean).join(' · ');
}

export function filterEvents(events, names, { turn, category, query }) {
    const needle = query.trim().toLowerCase();
    return events.filter((event) => {
        if (turn !== null && event.turn !== turn) return false;
        if (category === 'choices' && (event.empty || event.gap)) return false;
        if (category === 'gaps' && !event.gap && !event.issues.length) return false;
        if (category === 'actions' && (event.gap || event.selection)) return false;
        if (category === 'fallbacks' && !event.fallback) return false;
        if (category === 'passes' && !event.pass) return false;
        if (!needle) return true;
        if (needle === '#' + event.sequence) return true;
        return [eventTitle(event, names), event.prompt, event.phase, event.source, ...event.issues,
            ...event.choices.flatMap((c) => [c.code, c.action, cardName(c.code, names)]),
            ...event.chain.flatMap((c) => [c.code, cardName(c.code, names)])].join(' ').toLowerCase().includes(needle);
    });
}
