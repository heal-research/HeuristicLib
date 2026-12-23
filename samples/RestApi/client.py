"""Configures a search, starts it on the REST sample and follows its progress. Needs only the standard library.

Start the server first with `dotnet run --project samples/RestApi`. Pass its address when it is not the default one.
"""

import json
import sys
import urllib.error
import urllib.request

server = sys.argv[1] if len(sys.argv) > 1 else "http://localhost:5080"


def request(method, path, body=None):
    data = None if body is None else json.dumps(body).encode()
    message = urllib.request.Request(server + path, data, {"Content-Type": "application/json"}, method=method)
    with urllib.request.urlopen(message) as response:
        return json.load(response)


def events(path):
    """Yields the name and the data of each server-sent event until the server ends the stream."""
    with urllib.request.urlopen(server + path) as response:
        fields = {}
        for line in response:
            name, _, value = line.decode().rstrip("\r\n").partition(": ")
            if name:
                fields[name] = value
            elif fields:
                yield fields["event"], json.loads(fields["data"])
                fields = {}


configuration = {
    "version": 1,
    "root": {
        "type": "GeneticAlgorithm",
        "parameters": {
            "Creator": {"type": "RealVector.UniformDistributedCreator"},
            "Crossover": {"type": "RealVector.DiscreteCrossover"},
            "PopulationSize": 1000,
            "MaximumGenerations": 5000,
        },
    },
}

# The draft has no mutator yet, so ask which components fit and what the check misses.
offers = request("POST", "/configurations/compatible", {"configuration": configuration, "path": "Mutator"})
print("mutators:", [match["id"] for match in offers["matches"] if match["compatibility"] != "incompatible"])
report = request("POST", "/configurations/check", configuration)
print("missing:", [diagnostic["path"] for diagnostic in report["diagnostics"]])

configuration["root"]["parameters"]["Mutator"] = {
    "type": "RealVector.GaussianMutator",
    "parameters": {"Positions": 1, "MutationStrength": 0.1},
}

try:
    run = request("POST", "/runs", {"problem": "rastrigin", "configuration": configuration, "seed": 42})
except urllib.error.HTTPError as error:
    sys.exit(f"rejected: {error.read().decode()}")

for event, data in events(f"/runs/{run['id']}/events"):
    if event == "status":
        print("status:", data["status"], data.get("message", ""))
    elif data["result"] == "best-quality":
        evaluations, quality = data["rows"][-1]
        print(f"{evaluations:>8} evaluations, best quality {quality:.4f}")

best = request("GET", f"/runs/{run['id']}/results/best-solution")
print("best solution:", [round(value, 3) for value in best["value"]])
