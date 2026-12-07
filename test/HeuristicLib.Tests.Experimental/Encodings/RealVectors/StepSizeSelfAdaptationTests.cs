using HEAL.HeuristicLib.Encodings.Composite;
using HEAL.HeuristicLib.Encodings.Permutations;
using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.Tests.TestSupport.Mocks;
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
        var mutator = ResolutionScope.Create().Resolve<SelfAdaptiveVector, SelfAdaptiveVectorSpace, IProblem<SelfAdaptiveVector, SelfAdaptiveVectorSpace>>(
            new LogNormalSelfAdaptiveMutator(), new UnevaluatedProblem<SelfAdaptiveVector, SelfAdaptiveVectorSpace>(searchSpace));
        var parents = Enumerable.Repeat(new SelfAdaptiveVector([0.9, -0.9, 0], [1e-12, 10, 1]), 50).ToList();

        var children = mutator.Mutate(parents, RandomNumberGenerator.Create(0));

        children.ShouldAllBe(child => searchSpace.Contains(child));
    }

    // A step size that grows past the largest finite number stays at it, so no draw of zero multiplies an infinite step size.
    [Fact]
    public void LogNormalMutator_KeepsTheLargestStepSizesFinite()
    {
        var searchSpace = StepSizeSelfAdaptation.ForVectors().SearchSpace(new BoundedRealVectorSearchSpace(1, -1, 1));
        var parent = new SelfAdaptiveVector([0], [double.MaxValue]);

        var children = Enumerable.Range(0, 20).Select(seed => LogNormalSelfAdaptiveMutator.Mutate(parent, RandomNumberGenerator.Create(seed), searchSpace)).ToList();

        children.ShouldAllBe(child => double.IsFinite(child.StrategyParameters[0]) && double.IsFinite(child.ObjectParameters[0]));
        children.ShouldContain(child => child.StrategyParameters[0] == double.MaxValue);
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

    [Fact]
    public void LogNormalMutator_OnTheAdaptedComponent_LeavesTheOtherComponentsUnchanged()
    {
        var stepSizes = StepSizeSelfAdaptation.For(MixedSpace.Part2);
        var searchSpace = stepSizes.SearchSpace(new MixedSpace(new PermutationSearchSpace(3), new BoundedRealVectorSearchSpace(2, -5, 5)));
        var mutator = ResolutionScope.Create().Resolve<SelfAdaptiveMixed, SelfAdaptiveMixedSpace, IProblem<SelfAdaptiveMixed, SelfAdaptiveMixedSpace>>(
            new LogNormalSelfAdaptiveMutator().On(stepSizes.Adapted), new UnevaluatedProblem<SelfAdaptiveMixed, SelfAdaptiveMixedSpace>(searchSpace));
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
        var executor = ResolutionScope.Create().Resolve<SelfAdaptiveVector, SelfAdaptiveVectorSpace, IProblem<SelfAdaptiveVector, SelfAdaptiveVectorSpace>>(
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
}
