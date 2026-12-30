using HEAL.HeuristicLib.Composition;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.LocalSearch;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Permutations;
using HEAL.HeuristicLib.TravelingSalesman;

namespace HEAL.HeuristicLib.Tests.Docs.Extending;

internal sealed record ReportingEvaluator<TCandidate> : WrappingOperator<Evaluation, TCandidate>
{
    public ReportingEvaluator(IOperator<Evaluation, TCandidate> childEvaluator, Action<int> report)
        : base(childEvaluator)
    {
        Report = report;
    }

    public Action<int> Report { get; init; }

    protected override IExecutor CreateExecutor<TSearchSpace, TProblem, TSearchState>(
        ResolutionScope<TCandidate, TSearchSpace, TProblem, TSearchState> scope)
    {
        return new Executor(scope.Resolve(ChildOperator), Report);
    }

    #region passing-scores-on
    // Reports how many candidates are evaluated.
    private sealed class Executor(IEvaluationExecutor<TCandidate> child, Action<int> report)
        : EvaluationExecutor<TCandidate>
    {
        public override IReadOnlyList<ObjectiveVector> Evaluate(
            IReadOnlyList<TCandidate> candidates,
            IRandomNumberGenerator random)
        {
            report(candidates.Count);
            return child.Evaluate(candidates, random);
        }

        public override IReadOnlyList<ObjectiveVector>? TryScore(
            Neighbors<TCandidate> neighbors,
            ObjectiveVector quality,
            IRandomNumberGenerator random)
        {
            return child.TryScore(neighbors, quality, random);
        }

        public override IReadOnlyList<ObjectiveVector> EvaluateWithinLimit(
            IReadOnlyList<TCandidate> candidates,
            IRandomNumberGenerator random)
        {
            var qualities = child.EvaluateWithinLimit(candidates, random);
            report(qualities.Count);
            return qualities;
        }
    }
    #endregion passing-scores-on
}

internal sealed record LateDepotEvaluator : WrappingOperator<Evaluation, Permutation>
{
    public LateDepotEvaluator(IOperator<Evaluation, Permutation> childEvaluator)
        : base(childEvaluator)
    {
    }

    protected override IExecutor CreateExecutor<TSearchSpace, TProblem, TSearchState>(
        ResolutionScope<Permutation, TSearchSpace, TProblem, TSearchState> scope)
    {
        return new Executor(scope.Resolve(ChildOperator));
    }

    #region changing-scores
    // Adds a penalty for each stop before stop 0.
    private sealed class Executor(IEvaluationExecutor<Permutation> child)
        : EvaluationExecutor<Permutation>
    {
        public override IReadOnlyList<ObjectiveVector> Evaluate(
            IReadOnlyList<Permutation> candidates,
            IRandomNumberGenerator random)
        {
            return AddPenalty(candidates, child.Evaluate(candidates, random));
        }

        public override IReadOnlyList<ObjectiveVector>? TryScore(
            Neighbors<Permutation> neighbors,
            ObjectiveVector quality,
            IRandomNumberGenerator random)
        {
            var childQuality = quality[0] - Penalty(neighbors.Current);
            var scores = child.TryScore(neighbors, childQuality, random);
            return scores is null ? null : AddPenalty(neighbors.BuildAll(), scores);
        }

        public override IReadOnlyList<ObjectiveVector> EvaluateWithinLimit(
            IReadOnlyList<Permutation> candidates,
            IRandomNumberGenerator random)
        {
            return AddPenalty(candidates, child.EvaluateWithinLimit(candidates, random));
        }

        private static ObjectiveVector[] AddPenalty(IReadOnlyList<Permutation> routes, IReadOnlyList<ObjectiveVector> qualities)
        {
            return [.. routes.Zip(qualities, static (route, quality) => new ObjectiveVector(quality[0] + Penalty(route)))];
        }

        private static double Penalty(Permutation route)
        {
            return 0.1 * route.Index().First(static stop => stop.Item == 0).Index;
        }
    }
    #endregion changing-scores
}

internal sealed record RoundingEvaluator<TCandidate> : WrappingOperator<Evaluation, TCandidate>
{
    public RoundingEvaluator(IOperator<Evaluation, TCandidate> childEvaluator)
        : base(childEvaluator)
    {
    }

    protected override IExecutor CreateExecutor<TSearchSpace, TProblem, TSearchState>(
        ResolutionScope<TCandidate, TSearchSpace, TProblem, TSearchState> scope)
    {
        return new Executor(scope.Resolve(ChildOperator));
    }

    #region answering-null
    // Rounds every quality to one decimal place.
    private sealed class Executor(IEvaluationExecutor<TCandidate> child)
        : EvaluationExecutor<TCandidate>
    {
        public override IReadOnlyList<ObjectiveVector> Evaluate(
            IReadOnlyList<TCandidate> candidates,
            IRandomNumberGenerator random)
        {
            return Round(child.Evaluate(candidates, random));
        }

        // The quality before rounding is gone, and the child would need it to score a neighbor.
        public override IReadOnlyList<ObjectiveVector>? TryScore(
            Neighbors<TCandidate> neighbors,
            ObjectiveVector quality,
            IRandomNumberGenerator random)
        {
            return null;
        }

        public override IReadOnlyList<ObjectiveVector> EvaluateWithinLimit(
            IReadOnlyList<TCandidate> candidates,
            IRandomNumberGenerator random)
        {
            return Round(child.EvaluateWithinLimit(candidates, random));
        }

        private static ObjectiveVector[] Round(IReadOnlyList<ObjectiveVector> qualities)
        {
            return [.. qualities.Select(static quality => new ObjectiveVector(Math.Round(quality[0], 1)))];
        }
    }
    #endregion answering-null
}

public sealed class ScoreWrapperDocumentationSpecs
{
    private static readonly TravelingSalesmanProblem Problem = CreateProblem();

    [Fact]
    public void AWrapperThatPassesScoresOnSeesOnlyFullEvaluations()
    {
        var evaluated = 0;
        var states = Climb(new ReportingEvaluator<Permutation>(new ProblemEvaluator<Permutation>(), count => evaluated += count));

        states.ShouldBe(Climb(new ProblemEvaluator<Permutation>()));
        // Every state, and the best neighbor of the last step.
        evaluated.ShouldBe(states.Length + 1);
    }

    [Fact]
    public void AWrapperThatChangesScoresAgreesWithItsFullEvaluations()
    {
        var evaluator = new LateDepotEvaluator(new ProblemEvaluator<Permutation>());

        Climb(evaluator).ShouldBe(Climb(evaluator.VerifyingScores()));
    }

    [Fact]
    public void AWrapperThatAnswersNullIsRefusedOnlyByAddedScoresAroundIt()
    {
        var problem = Problem;
        var problemEvaluator = new ProblemEvaluator<Permutation>();

        Climb(new RoundingEvaluator<Permutation>(problemEvaluator)).Length.ShouldBeGreaterThan(1);
        Climb(new RoundingEvaluator<Permutation>(problemEvaluator.WithMoveScores<Permutation, InversionMove>(problem))).Length
            .ShouldBeGreaterThan(1);

        #region demanding-scores
        var evaluator = new RoundingEvaluator<Permutation>(new ProblemEvaluator<Permutation>())
            .WithMoveScores<Permutation, InversionMove>(problem);
        #endregion demanding-scores

        Should.Throw<InvalidOperationException>(() => Climb(evaluator));
    }

    private static SingleSolutionState<Permutation>[] Climb(IOperator<Evaluation, Permutation> evaluator)
    {
        return HillClimber.For(Problem, new InversionNeighborhood(), evaluator: evaluator)
            .RunStreaming(Problem, RandomNumberGenerator.Create(1), cancellationToken: TestContext.Current.CancellationToken).ToArray();
    }

    private static TravelingSalesmanProblem CreateProblem()
    {
        var random = RandomNumberGenerator.Create(7);
        return new TravelingSalesmanProblem(new TravelingSalesmanCoordinatesData([
            .. Enumerable.Range(0, 12).Select(_ => (random.NextDouble(), random.NextDouble()))
        ]));
    }
}
