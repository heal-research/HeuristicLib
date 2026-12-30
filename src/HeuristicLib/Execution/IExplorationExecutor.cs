using System.Diagnostics.CodeAnalysis;

namespace HEAL.HeuristicLib.Execution;

/// <summary>Goes through the neighbors of a candidate.</summary>
public interface IExplorationExecutor<TCandidate> : IOperatorExecutor
{
    /// <summary>Returns the neighbors of a candidate in batches of at most <paramref name="batchSize"/>.</summary>
    /// <remarks>
    /// The batches are created while the sequence is read, so a search can stop early, and none is empty. Reading the
    /// sequence again repeats it.
    /// </remarks>
    /// <param name="current">The candidate whose neighbors to return.</param>
    /// <param name="batchSize">
    /// The most neighbors in one batch, a positive number. <see cref="int.MaxValue"/> asks for as few batches as possible.
    /// </param>
    /// <param name="random">The random number generator for this exploration.</param>
    IEnumerable<Neighbors<TCandidate>> Explore(TCandidate current, int batchSize, IRandomNumberGenerator random);
}

public static class ExplorationOperationResolutionExtensions
{
    extension(ResolutionScope scope)
    {
        public IExplorationExecutor<TCandidate> Resolve<TCandidate, TSearchSpace, TProblem>(
            IOperator<Exploration, TCandidate> source, TProblem problem)
            where TSearchSpace : class, ISearchSpace<TCandidate>
            where TProblem : class, IProblem<TCandidate, TSearchSpace>
        {
            return scope.For<TCandidate, TSearchSpace, TProblem>(problem).Resolve(source);
        }

        [return: NotNullIfNotNull(nameof(source))]
        public IExplorationExecutor<TCandidate>? ResolveOptional<TCandidate, TSearchSpace, TProblem>(
            IOperator<Exploration, TCandidate>? source, TProblem problem)
            where TSearchSpace : class, ISearchSpace<TCandidate>
            where TProblem : class, IProblem<TCandidate, TSearchSpace>
        {
            return scope.For<TCandidate, TSearchSpace, TProblem>(problem).ResolveOptional(source);
        }

        public bool TryResolve<TCandidate, TSearchSpace, TProblem>(IOperator<Exploration, TCandidate> source, TProblem problem,
            [NotNullWhen(true)] out IExplorationExecutor<TCandidate>? executor, [NotNullWhen(false)] out string? reason)
            where TSearchSpace : class, ISearchSpace<TCandidate>
            where TProblem : class, IProblem<TCandidate, TSearchSpace>
        {
            return scope.For<TCandidate, TSearchSpace, TProblem>(problem).TryResolve(source, out executor, out reason);
        }
    }

    extension<TCandidate, TSearchSpace, TProblem>(ResolutionScope<TCandidate, TSearchSpace, TProblem> scope)
        where TSearchSpace : class, ISearchSpace<TCandidate>
        where TProblem : class, IProblem<TCandidate, TSearchSpace>
    {
        public IExplorationExecutor<TCandidate> Resolve(IOperator<Exploration, TCandidate> source)
        {
            return (IExplorationExecutor<TCandidate>)scope.ResolveOperator<Exploration, TCandidate, TSearchSpace, TProblem>(source);
        }

        [return: NotNullIfNotNull(nameof(source))]
        public IExplorationExecutor<TCandidate>? ResolveOptional(IOperator<Exploration, TCandidate>? source)
        {
            return source is null ? null : scope.Resolve(source);
        }

        public bool TryResolve(IOperator<Exploration, TCandidate> source,
            [NotNullWhen(true)] out IExplorationExecutor<TCandidate>? executor, [NotNullWhen(false)] out string? reason)
        {
            return scope.TryResolveOperator(source, out executor, out reason);
        }
    }
}
