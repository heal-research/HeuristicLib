using System.Globalization;
using HEAL.HeuristicLib.MachineLearning;
using HEAL.HeuristicLib.Numerics;
using HEAL.HeuristicLib.SymbolicRegression;

namespace HEAL.HeuristicLib.Tests.Docs.Domains;

public sealed class DataDocumentationSpecs
{
    [Fact]
    public void RegressionDataBindsInputsToATarget()
    {
        #region regression-data
        var data = new RegressionData(
            DataFrame.FromMatrix(
                ["x0", "x1"],
                new double[,]
                {
                    { 1.0, 2.0 },
                    { 3.0, 4.0 }
                }),
            new Series<double>("target", [5.0, 11.0]));
        #endregion regression-data

        data.RowCount.ShouldBe(2);
        data.Inputs.Get<double>("x1").GetValues().ToArray().ShouldBe([2.0, 4.0]);
        data.Target.GetValues().ToArray().ShouldBe([5.0, 11.0]);
    }

    [Fact]
    public void AColumnHoldsAVectorPerRow()
    {
        #region array-columns
        var measurements = new DataFrame(
        [
            new Series<double>("temperature", [20.5, 21.0]),
            Series.FromRows("spectrum", [[0.1, 0.4, 0.3], [0.2, 0.5, 0.1]])
        ]);

        var secondTemperature = measurements["temperature"].GetValue(1);
        var secondSpectrum = measurements["spectrum"].GetArray(1);
        var peak = secondSpectrum[1];
        #endregion array-columns

        secondTemperature.ShouldBe(21.0);
        secondSpectrum.Lengths.ToArray().ShouldBe([3]);
        peak.ShouldBe(0.5);
        measurements["spectrum"].ValueShape.ShouldBe([3]);
    }

    [Fact]
    public void ASchemaTellsWhichColumnsAModelNeeds()
    {
        #region data-schema
        var model = InfixExpressionParser.Parse("distance / time").Compile();
        var newRows = new DataFrame(
        [
            new Series<int>("time", [2, 4]),
            new Series<string>("driver", ["A", "B"])
        ]);

        foreach (var mismatch in model.RequiredInputs.FindMismatches(newRows))
            Console.WriteLine(mismatch);
        #endregion data-schema

        // The page quotes this output.
        PrintedOutput.Lines().ShouldBe([
            "Column 'distance' is missing.",
            "Column 'time' must have one Float64 per row, but has one Int32 per row."
        ]);
        model.RequiredInputs.ShouldBe(new DataSchema([new("distance"), new("time")]));
        Should.Throw<ArgumentException>(() => model.Evaluate(newRows)).Message.ShouldContain("'distance' is missing. Column 'time'");
        newRows.Schema.ShouldBe(new DataSchema([new("time", DType.Int32), new("driver", DType.String)]));
    }

    [Fact]
    public void AnArrayIsReadSlicedAndUsedAsAColumn()
    {
        #region arrays
        // Two rows of three values, one row after the other.
        var history = new NDArray<double>([2, 3], [1, 2, 3, 4, 5, 6]);

        var last = history[1, ^1];
        var secondRow = history[1..];
        var secondVector = history.GetSubarray(1);
        var column = new Series<double>("history", history);
        #endregion arrays

        last.ShouldBe(6);
        secondRow.Shape.ShouldBe([1, 3]);
        secondVector.ShouldBe(new NDArray<double>([4, 5, 6]));
        column.Count.ShouldBe(2);
    }

    [Fact]
    public void ACsvFileIsReadAndSplitIntoTrainingAndTestRows()
    {
        var path = Path.GetTempFileName();
        File.WriteAllLines(path, ["x0,x1,target", "1,2,5", "3,4,11", "5,6,17", "7,8,23", "9,10,29"]);

        try
        {
            #region csv-split
            var table = DataFrame.ReadCsv(path, dataTypes: [DType.Float64, DType.Float64, DType.Float64]);

            // The first 80 percent of the rows train the model, the rest test it.
            var trainingRows = table.RowCount * 8 / 10;
            var trainingData = SelectRows(..trainingRows);
            var testData = SelectRows(trainingRows..);

            RegressionData SelectRows(Range rows)
            {
                var columns = table.Columns.Cast<Series<double>>()
                    .Select(column => new Series<double>(column.Name, column.Data[rows]))
                    .ToList();

                return new RegressionData(
                    new DataFrame(columns.Where(column => column.Name != "target")),
                    columns.Single(column => column.Name == "target"));
            }
            #endregion csv-split

            trainingData.RowCount.ShouldBe(4);
            trainingData.Inputs.Columns.Select(column => column.Name).ShouldBe(["x0", "x1"]);
            testData.Inputs.Get<double>("x1").GetValues().ToArray().ShouldBe([10.0]);
            testData.Target.GetValues().ToArray().ShouldBe([29.0]);

            // Without data types, whole numbers become an int column.
            DataFrame.ReadCsv(path)["x0"].DType.ShouldBe(DType.Int32);

            File.WriteAllLines(path, ["x0;target", "1,5;2,25"]);
            DataFrame.ReadCsv(path, delimiter: ';', culture: new CultureInfo("de-DE"))["target"].GetValue(0).ShouldBe(2.25);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void AMetricComparesPredictionsWithTargets()
    {
        // The page shows the output of an invariant-culture console.
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;

        #region metrics
        double[] predictions = [1, 2, 3, 4];
        double[] targets = [2, 2, 3, 6];

        Console.WriteLine($"MSE {Metrics.MSE.Evaluate(predictions, targets):F4}");
        Console.WriteLine($"MAE {Metrics.MAE.Evaluate(predictions, targets):F4}");
        Console.WriteLine($"R2  {Metrics.R2.Evaluate(predictions, targets):F4}");
        #endregion metrics

        // The page quotes this output.
        PrintedOutput.Lines().ShouldBe(["MSE 1.2500", "MAE 0.7500", "R2  0.5349"]);

        // The directions and definitions in the table of the page.
        IRegressionMetric[] minimized =
        [
            Metrics.MSE, Metrics.RMSE, Metrics.MAE, Metrics.MaxAbsoluteError, Metrics.MeanLogError, Metrics.MeanRelativeError, Metrics.NMSE
        ];
        minimized.ShouldAllBe(metric => metric.Direction == ObjectiveDirection.Minimize);
        Metrics.R2.Direction.ShouldBe(ObjectiveDirection.Maximize);
        Metrics.PearsonR2.Direction.ShouldBe(ObjectiveDirection.Maximize);
        Metrics.RMSE.Evaluate(predictions, targets).ShouldBe(Math.Sqrt(1.25), tolerance: 1e-12);
        Metrics.MaxAbsoluteError.Evaluate(predictions, targets).ShouldBe(2);
        Metrics.MeanLogError.Evaluate(predictions, targets).ShouldBe((Math.Log(2) + Math.Log(3)) / 4, tolerance: 1e-12);
        Metrics.MeanRelativeError.Evaluate(predictions, targets).ShouldBe((1.0 / 3 + 2.0 / 7) / 4, tolerance: 1e-12);
        Metrics.NMSE.Evaluate(predictions, targets).ShouldBe(1 - Metrics.R2.Evaluate(predictions, targets), tolerance: 1e-12);
        Metrics.PearsonR2.Evaluate([10, 20, 30, 40], [1, 2, 3, 4]).ShouldBe(1, tolerance: 1e-12);

        Metrics.PearsonR2.Evaluate([1, 2, 3], [2, 2, 2]).ShouldBe(0);
        Metrics.R2.Evaluate([1, 2, 3], [2, 2, 2]).ShouldBe(0);
        Metrics.R2.Evaluate([2, 2, 2], [2, 2, 2]).ShouldBe(1);
        Metrics.NMSE.Evaluate([1, 2, 3], [2, 2, 2]).ShouldBe(1);
        Metrics.NMSE.Evaluate([2, 2, 2], [2, 2, 2]).ShouldBe(0);
        // A single row is a constant target.
        Metrics.R2.Evaluate([1], [2]).ShouldBe(0);
        Metrics.R2.Evaluate([2], [2]).ShouldBe(1);
        Metrics.NMSE.Evaluate([1], [2]).ShouldBe(1);
        Metrics.NMSE.Evaluate([2], [2]).ShouldBe(0);
        new R2ScoreMetric { ForceFinite = false }.Evaluate([1, 2, 3], [2, 2, 2]).ShouldBe(double.NegativeInfinity);
        new R2ScoreMetric { ForceFinite = false }.Evaluate([2, 2, 2], [2, 2, 2]).ShouldBe(double.NaN);
        new NormalizedMeanSquaredErrorMetric { ForceFinite = false }.Evaluate([1, 2, 3], [2, 2, 2]).ShouldBe(double.PositiveInfinity);
        new NormalizedMeanSquaredErrorMetric { ForceFinite = false }.Evaluate([2, 2, 2], [2, 2, 2]).ShouldBe(double.NaN);
    }

    [Fact]
    public void DescriptiveStatisticsPrintTheQuotedValues()
    {
        // The page shows the output of an invariant-culture console.
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;

        #region descriptive-statistics
        ReadOnlySpan<double> values = [2.0, 4.0, 4.0, 6.0];
        ReadOnlySpan<double> otherValues = [1.0, 2.0, 3.0, 4.0];

        var mean = DescriptiveStatistics.Mean(values);
        var variance = DescriptiveStatistics.MeanVariance(values);
        var moments = DescriptiveStatistics.Moments(values);
        var covariance = DescriptiveStatistics.Covariance(values, otherValues);

        Console.WriteLine($"mean                {mean}");
        Console.WriteLine($"population variance {variance.PopulationVariance}");
        Console.WriteLine($"sample variance     {variance.SampleVariance}");
        Console.WriteLine($"population skewness {moments.PopulationSkewness:F4}");
        Console.WriteLine($"sample covariance   {covariance.SampleCovariance:F4}");
        #endregion descriptive-statistics

        // The page quotes this output.
        PrintedOutput.Lines().ShouldBe([
            "mean                4",
            "population variance 2",
            "sample variance     2.6666666666666665",
            "population skewness 0.0000",
            "sample covariance   2.0000"
        ]);
    }

    [Fact]
    public void FeatureImportanceFindsTheFeatureTheModelUses()
    {
        var regressor = InfixExpressionParser.Parse("2 * x0").ToRegressor();
        var data = new RegressionData(
            DataFrame.FromMatrix(["x0", "x1"], new double[,] { { 1, 5 }, { 2, 3 }, { 3, 9 }, { 4, 1 } }),
            new Series<double>("target", [2.0, 4.0, 6.0, 8.0]));
        var random = RandomNumberGenerator.Create(seed: 1);

        #region feature-importance
        var importance = FeatureImportance.Permutation(regressor, data, random);

        foreach (var feature in importance.Features)
        {
            Console.WriteLine($"{feature.FeatureName}: {feature.MeanImportance}");
        }
        #endregion feature-importance

        #region feature-perturbation
        var medianImportance = FeatureImportance.Perturbation(
            regressor, data, random, Metrics.MSE, FeaturePerturbations.Median);
        #endregion feature-perturbation

        foreach (var results in new[] { importance, medianImportance })
        {
            results.Features.Length.ShouldBe(2);
            results.Features[0].MeanImportance.ShouldBeGreaterThan(0);
            results.Features[1].MeanImportance.ShouldBe(0);
        }
    }

    [Fact]
    public void AModelIsScoredOnTrainingAndTestRows()
    {
        // The page shows the output of an invariant-culture console.
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        var model = InfixExpressionParser.Parse("2 * x0");
        var trainingData = new RegressionData(DataFrame.FromMatrix(["x0"], new double[,] { { 1 }, { 2 }, { 3 } }), new Series<double>("target", [2, 4, 6]));
        var testData = new RegressionData(DataFrame.FromMatrix(["x0"], new double[,] { { 4 }, { 5 }, { 6 } }), new Series<double>("target", [8, 10, 13]));

        #region held-out-score
        var regressor = model.ToRegressor();

        foreach (var (part, rows) in new[] { ("Training", trainingData), ("Test", testData) })
        {
            var predictions = regressor.Predict(rows.Inputs);
            Console.WriteLine($"{part} R2: {Metrics.R2.Evaluate(predictions, rows.Target):F4}");
        }
        #endregion held-out-score

        // Test targets have mean 31/3 and total sum of squares 38/3, and one prediction is off by 1: 1 - 3/38.
        PrintedOutput.Lines().ShouldBe(["Training R2: 1.0000", "Test R2: 0.9211"]);
    }

    [Fact]
    public void LinearScalingFitsAnAffineTransformation()
    {
        double[] predictions = [1, 2, 3, 4];
        double[] targets = [2, 2.5, 3, 3.5];
        var scaledPredictions = new double[4];

        #region linear-scaling
        var parameters = LinearScaling.Fit(predictions, targets);
        LinearScaling.Apply(predictions, parameters, scaledPredictions);
        #endregion linear-scaling

        scaledPredictions.ShouldBe(targets, tolerance: 1e-12);

        var regressor = InfixExpressionParser.Parse("x0").ToRegressor();
        var trainingData = new RegressionData(DataFrame.FromMatrix(["x0"], new double[,] { { 1 }, { 2 }, { 3 }, { 4 } }), new Series<double>("target", targets));
        var testInputs = DataFrame.FromMatrix(["x0"], new double[,] { { 7 } });

        #region scaled-regressor
        var scaled = regressor.FitLinearScaling(trainingData);
        var testPredictions = scaled.Predict(testInputs);
        #endregion scaled-regressor

        testPredictions.GetValues().ToArray().ShouldBe([5.0], tolerance: 1e-12);
    }
}
