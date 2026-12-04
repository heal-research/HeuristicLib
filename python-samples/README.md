# Python samples

Demonstrations that drive HeuristicLib from Python through pythonnet.

These are not part of `HEAL.HeuristicLib.slnx`, so solution validation does not build or test them or catch breakage when the C# API changes. They are checked by running them. Treat a change to the .NET surface as a reason to run them by hand.

C# samples, which do break on an API change, live in [`samples`](../samples).

## Contents

- `PythonInteractiveDemonstrator` — a FastAPI application that runs symbolic regression and streams each generation to a browser. See [its readme](PythonInteractiveDemonstrator/README.md).
- `PythonInteroperability`:
  - `example.ipynb` creates real vectors and evaluates a traveling salesperson tour through the helpers in `HeuristicLib.py`.
  - `PythonInterOptEquationScoring.ipynb` scores each expression tree with a Python callback.
  - `ExtendedSymbolicRegressionProblem.ipynb` scores each evaluated population with a Python callback.
  - `best_so_far_curve.py` plots a run's best quality over evaluations with matplotlib.

The two scoring notebooks fit `192_vineyard.tsv`.

## Run the samples

All samples need the interop assembly published locally first; see [the Python interop guide](../docs/guide/interop/python.md). From the repository root:

```console
dotnet publish src/HeuristicLib.PythonInterop --configuration Release
python -m venv .venv
.venv\Scripts\activate
python -m pip install -r .devcontainer/PythonInteroperability/requirements.txt
```

On Linux or macOS, activate the environment with `source .venv/bin/activate`. The requirements cover the notebooks, `best_so_far_curve.py` and the demonstrator. The `PythonInteroperability` devcontainer installs the same file.

Run the notebooks in VS Code or another Jupyter client with the working directory set to `python-samples/PythonInteroperability`, because they load the assemblies and the data set by relative paths. `best_so_far_curve.py` runs from any directory:

```console
python python-samples/PythonInteroperability/best_so_far_curve.py
```
