using HEAL.HeuristicLib.Permutations;

namespace HEAL.HeuristicLib.TravelingSalesman;

// The change of the tour length for each kind of move, from the distances that change.
internal sealed class TourScores(ITravelingSalesmanProblemData data)
{
    // Beyond this many tour lengths the rounding of running sums would show in the scores.
    private const double LargestRunningSum = 1e6;

    // Comparing the distances of all pairs of cities takes long, and only a search that scores moves needs it.
    private readonly Lazy<bool> isSymmetric = new(() => IsSymmetric(data));

    // With symmetric distances only the two connections at the segment's ends change. Otherwise the connections inside the
    // segment change too, because the tour then takes them in the other direction.
    public IEnumerable<double> GetChanges(Permutation tour, IReadOnlyList<InversionMove> moves)
    {
        if (isSymmetric.Value)
            return moves.Select(move => EndsChange(tour, move));

        // Summing the inside of each segment reads two distances per connection. Once the segments together are longer
        // than the tour, preparing running sums over the whole tour reads less.
        return moves.Sum(static move => (long)move.End - move.Start) > tour.Count && TryGetReversalChanges(tour, out var reversalChanges)
            ? moves.Select(move => EndsChange(tour, move) + reversalChanges[move.End] - reversalChanges[move.Start])
            : moves.Select(move => EndsChange(tour, move) + ReversedInsideChange(tour, move.Start, move.End));
    }

    public double GetChange(Permutation tour, SwapMove move)
    {
        // The connections that touch a swapped city, each named by the position it starts from. Neighboring cities
        // share a connection, which counts once.
        ReadOnlySpan<int> connections = [Previous(move.First), move.First, Previous(move.Second), move.Second];
        var change = 0.0;
        for (var i = 0; i < connections.Length; i++)
        {
            var from = connections[i];
            if (connections[..i].Contains(from))
                continue;

            var to = from == tour.Count - 1 ? 0 : from + 1;
            change += data.GetDistance(CityAfterSwap(from), CityAfterSwap(to)) - data.GetDistance(tour[from], tour[to]);
        }

        return change;

        int Previous(int position) => position == 0 ? tour.Count - 1 : position - 1;

        int CityAfterSwap(int position)
        {
            if (position == move.First)
                return tour[move.Second];
            return tour[position == move.Second ? move.First : position];
        }
    }

    public double GetChange(Permutation tour, TranslocationMove move)
    {
        var (start, end) = (tour[move.Start], tour[move.End]);
        var insideChange = move.Inverted && !isSymmetric.Value ? ReversedInsideChange(tour, move.Start, move.End) : 0.0;
        var segmentLength = move.End - move.Start + 1;
        var remainingCount = tour.Count - segmentLength;

        // Without a rest there is nowhere to move to, and the segment's ends are connected to each other.
        if (remainingCount == 0)
            return move.Inverted ? insideChange + data.GetDistance(start, end) - data.GetDistance(end, start) : 0.0;

        var (before, after) = (Remaining(move.Start - 1), Remaining(move.Start));
        var (newBefore, newAfter) = (Remaining(move.Destination - 1), Remaining(move.Destination));
        var (first, last) = move.Inverted ? (end, start) : (start, end);

        // A segment that stays in its gap never closes it, and the distance across the gap may be infinite.
        if (move.Start % remainingCount == move.Destination % remainingCount)
            return insideChange + data.GetDistance(before, first) + data.GetDistance(last, after)
                - data.GetDistance(before, start) - data.GetDistance(end, after);

        // Close the gap that the segment leaves, then open the place where it goes.
        return insideChange
            + data.GetDistance(before, after) - data.GetDistance(before, start) - data.GetDistance(end, after)
            + data.GetDistance(newBefore, first) + data.GetDistance(last, newAfter) - data.GetDistance(newBefore, newAfter);

        // The city at a position of the round trip without the segment, where the first city follows the last.
        int Remaining(int position)
        {
            var index = (position + remainingCount) % remainingCount;
            return tour[index < move.Start ? index : index + segmentLength];
        }
    }

    // The change of the two connections that join the segment to the rest of the tour.
    private double EndsChange(Permutation tour, InversionMove move)
    {
        var (start, end) = (tour[move.Start], tour[move.End]);

        // Without a rest, the segment's ends are connected to each other, and only the direction changes.
        if (move.Start == 0 && move.End == tour.Count - 1)
            return data.GetDistance(start, end) - data.GetDistance(end, start);

        var before = tour[move.Start == 0 ? tour.Count - 1 : move.Start - 1];
        var after = tour[move.End == tour.Count - 1 ? 0 : move.End + 1];
        return data.GetDistance(before, end) + data.GetDistance(start, after)
            - data.GetDistance(before, start) - data.GetDistance(end, after);
    }

    // Entry i is the change from taking the connections among the positions 0 to i in the other direction. Returns false when
    // a connection is far too long in that direction, such as a forbidden one with an infinite distance: it would stay in
    // the sums of all segments behind it.
    private bool TryGetReversalChanges(Permutation tour, out double[] changes)
    {
        changes = new double[tour.Count];
        var (length, largest) = (0.0, 0.0);
        for (var i = 1; i < changes.Length; i++)
        {
            var distance = data.GetDistance(tour[i - 1], tour[i]);
            changes[i] = changes[i - 1] + data.GetDistance(tour[i], tour[i - 1]) - distance;
            length += Math.Abs(distance);
            largest = Math.Max(largest, Math.Abs(changes[i]));
        }

        return largest <= LargestRunningSum * length;
    }

    // The change from taking the connections among the positions start to end in the other direction.
    private double ReversedInsideChange(Permutation tour, int start, int end)
    {
        var change = 0.0;
        for (var i = start; i < end; i++)
            change += data.GetDistance(tour[i + 1], tour[i]) - data.GetDistance(tour[i], tour[i + 1]);
        return change;
    }

    // Every distance measure over coordinates is symmetric. Data of another type may change during a run, so it counts as
    // asymmetric, which is right for symmetric distances too.
    private static bool IsSymmetric(ITravelingSalesmanProblemData data)
    {
        if (data.GetType() == typeof(TravelingSalesmanCoordinatesData))
            return true;
        if (data is not TravelingSalesmanDistanceMatrixProblemData)
            return false;

        for (var from = 0; from < data.NumberOfCities; from++)
        {
            for (var to = from + 1; to < data.NumberOfCities; to++)
            {
#pragma warning disable S1244 // Any difference between the directions counts.
                if (!data.GetDistance(from, to).Equals(data.GetDistance(to, from)))
#pragma warning restore S1244
                    return false;
            }
        }

        return true;
    }
}
