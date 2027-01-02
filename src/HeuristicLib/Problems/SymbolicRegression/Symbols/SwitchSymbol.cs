namespace HEAL.HeuristicLib.SymbolicRegression;

/// <summary>
/// Chooses one of its inputs by the category of each row. The first input is the category. The name contains the listed
/// categories in quotation marks, because text has no other place for them.
/// </summary>
internal sealed record SwitchSymbol : FunctionSymbol
{
    internal SwitchSymbol(ValueArray<string> categories, bool hasOtherwise)
        : base($"switch[{string.Join(", ", categories.Select(Quote))}{(hasOtherwise ? ", otherwise" : "")}]", categories.Count + (hasOtherwise ? 2 : 1))
    {
        Categories = categories;
        HasOtherwise = hasOtherwise;
    }

    /// <summary>The categories in the order of their inputs.</summary>
    internal ValueArray<string> Categories { get; }

    /// <summary>Whether the last input belongs to all other categories.</summary>
    internal bool HasOtherwise { get; }

    private static string Quote(string category) => $"\"{category.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("\"", "\\\"", StringComparison.Ordinal)}\"";

    /// <summary>Code has no name for it.</summary>
    internal override bool IsWrittenOut => true;

    protected override void Emit(IExpressionEmitter emitter)
    {
        for (var i = 0; i < Arity; i++)
            emitter.EmitChild(i);

        emitter.EmitSwitch(Categories, HasOtherwise);
    }
}
