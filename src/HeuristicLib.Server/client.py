"""Compares mutation strengths on a test function with a batch of runs. Needs only the standard library.

Start the server with the image `standard-problems`, as README.md describes, and then:

    python src/HeuristicLib.Server/client.py [http://localhost:5080] [--token TOKEN]

When the server has an OpenID Connect provider, the script shows a link to sign in there.
"""

import argparse
import csv
import json
import statistics
import time
import urllib.error
import urllib.parse
import urllib.request

options = argparse.ArgumentParser()
options.add_argument("server", nargs="?", default="http://localhost:5080")
options.add_argument("--token")
options.add_argument("--repetitions", type=int, default=5)
options = options.parse_args()


def request(method, path, body=None, token=None):
    headers = {"Content-Type": "application/json"} | ({"Authorization": f"Bearer {token}"} if token else {})
    data = None if body is None else json.dumps(body).encode()
    with urllib.request.urlopen(urllib.request.Request(options.server + path, data, headers, method=method)) as response:
        content = response.read().decode()
        return json.loads(content) if response.headers.get_content_type() == "application/json" else content


def post_form(address, **fields):
    try:
        with urllib.request.urlopen(address, urllib.parse.urlencode(fields).encode()) as response:
            return json.load(response)
    except urllib.error.HTTPError as error:
        return json.load(error)


def sign_in(access):
    """Asks the user to sign in with a browser on any computer, and returns a function that gives a valid token."""
    with urllib.request.urlopen(access["authority"] + "/.well-known/openid-configuration") as response:
        provider = json.load(response)
    client = {"client_id": access["deviceClientId"]}
    device = post_form(provider["device_authorization_endpoint"], **client)
    print("Sign in here:", device.get("verification_uri_complete") or f"{device['verification_uri']} with the code {device['user_code']}")
    answer = {}
    while "access_token" not in answer:
        time.sleep(device.get("interval", 5))
        grant = "urn:ietf:params:oauth:grant-type:device_code"
        answer = post_form(provider["token_endpoint"], grant_type=grant, device_code=device["device_code"], **client)
        if answer.get("error") not in (None, "authorization_pending", "slow_down"):
            raise SystemExit(f"The sign-in failed: {answer['error']}")
    end = time.monotonic() + answer["expires_in"]

    def token():
        nonlocal answer, end
        if time.monotonic() > end - 30:
            answer = post_form(provider["token_endpoint"], grant_type="refresh_token", refresh_token=answer["refresh_token"], **client)
            end = time.monotonic() + answer["expires_in"]
        return answer["access_token"]

    return token


def create_run(image, strength, seed):
    return {
        "image": image,
        "problem": "test-function",
        "data": {"function": "rastrigin", "dimension": 10},
        "configuration": {
            "version": 1,
            "root": {
                "type": "GeneticAlgorithm",
                "parameters": {
                    "Creator": {"type": "RealVector.UniformDistributedCreator"},
                    "Crossover": {"type": "RealVector.DiscreteCrossover"},
                    "Mutator": {"type": "RealVector.GaussianMutator", "parameters": {"Positions": 1, "MutationStrength": strength}},
                    "PopulationSize": 100,
                    "MaximumGenerations": 500,
                },
            },
        },
        "seed": seed,
        "labels": {"strength": str(strength)},
    }


access = request("GET", "/access")
get_token = sign_in(access) if access.get("deviceClientId") and not options.token else lambda: options.token


def find_image():
    """Finds the image with the test functions. A server that has just started still asks its images what they can run."""
    end = time.monotonic() + 15
    while True:
        images = [image for image in request("GET", "/images", token=get_token()) if "test-function" in image["problems"]]
        if images:
            return images[0]
        if time.monotonic() > end:
            raise SystemExit("The server has no image with the test functions.")
        time.sleep(1)


image = find_image()

runs = [create_run(image["id"], strength, seed) for strength in (0.03, 0.1, 0.3, 1.0) for seed in range(options.repetitions)]
try:
    batch = request("POST", "/batches", {"name": "Mutation strength", "runs": runs}, get_token())
except urllib.error.HTTPError as error:
    raise SystemExit(f"rejected: {error.read().decode()}")
print(f"{options.server}/#/batches/{batch['id']}")

while batch["runs"]["queued"] + batch["runs"]["running"] > 0:
    time.sleep(1)
    batch = request("GET", f"/batches/{batch['id']}", token=get_token())
    print("  ".join(f"{status} {count}" for status, count in batch["runs"].items() if count))

# The same file opens in pandas or Excel.
table = list(csv.DictReader(request("GET", f"/batches/{batch['id']}/runs.csv", token=get_token()).splitlines()))
for strength in dict.fromkeys(row["strength"] for row in table):
    qualities = [float(row["quality"]) for row in table if row["strength"] == strength and row["quality"]]
    if qualities:
        print(f"strength {strength:>4}: median {statistics.median(qualities):.4f} of {len(qualities)} runs")
