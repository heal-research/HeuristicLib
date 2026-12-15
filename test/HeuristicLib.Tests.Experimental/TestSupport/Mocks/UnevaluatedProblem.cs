using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.SearchSpaces;

namespace HEAL.HeuristicLib.Tests.TestSupport.Mocks;

// A problem whose candidates a test only creates or varies, never evaluates.
internal sealed record UnevaluatedProblem<TCandidate, TSearchSpace>(TSearchSpace SearchSpace) : IProblem<TCandidate, TSearchSpace>
    where TSearchSpace : class, ISearchSpace<TCandidate>
{
    public ObjectiveDirections Objective => SingleObjective.Minimize;

    public IReadOnlyList<ObjectiveVector> Evaluate(IReadOnlyList<TCandidate> candidates, IRandomNumberGenerator random, CancellationToken cancellationToken = default)
    {
        throw new NotSupportedException("The test only creates or varies candidates.");
    }
}
