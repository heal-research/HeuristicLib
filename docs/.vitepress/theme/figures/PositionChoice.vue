<script setup lang="ts">
import { ref } from "vue";
import HlFigure from "./HlFigure.vue";

const mode = ref(0);
const samples = [
    { setting: "1", selections: [[3], [5], [2]], detail: "One position in every vector." },
    {
        setting: "0.25",
        selections: [[2, 5], [], [4]],
        detail: "Each position has a 25% chance. A vector can escape mutation entirely.",
    },
    {
        setting: "1.0",
        selections: Array(3).fill([1, 2, 3, 4, 5, 6]),
        detail: "A probability of 100% selects all six positions.",
    },
];
</script>

<template>
    <HlFigure>
        <div class="hl-choices" role="group" aria-label="Set Positions">
            <button
                v-for="(sample, i) in samples"
                :key="sample.setting"
                type="button"
                :aria-pressed="mode === i"
                @click="mode = i"
            >
                Positions = {{ sample.setting }}
            </button>
        </div>
        <div class="vectors hl-fig__diagram">
            <div v-for="(chosen, j) in samples[mode].selections" :key="j" class="sample">
                <span>Child {{ j + 1 }}</span>
                <span v-for="i in 6" :key="i" :class="{ chosen: chosen.includes(i) }" aria-hidden="true">{{
                    chosen.includes(i) ? "✓" : "·"
                }}</span>
                <span class="hl-sr">{{ chosen.length }} selected</span>
            </div>
        </div>
        <output>{{ samples[mode].detail }}</output>
        <template #caption><slot /></template>
    </HlFigure>
</template>

<style scoped>
.vectors {
    max-width: 344px;
    margin: auto;
}
.sample {
    display: grid;
    grid-template-columns: 58px repeat(6, 1fr);
    gap: 4px;
    align-items: center;
    font-size: 13px;
    margin: 4px 0;
}
.sample span[aria-hidden] {
    text-align: center;
    line-height: 28px;
    background: var(--vp-c-bg-soft);
    border-radius: 4px;
}
.sample span.chosen {
    color: var(--vp-c-bg);
    background: var(--hl-fig-execution);
}
output {
    display: block;
    margin: 12px auto 0;
    text-align: center;
    font-size: 14px;
    line-height: 1.55;
}
</style>
