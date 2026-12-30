using HEAL.HeuristicLib.MachineLearning;
using HEAL.HeuristicLib.Numerics;
using HEAL.HeuristicLib.SymbolicRegression;

namespace HEAL.HeuristicLib.Tests.ApiUsageSpecs.MachineLearning;

public sealed class ArrayColumnSpecs
{
    [Fact]
    public void ATableCombinesNumbersVectorsAndMatrices()
    {
        double[] temperatures = [20.5, 21.0];
        double[,] histories = { { 1, 2, 3 }, { 4, 5, 6 } };
        int[,,] images = { { { 1, 2 }, { 3, 4 } }, { { 5, 6 }, { 7, 8 } } };
        var data = new DataFrame(
        [
            new Series<double>("temperature", temperatures),
            Series.FromArray("history", histories),
            Series.FromArray("image", images),
            new Series<bool>("enabled", [true, false])
        ]);

        // A column taken by name alone is read as double. Other element types are named.
        var temperature = data["temperature"].GetValue(1);
        var history = data["history"].GetArray(1);
        var enabled = data["enabled"].GetValue<bool>(1);
        var pixel = data["image"].GetArray<int>(1)[0, 1];

        temperature.ShouldBe(21.0);
        history[2].ShouldBe(6);
        enabled.ShouldBeFalse();
        pixel.ShouldBe(6);
        data["image"].ValueShape.ShouldBe([2, 2]);
    }

    [Fact]
    public void AWholeColumnIsReadAtOnce()
    {
        var data = new DataFrame(
        [
            new Series<double>("temperature", [20.5, 21.0]),
            Series.FromRows("spectrum", [[1.0, 2.0], [3.0, 4.0]])
        ]);

        // A typed column needs no element type.
        var temperatures = data.Get<double>("temperature").GetValues().Span;
        var spectra = data.GetArray<double>("spectrum");

        temperatures[0].ShouldBe(20.5);
        spectra[1, 0].ShouldBe(3.0);
        data.TryGetArray<double>("image", out _).ShouldBeFalse();
    }

    [Fact]
    public void AnArrayWithOneEntryPerRowBecomesAColumn()
    {
        var histories = new NDArray<double>([2, 3], [1, 2, 3, 4, 5, 6]);

        var column = new Series<double>("history", histories);

        column.Count.ShouldBe(2);
        column.ValueShape.ShouldBe([3]);
        column.Data.ShouldBeSameAs(histories);
    }

    [Fact]
    public void AConstantModelNeedsOnlyTheNumberOfRows()
    {
        var model = ExpressionDraft.Constant(4.0).Build().ToRegressor();

        var predictions = model.Predict(new DataFrame(rowCount: 3));

        predictions.GetValues().ToArray().ShouldBe([4.0, 4.0, 4.0]);
    }
}
