namespace HEAL.HeuristicLib.Tests.Numerics;

public sealed class ElementaryFunctionsTests
{
    // The expected results are the nearest doubles to those of the Python package mpmath with 50 digits.
    // exp, sinh, cosh: tiny; ordinary; large; close to the largest or smallest double
    // tanh: tiny; ordinary; close to one
    // logarithms: fewer digits than an ordinary double; ordinary; close to one, where the result is close to zero; huge
    // sin, cos, tan: tiny; ordinary; close to a multiple of pi / 2, where most digits cancel; close to the largest angle
    // sin: a large angle that is especially close to a multiple of pi / 2
    [Theory]
    [InlineData(Operation.Exp, 1e-10, 1.0000000001)]
    [InlineData(Operation.Exp, -0.7, 0.4965853037914095)]
    [InlineData(Operation.Exp, 709.7, 1.6549840276802644e+308)]
    [InlineData(Operation.Exp, -744.0, 1e-323)]
    [InlineData(Operation.Sinh, 1e-10, 1e-10)]
    [InlineData(Operation.Sinh, -0.4, -0.4107523258028155)]
    [InlineData(Operation.Sinh, 20.0, 242582597.70489514)]
    [InlineData(Operation.Sinh, 710.4, 1.6663642832806496e+308)]
    [InlineData(Operation.Cosh, 1e-10, 1.0)]
    [InlineData(Operation.Cosh, -0.4, 1.0810723718384547)]
    [InlineData(Operation.Cosh, 20.0, 242582597.70489514)]
    [InlineData(Operation.Cosh, 710.4, 1.6663642832806496e+308)]
    [InlineData(Operation.Tanh, 1e-10, 1e-10)]
    [InlineData(Operation.Tanh, -0.2, -0.197375320224904)]
    [InlineData(Operation.Tanh, 3.0, 0.9950547536867305)]
    [InlineData(Operation.Log, 1e-310, -713.8013788281542)]
    [InlineData(Operation.Log, 0.7, -0.35667494393873245)]
    [InlineData(Operation.Log, 1.0000000001, 1.000000082690371e-10)]
    [InlineData(Operation.Log, 1e300, 690.7755278982137)]
    [InlineData(Operation.Log2, 1e-310, -1029.7977094150824)]
    [InlineData(Operation.Log2, 0.7, -0.5145731728297583)]
    [InlineData(Operation.Log2, 1.0000000001, 1.4426951601859516e-10)]
    [InlineData(Operation.Log2, 1e300, 996.5784284662087)]
    [InlineData(Operation.Log10, 1e-310, -310.0)]
    [InlineData(Operation.Log10, 0.7, -0.1549019599857432)]
    [InlineData(Operation.Log10, 1.0000000001, 4.342945178152237e-11)]
    [InlineData(Operation.Log10, 1e300, 300.0)]
    [InlineData(Operation.Sin, 1e-10, 1e-10)]
    [InlineData(Operation.Sin, 0.7, 0.644217687237691)]
    [InlineData(Operation.Sin, -3.141592653589793, -1.2246467991473532e-16)]
    [InlineData(Operation.Sin, 355.0, -3.014435335948845e-05)]
    [InlineData(Operation.Sin, 999999.5, -0.756251087561678)]
    [InlineData(Operation.Sin, 642615.9188844458, 8.859201669192259e-17)]
    [InlineData(Operation.Cos, 1e-10, 1.0)]
    [InlineData(Operation.Cos, 0.7, 0.7648421872844885)]
    [InlineData(Operation.Cos, -1.5707963267948966, 6.123233995736766e-17)]
    [InlineData(Operation.Cos, 355.0, -0.999999999545659)]
    [InlineData(Operation.Cos, 999999.5, 0.654281508650351)]
    [InlineData(Operation.Tan, 1e-10, 1e-10)]
    [InlineData(Operation.Tan, 0.7, 0.8422883804630794)]
    [InlineData(Operation.Tan, -1.5707963267948966, -1.633123935319537e+16)]
    [InlineData(Operation.Tan, 355.0, 3.0144353373184265e-05)]
    [InlineData(Operation.Tan, 999999.5, -1.155849703167784)]
    public void Functions_AreAccurateToTheLastDigits(Operation operation, double x, double expected)
    {
        ShouldBeClose(OperationCatalog.GetUnary(operation).Scalar(x), expected, $"{operation}({x:R})");
    }

    // ordinary; two exponents that multiply the error of the logarithm; tiny base; negative base; tiny result
    [Theory]
    [InlineData(0.3, -5.5, 751.3340980866478)]
    [InlineData(1.0000001, 1e9, 2.6881038582144647e+43)]
    [InlineData(0.7097048359215749, -2019.2364442631706, 5.119237141000018e+300)]
    [InlineData(1e-310, 0.5, 9.999999999999986e-156)]
    [InlineData(-2.5, 3.0, -15.625)]
    [InlineData(1e10, -31.5, 1e-315)]
    public void Pow_IsAccurateToTheLastDigits(double x, double y, double expected)
    {
        ShouldBeClose(ElementaryFunctions.Pow(x, y), expected, $"pow({x:R}, {y:R})");
    }

    // all: zeros, infinities, NaN and the smallest and largest double. exp, sinh and cosh: on both sides of the limits
    // where another calculation begins and where the result becomes zero or infinite. sin, cos and tan: on both sides of
    // the largest angle that is not left to Math.
    [Fact]
    public void Functions_AgreeWithMathForSpecialValuesAndAtLimits()
    {
        double[] values =
        [
            0.0, double.Epsilon, 700.0, Math.BitIncrement(700.0), 709.78, 709.79, 710.47, 710.48, 745.1, 745.2, 750.0,
            Math.BitIncrement(750.0), 1e6, Math.BitIncrement(1e6), double.MaxValue, double.PositiveInfinity, double.NaN
        ];
        (Operation Operation, Func<double, double> Math)[] functions =
        [
            (Operation.Exp, Math.Exp), (Operation.Sinh, Math.Sinh), (Operation.Cosh, Math.Cosh), (Operation.Tanh, Math.Tanh),
            (Operation.Log, Math.Log), (Operation.Log2, Math.Log2), (Operation.Log10, Math.Log10),
            (Operation.Sin, Math.Sin), (Operation.Cos, Math.Cos), (Operation.Tan, Math.Tan)
        ];

        foreach (var (operation, math) in functions)
        {
            foreach (var x in values.Concat(values.Select(value => -value)))
                ShouldBeClose(OperationCatalog.GetUnary(operation).Scalar(x), math(x), $"{operation}({x:R})");
        }
    }

    // The cases of the C standard: exponents of zero, whole, odd and fractional exponents, and both infinities
    [Fact]
    public void Pow_AgreesWithMathForSpecialValues()
    {
        double[] values = [0.0, 0.5, 1.0, 2.0, 2.5, 3.0, double.Epsilon, double.MaxValue, double.PositiveInfinity, double.NaN];
        double[] signedValues = [.. values, .. values.Select(value => -value)];

        foreach (var x in signedValues)
        {
            foreach (var y in signedValues)
                ShouldBeClose(ElementaryFunctions.Pow(x, y), Math.Pow(x, y), $"pow({x:R}, {y:R})");
        }
    }

    // A missing number can have any digits. Data from R, for example, uses its own ones.
    [Theory]
    [InlineData(Operation.Exp)]
    [InlineData(Operation.Sinh)]
    [InlineData(Operation.Cosh)]
    [InlineData(Operation.Tanh)]
    [InlineData(Operation.Log)]
    [InlineData(Operation.Log2)]
    [InlineData(Operation.Log10)]
    [InlineData(Operation.Sin)]
    [InlineData(Operation.Cos)]
    [InlineData(Operation.Tan)]
    public void Functions_GiveNaNForEveryMissingNumber(Operation operation)
    {
        var kernels = OperationCatalog.GetUnary(operation);
        AssertMissing(kernels.Scalar, (x, result) => kernels.Span(x, result, default));
    }

    [Theory]
    [InlineData(Operation.Power)]
    [InlineData(Operation.Root)]
    public void Powers_GiveNaNForEveryMissingNumber(Operation operation)
    {
        const double other = 1.7;
        var kernels = OperationCatalog.GetBinary(operation);
        AssertMissing(x => kernels.Scalar(x, other), (x, result) => kernels.SpanScalar(x, other, result, CreateScratch(x)));
        AssertMissing(y => kernels.Scalar(other, y), (y, result) => kernels.ScalarSpan(other, y, result, CreateScratch(y)));

        static ScratchSpans CreateScratch(ReadOnlySpan<double> column) => new(new double[column.Length], 1);
    }

    private static void AssertMissing(UnaryScalarKernel alone, Action<ReadOnlySpan<double>, Span<double>> calculate)
    {
        double[] missingNumbers =
        [
            BitConverter.UInt64BitsToDouble(0x7FF00000000007A2), BitConverter.UInt64BitsToDouble(0x7FF8000000000002),
            BitConverter.UInt64BitsToDouble(0xFFF00000000007A2), BitConverter.UInt64BitsToDouble(0xFFF8000000000002), double.NaN
        ];
        // Vectors and a few rows that do not fill one
        double[] column = [.. Enumerable.Range(1, 21).Select(row => 0.3 * row)];
        foreach (var missing in missingNumbers)
        {
            alone(missing).ShouldBe(double.NaN);
            for (var row = 0; row < column.Length; row++)
            {
                double[] x = [.. column];
                x[row] = missing;
                var result = new double[x.Length];
                calculate(x, result);

                double[] expected = [.. column.Select(x => alone(x))];
                expected[row] = double.NaN;
                result.ShouldBe(expected);
            }
        }
    }

    // Neither the functions nor Math round every result to the nearest double, so a few of the last digits can differ.
    private static void ShouldBeClose(double actual, double expected, string call)
    {
        if (double.IsNaN(expected))
        {
            actual.ShouldBe(double.NaN, call);
            return;
        }

        double.IsNegative(actual).ShouldBe(double.IsNegative(expected), $"sign of {call}");
        if (!double.IsFinite(expected) || expected == 0.0)
        {
            actual.ShouldBe(expected, call);
            return;
        }

        // The tolerance also covers zero for the smallest numbers and infinity for the largest one.
        double.IsFinite(actual).ShouldBeTrue(call);
        actual.ShouldNotBe(0.0, call);
        var size = Math.Abs(expected);
        actual.ShouldBe(expected, 3.0 * (size - Math.BitDecrement(size)), call);
    }
}
