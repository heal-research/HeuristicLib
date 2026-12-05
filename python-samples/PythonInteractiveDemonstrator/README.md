# SymReg Demonstrator

Interactive symbolic regression demo — draw a curve and get a fitted mathematical expression using **HeuristicLib** Genetic Programming via [pythonnet](https://github.com/pythonnet/pythonnet).

This example is part of the [HeuristicLib](../../README.md) project. It uses the `HEAL.HeuristicLib.PythonInterop` library to run symbolic regression from Python, bridging .NET and Python through pythonnet's CLR hosting.

## Demo

[![Demo](../../docs/public/interactive-symbolic-regression.webp)](../../docs/public/interactive-symbolic-regression.mp4)

Select the picture to watch the recording.

## How It Works

1. The user draws a curve on a fullscreen canvas in the browser.
2. The drawn points are sent to a FastAPI/WebSocket backend (`app.py`).
3. A child process loads the HeuristicLib .NET assemblies via pythonnet and runs Genetic Programming–based symbolic regression (`InteractiveSymbolicRegression.Run`).
4. Each generation's population is streamed back to the frontend for live visualization of candidate expressions. Pause takes effect when the current generation ends.
5. The 20 final solutions with the highest R² are listed with their length and depth for selection.

## Prerequisites

**Easy way** use the available **PythonInteroperability devcontainer**

- uses _.NET 10.0 SDK_, _Python 3.12_ and runs `uv sync` in `python-samples`
- proceed with `dotnet publish src/HeuristicLib.PythonInterop --configuration Release`
- and `uv run --project python-samples python-samples/PythonInteractiveDemonstrator/app.py`

**Manual way**:

- _.NET 10.0 SDK_ or later — required to build the HeuristicLib .NET libraries.
- _Python 3.10+_ and [uv](https://docs.astral.sh/uv/) — `uv` installs the packages that `python-samples/pyproject.toml` declares.

### Build HeuristicLib

Before running the app, publish the `HeuristicLib.PythonInterop` project so pythonnet can load the assemblies:

```bash
dotnet publish src/HeuristicLib.PythonInterop -c Release
```

This produces the assemblies in `src/HeuristicLib.PythonInterop/bin/Release/net10.0/publish/`, which `app.py` references.

### Usage

```bash
cd python-samples
uv run PythonInteractiveDemonstrator/app.py
```

`uv run` creates `python-samples/.venv` from `uv.lock` on first use. To use pip instead, see [the Python samples readme](../README.md#run-the-samples).

Then open `http://localhost:8765` in your browser.

## Credits

A great _Thank You_ to my dear friends and colleagues:

- **Bernhard Werth** ([@BernhardWerth](https://github.com/BernhardWerth)) and **Philipp Fleck** ([@NimZwei](https://github.com/NimZwei)) — for bringing HeuristicLib to life
- **Lukas Kammerer** ([@LukasCamera](https://github.com/LukasCamera)) — for the original C# implementation and concept this app is based on

And credits to:

- **Claude Opus** — for code generation
