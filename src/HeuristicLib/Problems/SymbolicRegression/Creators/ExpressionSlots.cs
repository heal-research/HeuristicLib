using System.Buffers;
using System.Runtime.InteropServices;

namespace HEAL.HeuristicLib.SymbolicRegression;

/// <summary>The positions of a formula that a creator fills in any order. It checks nothing and is fast.</summary>
internal sealed class ExpressionSlots : IDisposable
{
    private Slot[] slots;
    private int count;

    internal ExpressionSlots(int initialCapacity)
    {
        slots = ArrayPool<Slot>.Shared.Rent(Math.Max(initialCapacity, 1));
        slots[0] = default;
        count = 1;
    }

    public Position Root => new(this, 0);

    internal int ExpandRange(Position position, Symbol symbol, out int childCount)
    {
        ValidateOwner(position);
        var index = position.Index;
        ref var slot = ref slots[index];
        if (!slot.IsPending)
            throw new InvalidOperationException("A completed expression position cannot be expanded.");
        if (symbol.Arity == 0)
            throw new ArgumentException("A terminal symbol cannot expand an expression position.", nameof(symbol));

        childCount = symbol.Arity;
        var firstChild = count;
        EnsureCapacity(firstChild + childCount);
        slots.AsSpan(firstChild, childCount).Clear();
        count = firstChild + childCount;

        ref var updatedSlot = ref slots[index];
        updatedSlot.Symbol = symbol;
        updatedSlot.FirstChild = firstChild;
        updatedSlot.ChildCount = childCount;
        return firstChild;
    }

    public void CompleteWithTerminal(Position position, ExpressionNode terminal)
    {
        ValidateOwner(position);
        ref var slot = ref slots[position.Index];
        if (!slot.IsPending)
            throw new InvalidOperationException("An expression position can be completed only once.");
        if (terminal.Arity != 0)
            throw new ArgumentException("Only a terminal node can complete an expression position.", nameof(terminal));

        slot.Terminal = terminal;
    }

    internal void CompleteWithTerminal(int index, ExpressionNode terminal)
    {
        CompleteWithTerminal(new Position(this, index), terminal);
    }

    /// <param name="random">Draws the data of the functions.</param>
    /// <param name="source">The expression whose values named parameters reuse, or <see langword="null"/> to start them as declared.</param>
    public ExpressionTree Build(IRandomNumberGenerator random, ExpressionTree? source) => ExpressionTree.FromNode(Build(0, random), random, source);

    public void Dispose()
    {
        if (count == 0)
            return;

        var buffer = slots;
        var used = count;
        slots = [];
        count = 0;
        Array.Clear(buffer, 0, used);
        ArrayPool<Slot>.Shared.Return(buffer);
    }

    private ExpressionNode Build(int index, IRandomNumberGenerator random)
    {
        var slot = slots[index];
        if (slot.Terminal is not null)
            return slot.Terminal;
        if (slot.Symbol is null)
            throw new InvalidOperationException("The expression tree contains an unfilled position.");

        var childCount = slot.ChildCount;
        var firstChild = slot.FirstChild;
        var children = new ExpressionNode[childCount];
        for (var i = 0; i < childCount; i++)
            children[i] = Build(firstChild + i, random);

        return slot.Symbol.CreateNode(random, ImmutableCollectionsMarshal.AsImmutableArray(children));
    }

    private void EnsureCapacity(int required)
    {
        if (required <= slots.Length)
            return;

        var next = ArrayPool<Slot>.Shared.Rent(Math.Max(required, checked(slots.Length * 2)));
        slots.AsSpan(0, count).CopyTo(next);
        Array.Clear(slots, 0, count);
        ArrayPool<Slot>.Shared.Return(slots);
        slots = next;
    }

    private void ValidateOwner(Position position)
    {
        if (!ReferenceEquals(position.Owner, this) || (uint)position.Index >= (uint)count)
            throw new ArgumentException("The expression position belongs to another builder.", nameof(position));
    }

    private struct Slot
    {
        internal Symbol? Symbol;
        internal ExpressionNode? Terminal;
        internal int FirstChild;
        internal int ChildCount;

        internal readonly bool IsPending => Symbol is null && Terminal is null;
    }

    internal readonly struct Position
    {
        internal Position(ExpressionSlots owner, int index)
        {
            Owner = owner;
            Index = index;
        }

        internal ExpressionSlots Owner { get; }
        internal int Index { get; }
    }
}
