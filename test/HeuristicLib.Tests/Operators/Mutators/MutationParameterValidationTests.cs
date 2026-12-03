using HEAL.HeuristicLib.Encodings.IntegerVectors;
using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Numerics;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Operators.Mutators;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.Tests.TestSupport.Random;
using IntegerUniformMutator = HEAL.HeuristicLib.Encodings.IntegerVectors.UniformMutator;

namespace HEAL.HeuristicLib.Tests.Operators.Mutators;

public sealed class MutatorParameterSemanticsTests
{
    private static readonly IntegerVector emptyIntegerVector = IntegerVector.Create();
    private static readonly RealVector emptyRealVector = RealVector.Create();
    private static readonly IntegerVectorSearchSpace emptyIntegerSearchSpace = new(0, IntegerVector.Create(0), IntegerVector.Create(1));
    private static readonly BoundedRealVectorSearchSpace emptyRealSearchSpace = new(0, minimum: 0, maximum: 1);
    private static readonly IRandomNumberGenerator random = RandomNumberGenerator.Create(42);

    [Theory]
    [InlineData(-0.1)]
    [InlineData(1.1)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    public void OutOfRangePositionsResolveAndRunOnDirectCalls(double value)
    {
        var gaussian = new GaussianMutator(value, mutationStrength: 1);
        var uniform = new IntegerUniformMutator { Positions = value };
        var realProblem = FuncProblem.Create(static (RealVector _) => 0.0, emptyRealSearchSpace, SingleObjective.Minimize);
        var integerProblem = FuncProblem.Create(static (IntegerVector _) => 0.0, emptyIntegerSearchSpace, SingleObjective.Minimize);

        gaussian.Positions.ShouldBe(CountOrFraction.FromFraction(value));
        uniform.Positions.ShouldBe(CountOrFraction.FromFraction(value));
        ResolutionScope.Create()
            .For<RealVector, BoundedRealVectorSearchSpace, IProblem<RealVector, BoundedRealVectorSearchSpace>>(realProblem).Resolve(gaussian).ShouldNotBeNull();
        ResolutionScope.Create()
            .For<IntegerVector, IntegerVectorSearchSpace, IProblem<IntegerVector, IntegerVectorSearchSpace>>(integerProblem).Resolve(uniform).ShouldNotBeNull();
        GaussianMutator.Mutate(emptyRealVector, random, emptyRealSearchSpace, value, mutationStrength: 1).Count.ShouldBe(0);
        IntegerUniformMutator.Mutate(emptyIntegerVector, random, emptyIntegerSearchSpace, value).Count.ShouldBe(0);
    }

    [Theory]
    [InlineData(-0.1)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    public void ArithmeticMutationSettings_PreserveUnconventionalValues(double value)
    {
        var adaptation = new ScaleAdaptation();
        var gaussian = new GaussianMutator(positions: 1.0, mutationStrength: value) { MutationStrengthAdaptation = adaptation };
        var polynomial = new PolynomialMutator { Eta = value };
        var scope = ResolutionScope.Create();
        var executor = scope
            .For<RealVector, BoundedRealVectorSearchSpace, IProblem<RealVector, BoundedRealVectorSearchSpace>>(FuncProblem.Create(static (RealVector _) => 0.0, emptyRealSearchSpace, SingleObjective.Minimize))
            .Resolve(gaussian);

        scope.Resolve(adaptation).Factor *= value;

        gaussian.MutationStrength.ShouldBe(value);
        polynomial.Eta.ShouldBe(value);
        scope.Resolve(adaptation).Factor.ShouldBe(value);
        executor.Mutate([emptyRealVector], random).ShouldBe([emptyRealVector]);
        GaussianMutator.Mutate(emptyRealVector, random, emptyRealSearchSpace, positions: 1.0, mutationStrength: value).ShouldBeSameAs(emptyRealVector);
        PolynomialMutator.Mutate(emptyRealVector, random, emptyRealSearchSpace, eta: value, positions: 0.0).ShouldBeSameAs(emptyRealVector);
    }

    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    public void NonFiniteSigma_ProducesBoundedIntegerCandidates(double value)
    {
        var sigma = RealVector.Create(value);
        var candidate = IntegerVector.Create(5);
        var searchSpace = new IntegerVectorSearchSpace(1, IntegerVector.Create(0), IntegerVector.Create(10));
        var expected = double.IsPositiveInfinity(value) ? 10 : 0;

        var onePosition = RoundedNormalMutator.Mutate(candidate, new SequenceRandomNumberGenerator(0.75, 0.5), searchSpace, sigma, positions: 1);
        var allPositions = RoundedNormalMutator.Mutate(candidate, new SequenceRandomNumberGenerator(0.75, 0.5), searchSpace, sigma, positions: 1.0);

        onePosition.ShouldBe([expected]);
        allPositions.ShouldBe([expected]);
    }

    [Fact]
    public void NegativeSigma_IsPreserved()
    {
        var sigma = RealVector.Create(-0.1);
        var onePosition = new RoundedNormalMutator { Sigma = sigma, Positions = 1 };
        var allPositions = new RoundedNormalMutator { Sigma = sigma, Positions = 1.0 };

        onePosition.Sigma.ShouldBeSameAs(sigma);
        allPositions.Sigma.ShouldBeSameAs(sigma);
        RoundedNormalMutator.Mutate(emptyIntegerVector, random, emptyIntegerSearchSpace, sigma, positions: 1).ShouldBeSameAs(emptyIntegerVector);
        RoundedNormalMutator.Mutate(emptyIntegerVector, random, emptyIntegerSearchSpace, sigma, positions: 1.0).ShouldBeSameAs(emptyIntegerVector);
    }

    [Fact]
    public void EmptySigma_IsCompatibleWithAnEmptyCandidate()
    {
        var sigma = RealVector.Create();
        var onePosition = new RoundedNormalMutator { Sigma = sigma, Positions = 1 };
        var allPositions = new RoundedNormalMutator { Sigma = sigma, Positions = 1.0 };

        onePosition.Sigma.ShouldBeSameAs(sigma);
        allPositions.Sigma.ShouldBeSameAs(sigma);
        RoundedNormalMutator.Mutate(emptyIntegerVector, random, emptyIntegerSearchSpace, sigma, positions: 1).ShouldBeSameAs(emptyIntegerVector);
        RoundedNormalMutator.Mutate(emptyIntegerVector, random, emptyIntegerSearchSpace, sigma, positions: 1.0).ShouldBeSameAs(emptyIntegerVector);
    }

    [Fact]
    public void Sigma_MustBeScalarOrMatchTheCandidateLength()
    {
        var candidate = IntegerVector.Create(1, 2, 3);
        var sigma = RealVector.Create(1, 2);
        var searchSpace = new IntegerVectorSearchSpace(3, IntegerVector.Create(0), IntegerVector.Create(10));
        var randomWithoutValues = new SequenceRandomNumberGenerator();

        Should.Throw<ArgumentException>(() => RoundedNormalMutator.Mutate(candidate, randomWithoutValues, searchSpace, sigma, positions: 1))
            .Message.ShouldContain("Minimum, maximum, and sigma");
        Should.Throw<ArgumentException>(() => RoundedNormalMutator.Mutate(candidate, randomWithoutValues, searchSpace, sigma, positions: 1.0))
            .Message.ShouldContain("Minimum, maximum, and sigma");
    }

    [Fact]
    public void CandidateLengthSigma_IsAccepted()
    {
        var candidate = IntegerVector.Create(5, 5);
        var sigma = RealVector.Create(0, 0);
        var searchSpace = new IntegerVectorSearchSpace(2, IntegerVector.Create(0), IntegerVector.Create(10));

        RoundedNormalMutator.Mutate(candidate, RandomNumberGenerator.Create(42), searchSpace, sigma, positions: 1).ShouldBe(candidate);
        RoundedNormalMutator.Mutate(candidate, RandomNumberGenerator.Create(42), searchSpace, sigma, positions: 1.0).ShouldBe(candidate);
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
        Should.Throw<ArgumentException>(() => IntegerUniformMutator.Mutate(integerCandidate, randomWithoutValues, incompatibleIntegerMinimum, integerMaximum, positions: 0.5))
            .Message.ShouldContain("Minimum and maximum");
        Should.Throw<ArgumentException>(() => RoundedNormalMutator.Mutate(integerCandidate, randomWithoutValues, incompatibleIntegerMinimum, integerMaximum, sigma: 1, positions: 1))
            .Message.ShouldContain("Minimum, maximum, and sigma");
        Should.Throw<ArgumentException>(() => RoundedNormalMutator.Mutate(integerCandidate, randomWithoutValues, incompatibleIntegerMinimum, integerMaximum, sigma: 1, positions: 1.0))
            .Message.ShouldContain("Minimum, maximum, and sigma");
        Should.Throw<ArgumentException>(() => GaussianMutator.Mutate(realCandidate, randomWithoutValues, incompatibleRealMinimum, realMaximum, positions: 0.5, mutationStrength: 1))
            .Message.ShouldContain("Minimum and maximum");
        Should.Throw<ArgumentException>(() => PolynomialMutator.Mutate(realCandidate, randomWithoutValues, incompatibleRealMinimum, realMaximum, eta: 20, positions: 0.0))
            .Message.ShouldContain("Minimum and maximum");
    }
}
