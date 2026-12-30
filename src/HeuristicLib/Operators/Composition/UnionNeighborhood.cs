using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.Composition;

/// <summary>Goes through the neighbors of several neighborhoods, one neighborhood after the other.</summary>
/// <remarks>
/// A neighbor that belongs to two of them comes twice. A search that prefers one neighborhood and uses the next only when it
/// finds no improvement is variable neighborhood descent and needs an algorithm of its own.
/// </remarks>
[Configuration("UnionNeighborhood")]
public sealed record UnionNeighborhood<TCandidate> : MultiOperator<Exploration, TCandidate>
{
    public UnionNeighborhood(IReadOnlyList<IOperator<Exploration, TCandidate>> childOperators)
        : base(childOperators)
    { }

    protected override IExecutor CreateExecutor<TRunSearchSpace, TRunProblem, TRunSearchState>(
        ResolutionScope<TCandidate, TRunSearchSpace, TRunProblem, TRunSearchState> scope)
    {
        return new Executor([.. ChildOperators.Select(child => scope.Resolve(child))]);
    }

    private sealed class Executor(ImmutableArray<IExplorationExecutor<TCandidate>> children) : ExplorationExecutor<TCandidate>
    {
        public override IEnumerable<Neighbors<TCandidate>> Explore(TCandidate current, int batchSize, IRandomNumberGenerator random)
        {
            return children.SelectMany((child, index) => child.Explore(current, batchSize, random.Fork(index)));
        }
    }
}

public static class UnionNeighborhood
{
    public static UnionNeighborhood<TCandidate> Create<TCandidate>(
        params IReadOnlyList<IOperator<Exploration, TCandidate>> childNeighborhoods)
    {
        return new(childNeighborhoods);
    }
}

public static class UnionNeighborhoodExtensions
{
    extension<TCandidate>(IOperator<Exploration, TCandidate> neighborhood)
    {
        /// <summary>Returns the neighborhood that holds the neighbors of this one, followed by those of the others.</summary>
        public UnionNeighborhood<TCandidate> UnionWith(params IReadOnlyList<IOperator<Exploration, TCandidate>> otherNeighborhoods)
        {
            return UnionNeighborhood.Create([neighborhood, .. otherNeighborhoods]);
        }
    }
}
