// The list of batches.

import { createList, poll } from "../api.js";
import { h, reconcile, setText, showFailure, showProblem } from "../dom.js";
import { countRuns, createAction, createEmpty, createHeading, createProgress, createTime } from "../parts.js";

export function showBatches({ root, signal }) {
    const list = createList((limit, before) => `/batches?limit=${limit}${before ? `&before=${before}` : ""}`, signal);
    const body = h("tbody", { role: "rowgroup" });
    const names = ["Batch", "Runs", "Progress", "Project", "Owner", "Submitted"];
    const table = h(
        "table",
        { class: "list", role: "table", hidden: true },
        h(
            "thead",
            { role: "rowgroup" },
            h(
                "tr",
                { role: "row" },
                names.map((name) => h("th", { scope: "col", role: "columnheader" }, name)),
            ),
        ),
        body,
    );
    const empty = createEmpty("Loading the batches.");
    const older = createAction("Load older", "", loadOlder);
    older.hidden = true;
    root.append(createHeading("Batches"), table, empty, older);

    poll(
        signal,
        () => 3000,
        refresh,
        (error) => showProblem(error?.message ?? null),
    );

    async function refresh() {
        await list.refresh();
        render();
    }

    async function loadOlder() {
        try {
            await list.loadOlder();
            render();
        } catch (error) {
            if (!signal.aborted) showFailure(error.message);
        }
    }

    function render() {
        const batches = list.entries;
        older.hidden = !list.hasOlder;
        reconcile(body, batches, (batch) => batch.id, createRow);
        table.hidden = batches.length === 0;
        empty.hidden = batches.length > 0;
        empty.textContent =
            "There are no batches yet. Submit several runs with one POST request to /batches, and they appear here.";
    }
}

function createRow(batch) {
    const progress = createProgress();
    const count = h("span");
    const cell = (name, className, ...content) =>
        h("td", { role: "cell", "data-name": name, class: className }, content);
    const row = h(
        "tr",
        { role: "row" },
        cell("Batch", "wide", h("a", { class: "cover", href: `#/batches/${batch.id}` }, batch.name)),
        cell("Runs", "figure", count),
        cell("Progress", "wide progress-cell", progress.element),
        cell("Project", null, batch.project),
        cell("Owner", null, batch.owner),
        cell("Submitted", null, createTime(batch.created)),
    );
    row.update = ({ runs }) => {
        setText(count, countRuns(runs).toLocaleString("en"));
        progress.update(runs);
    };
    return row;
}
