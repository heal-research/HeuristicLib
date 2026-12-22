using HEAL.HeuristicLib.Encodings.Composite;
using HEAL.HeuristicLib.Encodings.Permutations;
using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.Tests.TestSupport.Mocks;
using HEAL.HeuristicLib.Tests.TestSupport.Random;
using MixedCandidate = HEAL.HeuristicLib.Encodings.Composite.CompositeCandidate<HEAL.HeuristicLib.Encodings.Permutations.Permutation, HEAL.HeuristicLib.Encodings.RealVectors.RealVector>;
using MixedSpace = HEAL.HeuristicLib.Encodings.Composite.CompositeSearchSpace<HEAL.HeuristicLib.Encodings.Permutations.Permutation, HEAL.HeuristicLib.Encodings.Permutations.PermutationSearchSpace, HEAL.HeuristicLib.Encodings.RealVectors.RealVector, HEAL.HeuristicLib.Encodings.RealVectors.BoundedRealVectorSearchSpace>;
using SelfAdaptiveMixed = HEAL.HeuristicLib.Algorithms.SelfAdaptiveCandidate<HEAL.HeuristicLib.Encodings.Composite.CompositeCandidate<HEAL.HeuristicLib.Encodings.Permutations.Permutation, HEAL.HeuristicLib.Encodings.RealVectors.RealVector>, HEAL.HeuristicLib.Encodings.RealVectors.RealVector>;
using SelfAdaptiveMixedSpace = HEAL.HeuristicLib.Algorithms.SelfAdaptiveSearchSpace<HEAL.HeuristicLib.Encodings.Composite.CompositeCandidate<HEAL.HeuristicLib.Encodings.Permutations.Permutation, HEAL.HeuristicLib.Encodings.RealVectors.RealVector>, HEAL.HeuristicLib.Encodings.Composite.CompositeSearchSpace<HEAL.HeuristicLib.Encodings.Permutations.Permutation, HEAL.HeuristicLib.Encodings.Permutations.PermutationSearchSpace, HEAL.HeuristicLib.Encodings.RealVectors.RealVector, HEAL.HeuristicLib.Encodings.RealVectors.BoundedRealVectorSearchSpace>, HEAL.HeuristicLib.Encodings.RealVectors.RealVector, HEAL.HeuristicLib.Encodings.RealVectors.BoundedRealVectorSearchSpace>;
using SelfAdaptiveVector = HEAL.HeuristicLib.Algorithms.SelfAdaptiveCandidate<HEAL.HeuristicLib.Encodings.RealVectors.RealVector, HEAL.HeuristicLib.Encodings.RealVectors.RealVector>;
using SelfAdaptiveVectorSpace = HEAL.HeuristicLib.Algorithms.SelfAdaptiveSearchSpace<HEAL.HeuristicLib.Encodings.RealVectors.RealVector, HEAL.HeuristicLib.Encodings.RealVectors.BoundedRealVectorSearchSpace, HEAL.HeuristicLib.Encodings.RealVectors.RealVector, HEAL.HeuristicLib.Encodings.RealVectors.BoundedRealVectorSearchSpace>;

namespace HEAL.HeuristicLib.Tests.Experimental.Encodings.RealVectors;

public class StepSizeSelfAdaptationTests
{
    [Theory]
    [InlineData(true, 3)]
    [InlineData(false, 1)]
    public void SearchSpace_HoldsOneStepSizePerPositionOrOneForAll(bool stepSizePerPosition, int stepSizeCount)
    {
        var searchSpace = StepSizeSelfAdaptation.ForVectors(stepSizePerPosition).SearchSpace(new BoundedRealVectorSearchSpace(3, -5, 5));

        searchSpace.StrategyParameterSpace.Length.ShouldBe(stepSizeCount);
        searchSpace.Contains(new SelfAdaptiveVector([0, 0, 0], RealVector.FromOwnedArray([.. Enumerable.Repeat(1.0, stepSizeCount)]))).ShouldBeTrue();
        searchSpace.Contains(new SelfAdaptiveVector([0, 0, 0], RealVector.FromOwnedArray([.. Enumerable.Repeat(0.0, stepSizeCount)]))).ShouldBeFalse();
    }

    [Theory]
    [InlineData(1e-12, true)]
    [InlineData(0.0, true)]
    [InlineData(-1.0, true)]
    [InlineData(double.MaxValue, true)]
    [InlineData(double.PositiveInfinity, false)]
    [InlineData(double.NaN, false)]
    public void IsValidMinimumStepSize_AcceptsEveryNumberThatBoundsAStepSize(double minimumStepSize, bool valid)
    {
        StepSizeSelfAdaptation.IsValidMinimumStepSize(minimumStepSize).ShouldBe(valid);
    }

    // Zero is in the arguable range: step sizes may reach zero, which stops mutating their positions.
    [Fact]
    public void SearchSpace_BoundsStepSizesByTheMinimumAndTheLargestFiniteNumber()
    {
        var searchSpace = (StepSizeSelfAdaptation.ForVectors() with { MinimumStepSize = 0 }).SearchSpace(new BoundedRealVectorSearchSpace(3, -5, 5));

        searchSpace.StrategyParameterSpace.Minimum.ShouldBe(RealVector.FromOwnedArray([0.0]));
        searchSpace.StrategyParameterSpace.Maximum.ShouldBe(RealVector.FromOwnedArray([double.MaxValue]));
    }

    [Fact]
    public void SearchSpace_RejectsAMinimumStepSizeThatBoundsNothing()
    {
        var adaptation = StepSizeSelfAdaptation.ForVectors() with { MinimumStepSize = double.NaN };

        Should.Throw<InvalidOperationException>(() => adaptation.SearchSpace(new BoundedRealVectorSearchSpace(3, -5, 5)));
    }

    [Fact]
    public void LogNormalMutator_KeepsObjectParametersAndStepSizesInTheirSearchSpaces()
    {
        var searchSpace = StepSizeSelfAdaptation.ForVectors().SearchSpace(new BoundedRealVectorSearchSpace(3, -1, 1));
        var mutator = ResolutionScope.Create(TestContext.Current.CancellationToken).Resolve<SelfAdaptiveVector, SelfAdaptiveVectorSpace, IProblem<SelfAdaptiveVector, SelfAdaptiveVectorSpace>>(
            new LogNormalSelfAdaptiveMutator(), new UnevaluatedProblem<SelfAdaptiveVector, SelfAdaptiveVectorSpace>(searchSpace));
        SelfAdaptiveVector[] parents = [new([0.9, -0.9, 0], [1e-12, 10, 1]), new([-1, 1, 0], [10, 1e-12, 1])];

        var children = mutator.Mutate(parents, RandomNumberGenerator.Create(0));

        children.Count.ShouldBe(parents.Length);
        children.ShouldAllBe(child => searchSpace.Contains(child));
    }

    [Fact]
    public void LogNormalMutator_StopsWhenItsRunIsCanceled()
    {
        var searchSpace = StepSizeSelfAdaptation.ForVectors().SearchSpace(new BoundedRealVectorSearchSpace(3, -1, 1));
        var mutator = ResolutionScope.Create(new CancellationToken(canceled: true)).Resolve<SelfAdaptiveVector, SelfAdaptiveVectorSpace, IProblem<SelfAdaptiveVector, SelfAdaptiveVectorSpace>>(
            new LogNormalSelfAdaptiveMutator(), new UnevaluatedProblem<SelfAdaptiveVector, SelfAdaptiveVectorSpace>(searchSpace));

        Should.Throw<OperationCanceledException>(() => mutator.Mutate([new SelfAdaptiveVector([0.5, 0, -0.5], [1, 1, 1])], RandomNumberGenerator.Create(0)));
    }

    // A step size that grows past the largest finite number stays at it, so no draw of zero multiplies an infinite step size.
    [Fact]
    public void LogNormalMutator_KeepsTheLargestStepSizesFinite()
    {
        var searchSpace = StepSizeSelfAdaptation.ForVectors().SearchSpace(new BoundedRealVectorSearchSpace(1, -1, 1));
        var parent = new SelfAdaptiveVector([0], [double.MaxValue]);

        // Positive global noise overflows the step size. Zero object noise would then produce NaN without clamping.
        var random = new SequenceRandomNumberGenerator(0.75, 0.5, 0.5, 0.75);

        var child = LogNormalSelfAdaptiveMutator.Mutate(parent, random, searchSpace);

        child.StrategyParameters[0].ShouldBe(double.MaxValue);
        child.ObjectParameters[0].ShouldBe(0.0);
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(3, true)]
    [InlineData(2, false)]
    public void LogNormalMutator_NeedsOneStepSizeOrOnePerPosition(int stepSizeCount, bool valid)
    {
        var searchSpace = StepSizeSelfAdaptation.ForVectors().SearchSpace(new BoundedRealVectorSearchSpace(3, -1, 1));
        var candidate = new SelfAdaptiveVector([0, 0, 0], RealVector.FromOwnedArray([.. Enumerable.Repeat(1.0, stepSizeCount)]));

        LogNormalSelfAdaptiveMutator.HasValidStepSizeCount(candidate).ShouldBe(valid);
        if (!valid)
        {
            Should.Throw<ArgumentException>(() => LogNormalSelfAdaptiveMutator.Mutate(candidate, RandomNumberGenerator.Create(0), searchSpace));
        }
    }

    // Step sizes for n positions: valid for 1 and n, reported for every other count. An empty vector has no positions, so 0 is n there.
    [Theory]
    [InlineData(3, 0, false)]
    [InlineData(3, 1, true)]
    [InlineData(3, 2, false)]
    [InlineData(3, 3, true)]
    [InlineData(3, 4, false)]
    [InlineData(0, 0, true)]
    public void LogNormalMutator_ValidationReportsASearchSpaceWithAnotherNumberOfStepSizes(int length, int stepSizeCount, bool valid)
    {
        var searchSpace = new SelfAdaptiveVectorSpace(new BoundedRealVectorSearchSpace(length, -1, 1), new BoundedRealVectorSearchSpace(stepSizeCount, 1e-12, double.MaxValue));

        SearchConfigurationValidation.Validate(new LogNormalSelfAdaptiveMutator(), searchSpace).IsValid.ShouldBe(valid);
    }

    [Fact]
    public void LogNormalMutator_ValidationNamesBothCounts()
    {
        var searchSpace = new SelfAdaptiveVectorSpace(new BoundedRealVectorSearchSpace(3, -1, 1), new BoundedRealVectorSearchSpace(2, 1e-12, double.MaxValue));

        SearchConfigurationValidation.Validate(new LogNormalSelfAdaptiveMutator(), searchSpace).Diagnostics.ShouldHaveSingleItem()
            .Message.ShouldBe("LogNormalSelfAdaptiveMutator needs one step size, or one per position, but the search space has 2 step sizes for 3 positions");
    }

    // Four positions give the rates τ₀ = 1/√8 and τ = 1/2, so a global draw of √8·ln 2 doubles every step size and a local
    // draw of 2·ln k multiplies its step size by k. The position draws then scale the mutated step sizes, not the parent's.
    [Fact]
    public void LogNormalMutator_WithAStepSizePerPosition_MutatesTheStepSizesAndThenThePositionsWithThem()
    {
        var searchSpace = StepSizeSelfAdaptation.ForVectors().SearchSpace(new BoundedRealVectorSearchSpace(4, -100, 100));
        var random = new NormalDraws(
            Math.Sqrt(8) * Math.Log(2),
            0, 2 * Math.Log(2), 2 * Math.Log(0.5), 2 * Math.Log(3),
            1, -1, 0.5, 0);

        var child = LogNormalSelfAdaptiveMutator.Mutate(new SelfAdaptiveVector([10, 20, 30, 40], [1, 1, 4, 0.5]), random, searchSpace);

        ShouldBeClose(child.StrategyParameters, [2, 4, 4, 3]);
        ShouldBeClose(child.ObjectParameters, [12, 16, 32, 40]);
        random.AreUsedUp.ShouldBeTrue();
    }

    // Four positions give the rate τ₀ = 1/2 for a shared step size, so a global draw of 2·ln 3 triples it. No local draw follows.
    [Fact]
    public void LogNormalMutator_WithASharedStepSize_MutatesItOnceForAllPositions()
    {
        var searchSpace = StepSizeSelfAdaptation.ForVectors(stepSizePerPosition: false).SearchSpace(new BoundedRealVectorSearchSpace(4, -100, 100));
        var random = new NormalDraws(2 * Math.Log(3), 1, -1, 0.5, 0);

        var child = LogNormalSelfAdaptiveMutator.Mutate(new SelfAdaptiveVector([10, 20, 30, 40], [2]), random, searchSpace);

        ShouldBeClose(child.StrategyParameters, [6]);
        ShouldBeClose(child.ObjectParameters, [16, 14, 33, 40]);
        random.AreUsedUp.ShouldBeTrue();
    }

    // A step size that shrinks below its minimum is raised to it before it mutates its position.
    [Fact]
    public void LogNormalMutator_MutatesPositionsWithTheClampedStepSize()
    {
        var searchSpace = (StepSizeSelfAdaptation.ForVectors(stepSizePerPosition: false) with { MinimumStepSize = 2 }).SearchSpace(new BoundedRealVectorSearchSpace(1, -100, 100));

        var child = LogNormalSelfAdaptiveMutator.Mutate(new SelfAdaptiveVector([10], [2]), new NormalDraws(Math.Log(0.5), 1), searchSpace);

        ShouldBeClose(child.StrategyParameters, [2]);
        ShouldBeClose(child.ObjectParameters, [12]);
    }

    [Fact]
    public void LogNormalMutator_OnTheAdaptedComponent_LeavesTheOtherComponentsUnchanged()
    {
        var stepSizes = StepSizeSelfAdaptation.For(MixedSpace.Part2);
        var searchSpace = stepSizes.SearchSpace(new MixedSpace(new PermutationSearchSpace(3), new BoundedRealVectorSearchSpace(2, -5, 5)));
        var mutator = ResolutionScope.Create(TestContext.Current.CancellationToken).Resolve<SelfAdaptiveMixed, SelfAdaptiveMixedSpace, IProblem<SelfAdaptiveMixed, SelfAdaptiveMixedSpace>>(
            new LogNormalSelfAdaptiveMutator().On(stepSizes.Adapted).KeepOthers(), new UnevaluatedProblem<SelfAdaptiveMixed, SelfAdaptiveMixedSpace>(searchSpace));
        var parent = new SelfAdaptiveMixed(new MixedCandidate([2, 0, 1], [1.0, 1.0]), [1.0, 1.0]);

        var child = mutator.Mutate([parent], RandomNumberGenerator.Create(0)).ShouldHaveSingleItem();

        child.ObjectParameters.Part1.ShouldBe(parent.ObjectParameters.Part1);
        child.ObjectParameters.Part2.ShouldNotBe(parent.ObjectParameters.Part2);
        child.StrategyParameters.ShouldNotBe(parent.StrategyParameters);
    }

    [Fact]
    public void StepSizeRecombination_AveragesTheParentsStepSizes()
    {
        var stepSizes = StepSizeSelfAdaptation.ForVectors();
        var searchSpace = stepSizes.SearchSpace(new BoundedRealVectorSearchSpace(3, -5, 5));
        var crossover = CompositeCrossover.Create(
            new SinglePointCrossover().On(stepSizes.ObjectParameters),
            new UniformArithmeticCrossover().On(stepSizes.StepSizes));
        var executor = ResolutionScope.Create(TestContext.Current.CancellationToken).Resolve<SelfAdaptiveVector, SelfAdaptiveVectorSpace, IProblem<SelfAdaptiveVector, SelfAdaptiveVectorSpace>>(
            crossover, new UnevaluatedProblem<SelfAdaptiveVector, SelfAdaptiveVectorSpace>(searchSpace));

        var child = executor.Cross([Parents.From(new SelfAdaptiveVector([1, 1, 1], [1, 1, 1]), new SelfAdaptiveVector([2, 2, 2], [3, 3, 3]))], RandomNumberGenerator.Create(0))
            .ShouldHaveSingleItem();

        child.StrategyParameters.ShouldBe(RealVector.FromOwnedArray([2.0, 2.0, 2.0]));
        searchSpace.Contains(child).ShouldBeTrue();
    }

    [Theory]
    [InlineData(0.5, true)]
    [InlineData(2.0, false)]
    public void ConstantVectorCreator_EnsuresExactlyTheBoundsThatHoldItsValue(double value, bool ensured)
    {
        new ConstantVectorCreator(value).Ensures(new RealVectorBounds([0.0], [1.0])).ShouldBe(ensured);
    }

    private static void ShouldBeClose(RealVector actual, double[] expected)
    {
        actual.Count.ShouldBe(expected.Length);
        for (var i = 0; i < expected.Length; i++)
        {
            actual[i].ShouldBe(expected[i], tolerance: 1e-9);
        }
    }

    // NextNormal uses the polar method on two uniform draws. The draws (u + 1) / 2 and 0.5 give sign(u)·√(-4 ln |u|), so
    // |u| = e^(-z²/4) scripts the standard normal value z. Zero would need the draw 1, which a generator never returns, so
    // the draws 0.5 and 0.75 script it with u = 0.
    private sealed class NormalDraws(params double[] values) : IRandomNumberGenerator
    {
        private readonly Queue<double> uniforms = new(values.SelectMany(Script));

        public bool AreUsedUp => uniforms.Count == 0;

        public double NextDouble() => uniforms.Dequeue();

        public ulong NextUInt64() => throw new NotSupportedException();

        public IRandomNumberGenerator Fork(ulong forkKey) => throw new NotSupportedException();

        private static double[] Script(double value)
        {
            if (value == 0)
                return [0.5, 0.75];

            var sign = value < 0 ? -1 : 1;
            return [(1 + sign * Math.Exp(-value * value / 4)) / 2, 0.5];
        }
    }
}
