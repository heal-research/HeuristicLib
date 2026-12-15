# HeuristicLib.PythonInterop

Run [HeuristicLib](https://www.nuget.org/packages/HEAL.HeuristicLib) inside Python with [pythonnet](https://pythonnet.github.io/). Pass training data to .NET, inspect each population in Python and read the fitted expression.

> [!WARNING]
> HeuristicLib is in alpha, and the Python integration is still under development. Its APIs can change between prereleases. Pin the package version when repeatable builds matter.

## What it adds

- Interactive symbolic regression, including callbacks that score equations in Python.
- Conversion of Python arrays into regression data.
- Configurable experiment runs for symbolic regression, traveling salesperson and test function problems.
- Genealogy and correlation analysis runs that return results Python code can read.

The package references `HEAL.HeuristicLib.Experimental` and `HEAL.HeuristicLib`.

## Use from Python

From a clone of the repository, publish the .NET assemblies for pythonnet to load.

```console
dotnet publish src/HeuristicLib.PythonInterop --configuration Release
```

The [Python interop guide](https://heuristiclib.github.io/guide/interop/python.html) shows how to publish them, load them and pass data between Python and .NET.

There is no HeuristicLib package on PyPI yet.

## Documentation

- [Python interop guide](https://heuristiclib.github.io/guide/interop/python.html)
- [Interactive symbolic regression example](https://heuristiclib.github.io/examples/python-symbolic-regression.html)
- [Source code and issues](https://github.com/heal-research/HeuristicLib)
