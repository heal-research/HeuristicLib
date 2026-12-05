import data from "../figure-data/multi-objective.json";

// Multiobjective, "Track progress toward the front": the hypervolume of the designs found so far, by generation.
export default {
    data: { x: data.generations, series: { hyperVolume: data.hyperVolume } },
    series: [{ key: "hyperVolume", label: "Hypervolume" }],
    label: "Hypervolume of the nondominated designs found so far, in millions, for each generation of seed 5. It rises fast in the first generations and then flattens.",
    xTitle: "generation",
    yTitle: "hypervolume, millions",
    xTicks: [1, 50, 100, 150, 200],
    yTicks: [13.6, 13.8, 14.0, 14.2, 14.4],
    yDomain: [13.6, 14.4] as [number, number],
    digits: 3,
    tableEvery: 10,
};
