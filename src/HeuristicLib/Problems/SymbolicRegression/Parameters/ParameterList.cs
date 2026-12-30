namespace HEAL.HeuristicLib.SymbolicRegression;

/// <summary>
/// Numbers all adjustable numbers of an expression. Fitting, <c>GetParameters</c> and edits of values share this order,
/// and a list of values in this order leads back to an expression.
/// </summary>
/// <remarks>
/// The order follows the nodes from the root, each before its children and children from first to last. A shared number
/// counts at its first occurrence. The numbers inside an occurrence of a defined function come before its children.
/// </remarks>
internal sealed class ParameterList
{
    private readonly ExpressionTree expression;
    private readonly List<ExpressionParameter> entries = [];
    private readonly int[] firstIndexByPosition;
    private readonly Dictionary<string, int> indexBySharedName = new(StringComparer.Ordinal);

    internal ParameterList(ExpressionTree expression)
    {
        this.expression = expression;
        firstIndexByPosition = new int[expression.Length];
        Collect(expression.Root, position: 0);
    }

    internal IReadOnlyList<ExpressionParameter> Entries => entries;

    /// <summary>
    /// Returns the index of the first number an occurrence holds or refers to. The occurrence is given by its position
    /// in the order from the root.
    /// </summary>
    internal int GetFirstIndex(int position) => firstIndexByPosition[position];

    internal ExpressionParameter? FindShared(string name) => indexBySharedName.TryGetValue(name, out var index) ? entries[index] : null;

    /// <summary>Returns the expression with one value per entry. The caller has checked the values.</summary>
    internal ExpressionTree WithValues(double[] values)
    {
        if (entries.All(entry => IsUnchanged(entry, values)))
            return expression;

        var root = Rebuild(expression.Root, position: 0, values);
        return root.HasSharedParameters ? new ExpressionTree(root, GetSharedParameters(root, values)) : new ExpressionTree(root);
    }

    private void Collect(ExpressionNode node, int position)
    {
        firstIndexByPosition[position] = entries.Count;
        switch (node)
        {
            case ParameterizedFunctionNode { Symbol: FunctionSymbol function } occurrence:
                for (var slot = 0; slot < function.LocalParameters.Count; slot++)
                    Add(function.LocalParameters[slot].Declaration, occurrence.LocalValues[slot]);
                break;
            case { Symbol: ParameterSymbol { ParameterName: string name } shared }:
                if (indexBySharedName.TryAdd(name, entries.Count))
                    Add(shared, expression.SharedParameters.GetValue(name));
                else
                    firstIndexByPosition[position] = indexBySharedName[name];
                break;
            case { Symbol: ParameterSymbol unnamed } when unnamed.GetStoredNumber(node) is double value:
                Add(unnamed, value);
                break;
        }

        position++;
        for (var i = 0; i < node.Arity; i++)
        {
            var child = node.GetChild(i);
            Collect(child, position);
            position += child.Length;
        }
    }

    private void Add(ParameterSymbol declaration, double value) => entries.Add(declaration.CreateEntry(expression, entries.Count, value));

    private ExpressionNode Rebuild(ExpressionNode node, int position, double[] values)
    {
        var index = firstIndexByPosition[position];
        if (node is TerminalNode)
            return node;
        if (node.Symbol is ParameterSymbol unnamed)
            return IsUnchanged(entries[index], values) ? node : unnamed.CreateOccurrence(values[index]);
        if (node.Arity == 0)
            return node;

        var children = new ExpressionNode[node.Arity];
        position++;
        for (var i = 0; i < children.Length; i++)
        {
            var child = node.GetChild(i);
            children[i] = Rebuild(child, position, values);
            position += child.Length;
        }

        var rebuilt = node.WithChildren(children);
        if (rebuilt is not ParameterizedFunctionNode occurrence)
            return rebuilt;

        var localValues = ValueArray.Create(values.AsSpan(index, occurrence.LocalValues.Count));
        return localValues.SequenceEqual(occurrence.LocalValues, ExactValueComparer<double>.Instance)
            ? rebuilt
            : occurrence.WithLocalValues(localValues);
    }

    private SharedParameters GetSharedParameters(ExpressionNode root, double[] values)
    {
        return SharedParameters.Create(root, declaration => values[indexBySharedName[declaration.ParameterName!]]);
    }

    private static bool IsUnchanged(ExpressionParameter entry, double[] values)
    {
        return ExactValueComparer<double>.Instance.Equals(entry.Number, values[entry.Index]);
    }
}
