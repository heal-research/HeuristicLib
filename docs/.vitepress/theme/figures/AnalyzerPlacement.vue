<script setup lang="ts">
import { ref, useId } from "vue";
import HlFigure from "./HlFigure.vue";
import ArrowMarkers from "./ArrowMarkers.vue";

const placed = ref(true);
const id = useId();
</script>

<template>
    <HlFigure>
        <div class="hl-choices" role="group" aria-label="Compare the original and observed search">
            <button type="button" :aria-pressed="!placed" @click="placed = false">Original</button>
            <button type="button" :aria-pressed="placed" @click="placed = true">With analyzer</button>
        </div>
        <svg
            class="hl-fig__compact hl-dg placement"
            viewBox="0 0 476 314"
            role="img"
            :aria-label="
                placed
                    ? 'Two observation wrappers report to one run result. The mutator adds offspring to the pending count. Each algorithm iteration saves and resets that count.'
                    : 'The algorithm holds a mutator and an evaluator. Neither reports to the analyzer.'
            "
        >
            <ArrowMarkers :id="id" />
            <g :transform="placed ? 'translate(0 0)' : 'translate(100 0)'">
                <path class="edge" d="M138 105V140 H71V248 M138 140H205V248" />
                <rect class="node primary" x="68" y="61" width="140" height="44" rx="8" />
                <text x="138" y="89">Algorithm</text>
                <rect class="node" x="13" y="248" width="116" height="44" rx="8" />
                <text x="71" y="275">Evaluator</text>
                <rect class="node" x="147" y="248" width="116" height="44" rx="8" />
                <text x="205" y="275">Mutator</text>
                <g v-if="placed">
                    <path class="edge" d="M138 49V61" />
                    <rect class="hook" x="48" y="6" width="180" height="43" rx="8" />
                    <text x="138" y="33">Iteration observer</text>
                    <rect class="hook" x="111" y="174" width="188" height="44" rx="8" />
                    <text x="205" y="201">Invocation observer</text>
                    <path
                        class="edge accent"
                        d="M229 28H389Q401 28 401 40V78"
                        :marker-end="'url(#' + id + '-accent)'"
                    />
                    <path class="edge accent" d="M300 196H322" :marker-end="'url(#' + id + '-accent)'" />
                    <rect class="result" x="323" y="80" width="150" height="146" rx="10" />
                    <text x="398" y="107">Run result</text>
                    <path class="divider" d="M323 118H473" />
                    <text x="398" y="141" class="method">CloseIteration</text>
                    <text x="398" y="160" class="explain">Save and reset</text>
                    <text x="398" y="190" class="method">AddMutations</text>
                    <text x="398" y="209" class="explain">Add offspring</text>
                </g>
            </g>
        </svg>
        <template #caption><slot /></template>
    </HlFigure>
</template>

<style scoped>
.placement {
    max-width: 426px;
    margin: auto;
}
text {
    font-size: 16px;
    text-anchor: middle;
    font-weight: 550;
    fill: var(--vp-c-text-1);
}
.hook {
    fill: var(--hl-fig-edit-soft);
    stroke: var(--hl-fig-edit);
}
.result {
    fill: var(--vp-c-bg-soft);
    stroke: var(--hl-fig-execution);
}
.method {
    font: 14px var(--vp-font-family-mono);
    fill: var(--hl-fig-execution);
}
.explain {
    font-size: 14px;
    fill: var(--vp-c-text-2);
}
@container (max-width:370px) {
    text {
        font-size: 18px;
    }
    .explain,
    .method {
        font-size: 16px;
    }
}
</style>
