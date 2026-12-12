<script setup lang="ts">
import { ref } from "vue";
import HlFigure from "./HlFigure.vue";

const budget = ref(12);
const sizes = [4, 8];
</script>

<template>
    <HlFigure>
        <div class="hl-choices" role="group" aria-label="Evaluation budget">
            <button type="button" v-for="n in [8, 12, 16]" :key="n" :aria-pressed="budget === n" @click="budget = n">
                {{ n }} evaluations
            </button>
        </div>
        <div class="batches hl-fig__diagram">
            <div v-for="size in sizes" :key="size" class="row">
                <div>Batch size {{ size }}</div>
                <div class="range" :style="{ gridTemplateColumns: 'repeat(' + 16 / size + ',1fr)' }" aria-hidden="true">
                    <span v-for="n in 16 / size" :key="n" :class="{ included: n * size <= budget }"
                        >{{ (n - 1) * size + 1 }}–{{ n * size }}</span
                    >
                    <i :style="{ left: (budget / 16) * 100 + '%' }" />
                </div>
            </div>
            <output
                >Last complete batches end at {{ Math.floor(budget / 4) * 4 }} and
                {{ Math.floor(budget / 8) * 8 }} evaluations.</output
            >
        </div>
        <template #caption><slot /></template>
    </HlFigure>
</template>

<style scoped>
.batches {
    max-width: 490px;
    margin: auto;
    padding: 0 6px;
    font-size: 13px;
    line-height: 1.6;
}
.range {
    display: grid;
    position: relative;
    margin: 8px 0 16px;
}
span {
    background: var(--vp-c-bg-soft);
    color: var(--vp-c-text-2);
    border-inline: 1px solid var(--vp-c-bg);
    text-align: center;
    line-height: 31px;
    border-radius: 4px;
}
.included {
    background: var(--vp-c-brand-1);
    color: var(--vp-c-bg);
}
i {
    position: absolute;
    top: -4px;
    bottom: -4px;
    border-left: 2px solid var(--hl-fig-edit);
    transform: translateX(-1px);
}
output {
    display: block;
    text-align: center;
    font-size: 14px;
}
</style>
