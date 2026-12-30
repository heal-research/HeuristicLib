<script setup lang="ts">
import { ref } from "vue";
import HlFigure from "./HlFigure.vue";

const routes = [
    {
        title: "Write C#",
        source: "Typed C#",
        detail: "Choose a creator, crossover and mutator in code.",
        action: "Call GeneticAlgorithm.Create",
        document: "",
    },
    {
        title: "Choose in an editor",
        source: "Catalog",
        detail: "Inspect the genetic algorithm and list suitable mutators.",
        action: "Select Gaussian mutation",
        document: "Record the operator and its settings.",
    },
    {
        title: "Load a file",
        source: "JSON file",
        detail: "Read a saved search, even before selecting a catalog.",
        action: "Read JSON",
        document: "Review the saved choices or edit the mutation strength.",
    },
];
const selected = ref(0);
</script>

<template>
    <HlFigure>
        <div class="hl-choices" role="group" aria-label="Choose how to configure the search">
            <button
                v-for="(route, index) in routes"
                :key="route.title"
                type="button"
                :aria-pressed="selected === index"
                @click="selected = index"
            >
                {{ route.title }}
            </button>
        </div>
        <div class="route" aria-live="polite" aria-atomic="true">
            <div class="node">
                <strong>{{ routes[selected].source }}</strong>
                <span>{{ routes[selected].detail }}</span>
            </div>
            <div class="edge">{{ routes[selected].action }}</div>
            <template v-if="routes[selected].document">
                <div class="node draft">
                    <strong>Document</strong>
                    <span>{{ routes[selected].document }}</span>
                </div>
                <div class="edge">Check and build with the catalog</div>
            </template>
            <div class="node">
                <strong>Configuration graph of typed records</strong>
                <span>A genetic algorithm with a Gaussian mutator and its other operators.</span>
            </div>
            <div class="edge">Start a run on Sphere</div>
            <div class="node run">
                <strong>Execution</strong>
                <span>The run creates executors and maintains the search state.</span>
            </div>
        </div>
        <template #caption
            >All three routes use the same records at run time. Only the editor and file routes need a catalog to build
            them.</template
        >
    </HlFigure>
</template>

<style scoped>
.route {
    max-width: 560px;
    margin: 0 auto;
    font-size: var(--hl-fig-label);
    line-height: 1.5;
}
.node {
    display: grid;
    grid-template-columns: 35% 1fr;
    align-items: center;
    gap: 12px;
    padding: 10px 14px;
    border-radius: 8px;
    border: 1px solid var(--hl-fig-brand-line);
    background: var(--hl-fig-brand-soft);
    color: var(--vp-c-brand-1);
}
.node span {
    color: var(--vp-c-text-1);
}
.draft {
    color: var(--hl-fig-edit);
    border-color: currentColor;
    background: var(--hl-fig-edit-soft);
}
.run {
    color: var(--hl-fig-execution);
    border-color: currentColor;
    background: var(--vp-c-bg);
}
.edge {
    display: flex;
    align-items: center;
    gap: 12px;
    padding: 4px 12px;
    color: var(--vp-c-text-2);
    font-size: 13px;
}
.edge::before {
    content: "↓";
    font-size: 20px;
}
@container (max-width: 440px) {
    .node {
        grid-template-columns: 1fr;
        gap: 2px;
    }
}
</style>
