// Charts as inline SVG.

import { h, s, setText } from "./dom.js";
import { formatNumber, formatTick } from "./format.js";

const LONGEST_LINE = 2000;
const LONGEST_TABLE = 200;
const TICK_HEIGHT = 18;

let nextId = 0;

/** Maps values to pixels. */
function createScale(isLog, [low, high], [start, end]) {
    const convert = isLog ? Math.log10 : (value) => value;
    const [first, last] = [convert(low), convert(high)];
    const scale = (value) => start + ((convert(value) - first) / (last - first)) * (end - start);
    scale.invert = (pixel) => {
        const value = first + ((pixel - start) / (end - start)) * (last - first);
        return isLog ? 10 ** value : value;
    };
    return scale;
}

function findStep(span, count) {
    const rough = span / count;
    const size = 10 ** Math.floor(Math.log10(rough));
    return size * [1, 2, 5, 10].find((factor) => factor * size >= rough * 0.999);
}

/** Chooses round values for an axis, and widens its range to them when asked. */
function createTicks(isLog, low, high, count, widen) {
    if (low === high) {
        if (isLog) [low, high] = [low / 2, high * 2];
        else [low, high] = low === 0 ? [-1, 1] : [low - Math.abs(low) * 0.1, high + Math.abs(high) * 0.1];
    }
    if (isLog) {
        const [first, last] = [Math.floor(Math.log10(low)), Math.ceil(Math.log10(high))];
        const factors = last - first <= 1 ? [1, 2, 5] : (last - first) * 2 <= count + 1 ? [1, 3] : [1];
        const skip = Math.ceil((last - first) / count);
        let ticks = [];
        for (let power = first; power <= last; power += skip)
            ticks.push(...factors.map((factor) => factor * 10 ** power));
        const before = ticks.findLast((tick) => tick <= low) ?? low;
        const after = ticks.find((tick) => tick >= high) ?? high;
        if (widen) [low, high] = [before, after];
        ticks = ticks.filter((tick) => tick >= low * 0.999 && tick <= high * 1.001);
        if (ticks.length >= 2) return { ticks, range: [low, high] };
    }
    const step = findStep(high - low, count);
    if (widen && !isLog) [low, high] = [Math.floor(low / step + 1e-9) * step, Math.ceil(high / step - 1e-9) * step];
    const ticks = [];
    for (let index = Math.ceil(low / step - 1e-9); index * step <= high + step * 1e-9; index++)
        ticks.push(Number((index * step).toPrecision(12)));
    return { ticks, range: [low, high] };
}

/** Whether a value has a place on an axis. An axis cannot be longer than the largest number, which some problems use as a penalty. */
const fits = (isLog) => (value) => Math.abs(value) < 1e300 && (!isLog || value > 0);

/** Finds the smallest and the largest value without a limit on their number. */
function findRange(values) {
    let [low, high] = [Infinity, -Infinity];
    for (const value of values) {
        if (value < low) low = value;
        if (value > high) high = value;
    }
    return [low, high];
}

/** Keeps the first, lowest, highest and last point of each column of pixels, so that the shape stays the same. */
function thinOut(points, width) {
    if (points.length <= LONGEST_LINE) return points;
    const columns = Math.min(Math.ceil(width), LONGEST_LINE / 4);
    const result = [];
    let column = [];
    let current = null;
    const flush = () => {
        if (column.length === 0) return;
        let [low, high] = [0, 0];
        column.forEach((point, index) => {
            if (point[1] < column[low][1]) low = index;
            if (point[1] > column[high][1]) high = index;
        });
        for (const index of [...new Set([0, low, high, column.length - 1])].sort((a, b) => a - b))
            result.push(column[index]);
    };
    for (const point of points) {
        const place = Math.floor((point[0] / width) * columns);
        if (place !== current) {
            flush();
            [column, current] = [[], place];
        }
        column.push(point);
    }
    flush();
    return result;
}

const measure = (text) => text.length * 6.7;

function estimateLabels(ticks) {
    return Math.max(...ticks.map((tick) => measure(formatTick(tick))));
}

/** Removes labels of a horizontal axis that would touch each other. */
function spaceOut(ticks, scale) {
    let end = -Infinity;
    return ticks.filter((tick) => {
        const half = measure(formatTick(tick)) / 2;
        if (scale(tick) - half < end + 10) return false;
        end = scale(tick) + half;
        return true;
    });
}

/** The parts that all charts share: the size, the tooltip and the keys. */
function createFrame(title, keys, { draw, move, step, open }) {
    const id = `chart-${nextId++}`;
    const plot = h("div", { class: "plot", tabindex: 0, role: "img", "aria-describedby": `${id}-keys` });
    const tip = h("div", { class: "tip", hidden: true });
    const spoken = h("div", { class: "hidden", "aria-live": "polite" });
    const note = h("p", { class: "muted small", hidden: true });
    const legend = h("div", { class: "legend", hidden: true });
    const caption = h("p", { class: "chart-caption" });
    const heading = h("h3", null, title);
    const element = h(
        "figure",
        { class: "chart" },
        h("figcaption", null, heading, caption),
        legend,
        h("div", { class: "plot-area" }, plot, tip),
        note,
        h("p", { class: "hidden", id: `${id}-keys` }, keys),
        spoken,
    );

    const frame = {
        element,
        plot,
        heading,
        legend,
        caption,
        width: 0,
        setNote(text) {
            setText(note, text);
            note.hidden = text === "";
        },
        /** Shows a tooltip beside a point. The first line names the point, the others have a value and maybe a color. */
        showTip(x, y, heading, lines, isKey) {
            tip.replaceChildren(
                h("div", { class: "tip-heading" }, heading),
                ...lines.map(({ color, value, name }) =>
                    h(
                        "div",
                        { class: "tip-line" },
                        color && h("span", { class: `key ${color}` }),
                        h("strong", null, value),
                        h("span", null, name),
                    ),
                ),
            );
            tip.hidden = false;
            const left = x + 14 + tip.offsetWidth > frame.width ? Math.max(0, x - 14 - tip.offsetWidth) : x + 14;
            tip.style.left = `${left}px`;
            tip.style.top = `${Math.max(0, y - tip.offsetHeight / 2)}px`;
            if (isKey) setText(spoken, [heading, ...lines.map(({ value, name }) => `${name} ${value}`)].join(", "));
        },
        hideTip() {
            tip.hidden = true;
        },
    };

    const leave = () => {
        frame.hideTip();
        step(null);
    };
    plot.addEventListener("pointermove", (event) => {
        const box = plot.getBoundingClientRect();
        move(event.clientX - box.left, event.clientY - box.top);
    });
    plot.addEventListener("pointerleave", leave);
    plot.addEventListener("blur", leave);
    plot.addEventListener("click", () => open?.());
    plot.addEventListener("keydown", (event) => {
        const steps = {
            ArrowLeft: -1,
            ArrowUp: -1,
            ArrowRight: 1,
            ArrowDown: 1,
            PageUp: -10,
            PageDown: 10,
            Home: -Infinity,
            End: Infinity,
        };
        if (event.key in steps) step(steps[event.key]);
        else if (event.key === "Escape") leave();
        else if (event.key === "Enter" && open) open();
        else return;
        event.preventDefault();
    });
    new ResizeObserver(([entry]) => {
        const width = Math.floor(entry.contentRect.width);
        if (width === frame.width || width === 0) return;
        frame.width = width;
        draw();
    }).observe(plot);
    return frame;
}

/** Moves an index by a number of steps. The first key press starts at the end that it comes from. */
function moveIndex(index, steps, count) {
    if (index === null) return steps > 0 && steps !== Infinity ? 0 : steps === -Infinity ? 0 : count - 1;
    return Math.min(count - 1, Math.max(0, index + steps));
}

const describeObjective = (objective) =>
    objective === "maximize" ? "higher is better" : objective === "minimize" ? "lower is better" : null;

/**
 * A chart of lines that grow with a run.
 * `update` takes the rows, whose first value belongs to the horizontal axis, and one series for each other value.
 */
export function createLineChart(title, { height = 260, address } = {}) {
    let data = null;
    let index = null;
    let view = null;
    const frame = createFrame(title, "Use the arrow keys to read the values.", { draw, move, step });
    const numbers = createNumbers(address);
    // Keeps the page from jumping when the first rows arrive.
    frame.plot.style.minHeight = `${height}px`;
    frame.element.append(numbers.element);

    function draw() {
        if (!data || frame.width === 0) return;
        const { rows, series, logX, logY, xName, until } = data;
        const [fitsX, fitsY] = [fits(logX), fits(logY)];
        const lines = series.map((_, number) =>
            rows.filter((row) => fitsX(row[0]) && fitsY(row[number + 1])).map((row) => [row[0], row[number + 1]]),
        );
        const values = lines.flat();
        const hiddenCount = rows.length * series.length - values.length;
        frame.setNote(
            hiddenCount === 0
                ? ""
                : `${formatNumber(hiddenCount)} ${hiddenCount === 1 ? "value has" : "values have"} no place in the chart, because ${logX || logY ? "a logarithmic axis starts above zero" : `${hiddenCount === 1 ? "it is" : "they are"} too large or not a number`}.`,
        );
        if (values.length === 0) {
            view = null;
            frame.plot.replaceChildren(
                h(
                    "p",
                    { class: "empty" },
                    logX || logY
                        ? "No value fits on these axes. Turn the logarithmic axes off."
                        : "No value has a place in the chart.",
                ),
            );
            return;
        }

        const xRange = findRange(values.map((value) => value[0]));
        const x = createTicks(
            logX,
            xRange[0],
            Math.max(xRange[1], until ?? 0),
            Math.max(2, Math.floor(frame.width / 110)),
            false,
        );
        const y = createTicks(logY, ...findRange(values.map((value) => value[1])), 5, true);
        const ends = series
            .map(({ name }, number) => ({ name, value: lines[number].at(-1)?.[1] }))
            .filter(({ value }) => value !== undefined)
            .map(({ name, value }) => ({ value, text: series.length > 1 ? name : formatTick(value) }));
        const margin = {
            left: Math.ceil(estimateLabels(y.ticks)) + 12,
            right: Math.ceil(Math.max(48, ...ends.map(({ text }) => measure(text)))) + 10,
            top: 10,
            bottom: 38,
        };
        const right = frame.width - margin.right;
        const bottom = height - margin.bottom;
        const scaleX = createScale(logX, x.range, [margin.left, right]);
        const scaleY = createScale(logY, y.range, [bottom, margin.top]);

        const paths = lines.map((line, number) => {
            if (line.length === 0) return null;
            const points = thinOut(
                line.map(([a, b]) => [scaleX(a), scaleY(b)]),
                frame.width,
            );
            const { isStep, color } = series[number];
            const path = points.map(([a, b], place) =>
                place === 0
                    ? `M${a.toFixed(1)} ${b.toFixed(1)}`
                    : isStep
                      ? `H${a.toFixed(1)}V${b.toFixed(1)}`
                      : `L${a.toFixed(1)} ${b.toFixed(1)}`,
            );
            if (isStep) path.push(`H${scaleX(x.range[1]).toFixed(1)}`);
            return s("path", { class: `line ${color}`, d: path.join("") });
        });

        const places = ends.map(({ value }) => scaleY(value));
        const labels = ends
            .filter((_, number) =>
                places.every((place, other) => other === number || Math.abs(place - places[number]) >= 14),
            )
            .map(({ text, value }) =>
                s("text", { class: "end-label", x: right + 6, y: scaleY(value), dy: "0.35em" }, text),
            );

        const marker = s("g", { class: "marker" });
        frame.plot.replaceChildren(
            s(
                "svg",
                { width: frame.width, height, "aria-hidden": "true" },
                drawAxes({ x, y, scaleX, scaleY, margin, right, bottom, xName }),
                // The first series is the most important one, so it lies on top.
                paths.toReversed(),
                labels,
                marker,
            ),
        );
        view = { scaleX, scaleY, marker, margin, bottom };
        if (index !== null) show(false);
    }

    function show(isKey) {
        if (!view) return;
        const { rows, series, xName } = data;
        index = Math.min(index, rows.length - 1);
        const row = rows[index];
        const x = view.scaleX(row[0]);
        const points = series.map((entry, number) => ({ ...entry, value: row[number + 1] }));
        if (!Number.isFinite(x)) return;
        const placed = points.filter(({ value }) => fits(data.logY)(value));
        view.marker.replaceChildren(
            s("line", { x1: x, x2: x, y1: view.margin.top, y2: view.bottom }),
            ...placed.map(({ color, value }) => s("circle", { class: color, cx: x, cy: view.scaleY(value), r: 4.5 })),
        );
        frame.showTip(
            x,
            placed.length > 0 ? view.scaleY(placed[0].value) : view.margin.top,
            `${xName} ${formatNumber(row[0])}`,
            points.map(({ color, value, name }) => ({ color, value: formatNumber(value), name })),
            isKey,
        );
    }

    function move(x) {
        if (!view) return;
        const { rows, series } = data;
        const value = view.scaleX.invert(x);
        // The rows are in the order of the horizontal axis.
        let [low, high] = [0, rows.length - 1];
        while (low < high) {
            const middle = Math.ceil((low + high) / 2);
            if (rows[middle][0] <= value) low = middle;
            else high = middle - 1;
        }
        const isNextCloser =
            !series[0].isStep && low + 1 < rows.length && rows[low + 1][0] - value < value - rows[low][0];
        index = isNextCloser ? low + 1 : low;
        show(false);
    }

    function step(steps) {
        if (steps === null) {
            index = null;
            view?.marker.replaceChildren();
            return;
        }
        if (!view) return;
        index = moveIndex(index, steps, data.rows.length);
        show(true);
    }

    return {
        element: frame.element,
        update(next) {
            data = next;
            const { rows, series, xName, objective } = data;
            const last = rows.at(-1);
            setText(
                frame.caption,
                describeObjective(objective)
                    ? `${describeObjective(objective)[0].toUpperCase()}${describeObjective(objective).slice(1)}`
                    : "",
            );
            frame.plot.setAttribute(
                "aria-label",
                last
                    ? `${title}. ${series.map((entry, number) => `${entry.name} ${formatNumber(last[number + 1])}`).join(", ")} after ${formatNumber(last[0])} ${xName.toLowerCase()}.`
                    : title,
            );
            if (series.length > 1 && !frame.legend.hasChildNodes()) {
                frame.legend.append(
                    ...series.map(({ name, color }) => h("span", null, h("span", { class: `key ${color}` }), name)),
                );
                frame.legend.hidden = false;
            }
            numbers.update([xName, ...series.map(({ name }) => name)], rows);
            draw();
        },
    };
}

function drawAxes({ x, y, scaleX, scaleY, margin, right, bottom, xName }) {
    return s(
        "g",
        { class: "axes" },
        y.ticks
            .map((tick) => [
                s("line", { class: "grid", x1: margin.left, x2: right, y1: scaleY(tick), y2: scaleY(tick) }),
                s(
                    "text",
                    { x: margin.left - 8, y: scaleY(tick), dy: "0.35em", "text-anchor": "end" },
                    formatTick(tick),
                ),
            ])
            .flat(),
        drawHorizontalAxis({ x, scaleX, left: margin.left, right, bottom, xName }),
    );
}

function drawHorizontalAxis({ x, scaleX, left, right, bottom, xName }) {
    return [
        s("line", { class: "base", x1: left, x2: right, y1: bottom, y2: bottom }),
        ...x.ticks.map((tick) =>
            s("line", { class: "base", x1: scaleX(tick), x2: scaleX(tick), y1: bottom, y2: bottom + 4 }),
        ),
        ...spaceOut(x.ticks, scaleX).map((tick) =>
            s("text", { x: scaleX(tick), y: bottom + TICK_HEIGHT, "text-anchor": "middle" }, formatTick(tick)),
        ),
        s("text", { class: "axis-name", x: right, y: bottom + TICK_HEIGHT * 2 - 2, "text-anchor": "end" }, xName),
    ];
}

/** The values of a chart as a table, which is built only while it is open. */
function createNumbers(address) {
    let content = null;
    const table = h("div", { class: "scroll" });
    const note = h("p", { class: "muted small" });
    const element = h(
        "details",
        { class: "numbers", ontoggle: fillTable },
        h("summary", null, "Show the numbers"),
        note,
        table,
    );

    function fillTable() {
        if (!element.open || !content) return;
        const { names, rows } = content;
        const count = Math.min(rows.length, LONGEST_TABLE);
        const shown = Array.from(
            { length: count },
            (_, place) => rows[count === 1 ? 0 : Math.round((place * (rows.length - 1)) / (count - 1))],
        );
        setText(
            note,
            rows.length > count
                ? `${formatNumber(count)} of ${formatNumber(rows.length)} rows. All of them are at ${address}.`
                : "",
        );
        note.hidden = rows.length <= count;
        table.replaceChildren(
            h(
                "table",
                { class: "plain figures" },
                h(
                    "thead",
                    null,
                    h(
                        "tr",
                        null,
                        names.map((name) => h("th", { scope: "col" }, name)),
                    ),
                ),
                h(
                    "tbody",
                    null,
                    shown.map((row) =>
                        h(
                            "tr",
                            null,
                            row.map((value) => h("td", null, formatNumber(value))),
                        ),
                    ),
                ),
            ),
        );
    }

    return {
        element,
        update(names, rows) {
            content = { names, rows };
            fillTable();
        },
    };
}

/** The value between the sorted values at a share of their number. */
export function quantile(sorted, share) {
    const place = (sorted.length - 1) * share;
    const low = Math.floor(place);
    // Two infinities have no difference.
    if (low === place || sorted[low] === sorted[low + 1]) return sorted[low];
    return sorted[low] + (sorted[low + 1] - sorted[low]) * (place - low);
}

/**
 * A chart with one line of dots for each group, its median and the middle half of its values.
 * `update` takes a title and the groups with a name and points, which have a value, a name and an address.
 */
export function createGroupChart() {
    let data = null;
    let index = null;
    let view = null;
    const frame = createFrame("", "Use the arrow keys to go through the runs, and Enter to open one.", {
        draw,
        move,
        step,
        open,
    });

    function draw() {
        if (!data || frame.width === 0) return;
        const { groups, isLog, xName } = data;
        const all = groups.flatMap((group) => group.points);
        const shown = all.filter((point) => fits(isLog)(point.value));
        const hiddenCount = all.length - shown.length;
        frame.setNote(
            hiddenCount === 0
                ? ""
                : `${formatNumber(hiddenCount)} ${hiddenCount === 1 ? "run has" : "runs have"} no place in the chart, because ${isLog ? "a logarithmic axis starts above zero" : "the quality is too large or not a number"}.`,
        );
        if (shown.length === 0) {
            view = null;
            frame.plot.replaceChildren(h("p", { class: "empty" }, "No quality fits on this axis."));
            return;
        }

        const isNarrow = frame.width < 560;
        const rowHeight = isNarrow ? 46 : 32;
        const longest = Math.max(...groups.map((group) => measure(group.name)));
        const left = isNarrow ? 10 : Math.min(Math.ceil(longest) + 16, Math.floor(frame.width * 0.35));
        const right = frame.width - 16;
        const bottom = groups.length * rowHeight + 6;
        const x = createTicks(
            isLog,
            ...findRange(shown.map((point) => point.value)),
            Math.max(2, Math.floor((right - left) / 90)),
            true,
        );
        const scaleX = createScale(isLog, x.range, [left + 6, right - 6]);
        const placed = [];
        const rows = groups.map((group, number) => {
            const top = number * rowHeight;
            const middle = top + (isNarrow ? 31 : rowHeight / 2);
            const points = group.points
                .filter((point) => fits(isLog)(point.value))
                .toSorted((a, b) => a.value - b.value);
            const values = points.map((point) => point.value);
            const dots = placeDots(points, scaleX, middle);
            placed.push(...dots);
            const maximum = isNarrow ? Math.floor(frame.width / 6.7) : Math.floor((left - 12) / 6.7);
            const name = group.name.length > maximum ? `${group.name.slice(0, maximum - 1)}…` : group.name;
            return s(
                "g",
                null,
                s("line", { class: "grid", x1: left, x2: right, y1: middle, y2: middle }),
                s(
                    "text",
                    {
                        x: isNarrow ? left : left - 8,
                        y: isNarrow ? top + 14 : middle,
                        dy: isNarrow ? 0 : "0.35em",
                        "text-anchor": isNarrow ? "start" : "end",
                    },
                    name,
                ),
                values.length > 2 &&
                    s("rect", {
                        class: "middle-half",
                        x: scaleX(quantile(values, 0.25)),
                        y: middle - 10,
                        width: Math.max(1, scaleX(quantile(values, 0.75)) - scaleX(quantile(values, 0.25))),
                        height: 20,
                        rx: 3,
                    }),
                values.length > 0 &&
                    s("line", {
                        class: "median",
                        x1: scaleX(quantile(values, 0.5)),
                        x2: scaleX(quantile(values, 0.5)),
                        y1: middle - 14,
                        y2: middle + 14,
                    }),
                dots.map((dot) => s("circle", { class: "dot", cx: dot.x, cy: dot.y, r: points.length > 60 ? 3 : 4 })),
            );
        });

        const marker = s("g", { class: "marker" });
        frame.plot.replaceChildren(
            s(
                "svg",
                { width: frame.width, height: bottom + 38, "aria-hidden": "true" },
                s(
                    "g",
                    { class: "axes" },
                    x.ticks.map((tick) =>
                        s("line", { class: "grid", x1: scaleX(tick), x2: scaleX(tick), y1: 0, y2: bottom }),
                    ),
                    drawHorizontalAxis({ x, scaleX, left, right, bottom, xName }),
                    rows,
                ),
                marker,
            ),
        );
        view = { placed, marker };
        if (index !== null) show(false);
    }

    function show(isKey) {
        index = Math.min(index, view.placed.length - 1);
        const { x, y, point } = view.placed[index];
        view.marker.replaceChildren(s("circle", { class: "series-best", cx: x, cy: y, r: 6 }));
        frame.showTip(x, y, point.name, [{ value: formatNumber(point.value), name: data.xName.toLowerCase() }], isKey);
    }

    function move(x, y) {
        if (!view) return;
        let closest = 24 ** 2;
        let found = null;
        view.placed.forEach((dot, place) => {
            const distance = (dot.x - x) ** 2 + (dot.y - y) ** 2;
            if (distance < closest) [closest, found] = [distance, place];
        });
        frame.plot.classList.toggle("can-open", found !== null);
        index = found;
        if (found !== null) return show(false);
        view.marker.replaceChildren();
        frame.hideTip();
    }

    function step(steps) {
        if (steps === null) {
            index = null;
            view?.marker.replaceChildren();
            return;
        }
        if (!view) return;
        index = moveIndex(index, steps, view.placed.length);
        show(true);
    }

    function open() {
        if (view && index !== null) location.hash = view.placed[index].point.address;
    }

    return {
        element: frame.element,
        update(next) {
            data = next;
            setText(frame.heading, data.title);
            const objective = describeObjective(data.objective);
            setText(
                frame.caption,
                `Each dot is a run, the line is the median and the bar holds the middle half.${objective ? ` ${objective[0].toUpperCase()}${objective.slice(1)}.` : ""}`,
            );
            frame.plot.setAttribute(
                "aria-label",
                `${data.title}. ${data.groups.length} ${data.groups.length === 1 ? "group" : "groups"}. The table below has the numbers.`,
            );
            draw();
        },
    };
}

// Moves dots that would cover each other a little up and down.
function placeDots(points, scaleX, middle) {
    const levels = [0, -5, 5, -10, 10];
    const ends = levels.map(() => -Infinity);
    return points.map((point, number) => {
        const x = scaleX(point.value);
        const free = ends.findIndex((end) => x - end >= 8);
        const level = free >= 0 ? free : number % levels.length;
        ends[level] = x;
        return { point, x, y: middle + levels[level] };
    });
}
