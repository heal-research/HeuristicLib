namespace HEAL.HeuristicLib.Tests.Operators;

public class StableOrderTests
{
    private const int ItemCount = 20;
    private const int KeyCount = 3;

    // Item i has key i % 3, so every key is shared by six or seven items spread over the input.
    private static readonly int[] Items = Enumerable.Range(0, ItemCount).ToArray();

    // count: empty for count <= 0; the first count positions for 0 < count < 20; all positions for count >= 20.
    // A count of one takes the single-item scan, larger counts the partial sort. Seven ends inside the second key group.
    public static TheoryData<int, bool> Counts => new()
    {
        { -1, false },
        { 0, false },
        { 1, false },
        { 2, false },
        { 7, false },
        { 19, false },
        { 20, false },
        { 21, false },
        { 1, true },
        { 2, true },
        { 7, true },
        { 20, true },
    };

    [Theory]
    [MemberData(nameof(Counts))]
    public void Take_KeepsEqualKeysInInputOrder(int count, bool descending)
    {
        var taken = StableOrder.Take(Items, static item => item % KeyCount, Comparer<int>.Default, count, descending);

        taken.ShouldBe(Expected(count, descending));
    }

    [Theory]
    [MemberData(nameof(Counts))]
    public void TakeIndices_ReturnsThePositionsOfTake(int count, bool descending)
    {
        var indices = StableOrder.TakeIndices(Items, static item => item % KeyCount, Comparer<int>.Default, count, descending);

        indices.ShouldBe(Expected(count, descending));
    }

    // length: 0 gives nothing; 1 gives its item for any positive count; 2 keeps equal keys in order and swaps others.
    [Theory]
    [InlineData(new int[0], 1, new int[0])]
    [InlineData(new[] { 5 }, 1, new[] { 0 })]
    [InlineData(new[] { 5 }, 2, new[] { 0 })]
    [InlineData(new[] { 5, 5 }, 2, new[] { 0, 1 })]
    [InlineData(new[] { 6, 5 }, 1, new[] { 1 })]
    [InlineData(new[] { 6, 5 }, 2, new[] { 1, 0 })]
    public void TakeIndices_OfShortInputs(int[] keys, int count, int[] expected)
    {
        StableOrder.TakeIndices(keys, static key => key, Comparer<int>.Default, count).ShouldBe(expected);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void Take_LetsComparerExceptionsThroughUnchanged(int count)
    {
        Should.Throw<NotSupportedException>(() => StableOrder.Take(new[] { 3, 1, 2 }, static key => key, ThrowingComparer.Instance, count));
    }

    // Keys in ascending order, or descending order when descending; each key group in ascending position.
    private static int[] Expected(int count, bool descending)
    {
        var keys = Enumerable.Range(0, KeyCount);
        return (descending ? keys.Reverse() : keys)
            .SelectMany(key => Items.Where(item => item % KeyCount == key))
            .Take(count)
            .ToArray();
    }

    private sealed class ThrowingComparer : IComparer<int>
    {
        public static readonly ThrowingComparer Instance = new();

        public int Compare(int x, int y)
        {
            throw new NotSupportedException();
        }
    }
}
