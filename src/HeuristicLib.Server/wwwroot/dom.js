// Small helpers for the document. Text always becomes a text node, so text from the server cannot become markup.

const SVG = "http://www.w3.org/2000/svg";

/** Creates an HTML element. Properties that start with "on" are event handlers, the others are attributes. */
export function h(tag, properties, ...children) {
    return fill(document.createElement(tag), properties, children);
}

/** Creates an SVG element. */
export function s(tag, properties, ...children) {
    return fill(document.createElementNS(SVG, tag), properties, children);
}

function fill(element, properties, children) {
    for (const [name, value] of Object.entries(properties ?? {})) {
        if (value === undefined || value === null || value === false) continue;
        if (name.startsWith("on")) element.addEventListener(name.slice(2), value);
        else element.setAttribute(name, value === true ? "" : value);
    }
    element.append(...children.flat().filter((child) => child !== null && child !== undefined && child !== false));
    return element;
}

/** Changes a text only when it differs, so that a refresh does not disturb a selection. */
export function setText(element, text) {
    if (element.textContent !== text) element.textContent = text;
}

/**
 * Makes the children of an element match a list and keeps the elements of items that stay.
 * An element that stays in order is never moved, so it keeps the focus.
 * `create` returns an element with a function `update`.
 */
export function reconcile(parent, items, key, create) {
    const existing = new Map([...parent.children].map((child) => [child.dataset.key, child]));
    const keys = new Set(items.map((item) => String(key(item))));
    for (const [name, child] of existing) {
        if (!keys.has(name)) child.remove();
    }
    let next = parent.firstElementChild;
    for (const item of items) {
        const name = String(key(item));
        let element = existing.get(name);
        if (!element) {
            element = create(item);
            element.dataset.key = name;
        }
        element.update(item);
        if (element === next) next = next.nextElementSibling;
        else parent.insertBefore(element, next);
    }
}

/** Fills a select element and keeps its value, also one that is not among the options. */
export function setOptions(select, options, value) {
    if (value && !options.some((option) => option.value === value)) options = [...options, { value, text: value }];
    const signature = JSON.stringify(options);
    if (select.dataset.options !== signature) {
        select.replaceChildren(...options.map((option) => h("option", { value: option.value }, option.text)));
        select.dataset.options = signature;
    }
    select.value = value ?? "";
}

/** Asks before an action that cannot be undone. */
export function confirmAction(title, text, action) {
    return new Promise((resolve) => {
        const dialog = h(
            "dialog",
            { "aria-labelledby": "dialog-title", "aria-describedby": "dialog-text", onclose: close },
            h(
                "form",
                { method: "dialog" },
                h("h2", { id: "dialog-title" }, title),
                h("p", { id: "dialog-text" }, text),
                h(
                    "div",
                    { class: "actions" },
                    h("button", { value: "back", autofocus: true }, "Go back"),
                    h("button", { value: "confirm", class: "danger" }, action),
                ),
            ),
        );
        function close() {
            dialog.remove();
            resolve(dialog.returnValue === "confirm");
        }
        document.body.append(dialog);
        dialog.showModal();
    });
}

/** Offers a text as a file. */
export function saveFile(name, type, text) {
    const address = URL.createObjectURL(new Blob([text], { type }));
    h("a", { href: address, download: name }).click();
    setTimeout(() => URL.revokeObjectURL(address), 10_000);
}

let noticeTimer;

/** Tells what an action did. */
export function notify(text) {
    const element = document.querySelector(".notice");
    element.textContent = text;
    clearTimeout(noticeTimer);
    noticeTimer = setTimeout(() => (element.textContent = ""), 6000);
}

/** Shows above the content what keeps the view from its data, until the next call. Null removes it. */
export const showProblem = (text) => fillProblem(".problem", text);

/** Shows above the content why an action failed. It stays until the next action, whatever the view reads meanwhile. */
export const showFailure = (text) => fillProblem(".failure", text);

function fillProblem(selector, text) {
    const element = document.querySelector(selector);
    setText(element, text ?? "");
    element.hidden = !text;
}
