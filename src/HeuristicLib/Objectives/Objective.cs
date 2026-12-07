using System.Diagnostics.CodeAnalysis;

namespace HEAL.HeuristicLib.Objectives;

public sealed class ObjectiveDirections
{
    public ImmutableArray<ObjectiveDirection> Directions { get; }

    /// <summary>Orders any two objective vectors, or is null when the objective defines no total order.</summary>
    /// <remarks>
    /// Several objectives have no total order unless a weighting or a priority supplies one. Ranking code takes the
    /// comparer through <see cref="ObjectiveExtensions.RequireTotalOrder(ObjectiveDirections, IComparer{ObjectiveVector}?)"/>,
    /// which reports a missing order; code that compares two vectors falls back to dominance.
    /// </remarks>
    public IComparer<ObjectiveVector>? TotalOrderComparer { get; }

    /// <summary>Whether the objective defines a total order, which <see cref="TotalOrderComparer"/> then holds.</summary>
    [MemberNotNullWhen(true, nameof(TotalOrderComparer))]
    public bool HasTotalOrder => TotalOrderComparer is not null;

    public ObjectiveVector Worst { get; }
    public ObjectiveVector Best { get; }

    public ObjectiveDirections(IReadOnlyList<ObjectiveDirection> directions, IComparer<ObjectiveVector>? totalOrderComparer)
    {
        if (directions.Count == 0)
            throw new ArgumentException("Direction vector must not be empty");

        Directions = directions.ToImmutableArray();
        TotalOrderComparer = totalOrderComparer;
        Worst = new ObjectiveVector(Directions.Select(d => d == ObjectiveDirection.Minimize ? double.PositiveInfinity : double.NegativeInfinity));
        Best = new ObjectiveVector(Directions.Select(d => d == ObjectiveDirection.Maximize ? double.PositiveInfinity : double.NegativeInfinity));
    }

    public override string ToString() => $"[{string.Join(", ", Directions.Select(d => d.ToString()))}]";
}

public static class ObjectiveExtensions
{
    extension(ObjectiveDirections objective)
    {
        /// <summary>Uses an explicit objective comparer, or requires a total order from the objective.</summary>
        /// <exception cref="InvalidOperationException">No comparer is supplied, and the objective defines no total order.</exception>
        public IComparer<ObjectiveVector> RequireTotalOrder(IComparer<ObjectiveVector>? objectiveComparer = null)
        {
            return objectiveComparer ?? objective.TotalOrderComparer ?? throw new InvalidOperationException(
                "This operation ranks objective vectors by a total order, which the objective does not define. Use an objective with one, such as a weighted sum, or supply a comparer where the operation takes one.");
        }
    }

    extension(IEnumerable<ObjectiveVector> values)
    {
        public ObjectiveVector Best(ObjectiveDirections o)
        {
            return values.Min(o.RequireTotalOrder()) ?? throw new InvalidOperationException("Sequence contains no elements.");
        }

        public ObjectiveVector Worst(ObjectiveDirections o)
        {
            return values.Max(o.RequireTotalOrder()) ?? throw new InvalidOperationException("Sequence contains no elements.");
        }

        public ObjectiveVector Median(ObjectiveDirections o)
        {
            var arr = values.ToArray();
            if (arr.Length == 0)
                throw new InvalidOperationException("Sequence contains no elements.");

            return arr.Order(o.RequireTotalOrder()).ElementAt(arr.Length / 2);
        }

        public ObjectiveVector Mean()
        {
            var arr = values.ToArray();
            if (arr.Length == 0)
                throw new InvalidOperationException("Sequence contains no elements.");

            var dimension = arr.Max(v => v.Count);
            return new ObjectiveVector(Enumerable.Range(0, dimension).Select(i => arr.Average(v => v[i])));
        }
    }
}
