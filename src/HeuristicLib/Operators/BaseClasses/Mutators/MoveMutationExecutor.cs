namespace HEAL.HeuristicLib.Operators;

/// <summary>Base for the executor of a mutator that changes candidates by moves of one type.</summary>
/// <remarks>
/// <see cref="MoveMutator{TCandidate, TMove}"/> creates it. Derive from it directly when drawing moves needs mutable run
/// state.
/// </remarks>
/// <param name="cancellationToken">The token of the run, which is checked once for each batch.</param>
public abstract class MoveMutationExecutor<TCandidate, TMove>(CancellationToken cancellationToken) : MutationExecutor<TCandidate>
    where TMove : IMove<TCandidate>
{
    protected CancellationToken CancellationToken { get; } = cancellationToken;

    /// <summary>Draws one move. Returns false when the candidate has none, which leaves it unchanged.</summary>
    protected abstract bool TryDrawMove(TCandidate current, IRandomNumberGenerator random, out TMove move);

    public override IReadOnlyList<TCandidate> Mutate(IReadOnlyList<TCandidate> parents, IRandomNumberGenerator random)
    {
        CancellationToken.ThrowIfCancellationRequested();
        return parents.Select((parent, index) => TryDrawMove(parent, random.Fork(index), out var move) ? move.Apply(parent) : parent)
            .ToArray();
    }

    // Forks per neighbor exactly as mutating does, so both give the same neighbors for the same generator.
    public sealed override Neighbors<TCandidate> DrawNeighbors(TCandidate current, int count, IRandomNumberGenerator random)
    {
        CancellationToken.ThrowIfCancellationRequested();
        var moves = new TMove[count];
        HashSet<int>? unchanged = null;
        for (var i = 0; i < count; i++)
        {
            if (!TryDrawMove(current, random.Fork(i), out moves[i]))
                (unchanged ??= []).Add(i);
        }

        var drawn = Neighbors.FromMoves(current, moves);
        if (unchanged is null)
            return drawn;

        // Without a move the candidate stays as it is, and its place in the batch must stay taken.
        var kept = Neighbors.Unchanged(current, count);
        return Neighbors.Mix(current, Enumerable.Range(0, count)
            .Select(index => (unchanged.Contains(index) ? kept : drawn, index))
            .ToArray());
    }
}
