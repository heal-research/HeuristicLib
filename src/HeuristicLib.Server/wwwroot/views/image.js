// One image and what it can run.

import { get, poll, send } from "../api.js";
import { confirmAction, h, setText, showProblem } from "../dom.js";
import { formatCount } from "../format.js";
import {
    change,
    createAction,
    createEmpty,
    createFacts,
    createHeading,
    createJson,
    createSection,
    createStatus,
    replaceActions,
} from "../parts.js";

export function showImage({ root, signal, id, user, setTitle }) {
    const path = `/images/${encodeURIComponent(id)}`;
    const status = createStatus();
    const heading = createHeading("Image");
    const message = h("p", { class: "message", hidden: true });
    const actions = h("div", { class: "actions" });
    const content = h("div", { class: "image" });
    let image = null;
    heading.classList.add("break");
    root.append(
        h("p", { class: "path" }, h("a", { href: "#/images" }, "Images")),
        h("div", { class: "title" }, heading, status.element, actions),
        message,
        content,
    );

    const update = poll(
        signal,
        () => (image?.status === "checking" ? 1000 : 15_000),
        refresh,
        (error) => {
            if (error?.status === 404) {
                root.replaceChildren(
                    heading,
                    createEmpty(
                        "The server does not know this image. ",
                        h("a", { href: "#/images" }, "Go to all images"),
                    ),
                );
                showProblem(null);
            } else showProblem(error?.message ?? null);
        },
    );

    async function refresh() {
        const previous = image;
        image = await get(path, signal);
        setText(heading, image.name);
        setTitle(image.name);
        status.update(image.status);
        setText(message, describe(image));
        message.hidden = message.textContent === "";
        if (previous?.status !== image.status) renderActions();
        if (previous === null || Boolean(previous.description) !== Boolean(image.description)) renderContent();
    }

    function renderActions() {
        const isApproved = image.status === "ready" || image.status === "checking";
        const button = isApproved
            ? createAction("Withdraw image", "danger", withdraw)
            : createAction("Approve again", "", approve);
        replaceActions(actions, ...(user.isAdministrator ? [button] : []));
    }

    async function withdraw() {
        const text =
            "Nobody can submit runs with it any more, and queued runs with it fail. Runs that already execute continue, and all results stay.";
        if (!(await confirmAction("Withdraw this image?", text, "Withdraw image"))) return;
        await change(() => send("DELETE", path), "The image is withdrawn.");
        update();
    }

    async function approve() {
        await change(() => send("POST", "/images", { body: { name: image.name } }), "The image is approved.");
        update();
    }

    function renderContent() {
        const { description } = image;
        content.replaceChildren(createFacts([["Identifier", h("code", { class: "break" }, image.id)]]));
        if (!description) return;
        content.append(
            h("h2", null, "Problems"),
            ...description.problems.map(createProblem),
            h("h2", null, "Components"),
            h(
                "p",
                null,
                `Configurations for this image can use ${formatCount(description.components.length, "component")}.`,
            ),
            h(
                "ul",
                { class: "components" },
                description.components.map((component) => h("li", null, h("code", null, component.id))),
            ),
            createSection("Description of all components", () => createJson(description.components, "components.json")),
        );
    }
}

function describe(image) {
    if (image.message) return image.message;
    if (image.status === "checking") return "The server asks the image what it can run. This takes a moment.";
    if (image.status === "withdrawn") return "Nobody can submit runs with this image. The results of its runs stay.";
    return "";
}

function createProblem(problem) {
    const { data } = problem;
    return h(
        "section",
        { class: "offered" },
        h("h3", null, problem.id),
        createFacts([
            ["Candidate", problem.candidate],
            ["Objective", problem.objectives.join(", ")],
            [
                "Results",
                problem.tables
                    .map((table) => `${table.name} (${table.columns.map((column) => column.name).join(", ")})`)
                    .join("; "),
            ],
            ["Data", data ? "Each run has to supply data." : "The problem brings its own data."],
        ]),
        data &&
            createSection("Example data", () => createJson(data.example, `${problem.id}-data.json`), {
                open: true,
                heading: "h4",
            }),
        data &&
            createSection("Schema of the data", () => createJson(data.schema, `${problem.id}-data-schema.json`), {
                heading: "h4",
            }),
        createSection(
            "Schema of the configuration",
            () => createJson(problem.configurationSchema, `${problem.id}-configuration-schema.json`),
            { heading: "h4" },
        ),
    );
}
