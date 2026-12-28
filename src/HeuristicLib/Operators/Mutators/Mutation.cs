using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib;

/// <summary>Identifies mutating candidates when declaring an operator slot.</summary>
/// <remarks>
/// A mutator draws random neighbors. Going through neighbors is <see cref="Exploration"/>, which
/// <see cref="Composition.SampledNeighborhood{TCandidate}"/> offers for every mutator. A wrapper sees each draw as one
/// call, and a counter of candidates counts the neighbors handed out, built or not.
/// </remarks>
public sealed class Mutation : IItemOperation<Mutation>
{
    static bool IOperation<Mutation>.IsExecutor<TCandidate, TSearchState>(IExecutor executor) =>
        executor is IMutationExecutor<TCandidate>;

    static IExecutor IOperation<Mutation>.Wrap<TCandidate, TSearchState, TWrapper>(IExecutor executor, TWrapper wrapper) =>
        new WrappedExecutor<TCandidate, TWrapper>(executor, wrapper);

    static IExecutor IItemOperation<Mutation>.Route<TCandidate, TSearchState>(WeightedRouter<IExecutor> children) =>
        new RoutedExecutor<TCandidate>(children);

    static bool IOperation<Mutation>.SupportsCandidateWork => true;

    private readonly struct Invocation<TCandidate>(IMutationExecutor<TCandidate> executor,
        IReadOnlyList<TCandidate> parents, IRandomNumberGenerator random) : IInvocation<IReadOnlyList<TCandidate>>
    {
        private readonly IMutationExecutor<TCandidate> executor = executor;
        private readonly IRandomNumberGenerator random = random;

        public IRandomNumberGenerator Random => random;

        public IReadOnlyList<TCandidate> Proceed(IExecutor? executor = null, IRandomNumberGenerator? random = null) =>
            ((IMutationExecutor<TCandidate>?)executor ?? this.executor).Mutate(parents, random ?? this.random);

        public int CountCandidateWork(IReadOnlyList<TCandidate> result) => result.Count;
    }

    private readonly struct DrawInvocation<TCandidate>(IMutationExecutor<TCandidate> executor,
        TCandidate current, int count, IRandomNumberGenerator random) : IInvocation<Neighbors<TCandidate>>
    {
        private readonly IMutationExecutor<TCandidate> executor = executor;
        private readonly IRandomNumberGenerator random = random;

        public IRandomNumberGenerator Random => random;

        public Neighbors<TCandidate> Proceed(IExecutor? executor = null, IRandomNumberGenerator? random = null)
        {
            return ((IMutationExecutor<TCandidate>?)executor ?? this.executor).DrawNeighbors(current, count, random ?? this.random);
        }

        public int CountCandidateWork(Neighbors<TCandidate> result) => result.Count;
    }

    private sealed class WrappedExecutor<TCandidate, TWrapper>(IExecutor executor, TWrapper wrapper)
        : WrappingExecutor<IMutationExecutor<TCandidate>, TWrapper>(executor, wrapper), IMutationExecutor<TCandidate>
        where TWrapper : struct, IInvocationWrapper
    {
        public IReadOnlyList<TCandidate> Mutate(IReadOnlyList<TCandidate> parents, IRandomNumberGenerator random) =>
            Wrapper.Invoke<Invocation<TCandidate>, IReadOnlyList<TCandidate>>(new(Executor, parents, random));

        public Neighbors<TCandidate> DrawNeighbors(TCandidate current, int count, IRandomNumberGenerator random)
        {
            return Wrapper.Invoke<DrawInvocation<TCandidate>, Neighbors<TCandidate>>(new(Executor, current, count, random));
        }
    }

    private sealed class RoutedExecutor<TCandidate>(WeightedRouter<IExecutor> children)
        : RoutingExecutor<IMutationExecutor<TCandidate>>(children), IMutationExecutor<TCandidate>
    {
        public IReadOnlyList<TCandidate> Mutate(IReadOnlyList<TCandidate> parents, IRandomNumberGenerator random) =>
            Children.Route(parents, random, (child, batch, batchRandom) => child.Mutate(batch, batchRandom));

        public Neighbors<TCandidate> DrawNeighbors(TCandidate current, int count, IRandomNumberGenerator random)
        {
            return Neighbors.Mix(current, Children.Route<(Neighbors<TCandidate>, int)>(count, random, (child, positions, batchRandom) =>
            {
                var neighbors = child.DrawNeighbors(current, positions.Count, batchRandom);
                return [.. Enumerable.Range(0, neighbors.Count).Select(index => (neighbors, index))];
            }));
        }
    }
}
