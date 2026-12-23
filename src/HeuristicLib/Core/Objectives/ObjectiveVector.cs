using System.Collections;
using System.Globalization;
using System.Runtime.CompilerServices;

namespace HEAL.HeuristicLib;

[CollectionBuilder(typeof(ObjectiveVector), nameof(Create))]
public sealed class ObjectiveVector : IReadOnlyList<double>, IEquatable<ObjectiveVector>
{
    private readonly double[] values;

    public ObjectiveVector(params IEnumerable<double> values)
    {
        this.values = values.ToArray();
    }

    public ObjectiveVector(params ReadOnlySpan<double> values)
    {
        this.values = values.ToArray();
    }

    public static ObjectiveVector Create(ReadOnlySpan<double> values) => new(values);

    public bool IsSingleObjective => Count == 1;
    public ObjectiveValue? SingleObjectiveValue => Count == 1 ? new ObjectiveValue(values[0]) : null;

    public IEnumerator<double> GetEnumerator() => ((IEnumerable<double>)values).GetEnumerator();
    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    public int Count => values.Length;
    public double this[int index] => values[index];

    public static implicit operator ObjectiveVector(double[] values) => new(values);
    public static implicit operator ObjectiveVector(double value) => new(value);

    public bool Equals(ObjectiveVector? other)
    {
        return other is not null && (ReferenceEquals(this, other) || values.AsSpan().SequenceEqual(other.values));
    }

    public override bool Equals(object? obj) => Equals(obj as ObjectiveVector);
    public override int GetHashCode() => values.Aggregate(0, HashCode.Combine);

    /// <summary>
    /// Determines the Pareto relation of this vector to <paramref name="other"/> under the given objective directions.
    /// </summary>
    public DominanceRelation CompareTo(ObjectiveVector other, ObjectiveDirections objective)
    {
        if (Count != other.Count)
        {
            throw new ArgumentException("Objective values must have the same length");
        }

        if (Count != objective.Directions.Length)
        {
            throw new ArgumentException("An objective vector must have one value for each direction of the problem's objective.");
        }

        // Skips the loop, which would reach the same result. Must stay below the argument checks.
        if (ReferenceEquals(this, other))
        {
            return DominanceRelation.Equal;
        }

        var thisNotWorse = true;
        var otherNotWorse = true;
        for (var i = 0; i < Count; i++)
        {
            var comparison = ObjectiveValue.Compare(this[i], other[i], objective.Directions[i]);
            if (comparison < 0)
            {
                otherNotWorse = false;
            }
            else if (comparison > 0)
            {
                thisNotWorse = false;
            }
        }

        return (thisNotWorse, otherNotWorse) switch
        {
            (true, true) => DominanceRelation.Equal,
            (true, false) => DominanceRelation.Dominates,
            (false, true) => DominanceRelation.IsDominatedBy,
            _ => DominanceRelation.Incomparable
        };
    }

    public bool Dominates(ObjectiveVector other, ObjectiveDirections objective) =>
        CompareTo(other, objective) == DominanceRelation.Dominates;

    public bool IsDominatedBy(ObjectiveVector other, ObjectiveDirections objective) =>
        CompareTo(other, objective) == DominanceRelation.IsDominatedBy;

    public bool IsEqualTo(ObjectiveVector other, ObjectiveDirections objective) =>
        CompareTo(other, objective) == DominanceRelation.Equal;

    public bool IsIncomparableTo(ObjectiveVector other, ObjectiveDirections objective) =>
        CompareTo(other, objective) == DominanceRelation.Incomparable;

    /// <summary>
    /// Determines whether this vector is strictly better than <paramref name="other"/> by the total order of
    /// <paramref name="objective"/>, or whether it dominates <paramref name="other"/> when there is no total order.
    /// </summary>
    /// <remarks>
    /// Without a total order, two vectors that do not dominate each other are neither better nor worse. That does not make
    /// them interchangeable: a third vector can be better than one of them and not better than the other.
    /// </remarks>
    public bool IsBetterThan(ObjectiveVector other, ObjectiveDirections objective)
    {
        return objective.HasTotalOrder
            ? objective.TotalOrderComparer.Compare(this, other) < 0
            : Dominates(other, objective);
    }

    public override string ToString() =>
        $"[{string.Join(", ", values.Select(v => v.ToString(CultureInfo.InvariantCulture)))}]";

    /// <exception cref="ArgumentException">The vectors have different lengths.</exception>
    public ObjectiveVector Add(ObjectiveVector apply)
    {
        if (Count != apply.Count)
            throw new ArgumentException("Objective vectors must have the same length.", nameof(apply));

        return this.Zip(apply, (a, b) => a + b).ToArray();
    }
}
