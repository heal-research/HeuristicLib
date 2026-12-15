<script setup lang="ts">
import { useId } from "vue";
import ArrowMarkers from "./ArrowMarkers.vue";
import HlFigure from "./HlFigure.vue";

// The random streams inside one iteration of a genetic algorithm: a fork per operator call, and inside a call a fork
// per item. The shades of a strip stand for its random numbers, so equal strips would mean equal streams.
const id = useId();
const arrow = `url(#${id}-arrow)`;

const width = 160;
const columnX = (index: number) => 0.5 + index * (width + 20);
const calls = [
    { name: "Selection", slot: "Selector", perItem: false, note: ["one stream,", "drawn in order"] },
    { name: "Crossover", slot: "Crossover", perItem: true, note: ["one stream", "per child"] },
    { name: "Mutation", slot: "Mutator", perItem: true, note: ["one stream", "per mutated child"] },
    { name: "Evaluation", slot: "Evaluator", perItem: true, note: ["one stream", "per candidate"] },
];
const header = { y: 70.5, h: 46 };
const laneY = (lane: number) => 134.5 + lane * 24;

// A fixed pseudo-random shade for each number of a strip.
const strip = (column: number, lane: number, count: number) => {
    let state = column * 5 + lane + 7;
    return Array.from({ length: count }, () => {
        state = (state * 1103 + 377) % 2039;
        return (0.15 + (0.85 * state) / 2039).toFixed(2);
    });
};
</script>

<template>
    <HlFigure>
        <svg
            class="hl-dg"
            viewBox="-14 -14 728 310"
            role="img"
            aria-label="The step of an iteration forks its stream once for each operator call. Selection, crossover, mutation and evaluation run one after another, each with its own stream. Selection draws from its one stream in order. Crossover, mutation and evaluation fork their stream again, once per child or candidate, so the items of one call may run in parallel."
        >
            <ArrowMarkers :id="id" />
            <rect class="node primary" x="0.5" y="0.5" width="700" height="34" rx="9" />
            <text class="t" x="14" y="22">Step of one iteration</text>
            <text class="s" x="688" y="22" text-anchor="end">one fork per operator call</text>

            <g class="shadow">
                <rect
                    v-for="(call, column) in calls"
                    :key="call.name"
                    class="node"
                    :x="columnX(column)"
                    :y="header.y"
                    :width="width"
                    :height="header.h"
                    rx="9"
                />
            </g>
            <g v-for="(call, column) in calls" :key="`${call.name}-t`">
                <path class="edge" :d="`M${columnX(column) + width / 2} 35 V ${header.y - 2}`" :marker-end="arrow" />
                <path
                    v-if="column > 0"
                    class="edge"
                    :d="`M${columnX(column) - 18} ${header.y + header.h / 2} H ${columnX(column) - 2}`"
                    :marker-end="arrow"
                />
                <text class="t" :x="columnX(column) + 12" :y="header.y + 19">{{ call.name }}</text>
                <text class="mm" :x="columnX(column) + 12" :y="header.y + 36">Fork("{{ call.slot }}")</text>

                <template v-if="call.perItem">
                    <g v-for="lane in 3" :key="lane">
                        <text class="mm" :x="columnX(column) + 2" :y="laneY(lane - 1) + 13">Fork({{ lane - 1 }})</text>
                        <rect
                            v-for="(opacity, index) in strip(column, lane, 6)"
                            :key="index"
                            class="cell on"
                            :x="columnX(column) + 58 + index * 17"
                            :y="laneY(lane - 1)"
                            width="15"
                            height="16"
                            rx="3"
                            :opacity="opacity"
                        />
                    </g>
                    <text class="s" :x="columnX(column) + 20" :y="laneY(3) + 8">⋮</text>
                </template>
                <rect
                    v-for="(opacity, index) in call.perItem ? [] : strip(column, 0, 9)"
                    :key="index"
                    class="cell on"
                    :x="columnX(column) + 4 + index * 17"
                    :y="laneY(0)"
                    width="15"
                    height="16"
                    rx="3"
                    :opacity="opacity"
                />
                <text
                    v-for="(line, index) in call.note"
                    :key="line"
                    class="s"
                    :x="columnX(column) + (call.perItem ? 58 : 4)"
                    :y="(call.perItem ? laneY(3) : laneY(1)) + 12 + index * 15"
                >
                    {{ line }}
                </text>
            </g>

            <line class="divider" x1="0" x2="701" y1="258" y2="258" />
            <path class="edge" d="M1 278 H 34" :marker-end="arrow" />
            <text class="s" x="44" y="282">calls run one after another</text>
            <rect
                v-for="lane in 3"
                :key="lane"
                class="cell on"
                x="236"
                :y="263 + lane * 5"
                width="22"
                height="3"
                rx="1"
            />
            <text class="s" x="268" y="282">the items of one call may run in parallel</text>
        </svg>
        <template #caption><slot /></template>
    </HlFigure>
</template>
