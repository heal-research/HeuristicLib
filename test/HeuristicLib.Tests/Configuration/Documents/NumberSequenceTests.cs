using System.Globalization;
using System.Numerics;
using HEAL.HeuristicLib.Configuration;
using Value = HEAL.HeuristicLib.Configuration.ConfigurationValue;

namespace HEAL.HeuristicLib.Tests.Configuration;

// Every expected list is the one that a person writes digit by digit.
public sealed class NumberSequenceTests
{
    [Fact]
    public void ALinearSequenceEqualsTheWrittenList()
    {
        ShouldGive(NumberSequence.Linear(0.1, 0.5, 0.1), 0.1, 0.2, 0.3, 0.4, 0.5);
        ShouldGive(NumberSequence.Linear(0.5, 0.1, -0.1), 0.5, 0.4, 0.3, 0.2, 0.1);
        ShouldGive(NumberSequence.Linear(-0.3, 0.3, 0.1), -0.3, -0.2, -0.1, 0.0, 0.1, 0.2, 0.3);
        ShouldGive(NumberSequence.Linear(1e-7, 3e-7, 1e-7), 1e-7, 2e-7, 3e-7);
        ShouldGive(NumberSequence.Linear(2, 8, 3), 2, 5, 8);
    }

    [Fact]
    public void AGeometricSequenceEqualsTheWrittenList()
    {
        ShouldGive(NumberSequence.Geometric(0.1, 100, 10), 0.1, 1.0, 10.0, 100.0);
        ShouldGive(NumberSequence.Geometric(1000, 1, 0.1), 1000.0, 100.0, 10.0, 1.0);
        ShouldGive(NumberSequence.Geometric(-0.1, -100, 10), -0.1, -1.0, -10.0, -100.0);
        ShouldGive(NumberSequence.Geometric(-100, -1, 0.1), -100.0, -10.0, -1.0);
        ShouldGive(NumberSequence.Geometric(16, 256, 2), 16, 32, 64, 128, 256);
        ShouldGive(NumberSequence.Geometric(1e-300, 1e300, 1e300), 1e-300, 1.0, 1e300);
    }

    // Any real operand makes the values real, so that 1.0 stays a fraction for a setting that also takes a count.
    [Fact]
    public void OnlyThreeIntegersGiveIntegers()
    {
        ShouldGive(NumberSequence.Linear(1, 3, 1), 1, 2, 3);
        ShouldGive(NumberSequence.Linear(1.0, 3, 1), 1.0, 2.0, 3.0);
        ShouldGive(NumberSequence.Linear(1, 3.0, 1), 1.0, 2.0, 3.0);
        ShouldGive(NumberSequence.Linear(1, 3, 1.0), 1.0, 2.0, 3.0);
        ShouldGive(NumberSequence.Geometric(4, 1, 0.5), 4.0, 2.0, 1.0);
    }

    [Fact]
    public void EqualEndsGiveOneValue()
    {
        ShouldGive(NumberSequence.Linear(3, 3, -1), 3);
        ShouldGive(NumberSequence.Geometric(0.5, 0.5, 0.1), 0.5);
    }

    // Repeated addition, start + i * step and interpolation each miss about four of five such lists.
    [Fact]
    public void RandomLinearSequencesEqualTheirWrittenLists()
    {
        var random = new System.Random(1);
        for (var i = 0; i < 2_000; i++)
        {
            var decimals = random.Next(1, 4);
            var (first, change, count) = (random.Next(0, 1000), random.Next(1, 200), random.Next(2, 30));
            double Written(int digits) => double.Parse($"{digits}E-{decimals}", CultureInfo.InvariantCulture);
            var written = Enumerable.Range(0, count).Select(k => (Value)Written(first + k * change)).ToArray();

            ShouldGive(NumberSequence.Linear(written[0], written[^1], Written(change)), written);
        }
    }

    // The exact power has more digits than a double. The written stop is the double closest to it.
    [Theory]
    [InlineData(1.1, 20)]
    [InlineData(1.5, 20)]
    [InlineData(0.7, 20)]
    [InlineData(1.01, 900)]
    public void AGeometricSequenceReachesARoundedStop(double factor, int steps)
    {
        var digits = BigInteger.Pow(new BigInteger(Math.Round(factor * 100)), steps);
        var stop = double.Parse($"{digits}E-{2 * steps}", CultureInfo.InvariantCulture);

        var (values, error) = NumberSequence.Geometric(1.0, stop, factor);

        error.ShouldBeNull();
        values.Count.ShouldBe(steps + 1);
        values[^1].ShouldBe(stop);
    }

    // A JavaScript client writes the stop 2.0 as 2.
    [Fact]
    public void AGeometricSequenceReachesAnIntegerByRounding()
    {
        ShouldGive(NumberSequence.Geometric(1, 2, Math.Sqrt(2)), 1.0, Math.Sqrt(2), 2.0);
        ShouldGive(NumberSequence.Geometric(1, 2.0, Math.Sqrt(2)), 1.0, Math.Sqrt(2), 2.0);
    }

    private const string OnlyRounded =
        "does not reach 'stop' exactly. The last value before it equals it only after rounding. List the values instead.";

    public static TheoryData<bool, Value, Value, Value, string> Malformed => new()
    {
        { false, 0.1, 1.0, 0.4, "does not reach 'stop'. The last value before it is 0.9." },
        { false, 0, 1, 0.3333333333333333, "does not reach 'stop'. The last value before it is 0.9999999999999999." },
        { false, 1000, 3500, 1000, "does not reach 'stop'. The last value before it is 3000." },
        { false, 1L << 53, (1L << 53) + 1, 0.7, "'step' is too small to tell neighboring values apart." },
        { false, 0, 1, 0.14285714285714285, OnlyRounded },
        { false, (1L << 53) - 2, (1L << 53) + 1, 2.0, OnlyRounded },
        { false, 1L << 53, (1L << 53) + 1, 1.0, "'step' is too small to tell neighboring values apart." },
        { true, 1L << 53, (1L << 53) + 1, 1.5, OnlyRounded },
        { true, 1, (1L << 53) + 1, 2.0, OnlyRounded },
        { true, (1L << 53) + 1, (double)(1L << 53), 0.5, OnlyRounded },
        { false, 0.1, 1.0, 0.0, "'step' must not be zero." },
        { false, 1, 1, 0, "'step' must not be zero." },
        { false, 0.1, 1.0, -0.1, "'step' leads away from 'stop'." },
        { false, 1e16, 1e16 + 4, 0.5, "'step' is too small to tell neighboring values apart." },
        { false, double.NaN, 1.0, 0.1, "'start' must be an integer or a finite real number." },
        { false, 0.1, double.PositiveInfinity, 0.1, "'stop' must be an integer or a finite real number." },
        { false, 0.1, 1.0, "0.1", "'step' must be an integer or a finite real number." },
        { false, 1, 2, 0.5m, "'step' must be an integer or a finite real number." },
        { false, BigInteger.Pow(10, 100), 1, -1, "'start' has more than 100 digits." },
        { true, 1.0, 500.0, 10.0, "does not reach 'stop'. The last value before it is 100." },
        { true, 1.0, 10.0, 3.1622776601683795, "does not reach 'stop'. The last value before it is 3.1622776601683795." },
        { true, 1e308, 1.5e308, 10, "does not reach 'stop'. The last value before it is 1E+308." },
        { true, 1.0, 100.0, 1.0, "'factor' must be positive and not one." },
        { true, 1.0, 100.0, -10.0, "'factor' must be positive and not one." },
        { true, 1.0, 100.0, 0.1, "'factor' leads away from 'stop'." },
        { true, -1.0, -100.0, 0.1, "'factor' leads away from 'stop'." },
        { true, 0.0, 100.0, 10.0, "'start' and 'stop' must have the same sign and not be zero." },
        { true, 1.0, 0.0, 0.1, "'start' and 'stop' must have the same sign and not be zero." },
        { true, -1.0, 1.0, 10.0, "'start' and 'stop' must have the same sign and not be zero." },
        { true, 1.0, 2.0, "2", "'factor' must be an integer or a finite real number." }
    };

    [Theory]
    [MemberData(nameof(Malformed))]
    public void AMalformedSequenceStatesItsReason(bool isGeometric, Value start, Value stop, Value change, string reason)
    {
        var (_, error) = isGeometric ? NumberSequence.Geometric(start, stop, change) : NumberSequence.Linear(start, stop, change);

        error.ShouldBe(reason);
    }

    // The caller reports the excess, so the sequence has no error of its own.
    [Fact]
    public void ALongSequenceEndsOneValueAboveTheLimit()
    {
        NumberSequence.Linear(0, 9_999, 1).Values.Count.ShouldBe(10_000);
        ShouldBeTooLong(NumberSequence.Linear(0, 10_000, 1));
        ShouldBeTooLong(NumberSequence.Linear(0, 1e300, 1));
        ShouldBeTooLong(NumberSequence.Geometric(1.0, 1e300, 1.0000001));
    }

    private static void ShouldBeTooLong((IReadOnlyList<Value> Values, string? Error) sequence)
    {
        sequence.Error.ShouldBeNull();
        sequence.Values.Count.ShouldBe(10_001);
    }

    private static void ShouldGive((IReadOnlyList<Value> Values, string? Error) sequence, params Value[] values)
    {
        sequence.Error.ShouldBeNull();
        sequence.Values.ShouldBe(values);
    }
}
