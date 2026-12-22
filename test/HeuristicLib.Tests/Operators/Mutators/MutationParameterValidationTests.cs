using HEAL.HeuristicLib.Encodings.IntegerVectors;
using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.Tests.TestSupport;
using HEAL.HeuristicLib.Tests.TestSupport.Random;
using IntegerUniformMutator = HEAL.HeuristicLib.Encodings.IntegerVectors.UniformMutator;

namespace HEAL.HeuristicLib.Tests.Operators.Mutators;

public sealed class MutatorParameterSemanticsTests
{
    // NextPositions owns the run-time meaning of these values; resolution must accept them without validation.
    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.NegativeInfinity)]
    [InlineData(Boundaries.JustBelowZero)]
    [InlineData(Boundaries.JustAboveOne)]
    [InlineData(double.PositiveInfinity)]
    public void OutOfRangePositions_Resolve(double value)
    {
        var realSpace = new BoundedRealVectorSearchSpace(1, minimum: 0, maximum: 1);
        var integerSpace = new IntegerVectorSearchSpace(1, IntegerVector.Create(0), IntegerVector.Create(1));
        var realProblem = FuncProblem.Create(static (RealVector _) => 0.0, realSpace, SingleObjective.Minimize);
        var integerProblem = FuncProblem.Create(static (IntegerVector _) => 0.0, integerSpace, SingleObjective.Minimize);

        ResolutionScope.Create(TestContext.Current.CancellationToken)
            .For<RealVector, BoundedRealVectorSearchSpace, IProblem<RealVector, BoundedRealVectorSearchSpace>>(realProblem)
            .Resolve(new GaussianMutator(value, mutationStrength: 1)).ShouldNotBeNull();
        ResolutionScope.Create(TestContext.Current.CancellationToken)
            .For<IntegerVector, IntegerVectorSearchSpace, IProblem<IntegerVector, IntegerVectorSearchSpace>>(integerProblem)
            .Resolve(new IntegerUniformMutator { Positions = value }).ShouldNotBeNull();
    }

    // A fixed positive normal sample is approximately 1.665 standard deviations above the mean.
    [Theory]
    [InlineData(-2.0, 2)]
    [InlineData(0.0, 5)]
    [InlineData(2.0, 8)]
    [InlineData(double.NaN, 0)]
    [InlineData(double.NegativeInfinity, 0)]
    [InlineData(double.PositiveInfinity, 10)]
    public void Sigma_ScalesAndBoundsTheRoundedSample(double value, int expected)
    {
        var candidate = IntegerVector.Create(5);
        var searchSpace = new IntegerVectorSearchSpace(1, IntegerVector.Create(0), IntegerVector.Create(10));
        var mutator = new RoundedNormalMutator { Sigma = value };

        mutator.MutateCandidate(candidate, new SequenceRandomNumberGenerator(0.75, 0.5), searchSpace).ShouldBe([expected]);
    }

    [Fact]
    public void Sigma_MustBeScalarOrMatchTheCandidateLength()
    {
        var candidate = IntegerVector.Create(1, 2, 3);
        var sigma = RealVector.Create(1, 2);
        var searchSpace = new IntegerVectorSearchSpace(3, IntegerVector.Create(0), IntegerVector.Create(10));

        Should.Throw<ArgumentException>(() => RoundedNormalMutator.Mutate(candidate, new SequenceRandomNumberGenerator(), searchSpace, sigma, positions: 1.0))
            .Message.ShouldContain("Minimum, maximum, and sigma");
    }

    [Fact]
    public void CandidateLengthSigma_UsesTheCorrespondingDeviationAtEachPosition()
    {
        var candidate = IntegerVector.Create(5, 5);
        var sigma = RealVector.Create(2, -2);
        var searchSpace = new IntegerVectorSearchSpace(2, IntegerVector.Create(0), IntegerVector.Create(10));

        var mutant = RoundedNormalMutator.Mutate(candidate, new SequenceRandomNumberGenerator(0.75, 0.5, 0.75, 0.5), searchSpace, sigma, positions: 1.0);

        mutant.ShouldBe([8, 2]);
    }

    [Fact]
    public void BoundsMustBeBroadcastableBeforeRandomDraws()
    {
        var integerCandidate = IntegerVector.Create(1, 2);
        var incompatibleIntegerMinimum = IntegerVector.Create(0, 0, 0);
        IntegerVector integerMaximum = 10;
        var realCandidate = RealVector.Create(1, 2);
        var incompatibleRealMinimum = RealVector.Create(0, 0, 0);
        RealVector realMaximum = 10;
        var randomWithoutValues = new SequenceRandomNumberGenerator();

        Should.Throw<ArgumentException>(() => IntegerUniformMutator.Mutate(integerCandidate, randomWithoutValues, incompatibleIntegerMinimum, integerMaximum, positions: 1))
            .Message.ShouldContain("Minimum and maximum");
        Should.Throw<ArgumentException>(() => RoundedNormalMutator.Mutate(integerCandidate, randomWithoutValues, incompatibleIntegerMinimum, integerMaximum, sigma: 1, positions: 1.0))
            .Message.ShouldContain("Minimum, maximum, and sigma");
        Should.Throw<ArgumentException>(() => GaussianMutator.Mutate(realCandidate, randomWithoutValues, incompatibleRealMinimum, realMaximum, positions: 0.5, mutationStrength: 1))
            .Message.ShouldContain("Minimum and maximum");
        Should.Throw<ArgumentException>(() => PolynomialMutator.Mutate(realCandidate, randomWithoutValues, incompatibleRealMinimum, realMaximum, eta: 20, positions: 0.0))
            .ParamName.ShouldBe("minimum");
    }
}
