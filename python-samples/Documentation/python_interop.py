"""Code of the Python interop guide, docs/guide/interop/python.md. Run it from the repository root."""

# region load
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

from HEAL.HeuristicLib.PythonInterop import InteractiveSymbolicRegression

symbols = list(InteractiveSymbolicRegression.GetAvailableSymbols())
print(symbols)
# endregion

# region pass-data
from System import Array, Double
from HEAL.HeuristicLib.PythonInterop import InteractiveSymbolicRegression

x = Array[Double]([-2.0, -1.0, 0.0, 1.0, 2.0])
y = Array[Double]([5.0, 2.0, 1.0, 2.0, 5.0])

data = InteractiveSymbolicRegression.CreateRegressionDataFromArrays(x, y)
# endregion

# region settings-by-path
from HEAL.HeuristicLib.Execution import ParameterPathExtensions

algorithm = InteractiveSymbolicRegression.CreateAlgorithm()
for path, value in {"PopulationSize": 100, "MaximumGenerations": 30}.items():
    algorithm = ParameterPathExtensions.WithParameterValue(algorithm, path, value)

for entry in ParameterPathExtensions.GetParameterValues(algorithm):
    print(entry.Path, entry.Value)
# endregion
