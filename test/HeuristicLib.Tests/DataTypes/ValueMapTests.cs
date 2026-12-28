namespace HEAL.HeuristicLib.Tests.DataTypes;

public sealed class ValueMapTests
{
    private sealed record Element(int Value);

    // Empty, singleton and two-entry maps compare by keys and values.
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void EqualityOperators_AgreeWithEqualsForIndependentMaps(int count)
    {
        ValueMap<string, int> value = [.. Enumerable.Range(0, count).Select(i => ($"k{i}", i))];
        ValueMap<string, int> copy = [.. Enumerable.Range(0, count).Select(i => ($"k{i}", i))];
        var larger = value.SetItem("extra", 0);

        value.Equals(copy).ShouldBeTrue();
        value.Equals((object)copy).ShouldBeTrue();
        (value == copy).ShouldBeTrue();
        (value != copy).ShouldBeFalse();
        value.GetHashCode().ShouldBe(copy.GetHashCode());

        value.Equals(larger).ShouldBeFalse();
        larger.Equals(value).ShouldBeFalse();
        (value == larger).ShouldBeFalse();
        (value != larger).ShouldBeTrue();
    }

    [Fact]
    public void Equals_IgnoresInsertionOrder()
    {
        ValueMap<string, int> left = [("a", 1), ("b", 2)];
        ValueMap<string, int> right = [("b", 2), ("a", 1)];

        (left == right).ShouldBeTrue();
        left.GetHashCode().ShouldBe(right.GetHashCode());
    }

    [Fact]
    public void Equals_DistinguishesKeysAndValues()
    {
        ValueMap<string, int> map = [("a", 1), ("b", 2)];

        (map == ValueMap.Create(("a", 1), ("b", 3))).ShouldBeFalse();
        (map == ValueMap.Create(("a", 1), ("c", 2))).ShouldBeFalse();
        (map == ValueMap.Create(("a", 2), ("b", 1))).ShouldBeFalse();
    }

    // Keeping an equal value requires a comparison, which can overflow the stack for a deeply nested configuration draft.
    [Fact]
    public void SetItem_StoresTheNewValueEvenWhenItEqualsTheOldOne()
    {
        var replacement = new Element(1);
        ValueMap<string, Element> map = [("a", new Element(1))];

        map.SetItem("a", replacement)["a"].ShouldBeSameAs(replacement);
    }

    [Fact]
    public void HashCode_DependsOnKeysAndValues()
    {
        // Individual pairs may collide. Changing a key or a value should affect some hashes.
        var values = Enumerable.Range(1, 8);
        values.Any(i => ValueMap.Create(("a", i)).GetHashCode() != ValueMap.Create(("a", i + 1)).GetHashCode())
            .ShouldBeTrue();
        values.Any(i => ValueMap.Create(($"k{i}", 0)).GetHashCode() != ValueMap.Create(($"k{i + 1}", 0)).GetHashCode())
            .ShouldBeTrue();
    }

    [Fact]
    public void Equals_UsesValueEqualityRatherThanReferences()
    {
        ValueMap<string, Element> left = [("a", new Element(1))];
        ValueMap<string, Element> right = [("a", new Element(1))];

        (left == right).ShouldBeTrue();
        left.GetHashCode().ShouldBe(right.GetHashCode());
    }

    [Fact]
    public void Equals_WithNullValues_ComparesThem()
    {
        ValueMap<string, string?> left = [("a", null)];
        ValueMap<string, string?> right = [("a", null)];

        (left == right).ShouldBeTrue();
        left.GetHashCode().ShouldBe(right.GetHashCode());
        (left == ValueMap.Create<string, string?>(("a", ""))).ShouldBeFalse();
    }

    [Fact]
    public void NestedValueMaps_CompareStructurally()
    {
        ValueMap<string, ValueMap<string, int>> left = [("outer", [("x", 1), ("y", 2)])];
        ValueMap<string, ValueMap<string, int>> right = [("outer", [("y", 2), ("x", 1)])];

        (left == right).ShouldBeTrue();
        left.GetHashCode().ShouldBe(right.GetHashCode());
        (left == ValueMap.Create(("outer", ValueMap.Create(("x", 1))))).ShouldBeFalse();
    }

    [Fact]
    public void Equals_WithDifferentType_IsNotEqual()
    {
        ValueMap.Create(("a", 1)).Equals("not a value map").ShouldBeFalse();
    }

    [Fact]
    public void Default_EqualsExplicitlyConstructedEmptyMap()
    {
        ValueMap<string, int> value = default;
        ValueMap<string, int> empty = [];

        value.Count.ShouldBe(0);
        value.IsEmpty.ShouldBeTrue();
        (value == ValueMap<string, int>.Empty).ShouldBeTrue();
        value.SetItem("a", 1).IsEmpty.ShouldBeFalse();
        value.ShouldBeEmpty();
        (value == empty).ShouldBeTrue();
        value.GetHashCode().ShouldBe(empty.GetHashCode());
    }

    [Fact]
    public void Lookup_FindsPresentKeysOnly()
    {
        ValueMap<string, int> map = [("a", 1)];

        map["a"].ShouldBe(1);
        map.ContainsKey("a").ShouldBeTrue();
        map.TryGetValue("a", out var value).ShouldBeTrue();
        value.ShouldBe(1);

        map.ContainsKey("b").ShouldBeFalse();
        map.TryGetValue("b", out _).ShouldBeFalse();
        Should.Throw<KeyNotFoundException>(() => map["b"]);
        Should.Throw<KeyNotFoundException>(() => default(ValueMap<string, int>)["a"]);
    }

    [Fact]
    public void Create_RejectsDuplicateKeys()
    {
        // A repeated entry with an equal value is still a duplicate.
        Should.Throw<ArgumentException>(() => ValueMap.Create(("a", 1), ("a", 2)));
        Should.Throw<ArgumentException>(() => ValueMap.Create(("a", 1), ("a", 1)));
    }

    [Fact]
    public void Create_SnapshotsTheEntries()
    {
        var entries = new[] { ("a", 1) };

        var map = ValueMap.Create(entries);
        entries[0] = ("a", 2);

        map["a"].ShouldBe(1);
    }

    [Fact]
    public void SetItem_AddsOrReplacesWithoutChangingTheOriginal()
    {
        ValueMap<string, int> original = [("a", 1)];

        (original.SetItem("b", 2) == ValueMap.Create(("a", 1), ("b", 2))).ShouldBeTrue();
        (original.SetItem("a", 3) == ValueMap.Create(("a", 3))).ShouldBeTrue();
        (original == ValueMap.Create(("a", 1))).ShouldBeTrue();
    }

    [Fact]
    public void Remove_RemovesTheKeyWithoutChangingTheOriginal()
    {
        ValueMap<string, int> original = [("a", 1), ("b", 2)];

        (original.Remove("a") == ValueMap.Create(("b", 2))).ShouldBeTrue();
        (original.Remove("missing") == original).ShouldBeTrue();
        (original == ValueMap.Create(("a", 1), ("b", 2))).ShouldBeTrue();
    }

    [Fact]
    public void Enumeration_YieldsEveryEntryWithDeconstruction()
    {
        ValueMap<string, int> map = [("a", 1), ("b", 2)];

        var collected = new List<string>();
        foreach (var (key, value) in map)
        {
            collected.Add($"{key}={value}");
        }

        collected.ShouldBe(["a=1", "b=2"], ignoreOrder: true);
    }

    [Fact]
    public void CollectionExpression_Spreads()
    {
        ValueMap<string, int> map = [("a", 1)];
        ValueMap<string, int> extended = [.. map, ("b", 2)];

        (extended == ValueMap.Create(("a", 1), ("b", 2))).ShouldBeTrue();
    }
}
