<script setup lang="ts">
import { ref, useId } from "vue";
import HlFigure from "./HlFigure.vue";

const grid = useId();
const run = ref(0);
const runs = [
    { generation: 40, entries: 412 },
    { generation: 7, entries: 98 },
];
const children = [
    { x: 78, label: "Creator" },
    { x: 240, label: "Mutator" },
    { x: 402, label: "Cached evaluator" },
];
</script>

<template>
    <HlFigure>
        <div class="hl-choices" role="group" aria-label="Inspect an example run">
            <button v-for="(_, i) in runs" :key="i" type="button" :aria-pressed="run === i" @click="run = i">
                Run {{ i + 1 }}
            </button>
        </div>
        <svg
            class="layers hl-fig__compact"
            viewBox="0 0 480 416"
            role="img"
            aria-label="The same algorithm, creator, mutator and cached evaluator appear on two levels. Dotted lines pair the child configurations with their executors. Only the lower level changes between runs."
        >
            <defs>
                <pattern :id="grid" width="18" height="10" patternUnits="userSpaceOnUse" patternTransform="skewX(-40)">
                    <circle cx="2" cy="2" r="1" fill="var(--hl-fig-brand-line)" />
                </pattern>
            </defs>
            <path d="M56 155 H478 L424 218 H2 Z" fill="var(--hl-fig-brand-soft)" stroke="var(--hl-fig-brand-line)" />
            <path d="M56 155 H478 L424 218 H2 Z" :fill="'url(#' + grid + ')'" />
            <path
                v-for="child in children"
                :key="child.x"
                :d="'M' + child.x + ' 139v197'"
                stroke="var(--vp-c-text-2)"
                stroke-dasharray="3 5"
            />
            <g
                v-for="level in [0, 1]"
                :key="level"
                :class="{ execution: level }"
                :transform="'translate(0 ' + level * 232 + ')'"
            >
                <text x="6" y="18" class="heading">{{ level ? "Execution" : "Configuration" }}</text>
                <path
                    d="M240 66 V83 M78 104 V95 Q78 83 92 83 H388 Q402 83 402 95 V104 M240 83 V104"
                    fill="none"
                    stroke="currentColor"
                    stroke-width="var(--hl-fig-stroke)"
                />
                <rect x="151" y="29" width="178" height="40" rx="9" fill="currentColor" />
                <text class="root" x="240" y="54" text-anchor="middle">Genetic algorithm</text>
                <g v-for="child in children" :key="child.x" :transform="'translate(' + child.x + ' 120)'">
                    <rect
                        x="-75"
                        y="-17"
                        width="150"
                        height="36"
                        rx="8"
                        fill="var(--vp-c-bg)"
                        stroke="currentColor"
                        stroke-width="var(--hl-fig-stroke)"
                    />
                    <text text-anchor="middle" y="6">{{ child.label }}</text>
                </g>
                <text class="detail" x="339" y="54">
                    {{ level ? "Generation " + runs[run].generation : "Limit of 200" }}
                </text>
            </g>
            <rect
                x="163"
                y="171"
                width="154"
                height="31"
                rx="15"
                fill="var(--vp-c-bg)"
                stroke="var(--hl-fig-brand-line)"
            />
            <text x="240" y="192" text-anchor="middle">Resolve for run {{ run + 1 }}</text>
            <path d="M402 371v12" stroke="var(--hl-fig-execution)" stroke-width="var(--hl-fig-stroke)" />
            <text x="402" y="400" text-anchor="middle" class="detail">{{ runs[run].entries }} cache entries</text>
        </svg>
        <div class="stack">
            <div v-for="level in [0, 1]" :key="level" :class="{ execution: level }">
                <div v-if="level" class="plane">Resolve for run {{ run + 1 }}</div>
                <div class="head">
                    <b>{{ level ? "Execution" : "Configuration" }}</b>
                    <span>{{ level ? "Generation " + runs[run].generation : "Limit of 200" }}</span>
                </div>
                <div class="algorithm">Genetic algorithm</div>
                <div class="branches">
                    <span v-for="child in children" :key="child.x">{{ child.label }}</span>
                </div>
            </div>
            <div class="cache">{{ runs[run].entries }} cache entries</div>
        </div>
        <span class="hl-sr" aria-live="polite"
            >Run {{ run + 1 }}, generation {{ runs[run].generation }}, {{ runs[run].entries }} cache entries.</span
        >
        <template #caption><slot /></template>
    </HlFigure>
</template>

<style scoped>
.layers {
    max-width: 448px;
    margin: auto;
    color: var(--vp-c-brand-1);
}
.execution {
    color: var(--hl-fig-execution);
}
text {
    font-size: 15px;
    font-weight: 560;
    fill: var(--vp-c-text-1);
}
.heading {
    paint-order: stroke;
    stroke: var(--vp-c-bg);
    stroke-width: 6px;
    fill: currentColor;
    font-size: 16px;
    font-weight: 700;
}
.root {
    fill: var(--vp-c-bg);
    font-weight: 650;
}
.detail {
    fill: var(--vp-c-text-2);
    font-variant-numeric: tabular-nums;
}
.stack {
    display: none;
}
@container (max-width: 369px) {
    .hl-fig__body .layers {
        display: none;
    }
    .stack {
        display: block;
        color: var(--vp-c-brand-1);
        font-size: 13px;
        line-height: 1.45;
        text-align: center;
    }
    .head {
        display: flex;
        justify-content: space-between;
        margin-bottom: 8px;
    }
    .head span,
    .cache {
        color: var(--vp-c-text-2);
    }
    .algorithm {
        width: fit-content;
        margin: auto;
        padding: 5px 12px;
        border-radius: 6px;
        background: var(--vp-c-brand-1);
        color: var(--vp-c-bg);
        font-weight: 550;
    }
    .execution .algorithm {
        background: var(--hl-fig-execution);
    }
    .branches {
        position: relative;
        display: grid;
        grid-template-columns: repeat(3, 1fr);
        margin: 18px -3px 0;
    }
    .branches span {
        position: relative;
        display: grid;
        align-items: center;
        margin: 0 3px;
        padding: 4px 1px;
        border-radius: 6px;
        border: 1px solid currentColor;
        font-size: 12px;
        font-weight: 550;
    }
    .branches::before {
        content: "";
        position: absolute;
        inset: -10px 16.666% auto;
        height: 9px;
        border: 1px solid;
        border-bottom: 0;
        border-radius: 6px 6px 0 0;
    }
    .branches span:nth-child(2)::before {
        content: "";
        position: absolute;
        bottom: 100%;
        left: 50%;
        height: 19px;
        border-left: 1px solid;
    }
    .plane {
        background: var(--hl-fig-brand-soft);
        color: var(--vp-c-text-1);
        margin: 14px 0;
        padding: 5px 0;
        clip-path: polygon(10% 0, 100% 0, 90% 100%, 0 100%);
    }
    .cache {
        text-align: right;
        margin-top: 5px;
    }
}
</style>
