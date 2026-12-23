using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Tests.TestSupport;
using HEAL.HeuristicLib.Tests.TestSupport.Random;

namespace HEAL.HeuristicLib.Tests.Operators.Mutators;

public class PolynomialMutatorTests
{
    // The mutation scales by the width of the bounds, so the direct overload rejects an infinite bound before drawing.
    [Fact]
    public void Mutate_RejectsInfiniteBoundsBeforeDrawing()
    {
        Should.Throw<ArgumentException>(() =>
                PolynomialMutator.Mutate([1], new SequenceRandomNumberGenerator(), [0], [double.PositiveInfinity], double.NaN, 1.0))
            .ParamName.ShouldBe("maximum");
    }

    [Fact]
    public void Mutate_KeepsASubnormalValueForAZeroDisplacementOverAnOverflowingWidth()
    {
        // A sample of 0.5 yields a displacement of exactly zero.
        PolynomialMutator.Mutate([double.Epsilon], new SequenceRandomNumberGenerator(0.5), [-double.MaxValue], [double.MaxValue], 20, 1.0)
            .ShouldBe(new RealVector(double.Epsilon));
    }

    [Fact]
    public void Mutate_WorksInHalfUnitsWhenTheWidthOfFiniteBoundsOverflows()
    {
        // At the lower bound with Eta = 0, a sample of 0.95 moves 0.9 of the width 2 * double.MaxValue up: to 0.8 * MaxValue.
        var result = PolynomialMutator.Mutate([-double.MaxValue], new SequenceRandomNumberGenerator(0.95), [-double.MaxValue], [double.MaxValue], 0, 1.0)[0];

        (result / (0.8 * double.MaxValue)).ShouldBe(1.0, 1e-12);
    }

    [Fact]
    public void Mutate_FixedVariable_DoesNotMutate()
    {
        var parent = RealVector.Create(1.0);
        var bounds = RealVector.Create(1.0);

        var result = PolynomialMutator.Mutate(
            parent,
            RandomNumberGenerator.Create(42),
            bounds,
            bounds,
            20,
            1.0);

        result.ShouldBe(parent);
    }

    [Fact]
    public void Mutate_DefaultSelectsEachPositionWithItsDefaultProbability()
    {
        // Two positions select each with probability min(0.5, 1 / 2). The first draw skips position 0, the second
        // selects position 1 and the third is its polynomial sample, which moves it to the lower bound.
        var parent = RealVector.Create(0.5, 0.5);
        var random = new SequenceRandomNumberGenerator(0.9, 0.1, 0.0);

        var result = PolynomialMutator.Mutate(parent, random, minimum: 0, maximum: 1, eta: 20);

        result.ShouldBe(RealVector.Create(0.5, 0));
    }

    [Fact]
    public void Mutate_CountChangesExactlyThatManyPositions()
    {
        var parent = RealVector.Create(0.5, 0.5);
        var random = new SequenceRandomNumberGenerator(0.0, 0.0);

        var result = PolynomialMutator.Mutate(parent, random, minimum: 0, maximum: 1, eta: 20, positions: 1);

        result.ShouldBe(RealVector.Create(0, 0.5));
    }

    // The sample 0.0 reaches the lower bound for any distribution index. At 0.25, Eta = 0 moves linearly and Eta = 1
    // gives (2 * 0.25)^(1/2) - 1 of the half-width below the parent. Below -1 the formula continues, the singularity at
    // -1 and negative infinity leave the parent, and positive infinity and NaN never move.
    [Theory]
    [InlineData(double.NegativeInfinity, 0.25, 0.5)]
    [InlineData(-2.0, 0.25, 0.16666666666666663)]
    [InlineData(-1.0, 0.25, 0.5)]
    [InlineData(20.0, 0.0, 0.0)]
    [InlineData(0.0, 0.25, 0.25)]
    [InlineData(1.0, 0.25, 0.2905694150420949)]
    [InlineData(double.PositiveInfinity, 0.25, 0.5)]
    [InlineData(double.NaN, 0.25, 0.5)]
    public void MutateCandidate_UsesTheDistributionIndex(double eta, double sample, double expected)
    {
        var parent = RealVector.Create(0.5);
        var searchSpace = new BoundedRealVectorSearchSpace(1, minimum: 0.0, maximum: 1.0);
        var mutator = new PolynomialMutator { Eta = eta, Positions = 1.0 };

        var result = mutator.MutateCandidate(parent, new SequenceRandomNumberGenerator(sample), searchSpace);

        result.ShouldHaveSingleItem().ShouldBe(expected, tolerance: 1e-12);
    }

    // At Eta = 0 a sample of 0.25 moves halfway to the lower bound and a sample of 0.75 halfway to the upper bound.
    [Theory]
    [InlineData(0.25, 0.25, 12.5)]
    [InlineData(0.75, 0.75, 17.5)]
    public void Mutate_MovesTowardsTheBoundsOfEachCoordinate(double sample, double first, double second)
    {
        var random = new SequenceRandomNumberGenerator(sample, sample);

        var result = PolynomialMutator.Mutate([0.5, 15], random, minimum: [0, 10], maximum: [1, 20], eta: 0, positions: 1.0);

        result.ShouldBe([first, second]);
    }

    // Beside the singularity the exponent is huge while rounding has moved the distribution just off one, so the step is
    // ill-conditioned. Whatever it is, the child stays a finite value within the bounds.
    [Theory]
    [InlineData(-Boundaries.JustAboveOne, 0.25)]
    [InlineData(-Boundaries.JustAboveOne, 0.75)]
    [InlineData(-Boundaries.JustBelowOne, 0.25)]
    [InlineData(-Boundaries.JustBelowOne, 0.75)]
    public void MutateCandidate_NeighboursOfTheSingularityStayWithinTheBounds(double eta, double sample)
    {
        var searchSpace = new BoundedRealVectorSearchSpace(1, minimum: 0.0, maximum: 1.0);
        var mutator = new PolynomialMutator { Eta = eta, Positions = 1.0 };

        var result = mutator.MutateCandidate(RealVector.Create(0.5), new SequenceRandomNumberGenerator(sample), searchSpace);

        result.ShouldHaveSingleItem().ShouldBeInRange(0.0, 1.0);
    }

    [Fact]
    public void MutateCandidate_SkipsTheMutationSampleForASelectedFixedCoordinate()
    {
        var searchSpace = new BoundedRealVectorSearchSpace(2, RealVector.Create(0.5, 0.0), RealVector.Create(0.5, 1.0));
        var parent = RealVector.Create(0.5, 0.5);

        var mutant = new PolynomialMutator().MutateCandidate(parent, new SequenceRandomNumberGenerator(0.0, 0.0, 0.0), searchSpace);

        mutant.ShouldBe([0.5, 0.0]);
    }
}
