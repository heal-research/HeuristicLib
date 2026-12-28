namespace HEAL.HeuristicLib;

/// <summary>Scores one kind of move from what the move changes, without building the neighbor.</summary>
/// <remarks>
/// A problem implements it for the moves it knows. The ordinary evaluator then uses the scores for every mutator and
/// neighborhood with moves of this type, without further configuration. For a problem that does not know a move, a class of
/// its own implements it and is added to the evaluator with
/// <see cref="Composition.MoveScoringEvaluatorExtensions.WithMoveScores"/>.
/// <para>
/// The scores belong to this type alone: another type of move that leads to the same neighbors needs scores of its own. A
/// search still evaluates each neighbor in full before it moves there, and it fails when that evaluation contradicts the
/// score.
/// </para>
/// <para>
/// Implement it only when a candidate always has the same objective vector. A problem whose evaluation draws random
/// numbers, such as a noisy simulation, has no scores: the full evaluation of a neighbor would contradict them, and the
/// search would add the noise of the current solution to every score. The same holds for an objective that changes during
/// a run, unless the quality of the current solution is renewed with it. An evaluator that repeats evaluations and
/// aggregates them passes no scores on.
/// </para>
/// <para>
/// A scored neighbor is not evaluated. A problem that counts its evaluations, such as one that changes after a number of
/// them, does not count it and changes later in a search with scores.
/// </para>
/// <para>
/// A problem derived from another problem has no scores until it says so, because it may evaluate candidates in another
/// way. It overrides <see cref="IMoveScoreProvider{TCandidate}.FindMoveScores{TMove}"/> to use the inherited scores or to
/// add some.
/// </para>
/// </remarks>
public interface IScoresMoves<TCandidate, TMove>
    where TMove : IMove<TCandidate>
{
    /// <summary>Returns the objective vector of the neighbor each move leads to, in the order of the moves.</summary>
    /// <remarks>
    /// The scores are complete objective vectors, not differences from <paramref name="quality"/>. Work that all moves
    /// share, such as one pass over <paramref name="current"/>, belongs before the first score.
    /// <para>
    /// Several threads may call it at once, when runs share the problem or when an operator scores in parallel. Keep shared
    /// data read-only, or synchronize it.
    /// </para>
    /// </remarks>
    /// <param name="current">The candidate the moves start from.</param>
    /// <param name="quality">
    /// The objective vector of <paramref name="current"/>. Every value is finite: the neighbors of a solution with an
    /// infinite or undefined quality are evaluated in full, because no difference from it says how good they are.
    /// </param>
    /// <param name="moves">The moves to score.</param>
    IReadOnlyList<ObjectiveVector> ScoreMoves(TCandidate current, ObjectiveVector quality, IReadOnlyList<TMove> moves);
}

/// <summary>Tells where move scores come from, for every kind of move at once.</summary>
/// <remarks>
/// On a problem it takes precedence over the <see cref="IScoresMoves{TCandidate,TMove}"/> the problem implements or inherits.
/// The base class of problems implements it, so a problem overrides the method only to change the answer. A problem that
/// wraps another one with the same objective returns
/// <see cref="MoveScores.Of{TCandidate,TMove}">MoveScores.Of&lt;TCandidate, TMove&gt;(inner)</see>.
/// </remarks>
public interface IMoveScoreProvider<TCandidate>
{
    /// <summary>Returns what scores moves of the type, or null when only a full evaluation tells.</summary>
    IScoresMoves<TCandidate, TMove>? FindMoveScores<TMove>() where TMove : IMove<TCandidate>;
}

/// <summary>Finds and checks the move scores of a problem.</summary>
public static class MoveScores
{
    // Rounding is relative to the values, or to the amounts behind them when these cancel. A wrong formula is off by a
    // share of what the move changes. A difference is therefore an error only when it is larger than all three.
    private const double AbsoluteTolerance = 1e-12;
    private const double RelativeTolerance = 1e-9;
    private const double ChangeTolerance = 1e-4;

    /// <summary>Returns what scores moves of the type for the problem, or null when it has no scores for them.</summary>
    public static IScoresMoves<TCandidate, TMove>? Of<TCandidate, TMove>(IProblem problem) where TMove : IMove<TCandidate>
    {
        return ProviderOf<TCandidate>(problem).FindMoveScores<TMove>();
    }

    /// <summary>Returns what an evaluator asks for the scores of the problem, for <see cref="Neighbors{TCandidate}.ScoreWith"/>.</summary>
    public static IMoveScoreProvider<TCandidate> ProviderOf<TCandidate>(IProblem problem)
    {
        return problem as IMoveScoreProvider<TCandidate> ?? new ImplementedScores<TCandidate>(problem);
    }

    // A problem without the base class says nothing about its scores, so the interfaces it implements count.
    private sealed class ImplementedScores<TCandidate>(IProblem problem) : IMoveScoreProvider<TCandidate>
    {
        public IScoresMoves<TCandidate, TMove>? FindMoveScores<TMove>() where TMove : IMove<TCandidate>
        {
            return problem as IScoresMoves<TCandidate, TMove>;
        }
    }

    /// <summary>Rejects a score that differs from the full evaluation of the same neighbor by more than rounding.</summary>
    /// <remarks>
    /// Rounding is taken as 1e-9 of the largest value or 1e-4 of the change from the current quality, whichever is larger. A
    /// mistake below that passes, such as a forgotten fee of 1 where a move changes the costs by 10,000. A test that
    /// compares scores with evaluations itself can be stricter, above all with whole numbers.
    /// </remarks>
    /// <param name="problem">The problem of the run, which the message names.</param>
    /// <param name="move">The move that leads to the neighbor, which the message names.</param>
    /// <param name="quality">
    /// The objective vector of the current solution. Scores are computed from it, so a large one rounds them more.
    /// </param>
    /// <param name="score">The score of the neighbor.</param>
    /// <param name="evaluated">The full evaluation of the neighbor.</param>
    /// <exception cref="InvalidOperationException">The score and the evaluation contradict each other.</exception>
    public static void ThrowIfContradicted<TCandidate>(
        IProblem problem, IMove<TCandidate> move, ObjectiveVector quality, ObjectiveVector score, ObjectiveVector evaluated)
    {
        if (Contradict(quality, score, evaluated))
        {
            throw new InvalidOperationException(
                $"{move} has the score {score} for {problem.GetType().Name}, " +
                $"but the full evaluation of the neighbor gives {evaluated}. " +
                $"Possible causes: {nameof(IScoresMoves<,>)} is wrong for this kind of move or for one the search accepted before, " +
                "in the problem or in scores added to the evaluator; the objective draws random numbers; " +
                "the data changed between score and evaluation; an evaluator changes qualities but not scores, " +
                "or hides a limit because it does not pass on EvaluateWithinLimit; " +
                "the problem passes on the scores of a problem with another objective; " +
                "the quality is a small rest of much larger amounts, so that rounding decides; " +
                "or the start was evaluated by another evaluator than the one of the search, as can happen in nested algorithms.");
        }
    }

    internal static bool Contradict(ObjectiveVector quality, ObjectiveVector score, ObjectiveVector evaluated)
    {
        return score.Count != evaluated.Count
            || !quality.Zip(score, evaluated).All(static values => AreClose(values.First, values.Second, values.Third));
    }

    // The rounding error of a score is relative to the larger of the two values. It stays when the value falls, so after a
    // fall by many orders of magnitude it exceeds the tolerance. Half is far from that and still rare in a search.
    internal static bool LosesPrecision(ObjectiveVector quality, ObjectiveVector score)
    {
        return quality.Zip(score).Any(static values => Math.Abs(values.First) > 2 * Math.Abs(values.Second));
    }

    // An infinite cost, as for a forbidden connection, stays infinite whatever a move takes away from it.
    internal static bool CanStartFrom(ObjectiveVector quality)
    {
        for (var i = 0; i < quality.Count; i++)
        {
            if (!double.IsFinite(quality[i]))
                return false;
        }

        return true;
    }

    // An infinite difference is within every tolerance that is relative to an infinite value, so only finite values are close.
    private static bool AreClose(double quality, double score, double evaluated)
    {
        if (score.CompareTo(evaluated) == 0)
            return true;
        if (!double.IsFinite(quality) || !double.IsFinite(score) || !double.IsFinite(evaluated))
            return false;

        var largest = Math.Max(Math.Abs(quality), Math.Max(Math.Abs(score), Math.Abs(evaluated)));
        var change = Math.Max(Math.Abs(score - quality), Math.Abs(evaluated - quality));
        return Math.Abs(score - evaluated) <= Math.Max(AbsoluteTolerance, Math.Max(RelativeTolerance * largest, ChangeTolerance * change));
    }
}
