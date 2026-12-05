# Symbolic regression

Symbolic regression searches for an equation that fits observed data. The search changes the structure of an expression tree while a numeric refiner fits constants inside each candidate.

This example learns the linear function `y = 2.5x + 1.3` from generated samples.

## Create the training data

<<< ../../test/HeuristicLib.Tests.Docs/Examples/SymbolicRegressionExampleDocumentationSpecs.cs#symbolic-regression-imports{csharp}

<<< ../../test/HeuristicLib.Tests.Docs/Examples/SymbolicRegressionExampleDocumentationSpecs.cs#symbolic-regression-data{csharp}

`RegressionData` holds named input columns and one target column. Use the same structure when loading data from a file or another .NET data source.

## Define the expression language

<<< ../../test/HeuristicLib.Tests.Docs/Examples/SymbolicRegressionExampleDocumentationSpecs.cs#symbolic-regression-language{csharp}

The search space limits tree size and specifies which symbols may occur. The problem evaluates an expression with mean squared error. Lower values are better.

## Configure genetic programming

<<< ../../test/HeuristicLib.Tests.Docs/Examples/SymbolicRegressionExampleDocumentationSpecs.cs#symbolic-regression-algorithm{csharp}

The creator generates trees of different shapes and depths. Crossover exchanges subtrees. Mutation either replaces a node, perturbs a constant or replaces a subtree. The numeric refiner fits constants after those structural changes.

## Run and use the best model

<<< ../../test/HeuristicLib.Tests.Docs/Examples/SymbolicRegressionExampleDocumentationSpecs.cs#symbolic-regression-run{csharp}

Run it with `dotnet run`. One run printed:

```
Training MSE: 0.000000
Model: (((1.6537710650335145 * 0.78516096208490371) - x) - ((x - -0.00043529128860433268) * (1.8463072334280972 * -1.8956758315361473)))

    x        y  prediction
-5.00  -11.200     -11.200
-4.75  -10.575     -10.575
-4.50   -9.950      -9.950
-4.25   -9.325      -9.325
-4.00   -8.700      -8.700
```

The predictions reproduce the targets, and the mean squared error is zero to six decimals. The search recovered the underlying function.

Your tree can differ from this one. The library computes with the widest vector instructions your processor offers, so fitted constants can differ in their last digits between processors, and the search then takes another path. Every tree it returns here still computes `2.5x + 1.3`.

The printed tree does not look like `2.5x + 1.3`, because nothing simplifies it algebraically. This one subtracts `x` once and then subtracts `x` times `1.846 * -1.896`, which is `-3.5`, so its slope is `-1 + 3.5 = 2.5`. Its constant `1.654 * 0.785` is `1.2985`, and `3.5` times the offset `0.000435` adds the remaining `0.0015` to reach `1.3`. Genetic programming finds numerically correct models in structurally redundant forms, and the redundancy is normal rather than a defect.

`Compile(optimize: true)` folds constant subtrees such as `1.846 * -1.896` into one constant. It does not reorder the tree, so here the slope and the intercept stay split:

<<< ../../test/HeuristicLib.Tests.Docs/Examples/SymbolicRegressionExampleDocumentationSpecs.cs#symbolic-regression-compiled{csharp}

```
((1.29847648048989 - x) - ((x - -0.0004352912886043327) * -3.5000000000000115))
```

The result is a `CompiledExpression`. It prints as infix and evaluates on new rows. The C#, Python and LaTeX formatters take the `ExpressionTree` that `best.Candidate` holds. The library has no algebraic simplifier.

Read [Symbolic regression](/guide/domains/symbolic-regression) for train and test partitions, metrics and model export. Read [Symbolic expressions](/guide/domains/symbolic-expressions) to define a different expression language.
