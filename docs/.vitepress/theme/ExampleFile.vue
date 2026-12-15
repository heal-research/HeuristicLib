<script setup lang="ts">
import { onMounted, onBeforeUnmount, ref } from "vue";

// Use only the marked code blocks. The same test regions supply the walkthrough and download.
const props = defineProps<{ name: string; setupId?: string; title?: string }>();
const source = ref<HTMLElement>();
const href = ref("");
onMounted(() => {
    const language = props.name.endsWith(".py") ? "python" : "csharp";
    const selector = ".language-" + language + " pre code";
    const setup = props.setupId ? document.getElementById(props.setupId) : null;
    if (props.setupId && !setup) return;
    const blocks = [...(setup?.querySelectorAll(selector) ?? []), ...source.value!.querySelectorAll(selector)];
    const text = blocks.map((block) => block.textContent?.trimEnd()).join("\n\n");
    if (text) href.value = URL.createObjectURL(new Blob([text + "\n"], { type: "text/plain;charset=utf-8" }));
});
onBeforeUnmount(() => {
    if (href.value) URL.revokeObjectURL(href.value);
});
</script>

<template>
    <div ref="source" class="example-file">
        <a v-if="href" :href="href" :download="name">
            <svg width="16" height="16" viewBox="0 0 16 16" aria-hidden="true">
                <path
                    d="M8 1V10 M4 6L8 10L12 6 M2 10V14H14V10"
                    fill="none"
                    stroke="currentColor"
                    stroke-width="1.4"
                    stroke-linejoin="round"
                />
            </svg>
            Download {{ title ?? name }}
        </a>
        <slot />
    </div>
</template>

<style scoped>
.example-file > a {
    display: inline-flex;
    align-items: center;
    gap: 7px;
    font-size: 14px;
    font-weight: 550;
    text-decoration: none;
    padding: 5px 10px;
    border-radius: 6px;
    background: var(--vp-c-brand-soft);
}
.example-file > a:hover {
    text-decoration: underline;
}
</style>
