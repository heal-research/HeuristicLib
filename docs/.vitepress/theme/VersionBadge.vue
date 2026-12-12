<script setup lang="ts">
import { useData } from "vitepress";

// The package version this site describes, shown at the right end of the navigation bar.
const { theme } = useData();
</script>

<template>
    <span class="version-badge">{{ theme.version }}</span>
</template>

<style scoped>
.version-badge {
    align-self: center;
    margin-left: 16px;
    padding: 0 8px;
    border: 1px solid var(--vp-c-divider);
    border-radius: 12px;
    font-size: 12px;
    font-weight: 500;
    line-height: 22px;
    white-space: nowrap;
    color: var(--vp-c-text-2);
}
@media (max-width: 369px) {
    .version-badge {
        margin-left: 0;
        padding-inline: 4px;
        font-size: 11px;
    }
}
</style>
