// The list of approved images.

import { get, poll, send } from "../api.js";
import { h, notify, reconcile, setText, showProblem } from "../dom.js";
import { createEmpty, createHeading, createStatus } from "../parts.js";

export function showImages({ root, signal, user }) {
    const body = h("tbody", { role: "rowgroup" });
    const names = ["Status", "Image", "Problems", "Identifier"];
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
    const empty = createEmpty("Loading the images.");
    let isChecking = false;
    root.append(
        createHeading("Images"),
        h("p", null, "Runs can use only the images in this list. Administrators approve them."),
        user.isAdministrator ? createForm() : "",
        table,
        empty,
    );

    const update = poll(
        signal,
        () => (isChecking ? 1000 : 5000),
        refresh,
        (error) => showProblem(error?.message ?? null),
    );

    async function refresh() {
        const images = await get("/images", signal);
        isChecking = images.some((image) => image.status === "checking");
        reconcile(body, images, (image) => image.id, createRow);
        table.hidden = images.length === 0;
        empty.hidden = images.length > 0;
        empty.textContent = user.isAdministrator
            ? "No image is approved yet. Enter the name of one above."
            : "No image is approved yet. Ask an administrator to approve one.";
    }

    function createForm() {
        const input = h("input", {
            id: "image-name",
            name: "image",
            required: true,
            autocomplete: "off",
            spellcheck: "false",
            placeholder: "ghcr.io/heal-research/shift-planning:1.0",
        });
        const button = h("button", null, "Approve image");
        const problem = h("p", { class: "field-problem", role: "alert" });
        const form = h(
            "form",
            { class: "approve" },
            h("label", { for: "image-name" }, "Name of an image"),
            h("div", { class: "actions" }, input, button),
            problem,
        );
        form.addEventListener("submit", async (event) => {
            event.preventDefault();
            button.disabled = true;
            problem.textContent = "";
            try {
                const image = await (await send("POST", "/images", { body: { name: input.value.trim() } })).json();
                notify(
                    image.status === "ready"
                        ? "The image is approved."
                        : "The image is approved. The server now asks it what it can run.",
                );
                input.value = "";
                update();
            } catch (error) {
                problem.textContent = error.message;
            } finally {
                button.disabled = false;
            }
        });
        return form;
    }
}

function createRow(image) {
    const status = createStatus();
    const message = h("div", { class: "small" });
    const problems = h("span");
    const cell = (name, className, ...content) =>
        h("td", { role: "cell", "data-name": name, class: className }, content);
    const row = h(
        "tr",
        { role: "row" },
        cell("Status", "wide", status.element),
        cell(
            "Image",
            "wide break",
            h("a", { class: "cover", href: `#/images/${encodeURIComponent(image.id)}` }, image.name),
            message,
        ),
        cell("Problems", null, problems),
        cell("Identifier", null, h("code", { title: image.id }, shortenId(image.id))),
    );
    row.update = (next) => {
        status.update(next.status);
        setText(message, next.message ?? "");
        setText(problems, next.problems.join(", ") || "–");
    };
    return row;
}

const shortenId = (id) => id.replace(/^[^:]*:/, "").slice(0, 12);
