using HEAL.HeuristicLib.Encodings.IntegerVectors;
using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Operators.Creators;
using HEAL.HeuristicLib.Operators.Mutators;
using HEAL.HeuristicLib.Problems.Dynamic;
using HEAL.HeuristicLib.SearchSpaces;
using HEAL.HeuristicLib.Tests.TestSupport.Mocks;
using MetaCandidate = HEAL.HeuristicLib.Encodings.Composite.CompositeCandidate<HEAL.HeuristicLib.Encodings.RealVectors.RealVector, HEAL.HeuristicLib.Encodings.IntegerVectors.IntegerVector>;
using MetaSpace = HEAL.HeuristicLib.Encodings.Composite.CompositeSearchSpace<HEAL.HeuristicLib.Encodings.RealVectors.RealVector, HEAL.HeuristicLib.Encodings.RealVectors.BoundedRealVectorSearchSpace, HEAL.HeuristicLib.Encodings.IntegerVectors.IntegerVector, HEAL.HeuristicLib.Encodings.IntegerVectors.IntegerVectorSearchSpace>;

namespace HEAL.HeuristicLib.Tests.Algorithms;

public sealed class DynamicRacingEpochTests
{
    // Each move evaluates four candidates, so the first of three contenders ends an epoch of two evaluations, and the
    // second ends an epoch of six. A contender that did not move still holds the state the race started from, whose
    // objective values of an earlier epoch are better than all current ones.
    [Theory]
    [InlineData(2, 0, new[] { 1, 1 })]
    [InlineData(6, 0, new[] { 2, 2 })]
    [InlineData(2, 1, new[] { 1 })]
    public async Task ARaceThatEndsBeforeEveryContenderMoved_MergesOnlyTheStatesOfThisRace(int evaluationsPerEpoch, int burnInEpochs, int[] expectedStateCounts)
    {
        using var problem = new EpochProblem(evaluationsPerEpoch);
        var mergedStateCounts = new List<int>();
        var merger = new BestPopulationStateMerger<int>();
        var racing = new DynamicRacingAlgorithm<int, UnrestrictedSearchSpace<int>, EpochProblem, PopulationState<int>, GeneticAlgorithm<int>>(
            new MetaSpace(new BoundedRealVectorSearchSpace(1, 0, 1), new IntegerVectorSearchSpace(1, [0], [1])),
            new MetaCreator(), new MetaMutator(),
            new DelegatingRacingStateMerger<int, PopulationState<int>>((states, objective) =>
            {
                mergedStateCounts.Add(states.Count);
                return merger.Merge(states, objective);
            }),
            (_, _) => new GeneticAlgorithm<int>
            {
                Creator = new CandidateCreator(),
                Crossover = SelectFirstParentCrossover<int>.Instance,
                Mutator = new CandidateMutator(),
                PopulationSize = 4,
                Elites = 0
            },
            algorithm => algorithm.Evaluator)
        {
            NoRacers = 3,
            BurnInEpochs = burnInEpochs,
            EarlyTerminationStrength = 0,
            HallOfFameStrength = 0
        };

        var states = await ResolutionScope.Create(TestContext.Current.CancellationToken).Resolve<int, UnrestrictedSearchSpace<int>, EpochProblem, PopulationState<int>>(racing, problem)
            .RunStreamingAsync(RandomNumberGenerator.Create(1), ct: TestContext.Current.CancellationToken)
            .Take(2).ToListAsync(TestContext.Current.CancellationToken);

        mergedStateCounts.ShouldBe(expectedStateCounts);
        // The second step runs after the first update, so nothing in its result is scored by epoch 0.
        states[1].Population.EvaluatedCandidates.Count.ShouldBe(4);
        states[1].Population.EvaluatedCandidates.ShouldAllBe(evaluated => evaluated.ObjectiveVector[0] >= EpochProblem.IncreasePerEpoch);
    }

    // Minimized, and every epoch scores all candidates worse than the one before.
    private sealed class EpochProblem(int evaluationsPerEpoch) : DynamicProblem<EpochProblem, int, UnrestrictedSearchSpace<int>>(
        SingleObjective.Minimize, UnrestrictedSearchSpace<int>.Instance, RandomNumberGenerator.Create(0), new EvaluationCountSchedule(evaluationsPerEpoch))
    {
        public const double IncreasePerEpoch = 100.0;

        protected override ObjectiveVector Evaluate(int candidate, IRandomNumberGenerator random, int epoch) => new(epoch * IncreasePerEpoch + candidate);

        protected override void Update()
        {
        }
    }

    private sealed record MetaCreator : StatelessCreator<MetaCandidate>
    {
        public override IReadOnlyList<MetaCandidate> Create(int count, IRandomNumberGenerator random) => [.. Enumerable.Repeat(new MetaCandidate([0.0], [0]), count)];
    }

    private sealed record MetaMutator : SingleCandidateMutator<MetaCandidate>
    {
        public override MetaCandidate MutateCandidate(MetaCandidate parent, IRandomNumberGenerator random) => parent;
    }

    private sealed record CandidateCreator : StatelessCreator<int>
    {
        public override IReadOnlyList<int> Create(int count, IRandomNumberGenerator random) => [.. Enumerable.Range(0, count)];
    }

    private sealed record CandidateMutator : SingleCandidateMutator<int>
    {
        public override int MutateCandidate(int parent, IRandomNumberGenerator random) => parent;
    }
}
