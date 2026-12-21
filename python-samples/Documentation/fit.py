import math
from pathlib import Path
import sys

from pythonnet import load

load("coreclr")

import clr

publish_dir = Path(
    "src/HeuristicLib.PythonInterop/bin/Release/net10.0/publish"
).resolve()
sys.path.append(str(publish_dir))
clr.AddReference("HEAL.HeuristicLib.PythonInterop")

from System import Array, Double, Func
from HEAL.HeuristicLib.Encodings.SymbolicExpressions import ExpressionTree
from HEAL.HeuristicLib.Execution import ParameterPathExtensions
from HEAL.HeuristicLib.Objectives import ObjectiveVector
from HEAL.HeuristicLib.PythonInterop import InteractiveSymbolicRegression

x = Array[Double]([-2.0, -1.0, 0.0, 1.0, 2.0])
y = Array[Double]([5.0, 2.0, 1.0, 2.0, 5.0])

algorithm = InteractiveSymbolicRegression.CreateAlgorithm()
settings = {"PopulationSize": 100, "MaximumGenerations": 30, "Selector.TournamentSize": 3}
for path, value in settings.items():
    algorithm = ParameterPathExtensions.WithParameterValue(algorithm, path, value)


def r2(objective):
    value = float(objective[0])
    return value if not math.isnan(value) else -math.inf


def observe_population(trees, objectives):
    best_r2 = max(r2(objective) for objective in objectives)
    print(f"best R²: {best_r2:.4f}")

    return Array[Array[Double]](
        [Array[Double]([float(objective[0])]) for objective in objectives]
    )


callback = Func[
    Array[ExpressionTree],
    Array[ObjectiveVector],
    Array[Array[Double]],
](observe_population)

population = InteractiveSymbolicRegression.Run(
    x,
    y,
    callback,
    algorithm,
    treeLength=20,
    treeDepth=8,
    useLinearScaling=False,
    seed=42,
)

best = max(
    population.EvaluatedCandidates,
    key=lambda candidate: r2(candidate.ObjectiveVector),
)

expression = InteractiveSymbolicRegression.FormatTree(best.Candidate)
print(f"model: {expression}")
print(f"R²: {float(best.ObjectiveVector[0]):.4f}")

predictions = InteractiveSymbolicRegression.PredictValues(best.Candidate, x)
print("    x  target  prediction")
for value, target, prediction in zip(x, y, predictions):
    print(f"{value:5.1f}  {target:6.2f}  {prediction:10.4f}")
