using System.Collections.Concurrent;
using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Inspection;
using HEAL.HeuristicLib.Numerics;
using HEAL.HeuristicLib.Objectives;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Operators.Mutators;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.SearchSpaces;
using HEAL.HeuristicLib.Tests.TestSupport;
using HEAL.HeuristicLib.Tests.TestSupport.Random;

namespace HEAL.HeuristicLib.Tests.Operators.RealVectors;

public class RealVectorMutatorTests
{
    [Fact]
    public void NonUniformSchedule_AdvancesExactlyOncePerConcurrentBatch()
    {
        // The workers start together, so their batches overlap. The schedule has one step more than the concurrent
        // batches: a batch before the last step draws a value, which the empty sequence generator rejects without
        // advancing the schedule, and a batch after it draws nothing. A lost increment leaves two steps and an extra
        // increment leaves none.
        const int workers = 8;
        const int batchesPerWorker = 2_500;
        const int batches = workers * batchesPerWorker;
        var executor = CreateScope(new BoundedRealVectorSearchSpace(1, -1, 1)).Resolve(new NonUniformMutator(batches + 1) { Positions = 1.0 });
        using var start = new Barrier(workers);
        var failures = new ConcurrentQueue<Exception>();
        var threads = Enumerable.Range(0, workers).Select(worker => new Thread(() =>
        {
            try
            {
                start.SignalAndWait(TestContext.Current.CancellationToken);
                for (var batch = 0; batch < batchesPerWorker; batch++)
                {
                    executor.Mutate([[0]], RandomNumberGenerator.Create((worker * batchesPerWorker) + batch));
                }
            }
            catch (Exception exception)
            {
                failures.Enqueue(exception);
            }
        })).ToList();

        threads.ForEach(thread => thread.Start());
        threads.ForEach(thread => thread.Join());

        failures.ShouldBeEmpty();
        Should.Throw<InvalidOperationException>(() => executor.Mutate([[0]], new SequenceRandomNumberGenerator()));
        executor.Mutate([[0]], RandomNumberGenerator.Create(batches));
        executor.Mutate([[0]], new SequenceRandomNumberGenerator()).ShouldHaveSingleItem().ShouldBe(new RealVector(0));
    }

    private static readonly RealVector first = [0.2, 0.2, 0.3, 0.5, 0.1];
    private static readonly RealVector second = [0.4, 0.1, 0.3, 0.2, 0.8];
    private static readonly BoundedRealVectorSearchSpace space = new(5, -1, 1);

    [Fact]
    public void Uniform_UsesCoordinateBoundsAndPreservesParent()
    {
        RealVector parent = [1, 12, 23];
        var result = UniformMutator.Mutate(parent, new SequenceRandomNumberGenerator(0.5, 0.25), [0, 10, 20], [8, 18, 28], positions: 1);
        result.ShouldBe(new RealVector(1, 12, 23));
        var changed = UniformMutator.Mutate(parent, new SequenceRandomNumberGenerator(0.5, 0.5), [0, 10, 20], [8, 18, 28], positions: 1);
        changed.ShouldBe(new RealVector(1, 14, 23));
        parent.ShouldBe(new RealVector(1, 12, 23));
    }

    [Fact]
    public void Uniform_ResamplesEverySelectedPosition()
    {
        new UniformMutator().Positions.ShouldBe(1);
        UniformMutator.Mutate([1, 2], new SequenceRandomNumberGenerator(0.25, 0.75), [0], [8], positions: 1.0)
            .ShouldBe(new RealVector(2, 6));
    }

    [Fact]
    public void Uniform_BroadcastsBoundsAndSupportsFixedCoordinates()
    {
        UniformMutator.Mutate([1, 2], new SequenceRandomNumberGenerator(0, 0.75), [0], [8], positions: 1)
            .ShouldBe(new RealVector(6, 2));
        UniformMutator.Mutate([2], new SequenceRandomNumberGenerator(), [2], [2], positions: 1)
            .ShouldBe(new RealVector(2));
    }

    [Fact]
    public void Uniform_RejectsInvalidInputsBeforeDrawingRandomness()
    {
        var random = new SequenceRandomNumberGenerator();
        Should.Throw<ArgumentException>(() => UniformMutator.Mutate([0, 0], random, [0, 0, 0], [1], positions: 1));
        Should.Throw<ArgumentException>(() => UniformMutator.Mutate([0], random, [1], [0], positions: 1));
        Should.Throw<ArgumentException>(() => UniformMutator.Mutate([0], random, [0], [double.PositiveInfinity], positions: 1));
    }

    [Fact]
    public void Uniform_DoesNotOverflowForOppositeExtremeBounds()
    {
        var result = UniformMutator.Mutate([0], new SequenceRandomNumberGenerator(0.5), [-double.MaxValue], [double.MaxValue], positions: 1);
        result[0].ShouldBe(0);
    }

    [Fact]
    public void ConvexSamplingMutators_RequireFiniteBoundsInTheirContract()
    {
        var finite = new BoundedRealVectorSearchSpace(2, [-10, 0], [0, 10]);
        var infinite = new BoundedRealVectorSearchSpace(2, double.NegativeInfinity, double.PositiveInfinity);
        SearchSpaceCompatibility.IsCompatible(new UniformMutator(), finite).ShouldBeTrue();
        SearchSpaceCompatibility.IsCompatible(new BreederGeneticAlgorithmMutator(), finite).ShouldBeTrue();
        SearchSpaceCompatibility.IsCompatible(new NonUniformMutator(10), finite).ShouldBeTrue();
        SearchSpaceCompatibility.IsCompatible(new UniformMutator(), infinite).ShouldBeFalse();
        SearchSpaceCompatibility.IsCompatible(new BreederGeneticAlgorithmMutator(), infinite).ShouldBeFalse();
        SearchSpaceCompatibility.IsCompatible(new NonUniformMutator(10), infinite).ShouldBeFalse();
    }

    // The polar method maps the draws 0.75 and 0.5 to u = 0.5 and s = 0.25, a positive sample, and the draws 0.5 and
    // 0.75 to u = 0, a zero sample. Strength classes: NaN, negative infinity, negative, zero with its subnormal
    // neighbours (whose noise rounds to zero), positive and positive infinity.
    [Theory]
    [InlineData(double.NaN, 0.75, 0.5, 0.0)]
    [InlineData(double.NegativeInfinity, 0.75, 0.5, -1.0)]
    [InlineData(-0.1, 0.75, 0.5, -0.16651092223153955)]
    [InlineData(-double.Epsilon, 0.75, 0.5, 0.0)]
    [InlineData(0.0, 0.75, 0.5, 0.0)]
    [InlineData(double.Epsilon, 0.75, 0.5, 0.0)]
    [InlineData(0.1, 0.75, 0.5, 0.16651092223153955)]
    [InlineData(double.PositiveInfinity, 0.75, 0.5, 1.0)]
    [InlineData(double.PositiveInfinity, 0.5, 0.75, 0.0)]
    public void Gaussian_AddsNormalNoiseWithMutationStrengthAsStandardDeviation(double strength, double firstDraw, double secondDraw, double expected)
    {
        var result = GaussianMutator.Mutate([0], new SequenceRandomNumberGenerator(firstDraw, secondDraw), [-1], [1], positions: 1.0, mutationStrength: strength);

        result[0].ShouldBe(expected, 1e-12);
    }

    [Fact]
    public void Gaussian_KeepsAnInfinitePositionWhenOppositeInfiniteNoiseWouldGiveNaN()
    {
        GaussianMutator.Mutate([double.NegativeInfinity], new SequenceRandomNumberGenerator(0.75, 0.5), [double.NegativeInfinity], [double.PositiveInfinity],
                positions: 1.0, mutationStrength: double.PositiveInfinity)
            .ShouldBe(new RealVector(double.NegativeInfinity));
    }

    [Fact]
    public void Gaussian_NoiseHasZeroMeanAndTheConfiguredStandardDeviation()
    {
        const int samples = 20_000;
        const double sigma = 2;
        var random = RandomNumberGenerator.Create(42);
        var values = new double[samples];
        for (var i = 0; i < samples; i++)
            values[i] = GaussianMutator.Mutate([0], random, [-1e6], [1e6], positions: 1.0, mutationStrength: sigma)[0];

        var mean = values.Average();
        var standardDeviation = Math.Sqrt(values.Sum(value => (value - mean) * (value - mean)) / (samples - 1));
        mean.ShouldBe(0, 0.1);
        standardDeviation.ShouldBe(sigma, 0.1);
        values.Count(value => Math.Abs(value) > sigma).ShouldBeInRange(samples / 4, samples * 2 / 5);
    }

    [Fact]
    public void Gaussian_ChangesOnlySelectedPositionsAndClampsToBounds()
    {
        GaussianMutator.Mutate([0, 0, 0], new SequenceRandomNumberGenerator(0.5, 0.75, 0.5), [-1], [1], positions: 1, mutationStrength: 100)
            .ShouldBe(new RealVector(0, 1, 0));
    }

    // The draw 0.5 sets the step and 0.2 moves toward the upper bound. Progress classes before the end: start and
    // interior; NonUniform_ACompleteScheduleReturnsTheParentWithoutRandomness covers the rest. Dependency classes: NaN,
    // negative infinity, negative, zero, one and positive infinity.
    [Theory]
    [InlineData(0, 10, 1.0, 0.5)]
    [InlineData(5, 10, 1.0, 0.2928932188134524)]
    [InlineData(5, 10, double.NaN, 0.5)]
    [InlineData(5, 10, double.NegativeInfinity, 1.0)]
    [InlineData(5, 10, -1.0, 0.75)]
    [InlineData(5, 10, 0.0, 0.5)]
    [InlineData(5, 10, double.PositiveInfinity, 0.0)]
    [InlineData(0, 10, double.PositiveInfinity, 0.5)]
    public void NonUniform_DecaysWithFractionalProgress(int iteration, int maximumIterations, double dependency, double expected)
    {
        var result = NonUniformMutator.Mutate([0], new SequenceRandomNumberGenerator(0.5, 0.2), new BoundedRealVectorSearchSpace(1, -1, 1),
            iteration, maximumIterations, 1.0, dependency);
        result[0].ShouldBe(expected, 1e-12);
    }

    [Fact]
    public void NonUniform_DistinguishesCountsFromFractions()
    {
        RealVector parent = [0, 0];
        new NonUniformMutator(10).Positions.ShouldBe(1);
        var one = NonUniformMutator.Mutate(parent, new SequenceRandomNumberGenerator(0.75, 0.5, 0.8), [-1], [1], 0, 10, 1, 1);
        one.ShouldBe(new RealVector(0, -0.5));
        var all = NonUniformMutator.Mutate(parent, new SequenceRandomNumberGenerator(0.5, 0.2, 0.5, 0.8), [-1], [1], 0, 10, 1.0, 1);
        all.ShouldBe(new RealVector(0.5, -0.5));
        parent.ShouldBe(new RealVector(0, 0));
    }

    // Progress classes of a complete schedule: the end, beyond the end, and a maximum of zero or below. Zero dependency
    // would otherwise keep the full step size.
    [Theory]
    [InlineData(10, 10)]
    [InlineData(11, 10)]
    [InlineData(0, 0)]
    [InlineData(0, -1)]
    public void NonUniform_ACompleteScheduleReturnsTheParentWithoutRandomness(int iteration, int maximumIterations)
    {
        var parent = new RealVector(0);
        NonUniformMutator.Mutate(parent, new SequenceRandomNumberGenerator(), [-1], [1], iteration, maximumIterations, 1, 0).ShouldBeSameAs(parent);
    }

    [Fact]
    public void NonUniform_InvalidStaticInputsFailBeforeRandomness()
    {
        var random = new SequenceRandomNumberGenerator();
        Should.Throw<ArgumentOutOfRangeException>(() => NonUniformMutator.Mutate([0], random, [-1], [1], -1, 10, 1));
        Should.Throw<ArgumentException>(() => NonUniformMutator.Mutate([0], random, [-1], [double.PositiveInfinity], 0, 10, 1));
    }

    [Fact]
    public void NonUniform_ANonpositiveMaximumStartsWithTheScheduleComplete()
    {
        var executor = CreateScope().Resolve(new NonUniformMutator(0) { IterationDependency = double.NaN });

        executor.Mutate([first], new SequenceRandomNumberGenerator()).ShouldHaveSingleItem().ShouldBeSameAs(first);
    }

    [Fact]
    public void NonUniformSchedule_IsPerExecutorAndAdvancesOncePerSuccessfulNonemptyBatch()
    {
        var configuration = new NonUniformMutator(1) { Positions = 1.0 };
        var oneSpace = new BoundedRealVectorSearchSpace(1, -1, 1);
        var firstExecutor = CreateScope(oneSpace).Resolve(configuration);
        var secondExecutor = CreateScope(oneSpace).Resolve(configuration);
        firstExecutor.Mutate([], new SequenceRandomNumberGenerator()).ShouldBeEmpty();
        Should.Throw<InvalidOperationException>(() => firstExecutor.Mutate([[0]], new SequenceRandomNumberGenerator()));
        var batch = firstExecutor.Mutate([[0], [0]], new SequenceRandomNumberGenerator(0.5, 0.2, 0.5, 0.8));
        batch.ShouldBe([new RealVector(0.5), new RealVector(-0.5)]);
        firstExecutor.Mutate([[0]], new SequenceRandomNumberGenerator())[0].ShouldBe(new RealVector(0));
        secondExecutor.Mutate([[0]], new SequenceRandomNumberGenerator(0.5, 0.2))[0].ShouldBe(new RealVector(0.5));
    }

    [Fact]
    public void NonUniformSchedule_IsDeterministicAcrossConcurrencyModes()
    {
        var sequential = new NonUniformMutator(5);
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
    public void NonUniformSchedule_FollowsTheSharedExecutorAcrossChildScopesAndWrappers(bool allPositions)
    {
        var configuration = new NonUniformMutator(1) { Positions = allPositions ? CountOrFraction.FromFraction(1.0) : 1 };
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

    [Fact]
    public void BreederGeneticAlgorithm_MovesBySignedFractionsOfTheSearchInterval()
    {
        // The first draws decide the 16 bits a_i of delta = sum a_i 2^-i, each set when the draw is below 1/16. The
        // last draw decides the sign: below 0.5 moves up.
        double[] onlySecondBit = [0.5, 0.0, .. Enumerable.Repeat(0.5, 14), 0.75];

        BreederGeneticAlgorithmMutator.Mutate([0], new SequenceRandomNumberGenerator(onlySecondBit), [-100], [100], positions: 1.0, searchIntervalFactor: 0.2)
            .ShouldBe(new RealVector(-20));
    }

    [Fact]
    public void BreederGeneticAlgorithm_ScalesTheStepBeforeItOverflowsForTheWidestFiniteBounds()
    {
        // Bits 0 and 1 give delta = 1.5; the last draw moves up. The width 2 * double.MaxValue overflows, but the step
        // 0.1 * 1.5 * width does not.
        double[] draws = [0.0, 0.0, .. Enumerable.Repeat(0.5, 14), 0.25];

        var result = BreederGeneticAlgorithmMutator.Mutate([0], new SequenceRandomNumberGenerator(draws), [-double.MaxValue], [double.MaxValue], positions: 1.0)[0];

        (result / (0.3 * double.MaxValue)).ShouldBe(1.0, 1e-12);
    }

    [Fact]
    public void BreederGeneticAlgorithm_DrawsAnIndependentDeltaForEachSelectedPosition()
    {
        double[] draws = [0.0, .. Enumerable.Repeat(0.5, 15), 0.25, 0.5, 0.0, .. Enumerable.Repeat(0.5, 14), 0.25];

        BreederGeneticAlgorithmMutator.Mutate([0, 0], new SequenceRandomNumberGenerator(draws), [-100], [100], positions: 1.0)
            .ShouldBe(new RealVector(20, 10));
    }

    [Fact]
    public void BreederGeneticAlgorithm_StepsStayWithinTheMaximumRangeAndItsGrid()
    {
        const double factor = 0.1;
        const double range = 200;
        var smallestStep = factor * range * Math.Pow(2, -15);
        var largestStep = factor * range * (2 - Math.Pow(2, -15));
        var random = RandomNumberGenerator.Create(7);
        var steps = new List<double>();
        for (var i = 0; i < 2000; i++)
        {
            var step = BreederGeneticAlgorithmMutator.Mutate([0], random, [-100], [100], positions: 1.0, searchIntervalFactor: factor)[0];
            Math.Abs(step).ShouldBeLessThanOrEqualTo(largestStep + 1e-9);
            (Math.Abs(step) / smallestStep).ShouldBe(Math.Round(Math.Abs(step) / smallestStep), 1e-6);
            steps.Add(step);
        }

        steps.ShouldContain(step => step > 0);
        steps.ShouldContain(step => step < 0);
        steps.ShouldContain(0);
    }

    // The factor classes that add nothing: zero and NaN. BreederGeneticAlgorithm_ScalesTheStepByTheFactor covers the others.
    [Theory]
    [InlineData(0.0)]
    [InlineData(double.NaN)]
    public void BreederGeneticAlgorithm_ZeroOrNaNFactorReturnsTheParentWithoutRandomness(double factor)
    {
        RealVector parent = [0.5, -0.5];
        BreederGeneticAlgorithmMutator.Mutate(parent, new SequenceRandomNumberGenerator(), [-1], [1], searchIntervalFactor: factor).ShouldBeSameAs(parent);
    }

    // Delta 1 moving up, as in the reference example. Factor classes: negative infinity, negative, positive and positive
    // infinity; an infinite step reaches the bound in its direction.
    [Theory]
    [InlineData(double.NegativeInfinity, -100.0)]
    [InlineData(-0.1, -20.0)]
    [InlineData(0.1, 20.0)]
    [InlineData(double.PositiveInfinity, 100.0)]
    public void BreederGeneticAlgorithm_ScalesTheStepByTheFactor(double factor, double expected)
    {
        double[] onlyFirstBitMovingUp = [0.0, .. Enumerable.Repeat(0.5, 15), 0.25];

        BreederGeneticAlgorithmMutator.Mutate([0], new SequenceRandomNumberGenerator(onlyFirstBitMovingUp), [-100], [100], positions: 1.0, searchIntervalFactor: factor)
            .ShouldBe(new RealVector(expected));
    }

    // An infinite factor over subnormal widths, where halving the width would round it to zero or past the bound.
    [Theory]
    [InlineData(double.Epsilon)]
    [InlineData(3 * double.Epsilon)]
    public void BreederGeneticAlgorithm_AnInfiniteStepReachesASubnormalBoundExactly(double upper)
    {
        double[] onlyFirstBitMovingUp = [0.0, .. Enumerable.Repeat(0.5, 15), 0.25];

        BreederGeneticAlgorithmMutator.Mutate([0], new SequenceRandomNumberGenerator(onlyFirstBitMovingUp), [0], [upper], positions: 1.0, searchIntervalFactor: double.PositiveInfinity)
            .ShouldBe(new RealVector(upper));
    }

    [Fact]
    public void BreederGeneticAlgorithm_DefaultSelectsEachPositionWithOneOverLengthAndForcesNone()
    {
        var mutator = new BreederGeneticAlgorithmMutator();
        mutator.Positions.ShouldBeNull();
        mutator.SearchIntervalFactor.ShouldBe(0.1);

        BreederGeneticAlgorithmMutator.Mutate([0, 0, 0, 0], new SequenceRandomNumberGenerator(0.25, 0.5, 0.9, 0.3), [-1], [1])
            .ShouldBe(new RealVector(0, 0, 0, 0));
    }

    [Fact]
    public void BreederGeneticAlgorithm_RejectsInfiniteBoundsBeforeRandomness()
    {
        Should.Throw<ArgumentException>(() => BreederGeneticAlgorithmMutator.Mutate([0], new SequenceRandomNumberGenerator(), [-1], [double.PositiveInfinity]));
    }

    private static ResolutionScope<RealVector, BoundedRealVectorSearchSpace, IProblem<RealVector, BoundedRealVectorSearchSpace>> CreateScope(
        BoundedRealVectorSearchSpace? searchSpace = null)
    {
        var problem = FuncProblem.Create((RealVector candidate) => candidate.Sum(), searchSpace ?? space, SingleObjective.Minimize);
        return ResolutionScope.Create().For<RealVector, BoundedRealVectorSearchSpace, IProblem<RealVector, BoundedRealVectorSearchSpace>>(problem);
    }
}
