// Talks to the server.

const TOKEN = "heuristiclib-token";
const HASH = "heuristiclib-place";

let clockDifference = 0;

export class ApiError extends Error {
    constructor(status, message) {
        super(message);
        this.status = status;
    }
}

function readStorage(name) {
    try {
        return sessionStorage.getItem(name);
    } catch {
        return null;
    }
}

function writeStorage(name, value) {
    try {
        if (value === null) sessionStorage.removeItem(name);
        else sessionStorage.setItem(name, value);
    } catch {
        // The browser blocks the storage. The token then lasts until the page is loaded again.
    }
}

let token = readStorage(TOKEN);

export function setToken(value) {
    token = value;
    writeStorage(TOKEN, value);
}

export const hasToken = () => token !== null;

/** Remembers the view during the sign-in, which always returns to the start page. */
export const rememberPlace = () => writeStorage(HASH, location.hash);

export function takePlace() {
    const place = readStorage(HASH);
    writeStorage(HASH, null);
    return place;
}

/** The time at the server, because the clock of this computer can be wrong. */
export const serverNow = () => Date.now() + clockDifference;

/** Sends a request and explains a failure. */
export async function send(method, path, { body, signal, headers } = {}) {
    let response;
    try {
        response = await fetch(path, {
            method,
            signal,
            headers: {
                ...(token && { Authorization: `Bearer ${token}` }),
                ...(body !== undefined && { "Content-Type": "application/json" }),
                ...headers,
            },
            body: body === undefined ? undefined : JSON.stringify(body),
            cache: "no-store",
        });
    } catch (error) {
        if (signal?.aborted) throw error;
        throw new ApiError(0, "The server does not answer. Check that it runs and that you can reach it.");
    }

    const date = Date.parse(response.headers.get("Date"));
    // The header has whole seconds, so a small difference says nothing.
    if (!Number.isNaN(date)) clockDifference = Math.abs(date - Date.now()) > 2000 ? date - Date.now() : 0;
    if (response.ok) return response;

    const detail = await response.json().then(
        (problem) => problem.detail,
        () => null,
    );
    if (response.status === 401) window.dispatchEvent(new Event("signed-out"));
    throw new ApiError(response.status, detail ?? explain(response.status));
}

function explain(status) {
    switch (status) {
        case 401:
            return "You are not signed in.";
        case 403:
            return "You are not allowed to do this. Ask the owner or an administrator.";
        case 404:
            return "This does not exist any more, or you cannot see it.";
        case 413:
            return "The request is too large.";
        default:
            return `The server could not answer (status ${status}). Try again, and look into its log if this continues.`;
    }
}

export async function get(path, signal) {
    return (await send("GET", path, { signal })).json();
}

/** Finds out how users sign in: not at all, with a token or at a provider. */
export async function findSignIn() {
    const { mode, hasSignIn } = await get("/access");
    if (mode === "anonymous") return "none";
    return hasSignIn ? "provider" : "token";
}

/** Reads all runs of a batch, page by page. */
export async function getBatchRuns(batch, signal) {
    const size = 1000;
    const runs = [];
    let page;
    do {
        const before = runs.length > 0 ? `&before=${runs.at(-1).id}` : "";
        page = await get(`/runs?batch=${batch}&limit=${size}${before}`, signal);
        runs.push(...page);
    } while (page.length === size);
    return runs;
}

const PAGE = 100;
const LARGEST_PAGE = 1000;

/**
 * A list that starts with the newest entries and grows by older ones on request.
 * `createPath` returns the address of a page from the number of entries and the identifier that they precede.
 */
export function createList(createPath, signal) {
    let entries = [];
    let hasOlder = false;

    return {
        get entries() {
            return entries;
        },
        get hasOlder() {
            return hasOlder;
        },
        clear() {
            entries = [];
            hasOlder = false;
        },
        /**
         * Reads all shown entries again, because older ones can change too. Those beyond the largest page keep what they show.
         * The result is false when the address has changed in the meantime.
         */
        async refresh() {
            const limit = Math.min(LARGEST_PAGE, Math.max(PAGE, entries.length));
            const path = createPath(limit);
            const newest = await get(path, signal);
            if (path !== createPath(limit)) return false;
            const isFull = newest.length === limit;
            // After many new entries, some of them would be missing between the newest and the shown ones.
            const isGap = isFull && entries.length > 0 && newest.at(-1).id > entries[0].id;
            if (!isFull) hasOlder = false;
            else if (entries.length === 0 || isGap) hasOlder = true;
            const older = isFull && !isGap ? entries.filter((entry) => entry.id < newest.at(-1).id) : [];
            entries = [...newest, ...older];
            return true;
        },
        async loadOlder() {
            const path = createPath(PAGE, entries.at(-1).id);
            const page = await get(path, signal);
            if (entries.length === 0 || path !== createPath(PAGE, entries.at(-1).id)) return;
            entries = [...entries, ...page];
            hasOlder = page.length === PAGE;
        },
    };
}

const images = new Map();

/** Reads an image. Its description never changes, so one request is enough once it exists. */
export async function getImage(id, signal) {
    if (images.has(id)) return images.get(id);
    const image = await get(`/images/${encodeURIComponent(id)}`, signal);
    if (image.description) images.set(id, image);
    return image;
}

/**
 * Repeats an update while the page is visible.
 * `interval` returns the milliseconds until the next one. Returns a function that updates at once.
 */
export function poll(signal, interval, update, onError) {
    let timer;
    let isBusy = false;
    let isDue = false;

    async function run() {
        clearTimeout(timer);
        isDue = true;
        if (isBusy) return;
        isBusy = true;
        while (isDue && !signal.aborted) {
            isDue = false;
            try {
                await update();
                if (!signal.aborted) onError(null);
            } catch (error) {
                if (signal.aborted) return;
                onError(error);
            }
        }
        isBusy = false;
        if (!signal.aborted && !document.hidden) timer = setTimeout(run, interval());
    }

    signal.addEventListener("abort", () => clearTimeout(timer));
    document.addEventListener("visibilitychange", () => !document.hidden && run(), { signal });
    run();
    return run;
}

/**
 * Follows the events of a run until it has finished. The browser's own reader for events cannot send a token.
 * `onEvent` receives the name and the data of each event.
 */
export async function followRun(id, signal, onEvent) {
    let lastId = null;
    let pause = 1000;
    while (!signal.aborted) {
        try {
            const headers = { Accept: "text/event-stream", ...(lastId !== null && { "Last-Event-ID": lastId }) };
            const response = await send("GET", `/runs/${id}/events`, { signal, headers });
            if (response.status === 204) return;
            for await (const event of readEvents(response.body)) {
                lastId = event.id ?? lastId;
                pause = 1000;
                const data = JSON.parse(event.data);
                onEvent(event.name, data);
                if (event.name === "status" && ["completed", "canceled", "failed"].includes(data.status)) return;
            }
        } catch (error) {
            if (signal.aborted || error.status === 401 || error.status === 404) return;
        }
        await new Promise((resolve) => setTimeout(resolve, pause));
        pause = Math.min(pause * 2, 15_000);
    }
}

async function* readEvents(body) {
    const reader = body.pipeThrough(new TextDecoderStream()).getReader();
    let rest = "";
    let event = { name: "message", id: null, data: [] };
    try {
        while (true) {
            const { value, done } = await reader.read();
            if (done) return;
            const lines = (rest + value).split("\n");
            rest = lines.pop();
            for (const line of lines.map((text) => text.replace(/\r$/, ""))) {
                if (line === "") {
                    if (event.data.length > 0) yield { ...event, data: event.data.join("\n") };
                    event = { name: "message", id: null, data: [] };
                    continue;
                }
                const [, field, text] = /^([^:]*):? ?(.*)$/s.exec(line);
                if (field === "event") event.name = text;
                else if (field === "id") event.id = text;
                else if (field === "data") event.data.push(text);
            }
        }
    } finally {
        reader.cancel().catch(() => {});
    }
}
