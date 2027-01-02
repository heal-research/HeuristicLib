using System.Diagnostics.CodeAnalysis;

namespace HEAL.HeuristicLib.SymbolicRegression;

/// <summary>Searches for a valid formula close to one that does not belong to a search space.</summary>
/// <remarks>
/// It first goes once over the formula from the leaves up. There it replaces everything that is unknown or cannot calculate,
/// and cuts a formula that is far too long or deep. Then it changes one node after the other and continues with the change
/// that leaves the fewest problems.
/// </remarks>
internal sealed class ExpressionRepair
{
    private const int MaximumCheckCount = 5_000;

    // A check looks at the whole formula, so very long ones get fewer.
    private const long MaximumCheckedNodeCount = 5_000_000;
    private const int MinimumCheckCount = 20;

    // Editing a formula needs the stack for each level.
    private const int MaximumEditedDepth = 1_000;

    private readonly ExpressionTreeSearchSpace searchSpace;
    private readonly TypeInference inference;

    // A symbol that is missing here has no valid start, so it replaces nothing.
    private readonly Dictionary<ParameterSymbol, double> startByParameter = [];
    private readonly Dictionary<FunctionSymbol, ValueArray<double>> localValuesByFunction = [];

    private ExpressionRepair(ExpressionTreeSearchSpace searchSpace)
    {
        this.searchSpace = searchSpace;
        inference = new TypeInference(searchSpace.Types.VariableTypes);

        // A production can give a start that the declaration alone never draws.
        var patterns = searchSpace.ResolvedGrammar?.Steps.Select(step => step.Pattern).ToArray() ?? [];
        foreach (var parameter in searchSpace.Symbols.OfType<ParameterSymbol>().Distinct())
        {
            var given = patterns.FirstOrDefault(pattern => pattern.Start is not null && pattern.Symbol.Equals(parameter));
            if (given?.Start is double start || parameter.TryCreateInitialNumber(CreateRandom(), out start))
                startByParameter.Add(parameter, start);
        }

        foreach (var function in searchSpace.Symbols.OfType<FunctionSymbol>().Distinct())
        {
            var given = patterns.FirstOrDefault(pattern => !pattern.LocalValues.IsEmpty && pattern.Symbol.Equals(function));
            if (given is not null)
                localValuesByFunction.Add(function, given.LocalValues);
            else if (TryCreateLocalValues(function, out var localValues))
                localValuesByFunction.Add(function, localValues);

            // The occurrences hold no values if they share them.
            if (!function.SharedDeclarations.IsEmpty && localValuesByFunction.TryGetValue(function, out var starts))
            {
                localValuesByFunction[function] = [];
                foreach (var (declaration, start) in function.SharedDeclarations.Zip(starts))
                    startByParameter.Add(declaration, start);
            }
        }
    }

    private static bool TryCreateLocalValues(FunctionSymbol function, out ValueArray<double> localValues)
    {
        var random = CreateRandom();
        var values = new double[function.LocalParameters.Count];
        var hasAll = true;
        for (var i = 0; i < values.Length && hasAll; i++)
        {
            var parameter = function.LocalParameters[i];
            values[i] = parameter.Start ?? 0.0;
            hasAll = parameter.Start is not null || parameter.Declaration.TryCreateInitialNumber(random, out values[i]);
        }

        localValues = [.. values];
        return hasAll;
    }

    internal static bool TryRepair(ExpressionTreeSearchSpace searchSpace, ExpressionTree tree, [NotNullWhen(true)] out ExpressionTree? repaired)
    {
        repaired = searchSpace.Contains(tree) ? tree : null;
        if (repaired is not null)
            return true;

        // Removing single operations from a formula that is a bit too long keeps more than cutting it at once.
        var repair = new ExpressionRepair(searchSpace);
        return repair.TryRepair(tree, limitFactor: 2, out repaired) || repair.TryRepair(tree, limitFactor: 1, out repaired);
    }

    private bool TryRepair(ExpressionTree tree, int limitFactor, [NotNullWhen(true)] out ExpressionTree? repaired)
    {
        var maximumLength = (int)Math.Min((long)limitFactor * searchSpace.MaximumLength, int.MaxValue);
        var maximumDepth = (int)Math.Min((long)limitFactor * searchSpace.MaximumDepth, MaximumEditedDepth);
        repaired = Rebuild(tree, maximumLength, maximumDepth) is ExpressionNode root ? Improve(CreateTree(root, tree)) : null;
        return repaired is not null;
    }

    /// <summary>Makes a formula calculate with the symbols of the search space and cuts it.</summary>
    /// <returns>The new root, or <see langword="null"/> if the search space has nothing for one of the leaves.</returns>
    private ExpressionNode? Rebuild(ExpressionTree tree, int maximumLength, int maximumDepth)
    {
        // Occurrences can share one node, and then a formula has many more occurrences than nodes.
        var known = new Dictionary<ExpressionNode, (ExpressionNode Node, InferredValue Value)>(ReferenceEqualityComparer.Instance);
        var open = new Stack<ExpressionNode>([tree.Root]);
        while (open.TryPeek(out var node))
        {
            var missing = Enumerable.Range(0, node.Arity).Select(node.GetChild).Where(child => !known.ContainsKey(child)).ToArray();
            foreach (var child in missing)
                open.Push(child);
            if (missing.Length > 0)
                continue;

            open.Pop();
            var children = Enumerable.Range(0, node.Arity).Select(i => known[node.GetChild(i)]).ToArray();
            if (Rebuild(tree, node, children, maximumLength, maximumDepth) is not (ExpressionNode, InferredValue) rebuilt)
                return null;

            known[node] = rebuilt;
        }

        return known[tree.Root].Node;
    }

    private (ExpressionNode Node, InferredValue Value)? Rebuild(
        ExpressionTree tree, ExpressionNode node, (ExpressionNode Node, InferredValue Value)[] children, int maximumLength, int maximumDepth)
    {
        var changed = node.WithChildren([.. children.Select(child => child.Node)]);
        var isTooLarge = 1 + children.Sum(child => (long)child.Node.Length) > maximumLength || changed.Depth > maximumDepth;
        if (isTooLarge && children.Length > 0)
            return children.MaxBy(child => child.Node.Length);

        InferredValue[] inputs = [.. children.Select(child => child.Value)];
        var canCalculate = inference.TryInfer(changed, inputs, out var value);
        if (canCalculate && searchSpace.ContainsNode(changed))
            return (changed, value);

        (ExpressionNode, InferredValue)? first = null;
        foreach (var replacement in CreateReplacements(changed, tree.GetNumber(node)))
        {
            if (!inference.TryInfer(replacement, inputs, out var replacedValue))
                continue;
            if (!canCalculate || replacedValue.Type == value.Type)
                return (replacement, replacedValue);

            first ??= (replacement, replacedValue);
        }

        return first ?? (children.Length == 0 ? null : children.MaxBy(child => child.Node.Length));
    }

    /// <summary>Changes one node after the other until the formula belongs to the search space.</summary>
    private ExpressionTree? Improve(ExpressionTree start)
    {
        var remainingChecks = Math.Clamp(MaximumCheckedNodeCount / start.Length, MinimumCheckCount, MaximumCheckCount);
        if (CountProblems(start) is not long startProblems)
            return null;
        if (startProblems == 0)
            return start;

        var known = new HashSet<ExpressionTree> { start };
        var open = new PriorityQueue<(ExpressionTree Tree, long ProblemCount), (long ProblemCount, int DeletedCount)>();
        open.Enqueue((start, startProblems), (startProblems, 0));
        while (open.TryDequeue(out var current, out _))
        {
            foreach (var changed in CreateChanges(current.Tree).Where(known.Add))
            {
                if (remainingChecks-- == 0)
                    return null;
                if (CountProblems(changed) is not long problems)
                    continue;
                if (problems == 0)
                    return changed;

                open.Enqueue((changed, problems), (problems, start.Length - changed.Length));
                if (problems < current.ProblemCount)
                    break;
            }
        }

        return null;
    }

    /// <summary>Counts what prevents the formula from belonging to the search space. It is <see langword="null"/> if it cannot calculate.</summary>
    private long? CountProblems(ExpressionTree tree)
    {
        if (searchSpace.Contains(tree))
            return 0;
        if (!inference.TryInfer(tree.Root, out _))
            return null;

        var count = Math.Max(0L, tree.Length - searchSpace.MaximumLength) + Math.Max(0L, tree.Depth - searchSpace.MaximumDepth);
        count += searchSpace.CanCalculate(tree.Root) ? 0 : 1;
        count += searchSpace.ResolvedGrammar?.Match(tree.Root).CountMissing() ?? 0;
        count += searchSpace.GetRuleViolations(tree).Sum(violation => Math.Max(1L, violation.Points.Count));
        return count;
    }

    /// <summary>Lists formulas with another symbol at one place, and then those with a child in place of its parent, which delete ever more.</summary>
    private IEnumerable<ExpressionTree> CreateChanges(ExpressionTree tree)
    {
        var nodes = tree.Root.ListPreOrder();
        foreach (var (position, node) in nodes.Index())
        {
            foreach (var replacement in CreateReplacements(node, tree.GetNumber(node)))
                yield return tree.Replace(tree.GetPoint(position), CreateTree(replacement, tree));
        }

        var promotions = nodes.Index()
            .SelectMany(
                entry => Enumerable.Range(0, entry.Item.Arity),
                (entry, child) => (Position: entry.Index, Parent: entry.Item, Child: entry.Item.GetChild(child)))
            .OrderBy(entry => entry.Parent.Length - entry.Child.Length);
        foreach (var (position, _, child) in promotions)
            yield return tree.Replace(tree.GetPoint(position), child, tree);
    }

    /// <summary>Lists the other nodes with the same children that the search space offers.</summary>
    /// <param name="node">The node to replace.</param>
    /// <param name="number">The number at the node. A parameter that can take this value comes first and starts with it.</param>
    private IEnumerable<ExpressionNode> CreateReplacements(ExpressionNode node, double? number)
    {
        ImmutableArray<ExpressionNode> children = [.. Enumerable.Range(0, node.Arity).Select(node.GetChild)];
        return searchSpace.GetSymbols(node.Arity)
            .OrderBy(symbol => number is double value && symbol is ParameterSymbol parameter && parameter.IsValidNumber(value) ? 0 : 1)
            .SelectMany(symbol => CreateNodes(symbol, children, number))
            .Where(replacement => !replacement.Equals(node));
    }

    private ExpressionTree CreateTree(ExpressionNode root, ExpressionTree source) => ExpressionTree.FromNode(root, parameter => startByParameter[parameter], source);

    private IEnumerable<ExpressionNode> CreateNodes(Symbol symbol, ImmutableArray<ExpressionNode> children, double? number)
    {
        switch (symbol)
        {
            case VariableSymbol variable:
                return variable.Variables.Select(name => variable.CreateNode(name));
            case ParameterSymbol { ParameterName: null } parameter when number is double value && parameter.IsValidNumber(value):
                return [parameter.CreateOccurrence(value)];
            case ParameterSymbol { ParameterName: null } parameter:
                return startByParameter.TryGetValue(parameter, out var start) ? [parameter.CreateOccurrence(start)] : [];
            case ParameterSymbol shared:
                return startByParameter.ContainsKey(shared) ? [new TerminalNode(shared)] : [];
            case FunctionSymbol function:
                return localValuesByFunction.TryGetValue(function, out var localValues) ? [function.CreateNode(children, localValues)] : [];
            case ConstantSymbol:
                return [new TerminalNode(symbol)];
            default:
                var types = children.Select(child => inference.TryInfer(child, out var value) ? value.Type : null).OfType<ExpressionType>().ToArray();
                return types.Length == children.Length && symbol.TryCreateNode(CreateRandom(), children, types, result: null, out var node) ? [node] : [];
        }
    }

    // New data need a start, which must be the same for every repair of a formula.
    private static IRandomNumberGenerator CreateRandom() => RandomNumberGenerator.Create(0);
}
