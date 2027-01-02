using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Numerics;
using HEAL.HeuristicLib.MachineLearning;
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
    private int hashCode;

    internal ExpressionTree(ExpressionNode root, SharedParameters sharedParameters = default)
    {
        Root = root;
        SharedParameters = sharedParameters;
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
            var names = SharedParameters.GetUses(root).SelectMany(symbol => symbol.SharedDeclarations).Select(declaration => $"'{declaration.ParameterName}'").Distinct();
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
        return root.HasSharedParameters
            ? StartSharedParameters(root, random, source)
            : new ExpressionTree(root);
    }

    // A method of its own, because the lambda expression costs an allocation even where it is not used.
    private static ExpressionTree StartSharedParameters(ExpressionNode root, IRandomNumberGenerator random, ExpressionTree? source)
    {
        return FromNode(root, declaration => declaration.CreateInitialNumber(random), source);
    }

    /// <param name="root">The nodes.</param>
    /// <param name="getStart">Returns the value of a named parameter that the source does not declare in the same way.</param>
    /// <param name="source">The expression whose values to reuse.</param>
    internal static ExpressionTree FromNode(ExpressionNode root, Func<ParameterSymbol, double> getStart, ExpressionTree? source)
    {
        var known = source is null ? default : source.SharedParameters;
        return new ExpressionTree(root, SharedParameters.Create(root, declaration =>
            known.TryGet(declaration.ParameterName, out var parameter) && parameter.Declaration.Equals(declaration) ? parameter.Value : getStart(declaration)));
    }

    public ExpressionNode Root { get; }
    public ExpressionPoint RootPoint => new(this, Root, parent: null, childIndex: -1);
    public int Length => Root.Length;
    public int Depth => Root.Depth;

    internal SharedParameters SharedParameters { get; }

    public IEnumerable<ExpressionNode> TraversePreOrder() => Root.TraversePreOrder();
    public IEnumerable<ExpressionNode> TraversePostOrder() => Root.TraversePostOrder();
    public IEnumerable<ExpressionNode> TraverseBreadthFirst() => Root.TraverseBreadthFirst();

    /// <summary>Compiles this expression for repeated evaluation. Every variable is one <see cref="double"/> per row.</summary>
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

    /// <summary>Compiles this expression for repeated evaluation of tables with the columns of <paramref name="schema"/>.</summary>
    /// <param name="schema">The columns with their element types and shapes. The expression need not read all of them.</param>
    /// <param name="optimize"><inheritdoc cref="Compile(bool)" path="/param[@name='optimize']"/></param>
    /// <remarks>
    /// <para>
    /// Expressions calculate with <see cref="double"/>, <see cref="int"/> and <see cref="bool"/>. Integers alone give an
    /// integer if the function has an integer form, such as an addition or a maximum. The user guide marks these functions.
    /// All others convert integers to <see cref="double"/>, as does another operand of that type. Boolean values are
    /// converted only by <see cref="ExpressionDraft.ToFloat64"/> and <see cref="ExpressionDraft.ToInt32"/>.
    /// </para>
    /// <para>
    /// Two arrays combine as in NumPy: the last dimensions are aligned, and a dimension of length 1 expands. This concerns
    /// only the value of a single row, never the number of rows.
    /// </para>
    /// <para>For the effect of the optimization on the sign of a zero, see <see cref="Compile(bool)"/>.</para>
    /// </remarks>
    /// <exception cref="ArgumentException">The schema lacks a column, or a column has an element type that expressions do not support.</exception>
    /// <exception cref="InvalidOperationException">A function cannot calculate with the types or shapes of its inputs.</exception>
    public CompiledExpression Compile(DataSchema schema, bool optimize = true)
    {
        return ExpressionCompiler.Compile(this, schema, nameof(schema), optimize);
    }

    /// <summary>Compiles this expression for repeated evaluation of tables with the same columns as <paramref name="data"/>.</summary>
    /// <param name="data">A table whose columns have the needed element types and shapes. Its values do not matter.</param>
    /// <param name="optimize"><inheritdoc cref="Compile(bool)" path="/param[@name='optimize']"/></param>
    /// <inheritdoc cref="Compile(DataSchema, bool)"/>
    public CompiledExpression Compile(DataFrame data, bool optimize = true)
    {
        return ExpressionCompiler.Compile(this, data.Schema, nameof(data), optimize);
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
        where T : struct, IEquatable<T>
    {
        return Replace(point, new ExpressionTree(symbol.CreateNode()));
    }

    /// <summary>Returns all adjustable numbers with their current values. Each shared number appears once.</summary>
    /// <remarks>
    /// The order follows the nodes from the root, each before its children, and is the order of every list of values. A
    /// shared number counts at its first occurrence.
    /// </remarks>
    public ValueArray<ExpressionParameter> GetParameters() => new ParameterList(this).Entries.ToValueArray();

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
        parameter = new ParameterList(this).FindShared(name);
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
        where T : struct, INumber<T>, IMinMaxValue<T> =>
        WithParameterValues(parameters, values, new ParameterList(this));

    /// <inheritdoc cref="WithParameterValues{T}(IReadOnlyList{ExpressionParameter{T}}, ReadOnlySpan{T})"/>
    /// <param name="parameters">The parameters to change.</param>
    /// <param name="values">Their new values.</param>
    /// <param name="parameterList">All adjustable numbers of this expression.</param>
    internal ExpressionTree WithParameterValues<T>(
        IReadOnlyList<ExpressionParameter<T>> parameters, ReadOnlySpan<T> values, ParameterList parameterList)
        where T : struct, INumber<T>, IMinMaxValue<T>
    {
        if (values.Length != parameters.Count)
            throw new ArgumentException($"Expected {parameters.Count} parameter values but received {values.Length}.", nameof(values));

        var edits = new (ExpressionParameter, double)[values.Length];
        for (var i = 0; i < edits.Length; i++)
            edits[i] = (parameters[i], double.CreateChecked(values[i]));

        return WithNumbers(edits, parameterList);
    }

    internal ExpressionTree WithNumbers(IReadOnlyList<(ExpressionParameter Parameter, double Value)> edits) =>
        WithNumbers(edits, new ParameterList(this));

    private ExpressionTree WithNumbers(IReadOnlyList<(ExpressionParameter Parameter, double Value)> edits, ParameterList parameters)
    {
        if (edits.Count == 0)
            return this;

        var values = parameters.Entries.Select(entry => entry.Number).ToArray();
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

        return parameters.WithValues(values);
    }

    /// <summary>Replaces an occurrence by a node of <paramref name="source"/>, which holds the values of its named parameters.</summary>
    internal ExpressionTree Replace(ExpressionPoint point, ExpressionNode replacement, ExpressionTree source)
    {
        ThrowIfForeign(point, nameof(point));
        if (Root.HasSharedParameters || replacement.HasSharedParameters)
            return WithReplacedParts(ReplaceNode(point, replacement), GetRemainingSymbols(point), [source.SharedParameters]);
        if (point.Node.IsSameFormula(replacement))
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
            return new ExpressionTree(ReplaceNode(changes[0].Point, changes[0].Node), SharedParameters);

        var patch = new PatchNode();
        foreach (var (point, node) in changes)
            FindPatch(patch, point, out _).Replacement = node;

        return new ExpressionTree(ApplyPatch(Root, patch), SharedParameters);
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
            return Root.IsSameFormula(root) ? this : new ExpressionTree(root);

        var donors = replacements.Select(replacement => replacement.Replacement.SharedParameters).ToArray();
        return WithReplacedParts(root, GetRemainingSymbols(Root, patch), donors);
    }

    /// <summary>Returns an occurrence with the values it needs as an expression of its own.</summary>
    internal ExpressionTree Extract(ExpressionNode node)
    {
        if (!node.HasSharedParameters)
            return new ExpressionTree(node);

        return new ExpressionTree(node, SharedParameters.Extract(node));
    }

    /// <summary>Returns the current number of a constant or parameter, or <see langword="null"/> for any other node.</summary>
    internal double? GetNumber(ExpressionNode node)
    {
        return node.Symbol switch
        {
            ConstantSymbol constant => constant.Number,
            ParameterSymbol { ParameterName: string name } => SharedParameters.GetValue(name),
            ParameterSymbol parameter => parameter.GetStoredNumber(node),
            _ => null
        };
    }

    private ExpressionTree WithReplacedParts(
        ExpressionNode root, IEnumerable<Symbol> remainingSymbols, IReadOnlyList<SharedParameters> donors)
    {
        // Equal nodes can still hold another value, so the values are compared as well.
        var changed = new ExpressionTree(root, SharedParameters.Edit(root, remainingSymbols, donors));
        return Equals(changed) ? this : changed;
    }

    /// <summary>Returns the symbols above and beside <paramref name="point"/> that refer to named parameters, and some others.</summary>
    private static IEnumerable<Symbol> GetRemainingSymbols(ExpressionPoint point)
    {
        for (var current = point; current.Parent is ExpressionPoint parent; current = parent)
        {
            yield return parent.Node.Symbol;
            for (var i = 0; i < parent.Node.Arity; i++)
            {
                if (i == current.ChildIndexValue)
                    continue;

                foreach (var symbol in SharedParameters.GetUses(parent.Node.GetChild(i)))
                    yield return symbol;
            }
        }
    }

    /// <summary>Returns the same symbols if a patch replaces several parts.</summary>
    private static IEnumerable<Symbol> GetRemainingSymbols(ExpressionNode root, PatchNode rootPatch)
    {
        var open = new Stack<(ExpressionNode Node, PatchNode? Patch)>([(root, rootPatch)]);
        while (open.TryPop(out var entry))
        {
            var (node, patch) = entry;
            if (patch is null)
            {
                foreach (var symbol in SharedParameters.GetUses(node))
                    yield return symbol;
                continue;
            }

            if (patch.Replacement is not null)
                continue;

            yield return node.Symbol;
            for (var i = 0; i < node.Arity; i++)
                open.Push((node.GetChild(i), patch.Children?.GetValueOrDefault(i)));
        }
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

        var point = RootPoint;
        while (index > 0)
            point = FindChild(point, ref index);

        return point;
    }

    /// <summary>Finds the child that contains a later position, which then counts from this child.</summary>
    private static ExpressionPoint FindChild(ExpressionPoint point, ref int index)
    {
        index--;
        for (var i = 0; i < point.Node.Arity; i++)
        {
            var length = point.Node.GetChild(i).Length;
            if (index < length)
                return point.Child(i);

            index -= length;
        }

        throw new InvalidOperationException("The expression node metadata is inconsistent with its children.");
    }

    public bool Equals(ExpressionTree? other)
    {
        if (other is null)
            return false;

        return ReferenceEquals(this, other)
            || ((ReferenceEquals(Root, other.Root) || Root.IsSameFormula(other.Root)) && SharedParameters.Equals(other.SharedParameters));
    }

    public override bool Equals(object? obj) => obj is ExpressionTree other && Equals(other);

#pragma warning disable S2328 // The cached number depends only on immutable data, and concurrent calls compute the same one.
    public override int GetHashCode()
    {
        if (hashCode != 0)
            return hashCode;

        var hash = new HashCode();
        hash.Add(Root);
        foreach (var parameter in SharedParameters.Items)
            hash.Add(parameter.Value, ExactValueComparer<double>.Instance);

        return hashCode = hash.ToHashCode();
    }
#pragma warning restore S2328

    public static bool operator ==(ExpressionTree? left, ExpressionTree? right) => Equals(left, right);

    public static bool operator !=(ExpressionTree? left, ExpressionTree? right) => !Equals(left, right);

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

    private static ExpressionNode ApplyPatch(ExpressionNode root, PatchNode rootPatch)
    {
        // Every patch comes after the one above it, so the way back finds the children finished.
        var visited = new List<(ExpressionNode Original, PatchNode Patch)> { (root, rootPatch) };
        for (var i = 0; i < visited.Count; i++)
        {
            var (original, patch) = visited[i];
            if (patch.Children is null)
                continue;

            foreach (var (child, childPatch) in patch.Children)
                visited.Add((original.GetChild(child), childPatch));
        }

        for (var i = visited.Count - 1; i >= 0; i--)
        {
            var (original, patch) = visited[i];
            var node = patch.Replacement is ExpressionNode replacement && !replacement.IsSameFormula(original) ? replacement : original;
            if (patch.Children is not null)
            {
                // A replacement with changes below it has the children of the original.
                var children = new ExpressionNode[original.Arity];
                for (var child = 0; child < children.Length; child++)
                    children[child] = patch.Children.TryGetValue(child, out var childPatch) ? childPatch.Result! : original.GetChild(child);
                node = node.WithChildren(children);
            }

            patch.Result = node;
        }

        return rootPatch.Result!;
    }

    private sealed class PatchNode
    {
        internal ExpressionNode? Replacement { get; set; }
        internal Dictionary<int, PatchNode>? Children { get; set; }

        /// <summary>The node with all changes at and below it.</summary>
        internal ExpressionNode? Result { get; set; }
    }
}
