using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Numerics;
using HEAL.HeuristicLib.Numerics;

namespace HEAL.HeuristicLib.SymbolicRegression;

/// <summary>An immutable symbolic expression: its nodes and the values of its named parameters.</summary>
/// <remarks>
/// <para>
/// An edit identifies an occurrence with an <see cref="ExpressionPoint"/> and returns a new expression, which shares the
/// unaffected nodes. The original keeps its nodes and values.
/// </para>
/// <para>
/// A replacement comes with its own values. For a named parameter, the value of this expression wins if a part that
/// stays uses the name. Otherwise the replacement brings its value. A value is dropped with its last occurrence.
/// </para>
/// <para>
/// Two expressions are equal if their nodes, their constants and the current values of all parameters are. A shared
/// parameter never equals two independent ones.
/// </para>
/// </remarks>
public sealed class ExpressionTree : IEquatable<ExpressionTree>
{
    // Default if the expression has no named parameters. Otherwise ordered by the first occurrence of each name.
    private readonly ImmutableArray<SharedParameterBinding> sharedBindings;
    private int hashCode;

    /// <summary>Creates an expression from nodes without named parameters.</summary>
    internal ExpressionTree(ExpressionNode root)
    {
        Root = root;
    }

    internal ExpressionTree(ExpressionNode root, ImmutableArray<SharedParameterBinding> sharedBindings)
    {
        Root = root;
        this.sharedBindings = sharedBindings.IsEmpty ? default : sharedBindings;
    }

    /// <summary>Creates an expression from manually assembled nodes.</summary>
    /// <exception cref="ArgumentException">
    /// The nodes refer to a named parameter, whose value only a complete expression holds. Use the overload with a random
    /// number generator to start it, or extract the nodes with <see cref="ExpressionPoint.ToExpression"/>.
    /// </exception>
    public static ExpressionTree FromNode(ExpressionNode root)
    {
        if (root.HasSharedParameters)
        {
            var names = GetSharedDeclarations(root).Select(declaration => $"'{declaration.ParameterName}'");
            throw new ArgumentException($"The nodes hold no value for the named parameters {string.Join(", ", names)}. Pass a random number generator to start them, or extract the expression from its source.", nameof(root));
        }

        return new ExpressionTree(root);
    }

    /// <summary>Creates an expression from nodes and gives its named parameters their values.</summary>
    /// <param name="root">The nodes, for example from <see cref="Symbol.CreateNode"/>.</param>
    /// <param name="random">Initializes named parameters that start at a random value, in the order of their first occurrence.</param>
    /// <param name="source">
    /// The expression whose values to reuse, such as the parent of a mutation. A named parameter it does not declare in the
    /// same way starts as declared.
    /// </param>
    /// <exception cref="ArgumentException">The nodes declare a named parameter in different ways.</exception>
    public static ExpressionTree FromNode(ExpressionNode root, IRandomNumberGenerator random, ExpressionTree? source = null)
    {
        if (!root.HasSharedParameters)
            return new ExpressionTree(root);

        var bindings = GetSharedDeclarations(root)
            .Select(declaration => source is not null && source.TryGetSharedBinding(declaration.ParameterName!, out var binding) && binding.Declaration.Equals(declaration)
                ? binding
                : new SharedParameterBinding(declaration, declaration.CreateInitialNumber(random)));
        return new ExpressionTree(root, [.. bindings]);
    }

    public ExpressionNode Root { get; }
    public ExpressionPoint RootPoint => new(this, Root, parent: null, childIndex: -1);
    public int Length => Root.Length;
    public int Depth => Root.Depth;

    internal ImmutableArray<SharedParameterBinding> SharedBindings => sharedBindings.IsDefault ? [] : sharedBindings;

    public IEnumerable<ExpressionNode> TraversePreOrder() => Root.TraversePreOrder();
    public IEnumerable<ExpressionNode> TraversePostOrder() => Root.TraversePostOrder();
    public IEnumerable<ExpressionNode> TraverseBreadthFirst() => Root.TraverseBreadthFirst();

    /// <summary>Compiles this expression for repeated evaluation.</summary>
    /// <param name="optimize">
    /// Whether to fold subtrees that hold only constants and to remove identity operations such as <c>x + 0</c>,
    /// <c>x - 0</c>, <c>x * 1</c> and <c>x / 1</c>.
    /// </param>
    /// <remarks>
    /// Removing an addition or subtraction of zero can change the sign of a zero: <c>x + 0</c> is <c>0</c> when <c>x</c>
    /// is <c>-0</c>, but the optimized expression returns <c>-0</c>. The difference shows only where the sign of zero
    /// matters, such as in <c>1 / (x + 0)</c>. Compile without optimization to keep every operation as written.
    /// </remarks>
    public CompiledExpression Compile(bool optimize = true)
    {
        return ExpressionCompiler.Compile(this, optimize);
    }

    /// <summary>Returns the expression with the occurrence at <paramref name="point"/> replaced.</summary>
    /// <exception cref="ArgumentException">Both expressions declare a named parameter differently.</exception>
    public ExpressionTree Replace(ExpressionPoint point, ExpressionTree replacement) => Replace(point, replacement.Root, replacement);

    /// <summary>Returns the expression with the occurrence at <paramref name="point"/> replaced by one from the same or another expression.</summary>
    /// <inheritdoc cref="Replace(ExpressionPoint, ExpressionTree)"/>
    public ExpressionTree Replace(ExpressionPoint point, ExpressionPoint donor) => Replace(point, donor.Node, donor.Tree);

    /// <summary>Returns the expression with several occurrences replaced at once. None of them may contain another.</summary>
    /// <remarks>If several replacements bring a value for the same new name, the first of them wins.</remarks>
    /// <inheritdoc cref="Replace(ExpressionPoint, ExpressionTree)"/>
    public ExpressionTree ReplaceMany(IEnumerable<(ExpressionPoint Point, ExpressionTree Replacement)> replacements) =>
        ReplaceMany([.. replacements]);

    public ExpressionTree WithVariable(ExpressionPoint point, VariableSymbol symbol, string variableName) =>
        Replace(point, new ExpressionTree(symbol.CreateNode(variableName)));

    /// <summary>Returns the expression with the occurrence at <paramref name="point"/> replaced by a fixed value.</summary>
    public ExpressionTree WithConstant<T>(ExpressionPoint point, ConstantSymbol<T> symbol)
        where T : struct =>
        Replace(point, new ExpressionTree(symbol.CreateNode()));

    /// <summary>Returns all adjustable numbers with their current values. Each shared number appears once.</summary>
    /// <remarks>
    /// The order follows the nodes from the root, each before its children, and is the order of every list of values. A
    /// shared number counts at its first occurrence.
    /// </remarks>
    public ValueArray<ExpressionParameter> GetParameters()
    {
        var layout = new ParameterLayout(this);
        return Enumerable.Range(0, layout.Coordinates.Count).Select(layout.CreateEntry).ToValueArray();
    }

    /// <summary>Returns the adjustable numbers of one type, <see cref="int"/> or <see cref="double"/>, in the same order.</summary>
    /// <inheritdoc cref="GetParameters()"/>
    public ValueArray<ExpressionParameter<T>> GetParameters<T>()
        where T : struct, INumber<T>, IMinMaxValue<T> =>
        GetParameters().OfType<ExpressionParameter<T>>().ToValueArray();

    /// <summary>Returns the parameter that the whole expression shares under <paramref name="name"/>.</summary>
    /// <remarks>Read a parameter inside an occurrence of a defined function with <see cref="ExpressionPoint.GetParameter"/>.</remarks>
    /// <exception cref="ArgumentException">The expression has no shared parameter of this name.</exception>
    public ExpressionParameter GetParameter(string name) =>
        TryGetParameter(name, out var parameter) ? parameter : throw new ArgumentException($"The expression has no shared parameter '{name}'.", nameof(name));

    /// <summary>Returns the shared parameter of type <see cref="int"/> or <see cref="double"/>.</summary>
    /// <inheritdoc cref="GetParameter(string)"/>
    /// <exception cref="ArgumentException">The expression has no shared parameter of this name and type.</exception>
    public ExpressionParameter<T> GetParameter<T>(string name)
        where T : struct, INumber<T>, IMinMaxValue<T> =>
        GetParameter(name).As<T>();

    public bool TryGetParameter(string name, [NotNullWhen(true)] out ExpressionParameter? parameter)
    {
        var layout = new ParameterLayout(this);
        parameter = layout.TryGetSharedIndex(name, out var index) ? layout.CreateEntry(index) : null;
        return parameter is not null;
    }

    /// <summary>Returns the expression with another value for the parameter it shares under <paramref name="name"/>.</summary>
    /// <exception cref="ArgumentException">
    /// The expression has no shared parameter of this name, or the value is not valid for it.
    /// </exception>
    public ExpressionTree WithParameter(string name, double value) => WithNumbers([(GetParameter(name), value)]);

    /// <summary>Returns the expression with another value for the parameter inside one occurrence.</summary>
    /// <param name="point">
    /// An occurrence of a defined function that declares the parameter, or an occurrence of the shared parameter itself.
    /// </param>
    /// <param name="name">The name of the parameter.</param>
    /// <param name="value">The new value.</param>
    /// <exception cref="ArgumentException">
    /// The point belongs to another expression, the occurrence has no parameter of this name, or the value is not valid for it.
    /// </exception>
    public ExpressionTree WithParameter(ExpressionPoint point, string name, double value)
    {
        ThrowIfForeign(point, nameof(point));
        return WithNumbers([(point.GetParameter(name), value)]);
    }

    /// <summary>Returns the expression with another value for one parameter.</summary>
    /// <exception cref="ArgumentException">The parameter was read from another expression, or the value is not valid for it.</exception>
    public ExpressionTree WithParameter<T>(ExpressionParameter<T> parameter, T value)
        where T : struct, INumber<T>, IMinMaxValue<T> =>
        WithParameterValues([parameter], [value]);

    /// <summary>Returns the expression with other values for all its <see cref="double"/> parameters.</summary>
    /// <param name="values">One value per entry of <see cref="GetParameters{T}"/>, in the same order.</param>
    /// <exception cref="ArgumentException">The number of values differs, or a value is not valid for its parameter.</exception>
    public ExpressionTree WithParameterValues(ReadOnlySpan<double> values) => WithParameterValues(GetParameters<double>(), values);

    /// <summary>Returns the expression with other values for the given parameters. An invalid value rejects the whole edit.</summary>
    /// <exception cref="ArgumentException">
    /// The number of values differs, a parameter was read from another expression or appears twice, or a value is not
    /// valid for its parameter.
    /// </exception>
    public ExpressionTree WithParameterValues<T>(IReadOnlyList<ExpressionParameter<T>> parameters, ReadOnlySpan<T> values)
        where T : struct, INumber<T>, IMinMaxValue<T>
    {
        if (values.Length != parameters.Count)
            throw new ArgumentException($"Expected {parameters.Count} parameter values but received {values.Length}.", nameof(values));

        var edits = new (ExpressionParameter, double)[values.Length];
        for (var i = 0; i < edits.Length; i++)
            edits[i] = (parameters[i], double.CreateChecked(values[i]));

        return WithNumbers(edits);
    }

    internal ExpressionTree WithNumbers(IReadOnlyList<(ExpressionParameter Parameter, double Value)> edits)
    {
        if (edits.Count == 0)
            return this;

        var layout = new ParameterLayout(this);
        var values = layout.Coordinates.Select(coordinate => coordinate.Value).ToArray();
        var isEdited = new bool[values.Length];
        foreach (var (parameter, value) in edits)
        {
            if (!ReferenceEquals(parameter.Expression, this))
                throw new ArgumentException($"The entry '{parameter}' was read from another expression. Read the parameters again after an edit.");
            if (isEdited[parameter.Index])
                throw new ArgumentException($"The parameter '{parameter}' is set more than once.");
            if (!parameter.Symbol.IsValidNumber(value))
                throw new ArgumentException($"{parameter.Symbol.Description} does not allow the value {value.ToString(CultureInfo.InvariantCulture)}. {parameter.Symbol.ValidValues}");

            isEdited[parameter.Index] = true;
            values[parameter.Index] = parameter.Symbol.ToStoredNumber(value);
        }

        return layout.WithValues(values);
    }

    /// <summary>Replaces an occurrence by a node of <paramref name="source"/>, which holds the values of its named parameters.</summary>
    internal ExpressionTree Replace(ExpressionPoint point, ExpressionNode replacement, ExpressionTree source)
    {
        ThrowIfForeign(point, nameof(point));
        if (Root.HasSharedParameters || replacement.HasSharedParameters)
            return ReplaceWithSharedParameters(point, replacement, source);
        if (point.Node.Equals(replacement))
            return this;

        return new ExpressionTree(ReplaceNode(point, replacement));
    }

    /// <summary>
    /// Returns the expression with other data at the given occurrences. Each new node keeps the symbol and the children
    /// of its occurrence, so one occurrence may lie inside another.
    /// </summary>
    internal ExpressionTree WithNodeData(IReadOnlyList<(ExpressionPoint Point, ExpressionNode Node)> changes)
    {
        if (changes.Count == 0)
            return this;
        if (changes.Count == 1)
            return new ExpressionTree(ReplaceNode(changes[0].Point, changes[0].Node), SharedBindings);

        var patch = new PatchNode();
        foreach (var (point, node) in changes)
            FindPatch(patch, point, out _).Replacement = node;

        return new ExpressionTree(ApplyPatch(Root, patch), SharedBindings);
    }

    private ExpressionTree ReplaceMany(ImmutableArray<(ExpressionPoint Point, ExpressionTree Replacement)> replacements)
    {
        if (replacements.IsEmpty)
            return this;

        var patch = new PatchNode();
        foreach (var (point, replacement) in replacements)
        {
            ThrowIfForeign(point, nameof(replacements));
            AddPatch(patch, point, replacement.Root, nameof(replacements));
        }

        var root = ApplyPatch(Root, patch);
        if (!Root.HasSharedParameters && !root.HasSharedParameters)
            return Root.Equals(root) ? this : new ExpressionTree(root);

        var retainedNames = new HashSet<string>(StringComparer.Ordinal);
        AddRetainedNames(Root, patch, retainedNames);
        return Reconcile(root, retainedNames, replacements.Select(replacement => replacement.Replacement));
    }

    /// <summary>Returns an occurrence with the values it needs as an expression of its own.</summary>
    internal ExpressionTree Extract(ExpressionNode node)
    {
        if (!node.HasSharedParameters)
            return new ExpressionTree(node);

        return new ExpressionTree(node, [.. GetSharedDeclarations(node).Select(declaration => GetSharedBinding(declaration.ParameterName!))]);
    }

    /// <summary>Returns the current number of a constant or parameter, or <see langword="null"/> for any other node.</summary>
    internal double? GetNumber(ExpressionNode node) => node.Symbol switch
    {
        IConstantSymbol constant => constant.Number,
        IParameterSymbol { ParameterName: string name } => GetSharedValue(name),
        IParameterSymbol parameter => parameter.GetValue(node),
        _ => null
    };

    internal double GetSharedValue(string name) => GetSharedBinding(name).Value;

    private SharedParameterBinding GetSharedBinding(string name) =>
        TryGetSharedBinding(name, out var binding) ? binding : throw new InvalidOperationException($"The expression holds no value for the named parameter '{name}'.");

    private bool TryGetSharedBinding(string name, out SharedParameterBinding binding)
    {
        binding = SharedBindings.FirstOrDefault(candidate => string.Equals(candidate.Name, name, StringComparison.Ordinal));
        return binding.Declaration is not null;
    }

    private ExpressionTree ReplaceWithSharedParameters(ExpressionPoint point, ExpressionNode replacement, ExpressionTree source)
    {
        var retainedNames = new HashSet<string>(StringComparer.Ordinal);
        for (var current = point; current.Parent is ExpressionPoint parent; current = parent)
        {
            for (var i = 0; i < parent.Node.Arity; i++)
            {
                if (i != current.ChildIndexValue)
                    AddNames(parent.Node.GetChild(i), retainedNames);
            }
        }

        return Reconcile(ReplaceNode(point, replacement), retainedNames, [source]);
    }

    private ExpressionTree Reconcile(ExpressionNode root, HashSet<string> retainedNames, IEnumerable<ExpressionTree> sources)
    {
        var bindings = ImmutableArray.CreateBuilder<SharedParameterBinding>();
        foreach (var declaration in GetSharedDeclarations(root))
        {
            var name = declaration.ParameterName!;
            bindings.Add(retainedNames.Contains(name)
                ? GetSharedBinding(name)
                : sources.First(source => source.TryGetSharedBinding(name, out _)).GetSharedBinding(name));
        }

        // Equal nodes can still hold another value, so the values are compared as well.
        var changed = new ExpressionTree(root, bindings.ToImmutable());
        return Equals(changed) ? this : changed;
    }

    /// <summary>Returns the named parameters in the order of their first occurrence.</summary>
    /// <exception cref="ArgumentException">Two declarations use one name.</exception>
    internal static IReadOnlyList<IParameterSymbol> GetSharedDeclarations(ExpressionNode root)
    {
        var declarations = new List<IParameterSymbol>();
        foreach (var node in GetSharedOccurrences(root))
        {
            var declaration = (IParameterSymbol)node.Symbol;
            var known = declarations.Find(other => string.Equals(other.ParameterName, declaration.ParameterName, StringComparison.Ordinal));
            if (known is null)
                declarations.Add(declaration);
            else if (!known.Equals(declaration))
                throw new ArgumentException(known.DescribeDifference(declaration));
        }

        return declarations;
    }

    private static IEnumerable<ExpressionNode> GetSharedOccurrences(ExpressionNode node)
    {
        if (!node.HasSharedParameters)
            yield break;
        if (node.Arity == 0)
            yield return node;

        for (var i = 0; i < node.Arity; i++)
        {
            foreach (var occurrence in GetSharedOccurrences(node.GetChild(i)))
                yield return occurrence;
        }
    }

    private static void AddNames(ExpressionNode node, HashSet<string> names) =>
        names.UnionWith(GetSharedOccurrences(node).Select(occurrence => ((IParameterSymbol)occurrence.Symbol).ParameterName!));

    private static void AddRetainedNames(ExpressionNode node, PatchNode? patch, HashSet<string> names)
    {
        if (patch is null)
        {
            AddNames(node, names);
            return;
        }

        if (patch.Replacement is not null)
            return;

        for (var i = 0; i < node.Arity; i++)
            AddRetainedNames(node.GetChild(i), patch.Children?.GetValueOrDefault(i), names);
    }

    private static ExpressionNode ReplaceNode(ExpressionPoint point, ExpressionNode replacement)
    {
        var current = point;
        var updated = replacement;
        while (current.Parent is not null)
        {
            updated = current.Parent.Node.WithChild(current.ChildIndexValue, updated);
            current = current.Parent;
        }

        return updated;
    }

    private void ThrowIfForeign(ExpressionPoint point, string parameterName)
    {
        if (!ReferenceEquals(point.Tree, this))
            throw new ArgumentException("The expression point belongs to a different tree.", parameterName);
    }

    internal ExpressionPoint GetPoint(int index)
    {
        if (index < 0 || index >= Length)
            throw new ArgumentOutOfRangeException(nameof(index));

        return FindPoint(RootPoint, index);
    }

    public bool Equals(ExpressionTree? other)
    {
        if (other is null)
            return false;

        return ReferenceEquals(this, other) || ((ReferenceEquals(Root, other.Root) || Root.Equals(other.Root)) && SharedBindings.SequenceEqual(other.SharedBindings));
    }

    public override bool Equals(object? obj) => obj is ExpressionTree other && Equals(other);

#pragma warning disable S2328 // The cached number depends only on immutable data, and concurrent calls compute the same one.
    public override int GetHashCode()
    {
        if (hashCode != 0)
            return hashCode;

        var hash = new HashCode();
        hash.Add(Root);
        foreach (var binding in SharedBindings)
            hash.Add(binding.Value, ExactValueComparer<double>.Instance);

        return hashCode = hash.ToHashCode();
    }
#pragma warning restore S2328

    public static bool operator ==(ExpressionTree? left, ExpressionTree? right) => Equals(left, right);

    public static bool operator !=(ExpressionTree? left, ExpressionTree? right) => !Equals(left, right);

    private static ExpressionPoint FindPoint(ExpressionPoint point, int index)
    {
        if (index == 0)
            return point;

        index--;
        for (var i = 0; i < point.Node.Arity; i++)
        {
            var child = point.Node.GetChild(i);
            if (index < child.Length)
                return FindPoint(point.Child(i), index);

            index -= child.Length;
        }

        throw new InvalidOperationException("The expression node metadata is inconsistent with its children.");
    }

    private static void AddPatch(PatchNode root, ExpressionPoint point, ExpressionNode replacement, string parameterName)
    {
        var patch = FindPatch(root, point, out var isInsideReplacement);
        if (patch.Replacement is not null)
            throw new ArgumentException("An expression point must not be replaced more than once.", parameterName);
        if (isInsideReplacement || patch.Children is not null)
            throw new ArgumentException("Replacements must not overlap.", parameterName);

        patch.Replacement = replacement;
    }

    private static PatchNode FindPatch(PatchNode root, ExpressionPoint point, out bool isInsideReplacement)
    {
        Span<int> childIndices = StackAllocation.Fits<int>(point.Depth)
            ? stackalloc int[point.Depth]
            : new int[point.Depth];

        var current = point;
        for (var i = point.Depth - 1; i >= 0; i--)
        {
            childIndices[i] = current.ChildIndexValue;
            current = current.Parent!;
        }

        var patch = root;
        isInsideReplacement = false;
        foreach (var childIndex in childIndices)
        {
            isInsideReplacement |= patch.Replacement is not null;
            patch.Children ??= new Dictionary<int, PatchNode>();
            if (!patch.Children.TryGetValue(childIndex, out var childPatch))
            {
                childPatch = new PatchNode();
                patch.Children.Add(childIndex, childPatch);
            }

            patch = childPatch;
        }

        return patch;
    }

    private static ExpressionNode ApplyPatch(ExpressionNode original, PatchNode patch)
    {
        // A replacement with changes below it has the children of the original.
        var node = patch.Replacement ?? original;
        if (patch.Children is null)
            return node;

        var updatedChildren = new ExpressionNode[original.Arity];
        for (var i = 0; i < updatedChildren.Length; i++)
        {
            var child = original.GetChild(i);
            var updatedChild = patch.Children.TryGetValue(i, out var childPatch) ? ApplyPatch(child, childPatch) : child;
            updatedChildren[i] = child.Equals(updatedChild) ? child : updatedChild;
        }

        return node.WithChildren(updatedChildren);
    }

    private sealed class PatchNode
    {
        internal ExpressionNode? Replacement { get; set; }
        internal Dictionary<int, PatchNode>? Children { get; set; }
    }
}
