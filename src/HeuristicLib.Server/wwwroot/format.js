// Turns values of the server into text.

import { serverNow } from "./api.js";

const plain = new Intl.NumberFormat("en", { maximumSignificantDigits: 7 });
const scientific = new Intl.NumberFormat("en", { notation: "scientific", maximumSignificantDigits: 6 });
const compact = new Intl.NumberFormat("en", { notation: "compact", maximumSignificantDigits: 4 });
const clock = new Intl.DateTimeFormat(undefined, { hour: "2-digit", minute: "2-digit", second: "2-digit" });
const day = new Intl.DateTimeFormat(undefined, { day: "numeric", month: "short", hour: "2-digit", minute: "2-digit" });
const full = new Intl.DateTimeFormat(undefined, { dateStyle: "full", timeStyle: "long" });

/** Reads a number. JSON has none for infinity, so the server sends an object such as {"$real": "Infinity"}. */
export function readNumber(value) {
    return typeof value === "object" && value !== null ? Number(value.$real) : value;
}

export function formatNumber(value) {
    if (Number.isNaN(value)) return "not a number";
    if (!Number.isFinite(value)) return value > 0 ? "∞" : "−∞";
    const size = Math.abs(value);
    return (size !== 0 && (size < 1e-4 || size >= 1e12) ? scientific : plain).format(value);
}

/** A short number for an axis. */
export function formatTick(value) {
    const size = Math.abs(value);
    if (size !== 0 && (size < 1e-4 || size >= 1e12)) return scientific.format(value);
    return (size >= 10_000 ? compact : plain).format(value);
}

/** The objective values of the best solution, which are missing until the run has found one. */
export function formatQuality(quality) {
    return quality ? quality.map((value) => formatNumber(readNumber(value))).join(", ") : "–";
}

export function formatCount(count, one, many = `${one}s`) {
    return `${plain.format(count)} ${count === 1 ? one : many}`;
}

export function formatDuration(seconds) {
    if (seconds < 0) seconds = 0;
    if (seconds < 10) return `${seconds.toFixed(1)} s`;
    seconds = Math.round(seconds);
    if (seconds < 60) return `${seconds} s`;
    const [days, hours, minutes] = [
        Math.floor(seconds / 86_400),
        Math.floor(seconds / 3600) % 24,
        Math.floor(seconds / 60) % 60,
    ];
    const parts = [
        [days, "d"],
        [hours, "h"],
        [minutes, "min"],
        [seconds % 60, "s"],
    ];
    const first = parts.findIndex(([count]) => count > 0);
    return parts
        .slice(first, first + 2)
        .filter(([count]) => count > 0)
        .map(([count, unit]) => `${count} ${unit}`)
        .join(" ");
}

export function formatTime(text) {
    const time = new Date(text);
    return (time.toDateString() === new Date().toDateString() ? clock : day).format(time);
}

export const formatFullTime = (text) => full.format(new Date(text));

const secondsBetween = (from, to) => ((to ? new Date(to).getTime() : serverNow()) - new Date(from).getTime()) / 1000;

export const isFinal = (status) => status === "completed" || status === "canceled" || status === "failed";

/** How long a run waited and executed the last time, in seconds. The execution is null while it has not started. */
export function readTimes(run) {
    return {
        waiting: secondsBetween(run.queued, run.started ?? run.finished),
        executing: run.started ? secondsBetween(run.started, run.finished) : null,
    };
}

/** The time that matters most for the status of a run. */
export function describeTime(run) {
    const { waiting, executing } = readTimes(run);
    if (executing !== null) return `${isFinal(run.status) ? "Ran" : "Running for"} ${formatDuration(executing)}`;
    return `${isFinal(run.status) ? "Waited" : "Waiting for"} ${formatDuration(waiting)}`;
}

/** Formats JSON with short lists and objects on one line. */
export function formatJson(value, width = 76, indent = "") {
    const line = formatLine(value);
    if (indent.length + line.length <= width || value === null || typeof value !== "object") return line;
    const inner = `${indent}  `;
    if (Array.isArray(value)) {
        if (value.every((item) => typeof item === "number")) return `[\n${wrap(value, width, inner)}\n${indent}]`;
        return `[\n${value.map((item) => inner + formatJson(item, width, inner)).join(",\n")}\n${indent}]`;
    }
    const members = Object.entries(value).map(
        ([name, item]) => `${inner}${JSON.stringify(name)}: ${formatJson(item, width, inner)}`,
    );
    return `{\n${members.join(",\n")}\n${indent}}`;
}

function formatLine(value) {
    if (Array.isArray(value)) return `[${value.map(formatLine).join(", ")}]`;
    if (value === null || typeof value !== "object") return JSON.stringify(value);
    const members = Object.entries(value).map(([name, item]) => `${JSON.stringify(name)}: ${formatLine(item)}`);
    return members.length === 0 ? "{}" : `{ ${members.join(", ")} }`;
}

// A long list of numbers, such as a permutation, fills whole lines.
function wrap(numbers, width, indent) {
    const lines = [];
    let line = indent;
    for (const [index, number] of numbers.entries()) {
        const text = JSON.stringify(number) + (index < numbers.length - 1 ? ", " : "");
        if (line.length + text.length > width && line !== indent) {
            lines.push(line.trimEnd());
            line = indent;
        }
        line += text;
    }
    return [...lines, line].join("\n");
}
