# Data and machine learning

Fit a predictor on training rows, then measure its predictions on held-out rows. Keep the target column separate from the inputs so the predictor sees only the features it will have when you use it.

The types on this page live in `HEAL.HeuristicLib.Data` for tabular values, `HEAL.HeuristicLib.MachineLearning` for predictors, metrics and scaling, and `HEAL.HeuristicLib.Numerics` for descriptive and running statistics.

## Represent regression data

HeuristicLib represents tabular inputs with `DataFrame` and typed columns with
`Series<T>`. Regression data binds one input frame to a named `Series<double>`
target:

```csharp
var data = new RegressionData(
    DataFrame.FromMatrix(
        ["x0", "x1"],
        new double[,]
        {
            { 1.0, 2.0 },
            { 3.0, 4.0 }
        }),
    new Series<double>("target", [5.0, 11.0]));
```

Here the first input row `[1, 2]` goes with target `5`. The second row `[3, 4]` goes with `11`. Keep this alignment when splitting data.

A `DataFrame` keeps immutable series in insertion order. Each column has a name and the same row count. Columns may have different element types, so read one with `Get<T>(name)`. The target must have the same number of rows. You decide which rows to reserve for validation or testing.

## Estimators and predictors

<ConceptFlow :steps="[['Fit', 'Training inputs and targets'], ['Predict', 'Held-out inputs only'], ['Score', 'Predictions and held-out targets']]">

Fit once, then apply the same predictor to new rows. The metric compares each prediction with the target from that row.

</ConceptFlow>

`estimator.Fit(trainingData, random)` returns a predictor. A stochastic estimator uses the supplied [random generator](/guide/execution/randomness). Call `Predict` on the fitted predictor.

| Method                         | Where predictions go                                                            |
| ------------------------------ | ------------------------------------------------------------------------------- |
| `Predict(inputs)`              | A new series named by `PredictionName`                                          |
| `Predict(inputs, destination)` | A span you provide, with exactly one slot per input row for built-in regressors |

An `IRegressor` predicts `double` values. For example, `ToRegressor` turns an expression into a `SymbolicRegressor`.

## Metrics

A metric scores predicted values against target values and declares through `Direction` whether lower or higher is better: `Metrics.MSE` is minimized and `Metrics.R2` is maximized. A metric does not know the problem that uses it, so the same metric serves any problem. A problem such as `SymbolicRegressionProblem` fills its objective vector with the scores of its metrics.

`IPredictionMetric<T>` compares predictions and targets of any element type `T`. `IRegressionMetric` is the `IPredictionMetric<double>` for regression, and the `Metrics` class offers the built-in ones. A regression metric is therefore a prediction metric, but not every prediction metric is a regression metric.

## Descriptive statistics

`DescriptiveStatistics` calculates one-shot summaries directly from spans:

```csharp
ReadOnlySpan<double> values = [2.0, 4.0, 4.0, 6.0];
ReadOnlySpan<double> otherValues = [1.0, 2.0, 3.0, 4.0];

double mean = DescriptiveStatistics.Mean(values);
MeanVarianceStatistics variance = DescriptiveStatistics.MeanVariance(values);
MomentStatistics moments = DescriptiveStatistics.Moments(values);
CovarianceStatistics covariance = DescriptiveStatistics.Covariance(values, otherValues);

Console.WriteLine($"mean                {mean}");
Console.WriteLine($"population variance {variance.PopulationVariance}");
Console.WriteLine($"sample variance     {variance.SampleVariance}");
Console.WriteLine($"population skewness {moments.PopulationSkewness:F4}");
Console.WriteLine($"sample covariance   {covariance.SampleCovariance:F4}");
```

```
mean                4
population variance 2
sample variance     2.6666666666666665
population skewness 0.0000
sample covariance   2.0000
```

The two variances differ because one divides by `Count` and the other by `Count - 1`, which is the distinction the property names carry. Every composite result exposes both, so you choose at the point of use instead of at the point of calculation.

Composite results expose `Count` so they remain meaningful after the source
span is no longer available. `Count` is a `long` because running statistics can
merge multiple batches even though one span is limited to `int` length.

Population properties divide by `Count`. Sample variance and covariance divide
by `Count - 1`. Sample skewness and kurtosis apply their corresponding
finite-sample corrections. A statistic returns `double.NaN` when it is not
defined, including empty input and sample statistics with too few observations.
Paired calculations reject spans with different lengths.

Use `RunningMean`, `RunningMeanVariance`, `RunningMoments`, and
`RunningCovariance` when observations arrive incrementally. These mutable,
non-thread-safe accumulators support individual observations, span batches,
merging independent accumulators, and resetting. Batch updates use the same
centered calculations as the one-shot API and do not retain observations. They
update the moments one observation at a time (Welford, 1962; Pébay, 2008) and
merge accumulators with pairwise formulas (Chan et al., 1983; Pébay, 2008).

## Feature importance

`FeatureImportance` measures how much a fitted predictor relies on each input feature
by perturbing one feature at a time and observing how the metric changes. Permuting
the values of a feature is the permutation importance of Breiman (2001):

```csharp
FeatureImportanceResults results = FeatureImportance.Permutation(regressor, data, random);
```

The simple entry point uses MSE, five repetitions, and every numeric input feature.
Generic overloads accept any `IPredictor<T>` with a matching `IPredictionMetric<T>`,
and a multi-metric overload reuses one baseline prediction and each perturbed
prediction across all metrics.

`Perturbation` takes an explicit replacement policy instead of assuming permutation:

```csharp
var results = FeatureImportance.Perturbation(
    regressor, data, random, Metrics.MSE, FeaturePerturbations.Median);
```

`FeaturePerturbations` offers `Permutation`, `Mean`, `Median`, and
`Resampling(distribution)`. Resampling without an explicit distribution derives a
normal distribution from each feature's own mean and population standard deviation.

**Positive importance always means perturbing the feature made the metric worse**,
whether the metric is minimized or maximized. `FeatureImportanceResults` holds the
baseline plus one `FeatureImportanceResult` per feature, each retaining the raw
perturbed metric and importance values alongside their mean and population standard
deviation.

To estimate importance on a subset of rows, pass a `DataFrame` that contains only
those rows. Features are perturbed one at a time and sequentially. Grouped features
and categorical perturbation are not supported.

## Linear scaling

Least-squares linear scaling (Keijzer, 2003) fits an affine transformation of raw predictions:

```text
scaled = slope * prediction + intercept
```

<script setup>
import LinearScaling from "../../.vitepress/theme/figures/LinearScaling.vue";
</script>

<LinearScaling>

The five dots are the targets from the [Python example](/examples/python-symbolic-regression#check-the-predictions). The line is a possible expression. Halving its predictions and adding 1.5 fits every point while leaving the tree unchanged.

</LinearScaling>

Use the span API when predictions are already available:

```csharp
LinearScalingParameters parameters = LinearScaling.Fit(predictions, targets);
LinearScaling.Apply(predictions, parameters, scaledPredictions);
```

`Fit` minimizes squared error on the supplied observations. If every raw
prediction is equal, it returns a zero slope and maps all predictions to the
target mean. `Apply` accepts a separate destination or the same span for an
in-place transformation. Partially overlapping spans are rejected.

To retain fitted scaling for later prediction, decorate an `IRegressor`:

```csharp
LinearlyScaledRegressor scaled = regressor.FitLinearScaling(trainingData);
Series<double> predictions = scaled.Predict(testInputs);
```

Enabling `useLinearScaling` on `SymbolicRegressionProblem` fits one
least-squares transformation for each candidate evaluation and applies the same
scaled predictions to every configured regression metric. Scaling does not
modify the expression genotype and therefore does not affect expression
identity, length, containment, mutation, or crossover.

Least-squares scaling is authoritative when enabled even if the problem also
uses metrics such as mean absolute error. It minimizes squared error and is not
guaranteed to improve every other metric. Non-finite observations follow normal
IEEE floating-point propagation. A broader invalid-prediction policy remains a
separate problem-evaluation concern.

Continue with [Symbolic regression](/guide/domains/symbolic-regression) to train expressions from data or [Symbolic expressions](/guide/domains/symbolic-expressions) to build and inspect expression candidates directly.

## References

- Breiman, L. (2001). [Random forests](https://doi.org/10.1023/A:1010933404324). Machine Learning 45(1), 5–32.
- Chan, T. F., Golub, G. H. and LeVeque, R. J. (1983). [Algorithms for computing the sample variance: Analysis and recommendations](https://doi.org/10.1080/00031305.1983.10483115). The American Statistician 37(3), 242–247.
- Keijzer, M. (2003). [Improving symbolic regression with interval arithmetic and linear scaling](https://doi.org/10.1007/3-540-36599-0_7). Genetic Programming: 6th European Conference, EuroGP 2003, 70–82.
- Pébay, P. (2008). [Formulas for robust, one-pass parallel computation of covariances and arbitrary-order statistical moments](https://doi.org/10.2172/1028931). Technical report SAND2008-6212, Sandia National Laboratories.
- Welford, B. P. (1962). [Note on a method for calculating corrected sums of squares and products](https://doi.org/10.1080/00401706.1962.10490022). Technometrics 4(3), 419–420.
