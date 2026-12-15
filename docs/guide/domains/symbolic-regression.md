# Symbolic regression

Symbolic regression searches for an expression that predicts a target series from
input features. HeuristicLib composes it from parts that each own one concern:

| Part                             | Responsibility                                                                            |
| -------------------------------- | ----------------------------------------------------------------------------------------- |
| `ExpressionTree`                 | The immutable candidate. See [symbolic expressions](/guide/domains/symbolic-expressions). |
| `ExpressionTreeSearchSpace`      | Which expressions are valid: symbols, length, depth.                                      |
| Creators, crossover, mutators    | How new candidates are produced within that search space.                                 |
| `SymbolicRegressionProblem`      | Binds training data and metrics, and evaluates candidates.                                |
| `NumericParameterFittingRefiner` | Fits numeric parameters before evaluation.                                                |
| `SymbolicRegressor`              | The fitted predictor used after the search.                                               |

The genotype owns structure only. Search spaces and operators produce and validate
candidates. Evaluators and the problem score them without changing them.
Variation operators and refiners produce transformed candidates.

## Search space

An `ExpressionTreeSearchSpace` combines hard limits with the symbols a search may use:

```csharp
var searchSpace = new ExpressionTreeSearchSpace(
    maximumLength: 15,
    maximumDepth: 4,
    operations: Symbols.MinimalOperations,
    variables: ["x0", "x1"]);
```

`Symbols` exposes every built-in operation individually and three ready-made sets:
`MinimalOperations` (the four arithmetic operations), `DefaultOperations`, and
`AllOperations`. An overload takes explicit `ConstantSymbol` values, and further
overloads accept a symbol list directly with optional selection weights when some
symbols should be drawn more often than others.

### Symbols and numeric terminals

Every node keeps the `Symbol` it was created from. A symbol owns semantic identity,
arity, how the node compiles, how its payload is initialized, and how it is locally
perturbed. Symbol equality is value equality, not reference identity: two separately
constructed but equal symbols produce equal nodes, while symbols differing in
behavior-affecting configuration do not.

Numeric terminals come in two kinds:

- `Symbols.FixedConstant(value)` is a constant such as `pi`. It never local-mutates,
  though ordinary terminal replacement can still replace it. A fixed constant is _not_
  an evolvable constant with a zero-width distribution.
- `Symbols.Constant(initialDistribution, perturbation)` is an evolvable constant,
  sampled from its initial distribution when created and changed by local mutation
  afterwards. These are the values numeric parameter fitting adjusts.

Creation and local change are separate settings: an initial distribution samples
new values, a perturbation transforms an existing one. **Neither is a bound.** An
initial `UniformDoubleDistribution(-1, 1)` does not constrain what later mutation or parameter fitting
may reach. Hard value bounds are out of scope.

The perturbations derive from `NumericPerturbation`:

| Perturbation                                                   | Effect                                                             |
| -------------------------------------------------------------- | ------------------------------------------------------------------ |
| `AdditiveNumericPerturbation(deltaDistribution)`               | `value + delta`                                                    |
| `MultiplicativeNumericPerturbation(relativeDeltaDistribution)` | `value * (1 + delta)`, relative to the current value               |
| `ResampleNumericPerturbation(distribution)`                    | discard the value, sample the given distribution                   |
| `ResampleInitialNumericPerturbation()`                         | discard the value, sample the owning symbol's initial distribution |
| `ChooseNumericPerturbation(options)`                           | pick one perturbation by weight. Nestable                          |
| `ChainNumericPerturbation(stages)`                             | apply in sequence and change nothing if any stage is inapplicable  |

`NumericPerturbation.Default` chooses a `MultiplicativeNumericPerturbation` over
`UniformDoubleDistribution(-0.1, 0.1)` with weight `0.8` and a
`ResampleInitialNumericPerturbation` with weight `0.2`. `Symbols.Constant()` uses it
together with a `UniformDoubleDistribution(-1, 1)` initial distribution when neither is
supplied. The resampling branch
exists so an exact zero can escape an otherwise multiplicative step. Distributions
support weighted mixtures and may be nested.

A perturbation that samples a no-op still counts as success. It does not retry to force
a changed offspring.

Variable symbols own their allowed names and optional aligned selection weights, and
create nodes only from that set. Local variable perturbation samples uniformly from
the allowed names including the current one, so a symbol with a single allowed
variable perturbs to a valid no-op.

`LocalPerturbationMutator` chooses targets with `LocalPerturbationTargets.One`, `.All`,
or `.Each(probability)`, taken from one snapshot of eligible points so a node is
perturbed at most once per call.

`searchSpace.Contains(expression)` is the authoritative validity check. Containment
uses **aggregate coverage**: a candidate is contained when its operation semantics,
variable names, and constant kinds are covered by the configured symbols as a whole,
and when it respects the length and depth limits. A node does not need to originate
from a structurally identical symbol, so expressions built by different but
compatible configurations remain interchangeable. Selection weights and perturbation
settings are search guidance and do not affect containment.

## Operators

All symbolic-expression operators are typed over `ExpressionTree` and
`ExpressionTreeSearchSpace`, produce candidates that are valid by construction, and
never mutate their inputs.

### Creators

| Creator                        | Behavior                                                                                                                                  |
| ------------------------------ | ----------------------------------------------------------------------------------------------------------------------------------------- |
| `GrowTreeCreator`              | Samples any symbol that is structurally viable within the remaining length and depth budget, giving irregular shapes.                     |
| `FullTreeCreator`              | Keeps every leaf at one selected depth. Arities are constrained during creation, so no retries are needed.                                |
| `RampedHalfAndHalfTreeCreator` | Alternates full and grow creation across an inclusive depth range. The usual choice for initializing a population.                        |
| `BalancedTreeCreator`          | Expands randomly selected positions level by level toward a target length. `Irregularity` controls whether terminals may be chosen early. |
| `ProbabilisticTreeCreator`     | Luke's PTC2. Targets a requested length, drawn uniformly from the search-space range unless a distribution is supplied.                   |

Depth settings are nullable and inherit the search-space limits when left unset. An
explicit setting must stay feasible within those limits. A larger candidate domain
needs a larger search space, not a larger operator setting.

### Crossover and mutation

`SubtreeCrossover` selects one destination point and one valid donor without retry
loops. Its `InternalNodeProbability` defaults to uniform selection over all nodes.
Setting `0.9` gives the conventional Koza-style bias toward internal nodes.

| Mutator                    | Behavior                                                                                                                                                                     |
| -------------------------- | ---------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| `NodeReplacementMutator`   | Replaces a symbol while keeping the children, when arity allows.                                                                                                             |
| `SubtreeMutator`           | Replaces one occurrence with a freshly created subtree that fits the exact remaining budget.                                                                                 |
| `ShrinkSubtreeMutator`     | Replaces an operation occurrence with a terminal, so length strictly decreases.                                                                                              |
| `LocalPerturbationMutator` | Perturbs numeric and variable payloads. `One`, `All`, and `Each(probability)` select how many points are touched. The perturbation itself belongs to the originating symbol. |

Combine them with the general `ChoosePerItem` rather than a symbolic-expression
specific multi-mutator:

```csharp
Mutator = new ChoosePerItem<Mutation, ExpressionTree>(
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
variable occurrences, and `Complexity`. All three are minimized. `Complexity` scores
the tree recursively, from its leaves to its root:

- A variable scores 2 and any other terminal, such as a constant, scores 1.
- Negation keeps the score of its operand.
- Addition and subtraction add the scores of their operands.
- Multiplication and division score `(1 + left) * (1 + right)`.
- Exponential and logarithm score 2 raised to the score of their operand, and square
  root scores the cube of its operand's score.
- Any other operation scores 1 plus the scores of its operands.

Regression metrics are calculated once from one shared prediction vector and appear
before expression metrics in the objective vector. Either collection may be empty,
but not both. Multiple objectives use lexicographic total order by default while
their individual directions still govern dominance. The problem evaluates only its
bound training data. To predict on other data, use a [predictor](#predictors).

Set `useLinearScaling: true` to fit a least-squares slope and intercept for each
candidate evaluation. Scaling is applied to the predictions every metric sees and
leaves the genotype untouched, so it does not affect expression identity, length,
containment, mutation, or crossover. See [data and machine learning](/guide/domains/data-and-machine-learning#linear-scaling).

## Running a search

```csharp
var algorithm = GeneticAlgorithm.Create(
    new RampedHalfAndHalfTreeCreator(),
    new SubtreeCrossover(),
    ChoosePerItem.Create(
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
fits the evolvable constants of a candidate with Levenberg-Marquardt, using
automatic differentiation over the expression, and returns a **new** expression with
the fitted values applied. The fitted values are constants in the genotype and
parameters in the numerics.

Other tools call this constant optimization, as PySR and HeuristicLab do, or
parameter identification or parameter optimization. Those names help you find related
material, but API names here say numeric parameter fitting. Avoid calling it
coefficient optimization: a coefficient is a multiplicative factor, and
[linear scaling](/guide/domains/data-and-machine-learning#linear-scaling) is what fits
coefficients.

```csharp
Refiner = new NumericParameterFittingRefiner { MaximumIterations = 10 }
```

The algorithm applies it after creation and after final variation, immediately before
evaluation. Fixed constants are left alone. Structurally shared constant nodes at
different points are fitted as independent parameters. The source expression is never
modified.

`NumericParameterFittingRefiner` accepts any problem implementing
`IRegressionProblem<ExpressionTree, ExpressionTreeSearchSpace>`. That contract exposes
`TrainingData`; the refiner reads it on every fit. `SymbolicRegressionProblem` implements
it directly, and Experimental's `DynamicRegressionProblem` exposes its `CurrentData`
through the same contract. A dynamic run therefore fits against the active epoch.
An explicit `FittingData` setting remains fixed across epochs.

The GA's `Refiner` retains fitted candidates in the population. Experimental's
random-immigrant GA variants also refine initial candidates, offspring and immigrants
before evaluation. `ReevaluationInterceptor.Refiner` optionally refits survivors when
an epoch changes, retaining the new expressions before rescoring them. For generation
boundaries, apply the environment update before this interceptor so the next parent
selection sees scores and constants from the same environment.

LM's internal model and Jacobian evaluations do not advance the problem evaluation
counter. Record fitting iterations and runtime when comparing computational cost.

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

## Dynamic benchmark instances (Experimental)

`HEAL.HeuristicLib.Problems.Dynamic.Regression` in the Experimental package provides
`DynamicRegressionInstance` and `ConceptDriftSymbolicRegressionProblem`. An instance
contains fixed input columns, target expressions, a repeating sequence of target
indices, realized additive noise and generation provenance. The problem replaces all
labels at an epoch boundary. Inputs and noise remain fixed, and returning to a target
restores its dataset. Repeated target indices represent stationary intervals.

`DynamicRegressionBenchmarks` supplies three nonlinear target structures, plus a
polynomial control. Each drift family returns to earlier targets through an explicit
concept sequence.

| Factory                            | Initial target                                                   | Relevant inputs |
| ---------------------------------- | ---------------------------------------------------------------- | --------------- |
| `CreateFriedmanVariableDrift`      | Friedman's sine interaction, quadratic term and additive effects | 5               |
| `CreateOscillatoryProductDrift`    | `5 sin(2πx1) sin(2πx2) + 2x3`                                    | 3               |
| `CreateSaturatingInteractionDrift` | `10 aq(x1*x2, 3x3) + 5x4`, with `aq(a,b) = a/sqrt(1+b²)`         | 4               |

The alternate targets permute the roles of relevant variables. `changeStrength`
controls the interpolation toward the alternate function, and `epochsPerConcept`
controls how long each endpoint is held. `transitionEpochs = 0` gives abrupt changes;
positive values insert equally spaced interpolated target functions on the outward
and return paths. These are incremental function changes, not mixtures of old and
new labels within a dataset. Every epoch still has one ground-truth function.
Intermediate targets can differ in variance and expression complexity from either endpoint.

`irrelevantFeatureCount` adds independent uniform columns that never appear in a
target. Changing this count preserves the existing relevant inputs and realized noise
for a fixed seed and sample count. Friedman defaults to five distractors; both custom
nonlinear families also default to five. Generation parameters and the full target
sequence are included in the saved instance.

`CreateFriedmanStationary` and `CreatePolynomialStructuralDrift` provide controls.
The custom nonlinear families and epoch schedules do not reproduce published
FriedmanDrift generators. Scenario difficulty, signal-to-noise ratio and change
severity require separate evaluation. The analytic-quotient family needs that
operation, or an equivalent expression, in the candidate grammar.

Archive an instance using `DynamicRegressionInstanceJson.Serialize` and restore it
with `Deserialize`. Schema version 1 stores actual input and noise values and explicit
target syntax trees; replay does not regenerate data from the recorded seed. Supported
standard operations have stable format identifiers. Unknown operations and schema
versions are rejected. Constant values and variable names are preserved, while genotype
mutation settings and display names are omitted. This format is for benchmark targets,
rather than arbitrary evolved genotype persistence.

Create a fresh problem from the restored instance for each run. Supply the prediction
metric, candidate search space, epoch schedule and update policy separately, and record
those settings with the experiment results. Wrap the algorithm with `ApplyingIterationUpdates()` when
using `UpdatePolicy.AfterEachIteration`. Linear scaling is disabled so coefficient
changes remain part of the task. `CurrentTarget.ToRegressor()` supplies the current
ground-truth reference; noisy reference loss is not a mathematical lower bound.
