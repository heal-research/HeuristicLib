<script setup lang="ts">
import { ref } from "vue";
import HlFigure from "./HlFigure.vue";

const shared = ref(false);
const different = ref(false);
</script>

<template>
    <HlFigure>
        <div class="scope-view hl-fig__diagram">
            <div class="options">
                <label><input type="checkbox" v-model="shared" /> Share the creator</label>
                <label><input type="checkbox" v-model="different" /> Change the second problem</label>
            </div>
            <div class="root">
                <b>Root scope</b>
                <div v-if="shared" class="entries">
                    <span>Executor A · P</span><span v-if="different">Executor B · Q</span>
                </div>
                <div class="children">
                    <div v-for="i in [1, 2]" :key="i" class="child">
                        <b>Child {{ i }}</b>
                        <div>Resolve for {{ i === 2 && different ? "Q" : "P" }}</div>
                        <span v-if="!shared">Executor {{ i === 1 ? "A" : "B" }}</span>
                        <div v-else class="ref">Uses {{ i === 2 && different ? "B" : "A" }} from root</div>
                    </div>
                </div>
            </div>
            <output>{{
                !shared
                    ? "Each child owns its own executor, even for the same problem."
                    : different
                      ? "The root keeps separate entries for different problem objects."
                      : "Both children reuse the same executor and advance the same cursor."
            }}</output>
        </div>
        <template #caption><slot /></template>
    </HlFigure>
</template>

<style scoped>
.scope-view {
    max-width: 510px;
    margin: auto;
    font-size: 13px;
    line-height: 1.55;
    text-align: center;
}
.options,
.entries {
    display: flex;
    flex-wrap: wrap;
    justify-content: center;
    gap: 6px 18px;
}
.options {
    margin-bottom: 14px;
}
label {
    display: flex;
    align-items: center;
    gap: 6px;
    cursor: pointer;
}
input {
    appearance: auto;
    accent-color: var(--vp-c-brand-1);
    width: 16px;
    height: 16px;
}
.root,
.child {
    padding: 10px;
    border: 1px solid var(--hl-fig-brand-line);
    border-radius: 8px;
}
.root {
    background: var(--vp-c-bg-soft);
}
.child {
    background: var(--vp-c-bg);
}
.children {
    display: grid;
    grid-template-columns: 1fr 1fr;
    gap: 10px;
    margin-top: 12px;
}
span,
.ref {
    display: inline-block;
    margin-top: 6px;
    font-size: 13px;
    padding: 4px 8px;
    border-radius: 4px;
}
span {
    background: var(--hl-fig-brand-soft);
    color: var(--vp-c-brand-1);
}
.ref {
    color: var(--hl-fig-execution);
    font-weight: 550;
}
output {
    display: block;
    margin-top: 10px;
    font-size: 14px;
}
</style>
