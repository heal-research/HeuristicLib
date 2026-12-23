// The list of runs.

import { createList, get, poll } from "../api.js";
import { h, setOptions, showFailure, showProblem } from "../dom.js";
import { createAction, createEmpty, createHeading, createRunTable } from "../parts.js";

const STATUSES = ["queued", "running", "completed", "canceled", "failed"];
const FILTERS = ["status", "project", "batch"];

export function showRuns({ root, signal, query, user }) {
    const filter = Object.fromEntries(FILTERS.map((name) => [name, query.get(name) ?? ""]));
    const projects = new Set(user.projects);
    const list = createList(createPath, signal);
    /** The names of the batches by their identifiers. */
    let batches = null;

    const table = createRunTable({ showsBatch: true, showsOwner: true });
    const empty = createEmpty();
    const older = createAction("Load older", "", loadOlder);
    const selects = {
        status: h("select", { onchange: changeFilter }),
        project: h("select", { onchange: changeFilter }),
        batch: h("select", { onchange: changeFilter }),
    };
    root.append(
        createHeading("Runs"),
        h(
            "form",
            { class: "filters", "aria-label": "Filters", onsubmit: (event) => event.preventDefault() },
            h("label", null, "Status", selects.status),
            h("label", null, "Project", selects.project),
            h("label", null, "Batch", selects.batch),
        ),
        table.element,
        empty,
        older,
    );
    table.element.hidden = older.hidden = true;
    empty.textContent = "Loading the runs.";
    fillFilters();

    const update = poll(
        signal,
        () => 3000,
        refresh,
        (error) => {
            showProblem(error?.message ?? null);
            // The runs of the previous filter would be a wrong answer.
            if (error === null || list.entries.length > 0) return;
            table.element.hidden = older.hidden = true;
            empty.hidden = false;
            empty.textContent = "The runs did not load. The page tries again every few seconds.";
        },
    );

    function fillFilters() {
        setOptions(
            selects.status,
            [{ value: "", text: "All" }, ...STATUSES.map((value) => ({ value, text: value }))],
            filter.status,
        );
        setOptions(
            selects.project,
            [{ value: "", text: "All" }, ...[...projects].sort().map((value) => ({ value, text: value }))],
            filter.project,
        );
        setOptions(
            selects.batch,
            [
                { value: "", text: "All" },
                // The identifiers of newer batches are larger.
                ...[...(batches ?? [])].sort(([a], [b]) => (a < b ? 1 : -1)).map(([value, text]) => ({ value, text })),
            ],
            filter.batch,
        );
    }

    function changeFilter() {
        for (const name of FILTERS) filter[name] = selects[name].value;
        const search = new URLSearchParams(Object.entries(filter).filter(([, value]) => value));
        history.replaceState(null, "", search.size > 0 ? `#/runs?${search}` : "#/runs");
        list.clear();
        update();
    }

    function createPath(limit, before) {
        const search = new URLSearchParams({ limit });
        for (const name of FILTERS) if (filter[name]) search.set(name, filter[name]);
        if (before) search.set("before", before);
        return `/runs?${search}`;
    }

    async function refresh() {
        if (!(await list.refresh())) return;
        await loadBatches();
        render();
    }

    async function loadOlder() {
        try {
            await list.loadOlder();
            await loadBatches();
            render();
        } catch (error) {
            if (!signal.aborted) showFailure(error.message);
        }
    }

    // The latest batches come together, and each older one needs a request of its own.
    async function loadBatches() {
        batches ??= new Map((await get("/batches", signal)).map(({ id, name }) => [id, name]));
        const unknown = new Set(list.entries.map((run) => run.batch).filter((id) => id && !batches.has(id)));
        await Promise.all(
            [...unknown].map(async (id) => {
                const batch = await get(`/batches/${id}`, signal).catch(() => null);
                batches.set(id, batch?.name ?? "Batch");
            }),
        );
    }

    function render() {
        const runs = list.entries;
        runs.forEach((run) => projects.add(run.project));
        fillFilters();
        table.update(runs, batches);
        table.element.hidden = runs.length === 0;
        older.hidden = !list.hasOlder;
        empty.hidden = runs.length > 0;
        empty.textContent = FILTERS.some((name) => filter[name])
            ? "No run matches these filters. Choose other ones."
            : "There are no runs yet. Submit one with a POST request to /runs, and it appears here.";
    }
}
