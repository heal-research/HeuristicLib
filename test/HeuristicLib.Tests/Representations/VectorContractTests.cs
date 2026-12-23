using System.Runtime.InteropServices;
using CsCheck;
using HEAL.HeuristicLib.BoolVectors;
using HEAL.HeuristicLib.IntegerVectors;
using HEAL.HeuristicLib.Permutations;
using HEAL.HeuristicLib.RealVectors;
using HEAL.HeuristicLib.Representations;

namespace HEAL.HeuristicLib.Tests.Representations;

/// <summary>
/// The value contract every vector type inherits from <see cref="Vector{T}" />: element-wise equality consistent with
/// hashing and the operators, copying and owning construction, and element order. Each derived class supplies valid
/// element arrays for its type.
/// </summary>
public abstract class VectorContractTests<TVector, TElement>
    where TVector : Vector<TElement>, IEquatable<TVector>
{
    protected abstract Gen<TElement[]> Elements { get; }

    protected abstract TVector Create(TElement[] elements);

    protected abstract TVector Create(ImmutableArray<TElement> elements);

    protected abstract TVector FromOwnedArray(TElement[] elements);

    /// <summary>Returns valid elements that differ from <paramref name="elements" /> at <paramref name="index" />, or null when no such vector exists.</summary>
    protected abstract TElement[]? ChangedAt(TElement[] elements, int index);

    /// <summary>Returns valid elements one longer than <paramref name="elements" />, sharing its prefix.</summary>
    protected abstract TElement[] Extended(TElement[] elements);

    // Generic code cannot call the user-defined operators, so each vector type forwards them.
    protected abstract bool OperatorEquals(TVector? left, TVector? right);

    protected abstract bool OperatorNotEquals(TVector? left, TVector? right);

    private Gen<(TElement[] Elements, int Index)> ElementsWithIndex =>
        Elements.Where(elements => elements.Length > 0).SelectMany(elements => Gen.Int[0, elements.Length - 1].Select(index => (elements, index)));

    [Fact]
    public void Equality_IsConsistentWithHashCode()
    {
        Should.NotThrow(() => Elements.Select(elements => Create(elements)).Equality());
    }

    // Distinct vectors may share a hash code, so no single pair has to differ. A hash code that ignores the elements
    // would give every vector of one length the same value and degrade hash-based collections to linear lookups.
    [Fact]
    public void HashCode_DependsOnTheElements()
    {
        var anyDiffers = false;
        ElementsWithIndex.Sample(sample =>
        {
            var changed = ChangedAt(sample.Elements, sample.Index);
            if (changed is not null && Create(sample.Elements).GetHashCode() != Create(changed).GetHashCode())
                anyDiffers = true;
        });

        anyDiffers.ShouldBeTrue();
    }

    [Fact]
    public void Equality_DistinguishesEveryPositionAndTheLength()
    {
        ElementsWithIndex.Sample(sample =>
        {
            var vector = Create(sample.Elements);
            var changed = ChangedAt(sample.Elements, sample.Index);
            if (changed is not null)
                vector.Equals(Create(changed)).ShouldBeFalse();
            vector.Equals(Create(Extended(sample.Elements))).ShouldBeFalse();
            Create(Extended(sample.Elements)).Equals(vector).ShouldBeFalse();
        });
    }

    [Fact]
    public void Operators_AgreeWithEquals()
    {
        ElementsWithIndex.Sample(sample =>
        {
            var vector = Create(sample.Elements);
            var changed = ChangedAt(sample.Elements, sample.Index);
            var other = changed is not null ? Create(changed) : Create(Extended(sample.Elements));
            var copy = Create(sample.Elements);

            AssertOperators(vector, copy, expectedEqual: true);
            AssertOperators(vector, other, expectedEqual: false);
            AssertOperators(vector, null, expectedEqual: false);
            AssertOperators(null, vector, expectedEqual: false);
        });
        AssertOperators(null, null, expectedEqual: true);
    }

    [Fact]
    public void Create_CopiesAnArray_AndSharesAnImmutableOrOwnedArray()
    {
        ElementsWithIndex.Sample(sample =>
        {
            if (ChangedAt(sample.Elements, sample.Index) is not { } changed)
                return;
            var copiedSource = (TElement[])sample.Elements.Clone();
            var immutableSource = (TElement[])sample.Elements.Clone();
            var ownedSource = (TElement[])sample.Elements.Clone();
            var copied = Create(copiedSource);
            var immutable = Create(ImmutableCollectionsMarshal.AsImmutableArray(immutableSource));
            var owned = FromOwnedArray(ownedSource);

            changed.CopyTo(copiedSource, 0);
            changed.CopyTo(immutableSource, 0);
            changed.CopyTo(ownedSource, 0);

            copied.ShouldBe(Create(sample.Elements));
            immutable.ShouldBe(Create(changed));
            owned.ShouldBe(Create(changed));
        });
    }

    [Fact]
    public void Indexing_AndEnumeration_FollowElementOrder()
    {
        Elements.Sample(elements =>
        {
            var vector = Create(elements);

            vector.Count.ShouldBe(elements.Length);
            vector.ToArray().ShouldBe(elements);
            var enumerated = new List<TElement>();
            foreach (var element in vector)
                enumerated.Add(element);
            enumerated.ShouldBe(elements);
            ((IEnumerable<TElement>)vector).Select(static element => element).ShouldBe(elements);
            for (var index = 0; index < elements.Length; index++)
            {
                vector[index].ShouldBe(elements[index]);
                vector[^(index + 1)].ShouldBe(elements[^(index + 1)]);
            }
        });
    }

    private void AssertOperators(TVector? left, TVector? right, bool expectedEqual)
    {
        OperatorEquals(left, right).ShouldBe(expectedEqual);
        OperatorNotEquals(left, right).ShouldBe(!expectedEqual);
        if (left is not null)
            left.Equals(right).ShouldBe(expectedEqual);
    }
}

public sealed class RealVectorContractTests : VectorContractTests<RealVector, double>
{
    protected override Gen<double[]> Elements => Gen.Double.Special.Array[0, 6];

    protected override RealVector Create(double[] elements) => RealVector.Create(elements);

    protected override RealVector Create(ImmutableArray<double> elements) => RealVector.Create(elements);

    protected override RealVector FromOwnedArray(double[] elements) => RealVector.FromOwnedArray(elements);

    protected override double[] ChangedAt(double[] elements, int index) => With(elements, index, elements[index] is 1.0 ? 2.0 : 1.0);

    protected override double[] Extended(double[] elements) => [.. elements, 0.0];

    protected override bool OperatorEquals(RealVector? left, RealVector? right) => left == right;

    protected override bool OperatorNotEquals(RealVector? left, RealVector? right) => left != right;

    [Fact]
    public void EqualityOperators_TreatNaNAsEqualAndSignedZerosAsEqual()
    {
        (RealVector.Create(double.NaN) == RealVector.Create(double.NaN)).ShouldBeTrue();
        (RealVector.Create(-0.0) == RealVector.Create(0.0)).ShouldBeTrue();
        RealVector.Create(-0.0).GetHashCode().ShouldBe(RealVector.Create(0.0).GetHashCode());
    }

    internal static T[] With<T>(T[] elements, int index, T value)
    {
        var result = (T[])elements.Clone();
        result[index] = value;
        return result;
    }
}

public sealed class IntegerVectorContractTests : VectorContractTests<IntegerVector, int>
{
    protected override Gen<int[]> Elements => Gen.Int.Array[0, 6];

    protected override IntegerVector Create(int[] elements) => IntegerVector.Create(elements);

    protected override IntegerVector Create(ImmutableArray<int> elements) => IntegerVector.Create(elements);

    protected override IntegerVector FromOwnedArray(int[] elements) => IntegerVector.FromOwnedArray(elements);

    protected override int[] ChangedAt(int[] elements, int index) => RealVectorContractTests.With(elements, index, elements[index] == 1 ? 2 : 1);

    protected override int[] Extended(int[] elements) => [.. elements, 0];

    protected override bool OperatorEquals(IntegerVector? left, IntegerVector? right) => left == right;

    protected override bool OperatorNotEquals(IntegerVector? left, IntegerVector? right) => left != right;
}

public sealed class BoolVectorContractTests : VectorContractTests<BoolVector, bool>
{
    protected override Gen<bool[]> Elements => Gen.Bool.Array[0, 6];

    protected override BoolVector Create(bool[] elements) => BoolVector.Create(elements);

    protected override BoolVector Create(ImmutableArray<bool> elements) => BoolVector.Create(elements);

    protected override BoolVector FromOwnedArray(bool[] elements) => BoolVector.FromOwnedArray(elements);

    protected override bool[] ChangedAt(bool[] elements, int index) => RealVectorContractTests.With(elements, index, !elements[index]);

    protected override bool[] Extended(bool[] elements) => [.. elements, false];

    protected override bool OperatorEquals(BoolVector? left, BoolVector? right) => left == right;

    protected override bool OperatorNotEquals(BoolVector? left, BoolVector? right) => left != right;
}

public sealed class PermutationContractTests : VectorContractTests<Permutation, int>
{
    protected override Gen<int[]> Elements =>
        Gen.Int[0, 6].SelectMany(length => Gen.Shuffle(Enumerable.Range(0, length).ToList())).Select(elements => elements.ToArray());

    protected override Permutation Create(int[] elements) => Permutation.Create(elements);

    protected override Permutation Create(ImmutableArray<int> elements) => Permutation.Create(elements);

    protected override Permutation FromOwnedArray(int[] elements) => Permutation.FromOwnedArray(elements);

    // A permutation cannot change one position alone; swapping it with its neighbour is the smallest valid change.
    protected override int[]? ChangedAt(int[] elements, int index)
    {
        if (elements.Length < 2)
            return null;
        var other = (index + 1) % elements.Length;
        var result = (int[])elements.Clone();
        (result[index], result[other]) = (result[other], result[index]);
        return result;
    }

    protected override int[] Extended(int[] elements) => [.. elements, elements.Length];

    protected override bool OperatorEquals(Permutation? left, Permutation? right) => left == right;

    protected override bool OperatorNotEquals(Permutation? left, Permutation? right) => left != right;
}
