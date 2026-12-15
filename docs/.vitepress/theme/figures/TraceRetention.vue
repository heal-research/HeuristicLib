<script setup lang="ts">
import { computed, ref } from "vue";
import HlFigure from "./HlFigure.vue";

const values = [8, 8, 6, 6, 7, 5, 5];
const policies = [
    { label: "EveryObservation", keep: () => true },
    { label: "EveryNth(2)", keep: (i: number) => (i + 1) % 2 === 0 },
    { label: "OnChange", keep: (i: number) => i === 0 || values[i] !== values[i - 1] },
    { label: "LatestOnly", keep: (i: number) => i === values.length - 1 },
];
const selected = ref(policies[2]);
const rows = computed(() => values.map((v, i) => [i + 1, v, selected.value.keep(i) ? v : "—"]));
const kept = computed(() => rows.value.filter((r) => r[2] !== "—").map((r) => r[0]));
</script>
<template>
    <HlFigure :table-headers="['Observation', 'Value', 'Stored value']" :table-rows="rows">
        <div class="hl-choices" role="group" aria-label="Trace retention policy">
            <button
                type="button"
                v-for="policy in policies"
                :key="policy.label"
                :aria-pressed="selected.label === policy.label"
                @click="selected = policy"
            >
                {{ policy.label }}
            </button>
        </div>
        <div class="trace hl-fig__diagram">
            <div class="grid" aria-hidden="true">
                <span>Observation</span>
                <span v-for="n in values.length" :key="n">{{ n }}</span>
                <span>Value</span>
                <b v-for="row in rows" :key="row[0]">{{ row[1] }}</b>
                <span>Stored</span>
                <b v-for="row in rows" :key="row[0]" :class="{ kept: row[2] !== '—' }">{{ row[2] }}</b>
            </div>
            <output
                >{{ kept.length }} of {{ values.length }} saved at
                {{ kept.length === 1 ? "observation" : "observations" }} {{ kept.join(", ") }}.</output
            >
        </div>
        <template #caption><slot /></template>
    </HlFigure>
</template>
<style scoped>
.trace {
    max-width: 460px;
    margin: auto;
    font-size: 13px;
    line-height: 1.55;
    text-align: center;
}
.grid {
    display: grid;
    grid-template-columns: auto repeat(7, 1fr);
    gap: clamp(2px, 0.55vw, 6px);
    align-items: center;
    font-variant-numeric: tabular-nums;
}
span {
    color: var(--vp-c-text-2);
}
span:nth-child(8n + 1) {
    text-align: left;
    padding-right: 4px;
}
b {
    background: var(--vp-c-bg-soft);
    font-weight: 550;
    line-height: 30px;
    border-radius: 4px;
}
.kept {
    background: var(--vp-c-brand-1);
    color: var(--vp-c-bg);
}
output {
    display: block;
    font-size: 14px;
    margin-top: 14px;
}
</style>
