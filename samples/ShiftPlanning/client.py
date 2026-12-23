"""Plans the shifts of a ward with the approved shift-planning image. Needs only the standard library.

README.md describes how to start the server. Pass its address when it is not the default one.
"""

import json
import sys
import time
import urllib.error
import urllib.request

server = sys.argv[1] if len(sys.argv) > 1 else "http://localhost:5080"


def request(method, path, body=None):
    data = None if body is None else json.dumps(body).encode()
    message = urllib.request.Request(server + path, data, {"Content-Type": "application/json"}, method=method)
    with urllib.request.urlopen(message) as response:
        return json.load(response)


image = next((image for image in request("GET", "/images") if "ward" in image["problems"]), None)
if image is None:
    sys.exit("The server has not approved the shift-planning image.")
problems = request("GET", f"/images/{image['id']}")["description"]["problems"]
ward = next(problem for problem in problems if problem["id"] == "ward")
print("example data:", json.dumps(ward["data"]["example"]))

configuration = {
    "version": 1,
    "root": {
        "type": "GeneticAlgorithm",
        "parameters": {
            "Creator": {"type": "Shifts.RandomPlan"},
            "Crossover": {"type": "Shifts.MixNurses"},
            "Mutator": {"type": "Shifts.ChangeShift"},
            "MaximumGenerations": 1000,
        },
    },
}
data = {"nurses": 12, "days": 7, "demand": {"early": 3, "late": 3, "night": 2}}

try:
    run = request("POST", "/runs", {"image": image["id"], "problem": "ward", "data": data, "configuration": configuration, "seed": 42})
except urllib.error.HTTPError as error:
    sys.exit(f"rejected: {error.read().decode()}")

while run["status"] in ("queued", "running"):
    time.sleep(0.2)
    run = request("GET", f"/runs/{run['id']}")
print("status:", run["status"], run.get("message", ""))

best = request("GET", f"/runs/{run['id']}/results/best-solution")
if best["value"] is not None:
    print("cost:", best["quality"][0])
    for number, shifts in enumerate(best["value"]["nurses"], start=1):
        print(f"nurse {number:>2}:", " ".join(f"{shift:<5}" for shift in shifts))
