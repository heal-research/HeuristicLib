#region iterative-algorithm-imports
using HEAL.HeuristicLib.Algorithms;
using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Random;
#endregion iterative-algorithm-imports
using HEAL.HeuristicLib.Encodings.Permutations;
using HEAL.HeuristicLib.Objectives;
using HEAL.HeuristicLib.Operators.Selectors;
using HEAL.HeuristicLib.Problems.TravelingSalesman;
using HEAL.HeuristicLib.Problems.TestFunctions;

namespace HEAL.HeuristicLib.Tests.Docs.Extending;

#region iterative-algorithm-type
public sealed partial record SingleCreateAlgorithm
    : IterativeAlgorithm<SingleCreateAlgorithm, RealVector, SingleSolutionState<RealVector>>
{
    public required IOperator<Creation, RealVector> Creator { get; init; }

    public IOperator<Evaluation, RealVector> Evaluator { get; init; } = new ProblemEvaluator<RealVector>();

    #region create-executor-hook
    protected override IterativeAlgorithmExecutor<SingleSolutionState<RealVector>> CreateExecutor<TSearchSpace, TProblem>(
        ResolutionScope<RealVector, TSearchSpace, TProblem, SingleSolutionState<RealVector>> scope)
    {
        var interceptor = scope.ResolveOptional(Interceptor);
        var creator = scope.Resolve(Creator);
        var evaluator = scope.Resolve(Evaluator);
        return new Executor(interceptor, creator, evaluator);
    }
    #endregion create-executor-hook

    private sealed class Executor(
        IInterceptionExecutor<SingleSolutionState<RealVector>>? interceptor,
        ICreationExecutor<RealVector> creator,
        IEvaluationExecutor<RealVector> evaluator)
        : IterativeAlgorithmExecutor<SingleSolutionState<RealVector>>(interceptor)
    {
        protected override SingleSolutionState<RealVector> ExecuteStep(
            SingleSolutionState<RealVector>? previousState,
            IRandomNumberGenerator random)
        {
            var candidate = creator.Create(1, random.Fork(nameof(Creator)))[0];
            var objective = evaluator.Evaluate([candidate], random.Fork(nameof(Evaluator)))[0];

            return SingleSolutionState.From(candidate, objective);
        }
    }
}
#endregion iterative-algorithm-type

#region iterative-algorithm-parameters
public sealed partial record SingleCreateAlgorithm
{
    public static Parameter<SingleCreateAlgorithm, IOperator<Creation, RealVector>> CreatorParameter { get; } =
        new(nameof(Creator), static algorithm => algorithm.Creator, static (algorithm, value) => algorithm with { Creator = value });

    public static Parameter<SingleCreateAlgorithm, IOperator<Evaluation, RealVector>> EvaluatorParameter { get; } =
        new(nameof(Evaluator), static algorithm => algorithm.Evaluator, static (algorithm, value) => algorithm with { Evaluator = value });

    public new static IReadOnlyList<IParameter> Parameters { get; } = [CreatorParameter, EvaluatorParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];
}
#endregion iterative-algorithm-parameters

#region problem-specific-algorithm
public sealed record NearestNeighborAlgorithm
    : IterativeAlgorithm<
        NearestNeighborAlgorithm,
        Permutation,
        PermutationSearchSpace,
        TravelingSalesmanProblem,
        SingleSolutionState<Permutation>>
{
    protected override IterativeAlgorithmExecutor<SingleSolutionState<Permutation>> CreateExecutor(
        ResolutionScope<Permutation, PermutationSearchSpace, TravelingSalesmanProblem, SingleSolutionState<Permutation>> scope)
    {
        return new Executor(scope.ResolveOptional(Interceptor), scope.Problem);
    }
    #endregion problem-specific-algorithm

    private sealed class Executor(
        IInterceptionExecutor<SingleSolutionState<Permutation>>? interceptor,
        TravelingSalesmanProblem problem)
        : IterativeAlgorithmExecutor<SingleSolutionState<Permutation>>(interceptor)
    {
        protected override SingleSolutionState<Permutation> ExecuteStep(
            SingleSolutionState<Permutation>? previousState,
            IRandomNumberGenerator random)
        {
            var remaining = Enumerable.Range(0, problem.SearchSpace.Length).ToList();
            var tour = new List<int> { random.NextInt(remaining.Count) };
            remaining.Remove(tour[0]);
            while (remaining.Count > 0)
            {
                var next = remaining.MinBy(city => problem.ProblemData.GetDistance(tour[^1], city));
                tour.Add(next);
                remaining.Remove(next);
            }

            var candidate = new Permutation(tour);
            return SingleSolutionState.From(candidate, problem.Evaluate(candidate, random));
        }
    }
    #region problem-specific-algorithm
}
#endregion problem-specific-algorithm

public sealed class AlgorithmAuthoringDocumentationSpecs
{
    private static IOperator<Selection, RealVector> Selector { get; } = new TournamentSelector<RealVector>(tournamentSize: 2);

    [Fact]
    public async Task AnAlgorithmReadsTheDistancesOfItsProblem()
    {
        var problem = new TravelingSalesmanProblem(new TravelingSalesmanCoordinatesData([(0, 0), (4, 3), (0, 3), (4, 0)]));

        var state = await new NearestNeighborAlgorithm().TerminatedAfterIterations(1).RunToCompletionAsync(
            problem, RandomNumberGenerator.Create(seed: 1), cancellationToken: TestContext.Current.CancellationToken);

        state.EvaluatedCandidate.ObjectiveVector[0].ShouldBe(14);
    }

    [Fact]
    public void EachCallOfOneOperatorGetsAGeneratorOfItsOwn()
    {
        var problem = new TestFunctionProblem(new SphereFunction(1));
        var random = RandomNumberGenerator.Create(seed: 1);
        var selector = ResolutionScope.Create(TestContext.Current.CancellationToken)
            .For<RealVector, BoundedRealVectorSearchSpace, TestFunctionProblem>(problem)
            .Resolve(Selector);
        var island = Enumerable.Range(0, 100).Select(value => new EvaluatedCandidate<RealVector>(new RealVector(value), (double)value)).ToArray();
        EvaluatedCandidate<RealVector>[][] islands = [island, island];
        const int count = 20;
        var selections = new List<IReadOnlyList<EvaluatedCandidate<RealVector>>>();

        #region fork-repeated-calls
        for (var i = 0; i < islands.Length; i++)
        {
            var parents = selector.Select(islands[i], count, random.Fork(nameof(Selector)).Fork(i));
            #endregion fork-repeated-calls
            selections.Add(parents);
            #region fork-repeated-calls
        }
        #endregion fork-repeated-calls

        selections[0].ShouldNotBe(selections[1]);
    }

    [Fact]
    public async Task TheIterativeAlgorithmCreatesAndEvaluatesOneCandidate()
    {
        var problem = new TestFunctionProblem(new SphereFunction(1));
        var algorithm = new SingleCreateAlgorithm { Creator = new UniformDistributedCreator() }
            .TerminatedAfterIterations(1);

        var state = await algorithm.RunToCompletionAsync(problem, RandomNumberGenerator.Create(42),
            cancellationToken: TestContext.Current.CancellationToken);

        var evaluated = state.EvaluatedCandidate;
        problem.SearchSpace.Contains(evaluated.Candidate).ShouldBeTrue();
        evaluated.ObjectiveVector[0].ShouldBe(evaluated.Candidate[0] * evaluated.Candidate[0]);
    }
}
