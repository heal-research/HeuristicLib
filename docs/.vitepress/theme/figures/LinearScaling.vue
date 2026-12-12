<script setup lang="ts">
import { computed, ref } from "vue";
import HlFigure from "./HlFigure.vue";

const scaled = ref(false);
const inputs = [-2, -1, 0, 1, 2];
const target = (x: number) => x * x + 1;
const raw = (x: number) => 2 * x * x - 1;
const fitted = (x: number) => 0.5 * raw(x) + 1.5;
const rows = inputs.map((x) => [x, target(x), raw(x), fitted(x)]);
const px = (x: number) => 210 + 78 * x;
const py = (value: number) => 194 - 22 * value;
const curve = computed(() =>
    Array.from({ length: 101 }, (_, i) => {
        const x = i / 25 - 2;
        return px(x) + "," + py(scaled.value ? fitted(x) : raw(x));
    }).join(" "),
);
</script>

<template>
    <HlFigure :table-headers="['Input', 'Target', 'Raw', 'Scaled']" :table-rows="rows">
        <div class="hl-choices" role="group" aria-label="Apply a linear transformation">
            <button type="button" :aria-pressed="!scaled" @click="scaled = false">Raw tree</button>
            <button type="button" :aria-pressed="scaled" @click="scaled = true">Apply scaling</button>
        </div>
        <svg
            class="hl-fig__compact"
            viewBox="0 0 420 252"
            role="img"
            aria-label="The raw curve is too high at the edges and too low at the center. Scaling fits all five targets."
        >
            <g v-for="y in [-1, 1, 3, 5, 7]" :key="y">
                <path :d="'M40 ' + py(y) + 'h340'" stroke="var(--hl-fig-axis)" stroke-dasharray="3 4" />
                <text x="26" :y="py(y) + 4">{{ y }}</text>
            </g>
            <polyline :points="curve" fill="none" stroke="var(--vp-c-brand-1)" stroke-width="1.7" />
            <g v-for="x in inputs" :key="x">
                <circle
                    :cx="px(x)"
                    :cy="py(target(x))"
                    r="4.3"
                    stroke="var(--vp-c-bg)"
                    stroke-width="1.2"
                    fill="var(--hl-fig-edit)"
                />
                <text :x="px(x)" y="239">{{ x }}</text>
            </g>
        </svg>
        <output>{{ scaled ? "0.5 × (2x² − 1) + 1.5 = x² + 1" : "2x² − 1" }}</output>
        <template #caption><slot /></template>
    </HlFigure>
</template>

<style scoped>
svg {
    max-width: 420px;
    margin: auto;
}
text {
    font-size: 13px;
    text-anchor: middle;
    fill: var(--vp-c-text-2);
}
output {
    display: block;
    text-align: center;
    font-size: 14px;
    font-weight: 550;
    margin-top: 8px;
}
@container (max-width:360px) {
    text {
        font-size: 17px;
    }
}
@container (max-width:300px) {
    text {
        font-size: 20px;
    }
}
</style>
