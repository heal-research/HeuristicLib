<script setup lang="ts">
import { ref } from "vue";
import data from "../../figure-data/compare-algorithms.json";
import HlFigure from "./HlFigure.vue";

const work = ref(false);
const position = (value: number) => ((Math.log10(value) + 6) / 9) * 100 + "%";
const ticks = ["0.000001", "0.001", "1", "1,000"];
const series = data.series.map((row) => ({
    ...row,
    median: (row.qualities[9] + row.qualities[10]) / 2,
    percent: Math.min(row.evaluations / data.budget, 1) * 100 + "%",
}));
const budgetTable = series.map((row) => [row.label, row.evaluations, data.budget]);
const table = series[0].qualities.map((_, i) => [i + 1, ...series.map((row) => row.qualities[i])]);
</script>

<template>
    <HlFigure
        :table-headers="
            work ? ['Configuration', 'Mean evaluations', 'Budget'] : ['Rank', ...series.map((row) => row.label)]
        "
        :table-rows="work ? budgetTable : table"
    >
        <div class="hl-choices" role="group" aria-label="Compare algorithms by">
            <button type="button" :aria-pressed="!work" @click="work = false">Best objective</button>
            <button type="button" :aria-pressed="work" @click="work = true">Budget used</button>
        </div>
        <div class="comparison hl-fig__diagram">
            <div class="axis">
                <template v-if="work"><span>0</span><span>10,000</span><span>20,000</span></template>
                <template v-else
                    ><span v-for="tick in ticks" :key="tick">{{ tick }}</span></template
                >
            </div>
            <div v-for="row in series" :key="row.label" class="series">
                <div class="labels">
                    <span>{{ row.label }}</span>
                    <b>{{
                        work ? row.evaluations.toLocaleString("en-US") + " mean" : row.median.toPrecision(3) + " median"
                    }}</b>
                </div>
                <div v-if="work" class="track" aria-hidden="true"><div :style="{ width: row.percent }" /></div>
                <div v-else class="strip" aria-hidden="true">
                    <i
                        v-for="(value, i) in row.qualities"
                        :key="i"
                        :style="{ left: position(value), top: (i % 3) * 6 + 'px' }"
                    />
                    <strong :style="{ left: position(row.median) }" />
                </div>
            </div>
            <div class="key" aria-live="polite">
                {{
                    work
                        ? "Mean evaluations per run, out of 20,000."
                        : "Lower is better. Each dot is one run. The vertical line marks the median on a logarithmic scale."
                }}
            </div>
        </div>
        <template #caption><slot /></template>
    </HlFigure>
</template>

<style scoped>
.comparison {
    max-width: 560px;
    margin: auto;
    font-size: 13px;
    font-variant-numeric: tabular-nums;
}
.axis,
.labels {
    display: flex;
    align-items: baseline;
    justify-content: space-between;
    gap: 8px;
}
.axis,
.key {
    color: var(--vp-c-text-2);
    font-size: 12px;
    line-height: 1.55;
}
.axis {
    display: flex;
    gap: 0;
}
.axis span {
    width: 0;
    display: flex;
    justify-content: center;
}
.axis span:first-child {
    justify-content: start;
}
.axis span:last-child {
    justify-content: end;
}
.series {
    margin: 10px 0 15px;
    color: var(--vp-c-brand-1);
}
.series:nth-child(odd) {
    color: var(--hl-fig-execution);
}
.labels {
    flex-wrap: wrap;
    line-height: 1.5;
    margin-bottom: 5px;
}
.labels span {
    font-weight: 600;
}
.labels b {
    color: var(--vp-c-text-2);
    font-weight: 500;
}
.strip,
.track {
    position: relative;
    height: 19px;
    background: var(--vp-c-bg-soft);
    border-radius: 3px;
}
.strip {
    background-image: linear-gradient(to right, var(--hl-fig-axis) 1px, transparent 1px);
    background-size: 33.333% 100%;
}
.track div {
    background: currentColor;
    height: 100%;
    border-radius: 3px;
}
i,
strong {
    position: absolute;
    transform: translateX(-50%);
}
i {
    width: 7px;
    height: 7px;
    border-radius: 50%;
    opacity: 0.75;
    background: currentColor;
}
strong {
    top: -2px;
    height: 23px;
    width: 2px;
    background: var(--hl-fig-edit);
    box-shadow: 0 0 0 1px var(--vp-c-bg);
}
</style>
