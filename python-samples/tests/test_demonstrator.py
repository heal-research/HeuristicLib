import json
import math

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


@pytest.mark.parametrize("path", ["/", "/static/app.js", "/static/styles.css"])
def test_page_and_static_files_load(path):
    with TestClient(demonstrator.app) as client:
        response = client.get(path)

    assert response.status_code == 200


def test_fit_streams_each_generation_as_strict_json_before_the_result():
    with TestClient(demonstrator.app) as client, client.websocket_connect("/ws") as websocket:
        websocket.send_json(FIT)
        messages = [parse_strict_json(websocket.receive_text())]
        while messages[-1]["type"] not in ("result", "error"):
            messages.append(parse_strict_json(websocket.receive_text()))

    assert messages[-1]["type"] == "result", messages[-1]
    assert [message["type"] for message in messages[:-1]] == ["generation"] * GENERATIONS
