# /// script
# requires-python = ">=3.12"
# dependencies = ["coco-experiment==2.8.4"]
# ///
"""Writes the BBOB reference data of BBoBReferenceTests from COCO's own implementation.

Run with `uv run generate.py`. Both files are written next to this script:

- points.tsv: dimension, then the coordinates of one evaluation point.
- values.tsv: function, dimension, instance, f(xopt), f(xopt + 0.01) with 0.01 added to every coordinate, the value at
  each point of that dimension in the order of points.tsv, then the coordinates of xopt.
"""

import random
from pathlib import Path

from cocoex import BareProblem

FUNCTIONS = range(1, 25)
DIMENSIONS = (2, 3, 5, 10, 20, 40)
INSTANCES = range(1, 16)


def create_points(rng, dimension):
    """One point near the origin, one in the domain [-5, 5], and one outside it to reach the penalties."""
    near = [rng.uniform(-1, 1) for _ in range(dimension)]
    inside = [rng.uniform(-5, 5) for _ in range(dimension)]
    outside = [(-1) ** i * rng.uniform(5, 8) for i in range(dimension)]
    return [[round(x, 3) for x in point] for point in (near, inside, outside)]


def write(name, rows):
    lines = ("\t".join(map(str, row)) + "\n" for row in rows)
    with open(Path(__file__).with_name(name), "w", encoding="utf-8", newline="\n") as file:
        file.writelines(lines)


def main():
    rng = random.Random(73)
    points = {dimension: create_points(rng, dimension) for dimension in DIMENSIONS}
    write("points.tsv", ([dimension, *point] for dimension in DIMENSIONS for point in points[dimension]))

    values = []
    for function in FUNCTIONS:
        for dimension in DIMENSIONS:
            for instance in INSTANCES:
                problem = BareProblem("bbob", function, dimension, instance)
                xopt = problem.best_parameter().tolist()
                near_xopt = [x + 0.01 for x in xopt]
                evaluated = [float(problem(x)) for x in (xopt, near_xopt, *points[dimension])]
                values.append([function, dimension, instance, *evaluated, *xopt])
    write("values.tsv", values)


if __name__ == "__main__":
    main()
