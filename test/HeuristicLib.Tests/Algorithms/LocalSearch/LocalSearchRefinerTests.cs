using HEAL.HeuristicLib.Algorithms;
using HEAL.HeuristicLib.BoolVectors;
using HEAL.HeuristicLib.Evolutionary;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.LocalSearch;
using HEAL.HeuristicLib.Problems;

namespace HEAL.HeuristicLib.Tests.LocalSearch;

/// <summary>A search that improves the candidates of another algorithm.</summary>
public sealed class LocalSearchRefinerTests
{
    // The number of ones is minimized, so each flip of a one is an improvement by one.
    private static readonly OnesProblem Problem = new();

    private static readonly BoolVector Ones = new(true, true, true, true);
    private static readonly BoolVector Zeros = new(false, false, false, false);
    private static readonly BoolVector TwoOnes = new(true, false, true, false);

    private static readonly HillClimber<BoolVector> Climber = HillClimber.For(
        Problem, new BitFlipNeighborhood(), creator: new RandomBoolVectorCreator());

    [Fact]
    public void Refine_ReturnsTheEndOfTheSearchFromEachCandidate()
    {
        Refine(Climber.AsLocalSearch(), [Ones, TwoOnes, Zeros]).ShouldBe([Zeros, Zeros, Zeros]);
        Refine(Climber.AsLocalSearch(), []).ShouldBeEmpty();
    }

    [Fact]
    public void Refine_CountsALimitOfIterationsForEachCandidate()
    {
        var refined = Refine(Climber.TerminatedAfterIterations(2).AsLocalSearch(), [Ones, Ones, TwoOnes]);

        refined.Select(static candidate => candidate.Count(static bit => bit)).ShouldBe([2, 2, 0]);
    }

    // The fallback of -100 would rank best, but it says nothing about a candidate.
    [Fact]
    public void Refine_WithoutAnEvaluationLeft_KeepsTheCandidates()
    {
        var evaluator = new ProblemEvaluator<BoolVector>()
            .LimitEvaluations(1, fallbackObjectiveVector: -100, enforceLimitWithinBatch: true);

        Refine(Climber.AsLocalSearch(evaluator), [Ones, Ones]).ShouldBe([Zeros, Ones]);
    }

    // The search publishes a worse solution last and remembers a better one.
    [Fact]
    public void Refine_ReturnsTheBestSolutionThatASearchWithAMemoryKnows()
    {
        Refine(new WanderingSearch([TwoOnes, Zeros, Ones]).AsLocalSearch(), [Ones]).ShouldBe([Zeros]);
    }

    [Fact]
    public void Refine_WithASearchThatOnlyGetsWorse_KeepsTheCandidate()
    {
        Refine(new WanderingSearch([Ones]).AsLocalSearch(), [TwoOnes]).ShouldBe([TwoOnes]);
    }

    [Fact]
    public void ACanceledRun_EndsTheSearch()
    {
        using var source = new CancellationTokenSource();
        source.Cancel();

        Should.Throw<OperationCanceledException>(() => Refine(Climber.AsLocalSearch(), [Ones], source.Token));
    }

    [Fact]
    public void Validation_ReachesTheSearch()
    {
        var memetic = GeneticAlgorithm.For(
            Problem, creator: new RandomBoolVectorCreator(), crossover: new BitUniformCrossover(), mutator: new BitFlipMutator(),
            refiner: new WanderingSearch([]) { IsInvalid = true }.AsLocalSearch());

        memetic.Validate(Problem).Diagnostics.ShouldHaveSingleItem().Path.ShouldBe("Refiner.Search");
    }

    // The search runs on the same problem, so its operators and settings are checked against that problem and its search space.
    [Fact]
    public void Validation_ChecksTheSearchAgainstTheProblem()
    {
        var problem = FuncProblem.Create(
            static (BoolVector candidate) => candidate.Count(static bit => bit), new FixedCardinalityBoolVectorSearchSpace(4, 2),
            SingleObjective.Minimize);
        var evaluator = new ProblemEvaluator<BoolVector>().ScaledToBestKnown(new ObjectiveVector(1, 2));
        var climber = HillClimber.Create(new RandomBoolVectorCreator(), new BitFlipNeighborhood(), evaluator: evaluator);
        var memetic = GeneticAlgorithm.For(
            problem, creator: new RandomBoolVectorCreator(), crossover: new RandomCrossover<BoolVector>(), mutator: new BitSwapMutator(),
            refiner: climber.AsLocalSearch());

        var paths = memetic.Validate(problem).Diagnostics
            .Select(static diagnostic => diagnostic.Path)
            .Where(static path => path.StartsWith("Refiner.", StringComparison.Ordinal))
            .ToArray();

        paths.ShouldBe(
            climber.Validate(problem).Diagnostics.Select(static diagnostic => $"Refiner.Search.{diagnostic.Path}"), ignoreOrder: true);
        paths.ShouldContain("Refiner.Search.Neighborhood");
        paths.ShouldContain("Refiner.Search.Evaluator.BestKnown");
    }

    private static IReadOnlyList<BoolVector> Refine(
        IOperator<Refinement, BoolVector> refiner, IReadOnlyList<BoolVector> candidates, CancellationToken? cancellationToken = null)
    {
        return ResolutionScope.Create(cancellationToken ?? TestContext.Current.CancellationToken)
            .For<BoolVector, BoolVectorSearchSpace, OnesProblem>(Problem)
            .Resolve(refiner)
            .Refine(candidates, RandomNumberGenerator.Create(42));
    }

    private sealed class OnesProblem()
        : SingleSolutionProblem<OnesProblem, BoolVector, BoolVectorSearchSpace>(SingleObjective.Minimize, new BoolVectorSearchSpace(4))
    {
        public override ObjectiveVector Evaluate(
            BoolVector candidate, IRandomNumberGenerator random, CancellationToken cancellationToken = default)
        {
            return candidate.Count(static bit => bit);
        }
    }

    private sealed record WanderingState(BoolVector Current, EvaluatedCandidate<BoolVector> Best)
        : SearchState, IBestSolutionState<WanderingState, BoolVector>
    {
        public static WanderingState StartFrom(EvaluatedCandidate<BoolVector> solution) => new(solution.Candidate, solution);
    }

    // Visits given solutions, whatever their quality is.
    private sealed record WanderingSearch(ValueArray<BoolVector> Route) : Algorithm<WanderingSearch, BoolVector, WanderingState>
    {
        public bool IsInvalid { get; init; }

        protected override void Validate(ValidationContext context) => context.Require(!IsInvalid, "must be valid");

        protected override IAlgorithmExecutor<WanderingState> CreateExecutor<TSearchSpace, TProblem>(
            ResolutionScope<BoolVector, TSearchSpace, TProblem, WanderingState> scope)
        {
            return new Executor(Route, scope.Problem);
        }

        private sealed class Executor(ValueArray<BoolVector> route, IProblem<BoolVector, ISearchSpace<BoolVector>> problem)
            : AlgorithmExecutor<WanderingState>
        {
            public override async IAsyncEnumerable<WanderingState> RunStreamingAsync(
                IRandomNumberGenerator random, WanderingState? initialState = null,
                [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct = default)
            {
                await Task.CompletedTask;
                var best = initialState.ShouldNotBeNull().Best;
                foreach (var solution in route)
                {
                    var evaluated = solution.ToEvaluated(problem.Evaluate([solution], random, ct)[0]);
                    best = evaluated.ObjectiveVector.IsBetterThan(best.ObjectiveVector, problem.Objective) ? evaluated : best;
                    yield return new(solution, best);
                }
            }
        }
    }
}
