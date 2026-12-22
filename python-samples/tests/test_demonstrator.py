import json
import math
import re

import pytest
from fastapi.testclient import TestClient

import app as demonstrator

GENERATIONS = 5
FIT = {
    "type": "fit",
    "points": [[x / 10, (x / 10) ** 2 + 1] for x in range(-20, 21)],
    "params": {"population_size": 20, "generations": GENERATIONS, "seed": 42},
}


def parse_strict_json(text):
    """Parse a message as the browser's JSON.parse does, which rejects NaN and infinities."""

    def reject(constant):
        raise ValueError(f"{constant} is not valid JSON")

    return json.loads(text, parse_constant=reject)


def test_curve_replaces_non_finite_values_with_none():
    curve = demonstrator._curve([0.0, 1.0, 2.0, 3.0], [1.5, math.nan, math.inf, -math.inf])

    assert curve == [[0.0, 1.5], [1.0, None], [2.0, None], [3.0, None]]


def test_page_and_the_static_files_it_references_load():
    with TestClient(demonstrator.app) as client:
        page = client.get("/")
        assets = re.findall(r'(?:href|src)="(/static/[^"]+)"', page.text)
        statuses = {asset: client.get(asset).status_code for asset in assets}

    assert page.status_code == 200
    assert assets
    assert statuses == dict.fromkeys(assets, 200)


def test_page_is_served_with_its_own_characters():
    with TestClient(demonstrator.app) as client:
        page = client.get("/")

    assert "<title>Symbolic Regression – Draw to Fit (HeuristicLib)</title>" in page.text


# Constants show at most four decimals, and those below one at most four significant digits, so none becomes zero.
@pytest.mark.parametrize(
    ("expression", "latex"),
    [
        ("0.00004 * x ^ 4", r"4.0 \cdot 10^{-5} x^{4}"),
        ("Log(0.00001 * x)", r"\log{\left(1.0 \cdot 10^{-5} x \right)}"),
        ("0.0123456 * x", "0.01235 x"),
        ("12.345678 * x", "12.3457 x"),
        ("2.71828 * x", "2.7183 x"),
        ("-1.5 * x", "- 1.5 x"),
        ("2 * 'x' + 3", "2 x + 3"),
        # A constant that rounds to one must not cancel against an exact one.
        ("Log(0.99996 * x) / Log(x)", r"\frac{\log{\left(1.0 x \right)}}{\log{\left(x \right)}}"),
        ("(x + 0.99999) / (x + 1)", r"\frac{x + 1.0}{x + 1}"),
        # Neither must two constants that round to the same value.
        ("(x + 1.00001) / (x + 1.00002)", r"\frac{x + 1.0}{x + 1.0}"),
        ("Log(x + 1.00001) - Log(x + 1.00002)", r"\log{\left(x + 1.0 \right)} - \log{\left(x + 1.0 \right)}"),
        # A function of a constant is computed from the full value: ln 2.123456789 is 0.75305, and ln 2.1235 is 0.75307.
        ("Log(2.123456789) * x", "0.753 x"),
    ],
)
def test_latex_keeps_every_constant(expression, latex):
    assert demonstrator._expr_to_latex(expression) == latex


def test_fit_streams_each_generation_as_strict_json_before_the_result():
    with TestClient(demonstrator.app) as client, client.websocket_connect("/ws") as websocket:
        websocket.send_json(FIT)
        messages = [parse_strict_json(websocket.receive_text())]
        while messages[-1]["type"] not in ("result", "error"):
            messages.append(parse_strict_json(websocket.receive_text()))

    *generations, result = messages
    assert result["type"] == "result", result
    assert [(message["type"], message["gen"], message["totalGens"]) for message in generations] == [
        ("generation", generation, GENERATIONS) for generation in range(1, GENERATIONS + 1)
    ]
    assert all(message["bestCurve"] for message in generations)
    assert result["expression"]
    assert result["curve"]


# The settings panel offers zero for these settings.
def test_fit_accepts_the_settings_that_can_be_zero():
    zeros = {"mutation_rate": 0, "elites": 0, "parameter_optimization_iterations": 0}
    fit = {**FIT, "params": {**FIT["params"], **zeros}}

    with TestClient(demonstrator.app) as client, client.websocket_connect("/ws") as websocket:
        websocket.send_json(fit)
        message = parse_strict_json(websocket.receive_text())
        while message["type"] not in ("result", "error"):
            message = parse_strict_json(websocket.receive_text())

    assert message["type"] == "result", message
