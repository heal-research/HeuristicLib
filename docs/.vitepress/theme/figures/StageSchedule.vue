<script setup lang="ts">
import { ref } from "vue";
import HlFigure from "./HlFigure.vue";
const cycle = ref(false);
</script>

<template>
    <HlFigure>
        <div class="hl-choices" role="group" aria-label="Stage schedule">
            <button type="button" :aria-pressed="!cycle" @click="cycle = false">Then</button>
            <button type="button" :aria-pressed="cycle" @click="cycle = true">CycleWith</button>
        </div>
        <div class="schedule hl-fig__diagram">
            <div v-for="i in cycle ? 3 : 1" :key="i" class="pair">
                <span>{{ cycle ? "Cycle " + i : "Pipeline" }}</span>
                <div>Explore <b>200</b></div>
                <div>Exploit <b>300</b></div>
            </div>
            <output
                >{{ cycle ? "Six calls over three cycles" : "Two calls in one pass" }}. Each handoff passes the last
                state to the next call.</output
            >
        </div>
        <template #caption><slot /></template>
    </HlFigure>
</template>

<style scoped>
.schedule {
    max-width: 520px;
    margin: auto;
    font-size: 13px;
    line-height: 1.5;
}
.pair {
    display: grid;
    grid-template-columns: 62px 2fr 3fr;
    gap: 4px;
    align-items: center;
    margin-bottom: 6px;
}
.pair div {
    padding: 6px;
    text-align: center;
    border-radius: 5px;
    background: var(--hl-fig-brand-soft);
    color: var(--vp-c-brand-1);
}
.pair div:last-child {
    background: var(--vp-c-bg-soft);
    color: var(--hl-fig-execution);
}
output {
    display: block;
    margin-top: 12px;
    font-size: 14px;
}
@media (max-width: 500px) {
    b {
        display: block;
    }
}
</style>
