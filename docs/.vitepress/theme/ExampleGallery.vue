<script setup lang="ts">
import { withBase } from "vitepress";
import routing from "../figure-data/traveling-salesperson.json";
import fit from "../figure-data/symbolic-regression.json";
import design from "../figure-data/multi-objective.json";

const tour = routing.tours.at(-1)!;
const route = tour.tour.map((i) => routing.cities[i].join(",")).join(" ");
const curve = fit.prediction.map((y, i) => [fit.x[i] * 34, -y * 14].join(",")).join(" ");
</script>

<template>
    <div class="gallery">
        <a :href="withBase('/examples/traveling-salesperson.html')">
            <svg viewBox="-200 -100 2100 1470" aria-hidden="true">
                <g transform="translate(0 1270) scale(1 -1)">
                    <polygon
                        :points="route"
                        stroke="currentColor"
                        stroke-width="12"
                        stroke-linejoin="round"
                        fill="none"
                    />
                    <circle
                        v-for="([x, y], i) in routing.cities"
                        :key="i"
                        :cx="x"
                        :cy="y"
                        r="20"
                        stroke="var(--vp-c-bg)"
                        stroke-width="6"
                    />
                </g>
            </svg>
            <strong>A shorter route</strong>
            <span>Visit 52 cities once each. Follow the best tour as crossover and mutation change the order.</span>
        </a>
        <a :href="withBase('/guide/domains/symbolic-regression.html#running-a-search')">
            <svg viewBox="-120 -137 240 168" aria-hidden="true">
                <path d="M-108 0H108 M0 -120V12" stroke="var(--hl-fig-axis)" fill="none" />
                <polyline :points="curve" stroke="currentColor" stroke-width="2" fill="none" />
                <circle
                    v-for="(y, i) in fit.target"
                    :key="i"
                    :cx="fit.x[i] * 34"
                    :cy="-y * 14"
                    r="2.6"
                    stroke="var(--vp-c-bg)"
                    stroke-width=".7"
                />
            </svg>
            <strong>A formula that fits</strong>
            <span>Compare an evolved expression with 31 noisy observations and inspect its predictions.</span>
        </a>
        <a :href="withBase('/examples/multi-objective.html')">
            <svg viewBox="-160 -100 3400 2380" aria-hidden="true">
                <g transform="translate(0 2000) scale(1 -0.166667)">
                    <ellipse
                        v-for="([x, y], i) in design.initial"
                        :key="i"
                        :cx="x"
                        :cy="y"
                        rx="34"
                        ry="200"
                        fill="var(--hl-fig-context)"
                    />
                    <ellipse
                        v-for="([x, y], i) in design.front"
                        :key="'f' + i"
                        :cx="x"
                        :cy="y"
                        rx="29"
                        ry="174"
                        fill="currentColor"
                    />
                    <ellipse
                        :cx="design.front[design.choice][0]"
                        :cy="design.front[design.choice][1]"
                        rx="70"
                        ry="420"
                    />
                </g>
            </svg>
            <strong>A design tradeoff</strong>
            <span>Balance volume against material use. Choose a design from the Pareto front found by NSGA-II.</span>
        </a>
    </div>
</template>

<style scoped>
.gallery {
    display: grid;
    grid-template-columns: repeat(auto-fit, minmax(min(100%, 205px), 1fr));
    gap: 26px;
    margin: 24px 0;
}
.gallery a {
    display: block;
    text-decoration: none;
    color: var(--vp-c-brand-1);
}
.gallery a:hover strong {
    text-decoration: underline;
    text-underline-offset: 4px;
}
svg {
    display: block;
    width: 100%;
    aspect-ratio: 10/7;
    background: var(--vp-c-bg-soft);
    border-radius: 12px;
    fill: var(--hl-fig-edit);
}
strong {
    display: block;
    font-size: 17px;
    letter-spacing: -0.02em;
    margin: 14px 0 6px;
}
span {
    display: block;
    font-size: 15px;
    line-height: 1.6;
    color: var(--vp-c-text-2);
    font-weight: 400;
}
</style>
