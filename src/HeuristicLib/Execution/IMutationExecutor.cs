using System.Diagnostics.CodeAnalysis;

namespace HEAL.HeuristicLib.Execution;

/// <summary>Mutates candidates, which draws random neighbors of them.</summary>
public interface IMutationExecutor<TCandidate> : IOperatorExecutor
{
    IReadOnlyList<TCandidate> Mutate(IReadOnlyList<TCandidate> parents, IRandomNumberGenerator random);

    /// <summary>Draws a batch of random neighbors of one candidate.</summary>
    /// <remarks>
    /// The neighbors are those <see cref="Mutate"/> returns for <paramref name="count"/> times the same parent and the
    /// same random number generator, so a batch is one call of the mutator. A mutator that treats each parent on its own
    /// draws them independently. One that decides once for each call, such as
    /// <see cref="Composition.ChoosePerInvocationOperator{TOperation, TCandidate}"/>, decides for the whole batch. The
    /// default builds them all. A mutator that knows what it changes hands out moves
    /// instead, so that a search can score a neighbor without building it.
    /// </remarks>
    Neighbors<TCandidate> DrawNeighbors(TCandidate current, int count, IRandomNumberGenerator random)
    {
        return Neighbors.FromBuilt(current, Mutate(Enumerable.Repeat(current, count).ToArray(), random));
    }
}

public static class MutationOperationResolutionExtensions
{
    extension(ResolutionScope scope)
    {
        public IMutationExecutor<TCandidate> Resolve<TCandidate, TSearchSpace, TProblem>(IOperator<Mutation, TCandidate> source, TProblem problem)
            where TSearchSpace : class, ISearchSpace<TCandidate>
            where TProblem : class, IProblem<TCandidate, TSearchSpace> => scope.For<TCandidate, TSearchSpace, TProblem>(problem).Resolve(source);

        [return: NotNullIfNotNull(nameof(source))]
        public IMutationExecutor<TCandidate>? ResolveOptional<TCandidate, TSearchSpace, TProblem>(IOperator<Mutation, TCandidate>? source, TProblem problem)
            where TSearchSpace : class, ISearchSpace<TCandidate>
            where TProblem : class, IProblem<TCandidate, TSearchSpace> => scope.For<TCandidate, TSearchSpace, TProblem>(problem).ResolveOptional(source);

        public bool TryResolve<TCandidate, TSearchSpace, TProblem>(IOperator<Mutation, TCandidate> source, TProblem problem,
            [NotNullWhen(true)] out IMutationExecutor<TCandidate>? executor, [NotNullWhen(false)] out string? reason)
            where TSearchSpace : class, ISearchSpace<TCandidate>
            where TProblem : class, IProblem<TCandidate, TSearchSpace> => scope.For<TCandidate, TSearchSpace, TProblem>(problem).TryResolve(source, out executor, out reason);
    }

    extension<TCandidate, TSearchSpace, TProblem>(ResolutionScope<TCandidate, TSearchSpace, TProblem> scope)
        where TSearchSpace : class, ISearchSpace<TCandidate>
        where TProblem : class, IProblem<TCandidate, TSearchSpace>
    {
        public IMutationExecutor<TCandidate> Resolve(IOperator<Mutation, TCandidate> source) =>
            (IMutationExecutor<TCandidate>)scope.ResolveOperator<Mutation, TCandidate, TSearchSpace, TProblem>(source);

        [return: NotNullIfNotNull(nameof(source))]
        public IMutationExecutor<TCandidate>? ResolveOptional(IOperator<Mutation, TCandidate>? source) => source is null ? null : scope.Resolve(source);

        public bool TryResolve(IOperator<Mutation, TCandidate> source,
            [NotNullWhen(true)] out IMutationExecutor<TCandidate>? executor, [NotNullWhen(false)] out string? reason) =>
            scope.TryResolveOperator(source, out executor, out reason);
    }
}
