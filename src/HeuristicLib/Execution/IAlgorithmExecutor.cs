using System.Diagnostics.CodeAnalysis;

namespace HEAL.HeuristicLib.Execution;

public interface IAlgorithmExecutor<TSearchState>
    : IExecutor
    where TSearchState : class, ISearchState
{
    IAsyncEnumerable<TSearchState> RunStreamingAsync(IRandomNumberGenerator random, TSearchState? initialState = null, CancellationToken ct = default);
}

public static class AlgorithmResolutionExtensions
{
    extension<TCandidate, TSearchSpace, TProblem, TSearchState>(ResolutionScope<TCandidate, TSearchSpace, TProblem, TSearchState> scope)
        where TSearchSpace : class, ISearchSpace<TCandidate>
        where TProblem : class, IProblem<TCandidate, TSearchSpace>
        where TSearchState : class, ISearchState
    {
        public IAlgorithmExecutor<TSearchState> Resolve(IAlgorithm<TCandidate> algorithm) =>
            scope.Resolve<TCandidate, TSearchSpace, TProblem, TSearchState>(algorithm, scope.Problem);

        [return: NotNullIfNotNull(nameof(algorithm))]
        public IAlgorithmExecutor<TSearchState>? ResolveOptional(IAlgorithm<TCandidate>? algorithm) =>
            algorithm is null ? null : scope.Resolve<TCandidate, TSearchSpace, TProblem, TSearchState>(algorithm, scope.Problem);

        public bool TryResolve(
            IAlgorithm<TCandidate> algorithm,
            [NotNullWhen(true)] out IAlgorithmExecutor<TSearchState>? executor,
            [NotNullWhen(false)] out string? reason) =>
            scope.TryResolve<TCandidate, TSearchSpace, TProblem, TSearchState>(algorithm, scope.Problem, out executor, out reason);
    }
}
