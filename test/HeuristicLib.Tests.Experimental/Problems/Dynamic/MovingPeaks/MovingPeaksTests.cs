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

    [Fact]
    public void Evaluate_UsesMaximumOverPeaks()
    {
        var rng = RandomNumberGenerator.Create(0);
        var p = new MovingPeaksProblem(Parameters, rng, Peaks);

        // At (10,10) peak1 gives 50, peak2 gives 30 - 1*sqrt(80^2+80^2) which is negative
        RealVector x = [10.0, 10.0];
        var fx = p.Evaluate([x], TestRandoms.NoRandom)[0][0];

        fx.ShouldBe(50.0, 1e-10);
    }

    [Fact]
    public void Evaluate_FarAway_DecreasesWithDistance()
    {
        var rng = RandomNumberGenerator.Create(0);
        var p = new MovingPeaksProblem(Parameters, rng, Peaks);

        // Near the 50-peak
        RealVector nearPoint = [10.0, 10.0];
        var near = p.Evaluate([nearPoint], TestRandoms.NoRandom)[0][0];
        // Far from both peaks (roughly center-ish but far from 10,10 and 90,90)
        RealVector farPoint = [50.0, 50.0];
        var far = p.Evaluate([farPoint], TestRandoms.NoRandom)[0][0];

        (far < near).ShouldBeTrue();
    }

    [Fact]
    public void Evaluate_DoesNotUseRandomGenerator()
    {
        var rng = RandomNumberGenerator.Create(0);
        var p = new MovingPeaksProblem(Parameters, rng, Peaks);

        // If Evaluate touches RNG, this test should throw
        RealVector x = [12.0, 12.0];
        _ = p.Evaluate([x], TestRandoms.NoRandom)[0][0];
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

    // Branke (1999), Memory Enhanced Evolutionary Algorithms for Changing Optimization Problems, Proceedings of the 1999
    // Congress on Evolutionary Computation: each change adds severity * N(0, 1) to the height and width of every peak.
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

        // P(|Z| < 1) = 0.6827 for a standard normal Z, while fixed steps of one severity never fall inside. With 1000
        // peaks and seed 0 the tolerance of about five binomial standard deviations (0.015) keeps the check stable.
        FractionWithinOneStandardDeviation(heightSteps).ShouldBeInRange(0.6, 0.76);
        FractionWithinOneStandardDeviation(widthSteps).ShouldBeInRange(0.6, 0.76);
    }

    // Branke (1999) reflects a height or width that would leave its range back at the violated bound.
    [Fact]
    public void Update_ReflectsHeightsAndWidths_AtTheirBounds()
    {
        const int peakCount = 200;
        var parameters = new MovingPeaksParameters(1, peakCount, 0, 100, 30, 70, 1, 12, 0, 7, 1);
        var peaks = Enumerable.Range(0, peakCount)
                              .Select(i => (center: new[] { 50.0 }, height: i % 2 == 0 ? parameters.MaxHeight : parameters.MinHeight, width: i % 2 == 0 ? parameters.MaxWidth : parameters.MinWidth))
                              .ToArray();
        var p = new MovingPeaksProblem(parameters, RandomNumberGenerator.Create(0), peaks);

        p.UpdateOnce();

        foreach (var pk in p.Peaks())
        {
            pk.Height.ShouldBeGreaterThan(parameters.MinHeight);
            pk.Height.ShouldBeLessThan(parameters.MaxHeight);
            pk.Width.ShouldBeGreaterThan(parameters.MinWidth);
            pk.Width.ShouldBeLessThan(parameters.MaxWidth);
        }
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

    private static double FractionWithinOneStandardDeviation(double[] standardizedSteps) =>
        standardizedSteps.Count(step => Math.Abs(step) < 1.0) / (double)standardizedSteps.Length;

    private static double Euclidean(double[] a, IReadOnlyList<double> b)
    {
        var s = a.Select((t, i) => t - b[i]).Sum(d => d * d);

        return Math.Sqrt(s);
    }
}
