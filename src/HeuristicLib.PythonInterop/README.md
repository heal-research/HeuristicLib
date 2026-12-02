# HeuristicLib.PythonInterop

Helpers for using [HeuristicLib](https://www.nuget.org/packages/HEAL.HeuristicLib) from Python through [pythonnet](https://pythonnet.github.io/).

> [!WARNING]
> HeuristicLib is in alpha, and the Python integration is still under development. Its APIs can change between prereleases. Pin the package version when repeatable builds matter.

## What it adds

- Interactive symbolic regression, including callbacks that score equations in Python.
- Conversion of Python arrays into regression data.
- Configurable experiment runs for symbolic regression, traveling salesperson and test function problems.
- Genealogy and correlation analysis runs that return results Python code can read.

The package references `HEAL.HeuristicLib.Experimental` and `HEAL.HeuristicLib`.

## Use from Python

Python loads the assemblies with pythonnet, so they must be published to a directory first. The [Python interop guide](https://heuristiclib.github.io/guide/interop/python.html) shows how to publish them, load them and pass data between Python and .NET.

There is no HeuristicLib package on PyPI yet.

## Documentation

- [Python interop guide](https://heuristiclib.github.io/guide/interop/python.html)
- [Interactive symbolic regression example](https://heuristiclib.github.io/examples/python-symbolic-regression.html)
- [Source code and issues](https://github.com/heal-research/HeuristicLib)
