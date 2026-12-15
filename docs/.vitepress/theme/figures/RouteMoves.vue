<script setup lang="ts">
import { computed, ref } from "vue";
import HlFigure from "./HlFigure.vue";

const stops = ["A", "B", "C", "D", "E", "F"];
const points = [
    [29, 40],
    [96, 20],
    [172, 47],
    [184, 123],
    [108, 148],
    [25, 122],
];
const original = [0, 3, 2, 1, 4, 5];
const start = ref(1);
const end = ref(4);
const moves = ["Swap", "Invert"];
const action = ref(1);
function tour(order: number[]) {
    const edges = order.map((from, i) => {
        const to = order[(i + 1) % order.length];
        const [x, y] = points[from],
            [u, v] = points[to];
        return { key: [from, to].sort().join("-"), path: `M${x} ${y}L${u} ${v}`, distance: Math.hypot(u - x, v - y) };
    });
    return { order, edges, length: edges.reduce((sum, e) => sum + e.distance, 0) };
}
const before = tour(original);
const after = computed(() => {
    const order = original.slice();
    const i = start.value,
        j = end.value;
    if (action.value === 0) [order[i], order[j]] = [order[j], order[i]];
    else order.splice(i, j - i + 1, ...original.slice(i, j + 1).reverse());
    return tour(order);
});
const difference = computed(() => after.value.length - before.length);
</script>
<template>
    <HlFigure>
        <div class="hl-choices" role="group" aria-label="Mutation">
            <button
                v-for="(move, i) in moves"
                :key="move"
                :aria-pressed="action === i"
                type="button"
                @click="action = i"
            >
                {{ move }}
            </button>
        </div>
        <div class="ends">
            <label v-for="(key, k) in ['From', 'To']" :key="key"
                >{{ key }}
                <select v-if="k === 0" v-model="start">
                    <option v-for="i in end" :value="i - 1" :key="i">{{ i }} · {{ stops[original[i - 1]] }}</option>
                </select>
                <select v-else v-model="end">
                    <option v-for="i in original.length - start - 1" :value="start + i" :key="i">
                        {{ start + i + 1 }} · {{ stops[original[start + i]] }}
                    </option>
                </select>
            </label>
        </div>
        <div class="pair">
            <div v-for="(route, k) in [before, after]" :key="k">
                <strong>{{ k ? "After" : "Before" }} · {{ route.length.toFixed(1) }}</strong>
                <svg
                    viewBox="0 0 210 170"
                    role="img"
                    :aria-label="'Round trip ' + route.order.map((i) => stops[i]).join(' to ')"
                >
                    <path
                        v-for="edge in route.edges"
                        :key="edge.key"
                        :d="edge.path"
                        :class="{ changed: k && !before.edges.some((e) => e.key === edge.key) }"
                    />
                    <g v-for="([x, y], i) in points" :key="i" :transform="`translate(${x} ${y})`">
                        <circle r="10" />
                        <text y="4">{{ stops[i] }}</text>
                    </g>
                </svg>
                <div class="order">
                    <span
                        v-for="(id, i) in route.order"
                        :key="id"
                        :class="{ picked: i === start || i === end || (action && i > start && i < end) }"
                        >{{ stops[id] }}</span
                    >
                </div>
            </div>
        </div>
        <output
            >{{
                Math.abs(difference) < 0.01
                    ? "Same distance"
                    : Math.abs(difference).toFixed(1) + (difference < 0 ? " units shorter" : " units longer")
            }}
            · {{ action ? "Reverse positions" : "Exchange positions" }} {{ start + 1 }} {{ action ? "through" : "and" }}
            {{ end + 1 }}</output
        >
        <template #caption><slot /></template>
    </HlFigure>
</template>
<style scoped>
.ends,
.order,
.pair {
    display: flex;
    justify-content: center;
    gap: 14px;
}
.ends,
.pair,
output {
    font-size: var(--hl-fig-label);
    text-align: center;
}
select {
    appearance: auto;
    border: 1px solid var(--vp-c-divider);
    border-radius: 5px;
    padding: 4px;
    background: var(--vp-c-bg);
    color: inherit;
}
.pair {
    margin: 18px auto;
    flex-wrap: wrap;
    gap: 20px 36px;
}
.pair > div {
    flex: 1 1 200px;
    max-width: 245px;
}
path {
    stroke: var(--vp-c-brand-1);
    stroke-width: var(--hl-fig-stroke);
}
.changed {
    stroke: var(--hl-fig-edit);
    stroke-dasharray: 4 2;
}
circle {
    fill: var(--vp-c-bg);
    stroke: var(--vp-c-brand-1);
}
text {
    text-anchor: middle;
    fill: var(--vp-c-text-1);
    font: 600 12px var(--vp-font-family-base);
}
.order {
    gap: 4px;
}
.order span {
    background: var(--vp-c-bg-soft);
    width: 28px;
    border-radius: 4px;
}
.order .picked {
    color: var(--hl-fig-edit);
    background: var(--hl-fig-edit-soft);
    font-weight: 600;
}
output {
    display: block;
    color: var(--hl-fig-execution);
    font-weight: 600;
}
</style>
