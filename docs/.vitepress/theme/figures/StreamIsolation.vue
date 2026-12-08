<script setup lang="ts">
import HlFigure from "./HlFigure.vue";

// Which numbers a mutator draws when the crossover before it changes: with one generator for both calls, and with a
// fork for each call.
const cell = 32;
const cellX = (slot: number) => 176.5 + slot * (cell + 4);
const rows = [
    { name: "crossover A", draws: 3 },
    { name: "crossover B", draws: 5 },
];
const mutationDraws = 4;
const sharedY = (row: number) => 34.5 + row * 38;
const forkedY = (row: number) => 170.5 + row * 38;
</script>

<template>
    <HlFigure>
        <div class="hl-legend">
            <span><i class="box" style="background: var(--hl-fig-context)"></i>drawn by the crossover</span>
            <span><i class="box" style="background: var(--hl-fig-series-1)"></i>drawn by the mutator</span>
        </div>
        <svg
            class="hl-dg"
            viewBox="-14 0 728 254"
            role="img"
            aria-label="With one generator for both calls, the mutator draws numbers 4 to 7 after crossover A, which draws three numbers, and numbers 6 to 9 after crossover B, which draws five. With one fork per call, the mutator draws the numbers m1 to m4 of its own stream after either crossover."
        >
            <text class="t" x="0" y="20">One generator for both calls</text>
            <g v-for="(row, index) in rows" :key="`shared-${row.name}`">
                <text class="s" x="0" :y="sharedY(index) + 20">{{ row.name }}, {{ row.draws }} draws</text>
                <g v-for="slot in row.draws + mutationDraws" :key="slot">
                    <rect
                        class="cell"
                        :class="slot > row.draws ? 'on' : 'mute'"
                        :x="cellX(slot - 1)"
                        :y="sharedY(index)"
                        :width="cell"
                        height="30"
                        rx="5"
                    />
                    <text
                        class="cell-t"
                        :class="{ on: slot > row.draws }"
                        :x="cellX(slot - 1) + cell / 2"
                        :y="sharedY(index) + 20"
                        text-anchor="middle"
                    >
                        {{ slot }}
                    </text>
                </g>
                <text class="s" :x="cellX(9) + 12" :y="sharedY(index) + 20">
                    mutator gets {{ row.draws + 1 }} to {{ row.draws + mutationDraws }}
                </text>
            </g>

            <line class="divider" x1="0" x2="700" y1="126" y2="126" />

            <text class="t" x="0" y="156">One fork per call, as in HeuristicLib</text>
            <g v-for="(row, index) in rows" :key="`forked-${row.name}`">
                <text class="s" x="0" :y="forkedY(index) + 20">{{ row.name }}, {{ row.draws }} draws</text>
                <g v-for="slot in row.draws" :key="`c${slot}`">
                    <rect class="cell mute" :x="cellX(slot - 1)" :y="forkedY(index)" :width="cell" height="30" rx="5" />
                    <text class="cell-t" :x="cellX(slot - 1) + cell / 2" :y="forkedY(index) + 20" text-anchor="middle">
                        c{{ slot }}
                    </text>
                </g>
                <g v-for="slot in mutationDraws" :key="`m${slot}`">
                    <rect class="cell on" :x="cellX(slot + 4)" :y="forkedY(index)" :width="cell" height="30" rx="5" />
                    <text
                        class="cell-t on"
                        :x="cellX(slot + 4) + cell / 2"
                        :y="forkedY(index) + 20"
                        text-anchor="middle"
                    >
                        m{{ slot }}
                    </text>
                </g>
                <text class="s" :x="cellX(9) + 12" :y="forkedY(index) + 20">mutator gets m1 to m4</text>
            </g>
        </svg>
        <template #caption><slot /></template>
    </HlFigure>
</template>
