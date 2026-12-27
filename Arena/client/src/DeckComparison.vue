<script setup>
import { computed, ref, shallowRef, watch } from 'vue';
import { changeCopy, compareLists, deckSnapshot, deckYdk, openingOdds, zones } from './deck-comparison.mjs';
import { requestWorkshop } from './workshop-api.mjs';

const props = defineProps({
    analysis: { type: Object, required: true },
    name: String,
    disabled: Boolean,
    limit: { type: Number, required: true },
});
const emit = defineEmits(['apply', 'download', 'pending']);
const original = computed(() => deckSnapshot(props.analysis));
const baseline = shallowRef(null);
const baselineName = ref('');
const draft = shallowRef(original.value);
const roles = ref({});
const zone = ref('main');
const hand = ref(5);
const changesOnly = ref(false);
const query = ref('');
const preferred = computed(() => props.analysis.overframes || {});
const confirmation = ref('');
const catalog = shallowRef(null);
const loading = ref(false);
const error = ref('');
const output = computed(() => deckYdk(draft.value));
const pending = computed(() => output.value !== props.analysis.normalizedYdk);
const rows = computed(() => compareLists(baseline.value || original.value, draft.value));
const displayed = computed(() => rows.value[zone.value].filter(row => !changesOnly.value || row.before !== row.after));
const changes = computed(() => Object.values(rows.value).flat().filter(row => row.before !== row.after).length);
const total = computed(() => Object.keys(zones).reduce((sum, key) => sum + draft.value[key].length, 0));
const before = computed(() => openingOdds((baseline.value || original.value).main, roles.value, hand.value, preferred.value));
const after = computed(() => openingOdds(draft.value.main, roles.value, hand.value, preferred.value));
const metrics = computed(() => [
    { key: 'opens', label: 'At least one starter', active: before.value.starters || after.value.starters },
    { key: 'drawsUnwanted', label: 'At least one card to avoid', active: before.value.unwanted || after.value.unwanted },
    { key: 'clean', label: 'Starter without any to avoid', active: (before.value.starters || after.value.starters)
        && (before.value.unwanted || after.value.unwanted) },
]);

watch(pending, value => emit('pending', value));
watch(original, value => {
    draft.value = value;
    query.value = '';
    confirmation.value = '';
    changesOnly.value = false;
});

function pin() {
    baseline.value = original.value;
    baselineName.value = props.name || 'Analyzed list';
}

function percent(value) {
    return value == null ? '—' : (100 * value).toFixed(2) + '%';
}
function difference(a, b) {
    if (a == null || b == null) return '—';
    const change = Math.round((b - a) * 10000) / 100;
    return (change > 0 ? '+' : '') + change.toFixed(2) + ' pp';
}

async function loadCatalog() {
    if (catalog.value || loading.value) return;
    loading.value = true;
    error.value = '';
    try {
        catalog.value = await requestWorkshop('/api/workshop/card-names?format=standard');
    } catch (failure) {
        error.value = failure.message;
    } finally { loading.value = false; }
}
const matches = computed(() => {
    const key = query.value.trim().toLowerCase();
    if (!key || !catalog.value) return [];
    return catalog.value.filter(([id, name]) => String(id) === key || name?.toLowerCase().includes(key)).slice(0, 10);
});

function edit(id, name, delta) {
    if (props.disabled || (delta > 0 && total.value >= props.limit)) return;
    draft.value = changeCopy(draft.value, zone.value, id, name, delta, preferred.value);
    confirmation.value = delta === 1 && preferred.value[id]
        ? 'Added ' + name + ' as Overframe ' + preferred.value[id] + ' in ' + zones[zone.value] + '.'
        : '';
    query.value = '';
}
</script>

<template>
    <details class="tuner" @toggle="$event.target.open && !baseline && pin()">
        <summary>
            <strong>Tune your deck</strong>
            <span>{{ pending ? 'Draft changes · apply before launching' : 'Compare lists and check opening hands' }}</span>
        </summary>
        <div class="topline">
            <strong>Baseline · {{ baselineName }}</strong>
            <button class="dw-text-button" :disabled="disabled || pending" @click="pin">Set analyzed list as baseline</button>
            <button class="dw-text-button" :disabled="disabled || !baseline || pending" @click="draft = baseline">Restore baseline to draft</button>
            <button class="dw-text-button" @click="roles = {}">Clear roles</button>
            <label>Cards drawn
                <select v-model.number="hand"><option>5</option><option>6</option></select>
            </label>
        </div>
        <p>Mark Main Deck cards as starters or cards you want to avoid. Edit copies here or analyze a second YDK to compare it to this baseline. Reloading clears the baseline.</p>
        <div class="metrics" aria-live="polite">
            <div v-for="metric in metrics" :key="metric.key">
                <span>{{ metric.label }}</span>
                <div v-if="metric.active">
                    {{ percent(before[metric.key]) }} → <strong>{{ percent(after[metric.key]) }}</strong>
                    <small>{{ difference(before[metric.key], after[metric.key]) }}</small>
                </div>
                <div v-else>Choose {{ metric.key === 'opens' ? 'a starter' : metric.key === 'drawsUnwanted' ? 'a card to avoid' : 'both roles' }}</div>
            </div>
        </div>
        <p>Baseline → draft · {{ before.starters }} → {{ after.starters }} starter copies · {{ before.unwanted }} → {{ after.unwanted }} to avoid.
            Exact draws without replacement. Changes use percentage points (pp). These odds do not account for legal combos or interruptions.</p>
        <p v-if="before.opens === null || after.opens === null" role="status">A Main Deck has fewer than {{ hand }} cards. Its odds are unavailable.</p>
        <div class="controls">
            <button v-for="(label, key) in zones" :key="key" class="dw-button dw-button-subtle"
                :aria-pressed="zone === key" @click="zone = key">
                {{ label }} {{ (baseline || original)[key].length }} → {{ draft[key].length }}
            </button>
            <label><input v-model="changesOnly" type="checkbox"> Changes only ({{ changes }} across all sections)</label>
        </div>
        <div class="search">
            <input v-model="query" type="search" :placeholder="'Add to ' + zones[zone] + ' by name or card ID'"
                :aria-label="'Add to ' + zones[zone] + ' by name or card ID'" :disabled="disabled"
                @focus="loadCatalog" @input="loadCatalog" @keydown.esc="query = ''">
            <p v-if="error" role="alert">{{ error }}</p>
            <p v-else-if="loading && query">Loading card names…</p>
            <template v-else-if="query.trim()">
                <p v-if="!matches.length">No matching cards in the Standard database.</p>
                <button v-for="[id, name] in matches" :key="id" class="dw-button dw-button-subtle"
                    :disabled="disabled || total >= limit" @click="edit(id, name, 1)">
                    + {{ name }} · {{ id }}
                </button>
            </template>
        </div>
        <p>New copies prefer available Overframe prints. Base and Overframe share one role. Remove copies by their displayed printing.</p>
        <p v-if="confirmation" role="status">{{ confirmation }}</p>
        <div class="list">
            <div class="row heading" :class="{ secondary: zone !== 'main' }">
                <span>Card</span><span v-if="zone === 'main'">Role</span><span>Base</span><span>Draft</span><span>Δ</span>
            </div>
            <div v-for="row in displayed" :key="row.id" class="row" :class="{ secondary: zone !== 'main' }">
                <div>{{ row.name }} <small>{{ row.id }}</small></div>
                <select v-if="zone === 'main'" v-model="roles[preferred[row.id] ?? row.id]" :aria-label="'Role for ' + row.name">
                    <option :value="undefined">Other</option><option value="starter">Starter</option><option value="avoid">Avoid</option>
                </select>
                <span>{{ row.before }}</span>
                <div class="adjust">
                    <button :disabled="disabled || !row.after" :aria-label="'Remove one ' + row.name" @click="edit(row.id, row.name, -1)">−</button>
                    {{ row.after }}
                    <button :disabled="disabled || total >= limit" :aria-label="'Add one ' + row.name" @click="edit(row.id, row.name, 1)">+</button>
                </div>
                <span :class="{ added: row.after > row.before, removed: row.after < row.before }">
                    {{ row.after > row.before ? '+' : '' }}{{ row.after - row.before || '·' }}
                </span>
            </div>
            <p v-if="!displayed.length">No {{ changesOnly ? 'changes' : 'cards' }} in {{ zones[zone] }}.</p>
        </div>
        <p>Applying replaces the input with the draft’s card sections. Custom comments are omitted. Verify card limits, sections and the banlist with your duel host.</p>
        <p v-if="total >= limit" role="status">Workshop limit reached. Remove a card before adding another.</p>
        <div class="controls">
            <button class="dw-button dw-button-primary" :disabled="disabled || !pending || !total" @click="emit('apply', output)">Apply and analyze</button>
            <button class="dw-button dw-button-subtle" :disabled="disabled || !pending" @click="draft = original; confirmation = ''">Discard draft</button>
            <button class="dw-button dw-button-subtle" :disabled="disabled || !total" @click="emit('download', output)">↓ Draft YDK</button>
        </div>
    </details>
</template>

<style scoped>
.tuner { margin: 14px 0; padding: 16px 20px; border: 1px solid var(--dw-border); background: var(--dw-panel); border-radius: 12px; font-size: 13px; }
summary { cursor: pointer; color: var(--dw-cyan); }
summary strong { color: var(--dw-text); font-size: 14px; margin: 0 12px 0 6px; }
.topline, .controls, .adjust, label { display: flex; flex-wrap: wrap; align-items: center; gap: 10px; }
.topline { margin-top: 20px; }
.topline strong { overflow-wrap: anywhere; }
.topline label { margin-left: auto; }
p, small, .heading, .metrics span { color: var(--dw-muted); font-size: 12px; }
.metrics { display: grid; grid-template-columns: repeat(auto-fit, minmax(min(255px, 100%), 1fr)); gap: 10px; }
.metrics > div { background: var(--dw-panel-alt); padding: 12px 14px; border-radius: 8px; }
.metrics span { display: block; margin-bottom: 5px; }
.metrics strong { font-size: 17px; color: var(--dw-cyan); }
small { margin-left: 6px; }
select, input[type="search"], .adjust button { padding: 6px; color: var(--dw-text); border: 1px solid var(--dw-border); background: var(--dw-bg); border-radius: 6px; }
.search { margin: 10px 0; }
.search input, .search button { display: block; text-align: left; width: 100%; padding: 9px; }
.controls button[aria-pressed="true"] { border-color: var(--dw-cyan); color: var(--dw-cyan); }
.list { max-height: 330px; overflow: auto; font-variant-numeric: tabular-nums; }
.row { display: grid; align-items: center; grid-template-columns: 1fr 90px 42px 100px 36px; gap: 10px; min-width: 470px; padding: 7px; border-bottom: 1px solid var(--dw-border); }
.row.secondary { grid-template-columns: 1fr 42px 100px 36px; min-width: 370px; }
.row.heading { position: sticky; top: 0; background: var(--dw-panel-alt); z-index: 1; }
.row > span { text-align: center; }
.row > :first-child { text-align: left; overflow-wrap: anywhere; }
.adjust { justify-content: space-between; gap: 2px; }
.adjust button { height: 30px; width: 30px; padding: 0; }
.added { color: var(--dw-cyan); }
.removed { color: var(--dw-accent); }
</style>
