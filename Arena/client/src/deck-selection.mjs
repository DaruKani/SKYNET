export function filterDecks(options, search) {
    const query = search.trim().toLocaleLowerCase();
    return query ? options.filter(({ value, currentLabel }) => (
        value.toLocaleLowerCase().includes(query)
        || currentLabel.toLocaleLowerCase().includes(query)
    )) : options;
}

// An empty decks array in the launch request means the server chooses every
// eligible deck. Preview that set from the full Standard catalog, before search.
export function bulkSelection(options, challenger = '') {
    const target = challenger.trim();
    return new Set(options
        .filter(({ aiLevel, value }) => aiLevel !== 1 && value !== target)
        .map(({ value }) => value));
}

export function selectionSummary(kind, count, matches) {
    if (kind === 'ranking' && count < 2) return { issue: 'Select at least two decks.' };
    if (!count) return { issue: kind === 'challenge' ? 'Select an opponent.' : 'Select a deck.' };
    if (kind === 'tag' || kind === 'ranking') {
        return { summary: `${count} ${count === 1 ? 'deck' : 'decks'} · Runs until stopped` };
    }
    if (!Number.isInteger(matches) || matches < 1 || matches > 10000) {
        return { issue: 'Enter 1 to 10,000 matches.' };
    }
    const total = count * matches;
    return { summary: `${total.toLocaleString()} ${total === 1 ? 'match' : 'matches'} total` };
}
