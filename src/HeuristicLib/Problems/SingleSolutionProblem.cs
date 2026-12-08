using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Objectives;
using HEAL.HeuristicLib.Random;
using HEAL.HeuristicLib.SearchSpaces;

namespace HEAL.HeuristicLib.Problems;

public abstract class SingleSolutionProblem<TSelf, TCandidate, TSearchSpace> : Problem<TSelf, TCandidate, TSearchSpace>
    where TSelf : Problem<TSelf, TCandidate, TSearchSpace>
    where TSearchSpace : class, ISearchSpace<TCandidate>
{
    public ExecutionConcurrency Concurrency { get; init; } = ExecutionConcurrency.Sequential();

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
            Concurrency,
            cancellationToken);
    }

    public abstract ObjectiveVector Evaluate(TCandidate candidate, IRandomNumberGenerator random);

    /// <summary>Evaluates one candidate and can be canceled.</summary>
    /// <remarks>
    /// Override this when evaluating one candidate takes long, such as a simulation, and pass the token on or check it
    /// regularly with <see cref="CancellationToken.ThrowIfCancellationRequested"/>. By default it evaluates without the token.
    /// </remarks>
    public virtual ObjectiveVector Evaluate(TCandidate candidate, IRandomNumberGenerator random, CancellationToken cancellationToken) => Evaluate(candidate, random);
}
