using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Inspection;
using HEAL.HeuristicLib.Objectives;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Operators.Crossovers;
using HEAL.HeuristicLib.Operators.Mutators;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.Tests.TestSupport.Random;

namespace HEAL.HeuristicLib.Tests.Operators.RealVectors;

public class RemainingRealOperatorMigrationTests
{
    private static readonly RealVector first = [0.2, 0.2, 0.3, 0.5, 0.1];
    private static readonly RealVector second = [0.4, 0.1, 0.3, 0.2, 0.8];
    private static readonly BoundedRealVectorSearchSpace space = new(5, -1, 1);

    [Fact]
    public void BlendAlpha_MatchesReferenceExamples()
    {
        AssertNear(BlendAlphaCrossover.Cross(first, second, new SequenceRandomNumberGenerator(0.5, 0.5, 0.5, 0.5, 0.5), space),
            [0.3, 0.15, 0.3, 0.35, 0.45]);
        AssertNear(BlendAlphaCrossover.Cross(first, second, new SequenceRandomNumberGenerator(0.25, 0.75, 0.25, 0.75, 0.25), space, 0.25),
            [0.225, 0.1875, 0.3, 0.4625, 0.1875]);
        first.ShouldBe(new RealVector(0.2, 0.2, 0.3, 0.5, 0.1));
        second.ShouldBe(new RealVector(0.4, 0.1, 0.3, 0.2, 0.8));
    }

    [Fact]
    public void BlendAlphaBeta_ExpandsTowardTheBetterParentInBothDirections()
    {
        var result = BlendAlphaBetaCrossover.Cross([2, 8], [8, 2], new SequenceRandomNumberGenerator(0, 0.999), [-20], [20], 0.75, 0.25);
        AssertNear(result, [-2.5, 12.488]);
        AssertNear(BlendAlphaBetaCrossover.Cross(first, second, new SequenceRandomNumberGenerator(0.5, 0.5, 0.5, 0.5, 0.5), space, 0.5, 0.5),
            [0.3, 0.15, 0.3, 0.35, 0.45]);
    }

    [Fact]
    public void HeuristicAndRandomConvex_MatchReferenceExamplesWithOneDraw()
    {
        AssertNear(HeuristicCrossover.Cross(first, second, new SequenceRandomNumberGenerator(0.3), space), [0.14, 0.23, 0.3, 0.59, -0.11]);
        AssertNear(RandomConvexCrossover.Cross(first, second, new SequenceRandomNumberGenerator(0.3)), [0.34, 0.13, 0.3, 0.29, 0.59]);
    }

    [Fact]
    public void ExtrapolatingCrossovers_ClampToBounds()
    {
        BlendAlphaCrossover.Cross([0], [1], new SequenceRandomNumberGenerator(0), [0], [1], 1)[0].ShouldBe(0);
        BlendAlphaBetaCrossover.Cross([1], [0], new SequenceRandomNumberGenerator(0.99), [0], [1], 1, 0)[0].ShouldBe(1);
        HeuristicCrossover.Cross([1], [0], new SequenceRandomNumberGenerator(0.5), [0], [1])[0].ShouldBe(1);
    }

    [Fact]
    public void Configurations_ValidateDuringResolutionAndAfterWith()
    {
        Should.Throw<InvalidOperationException>(() => CreateScope().Resolve(new BlendAlphaCrossover { Alpha = -1 }));
        Should.Throw<InvalidOperationException>(() => CreateScope().Resolve(new BlendAlphaBetaCrossover { Beta = double.NaN }));
        Should.Throw<InvalidOperationException>(() => CreateScope().Resolve(new PolynomialAllPositionsMutator { Contiguity = -1 }));
        Should.Throw<InvalidOperationException>(() => CreateScope().Resolve(new PolynomialOnePositionMutator { MaximumManipulation = double.PositiveInfinity }));
        Should.Throw<InvalidOperationException>(() => CreateScope().Resolve(new MichalewiczNonUniformAllPositionsMutator(0)));
        var original = new MichalewiczNonUniformOnePositionMutator(10);
        var invalid = original with { IterationDependency = -1 };
        Should.Throw<InvalidOperationException>(() => CreateScope().Resolve(invalid));
        CreateScope().Resolve(original).ShouldNotBeNull();
    }

    [Fact]
    public void InvalidStaticInputs_FailBeforeRandomness()
    {
        var random = new SequenceRandomNumberGenerator();
        Should.Throw<ArgumentOutOfRangeException>(() => BlendAlphaBetaCrossover.Cross([0], [1], random, [-1], [1], 0, -1));
        Should.Throw<ArgumentOutOfRangeException>(() => MichalewiczNonUniformAllPositionsMutator.Mutate([0], random, [-1], [1], 11, 10));
        Should.Throw<ArgumentOutOfRangeException>(() => MichalewiczNonUniformOnePositionMutator.Mutate([0], random, [-1], [1], 0, 0));
        Should.Throw<ArgumentException>(() => PolynomialOnePositionMutator.Mutate([0], random, [1], [-1]));
        Should.Throw<ArgumentOutOfRangeException>(() => PolynomialAllPositionsMutator.Mutate([0], random, [-1], [1], -1));
    }

    [Fact]
    public void EmptyCandidates_DoNotDrawRandomness()
    {
        var random = new SequenceRandomNumberGenerator();
        BlendAlphaCrossover.Cross([], [], random, [-1], [1]).Count.ShouldBe(0);
        BlendAlphaBetaCrossover.Cross([], [], random, [-1], [1]).Count.ShouldBe(0);
        HeuristicCrossover.Cross([], [], random, [-1], [1]).Count.ShouldBe(0);
        RandomConvexCrossover.Cross([], [], random).Count.ShouldBe(0);
        PolynomialAllPositionsMutator.Mutate([], random, [-1], [1]).Count.ShouldBe(0);
        PolynomialOnePositionMutator.Mutate([], random, [-1], [1]).Count.ShouldBe(0);
        MichalewiczNonUniformAllPositionsMutator.Mutate([], random, [-1], [1], 0, 10).Count.ShouldBe(0);
        MichalewiczNonUniformOnePositionMutator.Mutate([], random, [-1], [1], 0, 10).Count.ShouldBe(0);
    }

    [Theory]
    [InlineData(0, 0.5)]
    [InlineData(5, 0.2928932188134524)]
    [InlineData(10, 0)]
    public void NonUniformMutation_DecaysWithFractionalProgress(int iteration, double expected)
    {
        var result = MichalewiczNonUniformAllPositionsMutator.Mutate([0], new SequenceRandomNumberGenerator(0.2, 0.5), [-1], [1], iteration, 10, 1);
        result[0].ShouldBe(expected, 1e-12);
    }

    [Fact]
    public void NonUniformMutation_DistinguishesOneAndAllPositions()
    {
        RealVector parent = [0, 0];
        var one = MichalewiczNonUniformOnePositionMutator.Mutate(parent, new SequenceRandomNumberGenerator(0.75, 0.5, 0.8), [-1], [1], 0, 10, 1);
        one.ShouldBe(new RealVector(0, -0.5));
        var all = MichalewiczNonUniformAllPositionsMutator.Mutate(parent, new SequenceRandomNumberGenerator(0.2, 0.5, 0.8, 0.5), [-1], [1], 0, 10, 1);
        all.ShouldBe(new RealVector(0.5, -0.5));
        parent.ShouldBe(new RealVector(0, 0));
    }

    [Fact]
    public void NonUniformMutation_EndsWithoutRandomnessEvenWithZeroDependency()
    {
        var parent = new RealVector(0);
        MichalewiczNonUniformOnePositionMutator.Mutate(parent, new SequenceRandomNumberGenerator(), [-1], [1], 10, 10, 0).ShouldBeSameAs(parent);
    }

    [Fact]
    public void Schedule_IsPerExecutorAndAdvancesOncePerSuccessfulNonemptyBatch()
    {
        var configuration = new MichalewiczNonUniformAllPositionsMutator(1);
        var oneSpace = new BoundedRealVectorSearchSpace(1, -1, 1);
        var firstExecutor = CreateScope(oneSpace).Resolve(configuration);
        var secondExecutor = CreateScope(oneSpace).Resolve(configuration);
        firstExecutor.Mutate([], new SequenceRandomNumberGenerator()).ShouldBeEmpty();
        Should.Throw<InvalidOperationException>(() => firstExecutor.Mutate([[0]], new SequenceRandomNumberGenerator()));
        var batch = firstExecutor.Mutate([[0], [0]], new SequenceRandomNumberGenerator(0.2, 0.5, 0.8, 0.5));
        batch.ShouldBe([new RealVector(0.5), new RealVector(-0.5)]);
        firstExecutor.Mutate([[0]], new SequenceRandomNumberGenerator())[0].ShouldBe(new RealVector(0));
        secondExecutor.Mutate([[0]], new SequenceRandomNumberGenerator(0.2, 0.5))[0].ShouldBe(new RealVector(0.5));
    }

    [Fact]
    public void Schedule_IsDeterministicAcrossConcurrencyModes()
    {
        var sequential = new MichalewiczNonUniformOnePositionMutator(5);
        var parallel = sequential with { Concurrency = ExecutionConcurrency.Concurrent(2) };
        var executor = CreateScope().Resolve(sequential);
        var concurrentExecutor = CreateScope().Resolve(parallel);
        for (var iteration = 0; iteration < 6; iteration++)
        {
            var left = executor.Mutate([first, second], RandomNumberGenerator.Create(42 + iteration));
            var right = concurrentExecutor.Mutate([first, second], RandomNumberGenerator.Create(42 + iteration));
            left.ShouldBe(right);
            left.All(space.Contains).ShouldBeTrue();
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Schedule_FollowsTheSharedExecutorAcrossChildScopesAndWrappers(bool allPositions)
    {
        IOperator<Mutation, RealVector> configuration = allPositions
            ? new MichalewiczNonUniformAllPositionsMutator(1)
            : new MichalewiczNonUniformOnePositionMutator(1);
        var searchSpace = new BoundedRealVectorSearchSpace(1, -1, 1);
        var scope = CreateScope(searchSpace);
        var counter = new Counter();
        scope.Share(configuration);

        var executor = scope.Resolve(configuration);
        executor.Mutate([[0]], RandomNumberGenerator.Create(42))[0][0].ShouldNotBe(0);
        var counted = scope.CreateChildScope().Resolve(configuration.Counted(counter));
        counted.Mutate([[0]], new SequenceRandomNumberGenerator())[0].ShouldBe(new RealVector(0));
        scope.Results.Result(counter).CurrentCount.ShouldBe(1);

        var child = scope.CreateChildScope();
        child.Resolve(configuration).ShouldBeSameAs(executor);
        child.Resolve(configuration).Mutate([[0]], new SequenceRandomNumberGenerator())[0].ShouldBe(new RealVector(0));
        CreateScope(searchSpace).Resolve(configuration).Mutate([[0]], RandomNumberGenerator.Create(42))[0][0].ShouldNotBe(0);
    }

    private static ResolutionScope<RealVector, BoundedRealVectorSearchSpace, IProblem<RealVector, BoundedRealVectorSearchSpace>> CreateScope(
        BoundedRealVectorSearchSpace? searchSpace = null)
    {
        var problem = FuncProblem.Create((RealVector candidate) => candidate.Sum(), searchSpace ?? space, SingleObjective.Minimize);
        return ResolutionScope.Create().For<RealVector, BoundedRealVectorSearchSpace, IProblem<RealVector, BoundedRealVectorSearchSpace>>(problem);
    }

    [Fact]
    public void PolynomialVariants_MatchReferenceExamples()
    {
        AssertNear(PolynomialAllPositionsMutator.Mutate(first, new SequenceRandomNumberGenerator(0.2, 0.7, 0.8, 0.01, 0.1), space, 0.8, 0.2),
            [0.120213215256006, 0.249415354697564, 0.379786784743994, 0.322759240811056, -0.0182075293954083]);
        AssertNear(PolynomialOnePositionMutator.Mutate(first, new SequenceRandomNumberGenerator(0.6, 0.2), space, 0.2, 0.7),
            [0.2, 0.2, 0.3, 0.1261980542102, 0.1]);
        first.ShouldBe(new RealVector(0.2, 0.2, 0.3, 0.5, 0.1));
    }

    [Fact]
    public void NewOperators_StayWithinBoundsAcrossSeeds()
    {
        for (var seed = 0; seed < 50; seed++)
        {
            var random = RandomNumberGenerator.Create(seed);
            space.Contains(BlendAlphaCrossover.Cross(first, second, random, space, 10)).ShouldBeTrue();
            space.Contains(BlendAlphaBetaCrossover.Cross(first, second, random, space, 10, 20)).ShouldBeTrue();
            space.Contains(HeuristicCrossover.Cross(first, second, random, space)).ShouldBeTrue();
            space.Contains(RandomConvexCrossover.Cross(first, second, random)).ShouldBeTrue();
            space.Contains(PolynomialAllPositionsMutator.Mutate(first, random, space, 0, 100)).ShouldBeTrue();
            space.Contains(PolynomialOnePositionMutator.Mutate(first, random, space, 0, 100)).ShouldBeTrue();
        }
    }

    private static void AssertNear(RealVector actual, RealVector expected)
    {
        actual.Count.ShouldBe(expected.Count);
        for (var i = 0; i < actual.Count; i++)
            actual[i].ShouldBe(expected[i], 1e-12);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    public void NewConfigurations_RejectEveryInvalidNumericParameter(double value)
    {
        Should.Throw<InvalidOperationException>(() => CreateScope().Resolve(new BlendAlphaCrossover { Alpha = value }));
        Should.Throw<InvalidOperationException>(() => CreateScope().Resolve(new BlendAlphaBetaCrossover { Alpha = value }));
        Should.Throw<InvalidOperationException>(() => CreateScope().Resolve(new BlendAlphaBetaCrossover { Beta = value }));
        Should.Throw<InvalidOperationException>(() => CreateScope().Resolve(new PolynomialAllPositionsMutator { Contiguity = value }));
        Should.Throw<InvalidOperationException>(() => CreateScope().Resolve(new PolynomialAllPositionsMutator { MaximumManipulation = value }));
        Should.Throw<InvalidOperationException>(() => CreateScope().Resolve(new PolynomialOnePositionMutator { Contiguity = value }));
        Should.Throw<InvalidOperationException>(() => CreateScope().Resolve(new PolynomialOnePositionMutator { MaximumManipulation = value }));
        Should.Throw<InvalidOperationException>(() => CreateScope().Resolve(new MichalewiczNonUniformAllPositionsMutator(10) { IterationDependency = value }));
        Should.Throw<InvalidOperationException>(() => CreateScope().Resolve(new MichalewiczNonUniformOnePositionMutator(10) { IterationDependency = value }));
    }

    [Fact]
    public void ExpandedIntervals_AreValidatedBeforeDrawingForAnyCoordinate()
    {
        var random = new SequenceRandomNumberGenerator();
        RealVector lower = [-double.MaxValue];
        RealVector upper = [double.MaxValue];
        Should.Throw<ArgumentException>(() => BlendAlphaCrossover.Cross([0, -double.MaxValue], [1, double.MaxValue], random, lower, upper));
        Should.Throw<ArgumentException>(() => BlendAlphaBetaCrossover.Cross([0, -double.MaxValue], [1, double.MaxValue], random, lower, upper));
        Should.Throw<ArgumentException>(() => HeuristicCrossover.Cross([0, -double.MaxValue], [1, double.MaxValue], random, lower, upper));
    }

    [Fact]
    public void SymmetricBlend_IsParentSymmetricAndFixedCoordinatesStayFixed()
    {
        for (var seed = 0; seed < 100; seed++)
        {
            RealVector left = [-1, 2, 7];
            RealVector right = [1, 4, 7];
            var domain = new BoundedRealVectorSearchSpace(3, new RealVector(-1, 2, 7), new RealVector(1, 4, 7));
            var result = BlendAlphaCrossover.Cross(left, right, RandomNumberGenerator.Create(seed), domain);
            result.ShouldBe(BlendAlphaCrossover.Cross(right, left, RandomNumberGenerator.Create(seed), domain));
            domain.Contains(result).ShouldBeTrue();
            result[2].ShouldBe(7);
            PolynomialAllPositionsMutator.Mutate(left, RandomNumberGenerator.Create(seed), domain)[2].ShouldBe(7);
            MichalewiczNonUniformAllPositionsMutator.Mutate(left, RandomNumberGenerator.Create(seed), domain, 5, 10)[2].ShouldBe(7);
        }
    }
}
