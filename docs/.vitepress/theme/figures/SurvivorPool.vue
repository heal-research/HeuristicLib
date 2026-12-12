<script setup lang="ts">
import { computed, ref } from "vue";
import HlFigure from "./HlFigure.vue";
const plus = ref(true);
const parents = [2, 9];
const children = [7, 4, 8, 5];
const winners = computed(() =>
    [...(plus.value ? parents : []), ...children].sort((a, b) => a - b).slice(0, parents.length),
);
</script>
<template>
    <HlFigure>
        <div class="hl-choices" role="group" aria-label="Survivor selection">
            <button type="button" :aria-pressed="plus" @click="plus = true">Plus (2 + 4)</button>
            <button type="button" :aria-pressed="!plus" @click="plus = false">Comma (2, 4)</button>
        </div>
        <div class="pool">
            <div v-for="(scores, i) in [parents, children, winners]" :key="i" :class="{ excluded: i === 0 && !plus }">
                <b>{{ ["Parents", "Children", "Survivors"][i] }}</b>
                <span v-for="score in scores" :key="score" :class="{ kept: winners.includes(score) }">{{ score }}</span>
            </div>
            <output>{{
                plus
                    ? "Parent 2 keeps its place alongside child 4."
                    : "Only children compete. The best score rises from 2 to 4."
            }}</output>
        </div>
        <template #caption><slot /></template>
    </HlFigure>
</template>
<style scoped>
.pool {
    max-width: 380px;
    margin: auto;
    font-size: var(--hl-fig-label);
    font-variant-numeric: tabular-nums;
}
.pool > div {
    display: flex;
    align-items: center;
    gap: 6px;
    padding: 8px 0;
}
.pool > div:last-of-type {
    border-top: 1px solid var(--vp-c-divider);
    margin: 4px 0;
}
b {
    flex: 1;
}
span {
    width: clamp(24px, 12cqi, 42px);
    text-align: center;
    border-radius: 4px;
    background: var(--vp-c-bg-soft);
}
.excluded span {
    text-decoration: line-through;
}
.kept {
    color: var(--hl-fig-execution);
    outline: 1px solid currentColor;
    font-weight: 650;
}
output {
    display: block;
    min-height: 3em;
}
</style>
