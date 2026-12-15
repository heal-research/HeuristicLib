<script setup lang="ts">
import { computed, ref } from "vue";
import HlFigure from "./HlFigure.vue";

// Same inputs and penalty as ProductionPlan and ProductMixProblem in the production planning example.
const products = [
    { name: "Stools", profit: 10, cutting: 1, assembly: 2, color: "var(--hl-fig-ord-2)" },
    { name: "Chairs", profit: 18, cutting: 2, assembly: 3, color: "var(--hl-fig-edit)" },
    { name: "Tables", profit: 40, cutting: 4, assembly: 5, color: "var(--hl-fig-ord-1)" },
    { name: "Shelves", profit: 14, cutting: 2, assembly: 1, color: "var(--hl-fig-execution)" },
];
const plans = [
    { label: "Winning plan", units: [0, 0, 23, 25] },
    { label: "One more table", units: [0, 0, 24, 25] },
    { label: "All four products", units: [1, 1, 22, 25] },
];
const units = ref([...plans[0].units]);
const machines = [
    { name: "Cutting", key: "cutting", capacity: 160 },
    { name: "Assembly", key: "assembly", capacity: 140 },
] as const;
const rows = computed(() =>
    machines.map((machine) => {
        const hours = products.map((p, i) => p[machine.key] * units.value[i]);
        const used = hours.reduce((a, b) => a + b, 0);
        return { ...machine, hours, used, spare: machine.capacity - used };
    }),
);
const profit = computed(() => products.reduce((sum, p, i) => sum + p.profit * units.value[i], 0));
const penalty = computed(() => 100 * rows.value.reduce((sum, row) => sum + Math.max(0, -row.spare), 0));
const maximum = computed(() => Math.max(160, ...rows.value.map((row) => row.used)));
const scale = (hours: number) => (100 * hours) / maximum.value + "%";
const tableHeaders = ["Machine", ...products.map((p) => p.name + " (h)"), "Used (h)", "Capacity (h)"];
const tableRows = computed(() => rows.value.map((row) => [row.name, ...row.hours, row.used, row.capacity]));
</script>
<template>
    <HlFigure :table-headers="tableHeaders" :table-rows="tableRows">
        <div class="workshop">
            <div class="hl-choices" role="group" aria-label="Example plans">
                <button
                    type="button"
                    v-for="plan in plans"
                    :key="plan.label"
                    :aria-pressed="plan.units.every((n, i) => n === units[i])"
                    @click="units = [...plan.units]"
                >
                    {{ plan.label }}
                </button>
            </div>
            <div class="quantities">
                <label v-for="(p, i) in products" :key="p.name">
                    <span
                        ><i :style="{ background: p.color }" />{{ p.name }}<b>{{ units[i] }}</b></span
                    >
                    <input type="range" min="0" max="25" :aria-label="p.name" v-model.number="units[i]" />
                </label>
            </div>
            <div v-for="row in rows" :key="row.key" class="machine">
                <div class="summary">
                    <b>{{ row.name }}</b
                    ><span>{{ row.used }} / {{ row.capacity }} h</span>
                    <span :class="{ over: row.spare < 0 }">{{
                        row.spare === 0 ? "At capacity" : Math.abs(row.spare) + (row.spare > 0 ? " h spare" : " h over")
                    }}</span>
                </div>
                <div class="track" aria-hidden="true">
                    <i
                        v-for="(hours, i) in row.hours"
                        :key="i"
                        :style="{ width: scale(hours), background: products[i].color }"
                    />
                    <div class="limit" :style="{ left: scale(row.capacity), width: scale(Math.max(0, -row.spare)) }" />
                </div>
            </div>
            <output :class="{ over: penalty > 0 }"
                ><b>{{ penalty ? "Over capacity" : "Feasible" }}</b
                ><span>Profit {{ profit }} − penalty {{ penalty }} = score&nbsp;{{ profit - penalty }}</span></output
            >
        </div>
        <template #caption><slot /></template>
    </HlFigure>
</template>
<style scoped>
.workshop {
    max-width: 660px;
    margin: auto;
    font-size: var(--hl-fig-label);
    line-height: 1.55;
    font-variant-numeric: tabular-nums;
}
.quantities {
    display: grid;
    grid-template-columns: repeat(4, 1fr);
    gap: 10px 24px;
    margin: 18px 0;
}
label {
    min-width: 0;
}
label span,
.summary,
output {
    display: flex;
    align-items: center;
    gap: 6px;
    flex-wrap: wrap;
}
label i {
    width: 10px;
    height: 10px;
    border-radius: 2px;
}
label b,
.summary span:last-child {
    margin-left: auto;
}
input {
    display: block;
    width: 100%;
    margin: 0;
    height: 28px;
    accent-color: var(--vp-c-brand-1);
}
.machine {
    margin: 16px 3px 20px 0;
}
.summary {
    margin-bottom: 7px;
    column-gap: 12px;
}
.track {
    display: flex;
    position: relative;
    background: var(--vp-c-bg-soft);
    height: 20px;
}
.limit {
    position: absolute;
    top: -3px;
    bottom: -3px;
    border-left: 2px solid var(--vp-c-text-1);
    background: repeating-linear-gradient(135deg, transparent 0 3px, var(--vp-c-bg) 3px 5px);
}
output span {
    text-wrap: balance;
}
output {
    border-top: 1px solid var(--vp-c-divider);
    padding-top: 12px;
    justify-content: space-between;
    color: var(--hl-fig-execution);
}
.over {
    color: var(--hl-fig-edit);
}
@container (max-width:540px) {
    .quantities {
        grid-template-columns: 1fr 1fr;
    }
    .workshop {
        font-size: 13px;
    }
}
@container (max-width:320px) {
    .summary {
        column-gap: 6px;
    }
    .summary b {
        width: 100%;
    }
    .quantities {
        column-gap: 14px;
    }
}
</style>
