<script setup lang="ts">
import HlFigure from "./HlFigure.vue";

// The two runs in ConfigurationDocumentationSpecs, region configuration-sharing.
const rows = [
    { title: "Fresh terminator per turn", turns: [3, 3, 3] },
    { title: "One shared terminator", turns: [3, 1, 1] },
];
</script>

<template>
    <HlFigure
        :table-headers="['Terminator', 'Turn 1', 'Turn 2', 'Turn 3']"
        :table-rows="rows.map((row) => [row.title, ...row.turns])"
    >
        <div class="turns hl-fig__diagram" aria-hidden="true">
            <span v-for="i in 3" :key="i">Turn {{ i }}</span>
            <template v-for="(row, i) in rows" :key="row.title">
                <strong
                    >{{ row.title }} <b>{{ row.turns.reduce((sum, n) => sum + n) }} iterations</b></strong
                >
                <div v-if="i" class="scope shared">Terminator</div>
                <div v-for="(count, j) in row.turns" :key="j" class="turn">
                    <div v-if="!i" class="scope">Terminator</div>
                    <div class="dots"><i v-for="k in count" :key="k" /></div>
                </div>
            </template>
        </div>
        <template #caption><slot /></template>
    </HlFigure>
</template>

<style scoped>
.turns {
    display: grid;
    grid-template-columns: repeat(3, 1fr);
    gap: 8px;
    text-align: center;
    font-size: clamp(12px, 2.7vw, 14px);
    max-width: 540px;
    margin: auto;
}
.turns strong {
    grid-column: 1/-1;
    display: flex;
    flex-wrap: wrap;
    justify-content: space-between;
    margin-top: 10px;
}
b {
    color: var(--hl-fig-execution);
}
.scope {
    background: var(--hl-fig-brand-soft);
    color: var(--vp-c-brand-1);
    border: 1px solid var(--hl-fig-brand-line);
    border-radius: 7px;
    padding: 6px 0;
    font-weight: 550;
}
.shared {
    grid-column: 1/-1;
    margin-bottom: -8px;
}
.dots {
    display: flex;
    justify-content: center;
    gap: 5px;
    padding: 18px 0 8px;
    position: relative;
}
.dots::before {
    content: "";
    position: absolute;
    top: 0;
    height: 15px;
    border-left: 1.5px solid var(--hl-fig-brand-line);
}
i {
    width: 10px;
    height: 10px;
    border-radius: 50%;
    background: var(--hl-fig-execution);
}
</style>
