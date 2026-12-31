# Symbolic regression

Fit a formula to generated samples in C#. Genetic programming (Koza, 1992) changes the shape of an expression tree while a numeric refiner adjusts its constants.

This example learns the linear function `y = 2.5x + 1.3` from generated samples.

<ConceptFlow :steps="[['Structure', 'Choose a tree of operators, x and constants'], ['Fitting', 'Adjust constants for this tree'], ['Evaluation', 'Score its predictions by mean squared error']]">

Two trees can have the same error. Inspect the formula as well as the score to see how the search represents the fitted line.

</ConceptFlow>

## Create the training data

Use a [.NET 10 console project](/guide/getting-started#create-the-project) with the core package. The download combines the code below through the first prediction report.

<ExampleFile name="Program.cs">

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

</ExampleFile>

Run it with `dotnet run`. One run printed:

```
Training MSE: 0.000000
Model: ((-3.2500224285250363 * (3.8527779485007865 * (-0.1996547610640507 * x))) - -1.2999999999999992)

    x        y  prediction
-5.00  -11.200     -11.200
-4.75  -10.575     -10.575
-4.50   -9.950      -9.950
-4.25   -9.325      -9.325
-4.00   -8.700      -8.700
```

The predictions reproduce the targets, and the mean squared error is zero to six decimals. The search recovered the underlying function.

On the same computer, the example always prints the same tree. Your tree can differ from this one, because last digits depend on the processor, the operating system and the version of .NET. Fitted constants can then differ slightly, and the search takes another path. Check the error and predictions before concluding that another run recovered the same function.

### Read the fitted tree

The printed tree does not look like `2.5x + 1.3`, because nothing simplifies it algebraically. This one multiplies `x` by three constants, `-3.25 * 3.853 * -0.1997`, which together give the slope `2.5`. Its intercept comes from subtracting `-1.3`. Genetic programming finds numerically correct models in structurally redundant forms, and the redundancy is normal rather than a defect.

`Compile(optimize: true)` folds a subtree that holds only constants into one constant and removes identity operations such as `x + 0` and `x * 1`. Removing `x + 0` can change the sign of a zero, which matters only in expressions such as `1 / (x + 0)`. Use `Compile(optimize: false)` to keep every operation as written. Optimization does not reorder the tree. Here each factor of the slope multiplies a term with `x`, so there is nothing to fold and the slope stays split:

<<< ../../test/HeuristicLib.Tests.Docs/Examples/SymbolicRegressionExampleDocumentationSpecs.cs#symbolic-regression-compiled{csharp}

```
((-3.2500224285250363 * (3.8527779485007865 * (-0.1996547610640507 * x))) - -1.2999999999999992)
```

The result is a `CompiledExpression`. It prints as infix and evaluates on new rows. The C#, Python and LaTeX formatters take the `ExpressionTree` that `best.Candidate` holds. The library has no algebraic simplifier.

Read [Symbolic regression](/guide/domains/symbolic-regression) for train and test partitions, metrics and model export. Read [Symbolic expressions](/guide/domains/symbolic-expressions) to define a different expression language.

## References

- Koza, J. R. (1992). Genetic programming: On the programming of computers by means of natural selection. MIT Press.
