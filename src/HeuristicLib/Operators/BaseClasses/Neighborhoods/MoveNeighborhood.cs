using HEAL.HeuristicLib.Execution;

namespace HEAL.HeuristicLib.Operators;

/// <summary>A neighborhood given by a list of moves, such as every reversal of a segment.</summary>
/// <remarks>
/// There are three forms. <see cref="MoveNeighborhood{TCandidate,TMove}"/> lists moves from the candidate alone,
/// <see cref="MoveNeighborhood{TCandidate,TSearchSpace,TMove}"/> reads the search space as well, and this one also the
/// problem.
/// <para>
/// <see cref="ListMoves"/> is all it takes. A search reads the moves in their listed order, or in random order after
/// <see cref="Composition.ShuffledNeighborhoodExtensions"/>. Scores come from the problem of the run, see
/// <see cref="IScoresMoves{TCandidate,TMove}"/>, and a neighbor whose move has a score is built only when the search moves
/// there.
/// </para>
/// </remarks>
public abstract record MoveNeighborhood<TCandidate, TSearchSpace, TProblem, TMove> : Neighborhood<TCandidate, TSearchSpace, TProblem>
    where TSearchSpace : class, ISearchSpace<TCandidate>
    where TProblem : class, IProblem<TCandidate, TSearchSpace>
    where TMove : IMove<TCandidate>
{
    /// <summary>Returns every move of the candidate, computed while the sequence is read.</summary>
    public abstract IEnumerable<TMove> ListMoves(TCandidate current, TSearchSpace searchSpace, TProblem problem);

    protected sealed override IExplorationExecutor<TCandidate> CreateExecutor<TRunSearchState>(
        ResolutionScope<TCandidate, TSearchSpace, TProblem, TRunSearchState> scope)
    {
        return new Executor(this, scope.Problem);
    }

    private sealed class Executor(MoveNeighborhood<TCandidate, TSearchSpace, TProblem, TMove> configuration, TProblem problem)
        : ExplorationExecutor<TCandidate>
    {
        public override IEnumerable<Neighbors<TCandidate>> Explore(TCandidate current, int batchSize, IRandomNumberGenerator random)
        {
            return configuration.ListMoves(current, problem.SearchSpace, problem)
                .Chunk(batchSize)
                .Select(moves => Neighbors.FromMoves(current, moves));
        }
    }
}

/// <inheritdoc cref="MoveNeighborhood{TCandidate,TSearchSpace,TProblem,TMove}"/>
public abstract record MoveNeighborhood<TCandidate, TSearchSpace, TMove> : Neighborhood<TCandidate, TSearchSpace>
    where TSearchSpace : class, ISearchSpace<TCandidate>
    where TMove : IMove<TCandidate>
{
    /// <summary>Returns every move of the candidate, computed while the sequence is read.</summary>
    public abstract IEnumerable<TMove> ListMoves(TCandidate current, TSearchSpace searchSpace);

    protected sealed override IExplorationExecutor<TCandidate> CreateExecutor<TRunSearchState>(
        ResolutionScope<TCandidate, TSearchSpace, IProblem<TCandidate, TSearchSpace>, TRunSearchState> scope)
    {
        return new Executor(this, scope.SearchSpace);
    }

    private sealed class Executor(MoveNeighborhood<TCandidate, TSearchSpace, TMove> configuration, TSearchSpace searchSpace)
        : ExplorationExecutor<TCandidate>
    {
        public override IEnumerable<Neighbors<TCandidate>> Explore(TCandidate current, int batchSize, IRandomNumberGenerator random)
        {
            return configuration.ListMoves(current, searchSpace).Chunk(batchSize).Select(moves => Neighbors.FromMoves(current, moves));
        }
    }
}

/// <inheritdoc cref="MoveNeighborhood{TCandidate,TSearchSpace,TProblem,TMove}"/>
public abstract record MoveNeighborhood<TCandidate, TMove> : Neighborhood<TCandidate>
    where TMove : IMove<TCandidate>
{
    /// <summary>Returns every move of the candidate, computed while the sequence is read.</summary>
    public abstract IEnumerable<TMove> ListMoves(TCandidate current);

    protected sealed override IExplorationExecutor<TCandidate> CreateExecutor<TRunSearchState>(
        ResolutionScope<TCandidate, ISearchSpace<TCandidate>, IProblem<TCandidate, ISearchSpace<TCandidate>>, TRunSearchState> scope)
    {
        return new Executor(this);
    }

    private sealed class Executor(MoveNeighborhood<TCandidate, TMove> configuration) : ExplorationExecutor<TCandidate>
    {
        public override IEnumerable<Neighbors<TCandidate>> Explore(TCandidate current, int batchSize, IRandomNumberGenerator random)
        {
            return configuration.ListMoves(current).Chunk(batchSize).Select(moves => Neighbors.FromMoves(current, moves));
        }
    }
}
