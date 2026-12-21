# Run symbolic regression from Python

Fit a formula to Python data and print the best R² for each evaluated batch. Start with the [Python script](#fit-an-expression) or [draw a target curve in the interactive app](#interactive-application).

::: warning Experimental interop
Python interop is under development. HeuristicLib does not have a pip package. Build the .NET projects locally before running this example.
:::

## Prepare the environment

Publish the interop assembly and install pythonnet:

```console
dotnet publish src/HeuristicLib.PythonInterop --configuration Release
python -m venv .venv
.venv\Scripts\activate
python -m pip install pythonnet
```

On Linux or macOS, activate the environment with `source .venv/bin/activate`.

## Fit an expression

Save `fit.py` in the repository root so its relative path reaches the published assemblies.

<ExampleFile name="fit.py">

<<< ../../python-samples/Documentation/fit.py{python}

</ExampleFile>

Run it with:

```console
python fit.py
```

## Check the predictions

The five targets follow `y = x² + 1`. Compare the target and prediction columns before interpreting the tree. A close match on these five inputs tells you how well the expression fits the training points. Test on new inputs to judge how well it generalizes.

`Run` enables [linear scaling](/guide/domains/data-and-machine-learning#linear-scaling) by default. It can score a scaled version of an expression while `FormatTree` and `PredictValues` still use the raw tree. This example sets `useLinearScaling=False` so the printed expression and its predictions correspond to the score.

The callback receives each evaluated batch, before replacement. It returns the objective values unchanged after printing progress. An expression whose predictions are not finite gets an R² of NaN, which HeuristicLib ranks as the worst value. The `r2` helper ranks NaN last as well, because Python's `max` does not. A Python application can use the same callback to store a quality curve or update a plot.

## Interactive application

The repository also contains a FastAPI application that streams each population to a browser:

<video class="example-demo" src="/interactive-symbolic-regression.mp4" poster="/interactive-symbolic-regression.webp" preload="none" muted playsinline controls aria-label="Drawing a curve and fitting it with the interactive symbolic regression demonstrator"></video>

Run the [interactive demonstrator](https://github.com/heal-research/HeuristicLib/tree/main/python-samples/PythonInteractiveDemonstrator) after publishing the interop assembly. With [uv](https://docs.astral.sh/uv/), from the repository root:

```console
cd python-samples
uv run PythonInteractiveDemonstrator/app.py
```

Read [Python interop](/guide/interop/python) for loading rules, available helpers and current limitations.
