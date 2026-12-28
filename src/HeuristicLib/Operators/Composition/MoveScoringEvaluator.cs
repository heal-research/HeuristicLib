using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.Composition;

/// <summary>Adds scores for one kind of move to another evaluator, such as for a neighborhood that the problem does not know.</summary>
/// <remarks>
/// <para>
/// The added scores come first, then those of the problem. Wrap the evaluator once for each kind of move. The place among other
/// evaluators does not matter: the scores are those of the problem's objective, a limit counts them, and an evaluator that
/// changes qualities changes them too.
/// </para>
/// <para>
/// Whoever adds scores expects a fast search. The run therefore ends with an error at a move that has no scores, neither here
/// nor from the problem. It also ends when an evaluator inside this one passes no scores on, such as one that repeats
/// evaluations. An evaluator of that kind around this one goes unnoticed. Without added scores, a search evaluates neighbors in
/// full when the problem has no scores for them.
/// </para>
/// <para>
/// Some neighbors are always evaluated in full: the finished mutants of a mutator without moves, and the neighbors of a
/// solution with an infinite or undefined quality.
/// </para>
/// </remarks>
public sealed record MoveScoringEvaluator<TCandidate, TMove> : WrappingOperator<Evaluation, TCandidate>
    where TMove : IMove<TCandidate>
{
    /// <summary>Gets what scores the moves.</summary>
    /// <remarks>
    /// The scores have to fit the objective of the problem that the run solves. Scores that hold the data of one problem fit
    /// no other one.
    /// </remarks>
    public IScoresMoves<TCandidate, TMove> Scores { get; init; }

    public static Parameter<MoveScoringEvaluator<TCandidate, TMove>, IScoresMoves<TCandidate, TMove>> ScoresParameter { get; } =
        new(nameof(Scores), static evaluator => evaluator.Scores, static (evaluator, value) => evaluator with { Scores = value });

    public new static IReadOnlyList<IParameter> Parameters { get; } = [ScoresParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    public MoveScoringEvaluator(IOperator<Evaluation, TCandidate> childOperator, IScoresMoves<TCandidate, TMove> scores)
        : base(childOperator)
    {
        Scores = scores;
    }

    protected override IExecutor CreateExecutor<TRunSearchSpace, TRunProblem, TRunSearchState>(
        ResolutionScope<TCandidate, TRunSearchSpace, TRunProblem, TRunSearchState> scope)
    {
        return new Executor(scope.Resolve(ChildOperator), Scores, scope.Problem);
    }

    private sealed class Executor(IEvaluationExecutor<TCandidate> child, IScoresMoves<TCandidate, TMove> scores, IProblem problem)
        : EvaluationExecutor<TCandidate>
    {
        public override IReadOnlyList<ObjectiveVector> Evaluate(IReadOnlyList<TCandidate> candidates, IRandomNumberGenerator random)
        {
            return child.Evaluate(candidates, random);
        }

        public override IReadOnlyList<ObjectiveVector> EvaluateWithinLimit(
            IReadOnlyList<TCandidate> candidates, IRandomNumberGenerator random)
        {
            return child.EvaluateWithinLimit(candidates, random);
        }

        // The scores travel with the neighbors to the evaluator that asks the problem. Every evaluator on the way treats them
        // as scores of the problem.
        public override IReadOnlyList<ObjectiveVector>? TryScore(
            Neighbors<TCandidate> neighbors, ObjectiveVector quality, IRandomNumberGenerator random)
        {
            var answer = new Answer();
            var extended = new NeighborsWithScores(neighbors, neighbors, scores, problem, answer);
            if (child.TryScore(extended, quality, random) is IReadOnlyList<ObjectiveVector> result)
                return result;

            // The batch knows whether it needs a full evaluation, because it was asked with everything that other evaluators
            // add, with the quality that reached the problem and for the neighbors that a limit left. When an evaluator inside
            // did not ask it, asking an empty one here still finds a move that nobody scores.
            if (!answer.IsRefused)
                extended.Take(0).ScoreWith(MoveScores.ProviderOf<TCandidate>(problem), quality);
            if (answer.NeedsFullEvaluation)
                return null;

            var move = FindUnscoredMove(neighbors);
            throw new InvalidOperationException(
                $"The search over {problem.GetType().Name} gets no scores{(move is null ? "" : $" for neighbors such as {move}")}, " +
                $"although the evaluator has added scores for {typeof(TMove).Name}. " +
                $"An evaluator inside {nameof(MoveScoringEvaluator<,>)} does not pass scores on, " +
                "or the batch of neighbors cannot be scored.");
        }
    }

    // What one batch and all selections of it answered.
    private sealed class Answer
    {
        // Whether the batch was asked and had no scores.
        public bool IsRefused { get; private set; }

        // Whether that is right, and not the sign of a mistake.
        public bool NeedsFullEvaluation { get; private set; }

        public void Refuse(Neighbors<TCandidate> neighbors, ObjectiveVector quality)
        {
            IsRefused = true;
            NeedsFullEvaluation |= !MoveScores.CanStartFrom(quality) || FindUnscoredMove(neighbors) is null;
        }
    }

    // Finds a move that should have scores. Unchanged neighbors on their own have none, and a single finished mutant is reason
    // enough to evaluate the whole batch.
    private static IMove<TCandidate>? FindUnscoredMove(Neighbors<TCandidate> neighbors)
    {
        IMove<TCandidate>? unscored = null;
        foreach (var move in Enumerable.Range(0, neighbors.Count).Select(neighbors.GetMove))
        {
            if (move is MutationMove<TCandidate>)
                return null;
            if (move is not NoMove<TCandidate>)
                unscored ??= move;
        }

        return unscored;
    }

    // An empty selection answers for the neighbors it was taken from, which are kept as its source.
    private sealed class NeighborsWithScores(
        Neighbors<TCandidate> neighbors, Neighbors<TCandidate> source, IScoresMoves<TCandidate, TMove> scores, IProblem problem,
        Answer answer)
        : Neighbors<TCandidate>(neighbors.Current)
    {
        public override int Count => neighbors.Count;
        public override TCandidate Build(int index) => neighbors.Build(index);
        public override IReadOnlyList<TCandidate> BuildAll() => neighbors.BuildAll();
        public override IMove<TCandidate> GetMove(int index) => neighbors.GetMove(index);
        public override Neighbors<TCandidate> Select(IReadOnlyList<int> indices)
        {
            var selected = neighbors.Select(indices);
            return new NeighborsWithScores(selected, indices.Count == 0 ? source : selected, scores, problem, answer);
        }

        public override IReadOnlyList<ObjectiveVector>? ScoreWith(IMoveScoreProvider<TCandidate> provider, ObjectiveVector quality)
        {
            var result = neighbors.ScoreWith(new AddedScores(scores, provider, problem), quality);
            if (result is null)
                answer.Refuse(source, quality);
            return result;
        }
    }

    private sealed class AddedScores(IScoresMoves<TCandidate, TMove> added, IMoveScoreProvider<TCandidate> others, IProblem problem)
        : IMoveScoreProvider<TCandidate>
    {
        public IScoresMoves<TCandidate, TOtherMove> FindMoveScores<TOtherMove>() where TOtherMove : IMove<TCandidate>
        {
            // One object can score several kinds of moves, but only the kind it was added for counts.
            return (typeof(TOtherMove) == typeof(TMove) ? added as IScoresMoves<TCandidate, TOtherMove> : null)
                ?? others.FindMoveScores<TOtherMove>()
                ?? throw new InvalidOperationException(
                    $"There are no scores for {typeof(TOtherMove).Name}, neither from {problem.GetType().Name} " +
                    $"nor from the evaluator, which has added scores for {typeof(TMove).Name}. " +
                    $"Add them with {nameof(MoveScoringEvaluatorExtensions.WithMoveScores)}, " +
                    "or remove the added ones to evaluate all neighbors without scores in full.");
        }
    }
}

public static class MoveScoringEvaluatorExtensions
{
    extension<TCandidate>(IOperator<Evaluation, TCandidate> evaluator)
    {
        /// <summary>Adds scores for one kind of move, and ends the run at a move that has none.</summary>
        public MoveScoringEvaluator<TCandidate, TMove> WithMoveScores<TMove>(IScoresMoves<TCandidate, TMove> scores)
            where TMove : IMove<TCandidate>
        {
            return new(evaluator, scores);
        }
    }
}
