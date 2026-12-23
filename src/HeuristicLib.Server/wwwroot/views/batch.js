// One batch with its runs.

import { get, getBatchRuns, getImage, poll, send } from "../api.js";
import { createGroupChart, quantile } from "../chart.js";
import { confirmAction, h, saveFile, setOptions, setText, showFailure, showProblem } from "../dom.js";
import { formatCount, formatNumber, readNumber } from "../format.js";
import {
    change,
    countRuns,
    createAction,
    createEmpty,
    createHeading,
    createProgress,
    createRunTable,
    createTime,
    replaceActions,
} from "../parts.js";

const PAGE = 100;
const MANY_RUNS = 1000;
const LARGEST_CHART = 60;

const textOrder = new Intl.Collator("en", { numeric: true });

/** Orders numbers by their value and other labels as text. */
function compareLabels(first, second) {
    const difference = Number(first) - Number(second);
    return first !== "" && second !== "" && !Number.isNaN(difference) ? difference : textOrder.compare(first, second);
}

export function showBatch({ root, signal, id, user, setTitle }) {
    let batch = null;
    let runs = [];
    let counts = "";
    let loaded = 0;
    let shownCount = PAGE;
    /** The labels that form the groups, or null until the runs are known. */
    let grouping = null;
    const objectives = new Map();

    const heading = createHeading("Batch");
    const origin = h("p", { class: "muted" });
    const actions = h("div", { class: "actions" });
    const progress = createProgress();
    const distribution = createDistribution();
    const table = createRunTable({ showsBatch: false, showsOwner: false });
    const empty = createEmpty("Loading the runs.");
    const more = h("button", { type: "button", onclick: () => ((shownCount += PAGE), renderRuns()) }, "Show more");
    root.append(
        h("p", { class: "path" }, h("a", { href: "#/batches" }, "Batches")),
        h("div", { class: "title" }, heading, actions),
        origin,
        progress.element,
        distribution.element,
        h("h2", null, "Runs"),
        table.element,
        empty,
        more,
    );
    progress.element.classList.add("batch-progress");
    progress.element.hidden = table.element.hidden = more.hidden = true;

    const update = poll(
        signal,
        () => 3000,
        refresh,
        (error) => {
            if (error?.status === 404) {
                root.replaceChildren(
                    heading,
                    createEmpty(
                        "This batch does not exist any more, or you cannot see it. ",
                        h("a", { href: "#/batches" }, "Go to all batches"),
                    ),
                );
                showProblem(null);
            } else showProblem(error?.message ?? null);
        },
    );

    async function refresh() {
        const next = await get(`/batches/${id}`, signal);
        if (batch === null) {
            heading.textContent = next.name;
            setTitle(next.name);
            origin.append(`Submitted by ${next.owner}, `, createTime(next.created));
            progress.element.hidden = false;
        }
        batch = next;
        progress.update(batch.runs);
        renderActions();

        // All runs of a large batch are a lot of data, so they are read less often.
        const signature = JSON.stringify(batch.runs);
        const isDue = Date.now() - loaded > (runs.length > MANY_RUNS ? 30_000 : 0);
        if (loaded > 0 && !(isDue && (signature !== counts || batch.runs.running > 0))) return;
        runs = await getBatchRuns(id, signal);
        [counts, loaded] = [signature, Date.now()];
        await readObjectives();
        renderRuns();
        distribution.update();
    }

    // Only the image knows whether a lower quality is better.
    async function readObjectives() {
        for (const run of runs) {
            if (objectives.has(run.problem)) continue;
            const image = await getImage(run.image, signal).catch(() => null);
            const problem = image?.description?.problems.find((offered) => offered.id === run.problem);
            objectives.set(run.problem, problem?.objectives[0]);
        }
    }

    function renderRuns() {
        table.update(runs.slice(0, shownCount));
        table.element.hidden = runs.length === 0;
        empty.hidden = runs.length > 0;
        empty.textContent = "This batch has no runs any more.";
        more.hidden = runs.length <= shownCount;
    }

    function renderActions() {
        const canChange = user.isAdministrator || user.name === batch.owner;
        const { queued, running, failed, canceled } = batch.runs;
        const isOpen = queued + running > 0;
        const canRestart = failed + canceled > 0;
        const signature = JSON.stringify([canChange, isOpen, canRestart]);
        if (actions.dataset.shown === signature) return;
        actions.dataset.shown = signature;
        const buttons = [
            isOpen && createAction("Cancel batch", "", cancel),
            canRestart && createAction("Restart failed and canceled", "", restart),
            !isOpen && createAction("Delete batch", "danger", remove),
        ];
        replaceActions(actions, createAction("Save as CSV", "", save), ...(canChange ? buttons.filter(Boolean) : []));
    }

    // A link could not send the token.
    async function save() {
        try {
            const response = await send("GET", `/batches/${id}/runs.csv`, { signal });
            saveFile(`${batch.name.replace(/[^\p{L}\p{N}._ -]+/gu, "_")}.csv`, "text/csv", await response.text());
        } catch (error) {
            if (!signal.aborted) showFailure(error.message);
        }
    }

    async function cancel() {
        const { queued, running } = batch.runs;
        const text = `${formatCount(queued + running, "run")} will stop. Finished runs keep their status, and all results so far stay.`;
        if (!(await confirmAction("Cancel this batch?", text, "Cancel batch"))) return;
        await change(() => send("POST", `/batches/${id}/cancel`), "The batch is canceled.");
        update();
    }

    async function restart() {
        const { failed, canceled } = batch.runs;
        const text = `${formatCount(failed + canceled, "run")} will start from the beginning. The new results replace those that these runs have now.`;
        if (!(await confirmAction("Restart failed and canceled runs?", text, "Restart runs"))) return;
        await change(() => send("POST", `/batches/${id}/restart`), "The runs are queued again.");
        update();
    }

    async function remove() {
        const text = `The batch, its ${formatCount(countRuns(batch.runs), "run")} and all results are gone for everyone. You cannot undo this.`;
        if (!(await confirmAction("Delete this batch?", text, "Delete batch"))) return;
        if (await change(() => send("DELETE", `/batches/${id}`), "The batch is deleted.")) location.hash = "#/batches";
        else update();
    }

    function createDistribution() {
        const chart = createGroupChart();
        const choices = h("fieldset", { class: "choices" }, h("legend", null, "Group by"));
        const problem = h("select", { onchange: () => renderDistribution() });
        const problemChoice = h("label", { hidden: true }, "Problem", problem);
        const canceled = h("input", { type: "checkbox", onchange: () => renderDistribution() });
        const canceledChoice = h("label", { class: "check", hidden: true }, canceled, "Include canceled runs");
        const logarithmic = h("input", { type: "checkbox", onchange: () => renderDistribution() });
        const waiting = createEmpty();
        const note = h("p", { class: "muted small" });
        const summary = h("div", { class: "scroll" });
        const content = h("div", null, chart.element, note, summary);
        const controls = h(
            "div",
            { class: "filters" },
            problemChoice,
            choices,
            h("label", { class: "check" }, logarithmic, "Logarithmic quality"),
            canceledChoice,
        );
        const element = h("section", { hidden: true }, h("h2", null, "Final quality"), controls, waiting, content);
        let labelNames = "";

        function updateChoices() {
            const problems = [...new Set(runs.map((run) => run.problem))].sort(textOrder.compare);
            setOptions(
                problem,
                problems.map((value) => ({ value, text: value })),
                problems.includes(problem.value) ? problem.value : problems[0],
            );
            problemChoice.hidden = problems.length < 2;
            canceledChoice.hidden = !runs.some((run) => run.status === "canceled" && run.quality);

            const names = [...new Set(runs.flatMap((run) => Object.keys(run.labels ?? {})))];
            choices.hidden = names.length === 0;
            if (JSON.stringify(names) === labelNames) return;
            labelNames = JSON.stringify(names);
            grouping = chooseLabels(names);
            choices.replaceChildren(
                choices.firstElementChild,
                ...names.map((name) => {
                    const input = h("input", { type: "checkbox", checked: grouping.includes(name) });
                    input.addEventListener("change", () => {
                        grouping = input.checked
                            ? names.filter((other) => other === name || grouping.includes(other))
                            : grouping.filter((other) => other !== name);
                        renderDistribution();
                    });
                    return h("label", { class: "check" }, input, name);
                }),
            );
        }

        // Starts with all labels that differ, without those that leave hardly any runs together, such as the seed.
        function chooseLabels(names) {
            const countValues = (name) => new Set(runs.map((run) => run.labels?.[name])).size;
            let chosen = names.filter((name) => countValues(name) > 1);
            while (chosen.length > 0 && new Set(runs.map((run) => createKey(run, chosen))).size > runs.length / 3) {
                const largest = chosen.toSorted((a, b) => countValues(b) - countValues(a))[0];
                const isSeed = chosen.includes("seed");
                chosen = chosen.filter((name) => name !== (isSeed ? "seed" : largest));
            }
            return chosen;
        }

        function renderDistribution() {
            const objective = objectives.get(problem.value);
            const groups = new Map();
            let excluded = 0;
            for (const run of runs.filter((candidate) => candidate.problem === problem.value)) {
                const key = createKey(run, grouping);
                if (!groups.has(key))
                    groups.set(key, {
                        values: grouping.map((name) => run.labels?.[name] ?? "–"),
                        count: 0,
                        points: [],
                    });
                const group = groups.get(key);
                group.count++;
                if (run.quality && (run.status === "completed" || (run.status === "canceled" && canceled.checked)))
                    group.points.push({
                        value: readNumber(run.quality[0]),
                        address: `#/runs/${run.id}`,
                        name: `Seed ${run.seed}`,
                    });
                else excluded++;
            }
            const sorted = [...groups.values()].sort(
                (a, b) =>
                    a.values
                        .map((value, index) => compareLabels(value, b.values[index]))
                        .find((order) => order !== 0) ?? 0,
            );
            const hasPoints = sorted.some((group) => group.points.length > 0);
            content.hidden = !hasPoints;
            waiting.hidden = hasPoints;
            setText(
                waiting,
                batch.runs.queued + batch.runs.running > 0
                    ? "The chart appears when the first run is completed."
                    : "No run of this batch was completed.",
            );
            if (!hasPoints) return;

            const charted = sorted.slice(0, LARGEST_CHART);
            const notes = [
                excluded > 0 &&
                    `${formatCount(excluded, "run")} without a final quality ${excluded === 1 ? "is" : "are"} not included.`,
                sorted.length > charted.length &&
                    `The chart shows the first ${LARGEST_CHART} of ${sorted.length} groups. Choose fewer labels to see all of them.`,
            ].filter(Boolean);
            setText(note, notes.join(" "));
            note.hidden = notes.length === 0;
            chart.update({
                title: grouping.length > 0 ? `Runs by ${grouping.join(", ")}` : "All runs",
                xName: "Quality",
                objective,
                isLog: logarithmic.checked,
                groups: charted.map(({ values, points }) => ({
                    name: values.length > 0 ? values.join(", ") : "All runs",
                    points,
                })),
            });
            summary.replaceChildren(createSummary(sorted, objective));
        }

        function createSummary(groups, objective) {
            const isMaximized = objective === "maximize";
            return h(
                "table",
                { class: "plain figures" },
                h(
                    "thead",
                    null,
                    h(
                        "tr",
                        null,
                        [...grouping, "Runs", "Best", "Median", "Worst"].map((name) => h("th", { scope: "col" }, name)),
                    ),
                ),
                h(
                    "tbody",
                    null,
                    groups.map(({ values, count, points }) => {
                        const sorted = points.map((point) => point.value).sort((a, b) => (isMaximized ? b - a : a - b));
                        const show = (share) =>
                            h("td", null, sorted.length > 0 ? formatNumber(quantile(sorted, share)) : "–");
                        return h(
                            "tr",
                            null,
                            values.map((value) => h("td", null, value)),
                            h("td", null, points.length === count ? String(count) : `${points.length} of ${count}`),
                            show(0),
                            show(0.5),
                            show(1),
                        );
                    }),
                ),
            );
        }

        return {
            element,
            update() {
                element.hidden = runs.length === 0;
                if (runs.length === 0) return;
                updateChoices();
                renderDistribution();
            },
        };
    }
}

const createKey = (run, names) => JSON.stringify(names.map((name) => run.labels?.[name] ?? null));
