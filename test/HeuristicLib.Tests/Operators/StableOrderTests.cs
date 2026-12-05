namespace HEAL.HeuristicLib.Tests.Operators;

public class StableOrderTests
{
    // Keys 1, 0, 1, 0: ascending order is q, s, p, r and descending order is p, r, q, s, ties in input order.
    private static readonly (string Name, int Key)[] Items = [("p", 1), ("q", 0), ("r", 1), ("s", 0)];

    // count: empty for count <= 0; the first count items for 0 < count < length; all items for count >= length.
    // A count of one takes the single-item scan, larger counts take the sort.
    public static TheoryData<int, bool, string[]> Counts => new()
    {
        { -1, false, [] },
        { 0, false, [] },
        { 1, false, ["q"] },
        { 2, false, ["q", "s"] },
        { 3, false, ["q", "s", "p"] },
        { 4, false, ["q", "s", "p", "r"] },
        { 5, false, ["q", "s", "p", "r"] },
        { 1, true, ["p"] },
        { 2, true, ["p", "r"] },
        { 4, true, ["p", "r", "q", "s"] },
    };

    [Theory]
    [MemberData(nameof(Counts))]
    public void Take_KeepsTiedItemsInInputOrder(int count, bool descending, string[] expected)
    {
        var taken = StableOrder.Take(Items, static item => item.Key, Comparer<int>.Default, count, descending);

        taken.Select(item => item.Name).ShouldBe(expected);
    }

    [Theory]
    [MemberData(nameof(Counts))]
    public void TakeIndices_ReturnsThePositionsOfTake(int count, bool descending, string[] expected)
    {
        var indices = StableOrder.TakeIndices(Items, static item => item.Key, Comparer<int>.Default, count, descending);

        indices.Select(index => Items[index].Name).ShouldBe(expected);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void Take_FromNoItems_IsEmpty(int count)
    {
        StableOrder.Take(Array.Empty<int>(), static item => item, Comparer<int>.Default, count).ShouldBeEmpty();
        StableOrder.TakeIndices(Array.Empty<int>(), static item => item, Comparer<int>.Default, count).ShouldBeEmpty();
    }
}
