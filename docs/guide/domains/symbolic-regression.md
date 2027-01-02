# Symbolic regression

Search for an expression that predicts a target from input features. Start with the [runnable linear fit](/examples/symbolic-regression), inspect a [tree fitted to noisy data](#running-a-search), or jump to [prediction on new data](#predictors).

| Part                             | Responsibility                                                                            |
| -------------------------------- | ----------------------------------------------------------------------------------------- |
| `ExpressionTree`                 | The immutable candidate. See [symbolic expressions](/guide/domains/symbolic-expressions). |
| `ExpressionTreeSearchSpace`      | Which expressions are valid: symbols, length, depth, types, structure.                    |
| Creators, crossover, mutators    | How new candidates are produced within that search space.                                 |
| `SymbolicRegressionProblem`      | Binds training data and metrics, and evaluates candidates.                                |
| `NumericParameterFittingRefiner` | Fits numeric parameters before evaluation.                                                |
| `SymbolicRegressor`              | The fitted predictor used after the search.                                               |

The genotype holds structure. Variation and refinement produce new candidates. Evaluation scores them without changing them.

## Search space

An `ExpressionTreeSearchSpace` combines hard limits with the symbols a search may use. The columns of the data are enough to start:

```csharp
var searchSpace = new ExpressionTreeSearchSpace(inputs: data.Inputs.Schema, maximumLength: 25, maximumDepth: 8);
```

The space then uses `Symbols.Defaults(inputs)`: `DefaultOperations`, one group of all columns and one adjustable number. Columns with [arrays or Boolean values](#search-over-arrays-and-boolean-values) add some functions.

List the symbols to choose them yourself. Without `inputs`, every variable is one `double` per row:

```csharp
var searchSpace = new ExpressionTreeSearchSpace(
    maximumLength: 15, maximumDepth: 4,
    symbols: [.. Symbols.MinimalOperations, Symbols.Variable(["x0", "x1"]), Symbols.Parameter()]);
```

Choose individual `Symbols`, `MinimalOperations` (arithmetic), `DefaultOperations`, `ExtendedOperations` or `NumericOperations`, which has every [function of numbers](#functions), compose a function with [`Symbols.Define`](/guide/domains/symbolic-expressions#compose-a-function) or [write one yourself](/guide/domains/symbolic-expressions#write-a-function-yourself). Expressions have adjustable numbers only if the list contains a [parameter](#symbols-and-numeric-terminals). A list of pairs such as `(Symbols.Addition, 2.0)` gives each symbol a weight, and a symbol with twice the weight is chosen twice as often. If you pass `inputs` as well, every variable must be one of the columns.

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

`searchSpace.Contains(expression)` checks length, depth, types and collective coverage of operations, variable names, constants and parameters. It also rejects an expression that needs more than 1,048,576 instructions, which only [nested functions](/guide/domains/symbolic-expressions#compose-a-function) reach, or more memory for one row than an array can have. Symbols from compatible configurations work across spaces. The weights of variables and the start and perturbation of an unnamed parameter do not affect validity. A named parameter needs the same declaration.

### Search over arrays and Boolean values

A search can read columns that hold an [array in each row](/guide/domains/data-and-machine-learning#store-a-vector-or-matrix-per-row), integers or Boolean values. Pass the columns as `inputs`:

<<< ../../../test/HeuristicLib.Tests.Docs/Domains/TypedSearchDocumentationSpecs.cs#typed-search{csharp}

Creators, crossover and mutators then only produce expressions that calculate, by the [rules for types](#vectors-integers-and-boolean-values) that also apply to formulas you write. The search combines arrays of different lengths only where the calculation can. The problem asks for one number per row by itself.

`Symbols.Defaults` adds the functions that such columns need:

| Columns           | Added symbols               |
| ----------------- | --------------------------- |
| Arrays of numbers | `Mean`, `Std`, `Min`, `Max` |
| Boolean values    | `If`, `And`, `Or`, `Not`    |
| Boolean arrays    | also `Any`, `All`           |
| Categories        | `Parameter(by: column)`     |

Add `Symbols.Element` and `Symbols.Segment` to let the search [select parts of an array](/guide/domains/symbolic-expressions#elements-and-segments), and `ComparisonOperations` for conditions such as `temperature > 0.5`. They are left out because they make the search much larger: 64 elements already have 2,080 segments.

For a problem of your own, `ForResult` requires another type of result:

<<< ../../../test/HeuristicLib.Tests.Docs/Domains/TypedSearchDocumentationSpecs.cs#result-type{csharp}

A search space in which no expression is possible, for example without a function that reduces an array, is reported before the run starts. The message names the type or the limit that prevents it. The library cannot prove this with `Symbols.Element`, `Symbols.Segment` or a symbol of your own that stores data. It also cannot prove it if a function has thousands of possible combinations of input types. Nine array columns with different shapes can be enough for that, together with `Symbols.Where` and a comparison. The creator then reports during the run that it found no expression.

### Categories

A [category column](/guide/domains/data-and-machine-learning#store-categories) has a name in each row, such as the machine, and no number. A formula can have one adjustable number for each category:

<<< ../../../test/HeuristicLib.Tests.Docs/Domains/CategoryDocumentationSpecs.cs#number-by-category{csharp}

Each row is calculated with the number of its machine, so each machine has a slope and an offset of its own here. Such a parameter counts as two nodes, a function and the variable of the column. The number has a name as in `a[press]` if the parameter has a name. All uses of `a` then share their numbers, as with any [shared parameter](/guide/domains/symbolic-expressions#fixed-and-adjustable-numbers). Use a different name for each column.

`Constant` gives fixed numbers, and `Switch` any formula:

<<< ../../../test/HeuristicLib.Tests.Docs/Domains/CategoryDocumentationSpecs.cs#switch-category{csharp}

`Switch` calculates each formula only for the rows that need it, as `If` does. Without `otherwise`, a category that has no formula is an error when the expression is compiled. With it, the formula of a category that the column does not have is never used, even if the name is a spelling mistake.

A search needs nothing but the table, because `Symbols.Defaults` adds `Symbols.Parameter(by: column)` for each category column. List the symbols yourself to set the start, the bounds and the mutation of the numbers, or to add more functions. The search space also needs the variable of the column:

<<< ../../../test/HeuristicLib.Tests.Docs/Domains/CategoryDocumentationSpecs.cs#category-symbols{csharp}

Each of them is a function of the column. It stays one node, however many categories there are. In a search without a grammar, it can also read another column with the same or fewer categories. Mutation changes all of its numbers together, and fitting adjusts each one to the rows of its category. `Symbols.Switch` adds a switch whose formulas the search finds.

Compile the expression with the schema of the training data to use it on other tables, or pass the schema to a [predictor](#predictors). They can have fewer categories or list them in another order. A category that this schema does not list is an error that names it. Give the training data a [list of categories](/guide/domains/data-and-machine-learning#store-categories) if some of them can appear later. Fitting leaves their numbers unchanged, because no row tells a better one.

### Restrict the structure

The symbols say what an expression may use, but not how. If you know more, for example that only an input has a logarithm, state it with a grammar or with single rules. Both together are possible as well. Every creator, crossover and mutator then only produces expressions that follow them, including [your own operators](#write-your-own-creator-or-mutator).

#### Describe all expressions with a grammar

A grammar lists the patterns from which an expression can be written. A `Nonterminal` names a kind of part, and each production gives it one pattern:

<<< ../../../test/HeuristicLib.Tests.Docs/Domains/ExpressionStructureDocumentationSpecs.cs#grammar{csharp}

Here a `model` is a sum of two models, a model with a factor, the logarithm of an input, or an input. `ProducesAny` adds several patterns at once. A pattern can have several nodes, such as `Exp(input * Parameter(1.0))`, and a kind of part can contain itself.

<<< ../../../test/HeuristicLib.Tests.Docs/Domains/ExpressionStructureDocumentationSpecs.cs#grammar-contains{csharp}

The weight of a production only says how often a search chooses it. It never decides what is allowed. The weights of symbols and variables cannot be used beside a grammar.

Without `symbols`, the search space uses the symbols of the grammar. The [length, depth and types](#search-over-arrays-and-boolean-values) still apply.

#### Forbid or require single things

Rules suit a search that may use everything with a few exceptions:

<<< ../../../test/HeuristicLib.Tests.Docs/Domains/ExpressionStructureDocumentationSpecs.cs#rules{csharp}

| Rule                           | Meaning                                                                                                                            |
| ------------------------------ | ---------------------------------------------------------------------------------------------------------------------------------- |
| `OnlyOver`                     | The children of a symbol are certain variables or symbols. For a symbol with several children, `argument` says which one is meant. |
| `NoNesting`                    | A symbol does not stand inside itself, at any distance. `MaximumNesting` allows some levels.                                       |
| `NotInside`                    | A symbol does not stand inside another one, at any distance.                                                                       |
| `AtMost`, `AtLeast`, `Exactly` | How many occurrences a whole expression has. `RequireVariable` is `AtLeast(1)` for a variable.                                     |

Each of them except `OnlyOver` also exists for a group from `ExpressionRule.AnyOf`, `Variables`, `AnyVariable`, `AnyConstant` or `AnyTerminal`. A rule treats the group like one symbol, so the example allows two functions `sin` or `cos` together.

`GetRuleViolations` names the rules that an expression breaks and the places:

<<< ../../../test/HeuristicLib.Tests.Docs/Domains/ExpressionStructureDocumentationSpecs.cs#rule-violations{csharp}

```
log only over 'pressure' or 'speed': temperature
exp not inside itself: exp(speed)
at least 1 of 'pressure':
```

A missing variable has no place.

Derive from `ExpressionRule` for a rule of your own:

<<< ../../../test/HeuristicLib.Tests.Docs/Domains/ExpressionStructureDocumentationSpecs.cs#own-rule{csharp}

<<< ../../../test/HeuristicLib.Tests.Docs/Domains/ExpressionStructureDocumentationSpecs.cs#use-own-rule{csharp}

`IsSatisfiedBy` is enough. The other members are optional:

| Member           | Purpose                                                                                                   |
| ---------------- | --------------------------------------------------------------------------------------------------------- |
| `FindViolations` | Tells `GetRuleViolations` the places.                                                                     |
| `RejectsPartial` | Stops an expression while it grows. Without it, an operator only notices the broken rule at the end.      |
| `FindMistake`    | Describes a mistake in the rule itself, such as a misspelled name, so that it is reported before the run. |

`Matches` of a selector such as `ExpressionRule.Variables("speed")` works for finished expressions and for those that still grow. A rule that combines other rules can only ask `IsSatisfiedBy` of them.

Rules can lead a search into a dead end. A creator then tries again. A crossover or mutation may instead return the parent unchanged, which happens more often with a rule that only notices at the end.

A grammar that does not fit to the symbols is reported before the run starts, and so is a built-in rule with an unknown variable or with more required occurrences than the search space allows. `searchSpace.FindProblems()` lists the same problems, so you can check a grammar or a rule as soon as you have written it. The library does not find every search space without an expression. For example, a grammar can need a logarithm of `speed` while a rule only allows that of `pressure`. Then the creator reports during the run that it found no expression.

#### Use an expression from elsewhere

An expression from a paper or an earlier run may not belong to the search space. `TryRepair` changes it until it does:

<<< ../../../test/HeuristicLib.Tests.Docs/Domains/ExpressionStructureDocumentationSpecs.cs#repair{csharp}

```
(exp((speed + pressure)) * temperature)
```

It replaces symbols and removes operations, and prefers to keep as much as possible. It does not look for an expression with a similar meaning, as the example shows, so check the result. The same expression always gives the same result, because the new parts come from a fixed seed. If it finds nothing, it returns `false`.

## Operators

All symbolic-expression operators are typed over `ExpressionTree` and
`ExpressionTreeSearchSpace`, produce candidates that are valid by construction, and
never mutate their inputs.

### Creators

Grow, full and ramped half-and-half are the creation methods of Koza (1992).

| Creator                        | Behavior                                                                                                                                  |
| ------------------------------ | ----------------------------------------------------------------------------------------------------------------------------------------- |
| `GrowTreeCreator`              | Samples any symbol that is structurally viable within the remaining length and depth budget, giving irregular shapes.                     |
| `FullTreeCreator`              | Keeps every leaf at one selected depth. Arities are constrained during creation. Only types and rules can require a new attempt.          |
| `RampedHalfAndHalfTreeCreator` | Alternates full and grow creation across an inclusive depth range. The usual choice for initializing a population.                        |
| `BalancedTreeCreator`          | Expands randomly selected positions level by level toward a target length. `Irregularity` controls whether terminals may be chosen early. |
| `ProbabilisticTreeCreator`     | PTC2 (Luke, 2000). Targets a requested length, drawn uniformly from the search-space range unless a distribution is supplied.             |

Depth settings are nullable and inherit the search-space limits when left unset. An
explicit setting must stay feasible within those limits. A larger candidate domain
needs a larger search space, not a larger operator setting.

A creator tries again if [types](#search-over-arrays-and-boolean-values) or [rules](#restrict-the-structure) prevent an expression. After 100
attempts it throws a `RetryableOperationException`, which a
`RetryOperator` can handle.

### Crossover and mutation

`SubtreeCrossover` selects one destination point and one valid donor without retry
loops. By default, all nodes have the same chance. You can [prefer some places](#prefer-some-places).

| Mutator                    | Behavior                                                                                                                                                                                              |
| -------------------------- | ----------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| `NodeReplacementMutator`   | Replaces a symbol while keeping the children, when arity allows.                                                                                                                                      |
| `SubtreeMutator`           | Replaces one occurrence with a new subtree that fits the exact remaining budget. `Creator` creates it, by default a `GrowTreeCreator`.                                                                |
| `ShrinkSubtreeMutator`     | Replaces an operation occurrence with a terminal, so length strictly decreases.                                                                                                                       |
| `SubtreeInsertionMutator`  | Puts an occurrence below a new operation, whose other children are new. The length strictly increases.                                                                                                |
| `ChildPromotionMutator`    | Replaces an operation by one of its children, so length strictly decreases.                                                                                                                           |
| `LocalPerturbationMutator` | Changes adjustable numbers, variable names and the positions of elements and segments. `One`, `All`, and `Each(probability)` select how many points are touched. The symbol decides about the change. |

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

If types, a grammar or rules leave no fitting change, crossover and mutation return the parent.

### Prefer some places

`PointSelection` says which places an operator prefers. `PreferInternalNodes(0.9)` gives the conventional bias toward operations (Koza, 1992):

<<< ../../../test/HeuristicLib.Tests.Docs/Domains/ExpressionStructureDocumentationSpecs.cs#point-selection{csharp}

`SubtreeMutator`, `SubtreeInsertionMutator` and `ChildPromotionMutator` have a `PointSelection`. The crossover has one for the place in the first parent and one for the part of the second parent.

Implement `IExpressionPointPreference` for a preference of your own. It gives each candidate a number, and those with the highest number remain:

<<< ../../../test/HeuristicLib.Tests.Docs/Domains/ExpressionStructureDocumentationSpecs.cs#own-preference{csharp}

If all candidates have the same number, all remain. So this crossover still works if no part has the pressure. `ThenPrefer` adds a preference that decides among the remaining candidates, and `ThenSelectWith` replaces the uniform choice at the end. An operator only offers places and parts that are allowed, so a preference cannot break the grammar or a rule.

### Write your own creator or mutator

An operator that changes an expression by hand has to respect the length, the depth, the symbols, the types and the [structure](#restrict-the-structure). An `ExpressionPlacement` does this for one place in an expression. `searchSpace.GetPlacement(point)` returns it. This mutator inserts a formula that you already know:

<<< ../../../test/HeuristicLib.Tests.Docs/Domains/TypedSearchDocumentationSpecs.cs#own-mutator{csharp}

`TryReplace` returns the changed expression only if it belongs to the search space.

A creator of new parts implements `ISubtreeCreator`. The builder of the placement offers only symbols with which the part can still be completed by length, depth, types and grammar:

<<< ../../../test/HeuristicLib.Tests.Docs/Domains/TypedSearchDocumentationSpecs.cs#own-creator{csharp}

`Pending` lists the open positions from left to right. You may expand them in any order. `TryExpand` draws a symbol, or takes the one you choose. `GetAllowedSymbols` lists the possible ones, and `TryUndo` takes the last step back.

An offered symbol can still lead to a dead end because of a rule. The builder only leaves out symbols that a rule rejects at once. So your creator must expect that a later `TryExpand` or `TryBuild` returns `false`. If a pattern of the grammar takes any parameter, the list has the parameter of the pattern, but not one with bounds, although that one is allowed too.

With `tryContinue`, a step depends on what follows it. This mutator makes the whole expression an input of a new operation:

<<< ../../../test/HeuristicLib.Tests.Docs/Domains/TypedSearchDocumentationSpecs.cs#own-insertion{csharp}

The builder calls `tryContinue` after it has drawn an operation. If the result is `false`, it takes the operation and everything after it back and draws another one. `TryExpand` returns `false` once none is left.

To exchange only the symbol at a place and keep its children, use `TryReplaceNode` of the placement. In the `Validate` method of your creator, `searchSpace.FindProblems()` returns what makes the search space impossible, so that you can report it before a run.

An `ISubtreeCreator`, a preference and a selector can check their own settings in `Validate` too. It runs before the search if the operator that uses them declares them as [parameters](/extend/declaring-parameters). Only draw numbers from the `random` that they receive, and do not fork it, because the operator and its other parts use it too.

Your operators work like those of the library:

<<< ../../../test/HeuristicLib.Tests.Docs/Domains/TypedSearchDocumentationSpecs.cs#use-own-operators{csharp}

To create a whole expression, for example inside a creator of your own, use `searchSpace.GetRootPlacement().TryCreate(random, creator, out var expression)`.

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
- Exponential, logarithmic, trigonometric and hyperbolic functions, their inverses and
  sigmoid score 2 raised to the score of their operand. With two operands, as in `Atan2`,
  the scores are added first.
- Square scores the square of its operand's score. Cube, square root and cube root score
  its cube.
- Power and root score the score of their first operand, raised to a value that depends on
  the exponent or degree. A constant counts by its magnitude, rounded to an integer, and by
  the reciprocal of its magnitude below 1. Any other expression counts twice its score.
- Any other operation scores 1 plus the scores of its operands, unless a
  [function of your own](/guide/domains/symbolic-expressions#write-a-function-yourself)
  chooses another score.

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

The same seed gives the same result on the same computer, on any number of threads. On another processor or operating system, or with another version of .NET, last digits can differ, and a search can then end with another formula. A [C# method](/guide/domains/symbolic-expressions#use-a-c-method) of your own can cause the same on one computer if its last digits vary.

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

### Functions without a derivative

Fitting needs a derivative of every function that a fitted parameter influences. `Sign`,
`FloorDivide`, the rounding functions, comparisons, logic, tests, `ArgMin`, `ArgMax`,
`ToInt32`, `ToBoolean` and the condition of `Where` and `If` have none. Neither has a
[C# method](/guide/domains/symbolic-expressions#use-a-c-method) without a stated derivative.
The refiner then leaves the whole candidate unfitted, and the search goes on with it. A part
without a fitted parameter needs no derivative, so `a * Floor(x)` is fitted and `Floor(a * x)`
is not. If fitting matters more to a search than these functions, leave them out of its
operations.

Equal operands of `Minimum` and `Maximum` and equal extreme elements of `Min` and `Max` share
the derivative equally. `Abs`, `Hypot`, `Norm` and `Std` have the derivative 0 where their
result is 0. `Remainder` and `FMod` treat the quotient as constant. `Where` differentiates both
values before it selects, so an infinite or missing value can make a fit fail even in a row that
does not select it. `If` differentiates only the branch that applies to a row.

### Fit through vectors

Fitting reads the types of the columns from the data, so a parameter can influence a whole
array, in a [search over arrays](#search-over-arrays-and-boolean-values) as well as in a formula
that you write yourself. The result must be one number per row. An expression with an integer
result changes only in steps, so the refiner leaves it as it is:

<<< ../../../test/HeuristicLib.Tests.Docs/Domains/SymbolicRegressionDocumentationSpecs.cs#fit-vector{csharp}

The fitted `a` is 2 and `b` is 1.

## Evaluation

`Evaluate` calculates one result for each row of a table and returns a series named "result". `Compile` prepares an expression, so compile it once if you evaluate it more than once:

<<< ../../../test/HeuristicLib.Tests.Docs/Domains/ExpressionEvaluationDocumentationSpecs.cs#evaluate-table{csharp}

`expression.Evaluate<double>(table)` does both steps for a single evaluation. `Evaluate<double>` fails if the result has another type, and `Evaluate` without a type returns a series of any type.

To reuse memory, pass a destination with one place per row:

<<< ../../../test/HeuristicLib.Tests.Docs/Domains/ExpressionEvaluationDocumentationSpecs.cs#evaluate-destination{csharp}

If every value is one `double` per row, a third argument supplies the memory for intermediate values as well. `ExpressionInterpreter.GetWorkspaceLength` returns the length it needs.

A `CompiledExpression` is for evaluation only. Edit the `ExpressionTree` and compile again to change it. Invalid results of a calculation with `double` values are `NaN` or infinity, as IEEE 754 defines. Evaluation does not clamp results. Apply bounds with `ToBounded` on a predictor, or penalties in your objective.

### Vectors, integers and Boolean values

`Compile()` treats every variable as one `double` per row. Pass a table or a [`DataSchema`](/guide/domains/data-and-machine-learning#check-that-a-table-fits) to read columns with other types and shapes. `expression.Evaluate(table)` takes the types from the table:

<<< ../../../test/HeuristicLib.Tests.Docs/Domains/ExpressionEvaluationDocumentationSpecs.cs#typed-formula{csharp}

```
Float64[2]
```

`ResultType` and `RequiredInputs` are known before the first row is calculated. They follow from these rules:

| Case                                                       | Rule                                                                                       |
| ---------------------------------------------------------- | ------------------------------------------------------------------------------------------ |
| Element types                                              | Formulas read `Float64`, `Int32`, `Boolean` and [categories](#categories)                  |
| Functions with an integer form, [listed below](#functions) | `Int32` if every operand is `Int32`, otherwise `Float64`                                   |
| All other calculations, such as dividing                   | `Float64`                                                                                  |
| Comparisons                                                | Two numbers give a Boolean value. `Equal` and `NotEqual` also take two Boolean values      |
| Logic, `Any`, `All`, the condition of `Where` and `If`     | Only Boolean values. `If` takes one per row                                                |
| The two values of `Where` and `If`                         | Two equal types stay, and `Int32` beside `Float64` becomes `Float64`                       |
| Boolean values                                             | Converted only by `ToFloat64` and `ToInt32`                                                |
| `ToInt32`                                                  | Removes the decimal places, and fails for `NaN`, infinity and numbers outside the range    |
| `ToBoolean`                                                | False only for zero, and fails for `NaN` and infinity                                      |
| Two arrays                                                 | Combined as in NumPy: the last dimensions are aligned, and a dimension of length 1 expands |
| Reductions such as `Mean`                                  | Reduce the array of a row to one value. The array needs at least one element               |
| `x[3]` and `x[1..4]`                                       | Select along the first dimension. The positions must lie inside the array                  |
| `Dot`                                                      | Takes two vectors of the same length and expands neither                                   |
| Categories                                                 | Only `Switch` takes them. It gives one number or Boolean value per row                     |

Types or shapes that do not fit fail when the expression is compiled. The message names the function and both types. An `Int32` result that overflows, or an `Int32` division by zero, makes `Evaluate` throw an `OverflowException`. In a search, such an expression scores like one that predicts `NaN` for every row.

An array result needs a `TensorSpan<T>` as destination.

### Functions

Each function is a static method of `ExpressionDraft` and a symbol of the same name in `Symbols`. Where names differ, the draft uses the shorter one, such as `Exp` for `Symbols.Exponential`. Functions marked with \* have an integer form.

| Group                  | Functions                                                                                                       |
| ---------------------- | --------------------------------------------------------------------------------------------------------------- |
| Arithmetic             | `+`\*, `-`\*, `*`\*, `/`, `Negate`\*, `Abs`\*, `Reciprocal`, `Sign`\*, `FloorDivide`\*, `Remainder`\*, `FMod`\* |
| Bounds                 | `Minimum`\*, `Maximum`\*, `Clip`\*                                                                              |
| Powers and roots       | `Square`\*, `Cube`\*, `Power`, `Sqrt`, `CubeRoot`, `Root`, `AnalyticQuotient`                                   |
| Exponential, logarithm | `Exp`, `Exp2`, `Expm1`, `Log`, `Log2`, `Log10`, `Log1p`, `LogAddExp`, `LogAddExp2`, `Sigmoid`                   |
| Angles                 | `Sin`, `Cos`, `Tan`, `Asin`, `Acos`, `Atan`, `Atan2`, `Hypot`, `Degrees`, `Radians`                             |
| Hyperbolic             | `Sinh`, `Cosh`, `Tanh`, `Asinh`, `Acosh`, `Atanh`                                                               |
| Rounding               | `Floor`, `Ceil`, `Trunc`, `Round`                                                                               |
| Reductions             | `Sum`\*, `Prod`\*, `Min`\*, `Max`\*, `Dot`\*, `Mean`, `Std`, `Var`, `Norm`, `ArgMin`, `ArgMax`, `Any`, `All`    |
| Comparisons            | `Equal`, `NotEqual`, `Less`, `LessEqual`, `Greater`, `GreaterEqual`                                             |
| Logic                  | `And`, `Or`, `Xor`, `Not`                                                                                       |
| Tests                  | `IsFinite`, `IsNaN`, `IsInfinity`                                                                               |
| Selection              | `Where`, `If`, `Switch`                                                                                         |

To add a function, [compose it or use a C# method](/guide/domains/symbolic-expressions#compose-a-function).

The built-in functions follow NumPy. `FloorDivide` rounds down, `Remainder` has the sign of the divisor and `FMod` the sign of the dividend. `Round` rounds a tie to the even integer. `Std` and `Var` divide by the number of elements. `ArgMin` and `ArgMax` return the first position as an `Int32`, counted from 0. `NaN` propagates, and every comparison with it is false except `NotEqual`.

`NumericOperations` has the first seven groups, `ComparisonOperations` the comparisons and `LogicalOperations` the logic.

[Elements and segments](/guide/domains/symbolic-expressions#elements-and-segments) of an array use the syntax of C#, as in `x[3]` and `x[1..4]`.

`Where` selects one of two values for each row or element. In a formula, `<`, `<=`, `>` and `>=` compare, and `&`, `|`, `^` and `!` combine conditions:

<<< ../../../test/HeuristicLib.Tests.Docs/Domains/ExpressionEvaluationDocumentationSpecs.cs#select-value{csharp}

`==` and `!=` compare the formulas themselves, so write `Equal(x, y)` for a comparison of values.

`Where` calculates both values before it selects. `If` decides once per row and calculates only the branch that applies. The other branch cannot fail, so this division needs no protection:

<<< ../../../test/HeuristicLib.Tests.Docs/Domains/ExpressionEvaluationDocumentationSpecs.cs#select-branch{csharp}

Use `If` for a branch that can fail or takes long, such as a slow method of your own. `Where` can also select single elements of an array, and it is faster for cheap values.

### Simulations

A simulation evaluates a formula once in each step, often for a single row. Pass the numbers without a table, in the order of the schema:

<<< ../../../test/HeuristicLib.Tests.Docs/Domains/ExpressionEvaluationDocumentationSpecs.cs#simulation{csharp}

Every declared column needs its numbers, also if the formula does not read it. After `Compile()` without a schema, the numbers follow `RequiredInputs`, the order in which the formula first uses its variables. For several rows, write one complete row after the other and set `observationCount`.

## Building expressions against a search space

`ExpressionDraft.Build()` produces a standalone expression using draft-local symbols.
`Build(searchSpace)` instead resolves each draft term against the search space's
symbols, so the resulting nodes carry the origins that search-space-aware operators
expect. Resolution succeeds only when every unbound term has exactly one viable
symbol. Zero or multiple matches are an error rather than an arbitrary choice.
The search space must also contain the finished formula. Otherwise the error says what does not fit,
for example `The formula has 7 nodes, but the search space allows at most 5.`
`TryBuild` returns `false` in all these cases.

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
the compiled form. Without a schema, it reads one `double` per row for each variable. Pass the schema
of the training data for an expression over [categories](#categories), arrays or other types:

<<< ../../../test/HeuristicLib.Tests.Docs/Domains/CategoryDocumentationSpecs.cs#category-regressor{csharp}

An integer result becomes a `double`. The expression must give one number per row, or creating
the predictor fails.

`ToBounded(lower, upper)` constrains outputs.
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
