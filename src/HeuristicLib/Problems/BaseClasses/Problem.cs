namespace HEAL.HeuristicLib.Problems;

/// <remarks>
/// <typeparamref name="TSelf"/> lets a single problem argument yield the problem, the candidate and the search space
/// by inference, which run and factory methods rely on. Name the deriving type, as
/// <c>TestFunctionProblem : RealVectorProblem&lt;TestFunctionProblem&gt;</c> does. A problem derived from that type has no
/// move scores until it overrides <see cref="FindMoveScores{TMove}"/>.
/// </remarks>
public abstract class Problem<TSelf, TCandidate, TSearchSpace> : IProblem<TCandidate, TSearchSpace>, IMoveScoreProvider<TCandidate>
    where TSelf : Problem<TSelf, TCandidate, TSearchSpace>
    where TSearchSpace : class, ISearchSpace<TCandidate>
{
    protected Problem(ObjectiveDirections objective, TSearchSpace searchSpace)
    {
        Objective = objective;
        SearchSpace = searchSpace;
    }

    public ObjectiveDirections Objective { get; }

    /// <inheritdoc />
    public abstract IReadOnlyList<ObjectiveVector> Evaluate(IReadOnlyList<TCandidate> candidates, IRandomNumberGenerator random, CancellationToken cancellationToken = default);

    public TSearchSpace SearchSpace { get; }

    /// <summary>Returns what scores moves of the type, or null when only a full evaluation tells.</summary>
    /// <remarks>
    /// A problem scores the moves for which it implements <see cref="IScoresMoves{TCandidate, TMove}"/>. This does not hold
    /// for a type derived from <typeparamref name="TSelf"/>, because it may evaluate candidates in another way than the
    /// scores it inherits. When its scores do fit, or when it adds its own, it returns
    /// <c>this as IScoresMoves&lt;TCandidate, TMove&gt;</c>. A problem that wraps another one with the same objective returns
    /// <see cref="MoveScores.Of{TCandidate, TMove}">MoveScores.Of&lt;TCandidate, TMove&gt;(inner)</see>.
    /// </remarks>
    public virtual IScoresMoves<TCandidate, TMove>? FindMoveScores<TMove>() where TMove : IMove<TCandidate>
    {
        return GetType() == typeof(TSelf) ? this as IScoresMoves<TCandidate, TMove> : null;
    }
}
