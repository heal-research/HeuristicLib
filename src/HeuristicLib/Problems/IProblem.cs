using HEAL.HeuristicLib.Objectives;
using HEAL.HeuristicLib.Random;
using HEAL.HeuristicLib.SearchSpaces;

namespace HEAL.HeuristicLib.Problems;

/// <summary>
/// What every problem has regardless of what it is searched over.
/// </summary>
/// <remarks>
/// The objective says which direction is better, which does not depend on the candidate type. Keeping it reachable
/// without the type parameters is what lets anything holding a problem rank results by it.
/// </remarks>
public interface IProblem
{
    ObjectiveDirections Objective { get; }
}

public interface IProblem<TCandidate, out TSearchSpace> : IProblem
    where TSearchSpace : class, ISearchSpace<TCandidate>
{
    TSearchSpace SearchSpace { get; }

    //ObjectiveVector Evaluate(TCandidate candidate, IRandomNumberGenerator random);
    /// <summary>Evaluates the candidates and returns their objective vectors in the same order.</summary>
    /// <param name="candidates">The candidates to evaluate.</param>
    /// <param name="random">The source of all randomness of the evaluation.</param>
    /// <param name="cancellationToken">
    /// The token of the run, or none when the problem is evaluated outside a run. A slow evaluation checks it regularly with
    /// <see cref="CancellationToken.ThrowIfCancellationRequested"/>, and a problem that evaluates on another problem passes
    /// it on. A quick evaluation may ignore it. A canceled evaluation throws and returns no partial result.
    /// </param>
    /// <exception cref="OperationCanceledException">The token was canceled.</exception>
    IReadOnlyList<ObjectiveVector> Evaluate(IReadOnlyList<TCandidate> candidates, IRandomNumberGenerator random, CancellationToken cancellationToken = default);
}
