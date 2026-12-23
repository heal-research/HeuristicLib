using System.Runtime.CompilerServices;
using HEAL.HeuristicLib.Algorithms;
using HEAL.HeuristicLib.Analysis;
using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Inspection;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.Problems.TestFunctions;
using HEAL.HeuristicLib.Random;
using HEAL.HeuristicLib.SearchSpaces;
using State = HEAL.HeuristicLib.Algorithms.PopulationState<HEAL.HeuristicLib.Encodings.RealVectors.RealVector>;
using UniformDistributedCreator = HEAL.HeuristicLib.Encodings.RealVectors.UniformDistributedCreator;

namespace HEAL.HeuristicLib.Tests.ApiUsageSpecs.Analysis;

// An algorithm offers its iterations and calls as sources. A boundary of your own declares its observation record,
// gets its source from ObservationSource.Create and is then traced and counted like the built-in ones.
public class AlgorithmBoundarySpecs
{
    [Fact]
    public async Task ObserveTheFinalStateOfEachCallOfAnInnerAlgorithm()
    {
        var problem = new TestFunctionProblem(new RastriginFunction(dimension: 4));
        var inner = CreateGeneticAlgorithm(problem, maximumGenerations: 3);
        var cycle = (CycleAlgorithm.Create(inner) with { MaximumCycles = 2 }).Sharing(inner);
        var finalStates = ObservationSource.Create<RealVector, State, FinalStateObservation>(inner);
        var turns = new Counter();

        var finals = finalStates.Trace(observation => observation.State);
        var run = cycle.CreateRun(problem, RandomNumberGenerator.Create(seed: 42), [finals, finalStates.Counting(turns)],
            cancellationToken: TestContext.Current.CancellationToken);
        await run.CompleteAsync();

        run.Result(finals).SampleCount.ShouldBe(2);
        run.Result(turns).CurrentCount.ShouldBe(2);
    }

    // The last state one call of an algorithm yields, reported when the call completes.
    private sealed record FinalStateObservation(State State) : IAlgorithmObservation<RealVector, State, FinalStateObservation>
    {
        static IAlgorithmExecutor<State> IAlgorithmObservation<RealVector, State, FinalStateObservation>.Wrap(
            IAlgorithmExecutor<State> executor, IAlgorithm<RealVector, State> source, Action<FinalStateObservation> record,
            IProblem<RealVector, ISearchSpace<RealVector>> problem)
        {
            return new Executor(executor, record);
        }

        private sealed class Executor(IAlgorithmExecutor<State> childAlgorithm, Action<FinalStateObservation> record)
            : WrappingAlgorithmExecutor<State>(childAlgorithm)
        {
            public override async IAsyncEnumerable<State> RunStreamingAsync(IRandomNumberGenerator random, State? initialState = null,
                [EnumeratorCancellation] CancellationToken ct = default)
            {
                State? last = null;
                await foreach (var state in ChildAlgorithm.RunStreamingAsync(random, initialState, ct))
                {
                    last = state;
                    yield return state;
                }
                if (last is not null)
                    record(new FinalStateObservation(last));
            }
        }
    }

    private static GeneticAlgorithm<RealVector> CreateGeneticAlgorithm(TestFunctionProblem problem, int maximumGenerations)
    {
        return new()
        {
            PopulationSize = 16,
            MaximumGenerations = maximumGenerations,
            Creator = new UniformDistributedCreator(problem.SearchSpace),
            Crossover = new UniformArithmeticCrossover { Alpha = 0.7 },
            Mutator = new GaussianMutator(positions: 0.2, mutationStrength: 0.15),
            Selector = TournamentSelector.For(problem, tournamentSize: 2),
            MutationRate = 0.2,
            Elites = 1
        };
    }
}
