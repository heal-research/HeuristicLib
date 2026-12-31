namespace HEAL.HeuristicLib.Tests.Numerics;

public sealed class TypedKernelsTests
{
    // Each pair of rows is the last result that fits into an int and the first that does not.
    [Theory]
    [InlineData(Operation.Add, int.MaxValue - 1, 1, int.MaxValue)]
    [InlineData(Operation.Add, int.MaxValue, 1, null)]
    [InlineData(Operation.Subtract, int.MinValue + 1, 1, int.MinValue)]
    [InlineData(Operation.Subtract, int.MinValue, 1, null)]
    [InlineData(Operation.Multiply, 65536, 32767, 2147418112)]
    [InlineData(Operation.Multiply, 65536, 32768, null)]
    [InlineData(Operation.Multiply, int.MinValue, int.MinValue, null)]
    [InlineData(Operation.Negate, int.MinValue + 1, 0, int.MaxValue)]
    [InlineData(Operation.Negate, int.MinValue, 0, null)]
    [InlineData(Operation.Abs, int.MinValue + 1, 0, int.MaxValue)]
    [InlineData(Operation.Abs, int.MinValue, 0, null)]
    [InlineData(Operation.Square, -46340, 0, 2147395600)]
    [InlineData(Operation.Square, 46341, 0, null)]
    [InlineData(Operation.Cube, -1290, 0, -2146689000)]
    [InlineData(Operation.Cube, 1291, 0, null)]
    [InlineData(Operation.Cube, int.MinValue, 0, null)]
    [InlineData(Operation.FloorDivide, int.MinValue, 1, int.MinValue)]
    [InlineData(Operation.FloorDivide, int.MinValue, -1, null)]
    [InlineData(Operation.FloorDivide, 1, 0, null)]
    [InlineData(Operation.FloorDivide, -1, 0, null)]
    [InlineData(Operation.Remainder, int.MinValue, -1, 0)]
    [InlineData(Operation.Remainder, 1, 0, null)]
    [InlineData(Operation.FMod, int.MinValue, -1, 0)]
    [InlineData(Operation.FMod, 1, 0, null)]
    public void TryCalculate_FailsOnlyIfTheResultDoesNotFit(Operation operation, int left, int right, int? expected)
    {
        int[] result = [0];

        TypedKernels.TryCalculate(operation, [left], [right], result).ShouldBe(expected is not null);

        if (expected is int value)
            result.ShouldBe([value]);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(8)]
    [InlineData(16)]
    public void TryCalculate_FindsAFailureAtEveryPosition(int position)
    {
        var values = new int[17];
        values[position] = int.MaxValue;

        TypedKernels.TryCalculate(Operation.Add, values, values, new int[17]).ShouldBeFalse();
    }

    // Truncation decides, so the last fractions beyond the limits still fit.
    [Theory]
    [InlineData(2.9, 2)]
    [InlineData(-2.9, -2)]
    [InlineData(-0.0, 0)]
    [InlineData(2147483647.9, int.MaxValue)]
    [InlineData(2147483648.0, null)]
    [InlineData(-2147483648.9, int.MinValue)]
    [InlineData(-2147483649.0, null)]
    [InlineData(double.NaN, null)]
    [InlineData(double.PositiveInfinity, null)]
    [InlineData(double.NegativeInfinity, null)]
    public void TryConvert_ToAnInteger_TruncatesOrFails(double value, int? expected)
    {
        int[] result = [0];

        TypedKernels.TryConvert([value], result).ShouldBe(expected is not null);

        if (expected is int integer)
            result.ShouldBe([integer]);
    }

    [Theory]
    [InlineData(0.0, false)]
    [InlineData(double.Epsilon, true)]
    [InlineData(double.MinValue, true)]
    [InlineData(double.NaN, null)]
    [InlineData(double.PositiveInfinity, null)]
    [InlineData(double.NegativeInfinity, null)]
    public void TryConvert_ToABoolean_IsFalseOnlyForZeroOrFails(double value, bool? expected)
    {
        bool[] result = [false];

        TypedKernels.TryConvert([value], result).ShouldBe(expected is not null);

        if (expected is bool flag)
            result.ShouldBe([flag]);
    }

    // Only the final result must fit, so the order of the elements does not matter.
    [Theory]
    [InlineData(Operation.Sum, new[] { int.MaxValue, 1, -1 }, int.MaxValue)]
    [InlineData(Operation.Sum, new[] { int.MaxValue, 1 }, null)]
    [InlineData(Operation.Sum, new[] { int.MinValue, -1 }, null)]
    [InlineData(Operation.Sum, new int[0], 0)]
    [InlineData(Operation.Prod, new[] { 2, -3, 4 }, -24)]
    [InlineData(Operation.Prod, new[] { 65536, 32768, -1 }, int.MinValue)] // 2^31 fits only with a minus sign
    [InlineData(Operation.Prod, new[] { 65536, 32768 }, null)]
    [InlineData(Operation.Prod, new[] { int.MaxValue, int.MaxValue, int.MaxValue, 0 }, 0)]
    [InlineData(Operation.Prod, new[] { int.MaxValue, int.MaxValue, int.MaxValue, int.MaxValue }, null)]
    [InlineData(Operation.Min, new[] { 2, int.MinValue, 5 }, int.MinValue)]
    [InlineData(Operation.Max, new[] { 2, int.MaxValue, 5 }, int.MaxValue)]
    [InlineData(Operation.Dot, new[] { 1, -2, 3 }, 14)] // with itself
    [InlineData(Operation.Dot, new[] { 46341 }, null)] // 46341² = 2147488281
    [InlineData(Operation.Dot, new[] { int.MinValue, int.MinValue, int.MinValue, int.MinValue }, null)] // 2^64
    public void TryReduce_FailsOnlyIfTheFinalResultDoesNotFit(Operation operation, int[] values, int? expected)
    {
        TypedKernels.TryReduce(operation, values, values, out var result).ShouldBe(expected is not null);

        if (expected is int value)
            result.ShouldBe(value);
    }
}
