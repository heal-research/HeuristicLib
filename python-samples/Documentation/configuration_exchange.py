"""Code of the external applications guide, docs/guide/interop/configuration.md. Run it from the repository root.

The host and the client share this process and pass JSON strings to each other. An application sends the same
strings over a transport of its own choice, such as HTTP.
"""

# region host
from pathlib import Path
import json
import sys

from pythonnet import load

load("coreclr")

import clr

publish_dir = Path(
    "src/HeuristicLib.PythonInterop/bin/Release/net10.0/publish"
).resolve()
sys.path.append(str(publish_dir))

library = clr.AddReference("HEAL.HeuristicLib")

from HEAL.HeuristicLib.Algorithms import IAlgorithm, PopulationState
from HEAL.HeuristicLib.Configuration import ConfigurationCatalog, ConfigurationJson
from HEAL.HeuristicLib.Encodings.RealVectors import (
    BoundedRealVectorSearchSpace,
    RealVector,
)
from HEAL.HeuristicLib.Execution import ExecutionSignature
from HEAL.HeuristicLib.Problems.TestFunctions import TestFunctionProblem

catalog = ConfigurationCatalog.Discover(library)
search_type = clr.GetClrType(IAlgorithm[RealVector, PopulationState[RealVector]])
execution = ExecutionSignature.For[
    BoundedRealVectorSearchSpace, TestFunctionProblem, PopulationState[RealVector]
]()


def describe(identifier):
    return catalog.Describe(identifier).ToJson()


def choices(draft, path):
    document = ConfigurationJson.Read(draft)
    matches = catalog.FindCompatible(document, path, search_type, execution)
    return json.dumps(
        [
            {
                "id": m.Description.Id,
                "compatibility": str(m.Compatibility),
                "reason": m.Reason,
            }
            for m in matches
        ]
    )


def check(draft):
    report = catalog.CheckBuild(ConfigurationJson.Read(draft), search_type)
    return json.dumps(
        [{"path": d.Path, "message": d.Message} for d in report.Diagnostics]
    )
# endregion

# region client-describe
import json

algorithm = json.loads(describe("GeneticAlgorithm"))
slots = [
    p["key"]
    for p in algorithm["parameters"]
    if p["required"] and p["participation"] == "child"
]
print("Slots to fill:", slots)
# endregion

# region client-choose
selection = {
    "Creator": "RealVector.UniformDistributedCreator",
    "Crossover": "RealVector.DiscreteCrossover",
    "Mutator": "RealVector.GaussianMutator",
}

draft = {"version": 1, "root": {"type": algorithm["id"], "parameters": {}}}
offered = {}
for slot in slots:
    answer = json.loads(choices(json.dumps(draft), slot))
    offered[slot] = [o["id"] for o in answer if o["compatibility"] != "Incompatible"]
    print(f"{slot}: {offered[slot]}")
    # A user interface would let the user pick one of the offered entries.
    draft["root"]["parameters"][slot] = {"type": selection[slot]}
# endregion

assert all(selection[slot] in offered[slot] for slot in slots)
assert {o["compatibility"] for o in answer} <= {"Compatible", "Conditional", "Incompatible"}

# region client-submit
mutator = json.loads(describe(selection["Mutator"]))
for p in mutator["parameters"]:
    if p["required"]:
        print(p["key"], p["shape"])

print("Feedback:", json.loads(check(json.dumps(draft))))

draft["root"]["parameters"]["Mutator"]["parameters"] = {
    "Positions": 1,
    "MutationStrength": 0.1,
}
draft["root"]["parameters"]["MaximumGenerations"] = 200
feedback = json.loads(check(json.dumps(draft)))
print("Feedback:", feedback)
# endregion

assert feedback == []
