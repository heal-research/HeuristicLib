using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Problems.Dynamic;
using HEAL.HeuristicLib.Tests.TestSupport.Random;

namespace HEAL.HeuristicLib.Tests.Problems.Dynamic.MovingPeaks;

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
        var fx = p.Evaluate([x], TestRandoms.NoRandom)[0][0];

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
        var fx = p.Evaluate([x], TestRandoms.NoRandom)[0][0];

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
        var fx = p.Evaluate([x], TestRandoms.NoRandom)[0][0];

        fx.ShouldBe(40.0, 1e-10);
    }

    [Fact]
    public void Evaluate_DoesNotDrawFromTheEnvironmentRandom()
    {
        var evaluated = new MovingPeaksProblem(Parameters, RandomNumberGenerator.Create(0), Peaks);
        var untouched = new MovingPeaksProblem(Parameters, RandomNumberGenerator.Create(0), Peaks);

        RealVector x = [12.0, 12.0];
        for (var i = 0; i < 3; i++)
        {
            _ = evaluated.Evaluate([x], TestRandoms.NoRandom);
        }

        evaluated.UpdateOnce();
        untouched.UpdateOnce();

        // Equal environments after one update show that evaluation left the environment random stream unchanged.
        evaluated.Peaks().SelectMany(peak => peak.Center.Append(peak.Height).Append(peak.Width))
            .ShouldBe(untouched.Peaks().SelectMany(peak => peak.Center.Append(peak.Height).Append(peak.Width)));
    }

    [Fact]
    public void Update_WithZeroSeverities_DoesNotChangeFitness()
    {
        var rng = RandomNumberGenerator.Create(0);
        var staticParams = Parameters with
        {
            ShiftSeverity = 0,
            HeightSeverity = 0,
            WidthSeverity = 0
        };
        var p = new MovingPeaksProblem(staticParams, rng, Peaks);

        RealVector x = [33.0, 33.0];
        var before = p.Evaluate([x], TestRandoms.NoRandom)[0][0];

        for (var i = 0; i < 5; i++)
        {
            p.UpdateOnce();
        }

        var after = p.Evaluate([x], TestRandoms.NoRandom)[0][0];
        after.ShouldBe(before, 1e-12);
    }

    [Fact]
    public void Update_WithNonzeroSeverities_ChangesFitnessEventually()
    {
        var rng = RandomNumberGenerator.Create(0);
        var p = new MovingPeaksProblem(Parameters, rng, Peaks);

        RealVector x = [33.0, 33.0];
        var before = p.Evaluate([x], TestRandoms.NoRandom)[0][0];

        var changed = false;
        for (var i = 0; i < 50; i++)
        {
            p.UpdateOnce();
            var now = p.Evaluate([x], TestRandoms.NoRandom)[0][0];
            if (now.IsAlmost(before, 1e-12))
            {
                continue;
            }

            changed = true;

            break;
        }

        changed.ShouldBeTrue();
    }

    [Fact]
    public void Update_KeepsHeightsAndWidths_InConfiguredRanges()
    {
        var rng = RandomNumberGenerator.Create(0);
        var p = new MovingPeaksProblem(Parameters, rng, Peaks);

        for (var i = 0; i < 200; i++)
        {
            p.UpdateOnce();

            foreach (var pk in p.Peaks())
            {
                pk.Height.ShouldBeInRange(Parameters.MinHeight, Parameters.MaxHeight);
                pk.Width.ShouldBeInRange(Parameters.MinWidth, Parameters.MaxWidth);
            }
        }
    }

    // Branke (1999), Memory Enhanced Evolutionary Algorithms for Changing Optimization Problems, Proceedings of the
    // 1999 Congress on Evolutionary Computation: each change adds severity * N(0, 1) to the height and width of every
    // peak.
    [Fact]
    public void Update_ChangesHeightsAndWidths_ByNormallyDistributedSteps()
    {
        const int peakCount = 1000;
        const double height = 50.0;
        const double width = 50.0;
        var parameters = new MovingPeaksParameters(1, peakCount, 0, 100, 0, 100, 0, 100, 0, 7, 1);
        var peaks = Enumerable.Range(0, peakCount)
                              .Select(_ => (center: new[] { 50.0 }, height, width))
                              .ToArray();
        var p = new MovingPeaksProblem(parameters, RandomNumberGenerator.Create(0), peaks);

        p.UpdateOnce();

        var updated = p.Peaks().ToArray();
        var heightSteps = updated.Select(pk => (pk.Height - height) / parameters.HeightSeverity).ToArray();
        var widthSteps = updated.Select(pk => (pk.Width - width) / parameters.WidthSeverity).ToArray();

        // P(0 < Z < 1) = P(-1 < Z < 0) = 0.3413 for a standard normal Z; fixed steps of one severity and one-sided
        // steps miss one of the two. With 1000 peaks the binomial standard error is 0.015, and seed 0 keeps the
        // asserted interval of about five standard errors stable.
        foreach (var steps in new[] { heightSteps, widthSteps })
        {
            FractionBetween(steps, 0.0, 1.0).ShouldBeInRange(0.27, 0.42);
            FractionBetween(steps, -1.0, 0.0).ShouldBeInRange(0.27, 0.42);
        }
    }

    // Values that leave their range are reflected at the bounds until they lie within them. The range is [30, 70] for
    // heights and widths alike; the draws give the standard normal value z for both, so the step is severity * z.
    public static TheoryData<string, double, double, double, double> BoundaryCases => new()
    {
        { "negative interior step", 50, 1, -3, 47 },
        { "positive interior step", 50, 1, 3, 53 },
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
    public void Update_KeepsHeightsAndWidths_InRange_WhenSeveritiesExceedTheRanges()
    {
        var parameters = new MovingPeaksParameters(1, 100, 0, 100, 30, 70, 1, 12, 0, 1000, 1000);
        var peaks = Enumerable.Range(0, 100).Select(_ => (center: new[] { 50.0 }, height: 50.0, width: 5.0)).ToArray();
        var p = new MovingPeaksProblem(parameters, RandomNumberGenerator.Create(0), peaks);

        p.UpdateOnce();

        foreach (var pk in p.Peaks())
        {
            pk.Height.ShouldBeInRange(parameters.MinHeight, parameters.MaxHeight);
            pk.Width.ShouldBeInRange(parameters.MinWidth, parameters.MaxWidth);
        }
    }

    [Fact]
    public void Update_KeepsHeightsAndWidths_Fixed_WhenTheirRangesHaveZeroWidth()
    {
        var parameters = new MovingPeaksParameters(1, 100, 0, 100, 50, 50, 5, 5, 0, 7, 1);
        var peaks = Enumerable.Range(0, 100).Select(_ => (center: new[] { 50.0 }, height: 50.0, width: 5.0)).ToArray();
        var p = new MovingPeaksProblem(parameters, RandomNumberGenerator.Create(0), peaks);

        p.UpdateOnce();

        foreach (var pk in p.Peaks())
        {
            pk.Height.ShouldBe(50.0);
            pk.Width.ShouldBe(5.0);
        }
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

    private static double FractionBetween(double[] standardizedSteps, double low, double high) =>
        standardizedSteps.Count(step => step > low && step < high) / (double)standardizedSteps.Length;

    // The polar method returns u * sqrt(-2 ln(s) / s) with s = u^2 + v^2, which is z for v = 0 and |u| = exp(-z^2 / 4).
    private static double[] NormalDraws(double z) => [(Math.Sign(z) * Math.Exp(-z * z / 4) + 1) / 2, 0.5];

    private static double Euclidean(double[] a, IReadOnlyList<double> b)
    {
        var s = a.Select((t, i) => t - b[i]).Sum(d => d * d);

        return Math.Sqrt(s);
    }
}
