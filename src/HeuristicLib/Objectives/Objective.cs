using System.Diagnostics.CodeAnalysis;
using HEAL.HeuristicLib.Numerics;

namespace HEAL.HeuristicLib;

public sealed class ObjectiveDirections
{
    public ImmutableArray<ObjectiveDirection> Directions { get; }

    /// <summary>Orders any two objective vectors, or is null when the objective defines no total order.</summary>
    /// <remarks>
    /// Several objectives have no total order unless a weighting or a priority supplies one. Ranking code takes the
    /// comparer through <see cref="GetRequiredTotalOrder"/>, which reports a missing order; code that compares two vectors
    /// falls back to dominance.
    /// </remarks>
    public IComparer<ObjectiveVector>? TotalOrderComparer { get; }

    /// <summary>Whether the objective defines a total order, which <see cref="TotalOrderComparer"/> then holds.</summary>
    [MemberNotNullWhen(true, nameof(TotalOrderComparer))]
    public bool HasTotalOrder => TotalOrderComparer is not null;

    /// <summary>Gets <see cref="TotalOrderComparer"/>, for code that ranks objective vectors and cannot do without a total order.</summary>
    /// <exception cref="InvalidOperationException">The objective defines no total order, so <see cref="HasTotalOrder"/> is false.</exception>
    public IComparer<ObjectiveVector> GetRequiredTotalOrder()
    {
        return TotalOrderComparer ?? throw new InvalidOperationException(
            "This operation ranks objective vectors by a total order, which the objective does not define. Use an objective with one, such as a weighted sum, or supply a comparer where the operation takes one.");
    }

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
    extension(IEnumerable<ObjectiveVector> values)
    {
        public ObjectiveVector Best(ObjectiveDirections o)
        {
            var comparer = o.GetRequiredTotalOrder();
            if (values is IReadOnlyList<ObjectiveVector> list)
            {
                if (list.Count == 0)
                    throw new InvalidOperationException("Sequence contains no elements.");

                var best = list[0];
                for (var i = 1; i < list.Count; i++)
                {
                    var current = list[i];
                    if (comparer.Compare(current, best) < 0)
                        best = current;
                }

                return best;
            }

            return values.Min(comparer) ?? throw new InvalidOperationException("Sequence contains no elements.");
        }

        public ObjectiveVector Worst(ObjectiveDirections o)
        {
            var comparer = o.GetRequiredTotalOrder();
            if (values is IReadOnlyList<ObjectiveVector> list)
            {
                if (list.Count == 0)
                    throw new InvalidOperationException("Sequence contains no elements.");

                var worst = list[0];
                for (var i = 1; i < list.Count; i++)
                {
                    var current = list[i];
                    if (comparer.Compare(current, worst) > 0)
                        worst = current;
                }

                return worst;
            }

            return values.Max(comparer) ?? throw new InvalidOperationException("Sequence contains no elements.");
        }

        public ObjectiveVector Median(ObjectiveDirections o)
        {
            var arr = values.ToArray();
            if (arr.Length == 0)
                throw new InvalidOperationException("Sequence contains no elements.");

            return arr.Order(o.GetRequiredTotalOrder()).ElementAt(arr.Length / 2);
        }

        public ObjectiveVector Mean()
        {
            if (values is IReadOnlyList<ObjectiveVector> list)
                return MeanList(list);

            var arr = values.ToArray();
            return MeanList(arr);
        }
    }

    private static ObjectiveVector MeanList(IReadOnlyList<ObjectiveVector> list)
    {
        var count = list.Count;
        if (count == 0)
            throw new InvalidOperationException("Sequence contains no elements.");

        var dimension = 0;
        for (var i = 0; i < count; i++)
        {
            var c = list[i].Count;
            if (c > dimension)
                dimension = c;
        }

        if (dimension == 1)
        {
            var sum = 0.0;
            for (var i = 0; i < count; i++)
                sum += list[i][0];
            var mean = sum / count;
            if (double.IsFinite(mean))
                return ObjectiveVector.FromScalar(mean);

            var overflow = new double[count];
            for (var i = 0; i < count; i++)
                overflow[i] = list[i][0];
            return ObjectiveVector.FromScalar(DescriptiveStatistics.MeanAfterOverflow(overflow));
        }

        var result = new double[dimension];
        for (var d = 0; d < dimension; d++)
        {
            var sum = 0.0;
            for (var i = 0; i < count; i++)
                sum += list[i][d];
            var mean = sum / count;
            if (double.IsFinite(mean))
            {
                result[d] = mean;
            }
            else
            {
                var overflow = new double[count];
                for (var i = 0; i < count; i++)
                    overflow[i] = list[i][d];
                result[d] = DescriptiveStatistics.MeanAfterOverflow(overflow);
            }
        }

        return ObjectiveVector.FromOwnedArray(result);
    }
}
