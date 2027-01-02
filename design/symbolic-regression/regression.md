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

Use `estimator.CreateProblem(data)` to bind the same domain settings for an explicit optimizer. A direct problem constructor accepts an existing space. Both paths share defaults, validation and scoring. The space enforces length, type and grammar. The problem defines the fitting policy. The algorithm decides when to run a refiner.

The estimator uses a genetic algorithm (GA) for one objective and NSGA-II for multiple objectives. Reporting another metric leaves the search unchanged. Rank eligible models by the problem's ordering. With error before length, length breaks error ties. Apply [explicit final checks](constraints.md#scores-during-search) when required. An explicit optimizer can choose another trade-off. [S1](acceptance.md#s1-ordinary-regression) separates identical problem behavior from identical search runs.

## Evaluation and calibration

```csharp
var problem = new SymbolicRegressionProblem(trainingData, searchSpace: space);
var scores = problem.Evaluate(candidate);
var predictor = problem.CreateModel(candidate);
var values = predictor.Predict(testInputs);
```

Bind ordered metrics once. `IMetric` carries direction. Keep prediction, expression and symbolic regression evaluation contracts separate. Reject ambiguous combinations. Reuse predictions across metrics through a temporary `ModelEvaluation`. Prepare expensive values only on request. Additional predictions must preserve borrowed rows. Retain neither borrowed buffers nor cancellation tokens in results.

Ordinary scalar regression defaults to MSE and least-squares linear scaling. For a raw expression z, the reported predictor is `a + b z`. On training rows, set b to covariance of z and y divided by variance of z, and a to mean(y) minus b times mean(z). For a finite constant z, use zero slope and the mean target. A negative slope reverses monotonicity. Check final behavior after scaling. Do not add scaling nodes to genetic length.

| Caller                                 | Calibration                                                                                               |
| -------------------------------------- | --------------------------------------------------------------------------------------------------------- |
| Raw expression or standalone tree fit  | Unscaled by default.                                                                                      |
| Scalar estimator or regression problem | Ordinary least squares on training rows by default. Disable scaling to preserve a fixed equation exactly. |
| `problem.FitParameters`                | Apply the problem policy on the fitting rows during optimization.                                         |
| `fit.ToRegressor()`                    | Reuse the calibration recorded in the fit result.                                                         |
| `problem.CreateModel(candidate)`       | Compute final calibration on training rows, even after a subset fit. Keep the candidate's coefficients.   |
| Multiple targets                       | Off by default. Enable independently per output.                                                          |

`SymbolicRegressor` freezes the expression, required inputs and optional scaling. Formatting, export and prediction describe the same rule. Never derive new scaling from prediction data. Adding a shape metric leaves the scaling policy unchanged. [Constrained calibration](constraints.md#scores-during-search) is an explicit operation on a fixed expression.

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
- Use `ParameterFittingProblem` when an existing real-vector algorithm should optimize the selected coefficients of a fixed expression. Give it the same bounds, coordinate order and residuals. Test that installing the resulting vector once yields the same loss. Keep direct numerical solves available for repeated GP fits.

## Categorical and multi-target models

Keep the categories of the training data and match new data [by name](execution.md#category-columns). `Parameter(by: column)` has one number for each category, and `Symbols.Defaults` adds one for each category column. Fitting adjusts each number to the rows of its category and uses the ordinary solver. It groups the rows by the category. With several category columns, there would be a group for each combination, so the chosen number of each row becomes an input of one shared program instead. A number that the formula uses more than once stays in the groups. A category without training rows keeps its start. Unknown categories in new data are an error.

`MultiTargetRegressionData` has separate input and target frames. Bind scalar numerical targets by exact name. `MultiTargetSymbolicRegressionProblem` shares the tree and operators. Support joint fitting and ordered individual or aggregated metrics. Default to equally weighted mean normalized MSE. Specify and test constant-target handling. Output scaling is independently configurable and off by default. `IMultiTargetRegressor` and `MultiTargetSymbolicRegressor` expose joint prediction and `ForTarget(name)`. See [multiple outputs](templates.md).

## Estimator integration

Resolve the following caller syntax in [milestone 8](implementation.md#m8-integrate-the-public-workflows) using the working search and template APIs. Keep a plain constructor and a single vocabulary argument.

1. **Add one operation before training.** Fit the same configuration to two schemas, one with a vector column. Each fit must add the requested operation to the defaults appropriate to its selected inputs. Compare against the explicit [known-schema catalogue](search.md#specify-the-language-once). An explicit complete list remains exact.
2. **Restrict one learned function.** Match the [explicit template](templates.md#one-stored-body-per-learned-function) with a grammar on f only. For joint cap 9, changing local caps from (7, 5) to (7, 7) must change whether lengths (1, 7) are legal. Keep those policies independent of declaration identity.

Both tests must work without configuring an optimizer on the estimator. Document the default algorithm settings and the outcome of an unsuccessful strict model selection alongside the integrated examples.
