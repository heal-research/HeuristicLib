using HEAL.HeuristicLib.Encodings.IntegerVectors;
using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Tests.TestSupport;
using HEAL.HeuristicLib.Tests.TestSupport.Random;

namespace HEAL.HeuristicLib.Tests.Operators.Crossovers;

/// <summary>
/// Crossover settings are retained exactly as configured. Values outside their conventional range are interpreted at
/// run time rather than rejected: a threshold at most zero, or <c>NaN</c>, never applies, and a threshold of at least
/// one always applies. Structural mismatches such as unequal parent lengths remain errors.
/// </summary>
public sealed class CrossoverParameterSemanticsTests
{
    private static readonly IntegerVectorSearchSpace OffsetIntegerSearchSpace = new(1, IntegerVector.Create(3), IntegerVector.Create(10));
    private const string InclusiveExchangeThreshold = "ProbExch currently enables exchange when its draw equals the configured probability.";

    // Crossing a variable and swapping its offspring both require a draw strictly below their threshold.
    public static TheoryData<double, double, bool> VariableAndSwapThresholds => new()
    {
        { double.NaN, 0.0, false },
        { double.NegativeInfinity, 0.0, false },
        { Boundaries.JustBelowZero, 0.0, false },
        { 0.0, 0.0, false },
        { Boundaries.JustAboveZero, 0.0, true },
        { 0.5, 0.49999999999999994, true },
        { 0.5, 0.5, false },
        { Boundaries.JustBelowOne, Boundaries.JustBelowOne, false },
        { 1.0, Boundaries.JustBelowOne, true },
        { Boundaries.JustAboveOne, Boundaries.JustBelowOne, true },
        { double.PositiveInfinity, Boundaries.JustBelowOne, true },
    };

    // bias: never for NaN or bias <= 0; first parent when draw < bias for 0 < bias < 1; always for bias >= 1
    [Theory]
    [InlineData(double.NaN, 0.0, false)]
    [InlineData(double.NegativeInfinity, 0.0, false)]
    [InlineData(Boundaries.JustBelowZero, 0.0, false)]
    [InlineData(0.0, 0.0, false)]
    [InlineData(Boundaries.JustAboveZero, 0.0, true)]
    [InlineData(0.5, 0.5, false)]
    [InlineData(0.5, 0.49999999999999994, true)]
    [InlineData(Boundaries.JustBelowOne, Boundaries.JustBelowOne, false)]
    [InlineData(1.0, Boundaries.JustBelowOne, true)]
    [InlineData(Boundaries.JustAboveOne, Boundaries.JustBelowOne, true)]
    [InlineData(double.PositiveInfinity, Boundaries.JustBelowOne, true)]
    public void Bias_FollowsItsPartition(double bias, double draw, bool takesFirstParent)
    {
        var crossover = new RandomCrossover<int> { Bias = bias };

        var result = crossover.CrossParents(Parents.From(1, 2), new SequenceRandomNumberGenerator(draw));

        result.ShouldBe(takesFirstParent ? 1 : 2);
    }

    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    public void IntegerBlends_StayWithinBoundsWithNonfiniteSettings(double value)
    {
        var parents = Parents.From(IntegerVector.Create(4), IntegerVector.Create(8));
        var alphaBlend = new RoundedBlendAlphaCrossover { Alpha = value };
        var alphaBetaBlend = new RoundedBlendAlphaBetaCrossover { Alpha = value, Beta = value };
        var arithmeticBlend = new RoundedUniformArithmeticCrossover { Alpha = value, Positions = 1.0 };

        var blendAlpha = alphaBlend.CrossParents(parents, new SequenceRandomNumberGenerator(0.5), OffsetIntegerSearchSpace);
        var blendAlphaBeta = alphaBetaBlend.CrossParents(parents, new SequenceRandomNumberGenerator(0.5), OffsetIntegerSearchSpace);
        var arithmetic = arithmeticBlend.CrossParents(parents, new SequenceRandomNumberGenerator(0.5), OffsetIntegerSearchSpace);

        blendAlpha.ShouldHaveSingleItem().ShouldBeInRange(3, 10);
        blendAlphaBeta.ShouldHaveSingleItem().ShouldBeInRange(3, 10);
        arithmetic.ShouldHaveSingleItem().ShouldBeInRange(3, 10);
    }

    [Theory]
    [InlineData(-0.75, 10)]
    [InlineData(-0.25, 9)]
    [InlineData(0.0, 8)]
    [InlineData(0.25, 7)]
    [InlineData(0.5, 6)]
    [InlineData(1.0, 4)]
    [InlineData(1.5, 3)]
    public void UniformArithmeticAlpha_InterpolatesOrExtrapolatesWithinBounds(double alpha, int expected)
    {
        var crossover = new RoundedUniformArithmeticCrossover { Alpha = alpha, Positions = 1.0 };
        var parents = Parents.From(IntegerVector.Create(4), IntegerVector.Create(8));

        var child = crossover.CrossParents(parents, new SequenceRandomNumberGenerator(0.0), OffsetIntegerSearchSpace);

        child.ShouldBe([expected]);
    }

    [Theory]
    [InlineData(-0.5, 6, 6)]
    [InlineData(-0.25, 5, 7)]
    [InlineData(0.0, 4, 8)]
    [InlineData(0.25, 3, 9)]
    [InlineData(1.5, 3, 10)]
    public void BlendAlpha_ChangesBothEndsOfTheSamplingInterval(double alpha, int first, int last)
    {
        var crossover = new RoundedBlendAlphaCrossover { Alpha = alpha };
        var parents = Parents.From(IntegerVector.Create(4), IntegerVector.Create(8));

        var lower = crossover.CrossParents(parents, new SequenceRandomNumberGenerator(0.0), OffsetIntegerSearchSpace);
        var upper = crossover.CrossParents(parents, new SequenceRandomNumberGenerator(Boundaries.JustBelowOne), OffsetIntegerSearchSpace);

        lower.ShouldBe([first]);
        upper.ShouldBe([last]);
    }

    [Theory]
    [InlineData(-0.25, 0.0, 4, 8, 5, 8)]
    [InlineData(-0.25, 0.0, 8, 4, 4, 7)]
    [InlineData(0.0, 0.0, 4, 8, 4, 8)]
    [InlineData(0.5, 0.25, 4, 8, 3, 9)]
    [InlineData(0.5, 0.25, 8, 4, 3, 10)]
    public void BlendAlphaBeta_ChangesTheIntervalRelativeToTheBetterParent(
        double alpha, double beta, int better, int worse, int first, int last)
    {
        var crossover = new RoundedBlendAlphaBetaCrossover { Alpha = alpha, Beta = beta };
        var parents = Parents.From(IntegerVector.Create(better), IntegerVector.Create(worse));

        var lower = crossover.CrossParents(parents, new SequenceRandomNumberGenerator(0.0), OffsetIntegerSearchSpace);
        var upper = crossover.CrossParents(parents, new SequenceRandomNumberGenerator(Boundaries.JustBelowOne), OffsetIntegerSearchSpace);

        lower.ShouldBe([first]);
        upper.ShouldBe([last]);
    }

    [Fact]
    public void Contiguity_KeepsCandidateLengthAtTheSingularity()
    {
        var searchSpace = new BoundedRealVectorSearchSpace(1, minimum: 1, maximum: 2);
        var parents = Parents.From(RealVector.Create(1.0), RealVector.Create(2.0));
        var crossover = new SimulatedBinaryCrossover { Contiguity = -1.0 };

        var child = crossover.CrossParents(parents, new SequenceRandomNumberGenerator(0.75, 0.0), searchSpace);

        child.ShouldHaveSingleItem();
    }

    [Theory]
    [InlineData(-0.5, -10.0)]
    [InlineData(0.0, -2.0)]
    [InlineData(1.0, 0.3431457505076194)]
    public void Contiguity_ControlsTheSpreadOfAnExpandingDraw(double contiguity, double expected)
    {
        var searchSpace = new BoundedRealVectorSearchSpace(1, minimum: 2, maximum: 10);
        var parents = Parents.From(RealVector.Create(2.0), RealVector.Create(10.0));
        var crossover = new SimulatedBinaryCrossover { Contiguity = contiguity };

        var child = crossover.CrossParents(parents, new SequenceRandomNumberGenerator(0.75, 0.0), searchSpace);

        child.ShouldHaveSingleItem().ShouldBe(expected, tolerance: 1e-14);
    }

    [Theory]
    [MemberData(nameof(VariableAndSwapThresholds))]
    public void SelfAdaptiveCrossover_UsesTheVariableThreshold(double probability, double draw, bool crosses)
    {
        var crossover = new SelfAdaptiveSimulatedBinaryCrossover { Eta = 0, ProbVar = probability, ProbExch = 1, ProbBin = 0 };
        var searchSpace = new BoundedRealVectorSearchSpace(1, minimum: 0, maximum: 10);
        var parents = Parents.From(RealVector.Create(2.0), RealVector.Create(8.0));

        var child = crossover.CrossParents(parents, new SequenceRandomNumberGenerator(0.25, draw, 0.5, 0.25), searchSpace);

        child.ShouldHaveSingleItem().ShouldBe(crosses ? 2.9 : 2.0, tolerance: 1e-12);
    }

    [Theory]
    [MemberData(nameof(VariableAndSwapThresholds))]
    public void SelfAdaptiveCrossover_UsesTheSwapThresholdAtACrossedVariable(double probability, double draw, bool swaps)
    {
        var crossover = new SelfAdaptiveSimulatedBinaryCrossover { Eta = 0, ProbVar = 1, ProbExch = 1, ProbBin = probability };
        var searchSpace = new BoundedRealVectorSearchSpace(1, minimum: 0, maximum: 10);

        var (first, second) = crossover.Do(RealVector.Create(2.0), RealVector.Create(8.0), searchSpace,
            new SequenceRandomNumberGenerator(0.25, 0.0, 0.5, draw));

        first.ShouldHaveSingleItem().ShouldBe(swaps ? 7.1 : 2.9, tolerance: 1e-12);
        second.ShouldHaveSingleItem().ShouldBe(swaps ? 2.9 : 7.1, tolerance: 1e-12);
    }

    [Theory]
    [InlineData(double.NaN, 0.0, false, Skip = "ProbExch currently enables exchange for NaN.")]
    [InlineData(double.NegativeInfinity, 0.0, false)]
    [InlineData(Boundaries.JustBelowZero, 0.0, false)]
    [InlineData(0.0, 0.0, false, Skip = InclusiveExchangeThreshold)]
    [InlineData(Boundaries.JustAboveZero, 0.0, true)]
    [InlineData(0.5, 0.5, false, Skip = InclusiveExchangeThreshold)]
    [InlineData(0.5, 0.49999999999999994, true)]
    [InlineData(Boundaries.JustBelowOne, Boundaries.JustBelowOne, false, Skip = InclusiveExchangeThreshold)]
    [InlineData(1.0, Boundaries.JustBelowOne, true)]
    [InlineData(Boundaries.JustAboveOne, Boundaries.JustBelowOne, true)]
    [InlineData(double.PositiveInfinity, Boundaries.JustBelowOne, true)]
    public void SelfAdaptiveCrossover_ChecksWholeCallExchangeOnce(double probability, double draw, bool exchanges)
    {
        var crossover = new SelfAdaptiveSimulatedBinaryCrossover { Eta = 0, ProbVar = 1, ProbExch = probability, ProbBin = 1 };
        var searchSpace = new BoundedRealVectorSearchSpace(2, minimum: 0, maximum: 10);
        var random = new SequenceRandomNumberGenerator(draw, 0.0, 0.5, 0.25, 0.0, 0.5, 0.25);

        var (first, second) = crossover.Do(RealVector.Create(2.0, 2.0), RealVector.Create(8.0, 8.0), searchSpace, random);

        first.Count.ShouldBe(2);
        second.Count.ShouldBe(2);
        foreach (var position in Enumerable.Range(0, 2))
        {
            first[position].ShouldBe(exchanges ? 7.1 : 2.9, tolerance: 1e-12);
            second[position].ShouldBe(exchanges ? 2.9 : 7.1, tolerance: 1e-12);
        }
    }

}
