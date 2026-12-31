using System.Numerics.Tensors;
using HEAL.HeuristicLib.Tests.TestSupport;

namespace HEAL.HeuristicLib.Tests.MachineLearning.Data;

public sealed class SeriesTests
{
    [Fact]
    public void Constructor_CopiesValuesAndPreservesName()
    {
        var values = new[] { 1.0, 2.0 };

        var series = new Series<double>("x", values);
        values[0] = 3.0;

        series.Name.ShouldBe("x");
        series.Count.ShouldBe(2);
        series.DType.ShouldBe(DType.Float64);
        series.GetValues().ToArray().ShouldBe([1.0, 2.0]);
    }

    [Fact]
    public void FromOwnedArray_UsesTheSuppliedStorage()
    {
        var values = new[] { 1, 2 };

        var series = Series<int>.FromOwnedArray("category", values);
        values[0] = 3;

        series.GetValues().ToArray().ShouldBe([3, 2]);
    }

    [Fact]
    public void EqualContents_DoNotImplyValueEquality()
    {
        var first = new Series<double>("x", [1.0]);
        var second = new Series<double>("x", [1.0]);

        ReferenceEquals(first, second).ShouldBeFalse();
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public void Constructor_RejectsMissingName(string name)
    {
        Should.Throw<ArgumentException>(() => new Series<double>(name, [1.0]));
    }

    [Fact]
    public void Constructor_RejectsAnElementTypeOutsideTheList()
    {
        var message = Should.Throw<NotSupportedException>(() => new Series<Guid>("id", [Guid.Empty])).Message;

        message.ShouldContain("Guid");
        message.ShouldContain("Float64, Float32, Decimal, Int32, Int64, Boolean, String, DateTime");
        Should.Throw<NotSupportedException>(() => Series<Version>.FromOwnedArray("version", []));
        Should.Throw<NotSupportedException>(() => Series.FromRows("bytes", [new byte[] { 1 }]));
    }

    [Fact]
    public void ScalarColumn_HasOneValuePerRow()
    {
        var series = new Series<int>("count", [4, 5, 6]);

        series.IsScalar.ShouldBeTrue();
        series.ValueShape.ShouldBe([]);
        series.Data.ShouldBe(new NDArray<int>([4, 5, 6]));
        series.GetValue(2).ShouldBe(6);
        series.GetArray().Lengths.ToArray().ShouldBe([3]);
        Should.Throw<ArgumentOutOfRangeException>(() => series.GetValue(3)).ParamName.ShouldBe("row");
        Should.Throw<InvalidOperationException>(() => { series.GetArray(0); }).Message.ShouldContain("'count'");
    }

    [Fact]
    public void VectorColumn_CountsRowsAndReadsOneVectorPerRow()
    {
        var series = Series.FromRows("spectrum", [[1.0, 2.0, 3.0], [4.0, 5.0, 6.0]]);

        series.Count.ShouldBe(2);
        series.IsScalar.ShouldBeFalse();
        series.ValueShape.ShouldBe([3]);
        series.GetArray()[1, 2].ShouldBe(6);
        ToArray(series.GetArray(1)).ShouldBe(new NDArray<double>([4, 5, 6]));
        Should.Throw<ArgumentOutOfRangeException>(() => { series.GetArray(2); }).ParamName.ShouldBe("row");
        Should.Throw<ArgumentOutOfRangeException>(() => { series.GetArray(-1); }).ParamName.ShouldBe("row");
    }

    [Fact]
    public void MatrixColumn_ReadsOneMatrixPerRow()
    {
        var series = Series.FromArray("image", new[, ,] { { { 1, 2, 3 }, { 4, 5, 6 } }, { { 7, 8, 9 }, { 10, 11, 12 } } });

        series.Count.ShouldBe(2);
        series.ValueShape.ShouldBe([2, 3]);
        series.GetArray()[1, 0, 2].ShouldBe(9);
        ToArray(series.GetArray(1)).ShouldBe(new NDArray<int>([2, 3], [7, 8, 9, 10, 11, 12]));
        series.Schema.ShouldBe(new ColumnSchema("image", DType.Int32, [2, 3]));
        Series.FromArray("history", new double[,] { { 1, 2 }, { 3, 4 }, { 5, 6 } }).ValueShape.ShouldBe([2]);
    }

    // The value shape decides, not the number of elements, which is one per row in the second case.
    [Theory]
    [InlineData(3)]
    [InlineData(1)]
    [InlineData(0)]
    public void ScalarAccess_ToAColumnOfVectors_NamesTheColumn(int width)
    {
        var series = new Series<double>("spectrum", new NDArray<double>([2, width], new double[2 * width]));

        Should.Throw<InvalidOperationException>(() => series.GetValues())
            .Message.ShouldContain($"'spectrum' has an array of shape [{width}]");
        Should.Throw<InvalidOperationException>(() => series.GetValue(0)).Message.ShouldContain("'spectrum'");
    }

    [Fact]
    public void ValuesWithoutElements_KeepTheirRows()
    {
        var series = new Series<double>("empty", new NDArray<double>([5, 0], []));

        series.Count.ShouldBe(5);
        series.ValueShape.ShouldBe([0]);
        series.GetArray(4).Lengths.ToArray().ShouldBe([0]);
        new Series<double>("noRows", new NDArray<double>([0, 3], [])).ValueShape.ShouldBe([3]);
    }

    [Fact]
    public void Constructor_RejectsAnArrayWithoutAnAxisForTheRows()
    {
        Should.Throw<ArgumentException>(() => new Series<double>("x", NDArray.Scalar(1.0))).Message.ShouldContain("'x'");
    }

    [Fact]
    public void UntypedSeries_ReadsDoubleUnlessAnotherTypeIsNamed()
    {
        Series temperature = new Series<double>("temperature", [20.5, 21.5]);
        Series enabled = new Series<bool>("enabled", [true, false]);
        Series history = Series.FromRows("history", [[1.0, 2.0], [3.0, 4.0]]);
        Series image = Series.FromRows("image", [[1, 2], [3, 4]]);

        temperature.GetValue(1).ShouldBe(21.5);
        temperature.GetValues().ToArray().ShouldBe([20.5, 21.5]);
        enabled.GetValue<bool>(0).ShouldBeTrue();
        enabled.GetValues<bool>().ToArray().ShouldBe([true, false]);
        history.GetArray()[1, 0].ShouldBe(3);
        history.GetArray(1)[1].ShouldBe(4);
        image.GetArray<int>()[0, 1].ShouldBe(2);
        image.GetArray<int>(1)[0].ShouldBe(3);
    }

    [Fact]
    public void UntypedSeries_RejectsAnotherElementType()
    {
        Series count = new Series<int>("count", [1, 2]);

        var message = Should.Throw<InvalidOperationException>(() => count.GetValue(0)).Message;

        message.ShouldBe("Series 'count' has elements of type Int32, not Float64.");
        Should.Throw<InvalidOperationException>(() => count.GetValues());
        Should.Throw<InvalidOperationException>(() => { count.GetArray(); });
        Should.Throw<InvalidOperationException>(() => { count.GetArray<long>(0); });
    }

    // Guid is not an element type, so it has no DType to name.
    [Fact]
    public void UntypedSeries_NamesARequestedTypeOutsideTheList()
    {
        Series speed = new Series<double>("speed", [1.5]);

        Should.Throw<InvalidOperationException>(() => speed.GetValues<Guid>())
            .Message.ShouldBe("Series 'speed' has elements of type Float64, not Guid.");
    }

    // The column starts after the first element of the array and ends before the last one.
    [Fact]
    public void ScalarColumn_FromAPartOfAnArray_ReadsOnlyThatPart()
    {
        var series = new Series<double>("x", new NDArray<double>([1, 2, 3, 4])[1..3]);

        series.Count.ShouldBe(2);
        series.GetValues().ToArray().ShouldBe([2, 3]);
        series.GetValue(0).ShouldBe(2);
        series.GetValue(1).ShouldBe(3);
        Should.Throw<ArgumentOutOfRangeException>(() => series.GetValue(2));
        Should.Throw<ArgumentOutOfRangeException>(() => series.GetValue(-1));
        (ExpressionDraft.Variable("x") * ExpressionDraft.Constant(10.0)).Build().EvaluateNumbers(new DataFrame([series])).ShouldBe([20, 30]);
    }

    [Fact]
    public void VectorColumn_FromAPartOfAnArray_ReadsOnlyThatPart()
    {
        var matrix = new NDArray<double>([4, 2], [1, 2, 3, 4, 5, 6, 7, 8]);

        var series = new Series<double>("history", matrix[1..3]);

        ToArray(series.GetArray()).ShouldBe(new NDArray<double>([2, 2], [3, 4, 5, 6]));
        ToArray(series.GetArray(1)).ShouldBe(new NDArray<double>([5, 6]));
        Should.Throw<ArgumentOutOfRangeException>(() => { series.GetArray(2); });
    }

    [Fact]
    public void ReadingAColumn_DoesNotAllocate()
    {
        Series<double> scalar = new("x", [1.0, 2.0]);
        var matrices = Series.FromArray("image", new double[,,] { { { 1, 2, 3 }, { 4, 5, 6 } }, { { 7, 8, 9 }, { 10, 11, 12 } } });
        Read().ShouldBe(28.0);

        var before = GC.GetAllocatedBytesForCurrentThread();
        var sum = Read();
        (GC.GetAllocatedBytesForCurrentThread() - before).ShouldBe(0);
        sum.ShouldBe(28.0);

        double Read()
        {
            var fromScalars = scalar.GetValue(1) + scalar.GetValues().Span[0] + scalar.GetArray()[0];
            return fromScalars + matrices.GetArray(1)[1, 2] + matrices.Data[1, 0, 2] + matrices.ValueShape[1];
        }
    }

    private static NDArray<T> ToArray<T>(ReadOnlyTensorSpan<T> values)
        where T : notnull
    {
        return NDArray.CopyFrom(values);
    }
}
