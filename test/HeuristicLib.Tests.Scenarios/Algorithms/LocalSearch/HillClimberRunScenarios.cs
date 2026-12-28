using HEAL.HeuristicLib.Numerics;
using HEAL.HeuristicLib.Permutations;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.TravelingSalesman;

namespace HEAL.HeuristicLib.Tests.Scenarios.LocalSearch;

/// <summary>
/// What a search over moves keeps: the same states however it is run and evaluated, and counters and limits that tell the truth.
/// </summary>
public sealed class HillClimberRunScenarios
{
    // Whole distances leave no rounding between a score and a full evaluation, so states can be compared exactly.
    private static readonly TravelingSalesmanProblem Problem = CreateProblem(cities: 14);

    private static readonly IOperator<Evaluation, Permutation> Scoring = new ProblemEvaluator<Permutation>();
    private static readonly IOperator<Evaluation, Permutation> Building = new BuildingEvaluator(Scoring);

    private static readonly Dictionary<string, IOperator<Exploration, Permutation>> Neighborhoods = new()
    {
        ["listed"] = new InversionNeighborhood().UnionWith(new InsertionNeighborhood()),
        ["shuffled"] = new InversionNeighborhood().UnionWith(new InsertionNeighborhood()).Shuffled(),
        ["sampled"] = new InversionMutator().Sampled(200),
        ["without scores"] = new ScrambleMutator().Sampled(200),
        ["with and without scores"] = new InversionNeighborhood().UnionWith(new ScrambleMutator().Sampled(40)).Shuffled()
    };

    public static TheoryData<string> Names => [.. Neighborhoods.Keys];

    public static TheoryData<string, bool> NamesWithAndWithoutScores =>
        [.. Neighborhoods.Keys.SelectMany(static name => new[] { (name, true), (name, false) })];

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Theory]
    [MemberData(nameof(Names))]
    public void APausedRun_GivesTheSameStates(string name)
    {
        var expected = Run(Climber(name, Scoring));
        expected.Length.ShouldBeGreaterThan(3, "A search that stands still would pass every comparison.");

        var run = Climber(name, Scoring).CreateRun(Problem, RandomNumberGenerator.Create(42), cancellationToken: Token);
        List<SingleSolutionState<Permutation>> states = [];
        while (states.Count < expected.Length)
            states.Add(run.Stream().First());

        states.ShouldBe(expected);
    }

    // A new run has new executors, so whatever they remembered beside the state is gone. Listed neighbors draw nothing, so
    // the rest of the run does not depend on the number of its iterations.
    [Fact]
    public void APublishedState_IsAllThatIsNeededToContinue()
    {
        var climber = Climber("listed", Scoring);
        var expected = Run(climber);

        foreach (var (index, state) in expected.Index())
            climber.RunStreaming(Problem, RandomNumberGenerator.Create(1), state, Token)
                .ToArray()
                .ShouldBe(expected[(index + 1)..], $"continued from state {index}");
    }

    [Theory]
    [MemberData(nameof(Names))]
    public void RunsAtTheSameTime_DoNotTouchEachOther(string name)
    {
        var climber = Climber(name, Scoring);
        var expected = Enumerable.Range(0, 8).Select(seed => Run(climber, seed)).ToArray();

        var actual = new SingleSolutionState<Permutation>[8][];
        Parallel.For(0, 8, new ParallelOptions { CancellationToken = Token }, seed => actual[seed] = Run(climber, seed));

        actual.ShouldBe(expected);
    }

    [Theory]
    [MemberData(nameof(Names))]
    public void TheEvaluator_ChangesNoState(string name)
    {
        var expected = Run(Climber(name, Scoring));

        Run(Climber(name, Building)).ShouldBe(expected);
        Run(Climber(name, Scoring.VerifyingScores())).ShouldBe(expected);
        Run(Climber(name, Scoring.Cached())).ShouldBe(expected);
        Run(Climber(name, Scoring.WithMoveScores<Permutation, InversionMove>(Problem))).ShouldBe(expected);
    }

    // Up to the state it ends in, a limited run is the one without a limit. Scores leave one evaluation to the neighbor the
    // search moves to, which stays unused when no neighbor is better.
    [Theory]
    [MemberData(nameof(NamesWithAndWithoutScores))]
    public void ALimit_OnlyCutsARunShort(string name, bool hasScores)
    {
        var evaluator = hasScores ? Scoring : Building;
        var free = Run(Climber(name, evaluator));

        foreach (var limit in Enumerable.Range(1, 60).Concat(Enumerable.Range(1, 20).Select(static i => 60 + 37 * i)))
        {
            var climber = Climber(name, evaluator.LimitEvaluations(limit, enforceLimitWithinBatch: true));
            var run = climber.Counting(evaluator, out var evaluations, OperatorCountMetric.Candidates)
                .CreateRun(Problem, RandomNumberGenerator.Create(42), cancellationToken: Token);
            var cut = run.Stream().ToArray();

            run.Result(evaluations).CurrentCount.ShouldBeLessThanOrEqualTo(limit);
            cut.Length.ShouldBeInRange(1, free.Length);
            cut[..^1].ShouldBe(free[..(cut.Length - 1)], $"limit {limit}");
            var last = cut[^1].EvaluatedCandidate;
            last.ObjectiveVector.ShouldBe(Problem.Evaluate(last.Candidate, RandomNumberGenerator.NoRandom, Token), $"limit {limit}");
            if (!cut.SequenceEqual(free))
                run.Result(evaluations).CurrentCount.ShouldBeGreaterThanOrEqualTo(limit - 1);
        }
    }

    // The genetic algorithm evaluates every refined tour again. A cache that both share knows them already.
    [Fact]
    public void ASharedCache_SavesTheSecondEvaluationOfARefinedTour()
    {
        var evaluator = Scoring.Cached();
        var climber = Climber("listed", evaluator);
        var memetic = GeneticAlgorithm.For(
            Problem, evaluator: evaluator, refiner: climber.AsLocalSearch(evaluator), populationSize: 6, maximumGenerations: 3);

        var (separate, separateEvaluations) = Complete(memetic);
        var (shared, sharedEvaluations) = Complete(memetic.Sharing(evaluator));

        shared.ShouldBe(separate);
        sharedEvaluations.ShouldBeLessThan(separateEvaluations);

        static (PopulationState<Permutation> Final, long Evaluations) Complete(
            IAlgorithm<Permutation, PopulationState<Permutation>> algorithm)
        {
            var run = algorithm.Counting(Scoring, out var evaluations, OperatorCountMetric.Candidates)
                .CreateRun(Problem, RandomNumberGenerator.Create(42), cancellationToken: Token);
            return (run.Complete(), run.Result(evaluations).CurrentCount);
        }
    }

    private static HillClimber<Permutation> Climber(string name, IOperator<Evaluation, Permutation> evaluator)
    {
        return new() { Creator = new RandomPermutationCreator(), Neighborhood = Neighborhoods[name], Evaluator = evaluator, BatchSize = 9 };
    }

    private static SingleSolutionState<Permutation>[] Run(IAlgorithm<Permutation, SingleSolutionState<Permutation>> climber, int seed = 42)
    {
        return climber.RunStreaming(Problem, RandomNumberGenerator.Create(seed), cancellationToken: Token).ToArray();
    }

    private static TravelingSalesmanProblem CreateProblem(int cities)
    {
        var random = RandomNumberGenerator.Create(7);
        var points = Enumerable.Range(0, cities).Select(_ => (X: random.NextInt(1000), Y: random.NextInt(1000))).ToArray();
        var distances = new double[cities, cities];
        for (var from = 0; from < cities; from++)
        {
            for (var to = 0; to < cities; to++)
                distances[from, to] = Math.Abs(points[from].X - points[to].X) + Math.Abs(points[from].Y - points[to].Y);
        }

        return new TravelingSalesmanProblem(new TravelingSalesmanDistanceMatrixProblemData(new RealMatrix(distances)));
    }

    /// <summary>Hides the scores, so that every neighbor is built and evaluated.</summary>
    private sealed record BuildingEvaluator(IOperator<Evaluation, Permutation> Child) : WrappingOperator<Evaluation, Permutation>(Child)
    {
        protected override IExecutor CreateExecutor<TSearchSpace, TProblem, TSearchState>(
            ResolutionScope<Permutation, TSearchSpace, TProblem, TSearchState> scope)
        {
            return new Executor(scope.Resolve(ChildOperator));
        }

        private sealed class Executor(IEvaluationExecutor<Permutation> child) : EvaluationExecutor<Permutation>
        {
            public override IReadOnlyList<ObjectiveVector> Evaluate(IReadOnlyList<Permutation> candidates, IRandomNumberGenerator random)
            {
                return child.Evaluate(candidates, random);
            }
            public override IReadOnlyList<ObjectiveVector> EvaluateWithinLimit(
                IReadOnlyList<Permutation> candidates, IRandomNumberGenerator random)
            {
                return child.EvaluateWithinLimit(candidates, random);
            }
            public override IReadOnlyList<ObjectiveVector>? TryScore(
                Neighbors<Permutation> neighbors, ObjectiveVector quality, IRandomNumberGenerator random)
            {
                return null;
            }
        }
    }
}
