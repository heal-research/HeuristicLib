// Signs the user in and shows the view that the address names.

import { ApiError, findSignIn, get, hasToken, rememberPlace, setToken, takePlace } from "./api.js";
import { h, showFailure, showProblem } from "./dom.js";
import { createHeading } from "./parts.js";
import { showBatch } from "./views/batch.js";
import { showBatches } from "./views/batches.js";
import { showImage } from "./views/image.js";
import { showImages } from "./views/images.js";
import { showRun } from "./views/run.js";
import { showRuns } from "./views/runs.js";

const TITLE = "HeuristicLib runs";
const VIEWS = {
    runs: { title: "Runs", list: showRuns, detail: showRun },
    batches: { title: "Batches", list: showBatches, detail: showBatch },
    images: { title: "Images", list: showImages, detail: showImage },
};

const main = document.querySelector("main");
const navigation = document.querySelector("nav");
const account = document.querySelector(".account");

let user = null;
let view = new AbortController();

window.addEventListener("hashchange", () => user && showView(true));
window.addEventListener("signed-out", () => {
    if (user === null) return;
    leave();
    start();
});
document.querySelector(".skip").addEventListener("click", (event) => {
    // The address names the view, so the link must not change it.
    event.preventDefault();
    main.focus();
});
start();

async function start() {
    try {
        user = await get("/user");
    } catch (error) {
        if (!(error instanceof ApiError)) throw error;
        if (error.status !== 401) {
            main.replaceChildren(
                h("p", { class: "empty" }, `${error.message} `),
                h("button", { type: "button", onclick: start }, "Try again"),
            );
            return;
        }
        const wasRejected = hasToken();
        setToken(null);
        await showSignIn(wasRejected);
        return;
    }

    const place = takePlace();
    if (place && !location.hash) history.replaceState(null, "", place);
    await showAccount();
    navigation.hidden = false;
    showView(false);
}

/** Forgets the user and everything on the screen. */
function leave() {
    view.abort();
    user = null;
    navigation.hidden = account.hidden = true;
    showProblem(null);
    showFailure(null);
}

async function showSignIn(wasRejected) {
    document.title = `Sign in - ${TITLE}`;
    if ((await findSignIn()) === "provider") {
        main.replaceChildren(
            h(
                "div",
                { class: "sign-in" },
                h("h1", null, "Sign in"),
                h("p", null, "This server needs to know who you are."),
                h("a", { class: "button", href: "/sign-in", onclick: rememberPlace }, "Sign in"),
            ),
        );
        return;
    }

    const input = h("input", {
        id: "token",
        type: "password",
        required: true,
        autocomplete: "off",
        spellcheck: "false",
    });
    const form = h(
        "form",
        { class: "sign-in" },
        h("h1", null, "Sign in"),
        h(
            "p",
            null,
            "Enter your access token. The administrator of this server hands them out. This browser tab keeps it until you close it.",
        ),
        h("label", { for: "token" }, "Access token"),
        h("div", { class: "actions" }, input, h("button", null, "Sign in")),
        h(
            "p",
            { class: "field-problem", role: "alert" },
            wasRejected ? "The server does not know this token. Check it and try again." : "",
        ),
    );
    form.addEventListener("submit", (event) => {
        event.preventDefault();
        const token = input.value.trim();
        // A browser cannot send other characters, such as an invisible one from a chat.
        if (!/^[\x21-\x7e]+$/.test(token)) {
            showSignIn(true);
            return;
        }
        setToken(token);
        start();
    });
    main.replaceChildren(form);
    input.focus();
}

async function showAccount() {
    const name = h("span", null, user.name, user.isAdministrator && h("span", { class: "muted" }, ", administrator"));
    account.replaceChildren(name);
    account.hidden = false;
    if (hasToken()) {
        const forget = () => {
            setToken(null);
            leave();
            start();
        };
        account.append(h("button", { type: "button", class: "quiet", onclick: forget }, "Sign out"));
    } else if ((await findSignIn()) === "provider") {
        account.append(h("form", { method: "post", action: "/sign-out" }, h("button", { class: "quiet" }, "Sign out")));
    }
}

/** Reads a part of an address. The result is null when somebody damaged it. */
function decode(text) {
    try {
        return decodeURIComponent(text);
    } catch {
        return null;
    }
}

function showView(isChange) {
    view.abort();
    view = new AbortController();
    showProblem(null);
    showFailure(null);
    const [path, search = ""] = location.hash.replace(/^#\/?/, "").split("?");
    const [name, id] = path.split("/").map(decode);
    const entry = id === null ? undefined : VIEWS[name || "runs"];
    const setTitle = (title) => (document.title = `${title} - ${TITLE}`);

    for (const link of navigation.children) {
        if (link.getAttribute("href") === `#/${name || "runs"}`) link.setAttribute("aria-current", "page");
        else link.removeAttribute("aria-current");
    }
    const root = h("div", { class: "view" });
    main.replaceChildren(root);
    if (entry) {
        setTitle(entry.title);
        entry[id ? "detail" : "list"]({
            root,
            signal: view.signal,
            id,
            query: new URLSearchParams(search),
            user,
            setTitle,
        });
    } else {
        root.append(
            createHeading("This page does not exist"),
            h("p", null, h("a", { href: "#/runs" }, "Go to all runs")),
        );
    }
    if (isChange) {
        window.scrollTo(0, 0);
        root.querySelector("h1").focus({ preventScroll: true });
    }
}
