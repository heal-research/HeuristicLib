<script setup lang="ts">
import { computed, ref } from "vue";
import HlFigure from "./HlFigure.vue";
import { samples } from "../../figure-data/cma-es.json";

const index = ref(2);
const sample = computed(() => samples[index.value]);
const rows = computed(() => sample.value.x.map((x, i) => [i + 1, x, sample.value.y[i]]));
const plots = computed(() => {
    const { x, y } = sample.value;
    const center = (values: number[]) => (Math.max(...values) + Math.min(...values)) / 2;
    const span = (values: number[]) => Math.max(...values) - Math.min(...values);
    const side = 1.3 * Math.max(span(x), span(y));
    return [
        { label: "Search space", cx: 0, cy: 0, size: 10 },
        { label: "Current population", cx: center(x), cy: center(y), size: side },
    ].map(({ label, cx, cy, size }) => {
        const px = (v: number) => 110 + ((v - cx) * 220) / size;
        const py = (v: number) => 110 - ((v - cy) * 220) / size;
        return { label, size, px, py, diagonal: py(cx + 1), points: x.map((v, i) => [px(v), py(y[i])]) };
    });
});
</script>

<template>
    <HlFigure :table-headers="['Candidate', 'x', 'y']" :table-rows="rows">
        <div class="hl-choices" role="group" aria-label="Generation">
            <button
                type="button"
                v-for="(frame, i) in samples"
                :key="frame.generation"
                :aria-pressed="index === i"
                @click="index = i"
            >
                Gen {{ frame.generation }}
            </button>
        </div>
        <div class="plots hl-fig__diagram">
            <div v-for="plot in plots" :key="plot.label">
                <b>{{ plot.label }}</b>
                <svg
                    viewBox="0 0 220 220"
                    role="img"
                    :aria-label="
                        plot.label +
                        ' at generation ' +
                        sample.generation +
                        '. Six points approach the line y = x + 1 and converge near (1, 2).'
                    "
                >
                    <path
                        :d="'M0 ' + (plot.diagonal + 110) + 'l220 -220'"
                        stroke="var(--hl-fig-execution)"
                        stroke-width="1.5"
                        stroke-dasharray="5 3"
                    />
                    <circle
                        v-for="([x, y], i) in plot.points"
                        :key="i"
                        :cx="x"
                        :cy="y"
                        r="4.3"
                        fill="var(--vp-c-brand-1)"
                        stroke="var(--vp-c-bg)"
                    />
                    <path
                        :transform="'translate(' + plot.px(1) + ' ' + plot.py(2) + ')'"
                        d="M-6 0H6M0 -6V6"
                        stroke="var(--hl-fig-edit)"
                        stroke-width="2.4"
                    />
                </svg>
                Width {{ Number(plot.size.toPrecision(3)) }}
            </div>
        </div>
        <output
            >Generation {{ sample.generation }} ·
            {{
                [
                    "The six samples are scattered across the domain.",
                    "The samples move closer to the diagonal.",
                    "The samples line up, still far from the optimum.",
                    "The population moves along the diagonal toward the optimum.",
                    "The six candidates nearly overlap at the scale of the search space.",
                ][index]
            }}</output
        >
        <template #caption><slot /></template>
    </HlFigure>
</template>

<style scoped>
.plots {
    display: grid;
    grid-template-columns: repeat(2, minmax(0, 1fr));
    gap: 16px;
    text-align: center;
    max-width: 470px;
    margin: auto;
    font-size: 13px;
    color: var(--vp-c-text-2);
    line-height: 1.55;
}
b {
    font-weight: 550;
    color: var(--vp-c-text-1);
}
.plots svg {
    overflow: hidden;
    background: var(--vp-c-bg-soft);
    border: 1px solid var(--vp-c-divider);
    border-radius: 6px;
    margin: 6px 0;
}
output {
    display: block;
    font-size: 14px;
    line-height: 1.5;
    text-align: center;
    margin: 14px auto 0;
    max-width: 55ch;
}
@container (max-width:350px) {
    .plots {
        gap: 7px;
        font-size: 12px;
    }
    b {
        display: block;
        min-height: 3.1em;
    }
}
</style>
