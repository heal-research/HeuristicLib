# Python interop

HeuristicLib can run inside Python through [pythonnet](https://pythonnet.github.io/). The bridge is under development. There is no HeuristicLib package on PyPI yet, so you must build the .NET assemblies from this repository before importing them.

<ConceptFlow :steps="[['Publish', 'Build the .NET assemblies'], ['Load', 'Start CoreCLR through pythonnet'], ['Call', 'Pass arrays to HeuristicLib']]">

Publishing puts the assemblies on disk. Loading connects one Python process to them. Repeat the load step in each new process.

</ConceptFlow>

If a .NET application already hosts HLib, a Python client can instead [read descriptions and edit documents](./configuration) using Python's JSON library. The host builds and runs the search.

## Requirements

- .NET 10 SDK or later
- Python 3.12 or newer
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

<<< ../../../python-samples/Documentation/python_interop.py#load{python}

Call `load("coreclr")` before importing `clr`. Add the publish directory to `sys.path` before calling `clr.AddReference`.

In a notebook or the interactive Python prompt, also call `clr.setPreload(False)` before the first import from `HEAL.HeuristicLib`. Otherwise pythonnet loads every type of a namespace on import and stops at a generic type it cannot represent.

### If loading fails

| Where it fails                      | What to check                                                                                                                                        |
| ----------------------------------- | ---------------------------------------------------------------------------------------------------------------------------------------------------- |
| `from pythonnet import load`        | Use the environment where you installed pythonnet.                                                                                                   |
| `load("coreclr")`                   | Check that the .NET runtime is available and that you load it before importing `clr`.                                                                |
| `clr.AddReference(...)`             | Inspect `publish_dir`. Run from the repository root and check that the published DLL is there.                                                       |
| `from HEAL.HeuristicLib import ...` | If a notebook or the interactive prompt reports `Failed to create Python type`, restart it and call `clr.setPreload(False)` before the first import. |

Once the symbol list prints, continue in the same process or prepend the setup above to your script.

## Pass Python data to .NET

pythonnet can convert many Python values automatically. Create explicit .NET arrays when a method signature requires them:

<<< ../../../python-samples/Documentation/python_interop.py#pass-data{python}

## Change settings by path

Python changes an algorithm's settings by [parameter path](/guide/fundamentals/configurations#settings-by-path), such as `PopulationSize` or `Selector.TournamentSize`. `WithParameterValue` returns a changed copy and converts a Python number to the declared numeric type when nothing is lost. For a setting that takes a count or a share, such as `Elites`, a Python `int` is a count and a `float` is a share:

<<< ../../../python-samples/Documentation/python_interop.py#settings-by-path{python}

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
