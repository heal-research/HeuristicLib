<script setup lang="ts">
import { ref } from "vue";
import data from "../../figure-data/offspring-selection.json";
import HlFigure from "./HlFigure.vue";

const pressure = ref(false);
const limit = data.limit * data.size;
const scale = Math.max(limit + data.size, ...data.attempts);
const percent = (n: number) => (n / scale) * 100 + "%";
const rows = data.attempts.map((n, i) => [i + 1, n, (n / data.size).toFixed(2)]);
</script>

<template>
    <HlFigure :table-headers="['Generation', 'Attempts', 'Pressure']" :table-rows="rows">
        <div class="hl-choices" role="group" aria-label="Units">
            <button type="button" :aria-pressed="!pressure" @click="pressure = false">Attempts</button>
            <button type="button" :aria-pressed="pressure" @click="pressure = true">Pressure</button>
        </div>
        <div class="bars hl-fig__diagram">
            <div class="limit">
                <span :style="{ width: percent(limit) }">Limit {{ pressure ? data.limit : limit }}</span>
            </div>
            <div class="line" v-for="(n, i) in data.attempts" :key="i">
                <span>Gen {{ i + 1 }}</span>
                <div class="track" aria-hidden="true">
                    <div class="base" :style="{ width: percent(Math.min(n, limit)) }" />
                    <div class="over" v-if="n > limit" :style="{ width: percent(n - limit) }" />
                    <i :style="{ left: percent(limit) }" />
                </div>
                <b>{{ pressure ? rows[i][2] : n }}</b>
            </div>
            <output>{{
                pressure
                    ? "Pressure divides attempts by " + data.size + " places."
                    : "An attempt counts one offspring compared with its parents."
            }}</output>
        </div>
        <template #caption><slot /></template>
    </HlFigure>
</template>

<style scoped>
.bars {
    margin: auto;
    max-width: 510px;
    font-size: 13px;
    font-variant-numeric: tabular-nums;
    line-height: 1.55;
}
.limit {
    margin-inline: 53px 52px;
    color: var(--hl-fig-edit);
}
.limit span {
    display: block;
    text-align: right;
}
.line {
    display: grid;
    grid-template-columns: 45px 1fr 44px;
    gap: 8px;
    align-items: center;
    margin-top: 8px;
}
.track {
    display: flex;
    position: relative;
    background: var(--vp-c-bg-soft);
    height: 14px;
}
.base {
    background: var(--hl-fig-series-1);
}
.over {
    background: var(--hl-fig-edit);
}
i {
    position: absolute;
    top: -7px;
    bottom: -7px;
    border-left: 1px dashed var(--hl-fig-edit);
}
b {
    text-align: right;
    font-weight: 550;
}
output {
    display: block;
    margin-top: 14px;
    text-align: center;
    color: var(--vp-c-text-2);
}
</style>
