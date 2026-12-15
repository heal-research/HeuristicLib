<script setup lang="ts">
import { computed, ref } from "vue";
import HlFigure from "./HlFigure.vue";

const values = ref([3, -4, 2]);
const squares = computed(() => values.value.map((value) => value * value));
const score = computed(() => squares.value.reduce((sum, n) => sum + n, 0));
</script>

<template>
    <HlFigure>
        <div class="sphere hl-fig__diagram">
            <label v-for="(_, i) in values" :key="i">
                <span
                    >x<sub>{{ i }}</sub></span
                >
                <input type="range" min="-10" max="10" v-model.number="values[i]" :aria-label="'Coordinate ' + i" />
                <span>{{ values[i] }}</span>
                <span>{{ squares[i] }}</span>
            </label>
            <div class="columns" aria-hidden="true">
                <span>−10</span><span>10</span><span>Value</span><span>Square</span>
            </div>
            <output
                >{{ squares.join(" + ") }} = <b>{{ score }}</b></output
            >
            <div class="hl-choices" role="group" aria-label="Example vectors">
                <button type="button" @click="values = [3, -4, 2]">Reset vector</button>
                <button type="button" @click="values = [0, 0, 0]">Show minimum</button>
            </div>
        </div>
        <template #caption><slot /></template>
    </HlFigure>
</template>

<style scoped>
.sphere {
    max-width: 440px;
    margin: auto;
    font-size: 14px;
    font-variant-numeric: tabular-nums;
}
label,
.columns {
    display: grid;
    grid-template-columns: 24px 1fr 44px 54px;
    gap: 6px;
    text-align: right;
    align-items: center;
}
label span:first-child {
    text-align: left;
}
input {
    width: 100%;
    min-width: 0;
    height: 32px;
    cursor: pointer;
    accent-color: var(--vp-c-brand-1);
}
.columns {
    font-size: 12px;
    color: var(--vp-c-text-2);
}
.columns span:first-child {
    transform: translateX(32px);
    text-align: left;
}
output {
    display: block;
    text-align: center;
    padding: 12px;
    font-family: var(--vp-font-family-mono);
}
b {
    color: var(--hl-fig-execution);
}
.hl-choices {
    margin: 0;
}
</style>
