// One run.

import { followRun, get, getImage, poll, send } from "../api.js";
import { createLineChart } from "../chart.js";
import { confirmAction, h, setText, showProblem } from "../dom.js";
import { formatDuration, formatNumber, formatQuality, isFinal, readNumber, readTimes } from "../format.js";
import {
    change,
    createAction,
    createEmpty,
    createFacts,
    createHeading,
    createJson,
    createLabels,
    createSection,
    createStatus,
    createTime,
    replaceActions,
} from "../parts.js";

const SCALES = "heuristiclib-scales";
const SOLUTION = "best-solution";

export function showRun({ root, signal, id, user, setTitle }) {
    let run = null;
    let changes = "";
    let isFollowing = false;
    let isSolutionDue = true;
    let isSolutionLoading = false;
    let solutionText = null;
    let frame = null;
    /** Counts the programs whose first rows the events have brought. */
    let programs = 0;
    /** The tables of the run by name. */
    const tables = new Map();
    const scales = readScales();

    const status = createStatus();
    const heading = createHeading();
    const parent = h("p", { class: "path" }, h("a", { href: "#/runs" }, "Runs"));
    const message = h("p", { class: "message" });
    const actions = h("div", { class: "actions" });
    const figures = createFigures(["Best quality", "Evaluations", "Waiting time", "Execution time"]);
    const report = h("div");
    const charts = createCharts();
    const facts = h("div");
    const history = h("div");
    const solution = h("div");
    const noSolution = createEmpty();
    const solutionSection = h("section", null, h("h2", null, "Best solution"), solution);
    const documents = h("div");
    const content = h(
        "div",
        { class: "columns", hidden: true },
        h("div", { class: "main-column" }, report, charts.element, solutionSection, documents),
        h("aside", null, h("h2", null, "Facts"), facts, h("h2", null, "History"), history),
    );
    root.append(
        parent,
        h("div", { class: "title" }, heading, status.element, actions),
        message,
        figures.element,
        content,
    );
    heading.textContent = "Run";
    figures.element.hidden = true;

    const update = poll(
        signal,
        () => (run && isFinal(run.status) ? 15_000 : 3000),
        refresh,
        (error) => {
            if (error?.status === 404) {
                root.replaceChildren(
                    heading,
                    createEmpty(
                        "This run does not exist any more, or you cannot see it. ",
                        h("a", { href: "#/runs" }, "Go to all runs"),
                    ),
                );
                showProblem(null);
            } else showProblem(error?.message ?? null);
        },
    );

    async function refresh() {
        const previous = run;
        const programsBefore = programs;
        const next = await get(`/runs/${id}`, signal);
        // The events bring the rows of a run that executes. An answer to another request could be older than the last event.
        const hasChanged = previous?.status !== next.status || previous?.attempt !== next.attempt;
        if (previous === null || (isFinal(next.status) && hasChanged)) {
            for (const result of await get(`/runs/${id}/results`, signal)) {
                if (result.kind === "table") tables.set(result.name, { ...result, rows: result.rows.map(readRow) });
                else if (result.name === SOLUTION) renderSolution(result);
            }
            isSolutionDue = false;
        } else if (hasChanged && next.status === "queued" && programs === programsBefore) {
            // The results belong to a program whose work does not count any more.
            for (const table of tables.values()) table.rows.length = 0;
            renderSolution({ value: null });
        }
        run = next;
        if (previous === null) await renderOnce();
        render();
        const signature = JSON.stringify([run.status, run.message, run.attempt]);
        if (signature !== changes) {
            renderHistory(await get(`/runs/${id}/history`, signal));
            changes = signature;
        }
        if (!isFinal(run.status)) follow();
    }

    async function follow() {
        if (isFollowing) return;
        isFollowing = true;
        await followRun(id, signal, (name, data) => {
            if (name === "rows") addRows(data);
            else if (name === "status" && (data.status !== run.status || data.message !== run.message)) update();
        });
        isFollowing = false;
    }

    function addRows({ result, firstRow, rows }) {
        const table = tables.get(result);
        if (!table) return;
        if (firstRow === 0) startAgain(table);
        table.rows.length = Math.min(table.rows.length, firstRow);
        for (const row of rows) table.rows.push(readRow(row));
        if (result === "best-quality") {
            isSolutionDue = true;
            loadSolution();
        }
        scheduleDraw();
    }

    // The first row of a table belongs to a new program. The tables that it has not reached yet still show the lost one.
    function startAgain(table) {
        table.starts = (table.starts ?? 0) + 1;
        programs = Math.max(programs, table.starts);
        for (const other of tables.values()) if ((other.starts ?? 0) < table.starts) other.rows.length = 0;
    }

    function scheduleDraw() {
        frame ??= requestAnimationFrame(() => {
            frame = null;
            if (!signal.aborted) renderProgress();
        });
    }

    // The events announce a better quality but not the solution, so it needs a request of its own. A pause keeps them few.
    async function loadSolution() {
        if (isSolutionLoading) return;
        isSolutionLoading = true;
        while (isSolutionDue && !signal.aborted) {
            isSolutionDue = false;
            await get(`/runs/${id}/results/${SOLUTION}`, signal).then(renderSolution, () => {});
            await new Promise((resolve) => setTimeout(resolve, 2000));
        }
        isSolutionLoading = false;
    }

    // What stays the same during the run.
    async function renderOnce() {
        const title = `${run.problem}, seed ${run.seed}`;
        heading.textContent = title;
        setTitle(title);
        if (run.batch) {
            const batch = await get(`/batches/${run.batch}`, signal).catch(() => null);
            parent.append(" / ", h("a", { href: `#/batches/${run.batch}` }, batch?.name ?? "Batch"));
        }
        documents.append(
            createSection("Configuration", () => createJson(run.configuration, "configuration.json"), { open: true }),
            run.data === undefined ? "" : createSection("Data", () => createJson(run.data, "data.json")),
        );
        figures.element.hidden = content.hidden = false;
    }

    function render() {
        status.update(run.status);
        setText(message, run.message ?? "");
        message.hidden = !run.message;
        setText(noSolution, isFinal(run.status) ? "The run ended without a solution." : "There is no solution yet.");
        renderActions();
        renderFacts();
        renderReport();
        renderProgress();
    }

    function renderActions() {
        const canChange = user.isAdministrator || user.name === run.owner;
        const signature = `${canChange}${isFinal(run.status)}${Boolean(run.report)}`;
        if (actions.dataset.shown === signature) return;
        actions.dataset.shown = signature;
        const buttons = [
            !isFinal(run.status) && createAction("Cancel run", "", cancel),
            // A rejected configuration would be rejected again.
            isFinal(run.status) && !run.report && createAction("Restart run", "", restart),
            isFinal(run.status) && createAction("Delete run", "danger", remove),
        ];
        replaceActions(actions, ...(canChange ? buttons.filter(Boolean) : []));
    }

    async function cancel() {
        if (
            !(await confirmAction(
                "Cancel this run?",
                "The run stops. You keep the results that it has so far.",
                "Cancel run",
            ))
        )
            return;
        await change(() => send("POST", `/runs/${id}/cancel`), "The run is canceled.");
        update();
    }

    async function restart() {
        if (
            !(await confirmAction(
                "Restart this run?",
                "The run starts from the beginning. Its new results replace the ones you see now.",
                "Restart run",
            ))
        )
            return;
        await change(() => send("POST", `/runs/${id}/restart`), "The run is queued again.");
        update();
    }

    async function remove() {
        if (
            !(await confirmAction(
                "Delete this run?",
                "The run and its results are gone for everyone. You cannot undo this.",
                "Delete run",
            ))
        )
            return;
        if (await change(() => send("DELETE", `/runs/${id}`), "The run is deleted."))
            location.hash = run.batch ? `#/batches/${run.batch}` : "#/runs";
        else update();
    }

    function renderFacts() {
        const { resources } = run;
        const signature = JSON.stringify([run.attempt, run.queued, run.started, run.finished]);
        if (facts.dataset.shown === signature) return;
        facts.dataset.shown = signature;
        const image = h("a", { href: `#/images/${encodeURIComponent(run.image)}` }, run.image);
        getImage(run.image, signal).then(
            ({ name }) => (image.textContent = name),
            () => {},
        );
        facts.replaceChildren(
            createFacts([
                ["Labels", run.labels && createLabels(run.labels)],
                ["Image", image],
                ["Project", run.project],
                ["Owner", run.owner],
                ["Priority", run.priority],
                ["Submitted", createTime(run.created)],
                ["Started", run.started && createTime(run.started)],
                ["Finished", run.finished && createTime(run.finished)],
                ["Attempts", formatNumber(run.attempt)],
                ["Cores", formatNumber(resources.cores)],
                ["Memory", `${formatNumber(resources.memoryMegabytes)} MB`],
                ["Time limit", formatDuration(resources.maximumSeconds)],
                ["Identifier", h("code", null, run.id)],
            ]),
        );
    }

    function renderReport() {
        const signature = JSON.stringify(run.report ?? null);
        if (report.dataset.shown === signature) return;
        report.dataset.shown = signature;
        report.replaceChildren();
        charts.element.hidden = solutionSection.hidden = Boolean(run.report);
        if (!run.report) return;
        report.append(
            h(
                "section",
                { class: "report" },
                h("h2", null, "Problems in the configuration"),
                h("p", null, "The image cannot run this configuration. Correct these settings and submit a new run."),
                h(
                    "table",
                    { class: "plain" },
                    h(
                        "thead",
                        null,
                        h("tr", null, h("th", { scope: "col" }, "Setting"), h("th", { scope: "col" }, "Problem")),
                    ),
                    h(
                        "tbody",
                        null,
                        (run.report.diagnostics ?? []).map((entry) =>
                            h(
                                "tr",
                                null,
                                h("td", null, h("code", null, entry.path || "root")),
                                h("td", null, entry.message),
                            ),
                        ),
                    ),
                ),
            ),
        );
    }

    function renderHistory(entries) {
        history.replaceChildren(
            h(
                "ol",
                { class: "history" },
                entries.map((entry) => {
                    const state = createStatus();
                    state.update(entry.status);
                    return h(
                        "li",
                        null,
                        createTime(entry.time),
                        h(
                            "div",
                            null,
                            state.element,
                            entry.attempt > 1 && h("span", { class: "muted" }, ` attempt ${entry.attempt}`),
                            entry.message && h("div", null, entry.message),
                        ),
                    );
                }),
            ),
        );
    }

    function renderSolution(result) {
        const text = JSON.stringify(result.value);
        if (text === solutionText) return;
        solutionText = text;
        if (result.value === null) solution.replaceChildren(noSolution);
        else
            solution.replaceChildren(
                h("p", { class: "muted" }, `${result.type} with the quality ${formatQuality(result.quality)}`),
                createJson(result.value, "best-solution.json"),
            );
    }

    function renderProgress() {
        const best = tables.get("best-quality")?.rows ?? [];
        const population = tables.get("population-quality")?.rows ?? [];
        const { waiting, executing } = readTimes(run);
        const evaluations = Math.max(best.at(-1)?.[0] ?? 0, population.at(-1)?.[0] ?? 0);
        const quality = best.at(-1)?.[1];
        figures.update([
            quality === undefined ? formatQuality(run.quality) : formatNumber(quality),
            evaluations === 0 ? "–" : formatNumber(evaluations),
            formatDuration(waiting),
            executing === null ? "–" : formatDuration(executing),
        ]);
        charts.update(best, population, evaluations);
    }

    function createCharts() {
        const bestChart = createLineChart("Best quality so far", { address: `/runs/${id}/results/best-quality` });
        const populationChart = createLineChart("Quality of the population", {
            address: `/runs/${id}/results/population-quality`,
        });
        const switches = [
            ["y", "Logarithmic quality"],
            ["x", "Logarithmic evaluations"],
        ].map(([axis, text]) => {
            const input = h("input", { type: "checkbox", checked: scales[axis] });
            input.addEventListener("change", () => {
                scales[axis] = input.checked;
                writeScales(scales);
                renderProgress();
            });
            return h("label", { class: "check" }, input, text);
        });
        const empty = createEmpty();
        const area = h(
            "div",
            null,
            h("div", { class: "filters" }, switches),
            bestChart.element,
            populationChart.element,
        );
        return {
            element: h("section", null, h("h2", null, "Progress"), empty, area),
            update(best, population, until) {
                area.hidden = best.length === 0 && population.length === 0;
                empty.hidden = !area.hidden;
                if (area.hidden) {
                    setText(
                        empty,
                        isFinal(run.status)
                            ? "The run ended before it found a solution."
                            : "The charts appear when the run finds its first solution.",
                    );
                    return;
                }
                const shared = { logX: scales.x, logY: scales.y, xName: "Evaluations", until };
                const objective = tables.get("best-quality")?.columns[1]?.objective;
                bestChart.update({
                    ...shared,
                    objective,
                    rows: best,
                    series: [{ name: "Best", color: "series-best", isStep: true }],
                });
                populationChart.update({
                    ...shared,
                    objective,
                    rows: population,
                    series: [
                        { name: "Best", color: "series-best" },
                        { name: "Median", color: "series-median" },
                        { name: "Worst", color: "series-worst" },
                    ],
                });
            },
        };
    }
}

const readRow = (row) => row.map(readNumber);

function createFigures(names) {
    const values = names.map(() => h("dd"));
    return {
        element: h(
            "dl",
            { class: "key-figures" },
            names.map((name, index) => h("div", null, h("dt", null, name), values[index])),
        ),
        update: (texts) => texts.forEach((text, index) => setText(values[index], text)),
    };
}

// The scales are a habit of the reader, so they stay for the next run.
function readScales() {
    try {
        return { x: false, y: false, ...JSON.parse(localStorage.getItem(SCALES)) };
    } catch {
        return { x: false, y: false };
    }
}

function writeScales(scales) {
    try {
        localStorage.setItem(SCALES, JSON.stringify(scales));
    } catch {
        // Without a storage the choice lasts until the reader leaves the run.
    }
}
