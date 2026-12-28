namespace HEAL.HeuristicLib;

/// <summary>A batch of neighbors of one candidate, each built only when asked for.</summary>
/// <remarks>
/// Mutators and neighborhoods hand out neighbors in such batches. A neighbor that comes from a move is not built until
/// <see cref="Build"/>, so a search that only needs to know how good it is saves the work, see <see cref="ScoreWith"/>.
/// <para>
/// Most neighborhoods and mutators never derive from this class. <see cref="Neighbors"/> creates batches from moves or from
/// finished neighbors, and the bases for them do that already. Derive from it to change what another batch does, such as to
/// score it on several threads or to turn neighbors of a part into neighbors of the whole.
/// </para>
/// </remarks>
/// <param name="current">The candidate whose neighbors these are.</param>
public abstract class Neighbors<TCandidate>(TCandidate current)
{
    /// <summary>The candidate whose neighbors these are.</summary>
    public TCandidate Current { get; } = current;

    /// <summary>The number of neighbors in the batch.</summary>
    public abstract int Count { get; }

    /// <summary>Returns the neighbor. Equal calls return equal neighbors.</summary>
    public abstract TCandidate Build(int index);

    /// <summary>Returns every neighbor of the batch, in order.</summary>
    public virtual IReadOnlyList<TCandidate> BuildAll() => Enumerable.Range(0, Count).Select(Build).ToArray();

    /// <summary>
    /// Returns what leads to the neighbor, such as an inversion, for a search that remembers moves. It allocates, so ask
    /// only for the moves that matter. It is a <see cref="NoMove{TCandidate}"/> when a mutator left the candidate
    /// unchanged, and a <see cref="MutationMove{TCandidate}"/> when nothing but the finished neighbor is known.
    /// </summary>
    public virtual IMove<TCandidate> GetMove(int index) => new MutationMove<TCandidate>(Build(index));

    /// <summary>
    /// Returns the objective vector of every neighbor as the provider scores them, or null when a neighbor has to be built
    /// and evaluated to know it.
    /// </summary>
    /// <remarks>
    /// A batch is scored as a whole or not at all, so that a search has one way to go on. An empty batch gives an empty list
    /// when its neighbors would have scores. Algorithms do not call this but ask their evaluator, see
    /// <see cref="Execution.IEvaluationExecutor{TCandidate}.TryScore"/>.
    /// </remarks>
    /// <param name="provider">
    /// What to ask for scores: the problem, see <see cref="MoveScores.ProviderOf{TCandidate}"/>, and what an evaluator adds.
    /// </param>
    /// <param name="quality">The objective vector the problem gives <see cref="Current"/>.</param>
    public virtual IReadOnlyList<ObjectiveVector>? ScoreWith(IMoveScoreProvider<TCandidate> provider, ObjectiveVector quality) => null;

    /// <summary>Returns the neighbors at the indices as a batch, in the order of the indices.</summary>
    /// <remarks>
    /// The new batch scores only its own neighbors. A search that reads neighbors in random order or in parts asks for many
    /// small selections of one large batch, so scoring the large one for each of them would cost far more than it saves. A
    /// batch that wraps another one wraps the selection of the other one.
    /// </remarks>
    public abstract Neighbors<TCandidate> Select(IReadOnlyList<int> indices);

    /// <summary>Returns the first neighbors as a batch, or this batch when it holds no more than <paramref name="count"/>.</summary>
    public Neighbors<TCandidate> Take(int count) => count >= Count ? this : Select(Enumerable.Range(0, Math.Max(count, 0)).ToArray());
}

/// <summary>Creates batches of neighbors.</summary>
public static class Neighbors
{
    /// <summary>Returns finished neighbors as a batch. Only a full evaluation tells how good they are.</summary>
    /// <remarks>The batch keeps the list, so do not change it afterwards.</remarks>
    public static Neighbors<TCandidate> FromBuilt<TCandidate>(TCandidate current, IReadOnlyList<TCandidate> neighbors)
    {
        return new BuiltNeighbors<TCandidate>(current, neighbors);
    }

    /// <summary>
    /// Returns the neighbors that the moves lead to. A problem that implements <see cref="IScoresMoves{TCandidate,TMove}"/>
    /// for them scores the batch.
    /// </summary>
    /// <remarks>
    /// The batch keeps the list, so do not change it afterwards. It has no scores while the quality of the candidate is
    /// infinite or undefined.
    /// </remarks>
    public static Neighbors<TCandidate> FromMoves<TCandidate, TMove>(TCandidate current, IReadOnlyList<TMove> moves)
        where TMove : IMove<TCandidate>
    {
        return new MoveNeighbors<TCandidate, TMove>(current, moves);
    }

    /// <summary>Returns the candidate itself <paramref name="count"/> times, for a mutator that leaves it as it is.</summary>
    /// <remarks>
    /// Mixed with neighbors that a problem scores, they keep the quality of the candidate. On their own they are evaluated,
    /// because a problem without scores may return another quality each time.
    /// </remarks>
    public static Neighbors<TCandidate> Unchanged<TCandidate>(TCandidate current, int count)
    {
        return new UnchangedNeighbors<TCandidate>(current, count);
    }

    /// <summary>Returns neighbors picked from several batches of the same candidate, in the order of the picks.</summary>
    /// <remarks>The result is scored only when the problem scores every batch that a neighbor was picked from.</remarks>
    public static Neighbors<TCandidate> Mix<TCandidate>(TCandidate current, IReadOnlyList<(Neighbors<TCandidate> Batch, int Index)> picks)
    {
        if (picks.Count == 0)
            return FromBuilt(current, []);

        // A pick from a mixed batch is one from the batch below, so nesting does not change what can be scored.
        if (picks.Any(static pick => pick.Batch is MixedNeighbors<TCandidate>))
        {
            picks = picks
                .Select(static pick => pick.Batch is MixedNeighbors<TCandidate> mixed ? mixed.GetPick(pick.Index) : pick)
                .ToArray();
        }

        if (picks.All(static pick => pick.Batch is UnchangedNeighbors<TCandidate>))
            return Unchanged(current, picks.Count);

        var first = picks[0].Batch;
        return picks.All(pick => ReferenceEquals(pick.Batch, first))
            ? SelectFrom(first, picks.Select(static pick => pick.Index).ToArray())
            : new MixedNeighbors<TCandidate>(current, picks);
    }

    private static Neighbors<TCandidate> SelectFrom<TCandidate>(Neighbors<TCandidate> batch, int[] indices)
    {
        return indices.SequenceEqual(Enumerable.Range(0, batch.Count)) ? batch : batch.Select(indices);
    }

    private sealed class BuiltNeighbors<TCandidate>(TCandidate current, IReadOnlyList<TCandidate> neighbors)
        : Neighbors<TCandidate>(current)
    {
        public override int Count => neighbors.Count;
        public override TCandidate Build(int index) => neighbors[index];
        public override IReadOnlyList<TCandidate> BuildAll() => neighbors;
        public override Neighbors<TCandidate> Select(IReadOnlyList<int> indices)
        {
            return new BuiltNeighbors<TCandidate>(Current, indices.Select(index => neighbors[index]).ToArray());
        }
    }

    private sealed class UnchangedNeighbors<TCandidate>(TCandidate current, int count) : Neighbors<TCandidate>(current)
    {
        public override int Count => count;
        public override TCandidate Build(int index) => Current;
        public override IMove<TCandidate> GetMove(int index) => new NoMove<TCandidate>();
        public override Neighbors<TCandidate> Select(IReadOnlyList<int> indices)
        {
            return new UnchangedNeighbors<TCandidate>(Current, indices.Count);
        }
    }

    private sealed class MoveNeighbors<TCandidate, TMove>(TCandidate current, IReadOnlyList<TMove> moves) : Neighbors<TCandidate>(current)
        where TMove : IMove<TCandidate>
    {
        public override int Count => moves.Count;
        public override TCandidate Build(int index) => moves[index].Apply(Current);
        public override IMove<TCandidate> GetMove(int index) => moves[index];
        public override Neighbors<TCandidate> Select(IReadOnlyList<int> indices)
        {
            var selected = new TMove[indices.Count];
            for (var i = 0; i < selected.Length; i++)
                selected[i] = moves[indices[i]];
            return new MoveNeighbors<TCandidate, TMove>(Current, selected);
        }

        public override IReadOnlyList<ObjectiveVector>? ScoreWith(IMoveScoreProvider<TCandidate> provider, ObjectiveVector quality)
        {
            // The provider comes first, because it may reject a move without scores.
            if (provider.FindMoveScores<TMove>() is not IScoresMoves<TCandidate, TMove> scorer || !MoveScores.CanStartFrom(quality))
                return null;
            if (moves.Count == 0)
                return [];

            var scores = scorer.ScoreMoves(Current, quality, moves);
            return scores.Count == moves.Count
                ? scores
                : throw new InvalidOperationException(
                    $"{scorer.GetType().Name} returned {scores.Count} scores for {moves.Count} moves of type {typeof(TMove).Name}.");
        }
    }

    private sealed class MixedNeighbors<TCandidate>(TCandidate current, IReadOnlyList<(Neighbors<TCandidate> Batch, int Index)> picks)
        : Neighbors<TCandidate>(current)
    {
        public (Neighbors<TCandidate> Batch, int Index) GetPick(int index) => picks[index];
        public override int Count => picks.Count;
        public override TCandidate Build(int index) => picks[index].Batch.Build(picks[index].Index);
        public override IMove<TCandidate> GetMove(int index) => picks[index].Batch.GetMove(picks[index].Index);
        public override Neighbors<TCandidate> Select(IReadOnlyList<int> indices)
        {
            return indices.Count == 0
                ? new NoNeighbors<TCandidate>(this)
                : Mix(Current, indices.Select(index => picks[index]).ToArray());
        }

        public override IReadOnlyList<ObjectiveVector>? ScoreWith(IMoveScoreProvider<TCandidate> provider, ObjectiveVector quality)
        {
            if (!CanScore(provider, quality))
                return null;

            var scores = new ObjectiveVector[Count];
            foreach (var (neighbors, positions) in Parts())
            {
                var partScores = neighbors.ScoreWith(provider, quality)
                    ?? (AreUnchanged(neighbors) ? Enumerable.Repeat(quality, positions.Length).ToArray() : null);
                if (partScores is null)
                    return null;

                for (var i = 0; i < positions.Length; i++)
                    scores[positions[i]] = partScores[i];
            }

            return scores;
        }

        // Asking all batches first scores none in vain, and it finds a move that the provider rejects next to finished
        // neighbors. Unchanged neighbors take the quality of the candidate, but only next to others that have scores.
        public bool CanScore(IMoveScoreProvider<TCandidate> provider, ObjectiveVector quality)
        {
            var (hasScores, isRefused) = (false, false);
            foreach (var (neighbors, _) in Parts())
            {
                if (neighbors.Select([]).ScoreWith(provider, quality) is not null)
                    hasScores = true;
                else if (!AreUnchanged(neighbors))
                    isRefused = true;
            }

            return hasScores && !isRefused;
        }

        // The picked neighbors of each batch with their positions here. Those that nobody picked have no say in the scores.
        private IEnumerable<(Neighbors<TCandidate> Neighbors, int[] Positions)> Parts()
        {
            return picks.Index()
                .GroupBy(static pick => pick.Item.Batch)
                .Select(static part => (
                    SelectFrom(part.Key, part.Select(static pick => pick.Item.Index).ToArray()),
                    part.Select(static pick => pick.Index).ToArray()));
        }

        // It asks for the moves, so that a batch around another one, such as an observed one, counts like the inner one.
        private static bool AreUnchanged(Neighbors<TCandidate> neighbors)
        {
            return neighbors is UnchangedNeighbors<TCandidate>
                || Enumerable.Range(0, neighbors.Count).All(index => neighbors.GetMove(index) is NoMove<TCandidate>);
        }
    }

    // What is left of neighbors from several batches when none is picked. It has scores when the others have them.
    private sealed class NoNeighbors<TCandidate>(MixedNeighbors<TCandidate> others) : Neighbors<TCandidate>(others.Current)
    {
        public override int Count => 0;
        public override TCandidate Build(int index) => throw new ArgumentOutOfRangeException(nameof(index));
        public override Neighbors<TCandidate> Select(IReadOnlyList<int> indices)
        {
            return indices.Count == 0 ? this : throw new ArgumentOutOfRangeException(nameof(indices));
        }
        public override IReadOnlyList<ObjectiveVector>? ScoreWith(IMoveScoreProvider<TCandidate> provider, ObjectiveVector quality)
        {
            return others.CanScore(provider, quality) ? [] : null;
        }
    }
}
