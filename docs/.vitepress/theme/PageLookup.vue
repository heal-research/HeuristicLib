<script setup lang="ts">
import { computed, onMounted, ref, shallowRef } from "vue";

// Read the rendered headings and rows so the catalog and its index always agree.
defineProps<{ label: string; example: string }>();
const root = ref<HTMLElement>();
const query = ref("");
interface Entry {
    name: string;
    group: string;
    text: string;
    target: HTMLElement;
}
const entries = shallowRef<Entry[]>([]);
const normalize = (text: string) => text.toLowerCase().replace(/[\s_\u200b-]+/g, "");
onMounted(() => {
    const article = root.value?.closest(".vp-doc");
    if (!article) return;
    const index: Entry[] = [];
    let section = "";
    let group = "";
    for (const target of article.querySelectorAll<HTMLElement>("h2, h3, h4, .doc-table-scroll tbody tr")) {
        const name = (target.querySelector("td") ?? target).textContent?.replace(/\u200b/g, "").trim() ?? "";
        if (target.tagName === "H2") section = group = name;
        const parent = target.tagName === "H3" ? section : group;
        if (target.tagName === "H3") group = name;
        const cells = Array.from(target.querySelectorAll("td"), (cell) => cell.textContent);
        const text = [parent, ...(cells.length ? cells : [name])].join(" ").toLowerCase();
        index.push({ name, group: parent === name ? "" : parent, text, target });
    }
    entries.value = index;
});
const matches = computed(() => {
    const term = query.value.toLowerCase().trim();
    const words = term.split(/\s+/).map((word) => normalize(word) || word);
    const key = normalize(term);
    const rank = ({ name }: Entry) => {
        if (normalize(name) === key) return 0;
        if (normalize(name).startsWith(key)) return 1;
        return name.toLowerCase().includes(words[0]) ? 2 : 3;
    };
    return entries.value
        .filter((entry) =>
            words.every(
                (word) =>
                    entry.text.includes(word) ||
                    normalize(entry.name).includes(word) ||
                    normalize(entry.group).includes(word),
            ),
        )
        .sort((a, b) => rank(a) - rank(b));
});
function jump(target: HTMLElement) {
    if (target.id) location.hash = target.id;
    target.tabIndex = -1;
    target.focus({ preventScroll: true });
    target.scrollIntoView({ block: "center", inline: "nearest" });
}
</script>

<template>
    <div ref="root" class="lookup">
        <label
            >{{ label }}
            <input
                type="search"
                v-model="query"
                :placeholder="example"
                @keydown.enter.prevent="query.trim() && matches.length && jump(matches[0].target)"
            />
        </label>
        <template v-if="query.trim()">
            <div role="status">
                {{
                    matches.length
                        ? matches.length + (matches.length === 1 ? " match" : " matches")
                        : "No match on this page. Try a shorter term."
                }}
            </div>
            <div class="hits">
                <a
                    v-for="{ name, group, target } in matches"
                    :key="target.id"
                    :href="'#' + target.id"
                    @click.exact.prevent="jump(target)"
                >
                    <span>{{ name }}</span
                    ><small>{{ group }}</small>
                </a>
            </div>
        </template>
    </div>
</template>

<style scoped>
.lookup {
    margin: 22px 0;
    font-size: 14px;
}
label {
    font-weight: 600;
}
input {
    display: block;
    width: 100%;
    margin-top: 6px;
    padding: 9px 12px;
    font: 400 15px/1.5 var(--vp-font-family-base);
    color: var(--vp-c-text-1);
    border: 1px solid var(--hl-fig-brand-line);
    border-radius: 6px;
    background: var(--vp-c-bg);
}
input::placeholder,
small,
[role="status"] {
    color: var(--vp-c-text-2);
}
.hits {
    max-height: min(285px, 42vh);
    overflow: auto;
}
a {
    text-decoration: none;
    width: 100%;
    display: flex;
    text-align: left;
    justify-content: space-between;
    gap: 12px;
    padding: 8px;
    border-bottom: 1px solid var(--vp-c-divider);
    color: var(--vp-c-brand-1);
    overflow-wrap: anywhere;
}
a:focus-visible,
a:hover {
    background: var(--vp-c-brand-soft);
    outline-offset: -2px;
}
small {
    text-align: right;
    font-size: 12px;
}
</style>
