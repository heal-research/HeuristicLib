using HEAL.HeuristicLib.RealVectors;
using HEAL.HeuristicLib.Tests.TestSupport.Random;

namespace HEAL.HeuristicLib.Tests.DynamicProblems.MovingPeaks;

public class MovingPeaksTests
{
    public static readonly MovingPeaksParameters Parameters = new(
        2,
        2,
        0,
        100,
        0,
        100,
        0,
        10,
        10,
        5,
        1
    );

    private static readonly (double[] center, double height, double width)[] Peaks =
    [
        (center: [10, 10], height: 50.0, width: 1.0),
        (center: [90, 90], height: 30.0, width: 1.0)
    ];

    [Fact]
    public void Evaluate_AtPeakCenter_EqualsPeakHeight()
    {
        var rng = RandomNumberGenerator.Create(0);
        var p = new MovingPeaksProblem(Parameters, rng, Peaks);

        RealVector x = [10.0, 10.0];
        var fx = p.Evaluate([x], TestRandoms.NoRandom, TestContext.Current.CancellationToken)[0][0];

        fx.ShouldBe(50.0, 1e-10);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Evaluate_UsesMaximumOverPeaks(bool higherPeakLast)
    {
        var rng = RandomNumberGenerator.Create(0);
        var peaks = higherPeakLast ? Enumerable.Reverse(Peaks).ToArray() : Peaks;
        var p = new MovingPeaksProblem(Parameters, rng, peaks);

        // (55,55) is nearer the 30-peak, but the 50-peak is higher there: 50 - 45√2 > 30 - 35√2.
        RealVector x = [55.0, 55.0];
        var fx = p.Evaluate([x], TestRandoms.NoRandom, TestContext.Current.CancellationToken)[0][0];

        fx.ShouldBe(50.0 - 45.0 * Math.Sqrt(2.0), 1e-10);
    }

    [Fact]
    public void Evaluate_DecreasesWithDistance_ByPeakWidth()
    {
        var rng = RandomNumberGenerator.Create(0);
        (double[] center, double height, double width)[] peaks =
        [
            (center: [10, 10], height: 50.0, width: 2.0),
            (center: [90, 90], height: 30.0, width: 1.0)
        ];
        var p = new MovingPeaksProblem(Parameters, rng, peaks);

        // (13,14) is at distance 5 from the 50-peak, so the cone gives 50 - 2 * 5.
        RealVector x = [13.0, 14.0];
        var fx = p.Evaluate([x], TestRandoms.NoRandom, TestContext.Current.CancellationToken)[0][0];

        fx.ShouldBe(40.0, 1e-10);
    }

    [Fact]
    public void Evaluate_DoesNotDrawFromTheEnvironmentRandom()
    {
        var evaluated = new MovingPeaksProblem(Parameters, RandomNumberGenerator.Create(0), Peaks);
        var untouched = new MovingPeaksProblem(Parameters, RandomNumberGenerator.Create(0), Peaks);

        RealVector x = [12.0, 12.0];
        _ = evaluated.Evaluate([x], TestRandoms.NoRandom, TestContext.Current.CancellationToken);

        evaluated.UpdateOnce();
        untouched.UpdateOnce();

        // Equal environments after one update show that evaluation left the environment random stream unchanged.
        evaluated.Peaks().SelectMany(peak => peak.Center.Append(peak.Height).Append(peak.Width))
            .ShouldBe(untouched.Peaks().SelectMany(peak => peak.Center.Append(peak.Height).Append(peak.Width)));
    }

    // A unit height step changes fitness at the peak by exactly its severity. Zero leaves it unchanged, and a
    // negative severity mirrors the step.
    [Theory]
    [InlineData(-7.0, 43.0)]
    [InlineData(0.0, 50.0)]
    [InlineData(7.0, 57.0)]
    public void Update_AppliesTheHeightSeverityToFitness(double severity, double expected)
    {
        var parameters = new MovingPeaksParameters(1, 1, 0, 100, 0, 100, 0, 10, 0, severity, 0);
        double[] draws = [0.75, .. NormalDraws(1), .. NormalDraws(-1)];
        using var problem = new MovingPeaksProblem(parameters, new SequenceRandomNumberGenerator(draws),
            [(center: [50.0], height: 50.0, width: 5.0)]);

        problem.UpdateOnce();

        problem.Evaluate([new RealVector(50.0)], TestRandoms.NoRandom, TestContext.Current.CancellationToken)[0][0].ShouldBe(expected, 1e-12);
        problem.Peaks().Single().Width.ShouldBe(5.0);
    }

    // Values that leave their range are reflected at the bounds until they lie within them. The range is [30, 70] for
    // heights and widths alike; the draws give the standard normal value z for both, so the step is severity * z.
    public static TheoryData<string, double, double, double, double> BoundaryCases => new()
    {
        { "negative interior step", 50, 1, -3, 47 },
        { "positive interior step", 50, 1, 3, 53 },
        { "positive interior step mirrored by a negative severity", 50, -1, 3, 47 },
        { "step onto the lower bound", 33, 1, -3, 30 },
        { "step onto the upper bound", 67, 1, 3, 70 },
        { "overshoot of the upper bound", 68, 1, 5, 67 },
        { "overshoot of the lower bound", 32, 1, -5, 33 },
        { "overshoot past both bounds upwards", 50, 10, 9, 60 },
        { "overshoot past both bounds downwards", 50, 10, -9, 40 }
    };

    [Theory]
    [MemberData(nameof(BoundaryCases))]
    public void Update_ReflectsHeightsAndWidths_AtTheirBounds(string rule, double start, double severity, double z,
        double expected)
    {
        var parameters = new MovingPeaksParameters(1, 1, 0, 100, 30, 70, 30, 70, 0, severity, severity);
        // One draw for the shift direction, then two polar-method draws each for the height and the width step.
        var draws = new[] { 0.75 }.Concat(NormalDraws(z)).Concat(NormalDraws(z)).ToArray();
        var p = new MovingPeaksProblem(parameters, new SequenceRandomNumberGenerator(draws),
            [(center: [50.0], height: start, width: start)]);

        p.UpdateOnce();

        var peak = p.Peaks().Single();
        peak.Height.ShouldBe(expected, 1e-6, rule);
        peak.Width.ShouldBe(expected, 1e-6, rule);
    }

    [Fact]
    public void Update_KeepsHeightsAndWidthsFixedWhenTheirRangesHaveZeroWidth()
    {
        var parameters = new MovingPeaksParameters(1, 1, 0, 100, 50, 50, 5, 5, 0, 7, 1);
        double[] draws = [0.75, .. NormalDraws(1), .. NormalDraws(-1)];
        using var problem = new MovingPeaksProblem(parameters, new SequenceRandomNumberGenerator(draws),
            [(center: [50.0], height: 50.0, width: 5.0)]);

        problem.UpdateOnce();

        var peak = problem.Peaks().Single();
        peak.Height.ShouldBe(50.0);
        peak.Width.ShouldBe(5.0);
    }

    [Fact]
    public void Update_MovesInfiniteSteps_ToTheOvershotBound()
    {
        var parameters = new MovingPeaksParameters(1, 2, 0, 100, 30, 70, 1, 12, 0, double.MaxValue, double.MaxValue);
        // z = +2 and z = -2 overflow to +infinity and -infinity once scaled by double.MaxValue.
        var draws = new[] { 0.75, 0.75 }
                    .Concat(NormalDraws(2)).Concat(NormalDraws(-2))
                    .Concat(NormalDraws(2)).Concat(NormalDraws(-2))
                    .ToArray();
        var p = new MovingPeaksProblem(parameters, new SequenceRandomNumberGenerator(draws),
            [(center: [50.0], height: 50.0, width: 5.0), (center: [50.0], height: 50.0, width: 5.0)]);

        p.UpdateOnce();

        var peaks = p.Peaks().ToArray();
        peaks[0].Height.ShouldBe(parameters.MaxHeight);
        peaks[1].Height.ShouldBe(parameters.MinHeight);
        peaks[0].Width.ShouldBe(parameters.MaxWidth);
        peaks[1].Width.ShouldBe(parameters.MinWidth);
    }

    // A shift of +1 moves the center from 50 to 51. A center read before the update keeps 50, and the problem scores
    // against the moved one: its height 50 at 51, and 50 - 5 * 1 at 50.
    [Fact]
    public void Update_MovesTheCenter_AndLeavesARetainedCenterUnchanged()
    {
        var parameters = new MovingPeaksParameters(1, 1, 0, 100, 30, 70, 1, 12, 1, 0, 0);
        double[] draws = [0.75, .. NormalDraws(1), .. NormalDraws(1)];
        using var problem = new MovingPeaksProblem(parameters, new SequenceRandomNumberGenerator(draws),
            [(center: [50.0], height: 50.0, width: 5.0)]);
        var before = problem.Peaks().Single().Center;

        problem.UpdateOnce();

        before.ShouldBe([50.0]);
        problem.Peaks().Single().Center[0].ShouldBe(51.0, 1e-12);
        problem.Evaluate([[51.0], [50.0]], TestRandoms.NoRandom, TestContext.Current.CancellationToken).Select(objectives => objectives[0])
            .ShouldBe([50.0, 45.0], 1e-12);
    }

    [Fact]
    public void Update_ShiftsCenters_ByAtMostShiftSeverity()
    {
        // Assumes: center movement step length is limited by ShiftSeverity,
        // and boundary handling can't increase it.
        var rng = RandomNumberGenerator.Create(0);
        var p = new MovingPeaksProblem(Parameters, rng, Peaks);

        var before = p.Peaks().Select(pk => pk.Center.ToArray()).ToArray();

        p.UpdateOnce();

        var peaks = p.Peaks().ToArray();
        for (var i = 0; i < peaks.Length; i++)
        {
            var dist = Euclidean(before[i], peaks[i].Center);
            (dist <= Parameters.ShiftSeverity + 1e-9).ShouldBeTrue();
        }
    }

    // Scenario 2 of Branke (2002), Evolutionary Optimization in Dynamic Environments, starts every peak at the standard
    // height 50 and draws only positions and widths.
    [Fact]
    public void Constructor_WithScenario2_StartsEveryPeakAtHeight50()
    {
        var p = new MovingPeaksProblem(MovingPeaksDefaults.Scenario2(), RandomNumberGenerator.Create(0));

        p.Peaks().Select(pk => pk.Height).ShouldBe(Enumerable.Repeat(50.0, p.Parameters.NumberOfPeaks));
    }

    // Branke (1999): the shift is (1 - λ) r + λ v rescaled to the shift severity s. With s = √10, the previous shift
    // v = s (1, 0), the random direction r / s = (0, 1) and λ = 0.25, the combination s (0.25, 0.75) rescales to (1, 3).
    [Fact]
    public void Update_CombinesRandomAndPreviousShift_ByCorrelation()
    {
        var parameters = new MovingPeaksParameters(2, 1, 0, 100, 30, 70, 1, 12, Math.Sqrt(10), 0, 0)
        {
            Correlation = 0.25
        };
        // The previous shift (1, 0) at construction, the direction (0, 1) of the update, then the height and width steps.
        var draws = new[] { 0.75, 0.5, 0.5, 0.75 }.Concat(NormalDraws(1)).Concat(NormalDraws(1)).ToArray();
        var p = new MovingPeaksProblem(parameters, new SequenceRandomNumberGenerator(draws),
            [(center: [50.0, 50.0], height: 50.0, width: 5.0)]);

        p.UpdateOnce();

        var center = p.Peaks().Single().Center;
        center[0].ShouldBe(51.0, 1e-12);
        center[1].ShouldBe(53.0, 1e-12);
    }

    // With λ = 1 a peak repeats its previous shift. Branke's implementation negates the reflected component of the
    // previous shift, so a peak reflected at the upper bound moves away from it on the next change: 99.5 + 1 reflects to
    // 99.5, then 99.5 - 1 = 98.5. Without the negation the peak would stay at 99.5.
    [Fact]
    public void Update_ReversesTheReflectedShiftComponent_ForTheNextChange()
    {
        var parameters = new MovingPeaksParameters(1, 1, 0, 100, 30, 70, 1, 12, 1, 0, 0) { Correlation = 1 };
        // The previous shift +1 at construction; each update draws a direction opposite to the previous shift, which
        // λ = 1 ignores, then the height and width steps.
        var draws = new[] { 0.75 }
                    .Concat([0.25]).Concat(NormalDraws(1)).Concat(NormalDraws(1))
                    .Concat([0.75]).Concat(NormalDraws(1)).Concat(NormalDraws(1))
                    .ToArray();
        var p = new MovingPeaksProblem(parameters, new SequenceRandomNumberGenerator(draws),
            [(center: [99.5], height: 50.0, width: 5.0)]);

        p.UpdateOnce();
        p.Peaks().Single().Center[0].ShouldBe(99.5, 1e-12);

        p.UpdateOnce();
        p.Peaks().Single().Center[0].ShouldBe(98.5, 1e-12);
    }

    // correlation: rejected below 0, above 1 and for NaN; accepted in [0, 1].
    public static TheoryData<double, bool> Correlations => new()
    {
        { Math.BitDecrement(0.0), false },
        { 0.0, true },
        { 1.0, true },
        { Math.BitIncrement(1.0), false },
        { double.NaN, false }
    };

    [Theory]
    [MemberData(nameof(Correlations))]
    public void Constructor_ChecksTheCorrelationRange(double correlation, bool accepted)
    {
        var parameters = MovingPeaksDefaults.Scenario2() with { Correlation = correlation };

        var create = () => new MovingPeaksProblem(parameters, RandomNumberGenerator.Create(0));

        if (accepted)
        {
            create.ShouldNotThrow();
        }
        else
        {
            create.ShouldThrow<ArgumentOutOfRangeException>();
        }
    }

    // A length has no sign, so the shift severity must be nonnegative. The other two scale normal noise, which a negative
    // severity mirrors, and NaN of either sign leaves no landscape.
    public static TheoryData<double, double, double, bool> Severities => new()
    {
        { -double.Epsilon, 0, 0, false },
        { double.NaN, 0, 0, false },
        { Math.Abs(double.NaN), 0, 0, false },
        { 0, -double.Epsilon, 0, true },
        { 0, double.NaN, 0, false },
        { 0, 0, -double.Epsilon, true },
        { 0, 0, double.NaN, false }
    };

    [Theory]
    [MemberData(nameof(Severities))]
    public void Constructor_ChecksTheSeverities(double shift, double height, double width, bool accepted)
    {
        var parameters = MovingPeaksDefaults.Scenario2() with { ShiftSeverity = shift, HeightSeverity = height, WidthSeverity = width };

        var create = () => new MovingPeaksProblem(parameters, RandomNumberGenerator.Create(0));

        if (accepted)
        {
            create.ShouldNotThrow();
        }
        else
        {
            create.ShouldThrow<ArgumentOutOfRangeException>();
        }
    }

    // initial height: rejected outside [MinHeight, MaxHeight] = [30, 70] of scenario 2 and for NaN; accepted within.
    public static TheoryData<double, bool> InitialHeights => new()
    {
        { Math.BitDecrement(30.0), false },
        { 30.0, true },
        { 70.0, true },
        { Math.BitIncrement(70.0), false },
        { double.NaN, false }
    };

    [Theory]
    [MemberData(nameof(InitialHeights))]
    public void Constructor_ChecksTheInitialHeightRange(double initialHeight, bool accepted)
    {
        var parameters = MovingPeaksDefaults.Scenario2() with { InitialHeight = initialHeight };

        var create = () => new MovingPeaksProblem(parameters, RandomNumberGenerator.Create(0));

        if (accepted)
        {
            create.ShouldNotThrow();
        }
        else
        {
            create.ShouldThrow<ArgumentOutOfRangeException>();
        }
    }

    // The polar method returns u * sqrt(-2 ln(s) / s) with s = u^2 + v^2, which is z for v = 0 and |u| = exp(-z^2 / 4).
    private static double[] NormalDraws(double z) => [(Math.Sign(z) * Math.Exp(-z * z / 4) + 1) / 2, 0.5];

    private static double Euclidean(double[] a, IReadOnlyList<double> b)
    {
        var s = a.Select((t, i) => t - b[i]).Sum(d => d * d);

        return Math.Sqrt(s);
    }
}
