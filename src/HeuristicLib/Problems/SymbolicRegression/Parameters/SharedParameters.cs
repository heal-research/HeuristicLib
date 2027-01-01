namespace HEAL.HeuristicLib.SymbolicRegression;

/// <summary>The values an expression holds for its named parameters, in the order of the first occurrence of each name.</summary>
/// <remarks>The default value holds none.</remarks>
internal readonly record struct SharedParameters(ValueArray<SharedParameter> Items)
{
    /// <summary>Gives every named parameter in <paramref name="root"/> a value.</summary>
    /// <exception cref="ArgumentException">The nodes declare a named parameter in different ways.</exception>
    internal static SharedParameters Create(ExpressionNode root, Func<ParameterSymbol, double> getValue)
    {
        return new(GetDeclarations(root).Select(declaration => new SharedParameter(declaration, getValue(declaration))).ToValueArray());
    }

    /// <summary>Returns the named parameters in the order of their first occurrence.</summary>
    /// <exception cref="ArgumentException">Two declarations use one name.</exception>
    internal static IReadOnlyList<ParameterSymbol> GetDeclarations(ExpressionNode root)
    {
        var declarations = new List<ParameterSymbol>();
        foreach (var declaration in GetUses(root))
        {
            var known = declarations.Find(other => string.Equals(other.ParameterName, declaration.ParameterName, StringComparison.Ordinal));
            if (known is null)
                declarations.Add(declaration);
            else if (!known.Equals(declaration))
                throw new ArgumentException(known.DescribeDifference(declaration));
        }

        return declarations;
    }

    internal bool TryGet(string? name, out SharedParameter parameter)
    {
        // The default entry stands for "not found". It has no declaration, so it differs from every entry of the list.
        parameter = Items.FirstOrDefault(candidate => string.Equals(candidate.Name, name, StringComparison.Ordinal));
        return parameter != default;
    }

    internal double GetValue(string? name)
    {
        return TryGet(name, out var parameter)
            ? parameter.Value
            : throw new InvalidOperationException($"The expression holds no value for the named parameter '{name}'.");
    }

    /// <summary>Returns the values that a part of the expression uses.</summary>
    internal SharedParameters Extract(ExpressionNode part)
    {
        var current = this;
        return Create(part, declaration => current.GetValue(declaration.ParameterName));
    }

    /// <summary>
    /// Returns the values after an edit of the expression. A name that a remaining part uses keeps its value. A new name
    /// brings the value of the first donor that has it. A name that is no longer used is dropped.
    /// </summary>
    /// <param name="root">The nodes after the edit.</param>
    /// <param name="remainingParts">The parts of the expression that the edit leaves in place.</param>
    /// <param name="donors">The values of the expressions that the replacements come from.</param>
    /// <exception cref="ArgumentException">The edit brings together two declarations of one name.</exception>
    internal SharedParameters Edit(ExpressionNode root, IEnumerable<ExpressionNode> remainingParts, IReadOnlyList<SharedParameters> donors)
    {
        var current = this;
        var remainingNames = remainingParts.SelectMany(GetUses).Select(use => use.ParameterName).ToHashSet(StringComparer.Ordinal);
        return Create(root, declaration =>
        {
            var name = declaration.ParameterName;
            var holder = remainingNames.Contains(name) ? current : donors.First(donor => donor.TryGet(name, out _));
            return holder.GetValue(name);
        });
    }

    /// <summary>Returns the declaration of every occurrence of a named parameter, from left to right.</summary>
    private static IEnumerable<ParameterSymbol> GetUses(ExpressionNode root)
    {
        var open = new Stack<ExpressionNode>([root]);
        while (open.TryPop(out var node))
        {
            if (!node.HasSharedParameters)
                continue;
            if (node.Symbol is ParameterSymbol { ParameterName: not null } declaration)
                yield return declaration;

            for (var i = node.Arity - 1; i >= 0; i--)
                open.Push(node.GetChild(i));
        }
    }
}

/// <summary>The value an expression holds for a named parameter.</summary>
internal readonly record struct SharedParameter(ParameterSymbol Declaration, double Value)
{
    internal string? Name => Declaration.ParameterName;

    public bool Equals(SharedParameter other)
    {
        return ExactValueComparer<double>.Instance.Equals(Value, other.Value) && Equals(Declaration, other.Declaration);
    }

    public override int GetHashCode() => HashCode.Combine(Declaration, ExactValueComparer<double>.Instance.GetHashCode(Value));
}
