<script setup lang="ts">
import { computed, ref } from "vue";
import HlFigure from "./HlFigure.vue";

// The same two rules are applied to the original cycle in ConfigurationDocumentationSpecs.
const examples = [
    {
        label: "Swap only",
        args: "swap",
        swap: true,
        wrapA: false,
        wrapB: false,
        note: "Both paths to A now reach one polynomial mutator. B has the same settings as A but a different identity.",
    },
    {
        label: "Count only",
        args: "count",
        swap: false,
        wrapA: true,
        wrapB: true,
        note: "Two Gaussian objects match. The direct and nested references to A share one wrapper. B gets its own wrapper.",
    },
    {
        label: "Swap → Count",
        args: "swap, count",
        swap: true,
        wrapA: false,
        wrapB: true,
        note: "Only B is still Gaussian when the counting rule runs. Its three pipeline calls are the only ones recorded.",
    },
    {
        label: "Count → Swap",
        args: "count, swap",
        swap: true,
        wrapA: true,
        wrapB: true,
        note: "The wrapper around A stays in place when its child changes. It now counts five polynomial calls alongside B’s three Gaussian calls.",
    },
];
const selected = ref(3);
const active = computed(() => examples[selected.value]);
const original = { label: "Original", swap: false, wrapA: false, wrapB: false };
const stages = [
    { x: 70, label: "Stage 1" },
    { x: 226, label: "Stage 2" },
];
</script>

<template>
    <HlFigure>
        <div class="rewrite">
            <div class="hl-choices" role="group" aria-label="Apply substitutions to the original cycle">
                <button
                    v-for="(example, i) in examples"
                    :key="example.label"
                    type="button"
                    :aria-pressed="selected === i"
                    @click="selected = i"
                >
                    {{ example.label }}
                </button>
            </div>
            <div v-for="(graph, index) in [original, active]" :key="index" class="panel">
                <div class="heading">{{ index ? "After substitution" : "Original" }}</div>
                <svg
                    viewBox="0 0 296 292"
                    role="img"
                    :aria-label="
                        graph.label +
                        '. Stage 1 and the first slot of stage 2’s pipeline share ' +
                        (graph.wrapA ? 'a counting wrapper around ' : '') +
                        (graph.swap ? 'one polynomial mutator.' : 'Gaussian A.') +
                        ' The second slot uses ' +
                        (graph.wrapB ? 'a counting wrapper around ' : '') +
                        'Gaussian B.'
                    "
                >
                    <path d="M148 36V47 M70 60V56Q70 47 79 47H217Q226 47 226 56V60 M226 94V118" />
                    <rect class="cycle" x="98" y="4" width="100" height="32" rx="7" />
                    <text x="148" y="25">Cycle</text>
                    <g v-for="stage in stages" :key="stage.x">
                        <rect :x="stage.x - 58" y="60" width="116" height="34" rx="7" />
                        <text :x="stage.x" y="82">{{ stage.label }}</text>
                    </g>
                    <rect x="163" y="118" width="126" height="34" rx="7" />
                    <text x="226" y="140">Pipeline</text>
                    <path
                        d="M70 94V178 M195 152V168Q195 178 185 178H70 M254 152V168Q254 178 244 178H236Q226 178 226 188V255 M70 178V255"
                    />
                    <circle cx="70" cy="178" r="3" />
                    <text class="detail" x="104" y="138">2 calls</text>
                    <text class="detail" x="136" y="171">3 calls</text>
                    <text class="detail" x="262" y="195">3 calls</text>
                    <g
                        v-for="(wrapped, i) in [graph.wrapA, graph.wrapB]"
                        :key="i"
                        :transform="'translate(' + stages[i].x + ' 0)'"
                    >
                        <g v-if="wrapped" class="wrapper">
                            <rect x="-60" y="203" width="120" height="30" rx="6" />
                            <text y="223">Counted · {{ i ? 3 : 5 }}</text>
                        </g>
                        <g :class="{ replaced: !i && graph.swap }">
                            <rect x="-66" y="255" width="132" height="34" rx="7" />
                            <text y="277">{{ i ? "Gaussian B" : graph.swap ? "Polynomial" : "Gaussian A" }}</text>
                        </g>
                    </g>
                </svg>
            </div>
        </div>
        <output>
            <code>cycle.Substitute({{ active.args }})</code>
            <b>{{ active.wrapA ? "5 + 3 = 8 calls" : active.wrapB ? "3 calls" : "No counter" }}</b>
            {{ active.note }}
        </output>
        <template #caption><slot /></template>
    </HlFigure>
</template>

<style scoped>
.rewrite {
    max-width: 636px;
    margin: auto;
    display: grid;
    grid-template-columns: repeat(2, minmax(0, 1fr));
    column-gap: 28px;
}
.hl-choices {
    grid-column: span 2;
}
.panel + .panel {
    position: relative;
}
.panel + .panel::before {
    content: "";
    position: absolute;
    inset: 0 auto 0 -14px;
    width: 1px;
    background: var(--vp-c-divider);
}
.heading {
    text-align: center;
    font-size: var(--hl-fig-label);
    font-weight: 650;
    margin-bottom: 6px;
}
.rewrite svg {
    max-width: 296px;
    margin: auto;
}
path {
    stroke: var(--vp-c-text-2);
    fill: none;
    stroke-width: var(--hl-fig-stroke);
}
circle {
    fill: var(--vp-c-text-2);
}
text {
    font-size: var(--hl-fig-label);
    font-weight: 550;
    fill: var(--vp-c-text-1);
    text-anchor: middle;
}
.detail {
    font-size: 12px;
    fill: var(--vp-c-text-2);
    font-weight: 450;
}
rect {
    fill: var(--vp-c-bg);
    stroke: var(--hl-fig-brand-line);
    stroke-width: var(--hl-fig-stroke);
}
.cycle {
    fill: var(--hl-fig-brand-soft);
}
.replaced rect {
    fill: var(--hl-fig-edit-soft);
    stroke: var(--hl-fig-edit);
}
.replaced text {
    fill: var(--hl-fig-edit);
}
.wrapper rect {
    fill: var(--vp-c-bg-soft);
    stroke: var(--hl-fig-execution);
}
.wrapper text,
output b {
    fill: var(--hl-fig-execution);
    color: var(--hl-fig-execution);
}
output {
    display: block;
    max-width: 60ch;
    margin: 16px auto 0;
    line-height: 1.55;
    font-size: var(--hl-fig-label);
    text-align: center;
}
output b {
    margin-top: 6px;
    display: block;
    font-variant-numeric: tabular-nums;
    margin-bottom: 3px;
}
@container (max-width:555px) {
    .rewrite {
        grid-template-columns: minmax(0, 1fr);
    }
    .hl-choices {
        grid-column: 1;
        grid-row: 2;
        border-top: 1px solid var(--vp-c-divider);
        margin-top: 16px;
        padding-top: 16px;
    }
    .panel + .panel::before {
        display: none;
    }
}
</style>
