using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.Analysis;

/// <summary>Neighbors that a search built while it went through a neighborhood.</summary>
/// <remarks>
/// A search builds only the neighbors it needs. The neighbors of a batch it builds together are one observation, and a
/// neighbor it builds on its own is another. A neighbor that was only scored is not observed.
/// </remarks>
[ConfigurationOption("Exploration")]
public sealed record ExplorationObservation<TCandidate>(
    IOperator<Exploration, TCandidate> Neighborhood,
    TCandidate Current,
    ValueArray<TCandidate> Neighbors,
    ISearchSpace<TCandidate> SearchSpace,
    IProblem<TCandidate, ISearchSpace<TCandidate>> Problem)
    : IInvocationObservation<Exploration, TCandidate, ExplorationObservation<TCandidate>>
{
    static IExecutor IInvocationObservation<Exploration, TCandidate, ExplorationObservation<TCandidate>>.Wrap<TSearchState>(
        IExecutor executor, IOperator<Exploration, TCandidate> source, Action<ExplorationObservation<TCandidate>> record,
        IProblem<TCandidate, ISearchSpace<TCandidate>> problem)
    {
        return new Executor((IExplorationExecutor<TCandidate>)executor, source, record, problem);
    }

    private sealed class Executor(
        IExplorationExecutor<TCandidate> executor,
        IOperator<Exploration, TCandidate> neighborhood, Action<ExplorationObservation<TCandidate>> observe,
        IProblem<TCandidate, ISearchSpace<TCandidate>> problem)
        : ExplorationExecutor<TCandidate>
    {
        public override IEnumerable<Neighbors<TCandidate>> Explore(TCandidate current, int batchSize, IRandomNumberGenerator random)
        {
            return executor.Explore(current, batchSize, random).Select(neighbors => new ObservedNeighbors<TCandidate>(neighbors,
                built => observe(new ExplorationObservation<TCandidate>(
                    neighborhood, current, built.ToValueArray(), problem.SearchSpace, problem))));
        }
    }
}

/// <summary>Reports the neighbors that are built.</summary>
internal sealed class ObservedNeighbors<TCandidate>(Neighbors<TCandidate> neighbors, Action<IReadOnlyList<TCandidate>> observe)
    : Neighbors<TCandidate>(neighbors.Current)
{
    public override int Count => neighbors.Count;

    public override IMove<TCandidate> GetMove(int index) => neighbors.GetMove(index);

    public override IReadOnlyList<ObjectiveVector>? ScoreWith(IMoveScoreProvider<TCandidate> provider, ObjectiveVector quality)
    {
        return neighbors.ScoreWith(provider, quality);
    }

    public override Neighbors<TCandidate> Select(IReadOnlyList<int> indices)
    {
        return new ObservedNeighbors<TCandidate>(neighbors.Select(indices), observe);
    }

    public override TCandidate Build(int index)
    {
        var neighbor = neighbors.Build(index);
        observe([neighbor]);
        return neighbor;
    }

    public override IReadOnlyList<TCandidate> BuildAll()
    {
        var built = neighbors.BuildAll();
        observe(built);
        return built;
    }
}
