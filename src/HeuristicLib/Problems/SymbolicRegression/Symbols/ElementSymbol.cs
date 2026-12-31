namespace HEAL.HeuristicLib.SymbolicRegression;

/// <summary>Takes one element along the first dimension of an array.</summary>
internal sealed record ElementSymbol() : Symbol<Index>("element", arity: 1)
{
    public override bool SupportsLocalPerturbation => true;

    // The position ^0 lies behind the last element of every array.
    protected override bool AllowsValue(Index value) => value.Value > 0 || !value.IsFromEnd;

    // Every array with elements has this one.
    protected override Index CreateValue(IRandomNumberGenerator random) => 0;

    protected override bool TryCreateValue(
        IRandomNumberGenerator random, ReadOnlySpan<ExpressionType> inputs, ExpressionType? result, out Index value)
    {
        value = 0;
        var length = inputs[0].GetFirstLength();
        if (length == 0)
            return false;

        value = random.NextInt(length);
        return true;
    }

    protected override bool TryPerturbValue(
        Index value, IRandomNumberGenerator random, ReadOnlySpan<ExpressionType> inputs, ExpressionType? result, out Index perturbed)
    {
        perturbed = value;
        var length = inputs[0].GetFirstLength();
        if (length < 2)
            return false;

        perturbed = random.NextOtherInt(0, length, value.GetOffset(length));
        return true;
    }

    protected override void Emit(ExpressionNode<Index> node, IExpressionEmitter emitter)
    {
        emitter.EmitChild(0);
        emitter.EmitElement(node.Value);
    }
}

internal static class PositionExtensions
{
    /// <summary>Returns the length of the first dimension, which is 0 for a value that is no array.</summary>
    internal static int GetFirstLength(this ExpressionType type) => type.Shape.Rank == 0 ? 0 : type.Shape[0];

    /// <summary>Draws an integer from a range without <paramref name="excluded"/>, which lies in it. The range has at least two.</summary>
    internal static int NextOtherInt(this IRandomNumberGenerator random, int low, int high, int excluded)
    {
        var drawn = random.NextInt(low, high - 1);
        return drawn < excluded ? drawn : drawn + 1;
    }
}
