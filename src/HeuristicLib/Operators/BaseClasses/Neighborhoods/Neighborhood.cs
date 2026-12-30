using HEAL.HeuristicLib.Execution;

namespace HEAL.HeuristicLib.Operators;

/// <summary>Defines which neighbors a local search goes through from a candidate.</summary>
/// <remarks>
/// Derive directly from this base when the neighborhood needs direct control over its execution structure, for example to
/// hand out finished neighbors or to keep mutable run state. Use <see cref="MoveNeighborhood{TCandidate,TMove}"/> when its
/// neighbors differ from the candidate by moves of one type.
/// <para>
/// The type arguments are the search space and problem this neighborhood is written for. The base bridges to whatever a
/// run requests, and a request the neighborhood was not written for is reported when the execution graph is built. A
/// neighborhood that owns children stays agnostic and derives from <see cref="WrappingOperator{Exploration, TCandidate}"/> or
/// <see cref="MultiOperator{Exploration, TCandidate}"/> instead.
/// </para>
/// </remarks>
public abstract record Neighborhood<TCandidate, TSearchSpace, TProblem>
    : Operator<Exploration, TCandidate, TSearchSpace, TProblem, IExplorationExecutor<TCandidate>>
    where TSearchSpace : class, ISearchSpace<TCandidate>
    where TProblem : class, IProblem<TCandidate, TSearchSpace>;

/// <inheritdoc cref="Neighborhood{TCandidate,TSearchSpace,TProblem}"/>
public abstract record Neighborhood<TCandidate, TSearchSpace>
    : Neighborhood<TCandidate, TSearchSpace, IProblem<TCandidate, TSearchSpace>>
    where TSearchSpace : class, ISearchSpace<TCandidate>;

/// <inheritdoc cref="Neighborhood{TCandidate,TSearchSpace,TProblem}"/>
public abstract record Neighborhood<TCandidate>
    : Neighborhood<TCandidate, ISearchSpace<TCandidate>, IProblem<TCandidate, ISearchSpace<TCandidate>>>;

/// <summary>Base for the executor of a neighborhood.</summary>
public abstract class ExplorationExecutor<TCandidate>
    : IExplorationExecutor<TCandidate>
{
    /// <inheritdoc/>
    public abstract IEnumerable<Neighbors<TCandidate>> Explore(TCandidate current, int batchSize, IRandomNumberGenerator random);
}
