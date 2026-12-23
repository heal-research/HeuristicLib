# Python samples

Demonstrations that drive HeuristicLib from Python through pythonnet.

These are not part of `HEAL.HeuristicLib.slnx`, so solution validation does not build or test them. Their own tests in `tests` run every sample. The `Test Python samples` job of the [CI workflow](../.github/workflows/ci.yml) runs those tests on every push and pull request.

C# samples, which do break on an API change, live in [`samples`](../samples).

## Contents

- `PythonInteractiveDemonstrator` — a FastAPI application that runs symbolic regression and streams each generation to a browser. See [its readme](PythonInteractiveDemonstrator/README.md).
- `PythonInteroperability`:
  - `example.ipynb` creates real vectors and evaluates a traveling salesperson tour through the helpers in `HeuristicLib.py`.
  - `PythonInterOptEquationScoring.ipynb` scores each expression tree with a Python callback.
  - `ExtendedSymbolicRegressionProblem.ipynb` scores each evaluated population with a Python callback.
  - `best_so_far_curve.py` plots a run's best quality over evaluations with matplotlib.
- `Documentation` — the Python code that the [Python interop guide](../docs/guide/interop/python.md) and the [Python symbolic regression example](../docs/examples/python-symbolic-regression.md) import. Run these scripts from the repository root, for example with `uv run --project python-samples python-samples/Documentation/fit.py`.
- `tests` — pytest tests that run every sample.

The two scoring notebooks fit `192_vineyard.tsv`.

## Run the samples

All samples need the interop assembly published locally first; see [the Python interop guide](../docs/guide/interop/python.md). From the repository root:

```console
dotnet publish src/HeuristicLib.PythonInterop --configuration Release
```

`pyproject.toml` declares the Python dependencies of all samples, and `uv.lock` pins versions known to work. With [uv](https://docs.astral.sh/uv/), create the environment in `python-samples/.venv` and run a sample from this directory:

```console
cd python-samples
uv sync
uv run PythonInteractiveDemonstrator/app.py
uv run PythonInteroperability/best_so_far_curve.py
```

The `PythonInteroperability` devcontainer runs `uv sync` when it is created.

Without uv, use pip 25.1 or later, which installs dependency groups. The `demonstrator` group covers the demonstrator, and the `notebooks` group covers the notebooks and `best_so_far_curve.py`:

```console
cd python-samples
python -m venv .venv
.venv\Scripts\activate
python -m pip install --upgrade pip
python -m pip install --group demonstrator --group notebooks
```

On Linux or macOS, activate the environment with `source .venv/bin/activate`. pip resolves the latest matching versions instead of the locked ones.

Run the notebooks in VS Code or another Jupyter client with the `python-samples/.venv` kernel and the working directory set to `python-samples/PythonInteroperability`, because they load the assemblies and the data set by relative paths. In your own notebook, call `clr.setPreload(False)` before the first import from `HEAL.HeuristicLib`, as the sample notebooks do.

After changing dependencies in `pyproject.toml`, run `uv lock` and commit `uv.lock`.

## Run the tests

After publishing the interop assembly, run the tests from this directory. Publish again after changing C# code, because the tests load the published assemblies:

```console
uv run pytest
```

The tests run each notebook in memory, so the committed notebooks keep their outputs. They run each script in its own process from the repository root, and they test the demonstrator through FastAPI's test client. With pip, install the `test` group.
