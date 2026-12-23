// Pieces that several views share.

import { h, notify, reconcile, s, saveFile, setText, showFailure } from "./dom.js";
import { describeTime, formatCount, formatFullTime, formatJson, formatQuality, formatTime } from "./format.js";

const LONGEST_JSON = 100_000;

// Each status has a shape of its own, so that nobody has to tell colors apart.
const SHAPES = {
    queued: () => s("circle", { class: "outline", cx: 7, cy: 7, r: 5 }),
    checking: () => s("circle", { class: "outline", cx: 7, cy: 7, r: 5 }),
    running: () => [s("circle", { class: "outline", cx: 7, cy: 7, r: 5 }), s("path", { d: "M7 2a5 5 0 0 1 0 10z" })],
    completed: () => [s("circle", { cx: 7, cy: 7, r: 6 }), s("path", { class: "cut", d: "M4 7.2l2.2 2.2L10 5" })],
    ready: () => [s("circle", { cx: 7, cy: 7, r: 6 }), s("path", { class: "cut", d: "M4 7.2l2.2 2.2L10 5" })],
    canceled: () => [
        s("rect", { class: "outline", x: 2, y: 2, width: 10, height: 10, rx: 1 }),
        s("path", { class: "outline", d: "M4.5 7h5" }),
    ],
    withdrawn: () => [
        s("rect", { class: "outline", x: 2, y: 2, width: 10, height: 10, rx: 1 }),
        s("path", { class: "outline", d: "M4.5 7h5" }),
    ],
    failed: () => [s("path", { d: "M7 0l7 7-7 7-7-7z" }), s("path", { class: "cut", d: "M5 5l4 4M9 5l-4 4" })],
};

/** Shows a status as a shape and a word. */
export function createStatus() {
    const word = h("span");
    const element = h("span", { class: "status" }, word);
    let current = null;
    return {
        element,
        update(status) {
            if (status === current) return;
            current = status;
            element.dataset.status = status;
            element.querySelector("svg")?.remove();
            element.prepend(
                s("svg", { width: 14, height: 14, viewBox: "0 0 14 14", "aria-hidden": "true" }, SHAPES[status]?.()),
            );
            word.textContent = status;
        },
    };
}

export function createTime(text) {
    return h("time", { datetime: text, title: formatFullTime(text) }, formatTime(text));
}

export function createLabels(labels) {
    return h(
        "span",
        { class: "labels" },
        Object.entries(labels ?? {}).map(([name, value]) =>
            h("span", null, h("span", { class: "muted" }, `${name} `), value),
        ),
    );
}

/** Shows a problem that keeps a view from its content. */
export const createEmpty = (...content) => h("p", { class: "empty" }, content);

/** The heading of a view, which receives the focus after a change of the view. */
export const createHeading = (...content) => h("h1", { tabindex: -1 }, content);

/**
 * A table of runs, whose rows stay in place while their values change.
 * @param {{ showsBatch: boolean, showsOwner: boolean }} options Which columns the table has.
 */
export function createRunTable({ showsBatch, showsOwner }) {
    const columns = [
        "Status",
        "Problem",
        "Labels",
        "Best quality",
        ...(showsOwner ? ["Project", "Owner"] : []),
        "Submitted",
        "Time",
    ];
    const body = h("tbody", { role: "rowgroup" });
    let batchNames = new Map();
    const element = h(
        "table",
        { class: "list runs", role: "table" },
        h(
            "thead",
            { role: "rowgroup" },
            h(
                "tr",
                { role: "row" },
                columns.map((name) => h("th", { scope: "col", role: "columnheader" }, name)),
            ),
        ),
        body,
    );

    function createRow(run) {
        const status = createStatus();
        const attempt = h("span", { class: "muted" });
        const message = h("div", { class: "muted small cut-off" });
        const batch = h("div", { class: "small cut-off" });
        const [quality, time] = [h("span"), h("span")];
        const cell = (name, className, ...content) =>
            h("td", { role: "cell", "data-name": name, class: className }, content);
        const row = h(
            "tr",
            { role: "row" },
            cell("Status", "wide", status.element, attempt, message),
            cell(
                "Problem",
                "wide",
                h("a", { class: "cover", href: `#/runs/${run.id}` }, run.problem),
                h("span", { class: "muted" }, ` seed ${run.seed}`),
                batch,
            ),
            cell("Labels", run.labels ? "wide" : "none", run.labels ? createLabels(run.labels) : ""),
            cell("Best quality", "figure", quality),
            showsOwner && cell("Project", null, run.project),
            showsOwner && cell("Owner", null, run.owner),
            cell("Submitted", null, createTime(run.created)),
            cell("Time", "time", time),
        );
        row.update = (next) => {
            status.update(next.status);
            setText(attempt, next.attempt > 1 ? ` attempt ${next.attempt}` : "");
            setText(message, next.message ?? "");
            message.title = next.message ?? "";
            setText(quality, formatQuality(next.quality));
            setText(time, describeTime(next));
            const name = batchNames.get(next.batch);
            if (showsBatch && name && batch.textContent !== name)
                batch.replaceChildren(h("a", { href: `#/batches/${next.batch}`, title: name }, name));
        };
        return row;
    }

    return {
        element,
        update(runs, names = batchNames) {
            batchNames = names;
            reconcile(body, runs, (run) => run.id, createRow);
        },
    };
}

const STATUSES = ["completed", "running", "queued", "canceled", "failed"];

/** Shows how many runs of a batch have each status. */
export function createProgress() {
    const bar = h("div", { class: "progress", "aria-hidden": "true" });
    const parts = STATUSES.map((status) => h("span", { "data-status": status }));
    bar.append(...parts);
    const text = h("div", { class: "small counts" });
    return {
        element: h("div", null, bar, text),
        update(counts) {
            STATUSES.forEach((status, index) => {
                parts[index].style.flexGrow = counts[status];
                parts[index].hidden = counts[status] === 0;
            });
            const present = STATUSES.filter((status) => counts[status] > 0);
            setText(
                text,
                present.length === 0
                    ? "No runs"
                    : present.map((status) => `${counts[status].toLocaleString("en")} ${status}`).join(", "),
            );
        },
    };
}

export const countRuns = (counts) => STATUSES.reduce((sum, status) => sum + counts[status], 0);

/** Shows JSON, and offers it for the clipboard and as a file. */
export function createJson(value, fileName) {
    const text = formatJson(value);
    const isLong = text.length > LONGEST_JSON;
    const copy = h("button", { type: "button", class: "quiet" }, "Copy");
    copy.addEventListener("click", async () => {
        const isCopied = await navigator.clipboard.writeText(text).then(
            () => true,
            () => false,
        );
        copy.textContent = isCopied ? "Copied" : "The browser does not allow it";
        setTimeout(() => (copy.textContent = "Copy"), 2000);
    });
    return h(
        "div",
        { class: "json" },
        isLong &&
            h(
                "p",
                { class: "small" },
                `The start of ${formatCount(text.length, "character")}. Save the file to see all of it.`,
            ),
        h("pre", { tabindex: 0 }, isLong ? text.slice(0, LONGEST_JSON) : text),
        h(
            "div",
            { class: "actions" },
            // The clipboard exists only on encrypted pages and on this computer.
            navigator.clipboard && copy,
            h(
                "button",
                { type: "button", class: "quiet", onclick: () => saveFile(fileName, "application/json", text) },
                "Save as file",
            ),
        ),
    );
}

/** A section that builds its content when it opens. */
export function createSection(title, build, { open = false, heading = "h2" } = {}) {
    const element = h("details", { class: "section", open }, h("summary", null, h(heading, null, title)));
    let isBuilt = false;
    const fill = () => {
        if (!element.open || isBuilt) return;
        isBuilt = true;
        element.append(build());
    };
    element.addEventListener("toggle", fill);
    fill();
    return element;
}

/** A list of names and values. */
export function createFacts(facts) {
    return h(
        "dl",
        { class: "facts" },
        facts
            .filter(([, value]) => value !== null && value !== undefined)
            .map(([name, value]) => h("div", null, h("dt", null, name), h("dd", null, value))),
    );
}

/** A button that stays inactive while its action runs. */
export function createAction(text, className, action) {
    const button = h("button", { type: "button", class: className }, text);
    button.addEventListener("click", async () => {
        showFailure(null);
        button.disabled = true;
        try {
            await action();
        } finally {
            button.disabled = false;
            // An inactive button loses the focus, also to the dialog that asks about the action.
            if (document.activeElement === document.body) button.focus();
        }
    });
    return button;
}

/** Replaces buttons. The heading of the view receives the focus when one of the old buttons had it. */
export function replaceActions(container, ...buttons) {
    const hadFocus = container.contains(document.activeElement);
    container.replaceChildren(...buttons);
    if (hadFocus) container.closest(".view").querySelector("h1").focus({ preventScroll: true });
}

/** Changes something at the server and tells how it went. */
export async function change(action, done) {
    try {
        await action();
        notify(done);
        return true;
    } catch (error) {
        showFailure(error.message);
        return false;
    }
}
