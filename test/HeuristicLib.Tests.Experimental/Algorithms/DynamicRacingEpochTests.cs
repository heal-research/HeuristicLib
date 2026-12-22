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
    // With an epoch of two evaluations the incumbent's first population of four ends the race, so no challenger has a
    // state in the first race.
    [Fact]
    public async Task ARaceThatEndsBeforeEveryContenderMoved_MergesTheStatesThatExist()
    {
        using var problem = new EpochProblem();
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
                PopulationSize = 4
            },
            algorithm => algorithm.Evaluator)
        {
            NoRacers = 3,
            EarlyTerminationStrength = 0,
            HallOfFameStrength = 0
        };

        var states = await ResolutionScope.Create(TestContext.Current.CancellationToken).Resolve<int, UnrestrictedSearchSpace<int>, EpochProblem, PopulationState<int>>(racing, problem)
            .RunStreamingAsync(RandomNumberGenerator.Create(1), ct: TestContext.Current.CancellationToken)
            .Take(2).ToListAsync(TestContext.Current.CancellationToken);

        states[0].Population.Candidates.ShouldBe([0, 1, 2, 3]);
        states[1].Population.Candidates.Count.ShouldBe(4);
        mergedStateCounts[0].ShouldBe(1);
    }

    private sealed class EpochProblem() : DynamicProblem<EpochProblem, int, UnrestrictedSearchSpace<int>>(
        SingleObjective.Minimize, UnrestrictedSearchSpace<int>.Instance, RandomNumberGenerator.Create(0), new EvaluationCountSchedule(2))
    {
        protected override ObjectiveVector Evaluate(int candidate, IRandomNumberGenerator random, int epoch) => new(candidate);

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
