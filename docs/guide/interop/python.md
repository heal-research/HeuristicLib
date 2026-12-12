# Python interop

HeuristicLib can run inside Python through [pythonnet](https://pythonnet.github.io/). The bridge is under development. There is no HeuristicLib package on PyPI yet, so you must build the .NET assemblies from this repository before importing them.

<ConceptFlow :steps="[['Publish', 'Build the .NET assemblies'], ['Load', 'Start CoreCLR through pythonnet'], ['Call', 'Pass arrays to HeuristicLib']]">

Publishing puts the assemblies on disk. Loading connects one Python process to them. Repeat the load step in each new process.

</ConceptFlow>

## Requirements

- .NET 10 SDK or later
- Python 3.10 or newer
- A local clone of HeuristicLib

Create a virtual environment and install pythonnet:

```console
python -m venv .venv
.venv\Scripts\activate
python -m pip install pythonnet
```

On Linux or macOS, activate the environment with `source .venv/bin/activate`.

Publish the interop project from the repository root:

```console
dotnet publish src/HeuristicLib.PythonInterop --configuration Release
```

The command writes the loadable assemblies to `src/HeuristicLib.PythonInterop/bin/Release/net10.0/publish`.

## Load HeuristicLib

Run this script from the repository root:

```python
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
```

Call `load("coreclr")` before importing `clr`. Add the publish directory to `sys.path` before calling `clr.AddReference`.

### If loading fails

| Where it fails               | What to check                                                                                  |
| ---------------------------- | ---------------------------------------------------------------------------------------------- |
| `from pythonnet import load` | Use the environment where you installed pythonnet.                                             |
| `load("coreclr")`            | Check that the .NET runtime is available and that you load it before importing `clr`.          |
| `clr.AddReference(...)`      | Inspect `publish_dir`. Run from the repository root and check that the published DLL is there. |

Once the symbol list prints, continue in the same process or prepend the setup above to your script.

## Pass Python data to .NET

pythonnet can convert many Python values automatically. Create explicit .NET arrays when a method signature requires them:

```python
from System import Array, Double
from HEAL.HeuristicLib.PythonInterop import InteractiveSymbolicRegression

x = Array[Double]([-2.0, -1.0, 0.0, 1.0, 2.0])
y = Array[Double]([5.0, 2.0, 1.0, 2.0, 5.0])

data = InteractiveSymbolicRegression.CreateRegressionDataFromArrays(x, y)
```

## Change settings by path

Python changes an algorithm's settings by [parameter path](/guide/fundamentals/configurations#settings-by-path), such as `PopulationSize` or `Selector.TournamentSize`. `WithParameterValue` returns a changed copy and converts a Python number to the declared numeric type when nothing is lost:

```python
from HEAL.HeuristicLib.Execution import ParameterPathExtensions

algorithm = InteractiveSymbolicRegression.CreateAlgorithm()
for path, value in {"PopulationSize": 100, "MaximumGenerations": 30}.items():
    algorithm = ParameterPathExtensions.WithParameterValue(algorithm, path, value)

for entry in ParameterPathExtensions.GetParameterValues(algorithm):
    print(entry.Path, entry.Value)
```

Call these methods on `ParameterPathExtensions` with the configuration as the first argument. pythonnet cannot infer a generic type argument, so it calls the form that returns `IConfigurationNode`; pass the result on unchanged.

The interop assembly also contains helpers for symbolic regression callbacks, regression data, experiment results and genealogy analysis. These APIs may change while the Python integration is being developed.

## Run the interactive example

The [interactive symbolic regression demonstrator](https://github.com/heal-research/HeuristicLib/tree/main/python-samples/PythonInteractiveDemonstrator) is the most complete Python example. It uses FastAPI and pythonnet to run HeuristicLib and stream each generation to a browser.

The samples declare their Python dependencies in `python-samples/pyproject.toml`. From the repository root, with [uv](https://docs.astral.sh/uv/):

```console
dotnet publish src/HeuristicLib.PythonInterop --configuration Release
cd python-samples
uv run PythonInteractiveDemonstrator/app.py
```

Open `http://localhost:8765` after the server starts.

The `python-samples/PythonInteroperability` directory contains notebooks for core types, Python callbacks and custom symbolic regression scoring, and `best_so_far_curve.py`, which plots a run's best quality over evaluations. They use the same local publish workflow and environment. The [Python samples readme](https://github.com/heal-research/HeuristicLib/tree/main/python-samples) shows how to run them and how to install the dependencies with pip instead of uv.

## Current limitations

- HeuristicLib cannot be installed with `pip`.
- Python must load assemblies built from a compatible HeuristicLib checkout.
- The interop API is experimental and may change between commits.
- Python callbacks cross the Python and .NET boundary, so callback heavy workloads need measurement.

Use the C# API for packaged applications today. Use Python interop for experiments, notebooks and integration work where building from source is acceptable.
