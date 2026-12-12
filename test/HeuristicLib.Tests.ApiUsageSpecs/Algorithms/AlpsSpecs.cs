using HEAL.HeuristicLib.Algorithms;
using HEAL.HeuristicLib.Analysis;
using HEAL.HeuristicLib.Encodings.Permutations;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Inspection;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Operators.Terminators;
using HEAL.HeuristicLib.Problems.TravelingSalesman;
using HEAL.HeuristicLib.Random;

namespace HEAL.HeuristicLib.Tests.ApiUsageSpecs.Algorithms;

public class AlpsSpecs
{
    [Theory]
    [InlineData(5)]
    [InlineData(null)]
    public void EveryConstructionForm_GivesTheSameConfiguration(int? numberOfLayers)
    {
        var problem = new TravelingSalesmanProblem();

        var recommended = AlpsGeneticAlgorithm.For(problem, numberOfLayers: numberOfLayers, ageGap: 10);
        var fromSearchSpace = AlpsGeneticAlgorithm.For(problem.SearchSpace, recommended.Creator, recommended.Crossover, recommended.Mutator, numberOfLayers: numberOfLayers, ageGap: 10);
        var created = AlpsGeneticAlgorithm.Create(recommended.Creator, recommended.Crossover, recommended.Mutator, numberOfLayers: numberOfLayers, ageGap: 10);
        var constructed = new AlpsGeneticAlgorithm<Permutation>
        {
            Creator = recommended.Creator,
            Crossover = recommended.Crossover,
            Mutator = recommended.Mutator,
            NumberOfLayers = numberOfLayers,
            AgeGap = 10
        };

        recommended.NumberOfLayers.ShouldBe(numberOfLayers);
        recommended.ShouldBe(fromSearchSpace);
        recommended.ShouldBe(created);
        recommended.ShouldBe(constructed);
    }

    [Fact]
    public async Task ATraceFollowsTheQualityOfEachLayerAndTheOldestAge()
    {
        var problem = new TravelingSalesmanProblem();
        var algorithm = AlpsGeneticAlgorithm.For(problem, layerSize: 10, numberOfLayers: 3, ageGap: 2, maximumGenerations: 20);

        var bestOfEachLayer = algorithm.Iterations.Trace(observation => observation.State.Layers
            .Where(layer => !layer.EvaluatedCandidates.IsEmpty)
            .Select(layer => layer.EvaluatedCandidates.BestMedianWorst(observation.Problem.Objective).Best.ObjectiveVector[0])
            .ToValueArray());
        var oldestAge = algorithm.Iterations.Trace(observation => observation.State.AgedPopulation.EvaluatedCandidates.Max(member => observation.State.GetAge(member.Candidate)));

        var run = algorithm.CreateRun(problem, RandomNumberGenerator.Create(seed: 42), [bestOfEachLayer, oldestAge], cancellationToken: TestContext.Current.CancellationToken);
        await run.CompleteAsync();

        run.Result(bestOfEachLayer).Snapshot().Count.ShouldBe(20);
        run.Result(oldestAge).Snapshot()[0].Value.ShouldBe(0);
    }

    [Fact]
    public async Task AnAgingSchemeOfYourOwn_IsARecord()
    {
        var problem = new TravelingSalesmanProblem();
        var algorithm = AlpsGeneticAlgorithm.For(problem, layerSize: 10, ageGap: 5, agingScheme: new TriplingScheme(), maximumGenerations: 21);

        var state = await algorithm.RunToCompletionAsync(problem, RandomNumberGenerator.Create(seed: 42), cancellationToken: TestContext.Current.CancellationToken);

        // The second layer opens after 5 generations and the third after 15. The default scheme opens a fourth after 20.
        state.Layers.Count.ShouldBe(3);
    }

    // The selector sees aged candidates, so each parent brings its birth generation along. Every other operator works on
    // permutations, and the terminator reads the layers of the state.
    [Fact]
    public async Task TheSelector_IsForAgedCandidates()
    {
        var problem = new TravelingSalesmanProblem();
        var algorithm = AlpsGeneticAlgorithm.For(problem, layerSize: 10, ageGap: 5, maximumGenerations: null,
            selector: new TournamentSelector<AgedCandidate<Permutation>>(tournamentSize: 3),
            terminator: new OldestAgeTerminator(MaximumAge: 12));

        var state = await algorithm.RunToCompletionAsync(problem, RandomNumberGenerator.Create(seed: 42), cancellationToken: TestContext.Current.CancellationToken);

        state.AgedPopulation.EvaluatedCandidates.Max(member => state.GetAge(member.Candidate)).ShouldBe(12);
        state.Population.Candidates.ShouldAllBe(candidate => problem.SearchSpace.Contains(candidate));
    }

    // The state gives the permutations of all layers as one population, so population traces and terminators apply.
    [Fact]
    public async Task PopulationTracesAndTerminators_ReadAllLayers()
    {
        var problem = new TravelingSalesmanProblem();
        var algorithm = AlpsGeneticAlgorithm.For(problem, layerSize: 10, numberOfLayers: 3, ageGap: 2, maximumGenerations: 20,
            terminator: StagnationTerminator.For(problem, stagnationThreshold: 5));
        var quality = algorithm.Iterations.TracePopulationQuality();

        var run = algorithm.CreateRun(problem, RandomNumberGenerator.Create(seed: 42), [quality], cancellationToken: TestContext.Current.CancellationToken);
        var state = await run.CompleteAsync();

        var best = state.AgedPopulation.EvaluatedCandidates.Min(member => member.ObjectiveVector[0]);
        run.Result(quality).Snapshot()[^1].Value.Best[0].ShouldBe(best);
    }

    // Ends the run once a candidate's genetic material has been in the population for the given number of generations.
    private sealed record OldestAgeTerminator(double MaximumAge) : StatelessTerminator<Permutation, AlpsState<Permutation>>
    {
        public override bool IsTerminalState(AlpsState<Permutation> state, IRandomNumberGenerator random) =>
            state.AgedPopulation.EvaluatedCandidates.Any(member => state.GetAge(member.Candidate) >= MaximumAge);
    }

    private sealed record TriplingScheme : AgingScheme
    {
        public override double GetAgeLimit(int layer) => Math.Pow(3, layer);
    }
}
