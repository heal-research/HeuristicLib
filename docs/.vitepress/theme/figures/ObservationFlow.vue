<script setup lang="ts">
import { ref, useId } from "vue";
import HlFigure from "./HlFigure.vue";
import ArrowMarkers from "./ArrowMarkers.vue";

const id = useId();
const step = ref(0);
const steps = [
    [
        "Place wrappers",
        "CreateRun applies the analyzer’s substitutions. The observer surrounds the counter, which surrounds the selected evaluator.",
    ],
    [
        "Evaluate",
        "The algorithm passes a batch through both wrappers to the evaluator. The evaluator returns one objective vector per candidate.",
    ],
    ["Count", "On the way back, the inner wrapper adds the batch size to this run’s evaluation count."],
    [
        "Record",
        "The outer wrapper reports the successful invocation. The recorder reads the updated count and keeps a point if the best improved.",
    ],
];
const nodes = ["Algorithm", "Observer", "Counter", "Evaluator"];
</script>

<template>
    <HlFigure>
        <div class="hl-choices" role="group" aria-label="Follow a batch through BestSoFar">
            <button
                v-for="([title], i) in steps"
                :key="title"
                type="button"
                :aria-pressed="step === i"
                @click="step = i"
            >
                {{ i + 1 }}. {{ title }}
            </button>
        </div>
        <svg
            class="hl-fig__compact hl-dg flow"
            viewBox="0 0 448 284"
            role="img"
            aria-label="A batch passes from the algorithm through an observer and counter to the evaluator. On return the counter updates, then the observer sends the evaluation to the recorder for this run’s best-so-far curve."
        >
            <ArrowMarkers :id="id" />
            <g v-for="(node, i) in nodes" :key="node" :transform="'translate(8 ' + (8 + i * 74) + ')'">
                <rect
                    width="146"
                    height="44"
                    rx="9"
                    :class="{ active: step === 0 ? i === 1 || i === 2 : i === 4 - step }"
                />
                <text x="73" y="28">{{ node }}</text>
                <g v-if="i < 3">
                    <path
                        class="edge"
                        :class="{ accent: step === 1 }"
                        d="M47 45v28"
                        :marker-end="'url(#' + id + (step === 1 ? '-accent' : '-arrow') + ')'"
                    />
                    <path
                        class="edge"
                        :class="{ accent: step >= 2 && i === 4 - step }"
                        d="M99 73V45"
                        :marker-end="'url(#' + id + (step >= 2 && i === 4 - step ? '-accent' : '-arrow') + ')'"
                    />
                </g>
            </g>
            <text x="349" y="36" class="title">Run results</text>
            <g
                v-for="(item, i) in ['Best-so-far curve', 'Candidate count']"
                :key="item"
                :transform="'translate(0 ' + (82 + i * 74) + ')'"
            >
                <path
                    class="edge"
                    :class="{ accent: step === 3 - i }"
                    d="M155 22H256"
                    :marker-end="'url(#' + id + (step === 3 - i ? '-accent' : '-arrow') + ')'"
                />
                <text class="action" x="206" y="13">{{ i ? "adds size" : "reports" }}</text>
                <rect class="result" :class="{ active: step === 3 - i }" x="258" width="182" height="44" rx="9" />
                <text x="349" y="28">{{ item }}</text>
            </g>
            <path class="edge" d="M349 155V127" :marker-end="'url(#' + id + '-arrow)'" />
            <text class="action" x="393" y="146">read</text>
            <text x="349" y="258" class="lookup">run.Result(best)</text>
        </svg>
        <p aria-live="polite">{{ steps[step][1] }}</p>
        <template #caption><slot /></template>
    </HlFigure>
</template>

<style scoped>
.flow {
    max-width: 400px;
    margin: 12px auto;
}
text {
    text-anchor: middle;
    font-size: 16px;
    font-weight: 550;
    fill: var(--vp-c-text-1);
}
.title {
    fill: var(--hl-fig-execution);
}
.action,
.lookup {
    font-size: var(--hl-fig-label);
    fill: var(--vp-c-text-2);
}
.lookup {
    font-family: var(--vp-font-family-mono);
}
rect {
    fill: var(--vp-c-bg);
    stroke: var(--hl-fig-brand-line);
}
.result {
    fill: var(--hl-fig-brand-soft);
    stroke: var(--hl-fig-execution);
}
.active {
    fill: var(--hl-fig-edit-soft);
    stroke: var(--hl-fig-edit);
    stroke-width: 1.5;
}
p {
    font-size: var(--hl-fig-label);
    line-height: 1.6;
    min-height: 3.2em;
    max-width: 60ch;
    margin: 12px auto 0;
}
@container (max-width:350px) {
    text {
        font-size: 19px;
    }
    .lookup,
    .action {
        font-size: 17px;
    }
}
</style>
