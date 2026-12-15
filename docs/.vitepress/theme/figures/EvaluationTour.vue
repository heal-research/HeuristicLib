<script setup lang="ts">
import { computed, ref } from "vue";
import HlFigure from "./HlFigure.vue";
const step = ref(1);
const inside = ref(false);
const requests = ["A", "B", "A", "C"];
const history = computed(() => requests.slice(0, step.value));
const entries = computed(() => [...new Set(history.value)]);
const hit = computed(() => history.value.slice(0, -1).includes(requests[step.value - 1]));
const nodes = computed(() => {
    const counter = {
        name: "Counter",
        detail: (inside.value ? entries.value.length : history.value.length) + " observed",
        idle: inside.value && hit.value,
    };
    const cache = { name: "Cache", detail: (hit.value ? "Hit · " : "Miss · ") + entries.value.join(", "), idle: false };
    return [
        { name: "Search", detail: "Request " + requests[step.value - 1], idle: false },
        ...(inside.value ? [cache, counter] : [counter, cache]),
        { name: "Evaluator", detail: entries.value.length + " scored", idle: hit.value },
    ];
});
</script>
<template>
    <HlFigure>
        <div class="hl-choices" role="group" aria-label="Count at">
            <button
                v-for="(label, i) in ['Outside the cache', 'Inside the cache']"
                type="button"
                :key="label"
                :aria-pressed="inside === !!i"
                @click="inside = !!i"
            >
                {{ label }}
            </button>
        </div>
        <div class="track">
            <div class="label">Configuration</div>
            <div class="row">
                <div v-for="node in nodes" :key="node.name">{{ node.name }}</div>
            </div>
            <div class="label live">Execution · {{ step }}/4</div>
            <div class="row live">
                <div v-for="node in nodes" :key="node.name" :class="{ idle: node.idle }">
                    <b>{{ node.name }}</b
                    >{{ node.detail }}<small v-if="node.idle">Skipped</small>
                </div>
            </div>
        </div>
        <div class="hl-choices" role="group" aria-label="Replay through request">
            <button
                type="button"
                v-for="(name, i) in requests"
                :key="i"
                :aria-pressed="step === i + 1"
                @click="step = i + 1"
            >
                {{ i + 1 }} · {{ name }}
            </button>
        </div>
        <output>{{
            hit
                ? "A is cached. The evaluator stays idle and the counter " +
                  (inside ? "misses this request." : "records the request.")
                : "The cache has no score for " + requests[step - 1] + ". The request reaches the evaluator."
        }}</output>
        <template #caption><slot /></template>
    </HlFigure>
</template>
<style scoped>
.track,
output {
    max-width: 660px;
    margin: 0 auto 16px;
    font-size: var(--hl-fig-label);
    color: var(--vp-c-brand-1);
}
.label {
    font-weight: 600;
    margin: 12px 0 6px;
}
.row {
    display: grid;
    grid-template-columns: repeat(4, 1fr);
    gap: 20px;
    text-align: center;
}
.row > div {
    position: relative;
    padding: 6px 2px;
    border: 1px solid currentColor;
    border-radius: 6px;
    line-height: 1.55;
}
.row > div + div:before {
    content: "→";
    position: absolute;
    left: -21px;
    top: 50%;
    transform: translateY(-50%);
    width: 20px;
}
.live {
    color: var(--hl-fig-execution);
}
.row.live > div {
    min-height: 82px;
}
b,
small,
output {
    display: block;
}
.row > .idle {
    color: var(--vp-c-text-2);
    background: var(--vp-c-bg-soft);
    border-style: dashed;
}
output {
    color: var(--vp-c-text-1);
    text-align: center;
    min-height: 3em;
    margin-bottom: 0;
}
@container (max-width:500px) {
    .track {
        display: grid;
        grid-template-columns: 1fr 1.2fr;
        gap: 6px;
        font-size: 13px;
    }
    .row {
        grid-template-columns: 1fr;
        grid-template-rows: repeat(4, 1fr);
    }
    .label.live {
        grid-column: 2;
        grid-row: 1;
    }
    .row > div {
        display: grid;
        align-content: center;
    }
    .row > div + div:before {
        content: "↓";
        left: 50%;
        top: -21px;
        transform: translateX(-50%);
    }
}
</style>
