<script setup lang="ts">
import { nextTick, ref, useId } from "vue";

// A figure card: the body slot holds the picture, the caption slot its explanation. A figure with table data
// offers it as a table, so every chart can be read without seeing it.
const props = defineProps<{
    tableHeaders?: string[];
    tableRows?: (string | number)[][];
}>();

const open = ref(false);
const enlarged = ref(false);
const dialog = ref<HTMLDialogElement>();
const zoom = ref(100);
const inlineHeight = ref(0);
const tableId = useId();
const panel = ref<HTMLElement>();

async function enlarge() {
    inlineHeight.value = panel.value?.offsetHeight ?? 0;
    zoom.value = window.innerWidth >= 1200 ? 125 : 100;
    enlarged.value = true;
    await nextTick();
    dialog.value?.showModal();
    panel.value?.scrollTo(0, 0);
    panel.value?.focus({ preventScroll: true });
}

// Preserve the point under the center of the viewport when the reader zooms.
async function setZoom(percent: number) {
    const view = panel.value;
    if (!view) return;
    const x = (view.scrollLeft + view.clientWidth / 2) / view.scrollWidth;
    const y = (view.scrollTop + view.clientHeight / 2) / view.scrollHeight;
    zoom.value = percent;
    await nextTick();
    view.scrollTo(x * view.scrollWidth - view.clientWidth / 2, y * view.scrollHeight - view.clientHeight / 2);
}
</script>

<template>
    <figure class="hl-fig">
        <dialog ref="dialog" class="hl-fig__dialog" aria-label="Enlarged figure" @close="enlarged = false">
            <div class="hl-fig__tools">
                <button type="button" aria-label="Zoom out" :disabled="zoom <= 75" @click="setZoom(zoom - 25)">
                    −
                </button>
                <output>{{ zoom }}%</output>
                <button type="button" aria-label="Zoom in" :disabled="zoom >= 300" @click="setZoom(zoom + 25)">
                    +
                </button>
                <button type="button" @click="setZoom(100)">Reset</button>
                <button type="button" @click="dialog?.close()">Close</button>
            </div>
        </dialog>
        <div v-if="enlarged" :style="{ height: inlineHeight + 'px' }" aria-hidden="true"></div>
        <Teleport :to="dialog || 'body'" :disabled="!enlarged">
            <div ref="panel" class="hl-fig__viewport" :tabindex="enlarged ? 0 : undefined">
                <div class="hl-fig__body" :style="enlarged ? { zoom: zoom / 100 } : undefined">
                    <slot />
                </div>
            </div>
        </Teleport>
        <figcaption>
            <span class="hl-fig__cap"><slot name="caption" /></span>
            <button type="button" class="hl-fig__data" aria-haspopup="dialog" @click="enlarge">Enlarge</button>
            <button
                v-if="props.tableRows"
                class="hl-fig__data"
                type="button"
                :aria-expanded="open"
                :aria-controls="tableId"
                @click="open = !open"
            >
                {{ open ? "Hide data" : "Data" }}
            </button>
        </figcaption>
        <div v-if="props.tableRows" v-show="open" :id="tableId" class="hl-fig__table">
            <table>
                <thead>
                    <tr>
                        <th v-for="header in props.tableHeaders" :key="header">{{ header }}</th>
                    </tr>
                </thead>
                <tbody>
                    <tr v-for="(row, index) in props.tableRows" :key="index">
                        <td v-for="(cell, column) in row" :key="column">{{ cell }}</td>
                    </tr>
                </tbody>
            </table>
        </div>
    </figure>
</template>
