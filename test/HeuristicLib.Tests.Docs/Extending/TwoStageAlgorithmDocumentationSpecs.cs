#region two-stage-algorithm-imports
using System.Runtime.CompilerServices;
using HEAL.HeuristicLib.Algorithms;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Random;
#endregion two-stage-algorithm-imports
using HEAL.HeuristicLib.Analysis;
using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Inspection;
using HEAL.HeuristicLib.Objectives;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Problems;
using static HEAL.HeuristicLib.Tests.Docs.Extending.TwoStageAlgorithmExample;

namespace HEAL.HeuristicLib.Tests.Docs.Extending;

// Test discovery fails to read the generic CreateExecutor override of a public algorithm type, so the documented
// type is nested in an internal class that discovery skips.
internal static partial class TwoStageAlgorithmExample
{
    #region two-stage-algorithm-type
    public sealed partial record TwoStageAlgorithm<TCandidate, TSearchState>
        : Algorithm<TwoStageAlgorithm<TCandidate, TSearchState>, TCandidate, TSearchState>
        where TSearchState : class, ISearchState
    {
        public required IAlgorithm<TCandidate, TSearchState> First { get; init; }

        public required IAlgorithm<TCandidate, TSearchState> Second { get; init; }

        protected override IAlgorithmExecutor<TSearchState> CreateExecutor<TSearchSpace, TProblem>(
            ResolutionScope<TCandidate, TSearchSpace, TProblem, TSearchState> scope)
        {
            var first = scope.Resolve(First);
            var second = scope.Resolve(Second);
            return new Executor(first, second);
        }

        private sealed class Executor(
            IAlgorithmExecutor<TSearchState> first,
            IAlgorithmExecutor<TSearchState> second)
            : AlgorithmExecutor<TSearchState>
        {
            public override async IAsyncEnumerable<TSearchState> RunStreamingAsync(
                IRandomNumberGenerator random,
                TSearchState? initialState = null,
                [EnumeratorCancellation] CancellationToken ct = default)
            {
                var state = initialState;

                await foreach (var nextState in first.RunStreamingAsync(random.Fork(0), state, ct))
                {
                    state = nextState;
                    yield return nextState;
                }

                await foreach (var nextState in second.RunStreamingAsync(random.Fork(1), state, ct))
                {
                    yield return nextState;
                }
            }
        }
    }
    #endregion two-stage-algorithm-type

    #region two-stage-algorithm-parameters
    public sealed partial record TwoStageAlgorithm<TCandidate, TSearchState>
    {
        public static Parameter<TwoStageAlgorithm<TCandidate, TSearchState>, IAlgorithm<TCandidate, TSearchState>> FirstParameter { get; } =
            new(nameof(First), static algorithm => algorithm.First, static (algorithm, value) => algorithm with { First = value });

        public static Parameter<TwoStageAlgorithm<TCandidate, TSearchState>, IAlgorithm<TCandidate, TSearchState>> SecondParameter { get; } =
            new(nameof(Second), static algorithm => algorithm.Second, static (algorithm, value) => algorithm with { Second = value });

        public override IReadOnlyList<IParameter> GetParameters()
        {
            return [.. base.GetParameters(), FirstParameter, SecondParameter];
        }
    }
    #endregion two-stage-algorithm-parameters
}

public sealed class TwoStageAlgorithmDocumentationSpecs
{
    private static readonly GeneticAlgorithm<RealVector> geneticAlgorithm = GeneticAlgorithm.Create(
        new UniformDistributedCreator(),
        new UniformArithmeticCrossover(),
        new GaussianMutator(positions: 0.2, mutationStrength: 0.1),
        populationSize: 4);

    private static readonly FuncProblem<RealVector, BoundedRealVectorSearchSpace> problem = FuncProblem.Create(
        (RealVector candidate) => candidate.Sum(x => x * x),
        new BoundedRealVectorSearchSpace(2, -5.0, 5.0),
        SingleObjective.Minimize);

    [Fact]
    public void TheBuiltInMetaAlgorithmsComposeTwoStages()
    {
        #region built-in-meta-algorithms
        var explore = geneticAlgorithm with { MutationRate = 0.5, MaximumGenerations = 200 };
        var exploit = geneticAlgorithm with { MutationRate = 0.05, MaximumGenerations = 300 };

        var pipeline = explore.Then(exploit);
        var cycle = explore.CycleWith(exploit, maximumCycles: 3);
        #endregion built-in-meta-algorithms

        pipeline.Algorithms.ShouldBe([explore, exploit]);
        cycle.MaximumCycles.ShouldBe(3);
    }

    [Fact]
    public async Task EachStageCanBeObservedOnItsOwn()
    {
        var cancellationToken = TestContext.Current.CancellationToken;

        #region two-stage-algorithm-usage
        var explore = geneticAlgorithm with { MutationRate = 0.5, MaximumGenerations = 200 };
        var exploit = geneticAlgorithm with { MutationRate = 0.05, MaximumGenerations = 300 };

        var staged = new TwoStageAlgorithm<RealVector, PopulationState<RealVector>>
        {
            First = explore,
            Second = exploit
        };
        #endregion two-stage-algorithm-usage

        #region two-stage-algorithm-observation
        var exploreQuality = explore.Iterations.TracePopulationQuality();

        var wholeRun = staged.Iterations.TracePopulationQuality();
        var run = staged.CreateRun(problem, RandomNumberGenerator.Create(seed: 42), [exploreQuality, wholeRun], cancellationToken: cancellationToken);
        await run.CompleteAsync();

        var exploreTrace = run.Result(exploreQuality);
        var wholeTrace = run.Result(wholeRun);
        #endregion two-stage-algorithm-observation

        exploreTrace.SampleCount.ShouldBe(200);
        wholeTrace.SampleCount.ShouldBe(500);
    }

    [Fact]
    public async Task TheSecondStageStartsFromTheLastStateOfTheFirst()
    {
        var explore = geneticAlgorithm with { MaximumGenerations = 20 };
        var exploit = geneticAlgorithm with { MaximumGenerations = 30 };
        var staged = new TwoStageAlgorithm<RealVector, PopulationState<RealVector>> { First = explore, Second = exploit };
        var exploreStates = explore.Iterations.Aggregate(
            static () => new List<PopulationState<RealVector>>(), static (states, observation) => states.Add(observation.State));
        var exploitStarts = exploit.Iterations.Aggregate(
            static () => new List<PopulationState<RealVector>?>(), static (starts, observation) => starts.Add(observation.PreviousState));

        var run = staged.CreateRun(problem, RandomNumberGenerator.Create(seed: 42), [exploreStates, exploitStarts], cancellationToken: TestContext.Current.CancellationToken);
        await run.CompleteAsync();

        run.Result(exploitStarts).Value[0].ShouldBeSameAs(run.Result(exploreStates).Value[^1]);
    }
}
