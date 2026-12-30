<script setup lang="ts">
import { ref } from "vue";
import HlFigure from "./HlFigure.vue";

const stages = [
    {
        title: "Choose",
        request: "Which mutators fit this algorithm?",
        action: "FindCompatible · ToJson",
        detail: "The host supplies the draft, the Mutator path and the execution signature for that slot.",
        reply: "Candidate IDs and compatibility decisions",
    },
    {
        title: "Inspect",
        request: "What does Gaussian mutation need?",
        action: "Describe · ToJson",
        detail: "The host describes the selected catalog entry and writes its inputs with their value shapes as JSON.",
        reply: "Positions and MutationStrength with their value shapes",
    },
    {
        title: "Check",
        request: "Can I build this draft?",
        action: "CheckBuild · ToJson",
        detail: "The host checks the document against the root contract. The report locates each finding, so the editor can mark missing inputs.",
        reply: "A report with a code, a location and a message for each finding",
    },
    {
        title: "Run",
        request: "Run this configuration on Sphere",
        action: "Build · validate · run",
        detail: "The host constructs the graph, checks it against the problem and starts the run if validation succeeds.",
        reply: "A run identifier or results chosen by the application",
    },
];
const selected = ref(0);
</script>

<template>
    <HlFigure>
        <div class="hl-choices" role="group" aria-label="Inspect a step in the client and host exchange">
            <button
                v-for="(stage, index) in stages"
                :key="stage.title"
                type="button"
                :aria-pressed="selected === index"
                @click="selected = index"
            >
                {{ index + 1 }}. {{ stage.title }}
            </button>
        </div>
        <div class="exchange" aria-live="polite" aria-atomic="true">
            <div class="actors"><strong>Client</strong><strong>HLib host</strong></div>
            <div class="messages">
                <div class="message request">
                    <span class="hl-sr">Client to host.</span>{{ stages[selected].request }}
                </div>
                <div class="action">
                    <strong>{{ stages[selected].action }}</strong>
                    {{ stages[selected].detail }}
                </div>
                <div class="message reply"><span class="hl-sr">Host to client.</span>{{ stages[selected].reply }}</div>
            </div>
        </div>
        <template #caption
            >One possible editor workflow. The application chooses how to exchange messages and when to start a
            run.</template
        >
    </HlFigure>
</template>

<style scoped>
.exchange {
    max-width: 560px;
    margin: 0 auto;
    font-size: var(--hl-fig-label);
    line-height: 1.5;
}
.actors {
    display: flex;
    justify-content: space-between;
}
.actors strong {
    padding: 5px 12px;
    background: var(--hl-fig-brand-soft);
    color: var(--vp-c-brand-1);
    border-radius: 6px;
}
.messages {
    border-inline: 1px dashed var(--hl-fig-brand-line);
    margin: 0 7%;
    padding: 14px 0;
}
.message {
    position: relative;
    text-align: center;
    overflow-wrap: anywhere;
    padding: 0 10px 6px;
    border-bottom: 1.5px solid var(--vp-c-brand-1);
}
.message::after {
    content: "";
    position: absolute;
    bottom: -5px;
    width: 8px;
    height: 8px;
    border-top: 1.5px solid var(--vp-c-brand-1);
    border-right: 1.5px solid var(--vp-c-brand-1);
}
.request::after {
    right: 1px;
    transform: rotate(45deg);
}
.reply::after {
    left: 1px;
    transform: rotate(-135deg);
}
.action {
    padding: 10px 14px;
    margin: 18px 0 18px 14%;
    border-right: 3px solid var(--hl-fig-execution);
    background: var(--vp-c-bg-soft);
    border-radius: 6px 0 0 6px;
}
.action strong {
    display: block;
    color: var(--hl-fig-execution);
}
@container (max-width: 400px) {
    .messages {
        margin: 0 4%;
    }
    .action {
        margin-left: 5%;
        overflow-wrap: anywhere;
    }
}
</style>
