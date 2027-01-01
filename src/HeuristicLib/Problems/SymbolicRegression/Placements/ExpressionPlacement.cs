using System.Diagnostics.CodeAnalysis;

namespace HEAL.HeuristicLib.SymbolicRegression;

/// <summary>A place in a formula, or that of a whole new formula, with everything that restricts what may stand there.</summary>
/// <remarks>
/// <para>
/// <see cref="ExpressionTreeSearchSpace.GetRootPlacement"/> and <see cref="ExpressionTreeSearchSpace.GetPlacement"/> create
/// it. It works in every search space. Every formula that it returns belongs to the search space with its types, grammar and
/// rules, also if the part comes from a creator or a formula that does not know them.
/// </para>
/// <para>It is a tool for a single operation on one thread. Get a new one for every changed formula.</para>
/// </remarks>
public sealed class ExpressionPlacement
{
    private const int FreeDrawCount = 64;
    private const int MaximumDrawCount = 80;

    private readonly TypeInference inference;
    private readonly Dictionary<ExpressionType, bool> acceptedTypes = [];
    private readonly Lazy<ImmutableArray<Ancestor>?> ancestors;
    private readonly Lazy<bool[]> wantedCategories;

    // Callers usually ask first whether a part fits and then for the formula with it.
    private (ExpressionTree Subtree, ExpressionTree Child)? lastAccepted;

    internal ExpressionPlacement(ExpressionTreeSearchSpace searchSpace, ExpressionPoint? destination)
    {
        SearchSpace = searchSpace;
        Destination = destination;
        MaximumLength = searchSpace.MaximumLength;
        MaximumDepth = searchSpace.MaximumDepth;
        if (destination is not null)
        {
            MaximumLength -= destination.Tree.Length - destination.Node.Length;
            MaximumDepth -= destination.Depth;
        }

        inference = new TypeInference(searchSpace.Types.VariableTypes);
        ancestors = new Lazy<ImmutableArray<Ancestor>?>(FindAncestors);
        wantedCategories = new Lazy<bool[]>(FindWantedCategories);
    }

    /// <summary>Gets the occurrence to be replaced, or <see langword="null"/> for a whole new formula.</summary>
    public ExpressionPoint? Destination { get; }

    /// <inheritdoc cref="ExpressionTreeSearchSpace.HasPlacementRestrictions"/>
    public bool HasRestrictions => SearchSpace.HasPlacementRestrictions;

    /// <summary>Gets the largest length of a part at this place. It is not positive if the rest is too long already.</summary>
    public int MaximumLength { get; }

    /// <summary>Gets the largest depth of a part at this place, where a single node has depth 1.</summary>
    public int MaximumDepth { get; }

    internal ExpressionTreeSearchSpace SearchSpace { get; }

    /// <summary>Returns the depths in ascending order for which all leaves of a part can have the same depth.</summary>
    /// <remarks>
    /// It takes the types, the length, the depth and the grammar into account, with the limits that
    /// <see cref="ExpressionTreeBuilder"/> describes. A rule can still forbid one of these depths.
    /// </remarks>
    public IEnumerable<int> GetCandidateFullDepths() => GetCandidateFullDepths(int.MaxValue);

    /// <summary>Does the same up to a depth, because looking at a depth takes time.</summary>
    internal IEnumerable<int> GetCandidateFullDepths(int maximumDepth)
    {
        for (var depth = 1; depth <= Math.Min(maximumDepth, MaximumFullDepth); depth++)
        {
            if (CanHaveAllLeavesAt(depth))
                yield return depth;
            else if (!SearchSpace.Table.GetLengths(depth, isExact: true).ByState.Any(length => length <= MaximumLength && length != TypeTable.Impossible))
                yield break;
        }
    }

    /// <summary>Returns whether <see cref="GetCandidateFullDepths()"/> has this depth, without looking at deeper ones.</summary>
    internal bool CanHaveAllLeavesAt(int depth)
    {
        if (depth > MaximumFullDepth)
            return false;

        var lengths = SearchSpace.Table.GetLengths(depth, isExact: true).ByState;
        return Enumerable.Range(0, lengths.Length).Any(state => lengths[state] <= MaximumLength && lengths[state] != TypeTable.Impossible && AcceptsState(state));
    }

    // A formula has at least as many nodes as its depth.
    private int MaximumFullDepth => Math.Min(MaximumDepth, MaximumLength);

    /// <summary>Lists the occurrences that stay, each before its children. A whole new formula has none.</summary>
    public IEnumerable<ExpressionPoint> TraverseRetainedPoints()
    {
        if (Destination is null)
            return [];

        return TraverseExcept(Destination);

        static IEnumerable<ExpressionPoint> TraverseExcept(ExpressionPoint excluded)
        {
            var excludedPosition = excluded.GetPosition();
            var position = 0;
            var open = new Stack<ExpressionPoint>([excluded.Tree.RootPoint]);
            while (open.TryPop(out var point))
            {
                if (position == excludedPosition)
                {
                    position += point.Node.Length;
                    continue;
                }

                yield return point;
                position++;
                for (var i = point.Node.Arity - 1; i >= 0; i--)
                    open.Push(point.Child(i));
            }
        }
    }

    /// <summary>Starts a part at this place, which grows step by step.</summary>
    /// <param name="leafDepth">The depth of the leaves, or <see langword="null"/> for any allowed one.</param>
    /// <param name="targetLength">
    /// The preferred length of the part. A random expansion exceeds it only if nothing else is possible.
    /// </param>
    public ExpressionTreeBuilder CreateBuilder(LeafDepth? leafDepth = null, int? targetLength = null)
    {
        if (leafDepth is LeafDepth { Depth: 0 })
            throw new ArgumentException($"Create the depth with {nameof(LeafDepth)}.{nameof(LeafDepth.AtMost)} or {nameof(LeafDepth)}.{nameof(LeafDepth.Exactly)}.", nameof(leafDepth));
        if (targetLength <= 0)
            throw new ArgumentOutOfRangeException(nameof(targetLength), targetLength, "The preferred length must be positive.");

        return new ExpressionTreeBuilder(this, leafDepth, targetLength);
    }

    /// <summary>Returns whether <see cref="TryReplace(ExpressionPoint, out ExpressionTree?)"/> accepts the part.</summary>
    public bool Allows(ExpressionPoint source) => TryReplace(source, out _);

    /// <summary>Returns whether <see cref="TryReplace(ExpressionTree, out ExpressionTree?)"/> accepts the part.</summary>
    public bool Allows(ExpressionTree subtree) => TryReplace(subtree, out _);

    /// <summary>Puts a part of any formula at this place, if the result belongs to the search space.</summary>
    /// <param name="source">The part.</param>
    /// <param name="child">The whole new formula. Named parameters get their values as in <see cref="ExpressionTree"/>.</param>
    public bool TryReplace(ExpressionPoint source, [NotNullWhen(true)] out ExpressionTree? child) => TryReplace(source.Node, source.Tree, out child);

    /// <summary>Puts a formula at this place, if the result belongs to the search space.</summary>
    /// <param name="subtree">The part.</param>
    /// <param name="child"><inheritdoc cref="TryReplace(ExpressionPoint, out ExpressionTree?)" path="/param[@name='child']"/></param>
    public bool TryReplace(ExpressionTree subtree, [NotNullWhen(true)] out ExpressionTree? child)
    {
        child = null;
        if (lastAccepted is var (accepted, formula) && ReferenceEquals(accepted, subtree))
            child = formula;
        else if (TryReplace(subtree.Root, subtree, out child))
            lastAccepted = (subtree, child);

        return child is not null;
    }

    /// <summary>Lets a creator create a part for this place.</summary>
    /// <param name="random">Draws all random choices.</param>
    /// <param name="creator">The creator.</param>
    /// <param name="subtree">The part, which <see cref="TryReplace(ExpressionTree, out ExpressionTree?)"/> accepts.</param>
    /// <returns>Whether the creator found a part that fits.</returns>
    public bool TryCreate(IRandomNumberGenerator random, ISubtreeCreator creator, [NotNullWhen(true)] out ExpressionTree? subtree)
    {
        if (creator.TryCreateSubtree(random, this, out subtree) && Allows(subtree))
            return true;

        subtree = null;
        return false;
    }

    /// <summary>Lists the parts of a formula that <see cref="TryReplace(ExpressionPoint, out ExpressionTree?)"/> usually accepts.</summary>
    /// <returns>The parts in the order from the root, in which each comes before its children.</returns>
    /// <remarks>Only rules, the number of instructions and named parameters can still prevent it.</remarks>
    internal IReadOnlyList<ExpressionPoint> FindFittingParts(ExpressionTree source)
    {
        var matches = SearchSpace.ResolvedGrammar?.Match(source.Root);
        var types = SearchSpace.HasTypeRestrictions ? FindTypes(source.Root) : null;
        var found = new List<ExpressionPoint>();
        var position = 0;
        foreach (var point in source.RootPoint.TraversePreOrder())
        {
            if (HasFittingSize(point.Node) && (types is null || (types[position] is ExpressionType type && Accepts(type))) && AcceptsCategory(matches, position))
                found.Add(point);

            position++;
        }

        return found;
    }

    /// <summary>Puts one of the <see cref="FindFittingParts"/> at this place. It already follows the grammar, so nobody has to look again.</summary>
    internal bool TryReplaceByFittingPart(ExpressionPoint part, [NotNullWhen(true)] out ExpressionTree? child)
    {
        return TryReplace(part.Node, part.Tree, out child, followsGrammar: true);
    }

    /// <summary>Finds the type of every node in the order from the root. It is <see langword="null"/> for a part that cannot calculate.</summary>
    private ExpressionType?[] FindTypes(ExpressionNode root)
    {
        var nodes = root.ListPreOrder();
        var types = new ExpressionType?[nodes.Length];
        for (var position = nodes.Length - 1; position >= 0; position--)
        {
            var children = new InferredValue[nodes[position].Arity];
            var childPosition = position + 1;
            for (var i = 0; i < children.Length; i++)
            {
                children[i] = new InferredValue(types[childPosition]);
                childPosition += nodes[childPosition].Length;
            }

            var canCalculate = Array.TrueForAll(children, child => child.Type is not null);
            types[position] = canCalculate && inference.TryInfer(nodes[position], children, out var value) ? value.Type : null;
        }

        return types;
    }

    private bool HasFittingSize(ExpressionNode part) => part.Length <= MaximumLength && part.Depth <= MaximumDepth;

    /// <summary>Puts a random node with the same number of children at this place and keeps the children.</summary>
    /// <param name="random">Draws the symbol by the weights of the search space or its grammar, and the data of the node.</param>
    /// <param name="child">The whole new formula. It can be equal to the old one.</param>
    /// <returns>
    /// Whether it found a node that fits. It never does for a whole new formula, which has no node yet. Without types, a grammar
    /// and rules, it draws only once, so a formula that needs too many instructions ends the search.
    /// </returns>
    public bool TryReplaceNode(IRandomNumberGenerator random, [NotNullWhen(true)] out ExpressionTree? child)
    {
        child = null;
        if (Destination is null)
            return false;

        // The productions say together which node and which children fit, so the builder chooses.
        if (SearchSpace.Grammar is not null)
        {
            var builder = CreateBuilder();
            var children = Destination.TraverseChildren().Select(point => point.ToExpression()).ToArray();
            Symbol[] symbols = [.. SearchSpace.Symbols.Where(symbol => symbol.Arity == children.Length)];
            ExpressionTree? found = null;
            builder.TryExpand(builder.Root, random, allowedSymbols: symbols, tryContinue: () =>
                children.Index().All(entry => builder.TryAttach(builder.Root.Child(entry.Index), entry.Item)) && builder.TryBuild(out var part) && TryReplace(part, out found));
            child = found;
            return child is not null;
        }

        var weights = SearchSpace.SelectionWeights;
        var candidates = SearchSpace.Symbols.Index().Where(entry => entry.Item.Arity == Destination.Node.Arity).ToList();
        while (candidates.Count > 0)
        {
            var sampler = new WeightedIndexSampler(candidates.Count, weights.IsEmpty ? null : [.. candidates.Select(entry => weights[entry.Index])]);
            var selected = sampler.Sample(random);
            var symbol = candidates[selected].Item;
            if (TryReplaceSymbol(symbol, random, out child))
                return true;

            // Without restrictions, only a formula with too many instructions fails. NodeReplacementMutator does not draw again either.
            if (!SearchSpace.HasPlacementRestrictions)
                return false;

            candidates.RemoveAll(entry => entry.Item.Equals(symbol));
        }

        return false;
    }

    /// <summary>Puts another symbol with random data at this place and keeps the children.</summary>
    internal bool TryReplaceSymbol(Symbol symbol, IRandomNumberGenerator random, [NotNullWhen(true)] out ExpressionTree? child)
    {
        child = null;
        if (Destination is null || !TryGetChildTypes(Destination.Node, out var inputs))
            return false;

        ImmutableArray<ExpressionNode> children = [.. Destination.TraverseChildren().Select(point => point.Node)];
        if (symbol is VariableSymbol variable)
            return TryReplaceVariable(variable, random, IsAccepted, out child);

        if (!TypeTable.HasOccurrenceData(symbol))
            return TryReplace(symbol.CreateNode(random, children), random, out child);

        ExpressionTree? found = null;
        TryDraw(random, [.. SearchSpace.Table.DistinctTypes.Where(Accepts)], result =>
            symbol.TryCreateNode(random, children, inputs, result, out var node) && Accepts(node, inputs) && TryReplace(node, random, out found));
        child = found;
        return child is not null;
    }

    /// <summary>Lets a symbol draw data until something fits.</summary>
    /// <param name="random">Chooses the results.</param>
    /// <param name="results">The results that fit, as far as they are known.</param>
    /// <param name="tryUse">Draws once and returns whether it fits. It gets a certain result, or <see langword="null"/> for any.</param>
    /// <remarks>It first draws for any result, because then all values have the same chance, and later for a certain one.</remarks>
    internal static bool TryDraw(IRandomNumberGenerator random, ImmutableArray<ExpressionType> results, Func<ExpressionType?, bool> tryUse)
    {
        for (var i = 0; i < (results.IsEmpty ? FreeDrawCount : MaximumDrawCount); i++)
        {
            if (tryUse(results.Length != 1 && i < FreeDrawCount ? null : results[random.NextInt(results.Length)]))
                return true;
        }

        return false;
    }

    /// <summary>Changes the data at this place by the rules of its symbol.</summary>
    internal bool TryPerturb(IRandomNumberGenerator random, [NotNullWhen(true)] out ExpressionTree? child)
    {
        child = null;
        if (Destination is null)
            return false;

        var node = Destination.Node;
        if (node is ExpressionNode<string> { Symbol: VariableSymbol symbol } variable)
        {
            return TryReplaceVariable(symbol, random, name => name != variable.Value && IsAccepted(name) && AcceptsCategory(symbol.CreateNode(name)), out child);
        }

        if (!TryGetChildTypes(node, out var inputs) || !inference.TryInfer(node, [.. inputs.Select(input => new InferredValue(input))], out var current))
            return false;

        ExpressionTree? found = null;
        TryDraw(random, [current.Type!.Value, .. SearchSpace.Table.DistinctTypes.Where(type => type != current.Type && Accepts(type))], result =>
            node.Symbol.TryPerturb(node, random, inputs, result, out var perturbed)
            && !node.Equals(perturbed)
            && Accepts(perturbed, inputs)
            && AcceptsCategory(perturbed)
            && TryReplace(perturbed, Destination.Tree, out found));
        child = found;
        return child is not null;
    }

    /// <summary>Draws one of the names, and another one if a rule forbids it.</summary>
    private bool TryReplaceVariable(VariableSymbol symbol, IRandomNumberGenerator random, Predicate<string> isAllowed, [NotNullWhen(true)] out ExpressionTree? child)
    {
        List<string> rejected = [];
        while (symbol.TryDraw(random, name => isAllowed(name) && !rejected.Contains(name), out var name))
        {
            if (TryReplace(symbol.CreateNode(name), random, out child))
                return true;

            rejected.Add(name);
        }

        child = null;
        return false;
    }

    private bool TryGetChildTypes(ExpressionNode node, out ExpressionType[] types)
    {
        types = new ExpressionType[node.Arity];
        for (var i = 0; i < types.Length; i++)
        {
            if (!inference.TryInfer(node.GetChild(i), out var value))
                return false;

            types[i] = value.Type!.Value;
        }

        return true;
    }

    /// <summary>Whether a variable fits to this place.</summary>
    private bool IsAccepted(string variableName) => inference.FindVariableType(variableName) is ExpressionType type && Accepts(type);

    private bool Accepts(ExpressionNode node, ExpressionType[] inputs)
    {
        return inference.TryInfer(node, [.. inputs.Select(input => new InferredValue(input))], out var value) && Accepts(value.Type!.Value);
    }

    /// <summary>Whether a part with this state fits to the rest of the formula.</summary>
    internal bool AcceptsState(int state)
    {
        var table = SearchSpace.Table;
        return Accepts(table.Types[state]) && (table is not GrammarTable grammar || wantedCategories.Value[grammar.GetCategory(state)]);
    }

    /// <summary>Whether a finished part has a category that fits to the rest of the formula.</summary>
    private bool AcceptsCategory(ExpressionNode node) => AcceptsCategory(SearchSpace.ResolvedGrammar?.Match(node), position: 0);

    private bool AcceptsCategory(CategoryMatches? matches, int position)
    {
        if (matches is null)
            return true;

        // A crossover asks this for every part of a formula.
        var wanted = wantedCategories.Value;
        for (var category = 0; category < wanted.Length; category++)
        {
            if (wanted[category] && matches.Contains(position, category))
                return true;
        }

        return false;
    }

    /// <summary>Finds the categories with which the rest of the formula follows the grammar. It does not include those that they name.</summary>
    private bool[] FindWantedCategories()
    {
        var grammar = SearchSpace.ResolvedGrammar!;
        var wanted = new bool[grammar.CategoryCount];
        wanted[CompiledGrammar.StartCategory] = true;
        if (Destination is null)
            return wanted;

        var path = new Stack<ExpressionPoint>();
        for (var current = Destination; current.Parent is not null; current = current.Parent)
            path.Push(current);

        var matches = grammar.Match(Destination.Tree.Root);
        var parentPosition = 0;
        foreach (var child in path)
        {
            grammar.AddNamedCategories(wanted);
            var node = child.Parent!.Node;
            int[] childPositions = new int[node.Arity];
            for (var (i, position) = (0, parentPosition + 1); i < node.Arity; i++)
            {
                childPositions[i] = position;
                position += node.GetChild(i).Length;
            }

            var wantedOfChild = new bool[grammar.CategoryCount];
            foreach (var children in grammar.FindSteps(node).Select(index => grammar.Steps[index]).Where(step => wanted[step.Category]).Select(step => step.Children))
            {
                // Only the part itself may change, so the other children must already be what the step needs.
                var fits = children.Index().All(entry => entry.Index == child.ChildIndexValue || matches.Contains(childPositions[entry.Index], entry.Item));
                wantedOfChild[children[child.ChildIndexValue]] |= fits;
            }

            wanted = wantedOfChild;
            parentPosition = childPositions[child.ChildIndexValue];
        }

        return wanted;
    }

    /// <summary>Whether the rest of the formula can calculate with a value of this type, and gives an allowed result.</summary>
    internal bool Accepts(ExpressionType type)
    {
        if (!SearchSpace.HasTypeRestrictions)
            return true;
        if (acceptedTypes.TryGetValue(type, out var isAccepted))
            return isAccepted;

        isAccepted = ancestors.Value is ImmutableArray<Ancestor> known && Accepts(type, known);
        acceptedTypes.Add(type, isAccepted);
        return isAccepted;
    }

    private bool Accepts(ExpressionType type, ImmutableArray<Ancestor> known)
    {
        var value = new InferredValue(type);
        foreach (var (node, childIndex, children) in known)
        {
            children[childIndex] = value;
            if (!inference.TryInfer(node, children, out value))
                return false;
        }

        return SearchSpace.IsAllowedResult(value.Type!.Value);
    }

    /// <summary>
    /// Lists the ancestors from the parent to the root with the types of their children, or returns <see langword="null"/> if
    /// one of the children that stay cannot calculate.
    /// </summary>
    private ImmutableArray<Ancestor>? FindAncestors()
    {
        var found = ImmutableArray.CreateBuilder<Ancestor>();
        for (var current = Destination; current?.Parent is ExpressionPoint parent; current = parent)
        {
            var children = new InferredValue[parent.Node.Arity];
            for (var i = 0; i < children.Length; i++)
            {
                if (i != current.ChildIndexValue && !inference.TryInfer(parent.Node.GetChild(i), out children[i]))
                    return null;
            }

            found.Add(new Ancestor(parent.Node, current.ChildIndexValue, children));
        }

        return found.ToImmutable();
    }

    /// <summary>Puts a new node at this place. A new named parameter gets a random start.</summary>
    private bool TryReplace(ExpressionNode node, IRandomNumberGenerator random, [NotNullWhen(true)] out ExpressionTree? child)
    {
        return TryReplace(ExpressionTree.FromNode(node, random, Destination?.Tree), out child);
    }

    private bool TryReplace(ExpressionNode node, ExpressionTree source, [NotNullWhen(true)] out ExpressionTree? child, bool followsGrammar = false)
    {
        child = null;
        if (!HasFittingSize(node) || !SearchSpace.ContainsNodes(node))
            return false;

        if (Destination is null)
        {
            child = source.Extract(node);
        }
        else
        {
            // Two formulas can only disagree about a named parameter if one of them does not belong to the search space.
            var canDisagree = node.HasSharedParameters && Destination.Tree.Root.HasSharedParameters;
            if (canDisagree && !TraverseRetainedPoints().All(point => SearchSpace.ContainsNode(point.Node)))
                return false;

            child = Destination.Tree.Replace(Destination, node, source);
        }

        if (SearchSpace.ContainsFormula(child, followsGrammar))
            return true;

        child = null;
        return false;
    }

    /// <param name="Node">The ancestor.</param>
    /// <param name="ChildIndex">The child that leads to the place.</param>
    /// <param name="Children">The values of all children, of which the one at <paramref name="ChildIndex"/> changes.</param>
    private readonly record struct Ancestor(ExpressionNode Node, int ChildIndex, InferredValue[] Children);
}
