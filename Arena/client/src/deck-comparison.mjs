export const zones = { main: 'Main', extra: 'Extra', side: 'Side' };

// Keep the baseline independent of large script and graph responses.
export function deckSnapshot({ sections, cards }) {
    return {
        main: [...sections.main], extra: [...sections.extra], side: [...sections.side],
        names: Object.fromEntries(cards.map(({ id, name }) => [id, name])),
    };
}

export function deckYdk(list) {
    return ['#created by MDPro4 Deck Workshop', '#main', ...list.main,
        '#extra', ...list.extra, '!side', ...list.side, ''].join('\n');
}

export function changeCopy(list, zone, id, name, delta, overframes = {}) {
    // Adds prefer the mapped printing. Removing a copy always uses its exact ID.
    if (delta === 1) id = overframes[id] ?? id;
    const cards = [...list[zone]];
    const index = cards.lastIndexOf(id);
    if (delta === 1) cards.splice(index < 0 ? cards.length : index + 1, 0, id);
    else if (delta === -1 && index >= 0) cards.splice(index, 1);
    else throw new Error('Invalid copy adjustment.');
    return { ...list, [zone]: cards, names: { ...list.names, [id]: name } };
}

export function compareLists(baseline, draft) {
    const result = {};
    for (const zone of Object.keys(zones)) {
        const rows = new Map();
        for (const [field, list] of [['before', baseline], ['after', draft]]) {
            for (const id of list[zone]) {
                if (!rows.has(id)) rows.set(id, { id, name: list.names[id], before: 0, after: 0 });
                rows.get(id)[field]++;
            }
        }
        result[zone] = [...rows.values()];
    }
    return result;
}

// Probability that all draws miss a set of cards, sampling without replacement.
function miss(total, copies, hand) {
    if (total - copies < hand) return 0;
    let probability = 1;
    for (let i = 0; i < hand; i++) probability *= (total - copies - i) / (total - i);
    return probability;
}

export function openingOdds(main, roles, hand, overframes = {}) {
    const starters = main.filter(id => roles[overframes[id] ?? id] === 'starter').length;
    const unwanted = main.filter(id => roles[overframes[id] ?? id] === 'avoid').length;
    const total = main.length;
    if (total < hand) return { starters, unwanted, opens: null, drawsUnwanted: null, clean: null };
    const avoids = miss(total, unwanted, hand);
    return {
        starters, unwanted,
        opens: 1 - miss(total, starters, hand),
        drawsUnwanted: 1 - avoids,
        // A card can have only one role. Remove the hands that miss both groups.
        clean: avoids - miss(total, starters + unwanted, hand),
    };
}
