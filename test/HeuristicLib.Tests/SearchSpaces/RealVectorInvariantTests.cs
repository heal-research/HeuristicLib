using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Objectives;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.SearchSpaces;
using HEAL.HeuristicLib.Tests.TestSupport.Random;

namespace HEAL.HeuristicLib.Tests.SearchSpaces;

public class RealVectorInvariantTests
{
    private static BoundedRealVectorSearchSpace UnitBox => new(length: 3, minimum: -1.0, maximum: 1.0);

    [Fact]
    public void TheSearchSpaceStatesItsLengthAndBounds()
    {
        UnitBox.Invariants.Select(invariant => invariant.Name).ShouldBe(["Length(3)", "Bounds([-1], [1])"]);
    }

    [Theory]
    [InlineData(new[] { -0.5, -0.25, -0.5 }, new[] { 0.5, 0.75, 0.5 }, true)]
    [InlineData(new[] { -1.0 }, new[] { 1.0 }, true)]
    [InlineData(new[] { -0.5, -0.25, -0.5 }, new[] { 1.0 }, true)]
    [InlineData(new[] { -1.0 }, new[] { 0.5, 0.75, 0.5 }, true)]
    [InlineData(new[] { -1.0, 0.0, -1.0 }, new[] { 1.0 }, false)]
    [InlineData(new[] { -1.0 }, new[] { 1.0, 0.5, 1.0 }, false)]
    public void Bounds_ImpliesARequirementThatContainsEachPosition(double[] minimum, double[] maximum, bool expected)
    {
        var actual = new RealVectorBounds(new RealVector(-0.5, -0.25, -0.5), new RealVector(0.5, 0.75, 0.5));
        var requirement = new RealVectorBounds(RealVector.Create(minimum), RealVector.Create(maximum));

        actual.Implies(requirement).ShouldBe(expected);
    }

    [Fact]
    public void ClampingOperatorsAreUsableOverTheSearchSpace()
    {
        SearchSpaceCompatibility.IsCompatible(new GaussianMutator(positions: 0.2, mutationStrength: 0.1), UnitBox).ShouldBeTrue();
        SearchSpaceCompatibility.IsCompatible(new PolynomialMutator(), UnitBox).ShouldBeTrue();
        SearchSpaceCompatibility.IsCompatible(new SinglePointCrossover(), UnitBox).ShouldBeTrue();
        SearchSpaceCompatibility.IsCompatible(new UniformArithmeticCrossover(), UnitBox).ShouldBeTrue();
    }

    /// <summary>
    /// An alpha outside <c>[0, 1]</c> extrapolates beyond the parents, but the result is clamped, so bounds still
    /// hold. The contract says so rather than guessing, and verification confirms it. The commented alternative in
    /// <see cref="UniformArithmeticCrossover"/> shows the contract this operator would carry without that clamp.
    /// </summary>
    [Fact]
    public void BlendCrossoverKeepsItsGuaranteeOutsideTheOrdinaryAlphaRange()
    {
        var extrapolating = new UniformArithmeticCrossover { Alpha = 3.0 };

        SearchSpaceCompatibility.IsCompatible(extrapolating, UnitBox).ShouldBeTrue();

        var random = RandomNumberGenerator.Create(seed: 5);
        var crossed = UniformArithmeticCrossover.Cross(new RealVector(1.0, 1.0, 1.0), new RealVector(-1.0, -1.0, -1.0), random, UnitBox, alpha: 3.0, positions: 1.0);

        UnitBox.Contains(crossed).ShouldBeTrue();
    }

    /// <summary>
    /// A creator whose own bounds reach outside the search space is reported when the configuration is validated. The
    /// run would otherwise throw when it created its first candidate.
    /// </summary>
    [Fact]
    public void ACreatorOverridingBoundsBeyondTheSearchSpaceIsRejected()
    {
        var insideTheSpace = new UniformDistributedCreator { Minimum = new RealVector(-0.5), Maximum = new RealVector(0.5) };
        var beyondTheSpace = new UniformDistributedCreator { Minimum = new RealVector(-5.0), Maximum = new RealVector(5.0) };

        SearchSpaceCompatibility.IsCompatible(insideTheSpace, UnitBox).ShouldBeTrue();

        var incompatibility = SearchSpaceCompatibility.Check(beyondTheSpace, UnitBox).ShouldHaveSingleItem();
        incompatibility.Reason.ShouldBe(IncompatibilityReason.OutputMayLeaveTheSearchSpace);
        incompatibility.InvariantName.ShouldBe("Bounds([-1], [1])");
    }

    /// <summary>
    /// A creator that overrides nothing takes both length and bounds from the search space, so it answers for whatever
    /// space it is checked against rather than making a claim of its own.
    /// </summary>
    [Fact]
    public void ACreatorWithoutOverriddenBoundsTakesBothFromTheSearchSpace()
    {
        var creator = new UniformDistributedCreator();

        creator.Ensures(new RealVectorLength(3)).ShouldBe(true);
        creator.Ensures(new RealVectorBounds(new RealVector(-1.0), new RealVector(1.0))).ShouldBe(true);
        SearchSpaceCompatibility.IsCompatible(creator, UnitBox).ShouldBeTrue();
        SearchSpaceCompatibility.IsCompatible(creator, new BoundedRealVectorSearchSpace(length: 7, minimum: -9.0, maximum: 9.0)).ShouldBeTrue();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AnOutOfRangeOneSidedOverride_IsRejectedWhenCreatingACandidate(bool overrideMinimum)
    {
        var creator = overrideMinimum
            ? new UniformDistributedCreator { Minimum = new RealVector(-1.0, -5.0, 0.0) }
            : new UniformDistributedCreator { Maximum = new RealVector(0.0, 5.0, 1.0) };

        SearchSpaceCompatibility.IsCompatible(creator, UnitBox).ShouldBeTrue();
        Should.Throw<ArgumentException>(() => creator.CreateCandidate(RandomNumberGenerator.Create(42), UnitBox));
    }

    // An override outside the search space bounds, a NaN override or an inverted pair would create candidates outside
    // the space or undefined ones.
    [Theory]
    [InlineData(5.0, null)]
    [InlineData(null, -5.0)]
    [InlineData(double.NaN, null)]
    [InlineData(0.5, -0.5)]
    public void AnOverrideThatLeavesNoInteriorOfTheSpace_IsRejectedWhenCreatingACandidate(double? minimum, double? maximum)
    {
        var creator = new UniformDistributedCreator
        {
            Minimum = minimum is double lower ? new RealVector(lower) : null,
            Maximum = maximum is double upper ? new RealVector(upper) : null
        };

        Should.Throw<ArgumentException>(() => creator.CreateCandidate(RandomNumberGenerator.Create(42), UnitBox));
    }

    // Building rejects bounds the creator cannot sample before any candidate is created: an infinite space bound
    // without an override, an override outside the space, a NaN override and an inverted pair. Finite overrides make
    // an unbounded space sampleable.
    [Theory]
    [InlineData(-1.0, null, null, true)]
    [InlineData(double.NegativeInfinity, null, null, false)]
    [InlineData(double.NegativeInfinity, -1.0, 1.0, true)]
    [InlineData(-1.0, 5.0, null, false)]
    [InlineData(-1.0, null, -5.0, false)]
    [InlineData(-1.0, double.NaN, null, false)]
    [InlineData(-1.0, 0.5, -0.5, false)]
    public void Building_AcceptsOnlyBoundsTheCreatorCanSample(double spaceMinimum, double? minimum, double? maximum, bool builds)
    {
        var space = new BoundedRealVectorSearchSpace(length: 3, minimum: spaceMinimum, maximum: 1.0);
        var problem = FuncProblem.Create((RealVector candidate) => candidate[0], space, SingleObjective.Minimize);
        var creator = new UniformDistributedCreator
        {
            Minimum = minimum is double lower ? new RealVector(lower) : null,
            Maximum = maximum is double upper ? new RealVector(upper) : null
        };

        void Build()
        {
            ResolutionScope.Create().For<RealVector, BoundedRealVectorSearchSpace, IProblem<RealVector, BoundedRealVectorSearchSpace>>(problem).Resolve(creator);
        }

        if (builds)
        {
            Should.NotThrow(Build);
        }
        else
        {
            Should.Throw<InvalidOperationException>(Build);
        }
    }

    [Fact]
    public void AnInfiniteBoundWithoutOverride_IsRejectedWhenCreatingACandidate()
    {
        var unbounded = new BoundedRealVectorSearchSpace(length: 3, minimum: double.NegativeInfinity, maximum: 1.0);

        Should.Throw<ArgumentException>(() => new UniformDistributedCreator().CreateCandidate(RandomNumberGenerator.Create(42), unbounded));
    }

    // A scalar override is compared with each coordinate bound of the space, and finite overrides make sampling inside
    // an unbounded coordinate possible.
    [Fact]
    public void ScalarOverridesInsideCoordinateBoundsOfAnUnboundedSpace_CreateCandidatesInsideTheOverrides()
    {
        var space = new BoundedRealVectorSearchSpace(3, [double.NegativeInfinity, -1.0, -2.0], [double.PositiveInfinity, 1.0, 2.0]);
        var creator = new UniformDistributedCreator { Minimum = new RealVector(-1.0), Maximum = new RealVector(1.0) };

        creator.CreateCandidate(new SequenceRandomNumberGenerator(0.0, 0.5, 0.75), space).ShouldBe(new RealVector(-1.0, 0.0, 0.5));
        Should.Throw<ArgumentException>(() => (creator with { Minimum = new RealVector(-1.5) }).CreateCandidate(RandomNumberGenerator.Create(42), space));
        Should.Throw<ArgumentException>(() => (creator with { Maximum = new RealVector(1.5) }).CreateCandidate(RandomNumberGenerator.Create(42), space));
    }

    [Theory]
    [InlineData(true, new[] { 0.0, 0.5, 0.75 })]
    [InlineData(false, new[] { -1.0, -0.5, -0.25 })]
    public void AOneSidedOverride_UsesTheConfiguredBound(bool overrideMinimum, double[] expected)
    {
        var creator = overrideMinimum
            ? new UniformDistributedCreator { Minimum = new RealVector(0.0) }
            : new UniformDistributedCreator { Maximum = new RealVector(0.0) };
        var random = new SequenceRandomNumberGenerator(0.0, 0.5, 0.75);

        creator.CreateCandidate(random, UnitBox).ShouldBe(new RealVector(expected));
    }

    /// <summary>
    /// Every declaration is checked against behavior, so the compatibility results above rest on contracts that have
    /// been exercised rather than only asserted.
    /// </summary>
    [Fact]
    public void DeclaredContractsHoldWhenTheOperatorsAreRun()
    {
        var samples = Samples().ToArray();
        var random = RandomNumberGenerator.Create(seed: 11);

        OperatorContractVerification.Verify(new GaussianMutator(positions: 1.0, mutationStrength: 5.0), UnitBox, samples,
            candidate => GaussianMutator.Mutate(candidate, random, UnitBox, positions: 1.0, mutationStrength: 5.0)).ShouldBeEmpty();

        OperatorContractVerification.Verify(new UniformArithmeticCrossover { Alpha = 3.0 }, UnitBox, samples,
            candidate => UniformArithmeticCrossover.Cross(candidate, new RealVector(-1.0, -1.0, -1.0), random, UnitBox, alpha: 3.0, positions: 1.0)).ShouldBeEmpty();

        OperatorContractVerification.Verify(new PolynomialMutator(), UnitBox, samples,
            candidate => new PolynomialMutator().MutateCandidate(candidate, random, UnitBox)).ShouldBeEmpty();
    }

    private static IEnumerable<RealVector> Samples()
    {
        yield return new RealVector(0.0, 0.0, 0.0);
        yield return new RealVector(1.0, 1.0, 1.0);
        yield return new RealVector(-1.0, -1.0, -1.0);
        yield return new RealVector(0.75, -0.25, 0.5);
        yield return new RealVector(-0.99, 0.99, 0.01);
    }
}
