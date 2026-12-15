<script setup lang="ts">
import { computed, ref } from "vue";
import HlFigure from "./HlFigure.vue";

// Keep neighbors fixed to isolate the choice of stopping rule from random generation.
const current = 10;
const scores = [12, 11, 9, 7, 14, 5, 3, 6];
const size = ref(2);
const groups = computed(() =>
    Array.from({ length: scores.length / size.value }, (_, i) => scores.slice(i * size.value, (i + 1) * size.value)),
);
const first = computed(() => groups.value.findIndex((batch) => Math.min(...batch) < current) + 1);
const rows = computed(() =>
    [
        { name: "FirstImprovement", count: first.value * size.value },
        { name: "BestImprovement", count: scores.length },
    ].map((row) => ({ ...row, chosen: Math.min(...scores.slice(0, row.count)) })),
);
</script>
<template>
    <HlFigure>
        <div class="hl-choices" role="group" aria-label="Neighbors per batch">
            <button type="button" v-for="n in [1, 2, 8]" :key="n" :aria-pressed="size === n" @click="size = n">
                Batch size {{ n }}
            </button>
        </div>
        <div class="neighbors hl-fig__diagram">
            <div class="hint">Current score {{ current }} · Minimize</div>
            <div v-for="row in rows" :key="row.name" class="policy">
                <b>{{ row.name }}</b>
                <div class="groups" aria-hidden="true">
                    <div
                        class="batch"
                        v-for="(batch, i) in groups"
                        :key="i"
                        :class="{ skipped: i * size >= row.count }"
                    >
                        <span v-for="score in batch" :key="score" :class="{ chosen: score === row.chosen }">{{
                            score
                        }}</span>
                    </div>
                </div>
                <output>{{ row.count }} evaluated · Move to {{ row.chosen }}</output>
            </div>
            <span class="hl-sr">Neighbor scores in order are {{ scores.join(", ") }}.</span>
        </div>
        <template #caption><slot /></template>
    </HlFigure>
</template>
<style scoped>
.neighbors {
    max-width: 480px;
    margin: auto;
    font-size: 13px;
    line-height: 1.55;
    font-variant-numeric: tabular-nums;
}
.hint {
    text-align: center;
}
.policy {
    margin-top: 14px;
}
.groups,
.batch {
    display: flex;
}
.groups {
    gap: clamp(3px, 1.3cqw, 8px);
    margin: 5px 0;
}
.batch {
    flex: 1;
    background: var(--vp-c-bg-soft);
    border-radius: 5px;
    overflow: hidden;
    border: 1px solid var(--hl-fig-brand-line);
}
span {
    flex: 1;
    text-align: center;
    line-height: 28px;
}
.skipped {
    background: none;
    border-style: dashed;
    border-color: var(--vp-c-divider);
    color: var(--vp-c-text-2);
}
.chosen {
    color: var(--vp-c-bg);
    background: var(--vp-c-brand-1);
    font-weight: 600;
}
output,
.hint {
    color: var(--vp-c-text-2);
}
</style>
