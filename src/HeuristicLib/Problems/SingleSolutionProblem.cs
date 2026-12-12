using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Objectives;
using HEAL.HeuristicLib.Random;
using HEAL.HeuristicLib.SearchSpaces;

namespace HEAL.HeuristicLib.Problems;

public abstract class SingleSolutionProblem<TSelf, TCandidate, TSearchSpace> : Problem<TSelf, TCandidate, TSearchSpace>
    where TSelf : Problem<TSelf, TCandidate, TSearchSpace>
    where TSearchSpace : class, ISearchSpace<TCandidate>
{
    /// <summary>The most batch items processed at once: 1 processes them in order, -1 lets the runtime decide, as for <see cref="ParallelOptions.MaxDegreeOfParallelism"/>.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is 0 or less than -1.</exception>
    public int MaxDegreeOfParallelism
    {
        get;
        init
        {
            BatchExecution.ThrowIfInvalidMaxDegreeOfParallelism(value);
            field = value;
        }
    } = 1;

    protected SingleSolutionProblem(ObjectiveDirections objective, TSearchSpace searchSpace) : base(objective, searchSpace) { }

    /// <summary>Evaluates the candidates one by one, checking the token before each.</summary>
    /// <exception cref="OperationCanceledException">The token was canceled.</exception>
    public sealed override IReadOnlyList<ObjectiveVector> Evaluate(IReadOnlyList<TCandidate> candidates, IRandomNumberGenerator random, CancellationToken cancellationToken = default)
    {
        return BatchExecution.Execute(
            candidates,
            (problem: this, cancellationToken),
            static (candidate, itemRandom, state) => state.problem.Evaluate(candidate, itemRandom, state.cancellationToken),
            random,
            MaxDegreeOfParallelism,
            cancellationToken);
    }

    /// <summary>Evaluates one candidate.</summary>
    /// <remarks>
    /// Pass the token on to nested evaluations. For long evaluations, pass it on to work that supports cancellation or
    /// check it regularly with <see cref="CancellationToken.ThrowIfCancellationRequested"/>.
    /// </remarks>
    public abstract ObjectiveVector Evaluate(TCandidate candidate, IRandomNumberGenerator random, CancellationToken cancellationToken = default);
}
