using HEAL.HeuristicLib.Encodings.Composite;
using HEAL.HeuristicLib.Encodings.Permutations;
using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Problems.TravelingSalesman;

namespace HEAL.HeuristicLib.Tests.Experimental.Algorithms;

public class DecodingAlgorithmTests
{
    [Fact]
    public void RandomKeys_DecodeToThePermutationThatSortsThem()
    {
        Permutation expected = [1, 0, 3, 2];

        RandomKeys.Instance.Decode([0.3, 0.1, 0.9, 0.5], new PermutationSearchSpace(4)).ShouldBe(expected);
    }

    [Fact]
    public void ComposedDecoder_DerivesItsSearchSpaceThroughBothDecoders()
    {
        var decoder = StepSizeSelfAdaptation.ForVectors().Then(RandomKeys.Instance);

        var searchSpace = decoder.SearchSpace(new PermutationSearchSpace(4));

        searchSpace.ObjectParameterSpace.ShouldBe(new BoundedRealVectorSearchSpace(4, 0, 1));
        searchSpace.StrategyParameterSpace.Length.ShouldBe(4);
    }

    [Fact]
    public void NestedDecodingAlgorithms_RunLikeTheComposedDecoder()
    {
        var problem = TravelingSalesmanProblem.CreateDefault();
        var stepSizes = StepSizeSelfAdaptation.ForVectors();
        var strategy = EvolutionStrategy.Create(
            creator: CompositeCreator.Create(
                new UniformDistributedCreator().On(stepSizes.ObjectParameters),
                new ConstantVectorCreator(0.3).On(stepSizes.StepSizes)),
            mutator: new LogNormalSelfAdaptiveMutator(),
            populationSize: 5,
            numberOfChildren: 20,
            maximumGenerations: 10);

        var nested = strategy.Decoded(stepSizes).Decoded(RandomKeys.Instance)
            .RunToCompletion(problem, RandomNumberGenerator.Create(5), cancellationToken: TestContext.Current.CancellationToken);
        var composed = strategy.Decoded(stepSizes.Then(RandomKeys.Instance))
            .RunToCompletion(problem, RandomNumberGenerator.Create(5), cancellationToken: TestContext.Current.CancellationToken);

        nested.Population.EvaluatedCandidates.Select(candidate => candidate.ObjectiveVector[0])
            .ShouldBe(composed.Population.EvaluatedCandidates.Select(candidate => candidate.ObjectiveVector[0]));
    }
}
