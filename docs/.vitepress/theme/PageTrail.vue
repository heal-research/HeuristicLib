<script setup lang="ts">
import { computed } from "vue";
import { useData, withBase } from "vitepress";

const { page, theme } = useData();
const trail = computed(() => {
    const path = "/" + page.value.relativePath.replace(/\.md$/, "");
    const section = theme.value.nav.find((item: { link: string }) => path.startsWith(item.link));
    if (!section || path === section.link + "index") return;
    const groups = theme.value.sidebar[section.link];
    const group = groups?.find((g: { items: { link: string }[] }) => g.items.some((item) => item.link === path));
    const first = group?.items[0]?.link;
    const hasOverview = first === "/guide/using" || first === "/guide/advanced";
    return {
        link: withBase(section.link),
        title: section.text,
        group: group?.text === "Start" || (hasOverview && first === path) ? null : group?.text,
        overview: path.startsWith("/guide/algorithms/")
            ? withBase("/guide/fundamentals/algorithms.html#choose-a-starting-point")
            : hasOverview
              ? withBase(first + ".html")
              : null,
    };
});
</script>

<template>
    <nav v-if="trail" class="trail" aria-label="Breadcrumb">
        <a :href="trail.link">{{ trail.title }}</a>
        <template v-if="trail.group">
            <span aria-hidden="true">/</span>
            <a v-if="trail.overview" :href="trail.overview">{{ trail.group }}</a>
            <span v-else>{{ trail.group }}</span>
        </template>
    </nav>
</template>

<style scoped>
.trail {
    display: flex;
    gap: 10px;
    align-items: baseline;
    margin-bottom: 12px;
    color: var(--vp-c-text-2);
    font-size: 13px;
    line-height: 1.5;
}
a {
    color: var(--vp-c-brand-1);
    font-weight: 600;
}
a:hover {
    text-decoration: underline;
}
</style>
