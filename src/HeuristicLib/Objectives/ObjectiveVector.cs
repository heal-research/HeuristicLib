using System.Collections;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace HEAL.HeuristicLib;

[CollectionBuilder(typeof(ObjectiveVector), nameof(Create))]
public sealed class ObjectiveVector : IReadOnlyList<double>, IEquatable<ObjectiveVector>
{
    private readonly double singleValue;
    // Null represents the single-objective case stored inline in singleValue, avoiding a double[1] heap allocation.
    private readonly double[]? values;

    private ObjectiveVector(double value)
    {
        singleValue = value;
        values = null;
    }

    public ObjectiveVector(params IEnumerable<double> values)
    {
        if (values is ICollection<double> collection)
        {
            if (collection.Count == 1)
            {
                using var enumerator = collection.GetEnumerator();
                enumerator.MoveNext();
                singleValue = enumerator.Current;
                this.values = null;
                return;
            }

            if (collection.Count == 0)
            {
                this.values = [];
                return;
            }
        }

        var array = values.ToArray();
        if (array.Length == 1)
        {
            singleValue = array[0];
            this.values = null;
        }
        else
        {
            this.values = array;
        }
    }

    public ObjectiveVector(params ReadOnlySpan<double> values)
    {
        if (values.Length == 1)
        {
            singleValue = values[0];
            this.values = null;
        }
        else
        {
            this.values = values.Length == 0 ? [] : values.ToArray();
        }
    }

    private ObjectiveVector(double[] ownedValues)
    {
        if (ownedValues.Length == 1)
        {
            singleValue = ownedValues[0];
            values = null;
        }
        else
        {
            values = ownedValues;
        }
    }

    public static ObjectiveVector Create(ReadOnlySpan<double> values) => new(values);

    internal static ObjectiveVector FromScalar(double value) => new(value);

    internal static ObjectiveVector FromOwnedArray(double[] values) => new(values);

    internal ReadOnlySpan<double> AsSpan()
    {
        return values is null
            ? MemoryMarshal.CreateReadOnlySpan(ref Unsafe.AsRef(in singleValue), 1)
            : values;
    }

    public bool IsSingleObjective => values is null;
    public ObjectiveValue? SingleObjectiveValue => values is null ? new ObjectiveValue(singleValue) : null;

    public IEnumerator<double> GetEnumerator()
    {
        return values is null
            ? new SingleValueEnumerator(singleValue)
            : ((IEnumerable<double>)values).GetEnumerator();
    }

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    public int Count => values?.Length ?? 1;

    public double this[int index]
    {
        get
        {
            if (values is not null)
                return values[index];
            if (index == 0)
                return singleValue;
            return AsSpan()[index];
        }
    }

    public static implicit operator ObjectiveVector(double[] values) => new(values.AsSpan());
    public static implicit operator ObjectiveVector(double value) => new(value);

    public bool Equals(ObjectiveVector? other)
    {
        if (other is null)
            return false;
        if (ReferenceEquals(this, other))
            return true;
        if (values is null)
            return other.values is null && EqualityComparer<double>.Default.Equals(singleValue, other.singleValue);

        return other.values is not null && values.AsSpan().SequenceEqual(other.values);
    }

    public override bool Equals(object? obj) => Equals(obj as ObjectiveVector);

    public override int GetHashCode()
    {
        if (values is null)
            return HashCode.Combine(0, singleValue);

        var hash = 0;
        for (var i = 0; i < values.Length; i++)
            hash = HashCode.Combine(hash, values[i]);
        return hash;
    }

    /// <summary>
    /// Determines the Pareto relation of this vector to <paramref name="other"/> under the given objective directions.
    /// </summary>
    public DominanceRelation CompareTo(ObjectiveVector other, ObjectiveDirections objective)
    {
        var count = Count;
        if (count != other.Count)
        {
            throw new ArgumentException("Objective values must have the same length");
        }

        if (count != objective.Directions.Length)
        {
            throw new ArgumentException("An objective vector must have one value for each direction of the problem's objective.");
        }

        // Skips the loop, which would reach the same result. Must stay below the argument checks.
        if (ReferenceEquals(this, other))
        {
            return DominanceRelation.Equal;
        }

        return CompareToUnchecked(other, objective.Directions.AsSpan());
    }

    internal DominanceRelation CompareToUnchecked(ObjectiveVector other, ReadOnlySpan<ObjectiveDirection> directions)
    {
        if (ReferenceEquals(this, other))
            return DominanceRelation.Equal;

        if (values is null)
        {
            var comparison = ObjectiveValue.Compare(singleValue, other.singleValue, directions[0]);
            if (comparison < 0)
                return DominanceRelation.Dominates;
            return comparison > 0 ? DominanceRelation.IsDominatedBy : DominanceRelation.Equal;
        }

        var left = values;
        var right = other.values!;
        var thisNotWorse = true;
        var otherNotWorse = true;
        for (var i = 0; i < left.Length; i++)
        {
            var comparison = ObjectiveValue.Compare(left[i], right[i], directions[i]);
            if (comparison < 0)
            {
                otherNotWorse = false;
                if (!thisNotWorse)
                    return DominanceRelation.Incomparable;
            }
            else if (comparison > 0)
            {
                thisNotWorse = false;
                if (!otherNotWorse)
                    return DominanceRelation.Incomparable;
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

    public override string ToString()
    {
        if (values is null)
            return $"[{singleValue.ToString(CultureInfo.InvariantCulture)}]";

        return $"[{string.Join(", ", values.Select(v => v.ToString(CultureInfo.InvariantCulture)))}]";
    }

    /// <exception cref="ArgumentException">The vectors have different lengths.</exception>
    public ObjectiveVector Add(ObjectiveVector apply)
    {
        var count = Count;
        if (count != apply.Count)
            throw new ArgumentException("Objective vectors must have the same length.", nameof(apply));

        if (values is null)
            return new ObjectiveVector(singleValue + apply.singleValue);

        var left = values;
        var right = apply.values!;
        var sum = new double[left.Length];
        for (var i = 0; i < sum.Length; i++)
            sum[i] = left[i] + right[i];

        return new ObjectiveVector(sum);
    }

    private sealed class SingleValueEnumerator(double value) : IEnumerator<double>
    {
        private int state = -1;

        public double Current => value;
        object IEnumerator.Current => value;
        public bool MoveNext() => ++state == 0;
        public void Reset() => state = -1;
        public void Dispose() { }
    }
}
