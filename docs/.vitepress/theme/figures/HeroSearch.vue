<script setup lang="ts">
import { onBeforeUnmount, onMounted, ref, watch } from "vue";
import data from "../../figure-data/home-hero.json";

const generation = ref(1);
const playing = ref(false);
const stage = ref<HTMLCanvasElement>();
const count = data.generations.length;
const formatBest = (value: number) => (value < 0.01 ? value.toExponential(2) : value.toFixed(3));

const style = () => getComputedStyle(document.documentElement);

function rgb(name: string): [number, number, number] {
    const value = style().getPropertyValue(name).trim().replace("#", "");
    return [0, 2, 4].map((i) => parseInt(value.slice(i, i + 2), 16)) as [number, number, number];
}

// Quantize the Rastrigin objective into contour bands. The origin is the lightest point.
function shade(x: number, y: number): number {
    const score = x * x + y * y + 10 * (2 - Math.cos(2 * Math.PI * x) - Math.cos(2 * Math.PI * y));
    const level = Math.sqrt(score) * 1.65;
    return Math.min(1, Math.floor(level) / 17 + (level % 1 < 0.12 ? 0.11 : 0));
}

// One landscape per pixel size and theme, drawn at the device resolution so nothing is scaled.
let cached: { key: string; canvas: HTMLCanvasElement } | undefined;

function landscape(size: number, bound: number): HTMLCanvasElement {
    const low = rgb("--hl-fig-heat-lo");
    const high = rgb("--hl-fig-heat-hi");
    const key = `${size}-${low}-${high}`;
    if (cached?.key === key) return cached.canvas;
    const pixels = new ImageData(size, size);
    for (let j = 0; j < size; j++) {
        for (let i = 0; i < size; i++) {
            const t = shade(-bound + ((i + 0.5) / size) * 2 * bound, bound - ((j + 0.5) / size) * 2 * bound);
            const k = (j * size + i) * 4;
            for (let c = 0; c < 3; c++) pixels.data[k + c] = low[c] + (high[c] - low[c]) * t;
            pixels.data[k + 3] = 255;
        }
    }
    const target = document.createElement("canvas");
    target.width = size;
    target.height = size;
    target.getContext("2d")?.putImageData(pixels, 0, 0);
    cached = { key, canvas: target };
    return target;
}

function draw(target: HTMLCanvasElement, index: number, dotRadius: number) {
    const context = target.getContext("2d");
    if (!context) return;
    const ratio = Math.min(window.devicePixelRatio || 1, 1400 / target.clientWidth);
    const size = Math.min(1400, Math.round(target.clientWidth * ratio));
    if (!size) return;
    target.width = size;
    target.height = size;
    context.drawImage(landscape(size, data.bound), 0, 0);

    // The global optimum as a faint cross.
    const center = size / 2;
    const arm = 5 * ratio;
    context.strokeStyle = style().getPropertyValue("--vp-c-text-3").trim();
    context.lineWidth = ratio;
    context.beginPath();
    context.moveTo(center - arm, center);
    context.lineTo(center + arm, center);
    context.moveTo(center, center - arm);
    context.lineTo(center, center + arm);
    context.stroke();

    const toPixel = (value: number, flip: boolean) =>
        ((flip ? data.bound - value : value + data.bound) / (2 * data.bound)) * size;
    context.fillStyle = style().getPropertyValue("--hl-fig-accent").trim();
    context.strokeStyle = style().getPropertyValue("--hl-fig-dot-ring").trim();
    context.lineWidth = 1.25 * ratio;
    const points = data.generations[index - 1];
    for (let p = 0; p < points.length; p += 2) {
        context.beginPath();
        context.arc(toPixel(points[p], false), toPixel(points[p + 1], true), dotRadius * ratio, 0, 2 * Math.PI);
        context.fill();
        context.stroke();
    }
}

function render() {
    if (stage.value) draw(stage.value, generation.value, 4);
}

let timer: ReturnType<typeof setTimeout>;
let motion: MediaQueryList;
let themeObserver: MutationObserver;
let sizeObserver: ResizeObserver;
function pause() {
    clearTimeout(timer);
    playing.value = false;
}
function play() {
    playing.value = true;
    if (generation.value === count) generation.value = 1;
    timer = setTimeout(() => {
        generation.value++;
        if (generation.value < count) play();
        else pause();
    }, 650);
}
watch(generation, render);
onMounted(() => {
    themeObserver = new MutationObserver(render);
    themeObserver.observe(document.documentElement, { attributes: true, attributeFilter: ["class"] });
    sizeObserver = new ResizeObserver(render);
    sizeObserver.observe(stage.value!);
    motion = window.matchMedia("(prefers-reduced-motion: reduce)");
    motion.addEventListener("change", pause);
    render();
    if (!motion.matches) play();
});
onBeforeUnmount(() => {
    pause();
    themeObserver.disconnect();
    sizeObserver.disconnect();
    motion.removeEventListener("change", pause);
});
</script>

<template>
    <figure class="replay">
        <canvas
            ref="stage"
            role="img"
            aria-label="80 candidate positions on the two-dimensional Rastrigin function. The population converges near the minimum at the center."
        />
        <figcaption>
            <strong>Generation {{ generation }} of {{ count }}</strong>
            <span>Best {{ formatBest(data.best[generation - 1]) }}</span>
        </figcaption>
        <div class="controls">
            <button type="button" @click="playing ? pause() : play()">
                {{ playing ? "Pause" : generation === count ? "Replay" : "Play" }}
            </button>
            <input
                type="range"
                min="1"
                :max="count"
                v-model.number="generation"
                @input="pause"
                aria-label="Generation"
                :aria-valuetext="
                    'Generation ' + generation + ', best objective ' + formatBest(data.best[generation - 1])
                "
            />
        </div>
    </figure>
</template>

<style scoped>
.replay {
    margin: 0 auto;
    max-width: 430px;
    width: 100%;
}
canvas {
    display: block;
    width: 100%;
    aspect-ratio: 1;
    border-radius: 14px;
    border: 1px solid var(--vp-c-divider);
}
figcaption,
.controls {
    display: flex;
    justify-content: space-between;
    align-items: center;
    gap: 12px;
    margin-top: 12px;
    font-size: 14px;
    font-variant-numeric: tabular-nums;
}
button {
    min-width: 74px;
    padding: 5px 8px;
    border-radius: 6px;
    color: var(--vp-c-brand-1);
    background: var(--vp-c-brand-soft);
    font-weight: 600;
}
input {
    flex: 1;
    min-width: 0;
    height: 36px;
    accent-color: var(--vp-c-brand-1);
    cursor: pointer;
}
</style>
