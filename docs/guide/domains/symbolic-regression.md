# Symbolic regression

Search for an expression that predicts a target from input features. Start with the [runnable linear fit](/examples/symbolic-regression), inspect a [tree fitted to noisy data](#running-a-search), or jump to [prediction on new data](#predictors).

| Part                             | Responsibility                                                                            |
| -------------------------------- | ----------------------------------------------------------------------------------------- |
| `ExpressionTree`                 | The immutable candidate. See [symbolic expressions](/guide/domains/symbolic-expressions). |
| `ExpressionTreeSearchSpace`      | Which expressions are valid: symbols, length, depth.                                      |
| Creators, crossover, mutators    | How new candidates are produced within that search space.                                 |
| `SymbolicRegressionProblem`      | Binds training data and metrics, and evaluates candidates.                                |
| `NumericParameterFittingRefiner` | Fits numeric parameters before evaluation.                                                |
| `SymbolicRegressor`              | The fitted predictor used after the search.                                               |

The genotype holds structure. Variation and refinement produce new candidates. Evaluation scores them without changing them.

## Search space

An `ExpressionTreeSearchSpace` combines hard limits with the symbols a search may use:

```csharp
var searchSpace = new ExpressionTreeSearchSpace(
    maximumLength: 15,
    maximumDepth: 4,
    operations: Symbols.MinimalOperations,
    variables: ["x0", "x1"]);
```

Choose individual `Symbols`, `MinimalOperations` (arithmetic), `DefaultOperations` or `ExtendedOperations`, or compose a function with [`Symbols.Define`](/guide/domains/symbolic-expressions#compose-a-function). You can also supply the numbers as `constants`, or a symbol list with selection weights. Without `constants`, expressions use adjustable numbers that start between -1 and 1. An empty list allows none.

### Symbols and numeric terminals

Each node retains its `Symbol`, which defines arity, compilation, initialization and local changes. Symbols compare by value, including settings that affect behavior. Derive from `Symbol<TNodeValue>` for a symbol that stores data of its own at each occurrence.

- `Symbols.Constant(value)` resists local mutation but can be replaced as a terminal.
- `Symbols.Parameter(initialDistribution)` changes through local mutation and numeric fitting. Its `perturbation` argument sets the mutation.
- `Symbols.Parameter(name, initialDistribution)` is one number for a whole expression, however often the search places it. A new occurrence takes the value the expression already has.

**Initial values are not bounds.** A parameter sampled from `[-1, 1]` can later move outside that interval. Set `minimum` and `maximum` to keep it inside.

The perturbations derive from `NumericPerturbation`:

| Perturbation                                                   | Effect                                                             |
| -------------------------------------------------------------- | ------------------------------------------------------------------ |
| `AdditiveNumericPerturbation(deltaDistribution)`               | `value + delta`                                                    |
| `MultiplicativeNumericPerturbation(relativeDeltaDistribution)` | `value * (1 + delta)`, relative to the current value               |
| `ResampleNumericPerturbation(distribution)`                    | discard the value, sample the given distribution                   |
| `ResampleInitialNumericPerturbation()`                         | discard the value, sample the owning symbol's initial distribution |
| `ChooseNumericPerturbation(options)`                           | pick one perturbation by weight. Nestable                          |
| `ChainNumericPerturbation(stages)`                             | apply in sequence and change nothing if any stage is inapplicable  |

`Symbols.Parameter()` initially samples uniformly from `[-1, 1]`. `NumericPerturbation.Default` uses multiplicative mutation with a uniform draw from `[-0.1, 0.1]` 80% of the time. Otherwise it resamples the initial distribution, letting zero escape. Mixtures can nest.

Variable symbols can weight names at creation. Local changes draw a name with the same weights, and may draw the current one. A no-op counts as success.

`LocalPerturbationMutator` selects `One`, `All` or `Each(probability)` from one snapshot of eligible points, touching each at most once. A shared parameter is one eligible point. An occurrence of a composed function is another, and all numbers inside it change together.

`searchSpace.Contains(expression)` checks length, depth and collective coverage of operations, variable names, constants and parameters. Symbols from compatible configurations work across spaces. The weights of variables and the start and perturbation of an unnamed parameter do not affect validity. A named parameter needs the same declaration.

## Operators

All symbolic-expression operators are typed over `ExpressionTree` and
`ExpressionTreeSearchSpace`, produce candidates that are valid by construction, and
never mutate their inputs.

### Creators

Grow, full and ramped half-and-half are the creation methods of Koza (1992).

| Creator                        | Behavior                                                                                                                                  |
| ------------------------------ | ----------------------------------------------------------------------------------------------------------------------------------------- |
| `GrowTreeCreator`              | Samples any symbol that is structurally viable within the remaining length and depth budget, giving irregular shapes.                     |
| `FullTreeCreator`              | Keeps every leaf at one selected depth. Arities are constrained during creation, so no retries are needed.                                |
| `RampedHalfAndHalfTreeCreator` | Alternates full and grow creation across an inclusive depth range. The usual choice for initializing a population.                        |
| `BalancedTreeCreator`          | Expands randomly selected positions level by level toward a target length. `Irregularity` controls whether terminals may be chosen early. |
| `ProbabilisticTreeCreator`     | PTC2 (Luke, 2000). Targets a requested length, drawn uniformly from the search-space range unless a distribution is supplied.             |

Depth settings are nullable and inherit the search-space limits when left unset. An
explicit setting must stay feasible within those limits. A larger candidate domain
needs a larger search space, not a larger operator setting.

### Crossover and mutation

`SubtreeCrossover` selects one destination point and one valid donor without retry
loops. Its `InternalNodeProbability` defaults to uniform selection over all nodes.
Setting `0.9` gives the conventional bias toward internal nodes (Koza, 1992).

| Mutator                    | Behavior                                                                                                                                                                             |
| -------------------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------ |
| `NodeReplacementMutator`   | Replaces a symbol while keeping the children, when arity allows.                                                                                                                     |
| `SubtreeMutator`           | Replaces one occurrence with a freshly created subtree that fits the exact remaining budget.                                                                                         |
| `ShrinkSubtreeMutator`     | Replaces an operation occurrence with a terminal, so length strictly decreases.                                                                                                      |
| `LocalPerturbationMutator` | Perturbs adjustable numbers and variable names. `One`, `All`, and `Each(probability)` select how many points are touched. The perturbation itself belongs to the originating symbol. |

Node replacement and shrinking are the point and shrink mutations of Poli et al. (2008).

Combine them with the general `ChoosePerItemOperator` rather than a symbolic-expression
specific multi-mutator:

```csharp
Mutator = new ChoosePerItemOperator<Mutation, ExpressionTree>(
    [new NodeReplacementMutator(), new SubtreeMutator(), new LocalPerturbationMutator()])
{
    Weights = [1.0, 1.0, 1.0]
}
```

## Problem and objectives

`SymbolicRegressionProblem` binds one `RegressionData` training set, its metrics, and
one search space. The simple constructor defaults to `Metrics.MSE`:

```csharp
var problem = new SymbolicRegressionProblem(data, Metrics.RMSE, searchSpace);
```

Two metric families are available. **Regression metrics** (`IRegressionMetric`)
compare predictions with the target. **expression metrics** (`IExpressionMetric`)
inspect the genotype without predicting anything:

```csharp
var problem = new SymbolicRegressionProblem(
    data,
    Metrics.MSE,
    ExpressionMetrics.Length,
    searchSpace);
```

The objective vector is then `[MSE, Length]`, with both directions minimizing.

A regression metric is an `IPredictionMetric<double>`, as
[data and machine learning](/guide/domains/data-and-machine-learning#metrics)
explains, and the problem keeps its regression metrics in `PredictionMetrics`.
The static class `ExpressionMetrics` offers `Length`, `VariableCount`, the number of
variable occurrences, and `Complexity`. All three are minimized. `Complexity`, adapted
from the measure of Kommenda et al. (2015), scores the tree recursively, from its leaves to
its root:

- A variable scores 2 and any other terminal, such as a constant, scores 1.
- Negation keeps the score of its operand.
- Addition and subtraction add the scores of their operands.
- Multiplication, division and analytic quotient score
  `(1 + left) * (1 + right)`.
- Exponential, logarithm, sine, cosine, tangent, hyperbolic tangent and sigmoid score 2
  raised to the score of their operand.
- Square scores the square of its operand's score. Cube, square root and cube root score
  its cube.
- Power and root score the score of their first operand, raised to a value that depends on
  the exponent or degree. A constant counts by its magnitude, rounded to an integer, and by
  the reciprocal of its magnitude below 1. Any other expression counts twice its score.
- Any other operation scores 1 plus the scores of its operands.

Regression metrics are calculated once from one shared prediction vector and appear
before expression metrics in the objective vector. Either collection may be empty,
but not both. Multiple objectives use lexicographic total order by default while
their individual directions still govern dominance. The problem evaluates only its
bound training data. To predict on other data, use a [predictor](#predictors).

Set `useLinearScaling: true` to fit a least-squares slope and intercept for each
candidate evaluation (Keijzer, 2003). Scaling is applied to the predictions every
metric sees and leaves the genotype untouched, so it does not affect expression
identity, length, containment, mutation, or crossover. See [data and machine learning](/guide/domains/data-and-machine-learning#linear-scaling).

## Running a search

```csharp
var algorithm = GeneticAlgorithm.Create(
    new RampedHalfAndHalfTreeCreator(),
    new SubtreeCrossover(),
    ChoosePerItemOperator.Create(
        new NodeReplacementMutator(),
        new SubtreeMutator(),
        new LocalPerturbationMutator()),
    selector: TournamentSelector.For(problem, tournamentSize: 2),
    populationSize: 24,
    maximumGenerations: 8,
    mutationRate: 0.2);

var finalState = await algorithm.RunToCompletionAsync(problem, RandomNumberGenerator.Create(123));
```

<ExpressionFit>

The best expression of a run on 31 noisy samples of `0.5x² - x + 1`, built from addition, subtraction and multiplication, with 100 candidates, 30 generations and numeric parameter fitting for a quarter of them. Point at the chart to compare a sample with the model.

</ExpressionFit>

## Numeric parameter fitting

Evolutionary search finds structure well and numeric constants poorly. A refiner
fits the adjustable numbers of a candidate with Levenberg-Marquardt
(Levenberg, 1944; Marquardt, 1963), using automatic differentiation over the
expression, and returns a **new** expression with the fitted values applied.

Other tools call this constant optimization (Kommenda et al., 2013), as PySR and
HeuristicLab do, or parameter identification or parameter optimization. Those names
help you find related material, but API names here say numeric parameter fitting.
Avoid calling it
coefficient optimization: a coefficient is a multiplicative factor, and
[linear scaling](/guide/domains/data-and-machine-learning#linear-scaling) is what fits
coefficients.

```csharp
Refiner = new NumericParameterFittingRefiner { MaximumIterations = 10 }
```

The algorithm applies it after creation and after final variation, immediately before
evaluation. Constants, integers and parameters whose bounds are equal are left alone. A
shared parameter is fitted as one number. If the best fit lies outside the bounds of a
parameter, the candidate stays as it is. The source expression is never modified.

Refinement commonly uses over 95 percent of total run time. The settings that matter
most are how many candidates are
refined and how many iterations each fit gets:

```csharp
Refiner = new NumericParameterFittingRefiner().AppliedAtRate(0.25)
```

Fits are independent, so the refiner can run them in parallel. Set
`MaxDegreeOfParallelism = -1` on it to fit up to one candidate per processor core
at once. The same property on the problem evaluates candidates in parallel.
Each candidate goes to the next free worker, so trees of very different sizes
still spread evenly. [Run batches in parallel](/guide/execution/running-algorithms#run-batches-in-parallel)
explains when parallel work pays off.

`FittingData` restricts fitting to a subset of rows. Wrapping with
`.CheckedForImprovement()` keeps a fit only when it actually improved the candidate.
Refiner composition, evaluation accounting, and the cost measurements behind these
recommendations are covered in
[operator composition](/guide/fundamentals/operator-composition#refiner-composition).

A search space may allow operations the differentiable compiler cannot lower. Pre-run
validation does not check differentiability, so the refiner reports the incompatibility
when it first encounters an affected candidate.

## Compiled execution

Use `Evaluate` for a one-off prediction. It compiles the expression and evaluates it
against the data columns:

```csharp
double[] predictions = expression.Evaluate(data.Inputs);
```

Use `Compile` when one expression is evaluated many times, such as when scoring a final
model or predicting repeatedly in production, so the expression is compiled once:

```csharp
var compiled = expression.Compile(optimize: true);
double[] predictions = compiled.Evaluate(data.Inputs);
```

`Evaluate` also accepts a caller-provided destination span, and a workspace span for
allocation-sensitive loops. `EvaluateSingleRow` evaluates one observation from named
values.

A `CompiledExpression` is for evaluation only. Edit the `ExpressionTree` and compile
again to change it. Invalid numeric results follow ordinary IEEE 754 behavior and
produce `NaN` or infinity. Evaluation does not clamp results. Apply bounds with
`ToBounded` on a predictor, or penalties in your objective.

## Building expressions against a search space

`ExpressionDraft.Build()` produces a standalone expression using draft-local symbols.
`Build(searchSpace)` instead resolves each draft term against the search space's
symbols, so the resulting nodes carry the origins that search-space-aware operators
expect. Resolution succeeds only when every unbound term has exactly one viable
symbol. Zero or multiple matches are an error rather than an arbitrary choice.
`TryBuild` gives the same resolution without throwing.

Pass an explicit symbol when several would match with `Variable(name, variableSymbol)`.

Duplicate symbols in a search space stay distinct selection entries in their supplied
order, so accidental duplication stays visible instead of being silently merged.

## Predictors

The problem evaluates training data. Predicting on validation, test, or production
inputs goes through a predictor:

```csharp
var regressor = expression.ToRegressor("prediction");
Series<double> predictions = regressor.Predict(testInputs);
```

`ToRegressor` compiles the expression once and the returned `SymbolicRegressor` retains
the compiled form. `ToBounded(lower, upper)` constrains outputs.
`FitLinearScaling(data)` fits and retains affine scaling for later prediction. This
carries search-time linear scaling into the final model.

Next, [load HeuristicLib from Python](/guide/interop/python) to pass in your own arrays and watch the search from a script.

## References

- Keijzer, M. (2003). [Improving symbolic regression with interval arithmetic and linear scaling](https://doi.org/10.1007/3-540-36599-0_7). Genetic Programming: 6th European Conference, EuroGP 2003, 70–82.
- Kommenda, M., Beham, A., Affenzeller, M. and Kronberger, G. (2015). [Complexity measures for multi-objective symbolic regression](https://doi.org/10.1007/978-3-319-27340-2_51). Computer Aided Systems Theory – EUROCAST 2015, 409–416.
- Kommenda, M., Kronberger, G., Winkler, S., Affenzeller, M. and Wagner, S. (2013). [Effects of constant optimization by nonlinear least squares minimization in symbolic regression](https://doi.org/10.1145/2464576.2482691). Proceedings of the 15th Annual Conference Companion on Genetic and Evolutionary Computation, 1121–1128.
- Koza, J. R. (1992). Genetic programming: On the programming of computers by means of natural selection. MIT Press.
- Levenberg, K. (1944). [A method for the solution of certain non-linear problems in least squares](https://doi.org/10.1090/qam/10666). Quarterly of Applied Mathematics 2(2), 164–168.
- Luke, S. (2000). [Two fast tree-creation algorithms for genetic programming](https://doi.org/10.1109/4235.873237). IEEE Transactions on Evolutionary Computation 4(3), 274–283.
- Marquardt, D. W. (1963). [An algorithm for least-squares estimation of nonlinear parameters](https://doi.org/10.1137/0111030). Journal of the Society for Industrial and Applied Mathematics 11(2), 431–441.
- Poli, R., Langdon, W. B. and McPhee, N. F. (2008). A field guide to genetic programming. Lulu.com.
