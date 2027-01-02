# Data and machine learning

Fit a predictor on training rows, then measure its predictions on held-out rows. Keep the target column separate from the inputs so the predictor sees only the features it will have when you use it.

The types on this page live in `HEAL.HeuristicLib.MachineLearning` for tabular values, predictors, metrics and scaling, and `HEAL.HeuristicLib.Numerics` for arrays, element types and descriptive and running statistics.

## Represent regression data

A `DataFrame` holds the inputs in named columns, and each column is a `Series<T>`. `RegressionData` pairs the inputs with a target column:

<<< ../../../test/HeuristicLib.Tests.Docs/Domains/DataDocumentationSpecs.cs#regression-data{csharp}

Here the first input row `[1, 2]` goes with target `5`. The second row `[3, 4]` goes with `11`. Keep this alignment when splitting data.

A `DataFrame` keeps immutable series in insertion order. Each column has a name and the same row count. Columns may have different element types, so read one with `Get<T>(name)`. The target must have the same number of rows. You decide which rows to reserve for validation or testing.

`new DataFrame(rowCount: 5)` has five rows and no columns. Use it for a model that needs no input, such as a constant.

### Store a vector or matrix per row

A column can also hold a vector, such as a spectrum, or a matrix, such as an image, in each row. All rows of a column have the same shape:

<<< ../../../test/HeuristicLib.Tests.Docs/Domains/DataDocumentationSpecs.cs#array-columns{csharp}

`Series.FromArray` creates such a column from a `double[,]` with one vector per row, or from a `double[,,]` with one matrix per row. `ValueShape` is the shape of a single row, here `[3]`. A column with one number per row has the shape `[]` and is called scalar.

| Column                            | Read one row    | Read all rows                                       |
| --------------------------------- | --------------- | --------------------------------------------------- |
| Scalar                            | `GetValue(row)` | `GetValues()`                                       |
| Vector, matrix or more dimensions | `GetArray(row)` | `GetArray()`, where the first index counts the rows |

`GetValue` and `GetValues` reject a column that is not scalar, even if its vectors have length one. A column taken from a data frame by name alone is read as `double`. Name any other element type, as in `data["count"].GetValue<int>(0)`.

`GetArray` returns a view that does not copy the values. The view is a `ReadOnlyTensorSpan<T>` of .NET, which cannot be stored in a field. Keep the column instead.

A [formula](/guide/domains/symbolic-regression#vectors-integers-and-boolean-values) and a [search](/guide/domains/symbolic-regression#search-over-arrays-and-boolean-values) can read such columns. A regression target must have one `double` per row. A table may contain other columns as long as no expression reads them.

### Store categories

A `CategoricalSeries` has one of a few names in each row, such as a machine or a color:

<<< ../../../test/HeuristicLib.Tests.Docs/Domains/CategoryDocumentationSpecs.cs#category-column{csharp}

Without a list, the categories are the different values in ordinal order, here `lathe` and `mill`. A category needs a name that is not empty and stands in the list only once. `Codes` has the position of the category of each row in `Categories`.

The codes only number the categories, so they are no values to calculate with. `GetValues` and `Get<int>` therefore reject such a column. Formulas have a [number for each category](/guide/domains/symbolic-regression#categories) instead.

A text column never becomes a category column by itself. Create a `CategoricalSeries` from its values, or [name the column](#choose-the-columns-of-a-file) when you read a file.

### Choose an element type

A column holds one of nine element types, which the enumeration `DType` lists:

| C# type    | `DType`    |
| ---------- | ---------- |
| `double`   | `Float64`  |
| `float`    | `Float32`  |
| `decimal`  | `Decimal`  |
| `int`      | `Int32`    |
| `long`     | `Int64`    |
| `bool`     | `Boolean`  |
| `string`   | `String`   |
| `DateTime` | `DateTime` |
| none       | `Category` |

`Series<T>` takes the C# type and reports the element type as `DType`. Creating a series of any other type fails. Only a `CategoricalSeries` has the type `Category`.

### Check that a table fits

`data.Schema` lists the columns of a table with name, element type and shape, but without values. You can also write a `DataSchema` by hand, before there is a table. This one asks for a number, a vector of 64 numbers and a Boolean value per row:

```csharp
new DataSchema([new("speed"), new("spectrum", shape: [64]), new("isActive", DType.Boolean)])
```

A category column lists its categories, as in `new("machine", ["lathe", "mill"])`.

Pass a schema to `Compile` to state the types of the columns that a formula reads. A compiled expression reports these columns as `RequiredInputs`. Compare them with a table before you use the model on it:

<<< ../../../test/HeuristicLib.Tests.Docs/Domains/DataDocumentationSpecs.cs#data-schema{csharp}

```
Column 'distance' is missing.
Column 'time' must have one Float64 per row, but has one Int32 per row.
```

A table fits if it has every listed column with the same element type and shape. It may have more columns, in any order. Values are never converted, so an `Int32` column does not fit where `Float64` is needed. A category column fits if the schema knows each of its categories. The table can know fewer and have them in another order.

`Matches(table)` answers yes or no. `ThrowIfMismatched(table)` throws an `ArgumentException` that lists every mismatch. Evaluating an expression, fitting its parameters and creating a `SymbolicRegressionProblem` report unsuitable columns in the same way.

### Work with arrays

`Series<T>.Data` holds the values of a column as an `NDArray<T>`, an immutable array with any number of dimensions. Create one yourself when the values are already in one block:

<<< ../../../test/HeuristicLib.Tests.Docs/Domains/DataDocumentationSpecs.cs#arrays{csharp}

The dimensions of an array have no special meaning. Only a column treats the first one as its rows. Selecting works along the first dimension, as in NumPy:

| Selection                | In NumPy        | Shape of the result |
| ------------------------ | --------------- | ------------------- |
| `history[1, 2]`          | `history[1, 2]` | a single element    |
| `history[1..]`           | `history[1:]`   | `[1, 3]`            |
| `history.GetSubarray(1)` | `history[1]`    | `[3]`               |

The last two share the values with `history`. An index in brackets needs one number for each dimension.

`NDArray<T>` stores data and has no arithmetic. Calculate with a `RealVector` or a `RealMatrix`.

## Load a CSV file and hold out test rows

`DataFrame.ReadCsv` expects a header row by default. There is no built-in split, so select the rows yourself:

<<< ../../../test/HeuristicLib.Tests.Docs/Domains/DataDocumentationSpecs.cs#csv-split{csharp}

Name the numeric columns, as here. `new("x0")` describes a column of `double` values. Without it, a column of whole numbers is read as `DType.Int32`, and a `SymbolicRegressor` without a [schema](/guide/domains/symbolic-regression#predictors) reads only `double` columns. If the rows are sorted, shuffle them before splitting. Keep a time series in order and test on its latest rows.

### Choose the columns of a file

Name only the columns whose type should not come from the values. To read later data with the same types, pass the schema of the training data. The file then needs every column of this schema, but a model needs only the columns that it reads, so select these:

<<< ../../../test/HeuristicLib.Tests.Docs/Domains/CategoryDocumentationSpecs.cs#csv-columns{csharp}

| Argument         | Columns of the result                      | Type of the columns                  |
| ---------------- | ------------------------------------------ | ------------------------------------ |
| none             | all                                        | found from the values                |
| `columns: [...]` | all, in the order of the file              | as listed, otherwise from the values |
| a `DataSchema`   | only those of the schema, and in its order | as in the schema                     |

`DType.Category` finds the categories in the file. A list of names accepts only these. Any other value is an error, and so is an empty one. The message names the column, the row and the value.

### Read other formats

Fields are separated by commas and numbers use a decimal point unless you say otherwise. For a file with semicolons and decimal commas, pass `delimiter: ';'` and a `culture` such as `new CultureInfo("de-DE")`.

## Estimators and predictors

<ConceptFlow :steps="[['Fit', 'Training inputs and targets'], ['Predict', 'Held-out inputs only'], ['Score', 'Predictions and held-out targets']]">

Fit once, then apply the same predictor to new rows. The metric compares each prediction with the target from that row.

</ConceptFlow>

An estimator turns training data into a predictor. The library defines the contract, `IEstimator<TTrainingData, TPredictor>`, but has no ready-made estimator. Implement `FitAsync`, for example around a [symbolic regression](/guide/domains/symbolic-regression) run. `estimator.Fit(trainingData, random)` then returns the predictor. A stochastic estimator uses the supplied [random generator](/guide/execution/randomness). Call `Predict` on the fitted predictor.

| Method                         | Where predictions go                                                            |
| ------------------------------ | ------------------------------------------------------------------------------- |
| `Predict(inputs)`              | A new series named by `PredictionName`                                          |
| `Predict(inputs, destination)` | A span you provide, with exactly one slot per input row for built-in regressors |

An `IRegressor` predicts `double` values. For example, `ToRegressor` turns an expression into a `SymbolicRegressor`. Here `model` is the best expression of a search on `trainingData`, such as `best.Candidate` in the [symbolic regression example](/examples/symbolic-regression#run-and-use-the-best-model). Score it on both parts of the data:

<<< ../../../test/HeuristicLib.Tests.Docs/Domains/DataDocumentationSpecs.cs#held-out-score{csharp}

A test score far below the training score means that the model does not generalize to new rows.

## Metrics

A metric scores predicted values against target values and declares through `Direction` whether lower or higher is better: `Metrics.MSE` is minimized and `Metrics.R2` is maximized. A metric does not know the problem that uses it, so the same metric serves any problem. A problem such as `SymbolicRegressionProblem` fills its objective vector with the scores of its metrics.

`IPredictionMetric<T>` compares predictions and targets of any element type `T`. `IRegressionMetric` is the `IPredictionMetric<double>` for regression, and the `Metrics` class offers the built-in ones. A regression metric is therefore a prediction metric, but not every prediction metric is a regression metric.

<<< ../../../test/HeuristicLib.Tests.Docs/Domains/DataDocumentationSpecs.cs#metrics{csharp}

```
MSE 1.2500
MAE 0.7500
R2  0.5349
```

| Metric              | Measures                                                         | Better |
| ------------------- | ---------------------------------------------------------------- | ------ |
| `MSE`               | Mean squared error                                               | Lower  |
| `RMSE`              | Square root of the mean squared error, in the unit of the target | Lower  |
| `NMSE`              | Squared error relative to always predicting the target mean      | Lower  |
| `MAE`               | Mean absolute error                                              | Lower  |
| `MaxAbsoluteError`  | Largest absolute error                                           | Lower  |
| `MeanLogError`      | Mean of `ln(1 + absolute error)`, which dampens outliers         | Lower  |
| `MeanRelativeError` | Mean of the absolute error divided by `1 + abs(target)`          | Lower  |
| `R2`                | Coefficient of determination, 1 for a perfect fit                | Higher |
| `PearsonR2`         | Squared correlation, which ignores a wrong scale or offset       | Higher |

`NMSE`, `R2` and `PearsonR2` are not meaningful for a constant target, which includes a single row. By default (`ForceFinite = true`, following scikit-learn), exact predictions score `1` for `R2` and `0` for `NMSE`, while imperfect predictions score `0` for `R2` and `1` for `NMSE`. Set `ForceFinite = false` on `R2ScoreMetric` or `NormalizedMeanSquaredErrorMetric` to get `NaN` for exact predictions and `-Infinity` (`R2`) or `+Infinity` (`NMSE`) for imperfect ones. `PearsonR2` returns `0`.

## Descriptive statistics

`DescriptiveStatistics` calculates one-shot summaries directly from spans:

<<< ../../../test/HeuristicLib.Tests.Docs/Domains/DataDocumentationSpecs.cs#descriptive-statistics{csharp}

```
mean                4
population variance 2
sample variance     2.6666666666666665
population skewness 0.0000
sample covariance   2.0000
```

The property names say how the sum is divided. Population variance divides by `Count`, sample variance and covariance by `Count - 1`. Sample skewness and kurtosis apply the matching finite-sample corrections. A statistic without enough observations is `double.NaN`. Paired calculations reject spans of different lengths.

When observations arrive one after another, use `RunningMean`, `RunningMeanVariance`, `RunningMoments` or `RunningCovariance`. They accept single values and spans, can be merged and reset, and do not store the observations. They are not thread-safe, so give each worker its own and merge at the end. Updates and merges use the one-pass formulas of Welford (1962), Chan et al. (1983) and Pébay (2008).

## Feature importance

Find out how much a fitted predictor relies on each input. `FeatureImportance` perturbs one feature at a time and observes how the metric changes. Shuffling the values of a feature gives the permutation importance of Breiman (2001):

<<< ../../../test/HeuristicLib.Tests.Docs/Domains/DataDocumentationSpecs.cs#feature-importance{csharp}

This call uses MSE, five repetitions and every `double` column with one number per row. **A positive importance always means that perturbing the feature made the metric worse**, whether the metric is minimized or maximized. The result also holds the baseline score and, for each feature, the values of the single repetitions with their mean and population standard deviation.

`Perturbation` lets you choose the metric and how values are replaced:

<<< ../../../test/HeuristicLib.Tests.Docs/Domains/DataDocumentationSpecs.cs#feature-perturbation{csharp}

`FeaturePerturbations` offers `Permutation`, `Mean`, `Median` and `Resampling(distribution)`. Without a distribution, resampling draws from a normal distribution with the feature's own mean and population standard deviation.

Other overloads accept any `IPredictor<T>` with a matching metric, or several metrics at once, which reuse the same predictions. To measure importance on some rows only, pass `RegressionData` that contains just those rows. Perturbing groups of features together and categorical features are not supported.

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

<<< ../../../test/HeuristicLib.Tests.Docs/Domains/DataDocumentationSpecs.cs#linear-scaling{csharp}

`Fit` minimizes the squared error on the values you pass. If all predictions are equal, it returns a zero slope and maps them to the target mean. `Apply` can write into the predictions themselves, but rejects spans that overlap partially.

To apply the fitted scaling to later predictions, wrap the regressor:

<<< ../../../test/HeuristicLib.Tests.Docs/Domains/DataDocumentationSpecs.cs#scaled-regressor{csharp}

In a search, set `useLinearScaling` on `SymbolicRegressionProblem`. It fits the scaling anew for each candidate and applies it before every regression metric. The expression itself does not change. The fit minimizes the squared error, so another metric such as the mean absolute error can get worse.

Continue with [Symbolic regression](/guide/domains/symbolic-regression) to train expressions from data or [Symbolic expressions](/guide/domains/symbolic-expressions) to build and inspect expression candidates directly.

## References

- Breiman, L. (2001). [Random forests](https://doi.org/10.1023/A:1010933404324). Machine Learning 45(1), 5–32.
- Chan, T. F., Golub, G. H. and LeVeque, R. J. (1983). [Algorithms for computing the sample variance: Analysis and recommendations](https://doi.org/10.1080/00031305.1983.10483115). The American Statistician 37(3), 242–247.
- Keijzer, M. (2003). [Improving symbolic regression with interval arithmetic and linear scaling](https://doi.org/10.1007/3-540-36599-0_7). Genetic Programming: 6th European Conference, EuroGP 2003, 70–82.
- Pébay, P. (2008). [Formulas for robust, one-pass parallel computation of covariances and arbitrary-order statistical moments](https://doi.org/10.2172/1028931). Technical report SAND2008-6212, Sandia National Laboratories.
- Welford, B. P. (1962). [Note on a method for calculating corrected sums of squares and products](https://doi.org/10.1080/00401706.1962.10490022). Technometrics 4(3), 419–420.
