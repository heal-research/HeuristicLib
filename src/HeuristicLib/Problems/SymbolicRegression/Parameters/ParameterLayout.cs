namespace HEAL.HeuristicLib.SymbolicRegression;

/// <summary>The adjustable numbers of an expression in their one order.</summary>
/// <remarks>
/// The order follows the nodes from the root, each before its children and children from first to last. A shared number
/// counts at its first occurrence. The numbers inside an occurrence of a defined function come before its children.
/// </remarks>
internal sealed class ParameterLayout
{
    private readonly ExpressionTree expression;
    private readonly List<ParameterCoordinate> coordinates = [];
    private readonly int[] firstIndexByPosition;
    private readonly Dictionary<string, int> indexByName = new(StringComparer.Ordinal);

    internal ParameterLayout(ExpressionTree expression)
    {
        this.expression = expression;
        firstIndexByPosition = new int[expression.Length];
        Collect(expression.Root, position: 0);
    }

    internal IReadOnlyList<ParameterCoordinate> Coordinates => coordinates;

    /// <summary>
    /// Returns the index of the first number an occurrence holds or refers to. The occurrence is given by its position
    /// in the order from the root.
    /// </summary>
    internal int GetFirstIndex(int position) => firstIndexByPosition[position];

    internal bool TryGetSharedIndex(string name, out int index) => indexByName.TryGetValue(name, out index);

    internal ExpressionParameter CreateEntry(int index) => coordinates[index].Declaration.CreateEntry(expression, index, coordinates[index].Value);

    /// <summary>Returns the expression with one value per coordinate. The caller has checked the values.</summary>
    internal ExpressionTree WithValues(ReadOnlySpan<double> values)
    {
        var hasChanged = false;
        for (var i = 0; i < values.Length && !hasChanged; i++)
            hasChanged = !ExactValueComparer<double>.Instance.Equals(values[i], coordinates[i].Value);
        if (!hasChanged)
            return expression;

        var root = Rebuild(expression.Root, position: 0, values);
        var bindings = ImmutableArray.CreateBuilder<SharedParameterBinding>(indexByName.Count);
        foreach (var binding in expression.SharedBindings)
            bindings.Add(binding with { Value = values[indexByName[binding.Name]] });

        return new ExpressionTree(root, bindings.MoveToImmutable());
    }

    private void Collect(ExpressionNode node, int position)
    {
        firstIndexByPosition[position] = coordinates.Count;
        switch (node)
        {
            case ParameterizedFunctionNode occurrence:
                var parameters = ((FunctionSymbol)occurrence.Symbol).LocalParameters;
                for (var slot = 0; slot < parameters.Count; slot++)
                    coordinates.Add(new ParameterCoordinate(parameters[slot].Declaration, occurrence.LocalValues[slot], parameters[slot].IsNested));
                break;
            case TerminalNode { Symbol: IParameterSymbol { ParameterName: string name } shared }:
                if (indexByName.TryGetValue(name, out var index))
                {
                    firstIndexByPosition[position] = index;
                    return;
                }

                indexByName.Add(name, coordinates.Count);
                coordinates.Add(new ParameterCoordinate(shared, expression.GetSharedValue(name)));
                return;
            case { Symbol: IParameterSymbol parameter }:
                coordinates.Add(new ParameterCoordinate(parameter, parameter.GetValue(node)));
                return;
        }

        position++;
        for (var i = 0; i < node.Arity; i++)
        {
            var child = node.GetChild(i);
            Collect(child, position);
            position += child.Length;
        }
    }

    private ExpressionNode Rebuild(ExpressionNode node, int position, ReadOnlySpan<double> values)
    {
        var index = firstIndexByPosition[position];
        if (node is TerminalNode)
            return node;
        if (node.Symbol is IParameterSymbol parameter)
            return ExactValueComparer<double>.Instance.Equals(values[index], coordinates[index].Value) ? node : parameter.CreateNode(values[index]);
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

        var localValues = ValueArray.Create(values.Slice(index, occurrence.LocalValues.Count));
        return localValues.SequenceEqual(occurrence.LocalValues, ExactValueComparer<double>.Instance) ? rebuilt : occurrence.WithLocalValues(localValues);
    }
}

/// <param name="Declaration">The rules for the value.</param>
/// <param name="Value">The current value.</param>
/// <param name="IsNested">Whether the number belongs to a function called inside a defined function, so its name is not visible at the occurrence.</param>
internal readonly record struct ParameterCoordinate(IParameterSymbol Declaration, double Value, bool IsNested = false);

/// <summary>The value an expression holds for a named parameter.</summary>
internal readonly record struct SharedParameterBinding(IParameterSymbol Declaration, double Value)
{
    internal string Name => Declaration.ParameterName!;

    public bool Equals(SharedParameterBinding other) => ExactValueComparer<double>.Instance.Equals(Value, other.Value) && Equals(Declaration, other.Declaration);

    public override int GetHashCode() => HashCode.Combine(Declaration, ExactValueComparer<double>.Instance.GetHashCode(Value));
}
