"""Checks a running server from the outside: every way in which a run can end, and what a client sees of it.

Needs only the standard library and an approved image of `test/Fixtures/FaultyImage`. Usage:

    python src/HeuristicLib.Server/deploy/check.py http://localhost:5080 [--token TOKEN] [--image NAME]
"""

import argparse
import concurrent.futures
import json
import time
import urllib.error
import urllib.request

options = argparse.ArgumentParser()
options.add_argument("server", nargs="?", default="http://localhost:5080")
options.add_argument("--token")
options.add_argument("--image", default="faulty-image", help="the name of the approved image, or a part of it")
options.add_argument("--memory", type=int, default=256, help="the memory of each run in megabytes")
options.add_argument("--timeout", type=float, default=120)
options = options.parse_args()


def send(method, path, body=None, headers=None):
    headers = {"Content-Type": "application/json", **(headers or {})}
    if options.token:
        headers["Authorization"] = f"Bearer {options.token}"
    data = None if body is None else json.dumps(body).encode()
    return urllib.request.urlopen(urllib.request.Request(options.server + path, data, headers, method=method), timeout=options.timeout)


def request(method, path, body=None):
    with send(method, path, body) as response:
        text = response.read()
        return json.loads(text) if text else None


def status_of(method, path, body=None):
    try:
        with send(method, path, body) as response:
            return response.status
    except urllib.error.HTTPError as error:
        return error.code


def configuration(generations, **parameters):
    return {
        "version": 1,
        "root": {
            "type": "GeneticAlgorithm",
            "parameters": {
                "Creator": {"type": "RealVector.UniformDistributedCreator"},
                "Crossover": {"type": "RealVector.DiscreteCrossover"},
                "Mutator": {"type": "RealVector.GaussianMutator", "parameters": {"Positions": 1, "MutationStrength": 0.1}},
                "PopulationSize": 10,
                "MaximumGenerations": generations,
                **parameters,
            },
        },
    }


def faulty(fault="none", generations=20, at=50, milliseconds=0, seconds=60, **more):
    return {
        "image": image,
        "problem": "faulty",
        "data": {"fault": fault, "atEvaluation": at, "millisecondsPerEvaluation": milliseconds},
        "configuration": configuration(generations),
        "seed": 42,
        "resources": {"cores": 0.5, "memoryMegabytes": options.memory, "maximumSeconds": seconds},
        **more,
    }


def wait(path, condition, what):
    end = time.monotonic() + options.timeout
    while time.monotonic() < end:
        answer = request("GET", path)
        if condition(answer):
            return answer
        time.sleep(0.2)
    raise AssertionError(f"timeout while waiting until {what}: {answer}")


def finish(run):
    return wait(f"/runs/{run['id']}", lambda info: info["status"] in ("completed", "canceled", "failed"), "the run ends")


def follow(run, last=None, stop=lambda event, data: False):
    """Follows a run until its end or until the caller has enough, also when the server restarts in between."""
    received = []
    while not received or not (stop(*received[-1][:2]) or received[-1][1].get("status") in ("completed", "canceled", "failed")):
        received += read_events(run, received[-1][2] if received else last, stop)
    return received


def read_events(run, last, stop):
    """Reads server-sent events until the stream ends or the caller has enough."""
    received = []
    with send("GET", f"/runs/{run['id']}/events", headers={"Last-Event-ID": last} if last else {}) as response:
        fields = {}
        for line in response:
            name, _, value = line.decode().rstrip("\r\n").partition(": ")
            if name:
                fields[name] = value
            elif fields:
                received.append((fields["event"], json.loads(fields["data"]), fields["id"]))
                if stop(*received[-1][:2]):
                    break
                fields = {}
    return received


def table(events, name):
    rows = []
    for event, data, _ in events:
        if event == "rows" and data["result"] == name:
            rows[data["firstRow"]:] = data["rows"]
    return rows


def completes():
    """A run completes, and its events agree with its stored results."""
    run = request("POST", "/runs", faulty())
    events = follow(run)
    info = finish(run)
    assert info["status"] == "completed", info
    results = {result["name"]: result for result in request("GET", f"/runs/{run['id']}/results")}
    assert len(results["population-quality"]["rows"]) == 20
    for name in ("best-quality", "population-quality"):
        assert table(events, name) == results[name]["rows"], name
    assert events[-1][1]["status"] == "completed"
    assert results["best-solution"]["quality"] == info["quality"] == [results["best-quality"]["rows"][-1][1]]
    history = [change["status"] for change in request("GET", f"/runs/{run['id']}/history")]
    assert history == ["queued", "running", "completed"], history


def repeats():
    """The same request gives the same results."""
    first, second = (request("POST", "/runs", faulty()) for _ in range(2))
    finish(first), finish(second)
    assert request("GET", f"/runs/{first['id']}/results") == request("GET", f"/runs/{second['id']}/results")


def rejects():
    """The image reports an invalid configuration."""
    info = finish(request("POST", "/runs", faulty() | {"configuration": configuration(20, Mutator={"type": "Unknown"})}))
    assert info["status"] == "failed" and info["report"]["diagnostics"], info


def fails():
    """An exception in a problem ends the run with its message."""
    info = finish(request("POST", "/runs", faulty("exception")))
    assert info["status"] == "failed" and "on purpose" in info["message"], info


def crashes():
    """A program that ends without a result is not started again."""
    info = finish(request("POST", "/runs", faulty("crash")))
    assert info["status"] == "failed" and "exit code 7" in info["message"] and "on purpose" in info["message"], info
    assert info["attempt"] == 1, info


def exceeds_memory():
    """A program that needs too much memory is stopped with a reason."""
    info = finish(request("POST", "/runs", faulty("memory")))
    assert info["status"] == "failed" and "memory" in info["message"], info
    assert info["attempt"] == 1, info


def exceeds_time():
    """A problem that never returns ends at the time limit of its run."""
    info = finish(request("POST", "/runs", faulty("hang", seconds=3)))
    assert info["status"] == "canceled" and "limit of 3 seconds" in info["message"], info


def cancels():
    """Canceling keeps the results so far, and a restart begins anew."""
    run = request("POST", "/runs", faulty(generations=None, milliseconds=5))
    last = follow(run, stop=lambda event, data: event == "rows")[-1][2]
    assert status_of("POST", f"/runs/{run['id']}/cancel") == 202
    info = finish(run)
    assert info["status"] == "canceled" and info["quality"], info
    assert status_of("POST", f"/runs/{run['id']}/cancel") == 409
    assert status_of("POST", f"/runs/{run['id']}/restart") == 202
    wait(f"/runs/{run['id']}", lambda info: info.get("attempt") == 2 and "quality" in info, "the run starts again")
    events = follow(run, last=last, stop=lambda event, data: event == "rows")
    assert next(data for event, data, _ in events if event == "rows")["firstRow"] == 0, events
    assert status_of("DELETE", f"/runs/{run['id']}") == 204
    assert status_of("GET", f"/runs/{run['id']}") == 404


def reconnects():
    """A client that lost its connection continues after the last event."""
    run = request("POST", "/runs", faulty(generations=60, milliseconds=5))
    events = follow(run, stop=lambda event, data: event == "rows" and data["firstRow"] > 0)
    events += follow(run, last=events[-1][2])
    stored = request("GET", f"/runs/{run['id']}/results/population-quality")["rows"]
    assert table(events, "population-quality") == stored and len(stored) == 60
    with send("GET", f"/runs/{run['id']}/events", headers={"Last-Event-ID": events[-1][2]}) as response:
        assert response.status == 204


def batches():
    """A batch runs as one unit and exports its results as a table."""
    runs = [faulty(labels={"generations": str(generations), "repetition": str(seed)}, generations=generations) | {"seed": seed}
            for generations in (5, 10) for seed in range(5)]
    batch = request("POST", "/batches", {"name": "check", "runs": runs})
    wait(f"/batches/{batch['id']}", lambda info: info["runs"]["completed"] == 10, "the batch is complete")
    with send("GET", f"/batches/{batch['id']}/runs.csv") as response:
        lines = response.read().decode().splitlines()
    assert lines[0] == "run,problem,status,seed,attempt,seconds,quality,generations,repetition", lines[0]
    assert len(lines) == 11 and all(line.split(",")[6] for line in lines[1:]), lines
    assert len(request("GET", f"/runs?batch={batch['id']}&status=completed")) == 10
    assert status_of("DELETE", f"/batches/{batch['id']}") == 204


def refuses():
    """Requests that cannot work are answered at once."""
    assert status_of("POST", "/runs", faulty() | {"image": "unknown"}) == 400
    assert status_of("POST", "/runs", faulty() | {"problem": "unknown"}) == 400
    assert status_of("POST", "/runs", faulty() | {"data": None}) == 400
    assert status_of("POST", "/runs", faulty() | {"resources": {"cores": 10000}}) == 400
    assert status_of("POST", "/runs", {"image": image}) == 400


images = request("GET", "/images")
image = next((found["id"] for found in images if options.image in found["name"] and found["status"] == "ready"), None)
assert image, f"The server has no ready image '{options.image}': {images}"
checks = [completes, repeats, rejects, fails, crashes, exceeds_memory, exceeds_time, cancels, reconnects, batches, refuses]
failed = 0
start = time.monotonic()
with concurrent.futures.ThreadPoolExecutor(len(checks)) as pool:
    for check, future in [(check, pool.submit(check)) for check in checks]:
        try:
            future.result()
            print(f"ok      {check.__doc__}")
        except Exception as exception:
            failed += 1
            print(f"FAILED  {check.__doc__}\n        {type(exception).__name__}: {exception}")
print(f"{len(checks) - failed} of {len(checks)} checks passed in {time.monotonic() - start:.1f} seconds")
raise SystemExit(failed > 0)
