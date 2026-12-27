<script setup>
import { computed, onMounted, ref, shallowRef, watch } from 'vue';
import { cardName, eventTitle, filterEvents, readTrace, reviewCards, summarize } from './duel-review.mjs';
import { requestWorkshop } from './workshop-api.mjs';

defineEmits(['settings']);
const names = shallowRef(new Map());
const traces = shallowRef([]);
const active = ref(0);
const loading = ref(false);
const error = ref('');
const nameWarning = ref('');
const input = ref(null);
const turn = ref(null);
const category = ref('choices');
const query = ref('');
const cursor = ref(0);
const timeline = ref(null);
const dragging = ref(false);
const trace = computed(() => traces.value[active.value]);
const events = computed(() => trace.value?.events || []);
const results = computed(() => filterEvents(events.value, names.value, {
    turn: turn.value, category: category.value, query: query.value,
}));
const event = computed(() => results.value[cursor.value]);
const cards = computed(() => reviewCards(events.value));
const turns = computed(() => [...new Set(traces.value.flatMap((t) => t.turns.map((row) => row.turn)))].sort((a, b) => a - b));
const filters = [
    ['choices', 'Decisions'], ['actions', 'Main actions'], ['passes', 'Chain passes'],
    ['fallbacks', 'Fallbacks'], ['gaps', 'Coverage notes'], ['all', 'All prompts'],
];
const position = { 1: 'ATK', 2: 'Set', 4: 'DEF', 8: 'Set' };
const name = (code) => cardName(code, names.value);
const title = (item) => eventTitle(item, names.value);

onMounted(async () => {
    const index = new Map();
    const missing = [];
    for (const format of ['standard', 'rush']) {
        try {
            const rows = await requestWorkshop('/api/workshop/card-names?format=' + format);
            for (const [id, label] of rows) if (Number.isSafeInteger(id) && typeof label === 'string') index.set(id, label);
        } catch { missing.push(format); }
    }
    names.value = index;
    if (missing.length) nameWarning.value = 'Showing IDs for unavailable card names (' + missing.join(', ') + ').';
});

function resetFilters() {
    turn.value = null;
    query.value = '';
    category.value = events.value.some((item) => !item.empty && !item.gap) ? 'choices' : 'all';
}

function selectTrace(index) {
    active.value = index;
    resetFilters();
}

async function load(files) {
    dragging.value = false;
    if (loading.value || !files.length) return;
    if (files.length > 2) { error.value = 'Choose one recording or two to compare.'; return; }
    loading.value = true;
    error.value = '';
    try {
        const batch = [];
        for (const file of files) {
            const parsed = await readTrace(file);
            const turns = summarize(parsed.events);
            const total = (key) => turns.reduce((sum, item) => sum + item[key], 0);
            batch.push({ ...parsed, file: file.name, turns, byTurn: new Map(turns.map((item) => [item.turn, item])), actions: total('actions'),
                fallbacks: total('fallbacks'), gaps: parsed.events.filter((item) => item.gap).length });
        }
        // Opening one file beside a review keeps the first file as the baseline.
        if (batch.length === 1 && traces.value.length === 1) batch.unshift(traces.value[0]);
        if (batch.length === 2 && batch[0].duelId === batch[1].duelId) throw new Error('Both files describe the same client recording.');
        traces.value = batch;
        selectTrace(batch.length - 1);
    } catch (reason) { error.value = reason.message; }
    finally { loading.value = false; }
}

function remove(index) {
    traces.value = traces.value.filter((_, n) => n !== index);
    selectTrace(0);
    error.value = '';
}

function showTurn(index, id) {
    selectTrace(index);
    turn.value = id;
    if (!results.value.length) category.value = 'all';
}

function showCard(card) {
    resetFilters();
    query.value = String(card.code);
    const target = card.firstPass ?? card.first;
    cursor.value = Math.max(0, results.value.findIndex((entry) => entry.sequence === target));
    timeline.value?.closest('.inspector')?.scrollIntoView({ block: 'nearest' });
}

watch(results, () => { cursor.value = 0; }, { flush: 'sync' });
watch(event, () => {
    const list = timeline.value;
    const row = list?.querySelector('[aria-current="step"]');
    if (!row) return;
    if (row.offsetTop < list.scrollTop || row.offsetTop + row.offsetHeight > list.scrollTop + list.clientHeight) {
        list.scrollTop = row.offsetTop - (list.clientHeight - row.offsetHeight) / 2;
    }
}, { flush: 'post' });

function download() {
    // A compact review of this perspective only. Retain the recorded IDs and decision
    // sources, but omit filenames, room names, absolute timestamps and raw input.
    const prompts = results.value.map((item) => ({
        sequence: item.sequence, turn: item.turn, player: item.player, phase: item.phase,
        botLP: item.botLP, opponentLP: item.opponentLP, prompt: item.prompt, action: title(item),
        source: item.source, fallback: item.fallback, offered: item.gap ? undefined : item.choices.length,
        selected: item.choices.filter((choice) => choice.selected).sort((a, b) => a.selected - b.selected),
        cancelled: item.cancelled, wire: item.wire, bytes: item.bytes, issues: item.issues,
    }));
    const doc = { schema: 'arena-duel-review-v1', agent: trace.value.agent, duelId: trace.value.duelId,
        result: trace.value.result, isFirst: trace.value.isFirst, prompts };
    const blob = new Blob([JSON.stringify(doc, null, 2)], { type: 'application/json' });
    const link = document.createElement('a');
    link.href = URL.createObjectURL(blob);
    link.download = 'duel-review-' + (active.value === 0 ? 'A' : 'B') + '.json';
    link.click();
    setTimeout(() => URL.revokeObjectURL(link.href), 1000);
}
</script>

<template>
    <main class="deck-workshop review" @dragover.prevent="dragging = true" @drop.prevent="load($event.dataTransfer.files)"
        @dragleave.self="dragging = false" :class="{ dragging }">
        <header class="dw-heading">
            <div>
                <span class="dw-eyebrow"><i class="dw-signal"></i>WINDBOT / LOCAL TRACES</span>
                <h1>Duel <em>review</em></h1>
                <p>Inspect a bot’s choices turn by turn. Open two recordings to compare how they played.</p>
            </div>
            <input ref="input" type="file" accept=".jsonl,.gz" hidden multiple
                @change="load(Array.from($event.target.files)); $event.target.value = ''">
            <div class="tools" v-if="trace">
                <button class="dw-button dw-button-subtle" :disabled="loading" @click="remove(active)">
                    Close {{ active === 0 ? 'A' : 'B' }}
                </button>
                <button class="dw-button dw-button-primary" :disabled="loading" @click="input.click()">
                    {{ loading ? 'Opening…' : traces.length === 1 ? 'Compare trace' : 'Open new files' }}
                </button>
            </div>
        </header>
        <p v-if="error" class="notice" role="alert">{{ error }}</p>
        <p v-if="nameWarning" class="notice" role="status">{{ nameWarning }}</p>
        <section v-if="!trace" class="intro">
            <div class="drop">
                <svg viewBox="0 0 170 88" aria-hidden="true">
                    <g v-for="i in [0,1,2]" :key="i" :transform="'translate(' + (19+i*46) + ' ' + (i===1?10:21) + ')'">
                        <rect width="39" height="54" rx="4" :class="{ highlighted: i===1 }"/>
                        <path d="M7 39h25M7 45h17M7 8h25v24H7z"/>
                    </g>
                    <path d="M79 22v15l12-7.5Z" class="play"/>
                </svg>
                <h2>Drop WindBot traces here</h2>
                <p>One or two public observation files · JSONL or JSONL.gz · 16 MiB each</p>
                <button class="dw-button dw-button-primary" :disabled="loading" @click="input.click()">
                    {{ loading ? 'Opening…' : 'Choose files' }}
                </button>
            </div>
            <div class="instructions">
                <span class="dw-eyebrow">RECORD A MATCH</span>
                <h2>New to duel traces?</h2>
                <ol>
                    <li>In <button class="dw-text-button" @click="$emit('settings')">Settings</button>, choose a local WindBot under Agents.</li>
                    <li>Enable structured duel traces, choose an output directory and run a match.</li>
                    <li>Open the participant’s JSONL file from its experiment and room folder.</li>
                </ol>
                <p>Files stay in this tab. The viewer keeps each bot’s perspective separate. Opening a trace never starts training.</p>
            </div>
        </section>

        <template v-else>
            <div class="captures">
                <button v-for="(capture, index) in traces" :key="capture.duelId" class="capture"
                    :aria-pressed="active === index" @click="selectTrace(index)">
                    <b class="badge">{{ index === 0 ? 'A' : 'B' }}</b>
                    <span class="identity"><strong>{{ capture.agent }}</strong>
                        <small>{{ capture.isFirst === null ? 'Play order unknown' : capture.isFirst ? 'Played first' : 'Played second' }}</small>
                        <small>{{ [capture.room, capture.match != null ? 'Match ' + capture.match : '', capture.duel ? 'Duel ' + capture.duel : ''].filter(Boolean).join(' · ') || capture.file }}</small>
                    </span>
                    <span><strong>{{ capture.turns.length }}</strong><small>Turns</small></span>
                    <span><strong>{{ capture.actions }}</strong><small>Main actions</small></span>
                    <span><strong>{{ capture.fallbacks }}</strong><small>Fallbacks</small></span>
                    <span class="status" :class="{ warn: capture.result === 'Incomplete' }">{{ capture.result }}</span>
                </button>
            </div>
            <details class="summary" :open="traces.length === 2">
                <summary>{{ traces.length === 2 ? 'Compare turns' : 'Turn summary' }} · {{ trace.gaps }} uncaptured prompts in {{ active === 0 ? 'A' : 'B' }}</summary>
                <div class="summary-content">
                    <p>Choose a turn to open its prompts. Each row uses the last recorded LP for that turn, bot first. Fallbacks include default phase changes.</p>
                    <div class="table-wrap">
                        <table>
                            <thead><tr><th>Turn</th><th v-for="(cap,i) in traces" :key="i">{{ i===0 ? 'A' : 'B' }} · {{ cap.agent }}</th></tr></thead>
                            <tbody>
                                <tr v-for="id in turns" :key="id">
                                    <th>{{ id }}</th>
                                    <td v-for="(cap,i) in traces" :key="i">
                                        <button class="turn-link" v-for="item in [cap.byTurn.get(id)].filter(Boolean)"
                                            :key="item.turn" @click="showTurn(i, id)">
                                            <span>{{ item.player }} · {{ item.botLP ?? '–' }} / {{ item.opponentLP ?? '–' }} LP</span>
                                            Main {{ item.actions }} · Selections {{ item.selections }} · Passes {{ item.passes }} · Fallbacks {{ item.fallbacks }}
                                        </button>
                                    </td>
                                </tr>
                            </tbody>
                        </table>
                    </div>
                    <p v-for="(cap, i) in traces" :key="i" class="meta">{{ i === 0 ? 'A' : 'B' }} · {{ cap.file }} · {{ cap.started }} · {{ cap.duelId }} · {{ cap.reason }}</p>
                    <p>Snapshots are incomplete. Submitted actions may be negated. Results describe individual recordings and never change Arena rankings.</p>
                </div>
            </details>
            <details class="summary" v-if="cards.length">
                <summary>Card usage · {{ cards.length }} visible cards offered for actions or chains</summary>
                <div class="summary-content">
                    <p>Each prompt counts once per card, even with multiple copies or effects. A pass can be intentional. Select a card to inspect its first pass or first offer and search all its prompts.</p>
                    <div class="table-wrap">
                        <table>
                            <thead><tr><th>Card</th><th>Offered</th><th>Chosen</th><th>Chain passes</th><th>Inspect</th></tr></thead>
                            <tbody>
                                <tr v-for="card in cards" :key="card.code">
                                    <td><button class="turn-link" @click="showCard(card)"><span>{{ name(card.code) }}</span></button></td>
                                    <td>{{ card.offered }}</td><td>{{ card.chosen }}</td><td>{{ card.passes }}</td>
                                    <td><button class="turn-link" @click="showCard(card)"><span>#{{ card.firstPass ?? card.first }} →</span></button></td>
                                </tr>
                            </tbody>
                        </table>
                    </div>
                </div>
            </details>
            <div class="tools filters">
                <select v-model="turn" aria-label="Turn">
                    <option :value="null">All turns</option>
                    <option v-for="row in trace.turns" :key="row.turn" :value="row.turn">T{{ row.turn }} · {{ row.player }}</option>
                </select>
                <select v-model="category" aria-label="Prompt filter">
                    <option v-for="[key, text] in filters" :key="key" :value="key">{{ text }}</option>
                </select>
                <input type="search" v-model="query" aria-label="Search prompts" placeholder="Card, ID, source, #event…">
                <button class="dw-button dw-button-subtle" @click="resetFilters">Reset</button>
                <button class="dw-button dw-button-subtle" :disabled="!results.length" @click="download">Export filtered JSON</button>
            </div>
            <section v-if="event" class="inspector">
                <aside>
                    <div class="stepper">
                        <strong>{{ cursor + 1 }} / {{ results.length }} prompts</strong>
                        <button :disabled="cursor === 0" aria-label="Previous prompt" @click="cursor--">←</button>
                        <button :disabled="cursor >= results.length - 1" aria-label="Next prompt" @click="cursor++">→</button>
                    </div>
                    <div class="timeline" ref="timeline">
                        <button class="row" v-for="(item, index) in results" :key="item.sequence" @click="cursor = index"
                            :aria-current="index === cursor ? 'step' : undefined">
                            <small>#{{ item.sequence }} · {{ item.gap ? 'Uncaptured' : 'T' + item.turn + ' · ' + item.player + ' · ' + item.phase }}
                                <b class="warn" v-if="item.fallback">Fallback</b>
                            </small>
                            <span>{{ title(item) }}</span>
                        </button>
                    </div>
                </aside>
                <article :key="event.sequence + '-' + active">
                    <div class="dw-eyebrow">#{{ event.sequence }} · {{ event.prompt }} <span v-if="event.phase"> / {{ event.phase }}</span></div>
                    <h2>{{ title(event) }}</h2>
                    <p v-if="event.gap">WindBot recorded the prompt type only. Its turn, options and response are unknown.</p>
                    <template v-else>
                        <p class="source" :class="{ warn: event.fallback }">{{ event.source || 'Decision source unavailable' }}</p>
                        <div class="lp">
                            <div v-for="(life,i) in [event.botLP, event.opponentLP]" :key="i">
                                <span>{{ i === 0 ? 'Bot' : 'Opponent' }} <b>{{ life ?? '–' }} LP</b></span>
                                <div><i :style="{ width: Math.min(100, Math.max(0, life / Math.max(8000, event.botLP, event.opponentLP) * 100)) + '%' }"></i></div>
                            </div>
                        </div>
                        <div class="block" v-if="event.chain.length">
                            <h3>Chain at the prompt</h3>
                            <p v-for="link in event.chain" :key="link.index">
                                <b>CL{{ link.index }}</b> · {{ name(link.code) }} · {{ link.location }}
                                <span v-if="link.resolving" class="selected">Resolving</span>
                            </p>
                        </div>
                        <div class="block">
                            <h3>Offered choices <small>{{ event.choices.length }}</small></h3>
                            <p v-if="event.selection">Choose {{ event.selection.min }}–{{ event.selection.max }} · {{ event.selection.cancelable ? 'Can finish or cancel' : 'Required' }} · Hint {{ event.selection.hint }}</p>
                            <div class="table-wrap" v-if="event.choices.length">
                                <table>
                                    <thead><tr><th>ID</th><th class="choice-name">Action / card</th><th>Location</th><th>Effect ID</th><th>Reply</th></tr></thead>
                                    <tbody>
                                        <tr v-for="c in event.choices" :key="c.id" :class="{ picked: c.selected }">
                                            <td>{{ c.id }}</td>
                                            <td>{{ c.action }}<b v-if="c.location"> · {{ name(c.code) }}</b>
                                                <small v-if="c.code"> #{{ c.code }}</small><small v-if="c.mandatory"> · Forced</small></td>
                                            <td>{{ c.location || '–' }}</td>
                                            <td>{{ c.description ?? '–' }}</td>
                                            <td><span v-if="c.selected" class="selected">Pick {{ c.selected }}</span>
                                                <small v-if="c.wire != null" class="wire">Wire {{ c.wire }}</small></td>
                                        </tr>
                                    </tbody>
                                </table>
                            </div>
                            <p class="meta">Wire {{ event.wire ?? '–' }} <template v-if="event.bytes.length"> · Bytes {{ event.bytes.join(' ') }}</template></p>
                        </div>
                        <details class="block">
                            <summary>Board before response</summary>
                            <div v-for="(side,i) in event.board" :key="i" class="side">
                                <h3>{{ i === 0 ? 'Bot' : 'Opponent' }}</h3>
                                <p class="counts"><span v-for="(value, key) in side.counts" :key="key">{{ key }} {{ value ?? '–' }}</span></p>
                                <div class="card-grid">
                                    <div v-for="(card,index) in side.cards.filter((c) => c.code || ['Monster', 'Spell / trap'].includes(c.zone))" :key="index">
                                        <small>{{ card.zone }} {{ card.slot + 1 }} · {{ position[card.position] || '' }}</small>
                                        <b>{{ name(card.code) }}</b>
                                        <small v-if="card.code">#{{ card.code }} <template v-if="card.atk != null"> · {{ card.atk }}/{{ card.def }}</template> {{ card.negated ? ' · Negated' : '' }}</small>
                                    </div>
                                </div>
                            </div>
                        </details>
                    </template>
                    <div class="block" v-if="event.issues.length">
                        <h3>Coverage notes</h3>
                        <span class="issue" v-for="text in event.issues" :key="text">{{ text.replaceAll('-', ' ') }}</span>
                    </div>
                </article>
            </section>
            <div v-else class="empty">
                <h2>{{ events.length ? 'No matching prompts' : 'No prompts in this recording' }}</h2>
                <p v-if="events.length">Try another turn or show all prompts, including empty chains and uncaptured decisions.</p>
                <button v-if="events.length" class="dw-button dw-button-subtle" @click="resetFilters(); category = 'all'">Show all prompts</button>
            </div>
            <p class="footnote">Decisions hide empty chains and uncaptured prompts. Unstamped prompts appear under All turns only. Exports contain the selected recording’s filtered responses. Files stay in this tab.</p>
        </template>
    </main>
</template>

<style scoped src="./duel-review.css"></style>
