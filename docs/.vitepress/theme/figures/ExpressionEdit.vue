<script setup lang="ts">
import { ref } from "vue";
import HlFigure from "./HlFigure.vue";

const edited = ref(false);
const nodes = [
    { x: 146, y: 25, label: "+" },
    { x: 72, y: 90, label: "x0" },
    { x: 220, y: 90, label: "×" },
    { x: 156, y: 155, label: "2" },
    { x: 284, y: 155, label: "sin" },
    { x: 284, y: 219, label: "x1" },
];
</script>

<template>
    <HlFigure>
        <div class="hl-choices" role="group" aria-label="Replace the first child of the root">
            <button type="button" :aria-pressed="!edited" @click="edited = false">Original</button>
            <button type="button" :aria-pressed="edited" @click="edited = true">Replace x0 with 5</button>
        </div>
        <svg
            class="hl-fig__compact"
            viewBox="0 0 342 248"
            role="img"
            :aria-label="
                'The addition combines ' +
                (edited ? '5' : 'x0') +
                ' with the unchanged subtree for two times sine of x1.'
            "
        >
            <path
                d="M72 90 L146 25 L220 90 L156 155 M220 90 L284 155 V219"
                fill="none"
                stroke="var(--vp-c-text-3)"
                stroke-width="1.2"
            />
            <g
                v-for="({ x, y, label }, i) in nodes"
                :key="i"
                :transform="'translate(' + x + ' ' + y + ')'"
                :class="{ changed: edited && i < 2 }"
            >
                <rect x="-24" y="-16" width="48" height="32" rx="7" />
                <text y="5">{{ edited && i === 1 ? "5" : label }}</text>
            </g>
            <text x="72" y="126" class="path">Child(0)</text>
            <text x="164" y="220" class="path">{{ edited ? "Shared subtree" : "Depth 4" }}</text>
        </svg>
        <output>{{ edited ? "5" : "x0" }} + 2 × sin(x1)</output>
        <template #caption><slot /></template>
    </HlFigure>
</template>

<style scoped>
svg {
    max-width: 342px;
    margin: auto;
}
rect {
    stroke: var(--hl-fig-brand-line);
    fill: var(--vp-c-bg);
}
.changed rect {
    stroke: var(--hl-fig-edit);
    fill: var(--hl-fig-edit-soft);
}
text {
    font-size: 14px;
    fill: var(--vp-c-text-1);
    text-anchor: middle;
}
.path {
    font-size: 12px;
    fill: var(--vp-c-text-2);
}
output {
    display: block;
    text-align: center;
    font: 14px/1.6 var(--vp-font-family-mono);
}
@container (max-width:300px) {
    text {
        font-size: 17px;
    }
    .path {
        font-size: 15px;
    }
}
</style>
