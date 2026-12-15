<script setup lang="ts">
import { computed, ref } from "vue";
import HlFigure from "./HlFigure.vue";

const factor = ref(0.5);
const threshold = computed(() => 10 - 8 * factor.value);
const score = 6;
</script>

<template>
    <HlFigure>
        <div class="threshold hl-fig__diagram">
            <label
                >Comparison factor <b>{{ factor.toFixed(2) }}</b>
                <input type="range" min="0" max="1" step="0.05" v-model.number="factor" />
            </label>
            <div class="parents"><span>Better parent · 2</span><span>Worse parent · 10</span></div>
            <div class="line" aria-hidden="true">
                <div :style="{ width: (1 - factor) * 100 + '%' }"></div>
                <i />
            </div>
            <div class="child">Offspring · 6</div>
            <output
                >{{ score }} {{ score < threshold ? "less than" : score === threshold ? "=" : "greater than" }}
                {{ threshold.toFixed(1) }} · {{ score < threshold ? "Success" : "No success" }}</output
            >
        </div>
        <template #caption><slot /></template>
    </HlFigure>
</template>

<style scoped>
.threshold {
    max-width: 430px;
    margin: auto;
    padding: 2px 6px;
    font-size: 14px;
    font-variant-numeric: tabular-nums;
}
label {
    display: grid;
    grid-template-columns: auto 1fr;
    gap: 6px;
}
b {
    text-align: right;
}
input {
    grid-column: 1/-1;
    width: 100%;
    height: 28px;
    accent-color: var(--vp-c-brand-1);
    cursor: pointer;
}
.parents {
    display: flex;
    justify-content: space-between;
    margin: 16px 0 6px;
    color: var(--vp-c-text-2);
    font-size: 13px;
}
.line {
    position: relative;
    height: 14px;
    background: var(--hl-fig-bg-mute);
}
.line div {
    height: 100%;
    background: var(--hl-fig-brand-soft);
    border-right: 2px solid var(--vp-c-brand-1);
}
i {
    position: absolute;
    left: 50%;
    top: 50%;
    width: 10px;
    height: 10px;
    transform: translate(-50%, -50%);
    border-radius: 50%;
    background: var(--hl-fig-edit);
}
.child,
output {
    display: block;
    text-align: center;
}
.child {
    font-size: 13px;
    color: var(--hl-fig-edit);
    margin: 4px 0 14px;
}
output {
    font-weight: 600;
}
</style>
