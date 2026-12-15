<script setup lang="ts">
import HlFigure from "./HlFigure.vue";

// Each step names the value or action and its role in the specific walkthrough.
defineProps<{ steps: [string, string][] }>();
</script>

<template>
    <HlFigure>
        <ol class="sequence hl-fig__diagram">
            <li v-for="([title, detail], i) in steps" :key="i">
                <strong>{{ title }}</strong>
                <span>{{ detail }}</span>
            </li>
        </ol>
        <template #caption><slot /></template>
    </HlFigure>
</template>

<style scoped>
.sequence {
    display: flex;
    list-style: none;
    padding: 0;
    margin: 0 auto;
    max-width: 690px;
    gap: 26px;
}
.sequence li {
    position: relative;
    flex: 1;
    margin: 0;
    align-self: stretch;
    border-radius: 6px;
    padding: 9px 10px;
    background: var(--vp-c-bg-soft);
    font-size: 13px;
    line-height: 1.45;
    overflow-wrap: anywhere;
}
strong {
    display: block;
    font-size: 14px;
    font-weight: 600;
    color: var(--vp-c-brand-1);
    margin-bottom: 3px;
}
span {
    color: var(--vp-c-text-2);
}
li:last-child strong {
    color: var(--hl-fig-execution);
}
li + li::before {
    content: "";
    position: absolute;
    top: 50%;
    left: -18px;
    width: 7px;
    height: 7px;
    border: solid var(--vp-c-text-3);
    border-width: 1px 1px 0 0;
    transform: translateY(-50%) rotate(45deg);
}
@media (max-width: 720px) {
    .sequence {
        flex-direction: column;
        gap: 16px;
    }
    .sequence li {
        padding: 7px 10px;
    }
    li + li::before {
        top: -13px;
        left: 20px;
        transform: rotate(135deg);
    }
}
</style>
