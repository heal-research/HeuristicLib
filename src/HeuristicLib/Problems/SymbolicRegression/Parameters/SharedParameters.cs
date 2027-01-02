namespace HEAL.HeuristicLib.SymbolicRegression;

/// <summary>The values an expression holds for its named parameters, in the order of the first occurrence of each name.</summary>
/// <remarks>The default value holds none.</remarks>
internal readonly record struct SharedParameters(ValueArray<SharedParameter> Items)
{
    /// <summary>Gives every named parameter in <paramref name="root"/> a value.</summary>
    /// <exception cref="ArgumentException">Two different symbols in the nodes use one name.</exception>
    internal static SharedParameters Create(ExpressionNode root, Func<ParameterSymbol, double> getValue)
    {
        var users = FindUsers(GetUses(root), out var conflict);
        if (conflict is not null)
            throw new ArgumentException(conflict);

        var items = new List<SharedParameter>(users.Count);
        foreach (var user in users)
        {
            foreach (var declaration in user.SharedDeclarations)
                items.Add(new SharedParameter(declaration, getValue(declaration)));
        }

        return new(items.ToValueArray());
    }

    /// <summary>Returns the symbols that refer to named parameters, each once, and what is wrong if two of them use one name.</summary>
    internal static List<Symbol> FindUsers(IEnumerable<Symbol> symbols, out string? conflict)
    {
        conflict = null;
        var users = new List<Symbol>();
        foreach (var symbol in symbols)
        {
            if (symbol.SharedDeclarations.IsEmpty)
                continue;

            var isNew = true;
            foreach (var user in users)
            {
                if (FindSameName(user, symbol) is not (ParameterSymbol known, ParameterSymbol declaration))
                {
                    // The name of a function tells which parameters its occurrences share.
                    if (symbol is FunctionSymbol && user is FunctionSymbol && string.Equals(symbol.Name, user.Name, StringComparison.Ordinal))
                        conflict ??= $"Two different functions with shared parameters have the name '{symbol.Name}': one has '{user.FirstSharedName}' and one has '{symbol.FirstSharedName}'.";
                    continue;
                }

                isNew = false;
                if (!known.Equals(declaration))
                    conflict ??= known.DescribeDifference(declaration);
                else if (!user.Equals(symbol))
                    conflict ??= $"The parameter '{known.ParameterName}' belongs to two different functions.";
            }

            if (isNew)
                users.Add(symbol);
        }

        return users;
    }

    private static (ParameterSymbol First, ParameterSymbol Second)? FindSameName(Symbol first, Symbol second)
    {
        foreach (var known in first.SharedDeclarations)
        {
            foreach (var declaration in second.SharedDeclarations)
            {
                if (string.Equals(known.ParameterName, declaration.ParameterName, StringComparison.Ordinal))
                    return (known, declaration);
            }
        }

        return null;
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
    /// <param name="remainingSymbols">The symbols of the nodes that the edit leaves in place, at least of those that refer to named parameters.</param>
    /// <param name="donors">The values of the expressions that the replacements come from.</param>
    /// <exception cref="ArgumentException">The edit brings together two declarations of one name.</exception>
    internal SharedParameters Edit(ExpressionNode root, IEnumerable<Symbol> remainingSymbols, IReadOnlyList<SharedParameters> donors)
    {
        var current = this;
        var remainingNames = new HashSet<string?>(StringComparer.Ordinal);
        foreach (var symbol in remainingSymbols)
        {
            foreach (var declaration in symbol.SharedDeclarations)
                remainingNames.Add(declaration.ParameterName);
        }

        return Create(root, declaration =>
        {
            var name = declaration.ParameterName;
            var holder = remainingNames.Contains(name) ? current : donors.First(donor => donor.TryGet(name, out _));
            return holder.GetValue(name);
        });
    }

    /// <summary>Returns the symbol of every occurrence that refers to named parameters, from left to right.</summary>
    internal static IEnumerable<Symbol> GetUses(ExpressionNode root)
    {
        var open = new Stack<ExpressionNode>([root]);
        while (open.TryPop(out var node))
        {
            if (!node.HasSharedParameters)
                continue;
            if (!node.Symbol.SharedDeclarations.IsEmpty)
                yield return node.Symbol;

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
