# Regression, fitting and prediction

[Overview](README.md) · [Parameter identity](expressions.md) · [Model requirements](constraints.md)

## Two callers, one binding path

```csharp
var estimator = new SymbolicRegressionEstimator(
    features: ["temperature", "pressure"],
    maximumLength: 50,
    useLinearScaling: true);
var smaller = estimator with { MaximumLength = 15 };
var model = smaller.Fit(trainingData, random);
```

Keep a plain constructor with meaningful optional arguments. Expose domain settings such as features, vocabulary, complexity limits, grammar, dimensions, shape rules, fitting policy, metrics and scaling. Keep the concrete search space, its construction callback and algorithm settings out of the estimator. Do not introduce a second search configuration type. An ordinary configuration remains reusable across fits. No training rows, mutable execution state, random generator or last fitted model belong on it.

On each fit, resolve selected inputs in order. With no selection use all columns of the input frame, excluding the separately supplied target. Reject duplicates, missing columns and unsupported types. Do not guess which numeric columns are IDs or copies of the target. Derive result requirements from the target. A numerical scalar target permits fractional predictions. Infer defaults after selecting features. Never extend an explicit symbol list behind the caller's back.

An optimization caller can use `CreateProblem(data)` or construct a problem directly. Share binding, defaults and validation. Keep length and grammar semantics in the space. The ML path selects a GA for one objective and NSGA-II for multiple objectives. Reporting another metric must not change the search. Use the problem's ordering to choose one eligible model. With error before length, length breaks error ties. Keep alternative trade-off selection available through the optimization route.

## Evaluation and calibration

```csharp
var problem = new SymbolicRegressionProblem(trainingData, searchSpace: space);
var scores = problem.Evaluate(candidate);
var predictor = problem.CreateModel(candidate);
var values = predictor.Predict(testInputs);
```

Bind ordered metrics once. `IMetric` carries direction. Keep prediction, expression and symbolic regression evaluation contracts separate. Reject ambiguous combinations. Reuse predictions across metrics through a temporary `ModelEvaluation`. Prepare expensive values only on request. Additional predictions must preserve borrowed rows. Retain neither borrowed buffers nor cancellation tokens in results.

Ordinary scalar regression defaults to MSE and least-squares linear scaling. For a raw expression z, the reported predictor is `a + b z`. On training rows, set b to covariance of z and y divided by variance of z, and a to mean(y) minus b times mean(z). For a finite constant z, use zero slope and the mean target. A negative slope reverses monotonicity. Check final behavior after scaling. Do not add scaling nodes to genetic length.

Raw expression evaluation and standalone fitting default to the unscaled equation. Explicitly disable scaling for a fixed equation whose output must stay exact. Recalibrate on training data after a fit on a subset. `CreateModel` retains calibration without another parameter solve. `SymbolicRegressor` keeps the expression, required inputs and optional scaling. Formatting, export and prediction describe the same rule. Never derive new scaling from prediction data.

## Explicit parameter fitting

```csharp
var fit = problem.FitParameters(candidate);
var refined = fit.Expression;
var fitted = fit.ToRegressor();
```

- Share the mathematical implementation among `tree.FitParameters(data)`, problem fitting and `NumericParameterFittingRefiner`. Refinement returns an immutable replacement. Acceptance checks are composable. Budgeted evaluation follows the evaluator role.
- Use the selected continuous coordinates in canonical order. Exclude equal bounds and leave integer and structural values unchanged. Fit multiple targeted bodies jointly against the complete residuals. Preserve all unselected bindings. One shared coefficient contributes one Jacobian column.
- Default to bound-aware Levenberg–Marquardt. Prepare reverse differentiation for active paths only. Sum repeated uses, reduce broadcast gradients, route selected branches and differentiate the fitted output transform where defined. Supply blockwise residuals and Jacobians. Diagnose missing derivatives or discrete active dependencies. No silent numerical fallback.
- Provide derivative-free coordinate search with an evaluation limit and configurable initial steps. Count attempted trials. Keep the best feasible values. On numerical failure preserve the original candidate. Respect cancellation.
- A `ParameterFittingProblem` can expose the same mathematics to ordinary real-vector algorithms. `solver.AsAlgorithm(creator)` lets coordinate search reuse its strategy with ordinary run infrastructure. Keep the small direct path for repeated GP fits.
- Optional variable projection eliminates eligible unbounded linear coordinates in unscaled fits. Account for shared identities and dependent columns. Retain the specialized scaling calculation. Never infer linearity from a single observed trial.

## Categorical and multi-target models

Freeze categorical label mappings at training. Bind by label across reordered codes. Use one `CategoricalParameterSymbol` over eligible columns with weighted selection per occurrence. Named bindings select one categorical input. A group is one structural terminal with adjacent independently tunable coordinates, a shared physical dimension and no imposed parameter-count maximum. Preserve absent levels on subsets. Reject unknown prediction labels by default.

`MultiTargetRegressionData` has separate input and target frames. Bind scalar numerical targets by exact name. `MultiTargetSymbolicRegressionProblem` shares the tree and operators. Support joint fitting and ordered individual or aggregated metrics. Default to equally weighted mean normalized MSE. Specify and test constant-target handling. Output scaling is independently configurable and off by default. `IMultiTargetRegressor` and `MultiTargetSymbolicRegressor` expose joint prediction and `ForTarget(name)`. See [multiple outputs](templates.md).

## Integration details to settle in code

Keep a single vocabulary argument. Demonstrate extension of inferred defaults before columns are known and local template restrictions without exposing optimization machinery. These two examples still need integrated caller tests. The explicit space and template routes already define the intended mathematics. Do not mask a missing capability with a second conflicting option.
