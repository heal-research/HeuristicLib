<script setup lang="ts">
import { ref, computed } from "vue";
import HlFigure from "./HlFigure.vue";
const interval = ref(2);
const steps = computed(() =>
    Array.from({ length: 5 }, (_, i) => ({
        label: i ? "Step " + i : "Initial",
        // One elite keeps its place in the population of 20.
        scored: i ? 19 : 20,
        refresh: i > 0 && interval.value > 0 && i % interval.value === 0,
    })),
);
const extra = computed(() => steps.value.filter((s) => s.refresh).length * 20);
</script>
<template>
    <HlFigure>
        <div class="hl-choices" role="group" aria-label="Reevaluate parents">
            <button
                type="button"
                v-for="(label, i) in ['Keep scores', 'Every step', 'Every second step']"
                :key="i"
                :aria-pressed="interval === i"
                @click="interval = i"
            >
                {{ label }}
            </button>
        </div>
        <div class="steps hl-fig__diagram">
            <div v-for="step in steps" :key="step.label">
                {{ step.label }}
                <span :class="{ refresh: step.refresh }">{{ step.refresh ? "+20" : "—" }}</span>
                <b>{{ step.scored }}</b>
            </div>
        </div>
        <output>96 new evaluations + {{ extra }} repeat evaluations = {{ 96 + extra }} total</output>
        <template #caption><slot /></template>
    </HlFigure>
</template>
<style scoped>
.steps {
    display: grid;
    grid-template-columns: repeat(5, 1fr);
    gap: 5px;
    max-width: 450px;
    margin: auto;
    text-align: center;
    font-size: 13px;
    line-height: 1.65;
}
span,
b {
    display: block;
    border-radius: 4px;
    margin-top: 5px;
    line-height: 29px;
    font-weight: 550;
}
span {
    background: var(--vp-c-bg-soft);
    color: var(--vp-c-text-2);
}
.refresh {
    background: var(--hl-fig-edit-soft);
    color: var(--hl-fig-edit);
}
b {
    background: var(--vp-c-brand-1);
    color: var(--vp-c-bg);
}
output {
    display: block;
    font-size: 14px;
    text-align: center;
    margin-top: 12px;
    line-height: 1.5;
}
@container (max-width:325px) {
    .steps {
        font-size: 12px;
        gap: 3px;
    }
}
</style>
