using System.Diagnostics.CodeAnalysis;

namespace HEAL.HeuristicLib.Execution;

public interface ICrossoverExecutor<TCandidate> : IOperatorExecutor
{
    IReadOnlyList<TCandidate> Cross(IReadOnlyList<Parents<TCandidate>> parents, IRandomNumberGenerator random);
}

public static class CrossoverOperationResolutionExtensions
{
    extension(ResolutionScope scope)
    {
        public ICrossoverExecutor<TCandidate> Resolve<TCandidate, TSearchSpace, TProblem>(IOperator<Crossover, TCandidate> source, TProblem problem)
            where TSearchSpace : class, ISearchSpace<TCandidate>
            where TProblem : class, IProblem<TCandidate, TSearchSpace> => scope.For<TCandidate, TSearchSpace, TProblem>(problem).Resolve(source);

        [return: NotNullIfNotNull(nameof(source))]
        public ICrossoverExecutor<TCandidate>? ResolveOptional<TCandidate, TSearchSpace, TProblem>(IOperator<Crossover, TCandidate>? source, TProblem problem)
            where TSearchSpace : class, ISearchSpace<TCandidate>
            where TProblem : class, IProblem<TCandidate, TSearchSpace> => scope.For<TCandidate, TSearchSpace, TProblem>(problem).ResolveOptional(source);

        public bool TryResolve<TCandidate, TSearchSpace, TProblem>(IOperator<Crossover, TCandidate> source, TProblem problem,
            [NotNullWhen(true)] out ICrossoverExecutor<TCandidate>? executor, [NotNullWhen(false)] out string? reason)
            where TSearchSpace : class, ISearchSpace<TCandidate>
            where TProblem : class, IProblem<TCandidate, TSearchSpace> => scope.For<TCandidate, TSearchSpace, TProblem>(problem).TryResolve(source, out executor, out reason);
    }

    extension<TCandidate, TSearchSpace, TProblem>(ResolutionScope<TCandidate, TSearchSpace, TProblem> scope)
        where TSearchSpace : class, ISearchSpace<TCandidate>
        where TProblem : class, IProblem<TCandidate, TSearchSpace>
    {
        public ICrossoverExecutor<TCandidate> Resolve(IOperator<Crossover, TCandidate> source) =>
            (ICrossoverExecutor<TCandidate>)scope.ResolveOperator<Crossover, TCandidate, TSearchSpace, TProblem>(source);

        [return: NotNullIfNotNull(nameof(source))]
        public ICrossoverExecutor<TCandidate>? ResolveOptional(IOperator<Crossover, TCandidate>? source) => source is null ? null : scope.Resolve(source);

        public bool TryResolve(IOperator<Crossover, TCandidate> source,
            [NotNullWhen(true)] out ICrossoverExecutor<TCandidate>? executor, [NotNullWhen(false)] out string? reason) =>
            scope.TryResolveOperator(source, out executor, out reason);
    }
}
