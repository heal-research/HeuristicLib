using System.Numerics;

namespace HEAL.HeuristicLib.Numerics;

/// <summary>
/// A 1-based Fenwick tree initialized with ones on <c>[0, count)</c> for selecting and removing the k-th remaining index
/// in O(log n) time.
/// </summary>
internal readonly ref struct FenwickTree
{
    private readonly Span<int> tree;
    private readonly int count;
    private readonly int maxStep;

    internal FenwickTree(Span<int> buffer, int count)
    {
        tree = buffer;
        this.count = count;
        maxStep = count > 0 ? 1 << BitOperations.Log2((uint)count) : 0;
        tree[0] = 0;
        for (var i = 1; i <= count; i++)
            tree[i] = i & -i;
    }

    /// <summary>Finds the 0-based index of the <paramref name="rank"/>-th remaining element and removes it.</summary>
    internal int SelectAndRemove(int rank)
    {
        var pos = 0;
        var sum = 0;
        for (var step = maxStep; step > 0; step >>= 1)
        {
            var next = pos + step;
            if (next <= count && sum + tree[next] <= rank)
            {
                pos = next;
                sum += tree[next];
            }
        }

        for (var idx = pos + 1; idx <= count; idx += idx & -idx)
            tree[idx]--;

        return pos;
    }
}
