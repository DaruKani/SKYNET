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
