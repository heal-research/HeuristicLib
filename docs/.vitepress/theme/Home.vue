<script setup lang="ts">
import { withBase } from "vitepress";
import ConfigurationExecutors from "./figures/ConfigurationExecutors.vue";
import HeroSearch from "./figures/HeroSearch.vue";
import ExampleGallery from "./ExampleGallery.vue";
</script>

<template>
    <div class="landing">
        <section class="intro">
            <div>
                <h1>Heuristic optimization in C#</h1>
                <p>
                    Tell HeuristicLib how to score a solution. Choose a search algorithm and watch it explore different
                    answers, one generation at a time.
                </p>
                <div class="links">
                    <a class="start" :href="withBase('/guide/getting-started.html')">Build your first optimizer</a>
                    <a :href="withBase('/guide/')">Explore the concepts</a>
                </div>
                <p class="package">
                    HeuristicLib for .NET 10 is available as a
                    <a href="https://www.nuget.org/packages/HEAL.HeuristicLib">NuGet prerelease</a>.
                </p>
            </div>
            <div class="demo">
                <HeroSearch />
                <p>
                    Each dot is a possible solution. Move the slider to see the search progress. Lighter areas have
                    better scores, with the best score at the center.
                </p>
            </div>
        </section>

        <section class="tasks">
            <h2>What do you want to find?</h2>
            <ExampleGallery />
            <a :href="withBase('/examples/')">Browse all examples</a>
        </section>

        <section>
            <h2>One setup, many runs</h2>
            <div class="paths">
                <div class="vp-doc">
                    <ConfigurationExecutors>
                        Switch between two example runs. Both stop after 200 generations. Each keeps its own progress
                        and remembers the scores it has already computed.
                    </ConfigurationExecutors>
                </div>
                <div class="routes">
                    <div>
                        <a :href="withBase('/guide/using.html')">Assemble a search</a>
                        <p>Choose what a solution looks like, how to score it and which operators can change it.</p>
                    </div>
                    <div>
                        <a :href="withBase('/guide/#configurations-and-executors')">Reuse your settings</a>
                        <p>
                            Configure the algorithm once. Start a fresh run for each trial, with its own executor and
                            results.
                        </p>
                    </div>
                    <div>
                        <a :href="withBase('/guide/advanced.html#why-did-the-result-change')">Inspect a run</a>
                        <p>Track the best score and count how often the search asks for a score it already knows.</p>
                    </div>
                    <div>
                        <a :href="withBase('/guide/execution/randomness.html#fork-independent-streams')"
                            >Reproduce a result</a
                        >
                        <p>Give each trial a random stream you can recreate from its seed and trial number.</p>
                    </div>
                    <div>
                        <a :href="withBase('/extend/writing-operators.html#implement-a-stateless-operator')"
                            >Write your own operator</a
                        >
                        <p>Swap two neighboring stops on a route while keeping the rest of the algorithm intact.</p>
                    </div>
                </div>
            </div>
            <a class="compare" :href="withBase('/examples/compare-algorithms.html')"
                >Compare two algorithms on the same budget →</a
            >
        </section>
        <div class="credit">
            <a href="https://heal.heuristiclab.com/"><img :src="withBase('/heal-logo.png')" alt="HEAL" /></a>
            <p>
                Developed by the Heuristic and Evolutionary Algorithms Laboratory at the University of Applied Sciences
                Upper Austria.
            </p>
        </div>
    </div>
</template>

<style scoped>
.landing {
    max-width: 1184px;
    padding: 0 clamp(22px, 5vw, 56px);
    margin: auto;
}
section {
    padding: clamp(42px, 6vw, 80px) 0;
    border-bottom: 1px solid var(--vp-c-divider);
}
.intro,
.paths {
    display: grid;
    grid-template-columns: 1.15fr 1fr;
    gap: clamp(32px, 5vw, 72px);
    align-items: center;
}
h1,
h2 {
    font-weight: 680;
    text-wrap: balance;
}
h1 {
    font-size: clamp(42px, 5.25vw, 72px);
    line-height: 1.04;
    letter-spacing: -0.052em;
}
h2 {
    font-size: clamp(28px, 3vw, 40px);
    line-height: 1.16;
    letter-spacing: -0.035em;
    margin-bottom: 28px;
}
p {
    color: var(--vp-c-text-2);
    text-wrap: pretty;
}
h1 + p {
    font-size: clamp(18px, 1.8vw, 22px);
    line-height: 1.55;
    margin: 24px 0 30px;
    max-width: 43ch;
}
a {
    color: var(--vp-c-brand-1);
    font-weight: 600;
}
a:hover {
    text-decoration: underline;
    text-underline-offset: 4px;
}
.links,
.credit {
    display: flex;
    flex-wrap: wrap;
    align-items: center;
    gap: 16px 24px;
}
.start {
    background: var(--vp-c-brand-1);
    color: var(--vp-c-bg);
    padding: 12px 19px;
    border-radius: 8px;
}
.start:hover {
    text-decoration: underline;
}
.package,
.demo p,
.credit {
    font-size: 14px;
    line-height: 1.55;
}
.package {
    margin-top: 22px;
}
.demo p {
    max-width: 430px;
    margin: 12px auto 0;
}
.paths {
    grid-template-columns: 1fr 1fr;
}
.paths > * {
    min-width: 0;
}
.paths :deep(figure.hl-fig) {
    margin: 0;
}
.routes {
    display: grid;
    gap: 20px;
}
.routes a {
    font-size: 19px;
    letter-spacing: -0.02em;
}
.routes p {
    margin-top: 4px;
    line-height: 1.5;
}
.compare {
    display: inline-block;
    margin-top: 24px;
}
.credit {
    padding: 36px 0;
}
.credit img {
    width: 195px;
    padding: 10px;
    background: white;
    border-radius: 6px;
}
.credit p {
    flex: 1 1 270px;
    max-width: 58ch;
}
@media (max-width: 850px) {
    .intro,
    .paths {
        grid-template-columns: 1fr;
        gap: 32px;
    }
    .intro {
        max-width: 580px;
        margin: auto;
    }
}
</style>
