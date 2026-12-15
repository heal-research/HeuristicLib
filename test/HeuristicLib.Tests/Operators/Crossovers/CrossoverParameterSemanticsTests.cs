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

    // Nonfinite factors: NaN adds no extension, and either infinity extends the interval to both bounds.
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

    // Alpha classes: below zero extrapolates past the second parent, zero and one return a parent, in between interpolates, above one extrapolates past the first; results clamp to [3, 10].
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

    // Alpha classes: negative narrows the interval (-0.5 collapses it to the midpoint), zero spans the parents, positive widens it up to the bounds.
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

    // At -1 the exponent is infinite: an expanding draw spreads without bound, which plain SBX does not clamp, and a
    // contracting draw meets at the midpoint. Just above -1 behaves the same; just below it the expanding draw meets
    // at the midpoint instead. Equal parents never spread, and distinct subnormal parents whose half distance rounds
    // to zero still spread. At a finite spread they are rounded once, so epsilon and two epsilon spread by two give
    // half an epsilon, which rounds to zero.
    [Theory]
    [InlineData(-1.0, 2.0, 10.0, 0.75, double.NegativeInfinity)]
    [InlineData(-1.0, 2.0, 10.0, 0.25, 6.0)]
    [InlineData(-Boundaries.JustBelowOne, 2.0, 10.0, 0.75, double.NegativeInfinity)]
    [InlineData(-Boundaries.JustAboveOne, 2.0, 10.0, 0.75, 6.0)]
    [InlineData(-1.0, 4.0, 4.0, 0.75, 4.0)]
    [InlineData(-1.0, 0.0, double.Epsilon, 0.75, double.NegativeInfinity)]
    [InlineData(0.0, double.Epsilon, 2 * double.Epsilon, 0.75, 0.0)]
    public void Contiguity_SpreadsWithoutBoundOrNotAtAllAtTheSingularity(double contiguity, double first, double second, double spreadDraw, double expected)
    {
        var searchSpace = new BoundedRealVectorSearchSpace(1, minimum: 2, maximum: 10);
        var parents = Parents.From(RealVector.Create(first), RealVector.Create(second));
        var crossover = new SimulatedBinaryCrossover { Contiguity = contiguity };

        var child = crossover.CrossParents(parents, new SequenceRandomNumberGenerator(spreadDraw, 0.0), searchSpace);

        child.ShouldBe(RealVector.Create(expected));
    }

    // Contiguity classes: negative infinity and below -1 (contraction and expansion swap), between -1 and zero, zero,
    // positive, positive infinity and NaN (no spread).
    [Theory]
    [InlineData(double.NegativeInfinity, 2.0)]
    [InlineData(-2.0, 4.0)]
    [InlineData(-0.5, -10.0)]
    [InlineData(0.0, -2.0)]
    [InlineData(1.0, 0.3431457505076194)]
    [InlineData(double.PositiveInfinity, 2.0)]
    [InlineData(double.NaN, 2.0)]
    public void Contiguity_ControlsTheSpreadOfAnExpandingDraw(double contiguity, double expected)
    {
        var searchSpace = new BoundedRealVectorSearchSpace(1, minimum: 2, maximum: 10);
        var parents = Parents.From(RealVector.Create(2.0), RealVector.Create(10.0));
        var crossover = new SimulatedBinaryCrossover { Contiguity = contiguity };

        var child = crossover.CrossParents(parents, new SequenceRandomNumberGenerator(0.75, 0.0), searchSpace);

        child.ShouldHaveSingleItem().ShouldBe(expected, tolerance: 1e-14);
    }

    // A crossed variable with the draw 0.5. Eta classes: below -1, the singularity, zero, positive infinity and NaN; the
    // last two keep the parent value.
    [Theory]
    [InlineData(-2.0, 0.0)]
    [InlineData(-1.0, 5.0)]
    [InlineData(0.0, 2.9)]
    [InlineData(double.PositiveInfinity, 2.0)]
    [InlineData(double.NaN, 2.0)]
    public void SelfAdaptiveCrossover_EtaControlsTheClampedSpread(double eta, double expected)
    {
        var crossover = new SelfAdaptiveSimulatedBinaryCrossover { Eta = eta, ProbVar = 1, ProbExch = 1, ProbBin = 0 };
        var searchSpace = new BoundedRealVectorSearchSpace(1, minimum: 0, maximum: 10);
        var parents = Parents.From(RealVector.Create(2.0), RealVector.Create(8.0));

        var child = crossover.CrossParents(parents, new SequenceRandomNumberGenerator(0.25, 0.0, 0.5, 0.25), searchSpace);

        child.ShouldHaveSingleItem().ShouldBe(expected, tolerance: 1e-12);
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

    // ProbExch is a threshold rate: never for NaN or values at most zero, a draw strictly below it in (0, 1), always from one.
    // The parents are ascending, so the lower child is also the first parent's side.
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

    // Without the exchange the first child takes the lower side whatever the parent order, as in the pymoo source.
    [Fact]
    public void SelfAdaptiveCrossover_WithoutTheExchangeTheFirstChildTakesTheLowerSide()
    {
        var crossover = new SelfAdaptiveSimulatedBinaryCrossover { Eta = double.PositiveInfinity, ProbVar = 1, ProbExch = 0, ProbBin = 1 };
        var searchSpace = new BoundedRealVectorSearchSpace(1, minimum: 0, maximum: 10);

        var (first, second) = crossover.Do(RealVector.Create(8.0), RealVector.Create(2.0), searchSpace, new SequenceRandomNumberGenerator(0.0, 0.0, 0.5, 0.0));

        first.ShouldBe(RealVector.Create(2.0));
        second.ShouldBe(RealVector.Create(8.0));
    }

    // L = 2^1022, so the parents 2L and 3L sum past double.MaxValue. NaN keeps both parents, and Eta = -2 spreads the
    // lower child infinitely, which the clamp cuts at the lower bound 1.5L.
    [Theory]
    [InlineData(double.NaN, 2.0, 3.0)]
    [InlineData(-2.0, 1.5, 3.0)]
    public void SelfAdaptiveCrossover_HugeParentsDoNotMeetOppositeInfinities(double eta, double first, double second)
    {
        var unit = Math.ScaleB(1.0, 1022);
        var crossover = new SelfAdaptiveSimulatedBinaryCrossover { Eta = eta, ProbVar = 1, ProbExch = 1, ProbBin = 0 };
        var searchSpace = new BoundedRealVectorSearchSpace(1, minimum: 1.5 * unit, maximum: 3 * unit);

        var (child1, child2) = crossover.Do(RealVector.Create(2 * unit), RealVector.Create(3 * unit), searchSpace,
            new SequenceRandomNumberGenerator(0.0, 0.0, 0.5, 0.5));

        child1.ShouldBe(RealVector.Create(first * unit));
        child2.ShouldBe(RealVector.Create(second * unit));
    }

    // A spread of one, from a NaN or infinite Eta, keeps both parents exactly, even where the sum of distant parents
    // rounds away the smaller one.
    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void SelfAdaptiveCrossover_ASpreadOfOneKeepsDistantParentsExactly(double eta)
    {
        var crossover = new SelfAdaptiveSimulatedBinaryCrossover { Eta = eta, ProbVar = 1, ProbExch = 1, ProbBin = 0 };
        var searchSpace = new BoundedRealVectorSearchSpace(1, minimum: 0, maximum: 1e20);

        var (child1, child2) = crossover.Do(RealVector.Create(1.0), RealVector.Create(1e20), searchSpace,
            new SequenceRandomNumberGenerator(0.0, 0.0, 0.5, 0.5));

        child1.ShouldBe(RealVector.Create(1.0));
        child2.ShouldBe(RealVector.Create(1e20));
    }

    // The parents are 2e308 apart, which overflows, and each lies 0.5e308 inside its bound, a ratio of one quarter. With
    // Eta = 0 and the draw 0.5 the spread is 2/3 on each side, so the children lie at -2/3e308 and 2/3e308.
    [Fact]
    public void SelfAdaptiveCrossover_KeepsTheBoundRatioWhenTheParentDistanceOverflows()
    {
        var crossover = new SelfAdaptiveSimulatedBinaryCrossover { Eta = 0, ProbVar = 1, ProbExch = 1, ProbBin = 0 };
        var searchSpace = new BoundedRealVectorSearchSpace(1, minimum: -1.5e308, maximum: 1.5e308);

        var (child1, child2) = crossover.Do(RealVector.Create(-1e308), RealVector.Create(1e308), searchSpace,
            new SequenceRandomNumberGenerator(0.0, 0.0, 0.5, 0.5));

        child1.ShouldHaveSingleItem().ShouldBe(-2.0 / 3.0 * 1e308, tolerance: 1e294);
        child2.ShouldHaveSingleItem().ShouldBe(2.0 / 3.0 * 1e308, tolerance: 1e294);
    }

    [Fact]
    public void SimulatedBinaryCrossover_LeavesOutOfBoundsResultUnclamped()
    {
        var searchSpace = new BoundedRealVectorSearchSpace(1, 0.0, 1.0);
        var crossover = new SimulatedBinaryCrossover { Contiguity = 2 };
        var random = new SequenceRandomNumberGenerator(0.999, 0.75);

        var result = crossover.CrossParents(
            Parents.From(RealVector.Create(0.0), RealVector.Create(1.0)),
            random,
            searchSpace);

        result[0].ShouldBeGreaterThan(1.0);
        searchSpace.Contains(result).ShouldBeFalse();
    }

    [Fact]
    public void BoundsClampingMutator_ClampsVectorToSearchSpaceBounds()
    {
        var searchSpace = new BoundedRealVectorSearchSpace(
            2,
            RealVector.Create(0.0, 10.0),
            RealVector.Create(1.0, 11.0));
        var clamper = new BoundsClampingMutator();

        var result = clamper.MutateCandidate(
            RealVector.Create(-1.0, 12.0),
            HEAL.HeuristicLib.Random.RandomNumberGenerator.Create(42),
            searchSpace);

        result.ShouldBe(RealVector.Create(0.0, 11.0));
        searchSpace.Contains(result).ShouldBeTrue();
    }
}
