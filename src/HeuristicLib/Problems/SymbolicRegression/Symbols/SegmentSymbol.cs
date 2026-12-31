namespace HEAL.HeuristicLib.SymbolicRegression;

/// <summary>Takes some neighboring elements along the first dimension of an array.</summary>
internal sealed record SegmentSymbol() : Symbol<Range>("segment", arity: 1)
{
    public override bool SupportsLocalPerturbation => true;

    /// <summary>Rejects a segment that is empty in every array.</summary>
    protected override bool AllowsValue(Range value)
    {
        var (start, end) = (value.Start, value.End);
        if (start.IsFromEnd != end.IsFromEnd)
            return start is not { IsFromEnd: true, Value: 0 } && end is not { IsFromEnd: false, Value: 0 };

        return start.IsFromEnd ? start.Value > end.Value : start.Value < end.Value;
    }

    // Every array with elements has this one.
    protected override Range CreateValue(IRandomNumberGenerator random) => Range.All;

    protected override bool TryCreateValue(
        IRandomNumberGenerator random, ReadOnlySpan<ExpressionType> inputs, ExpressionType? result, out Range value)
    {
        value = default;
        var length = inputs[0].GetFirstLength();
        if (length == 0)
            return false;

        if (result is ExpressionType needed)
        {
            if (!IsPossible(inputs[0], needed))
                return false;

            var neededLength = needed.GetFirstLength();
            var start = random.NextInt(length - neededLength + 1);
            value = start..(start + neededLength);
            return true;
        }

        // Two different ends between the elements. Every pair has the same probability.
        var first = random.NextInt(length + 1);
        var second = random.NextOtherInt(0, length + 1, first);
        value = Math.Min(first, second)..Math.Max(first, second);
        return true;
    }

    /// <summary>Moves the segment or changes one end. A place that needs a certain length only allows to move it.</summary>
    protected override bool TryPerturbValue(
        Range value, IRandomNumberGenerator random, ReadOnlySpan<ExpressionType> inputs, ExpressionType? result, out Range perturbed)
    {
        perturbed = value;
        var length = inputs[0].GetFirstLength();
        if (length < 2)
            return false;

        var (start, end) = (value.Start.GetOffset(length), value.End.GetOffset(length));
        var segmentLength = end - start;
        var canMove = segmentLength < length;
        if (result is not null)
        {
            if (canMove)
                perturbed = Move();
            return canMove;
        }

        // An array of at least two elements always allows one of these changes.
        var changes = new List<Func<Range>>(3);
        if (canMove)
            changes.Add(Move);
        if (end > 1)
            changes.Add(() => random.NextOtherInt(0, end, start)..end);
        if (start < length - 1)
            changes.Add(() => start..random.NextOtherInt(start + 1, length + 1, end));

        perturbed = changes[random.NextInt(changes.Count)]();
        return true;

        Range Move()
        {
            var moved = random.NextOtherInt(0, length - segmentLength + 1, start);
            return moved..(moved + segmentLength);
        }
    }

    protected override void Emit(ExpressionNode<Range> node, IExpressionEmitter emitter)
    {
        emitter.EmitChild(0);
        emitter.EmitSegment(node.Value);
    }

    private static bool IsPossible(ExpressionType array, ExpressionType segment)
    {
        return segment.DType == array.DType
            && segment.Shape.Rank == array.Shape.Rank
            && segment.Shape[1..] == array.Shape[1..]
            && segment.Shape[0] > 0
            && segment.Shape[0] <= array.Shape[0];
    }
}
