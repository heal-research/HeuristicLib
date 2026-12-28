namespace HEAL.HeuristicLib.Permutations;

/// <summary>
/// Moves the inclusive segment from <paramref name="Start"/> to <paramref name="End"/> so that it begins at
/// <paramref name="Destination"/>, keeping the order of the remaining elements.
/// </summary>
/// <remarks>A segment of one element inserts that element at another position.</remarks>
/// <param name="Start">The segment's first position.</param>
/// <param name="End">The segment's last position.</param>
/// <param name="Destination">The segment's first position in the neighbor.</param>
/// <param name="Inverted">Whether the segment is also reversed.</param>
public readonly record struct TranslocationMove(int Start, int End, int Destination, bool Inverted = false) : IMove<Permutation>
{
    public Permutation Apply(Permutation candidate)
    {
        var moved = candidate.Translocate(Start, End, Destination);
        return Inverted ? moved.Reverse(Destination, Destination + End - Start) : moved;
    }
}
