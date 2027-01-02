using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;

namespace HEAL.HeuristicLib.SymbolicRegression;

/// <summary>Builds a formula or a part of one step by step and offers only what still fits.</summary>
/// <remarks>
/// <para>
/// It starts with one pending <see cref="Position"/>. Each expansion gives a position its symbol and its data and adds
/// pending positions for the children. The order is free. If nothing is pending, <see cref="TryBuild"/> returns the part.
/// </para>
/// <para>
/// A method that starts with <c>Try</c> returns <see langword="false"/> if something does not fit, and then changes nothing.
/// An expansion fits only if types, length, depth and the grammar together allow to complete the part with the symbols of the
/// search space. A later expansion or <see cref="TryBuild"/> can still fail, because nobody knows before which values a symbol
/// with data of its own draws and how much the whole formula has to calculate.
/// </para>
/// <para>
/// The rules of the search space see every expansion and can reject it. What they reject is really impossible, but they
/// need not find every dead end. So with rules, a later step can fail as well. If a rule throws an exception, the builder
/// takes the expansion back first.
/// </para>
/// <para>
/// With a grammar, a chosen symbol, value or formula keeps every production that fits. A random expansion decides for one.
/// It starts with the ancestors that are still open, from the top. If a position can belong to several categories, each that
/// can be completed has the same chance. Then the weights of the productions decide. <see cref="TryUndo"/> takes these
/// decisions back as well.
/// </para>
/// <para>
/// A caller who needs more than one step that fits can pass a <c>tryContinue</c> to the random expansion. If it returns
/// <see langword="false"/>, the builder takes back the step and everything after it, and draws one of the remaining
/// alternatives. So nobody has to undo anything there, and a step that leads nowhere changes no share of the others.
/// </para>
/// <para>
/// Arrays can have very many types. The search looks at 256 types, at up to 64 lengths for each dimension of an array, fewer
/// with many arrays, and at 4,096 combinations of types for each function. Random choices and <see cref="GetAllowedSymbols"/>
/// stay within them. Without a grammar, a chosen symbol, value or formula with another type also fits, unless a position that
/// is still pending needs such a type as well. With a grammar, the limits hold for each category and each node of a pattern,
/// and nothing beyond them fits here, although <see cref="ExpressionPlacement"/> allows the finished formula.
/// </para>
/// <para>
/// A symbol draws its data, such as the position of an element, for children of certain types. They then need these types.
/// Data that a caller chooses allow every type with which the symbol can calculate.
/// </para>
/// <para>
/// A position of another builder, one that <see cref="TryUndo"/> has removed and one that is not pending are errors, as are
/// other wrong arguments.
/// </para>
/// </remarks>
public sealed class ExpressionTreeBuilder
{
    private const string RemovedMessage = "The position no longer exists, because the expansion above it was undone.";

    private const int MaximumDataAttempts = 2;

    // No length limit allows a type that does not fit.
    private const int Forbidden = int.MinValue;

    private readonly ExpressionPlacement placement;
    private readonly ExpressionTreeSearchSpace searchSpace;
    private readonly StateTable table;
    private readonly GrammarTable? grammar;
    private readonly TypeInference inference;
    private readonly int maximumDepth;
    private readonly bool isExactDepth;
    private readonly int maximumLength;
    private readonly int? targetLength;

    // The states of the table that fit to the place of the part.
    private readonly bool[] isAccepted;

    // The type of each state of the table. Without a grammar, a state is a type, and others that this part needs follow.
    private readonly List<ExpressionType> types;

    private readonly List<Position> pending;
    private readonly List<Edit> edits = [];

    // While a caller goes on with a step, only the later edits are theirs to undo.
    private int fixedEditCount;

    // What every change of a state has replaced. An undo goes back from the end.
    private readonly List<(Position Position, PositionState State)> replacedStates = [];
    private readonly Dictionary<string, double> sharedValues = new(StringComparer.Ordinal);

    internal ExpressionTreeBuilder(ExpressionPlacement placement, LeafDepth? leafDepth, int? targetLength)
    {
        this.placement = placement;
        this.targetLength = targetLength;
        searchSpace = placement.SearchSpace;
        table = searchSpace.Table;
        grammar = table as GrammarTable;
        inference = new TypeInference(searchSpace.Types.VariableTypes);
        types = [.. table.Types];
        isAccepted = [.. Enumerable.Range(0, table.Types.Count).Select(placement.AcceptsState)];
        maximumLength = placement.MaximumLength;
        isExactDepth = leafDepth?.IsExact == true;

        // A part has at least as many nodes as its depth. Without any depth, nothing fits.
        var allowedDepth = Math.Min(placement.MaximumDepth, placement.MaximumLength);
        var depth = leafDepth?.Depth ?? allowedDepth;
        maximumDepth = isExactDepth && depth > allowedDepth ? 0 : Math.Min(depth, allowedDepth);
        Root = new Position(this, parent: null, childIndex: 0, GetLevel(maximumDepth).ByState);
        pending = [Root];
    }

    /// <summary>Gets the position of the whole part.</summary>
    public Position Root { get; }

    /// <summary>Gets the positions without a symbol, from left to right. The list follows every change.</summary>
    public IReadOnlyList<Position> Pending => pending;

    /// <summary>Gets the length of the shortest part that can still result, or <see cref="int.MaxValue"/> if none can.</summary>
    public int ProjectedMinimumLength => Root.MinimumLength;

    /// <summary>Returns the symbols that fit to a pending position, each once and in the order of the search space.</summary>
    /// <param name="position">The position.</param>
    /// <param name="arity">The number of children, or <see langword="null"/> for any number.</param>
    /// <remarks>
    /// Types, length, depth and the grammar are exact within the limits of this class. Of the rules, it only takes those into
    /// account that reject the symbol at once, so a symbol of the list can still lead to a dead end. Rules cannot judge a symbol
    /// that draws data of its own, so it stays in the list. If a pattern takes any parameter, one with bounds also matches it,
    /// but only the parameter of the pattern is in the list.
    /// </remarks>
    public IReadOnlyList<Symbol> GetAllowedSymbols(Position position, int? arity = null)
    {
        ThrowIfNotPending(position);
        var place = FindPlace(position);
        var allowed = FindAllowed(place)
            .Where(choice => (arity is null || table.GetSymbol(choice).Arity == arity) && IsAcceptedByRules(place, choice))
            .Select(table.GetSymbol)
            .ToHashSet();
        return [.. searchSpace.Symbols.Where(allowed.Remove)];
    }

    /// <summary>Returns the variables of a symbol that fit to a pending position.</summary>
    /// <remarks>It leaves out a variable that a rule rejects at once. A later step can still fail because of a rule.</remarks>
    public IReadOnlyList<string> GetAllowedVariableNames(Position position, VariableSymbol symbol)
    {
        ThrowIfNotPending(position);
        return CanBeVariable(position, symbol) ? [.. GetAllowedVariableNames(FindPlace(position), symbol)] : [];
    }

    /// <summary>Gives a position a symbol without drawing a random number.</summary>
    /// <returns>
    /// Whether the symbol fits. It never does if it needs data that only a value or a random draw can give, such as the name
    /// of a variable or a number with a random start.
    /// </returns>
    public bool TryExpand(Position position, Symbol symbol)
    {
        ThrowIfNotPending(position);
        return TryCreateNode(symbol, random: null, out var node, out var newParameters) && TryAssign(FindPlace(position), node, newParameters);
    }

    /// <summary>Gives a position a symbol with a certain value, such as the name of a variable.</summary>
    /// <exception cref="ArgumentException">The symbol does not allow the value.</exception>
    public bool TryExpand<T>(Position position, Symbol<T> symbol, T value)
        where T : IEquatable<T>
    {
        ThrowIfNotPending(position);
        return TryAssign(FindPlace(position), symbol.CreateNode(value, TypeTable.CreatePlaceholders(symbol.Arity)));
    }

    /// <summary>Gives a position a random symbol with random data, by the weights of the search space.</summary>
    /// <param name="position">The position.</param>
    /// <param name="random">Draws the symbol and its data.</param>
    /// <param name="preference">Which of the possible symbols to prefer.</param>
    /// <param name="maximumSubtreeLength">A tighter limit for the length of the part below the position, including it.</param>
    /// <param name="allowedSymbols">The symbols to choose from, or <see langword="null"/> for all.</param>
    /// <param name="tryContinue">
    /// Goes on after a step that fits, for example with the children, or <see langword="null"/> to take the first one. If it
    /// returns <see langword="true"/>, the step stays together with everything done after it. If it returns
    /// <see langword="false"/>, the builder takes all of this back and draws one of the remaining alternatives by their weights.
    /// An alternative is a production of the grammar, and otherwise a symbol or one variable of a group. Each gets one attempt,
    /// but a symbol that draws data of its own gets a second one with new data. If parents of the position are still open, a
    /// production gets an attempt for each production that they can have.
    /// </param>
    /// <returns>Whether a symbol fits, and <paramref name="tryContinue"/> could go on with it. Otherwise, nothing has changed.</returns>
    /// <exception cref="InvalidOperationException"><paramref name="tryContinue"/> tried to undo more than it did itself.</exception>
    /// <remarks>If <paramref name="tryContinue"/> throws an exception, the builder takes everything back first.</remarks>
    public bool TryExpand(
        Position position, IRandomNumberGenerator random, ExpansionPreference preference = ExpansionPreference.Any,
        int? maximumSubtreeLength = null, IReadOnlyList<Symbol>? allowedSymbols = null, Func<bool>? tryContinue = null)
    {
        ThrowIfNotPending(position);
        if (maximumSubtreeLength <= 0)
            throw new ArgumentOutOfRangeException(nameof(maximumSubtreeLength), maximumSubtreeLength, "The largest length must be positive.");

        if (grammar is not null)
        {
            return TryExpandByGrammar(
                position, random, step => allowedSymbols?.Contains(table.GetSymbol(step)) != false, preference, maximumSubtreeLength, tryContinue: tryContinue);
        }

        var place = FindPlace(position, maximumSubtreeLength);
        var candidates = FindAllowed(place);
        if (allowedSymbols is not null)
            candidates.RemoveAll(index => !allowedSymbols.Contains(searchSpace.Symbols[index]));

        while (candidates.Count > 0)
        {
            var (preferred, limits) = SelectPreferred(place, candidates, preference);
            var weights = searchSpace.SelectionWeights;
            var sampler = new WeightedIndexSampler(preferred.Count, weights.IsEmpty ? null : [.. preferred.Select(index => weights[index])]);
            var selected = preferred[sampler.Sample(random)];
            if (TryAssignRandomly(place, selected, random, limits, tryContinue))
                return true;

            // Only a symbol with data of its own, a rule or the caller can fail here. Without it, the others keep their shares.
            candidates.RemoveAll(index => searchSpace.Symbols[index].Equals(searchSpace.Symbols[selected]));
        }

        return false;
    }

    /// <summary>Gives a position a random variable, by the weights of the symbol.</summary>
    /// <param name="position">The position.</param>
    /// <param name="symbol">The group of variables.</param>
    /// <param name="random">Draws the variable.</param>
    /// <param name="allowedNames">The names to choose from.</param>
    /// <returns>Whether one of the names fits.</returns>
    public bool TryExpand(Position position, VariableSymbol symbol, IRandomNumberGenerator random, IReadOnlyList<string> allowedNames)
    {
        ThrowIfNotPending(position);
        if (!CanBeVariable(position, symbol))
            return false;

        var names = allowedNames.Intersect(symbol.Variables, StringComparer.Ordinal).ToHashSet(StringComparer.Ordinal);
        if (grammar is not null)
        {
            return TryExpandByGrammar(
                position, random, step => grammar.Grammar.Steps[step].Pattern.Draft is VariableDraft variable && names.Contains(variable.Name), variables: symbol);
        }

        var place = FindPlace(position);
        return TryAssignVariable(place, symbol, random, name => names.Contains(name) && IsAllowed(name, place.Limits));
    }

    /// <summary>Puts a finished formula at a position. It is one step for <see cref="TryUndo"/>.</summary>
    /// <remarks>If the part has no value yet for one of its named parameters, it takes that of the formula.</remarks>
    public bool TryAttach(Position position, ExpressionTree tree)
    {
        ThrowIfNotPending(position);
        var remainingDepth = GetRemainingDepth(position);
        var hasDepth = isExactDepth ? HasLeavesAt(tree, remainingDepth) : tree.Depth <= remainingDepth;
        if (!hasDepth || !searchSpace.ContainsNodes(tree.Root) || !inference.TryInfer(tree.Root, out var value))
            return false;

        var typeCount = types.Count;
        var states = FindStates(tree.Root, value.Type!.Value);
        var lengths = CreateLengths();
        foreach (var state in states)
            lengths[state] = tree.Length;
        if (!TryFit(FindPlace(position), lengths, out var added))
        {
            RemoveTypes(typeCount);
            return false;
        }

        var isComplete = Array.TrueForAll(states, state => state < table.Types.Count);
        var positionState = new PositionState([], isComplete, ImmutableCollectionsMarshal.AsImmutableArray(lengths));
        var newParameters = tree.SharedParameters.Items.Where(parameter => !sharedValues.ContainsKey(parameter.Name!));
        return TryCommit(position, tree.Root, [], positionState, newParameters.ToValueArray(), typeCount, added, isAttached: true);
    }

    /// <summary>Takes back the last expansion, including its effect on other positions.</summary>
    /// <returns>Whether there was one.</returns>
    /// <exception cref="InvalidOperationException">
    /// The expansion still waits for the answer of a <c>tryContinue</c>, which returns <see langword="false"/> to take it back.
    /// </exception>
    public bool TryUndo()
    {
        if (edits.Count == 0)
            return false;
        if (edits.Count <= fixedEditCount)
            throw new InvalidOperationException("This expansion belongs to the caller of 'tryContinue'. Return false to take it back.");

        UndoLast();
        return true;
    }

    private void UndoLast()
    {
        var edit = edits[^1];
        edits.RemoveAt(edits.Count - 1);
        pending.RemoveRange(edit.PendingIndex, edit.Position.IsAttached ? 0 : edit.Position.Children.Length);
        pending.Insert(edit.PendingIndex, edit.Position);
        TakeBack(edit);
    }

    /// <summary>Lets the caller go on after the last expansion, and takes back this one and all later ones if that is not possible.</summary>
    private bool TryGoOn(Func<bool>? tryContinue)
    {
        if (tryContinue is null)
            return true;

        var (editCount, previousCount) = (edits.Count, fixedEditCount);
        fixedEditCount = editCount;
        var canGoOn = false;
        try
        {
            canGoOn = tryContinue();
        }
        finally
        {
            fixedEditCount = previousCount;
            while (!canGoOn && edits.Count >= editCount)
                UndoLast();
        }

        return canGoOn;
    }

    /// <summary>Returns the finished part.</summary>
    /// <returns>Whether nothing is pending and <see cref="ExpressionPlacement"/> allows the part.</returns>
    public bool TryBuild([NotNullWhen(true)] out ExpressionTree? subtree)
    {
        subtree = null;
        if (pending.Count > 0)
            return false;

        var root = BuildRoot();
        var built = new ExpressionTree(root, SharedParameters.Create(root, declaration => sharedValues[declaration.ParameterName!]));
        if (!placement.Allows(built))
            return false;

        subtree = built;
        return true;
    }

    private ExpressionNode BuildRoot()
    {
        var positions = new List<Position> { Root };
        for (var i = 0; i < positions.Count; i++)
        {
            if (!positions[i].IsAttached)
                positions.AddRange(positions[i].Children);
        }

        // On the way back, every position finds its own children at the front of the queue, the last one first.
        var finished = new Queue<ExpressionNode>();
        for (var i = positions.Count - 1; i >= 0; i--)
        {
            var node = positions[i].Node!;
            if (positions[i].IsAttached || node.Arity == 0)
            {
                finished.Enqueue(node);
                continue;
            }

            var inputs = new ExpressionNode[node.Arity];
            for (var child = inputs.Length - 1; child >= 0; child--)
                inputs[child] = finished.Dequeue();
            finished.Enqueue(node.WithChildren(inputs));
        }

        return finished.Dequeue();
    }

    private bool TryAssignRandomly(Place place, int symbolIndex, IRandomNumberGenerator random, int[] limits, Func<bool>? tryContinue)
    {
        var symbol = searchSpace.Symbols[symbolIndex];
        if (symbol is VariableSymbol variable)
            return TryAssignVariable(place, variable, random, name => IsAllowed(name, limits), tryContinue);
        if (!TypeTable.HasOccurrenceData(symbol))
            return TryCreateNode(symbol, random, out var node, out var newParameters) && TryAssign(place, node, newParameters) && TryGoOn(tryContinue);

        // The data can be for children of other types than the caller has, so other data get a chance as well.
        for (var attempt = 0; attempt < MaximumDataAttempts && TryAssignWithData(place, symbolIndex, random, limits); attempt++)
        {
            if (TryGoOn(tryContinue))
                return true;
        }

        return false;
    }

    /// <summary>Draws one of the names, and another one if a rule rejects it or the caller cannot go on.</summary>
    private bool TryAssignVariable(Place place, VariableSymbol symbol, IRandomNumberGenerator random, Predicate<string> isAllowed, Func<bool>? tryContinue = null)
    {
        List<string> rejected = [];
        while (symbol.TryDraw(random, name => isAllowed(name) && !rejected.Contains(name), out var name))
        {
            if (TryAssign(place, symbol.CreateNode(name)) && TryGoOn(tryContinue))
                return true;

            rejected.Add(name);
        }

        return false;
    }

    /// <summary>Draws a step of the grammar, and another one if a rule rejects it.</summary>
    /// <param name="position">The position.</param>
    /// <param name="random">Draws the productions and the data.</param>
    /// <param name="isWanted">Whether the caller wants a step.</param>
    /// <param name="preference">Which of the possible steps to prefer.</param>
    /// <param name="maximumSubtreeLength">A tighter limit for the part below the position.</param>
    /// <param name="variables">The declaration for a variable, or <see langword="null"/> for that of the grammar.</param>
    /// <param name="tryContinue">Goes on with a step. If this is not possible, the next one follows.</param>
    /// <remarks>
    /// An ancestor with a chosen symbol can still be the step of several productions. These belong together with what its
    /// children can be, so the draw first decides for one of them, from the top. If nothing fits below a decision, it takes
    /// the last one back and decides again.
    /// </remarks>
    private bool TryExpandByGrammar(
        Position position, IRandomNumberGenerator random, Predicate<int> isWanted, ExpansionPreference preference = ExpansionPreference.Any,
        int? maximumSubtreeLength = null, VariableSymbol? variables = null, Func<bool>? tryContinue = null)
    {
        var firstChange = replacedStates.Count;
        var undecided = new Stack<Position>();
        for (var ancestor = position.Parent; ancestor is not null; ancestor = ancestor.Parent)
        {
            if (ancestor.State.Steps.Length > 1)
                undecided.Push(ancestor);
        }

        // If the rules reject everything while all productions are open, no decision helps.
        if (undecided.Count > 0 && !searchSpace.Rules.IsEmpty && !HasCandidate())
            return false;

        var decisions = new Stack<(Position Position, GrammarDraw Draw, int FirstChange)>();
        var isExpanded = false;
        try
        {
            do
            {
                if (undecided.TryPop(out var next))
                    decisions.Push((next, StartDecision(next), replacedStates.Count));
                else
                    isExpanded = TryExpandCandidates();
            }
            while (!isExpanded && TryDecide());
        }
        finally
        {
            if (!isExpanded)
                RestoreStates(firstChange);
        }

        return isExpanded;

        bool TryDecide()
        {
            while (decisions.TryPeek(out var decision))
            {
                RestoreStates(decision.FirstChange);
                while (decision.Draw.TryDraw(random, out var step))
                {
                    SetState(decision.Position, decision.Position.State with { Steps = [step], Combinations = table.Combinations[step] });
                    UpdateLengths(decision.Position);

                    // The rules can already show here that this production leads nowhere.
                    if (HasCandidate())
                        return true;

                    RestoreStates(decision.FirstChange);
                }

                undecided.Push(decisions.Pop().Position);
            }

            return false;
        }

        bool HasCandidate()
        {
            var place = FindPlace(position, maximumSubtreeLength);
            return FindAllowed(place).Exists(candidate => isWanted(candidate) && IsAcceptedByRules(place, candidate, variables));
        }

        bool TryExpandCandidates()
        {
            var place = FindPlace(position, maximumSubtreeLength);
            var candidates = FindAllowed(place).FindAll(isWanted);
            while (candidates.Count > 0)
            {
                var (preferred, limits) = SelectPreferred(place, candidates, preference);
                var draw = new GrammarDraw(grammar!, limits, preferred, place.Level.ByChoice);
                while (draw.TryDraw(random, out var step))
                {
                    var editIndex = edits.Count;
                    if (!TryAssignStep(place, step, random, variables) || !TryGoOn(tryContinue))
                        continue;

                    // From now on, an undo of this step takes the decisions for the ancestors back as well.
                    edits[editIndex] = edits[editIndex] with { FirstChange = firstChange };
                    return true;
                }

                candidates = [.. candidates.Except(preferred)];
            }

            return false;
        }
    }

    /// <summary>Prepares the choice of one of the steps that an expanded position can be.</summary>
    private GrammarDraw StartDecision(Position position)
    {
        var place = FindPlace(position, position.MaximumSubtreeLength);
        var lengths = new ImmutableArray<int>[table.Combinations.Length];
        foreach (var step in position.State.Steps)
        {
            var byState = CalculateLengths(table.Combinations[step], position.Children, position.MaximumSubtreeLength);
            lengths[step] = byState.AsSpan(table.GetFirstState(step), table.GetStateCount(step)).ToImmutableArray();
        }

        return new GrammarDraw(grammar!, place.WantedLengths, [.. position.State.Steps.Where(step => HasFittingState(step, lengths[step], place.Limits))], [.. lengths]);
    }

    /// <summary>Gives a position the node of one step of the grammar that fits to it.</summary>
    private bool TryAssignStep(Place place, int step, IRandomNumberGenerator? random, VariableSymbol? variables, bool isQuestion = false)
    {
        var pattern = grammar!.Grammar.Steps[step].Pattern;
        if (!TryCreateNode(pattern.Symbol, random, out var node, out var newParameters, pattern, isQuestion))
            return false;
        if (variables is not null && pattern.Draft is VariableDraft variable)
            node = variables.CreateNode(variable.Name);

        // The table already knows the shortest lengths of a step.
        var lengths = CreateLengths();
        var firstState = table.GetFirstState(step);
        foreach (var (i, length) in place.Level.ByChoice[step].Index())
        {
            if (length <= (place.MaximumSubtreeLength ?? maximumLength))
                lengths[firstState + i] = length;
        }

        table.AddNamedLengths(lengths);

        var state = new PositionState(table.Combinations[step], IsComplete: true, ImmutableCollectionsMarshal.AsImmutableArray(lengths)) { Steps = [step] };
        return TryCommit(
            place.Position, node, CreateChildren(place.Position, node.Arity), state, newParameters, types.Count,
            maximumSubtreeLength: place.MaximumSubtreeLength, isQuestion: isQuestion);
    }

    /// <summary>Lets a symbol draw data until they fit.</summary>
    /// <remarks>
    /// The data can depend on the types of the children, which do not exist yet. So this first chooses these types, with the
    /// chances that random children have, and the position keeps them.
    /// </remarks>
    private bool TryAssignWithData(Place place, int symbolIndex, IRandomNumberGenerator random, int[] limits)
    {
        var childDepth = GetRemainingDepth(place.Position) - 1;
        var childLengths = GetLevel(childDepth).ByState;
        var inputs = new List<(ValueArray<int> Types, List<ExpressionType> Results, int LongestLimit)>();
        foreach (var combination in table.Combinations[symbolIndex])
        {
            var length = GetLength(combination, childLengths);
            if (!IsWithin(length, limits[combination.Result]))
                continue;

            if (inputs.Count == 0 || inputs[^1].Types != combination.Children)
                inputs.Add((combination.Children, [], 0));
            inputs[^1].Results.Add(types[combination.Result]);
            inputs[^1] = inputs[^1] with { LongestLimit = Math.Max(inputs[^1].LongestLimit, limits[combination.Result]) };
        }

        if (inputs.Count == 0)
            return false;

        // Children that can only have the length 1 must be terminals.
        var chances = inputs.ConvertAll(entry => searchSpace.TypeFrequencies.GetChance(
            entry.LongestLimit <= 1 + entry.Types.Count ? Math.Min(childDepth, 1) : childDepth, entry.Types));
        var (childTypes, results, _) = inputs[new WeightedIndexSampler(chances).Sample(random)];
        ExpressionType[] inputTypes = [.. childTypes.Select(child => types[child])];
        return ExpressionPlacement.TryDraw(random, [.. results], result =>
            TypeTable.TryDraw(inference, searchSpace.Symbols[symbolIndex], random, inputTypes, result, out var node, out var type)
            && !(FindType(type) is int index && limits[index] == Forbidden)
            && TryAssign(place, node, childTypes: childTypes));
    }

    /// <summary>Gives a position a node with its data, if the part can still be completed.</summary>
    /// <param name="place">The pending position.</param>
    /// <param name="node">The node, whose children are placeholders.</param>
    /// <param name="newParameters">The named parameters that the node brings, unless the part already has a value for them.</param>
    /// <param name="childTypes">The types that the children must have, or <see langword="null"/> for all with which the node can calculate.</param>
    /// <param name="isQuestion">Whether to take the expansion back after the rules have answered.</param>
    private bool TryAssign(
        Place place, ExpressionNode node, ValueArray<SharedParameter> newParameters = default, ValueArray<int>? childTypes = null, bool isQuestion = false)
    {
        var (position, maximumSubtreeLength) = (place.Position, place.MaximumSubtreeLength);
        var remainingDepth = GetRemainingDepth(position);
        if ((node.Arity == 0 ? !CanBeLeaf(position) : remainingDepth <= 1) || !searchSpace.ContainsNode(node))
            return false;

        var typeCount = types.Count;
        var steps = grammar?.Grammar.FindSteps(node) ?? [];
        var isComplete = true;
        var combinations = grammar is null
            ? FindCombinations(node, childTypes, GetLevel(remainingDepth - 1).ByState, place.Limits, out isComplete)
            : [.. steps.SelectMany(step => table.Combinations[step])];
        var children = CreateChildren(position, node.Arity);
        var lengths = CalculateLengths(combinations, children, maximumSubtreeLength);
        if (!TryFit(place, lengths, out var added))
        {
            RemoveTypes(typeCount);
            return false;
        }

        table.AddNamedLengths(lengths);
        var state = new PositionState(combinations, isComplete, ImmutableCollectionsMarshal.AsImmutableArray(lengths)) { Steps = steps };
        return TryCommit(
            position, node, children, state, newParameters, typeCount, added, maximumSubtreeLength: maximumSubtreeLength,
            childTypes: childTypes, isQuestion: isQuestion);
    }

    private ImmutableArray<Position> CreateChildren(Position parent, int count)
    {
        if (count == 0)
            return [];

        var lengths = GetLevel(GetRemainingDepth(parent) - 1).ByState;
        return [.. Enumerable.Range(0, count).Select(i => new Position(this, parent, i, lengths))];
    }

    /// <summary>Returns the variables that fit and that no rule rejects at once.</summary>
    private IEnumerable<string> GetAllowedVariableNames(Place place, VariableSymbol symbol)
    {
        return symbol.Variables.Distinct(StringComparer.Ordinal)
            .Where(name => IsAllowed(name, place.Limits) && (searchSpace.Rules.IsEmpty || TryAssign(place, symbol.CreateNode(name), isQuestion: true)));
    }

    /// <summary>Whether no rule rejects a symbol at once. A symbol that draws data of its own could always draw others.</summary>
    private bool IsAcceptedByRules(Place place, int choice, VariableSymbol? variables = null)
    {
        if (searchSpace.Rules.IsEmpty)
            return true;

        if (grammar is not null)
            return TryAssignStep(place, choice, random: null, variables, isQuestion: true);

        return table.GetSymbol(choice) switch
        {
            VariableSymbol variable => GetAllowedVariableNames(place, variable).Any(),
            Symbol symbol when TypeTable.HasOccurrenceData(symbol) => true,
            Symbol symbol => TryCreateNode(symbol, random: null, out var node, out var newParameters, isQuestion: true) && TryAssign(place, node, newParameters, isQuestion: true)
        };
    }

    /// <summary>Creates a node without the help of a value. Without a random number generator, all data must be fixed.</summary>
    /// <param name="symbol">The symbol.</param>
    /// <param name="random">Draws the data.</param>
    /// <param name="node">The node.</param>
    /// <param name="newParameters">The named parameters that it brings, unless the part already has a value for them.</param>
    /// <param name="pattern">The part of the grammar that gives some of the data.</param>
    /// <param name="isQuestion">
    /// Whether the node is only for a question to the rules. They must not depend on the value of a parameter, so it needs no draw.
    /// </param>
    private bool TryCreateNode(
        Symbol symbol, IRandomNumberGenerator? random, [NotNullWhen(true)] out ExpressionNode? node, out ValueArray<SharedParameter> newParameters,
        NodePattern? pattern = null, bool isQuestion = false)
    {
        node = pattern?.Occurrence;
        newParameters = [];
        if (node is not null)
            return true;

        if (symbol.FirstSharedName is string name && !sharedValues.ContainsKey(name) && !TryStartSharedParameters(symbol.SharedDeclarations, random, pattern, isQuestion, out newParameters))
            return false;

        switch (symbol)
        {
            case ParameterSymbol { ParameterName: not null }:
                node = new TerminalNode(symbol);
                return true;
            case ParameterSymbol started when pattern?.Start is double start:
                node = started.CreateOccurrence(start);
                return true;
            case ParameterSymbol asked when isQuestion:
                node = asked.CreateOccurrence(asked.Placeholder);
                return true;
            case ParameterSymbol parameterSymbol when random is not null || parameterSymbol.HasFixedStart:
                node = parameterSymbol.CreateOccurrence(parameterSymbol.CreateInitialNumber(random));
                return true;
            case ConstantSymbol:
                node = new TerminalNode(symbol);
                return true;
            case FunctionSymbol function when isQuestion || random is not null || function.LocalParameters.All(parameter => parameter.HasFixedStart):
                var isGiven = pattern is { LocalValues.IsEmpty: false } && function.SharedDeclarations.IsEmpty;
                var localValues = isGiven ? pattern!.LocalValues : function.CreateLocalValues(random, isQuestion);
                node = function.CreateNode(TypeTable.CreatePlaceholders(function.Arity), localValues);
                return true;
            default:
                return false;
        }
    }

    /// <summary>
    /// Gives the named parameters of a symbol their values, which come from the formula around the part, from the pattern or
    /// from the declarations.
    /// </summary>
    private bool TryStartSharedParameters(
        ValueArray<ParameterSymbol> declarations, IRandomNumberGenerator? random, NodePattern? pattern, bool isQuestion,
        out ValueArray<SharedParameter> newParameters)
    {
        newParameters = [];
        var started = new SharedParameter[declarations.Count];
        for (var i = 0; i < started.Length; i++)
        {
            var declaration = declarations[i];
            double value;
            if (placement.Destination?.Tree.SharedParameters.TryGet(declaration.ParameterName, out var known) == true && known.Declaration.Equals(declaration))
                value = known.Value;
            else if (pattern?.GetSharedStart(i) is double start)
                value = start;
            else if (isQuestion)
                value = declaration.Placeholder;
            else if (random is not null || declaration.HasFixedStart)
                value = declaration.CreateInitialNumber(random);
            else
                return false;

            started[i] = new SharedParameter(declaration, value);
        }

        newParameters = ValueArray.FromOwnedArray(started);
        return true;
    }

    /// <summary>Finds the types with which a node can calculate if there is no grammar.</summary>
    /// <param name="node">The node.</param>
    /// <param name="childTypes">The types of the children, or <see langword="null"/> for all possible ones.</param>
    /// <param name="childLengths">The lengths of the children, by their type.</param>
    /// <param name="limits">The limits for the results.</param>
    /// <param name="isComplete">Whether there are no others.</param>
    private ImmutableArray<TypeCombination> FindCombinations(
        ExpressionNode node, ValueArray<int>? childTypes, ImmutableArray<int> childLengths, int[] limits, out bool isComplete)
    {
        if (node.Arity > 0 && !TypeTable.HasOccurrenceData(node.Symbol))
        {
            var symbolIndex = searchSpace.Symbols.AsSpan().IndexOf(node.Symbol);
            var known = table.Combinations[symbolIndex];
            isComplete = !searchSpace.Types.Table.IsCut(symbolIndex);
            if (isComplete || known.Any(combination => IsWithin(GetLength(combination, childLengths), limits[combination.Result])))
                return known;
        }

        // The table cannot know all data or, here, all types.
        int[] possible = [.. Enumerable.Range(0, childLengths.Length).Where(type => childLengths[type] != TypeTable.Impossible)];
        int[][] candidates = [.. Enumerable.Range(0, node.Arity).Select(child => childTypes is ValueArray<int> given ? [given[child]] : possible)];
        var found = new TypeCombinationSearch(inference, node, types, candidates).Find(firstNew: 0, known: [], out isComplete)
            .Select(entry => new TypeCombination(FindOrAddType(entry.Result), entry.Children))
            .ToImmutableArray();
        isComplete &= found.All(combination => combination.Result < table.Types.Count);
        return found;
    }

    /// <summary>Finds the states of a finished part, which has one type but can have several categories.</summary>
    private int[] FindStates(ExpressionNode root, ExpressionType type)
    {
        if (grammar is null)
            return [FindOrAddType(type)];

        var matches = grammar.Grammar.Match(root);
        return
        [
            .. Enumerable.Range(0, grammar.Grammar.CategoryCount)
                .Where(category => matches.Contains(position: 0, category))
                .Select(category => grammar.FindState(category, type))
                .OfType<int>()
        ];
    }

    private int? FindType(ExpressionType type) => searchSpace.Types.Table.FindType(type);

    private int FindOrAddType(ExpressionType type)
    {
        if (FindType(type) is int known)
            return known;

        var index = types.IndexOf(type, table.Types.Count);
        if (index >= 0)
            return index;

        types.Add(type);
        return types.Count - 1;
    }

    private void RemoveTypes(int count) => types.RemoveRange(count, types.Count - count);

    /// <summary>Makes an expansion, asks the rules about it, and takes it back if one of them rejects it or fails.</summary>
    /// <param name="position">The pending position.</param>
    /// <param name="node">Its node.</param>
    /// <param name="children">The positions of its children. An attached formula creates them by itself.</param>
    /// <param name="state">Its types and categories.</param>
    /// <param name="newParameters">The named parameters that get their value.</param>
    /// <param name="previousTypeCount">The number of types before the expansion.</param>
    /// <param name="added">What the ancestors did not know, from the parent upwards.</param>
    /// <param name="maximumSubtreeLength">A tighter limit for the part below the position.</param>
    /// <param name="childTypes">The types for which the symbol has drawn its data.</param>
    /// <param name="isAttached">Whether the node is the root of a finished formula.</param>
    /// <param name="isQuestion">Whether to take the expansion back in any case.</param>
    /// <returns>Whether the rules allow the expansion.</returns>
    private bool TryCommit(
        Position position, ExpressionNode node, ImmutableArray<Position> children, PositionState state, ValueArray<SharedParameter> newParameters,
        int previousTypeCount, IReadOnlyList<ImmutableArray<TypeCombination>>? added = null, int? maximumSubtreeLength = null,
        ValueArray<int>? childTypes = null, bool isAttached = false, bool isQuestion = false)
    {
        var edit = new Edit(position, pending.IndexOf(position), replacedStates.Count, newParameters, previousTypeCount);
        foreach (var parameter in newParameters)
            sharedValues.Add(parameter.Name!, parameter.Value);

        SetState(position, state);
        position.Expand(node, children, maximumSubtreeLength, childTypes, isAttached);
        var ancestor = position.Parent;
        foreach (var combinations in added ?? [])
        {
            SetState(ancestor!, ancestor!.State with { Combinations = [.. ancestor.State.Combinations.Union(combinations)], IsComplete = false });
            ancestor = ancestor.Parent;
        }

        UpdateLengths(position.Parent);
        var isAllowed = false;
        try
        {
            isAllowed = searchSpace.Rules.IsEmpty || !searchSpace.Rules.Any(rule => rule.Rejects(placement, Root));
        }
        finally
        {
            if (!isAllowed || isQuestion)
                TakeBack(edit);
        }

        if (!isAllowed || isQuestion)
            return isAllowed;

        // Nobody sees the change before all rules agree.
        pending.RemoveAt(edit.PendingIndex);
        pending.InsertRange(edit.PendingIndex, children);
        edits.Add(edit);
        return true;
    }

    /// <summary>Calculates the lengths of an expanded position and its ancestors again.</summary>
    private void UpdateLengths(Position? position)
    {
        for (var current = position; current is not null; current = current.Parent)
        {
            var lengths = CalculateLengths(current.State.Combinations, current.Children, current.MaximumSubtreeLength);
            table.AddNamedLengths(lengths);

            // The ancestors only depend on these lengths.
            if (current.State.Lengths.AsSpan().SequenceEqual(lengths))
                return;

            SetState(current, current.State with { Lengths = ImmutableCollectionsMarshal.AsImmutableArray(lengths) });
        }
    }

    private void TakeBack(Edit edit)
    {
        foreach (var parameter in edit.NewParameters)
            sharedValues.Remove(parameter.Name!);

        RestoreStates(edit.FirstChange);
        RemoveTypes(edit.TypeCount);
        edit.Position.Clear();
    }

    private void SetState(Position position, PositionState state)
    {
        replacedStates.Add((position, position.State));
        position.State = state;
    }

    private void RestoreStates(int count)
    {
        for (var i = replacedStates.Count - 1; i >= count; i--)
            replacedStates[i].Position.State = replacedStates[i].State;

        replacedStates.RemoveRange(count, replacedStates.Count - count);
    }

    /// <summary>Calculates the length of the shortest part for each state that it can have.</summary>
    private int[] CalculateLengths(ImmutableArray<TypeCombination> combinations, ImmutableArray<Position> children, int? maximumSubtreeLength)
    {
        var lengths = CreateLengths();
        foreach (var combination in combinations)
        {
            var length = 1 + GetOtherLength(children, combination.Children, excludedChild: -1);
            if (length <= (maximumSubtreeLength ?? int.MaxValue))
                lengths[combination.Result] = (int)Math.Min(lengths[combination.Result], length);
        }

        return lengths;
    }

    private int[] CreateLengths()
    {
        var lengths = new int[types.Count];
        Array.Fill(lengths, TypeTable.Impossible);
        return lengths;
    }

    /// <summary>Adds up the shortest lengths of all children except one. The sum is too large for any limit if one is impossible.</summary>
    private static long GetOtherLength(ImmutableArray<Position> children, ValueArray<int> childTypes, int excludedChild)
    {
        var length = 0L;
        for (var i = 0; i < children.Length; i++)
        {
            if (i != excludedChild)
                length += children[i].GetLength(childTypes[i]);
        }

        return length;
    }

    /// <summary>Returns the length of a symbol with the shortest children.</summary>
    private static int GetLength(TypeCombination combination, ImmutableArray<int> childLengths)
    {
        var length = 1L;
        foreach (var child in combination.Children)
            length += childLengths[child];

        return (int)Math.Min(length, TypeTable.Impossible);
    }

    private static bool IsWithin(int length, int limit) => length != TypeTable.Impossible && length <= limit;

    /// <summary>Finds out once for each expansion what fits to a position.</summary>
    private Place FindPlace(Position position, int? maximumSubtreeLength = null)
    {
        var wanted = FindWantedLengths(position, maximumLength, hasSubtreeLimits: true, maximumSubtreeLength);
        return new Place(position, maximumSubtreeLength, GetLevel(GetRemainingDepth(position)), wanted, AddNames(wanted));
    }

    /// <summary>
    /// Finds the largest length that a position may have for each state that its surroundings name themselves, so that the rest
    /// can still be completed. States restrict each other only between a parent and its children, so one way from the root is
    /// enough.
    /// </summary>
    /// <param name="position">The position.</param>
    /// <param name="rootLength">The largest length of the whole part.</param>
    /// <param name="hasSubtreeLimits">Whether the tighter limits of single expansions apply.</param>
    /// <param name="maximumSubtreeLength">A further limit for the position itself.</param>
    private int[] FindWantedLengths(Position position, int rootLength, bool hasSubtreeLimits, int? maximumSubtreeLength)
    {
        var path = new Position[position.Depth + 1];
        for (var current = position; current is not null; current = current.Parent)
            path[current.Depth] = current;

        var limits = new int[types.Count];
        for (var state = 0; state < limits.Length; state++)
        {
            var canBeRoot = state < isAccepted.Length ? isAccepted[state] : placement.Accepts(types[state]);
            limits[state] = canBeRoot ? rootLength : Forbidden;
        }

        var ofParent = new int[position.IsRoot ? 0 : types.Count];
        for (var depth = 0; depth < path.Length; depth++)
        {
            if (depth > 0)
            {
                (ofParent, limits) = (limits, ofParent);
                table.AddNamedLimits(ofParent);
                Array.Fill(limits, Forbidden);
                var (parent, child) = (path[depth - 1], path[depth].ChildIndexValue);
                foreach (var combination in parent.State.Combinations)
                {
                    ref var limit = ref limits[combination.Children[child]];
                    limit = Math.Max(limit, GetChildLimit(parent, combination, child, ofParent[combination.Result]));
                }
            }

            var ownLimit = hasSubtreeLimits ? path[depth].MaximumSubtreeLength : null;
            if ((depth == position.Depth ? maximumSubtreeLength : ownLimit) is not int largest)
                continue;

            for (var state = 0; state < limits.Length; state++)
                limits[state] = Math.Min(limits[state], largest);
        }

        return limits;
    }

    /// <summary>Allows the categories that a wanted one names. Without a grammar, there are none.</summary>
    private int[] AddNames(int[] wantedLengths)
    {
        if (table.Names.IsEmpty)
            return wantedLengths;

        int[] limits = [.. wantedLengths];
        table.AddNamedLimits(limits);
        return limits;
    }

    /// <summary>Returns the length that remains for one child if its siblings are as short as possible.</summary>
    private static int GetChildLimit(Position parent, TypeCombination combination, int child, int parentLimit)
    {
        var otherLength = GetOtherLength(parent.Children, combination.Children, child);
        return parentLimit == Forbidden || otherLength >= TypeTable.Impossible ? Forbidden : (int)(parentLimit - 1 - otherLength);
    }

    /// <summary>Returns whether the rest can still be completed if a position has one of the possible types.</summary>
    /// <param name="place">The position.</param>
    /// <param name="lengths">The length of the shortest part for each type.</param>
    /// <param name="added">Combinations that the ancestors need for it and did not know, from the parent upwards. It is usually empty.</param>
    private bool TryFit(Place place, int[] lengths, out IReadOnlyList<ImmutableArray<TypeCombination>> added)
    {
        added = [];
        for (var type = 0; type < place.Limits.Length; type++)
        {
            if (IsWithin(lengths[type], place.Limits[type]))
                return true;
        }

        // Usually the ancestors know all combinations, so there is nothing to find.
        int[] possible = [.. Enumerable.Range(0, lengths.Length).Where(type => lengths[type] != TypeTable.Impossible)];
        var isComplete = Array.TrueForAll(possible, type => type < table.Types.Count);
        for (var ancestor = place.Position.Parent; ancestor is not null; ancestor = ancestor.Parent)
            isComplete &= ancestor.State.IsComplete;

        return !isComplete && TryFindCombinations(place.Position, possible.ToDictionary(type => type, type => lengths[type]), out added);
    }

    /// <summary>Asks one ancestor after the other whether it can calculate with the types.</summary>
    private bool TryFindCombinations(Position position, Dictionary<int, int> lengths, out IReadOnlyList<ImmutableArray<TypeCombination>> added)
    {
        var found = new List<ImmutableArray<TypeCombination>>();
        added = found;
        for (var child = position; child.Parent is Position parent; child = parent)
        {
            int[][] candidates = [.. parent.Children.Select(sibling => sibling == child ? [.. lengths.Keys] : sibling.GetPossibleTypes())];
            if (parent.ChildTypes is ValueArray<int> drawnFor)
                candidates = [.. candidates.Zip(drawnFor, (possible, type) => Array.FindAll(possible, candidate => candidate == type))];

            var combinations = ImmutableArray.CreateBuilder<TypeCombination>();
            var parentLengths = new Dictionary<int, int>();
            foreach (var (type, childTypes) in new TypeCombinationSearch(inference, parent.Node!, types, candidates).Find(firstNew: 0, known: [], out _))
            {
                var length = 1 + lengths[childTypes[child.ChildIndexValue]] + GetOtherLength(parent.Children, childTypes, child.ChildIndexValue);
                if (length > (parent.MaximumSubtreeLength ?? maximumLength))
                    continue;

                var index = FindOrAddType(type);
                combinations.Add(new TypeCombination(index, childTypes));
                parentLengths[index] = (int)Math.Min(length, parentLengths.GetValueOrDefault(index, TypeTable.Impossible));
            }

            found.Add(combinations.ToImmutable());
            lengths = parentLengths;
        }

        return lengths.Any(entry => entry.Value <= maximumLength && placement.Accepts(types[entry.Key]));
    }

    private int GetRemainingDepth(Position position) => maximumDepth - position.Depth;

    private LengthLevel GetLevel(int depth) => table.GetLengths(depth, isExactDepth);

    /// <summary>Returns the choices of the table with which the part can still be completed.</summary>
    private List<int> FindAllowed(Place place)
    {
        var byChoice = place.Level.ByChoice;
        return [.. Enumerable.Range(0, byChoice.Length).Where(choice => HasFittingState(choice, byChoice[choice], place.Limits))];
    }

    private bool HasFittingState(int choice, ImmutableArray<int> lengths, int[] limits)
    {
        var firstState = table.GetFirstState(choice);
        for (var i = 0; i < lengths.Length; i++)
        {
            if (IsWithin(lengths[i], limits[firstState + i]))
                return true;
        }

        return false;
    }

    /// <summary>Returns the smallest difference between a length and its offset among the states within the limits, if there is one.</summary>
    private int? FindShortest(int choice, ImmutableArray<int> lengths, int[] offsets, int[] limits)
    {
        int? shortest = null;
        var firstState = table.GetFirstState(choice);
        for (var i = 0; i < lengths.Length; i++)
        {
            var state = firstState + i;
            if (IsWithin(lengths[i], limits[state]))
                shortest = Math.Min(shortest ?? int.MaxValue, lengths[i] - offsets[state]);
        }

        return shortest;
    }

    /// <summary>Keeps the preferred choices, and tightens the limits if the whole part should have a certain length.</summary>
    /// <returns>At least one choice, because a preference that nothing meets does not count.</returns>
    private (List<int> Choices, int[] WantedLengths) SelectPreferred(Place place, List<int> candidates, ExpansionPreference preference)
    {
        var preferred = candidates;
        if (preference == ExpansionPreference.Operation)
        {
            var operations = candidates.FindAll(choice => table.GetSymbol(choice).Arity > 0);
            preferred = operations.Count > 0 ? operations : candidates;
        }

        if (targetLength is null && preference != ExpansionPreference.Shortest)
            return (preferred, place.WantedLengths);

        // With the length 0 for the whole part, the negative limit is the length of everything else.
        var byChoice = place.Level.ByChoice;
        var others = FindWantedLengths(place.Position, rootLength: 0, hasSubtreeLimits: false, maximumSubtreeLength: null);
        var offsets = AddNames(others);
        var wantedLength = preference == ExpansionPreference.Shortest
            ? preferred.Min(choice => FindShortest(choice, byChoice[choice], offsets, place.Limits)!.Value)
            : targetLength!.Value;
        int[] tighter = [.. place.WantedLengths.Zip(others, (limit, other) => limit == Forbidden ? Forbidden : Math.Min(limit, wantedLength + other))];
        var tighterLimits = AddNames(tighter);
        var fitting = preferred.FindAll(choice => HasFittingState(choice, byChoice[choice], tighterLimits));
        return fitting.Count > 0 ? (fitting, tighter) : (preferred, place.WantedLengths);
    }

    /// <summary>Returns whether a position may be a leaf, and one with this symbol.</summary>
    private bool CanBeVariable(Position position, VariableSymbol symbol)
    {
        return CanBeLeaf(position) && searchSpace.ContainsNode(symbol.CreateNode(symbol.Variables[0]));
    }

    private bool CanBeLeaf(Position position)
    {
        var remainingDepth = GetRemainingDepth(position);
        return remainingDepth == 1 || (remainingDepth > 1 && !isExactDepth);
    }

    private bool IsAllowed(string variableName, int[] limits)
    {
        if (grammar is not null)
            return grammar.Grammar.FindSteps(new NodeKey(VariableName: variableName)).Any(step => table.Combinations[step].Any(entry => limits[entry.Result] >= 1));

        return inference.FindVariableType(variableName) is ExpressionType type && FindType(type) is int index && limits[index] >= 1;
    }

    private static bool HasLeavesAt(ExpressionTree tree, int depth)
    {
        return tree.Depth == depth && tree.RootPoint.TraversePreOrder().All(point => point.Node.Arity > 0 || point.Depth == depth - 1);
    }

    private void ThrowIfNotPending(Position position)
    {
        if (!position.BelongsTo(this))
            throw new ArgumentException("The position belongs to another builder.", nameof(position));
        if (position.IsRemoved)
            throw new ArgumentException(RemovedMessage, nameof(position));
        if (!position.IsPending)
            throw new ArgumentException("The position already has a symbol. Undo its expansion before choosing another one.", nameof(position));
    }

    /// <summary>A pending position with everything that limits its next symbol.</summary>
    /// <param name="Position">The position.</param>
    /// <param name="MaximumSubtreeLength">A tighter limit for the part below the position.</param>
    /// <param name="Level">The shortest lengths within the depth that is left.</param>
    /// <param name="WantedLengths">The largest length for each state that the surroundings name themselves.</param>
    /// <param name="Limits">The same with the categories that the wanted ones name.</param>
    private readonly record struct Place(Position Position, int? MaximumSubtreeLength, LengthLevel Level, int[] WantedLengths, int[] Limits);

    /// <param name="Position">The expanded position.</param>
    /// <param name="PendingIndex">Its place among the pending positions.</param>
    /// <param name="FirstChange">The number of replaced states before the expansion and the decisions that belong to it.</param>
    /// <param name="NewParameters">The named parameters that got their value.</param>
    /// <param name="TypeCount">The number of types before the expansion.</param>
    private readonly record struct Edit(
        Position Position, int PendingIndex, int FirstChange, ValueArray<SharedParameter> NewParameters, int TypeCount);

    /// <summary>What is known about the types and categories of a position.</summary>
    /// <param name="Combinations">The states with which an expanded position can calculate.</param>
    /// <param name="IsComplete">Whether there are no other combinations, and all their types are in the table.</param>
    /// <param name="Lengths">For each state the length of the shortest part. Types that were added later are missing at the end.</param>
    internal readonly record struct PositionState(ImmutableArray<TypeCombination> Combinations, bool IsComplete, ImmutableArray<int> Lengths)
    {
        /// <summary>Gets the steps of the grammar that an expanded position can be. A random expansion below it decides for one.</summary>
        internal ImmutableArray<int> Steps { get; init; } = [];
    }

    /// <summary>One place in the part. It is pending until an expansion gives it a symbol.</summary>
    public sealed class Position
    {
        private readonly ExpressionTreeBuilder builder;
        private ImmutableArray<Position> children = [];

        internal Position(ExpressionTreeBuilder builder, Position? parent, int childIndex, ImmutableArray<int> lengths)
        {
            this.builder = builder;
            Parent = parent;
            ChildIndexValue = childIndex;
            Depth = parent is null ? 0 : parent.Depth + 1;
            State = new PositionState([], IsComplete: true, lengths);
        }

        public Position? Parent { get; }

        /// <summary>Gets the position among the children of <see cref="Parent"/>, or <see langword="null"/> for the root.</summary>
        public int? ChildIndex => IsRoot ? null : ChildIndexValue;

        /// <summary>Gets the number of positions above this one, which is 0 for the root as in <see cref="ExpressionPoint"/>.</summary>
        public int Depth { get; }

        public bool IsRoot => Parent is null;

        public bool IsPending => Existing.Node is null;

        /// <summary>Gets the symbol, or <see langword="null"/> if the position is pending.</summary>
        public Symbol? Symbol => Existing.Node?.Symbol;

        /// <summary>
        /// Gets the smallest length that the part below this position can still have, including the position itself. It is
        /// <see cref="int.MaxValue"/> if nothing fits.
        /// </summary>
        public int MinimumLength => GetLengthRange().Minimum;

        /// <summary>
        /// Gets the largest length that the part below this position may have if all other positions stay as short as possible.
        /// It is 0 if nothing fits.
        /// </summary>
        public int MaximumLength => GetLengthRange().Maximum;

        internal int ChildIndexValue { get; }

        // The children of the node are placeholders, unless the position is attached.
        internal ExpressionNode? Node { get; private set; }

        internal ImmutableArray<Position> Children
        {
            get
            {
                // The nodes of a finished formula only become positions if somebody asks for them.
                if (IsAttached && children.Length < Node!.Arity)
                    children = [.. Enumerable.Range(0, Node.Arity).Select(i => new Position(builder, this, i, []) { Node = Node.GetChild(i), IsAttached = true })];

                return children;
            }
        }

        internal PositionState State { get; set; }

        internal int? MaximumSubtreeLength { get; private set; }

        /// <summary>The types of the children for which the symbol has drawn its data, or <see langword="null"/> if others fit as well.</summary>
        internal ValueArray<int>? ChildTypes { get; private set; }

        internal bool IsAttached { get; private set; }

        internal bool IsRemoved { get; private set; }

        // Nobody can tell what a removed position shows, so it shows nothing.
        private Position Existing => IsRemoved ? throw new InvalidOperationException(RemovedMessage) : this;

        /// <summary>Returns a child. A pending position has none.</summary>
        public Position Child(int index)
        {
            var positions = Existing.Children;
            if (index < 0 || index >= positions.Length)
                throw new ArgumentOutOfRangeException(nameof(index), index, $"The position has {positions.Length} children.");

            return positions[index];
        }

        public IEnumerable<Position> TraverseChildren() => Existing.Children;

        /// <summary>Lists this position and all below it, each before its children. Pending ones are included.</summary>
        public IEnumerable<Position> TraversePreOrder() => TraversePreOrder(Existing);

        private static IEnumerable<Position> TraversePreOrder(Position root)
        {
            var open = new Stack<Position>([root]);
            while (open.TryPop(out var position))
            {
                yield return position;
                for (var i = position.Children.Length - 1; i >= 0; i--)
                    open.Push(position.Children[i]);
            }
        }

        /// <summary>Reads the data of the symbol, such as the name of a variable, if the position has data of this type.</summary>
        public bool TryGetValue<T>([MaybeNullWhen(false)] out T value)
            where T : IEquatable<T>
        {
            var node = Existing.Node as ExpressionNode<T>;
            value = node is null ? default : node.Value;
            return node is not null;
        }

        internal bool BelongsTo(ExpressionTreeBuilder other) => ReferenceEquals(builder, other);

        internal int GetLength(int type) => type < State.Lengths.Length ? State.Lengths[type] : TypeTable.Impossible;

        internal int[] GetPossibleTypes() => [.. Enumerable.Range(0, State.Lengths.Length).Where(type => State.Lengths[type] != TypeTable.Impossible)];

        internal void Expand(ExpressionNode? node, ImmutableArray<Position> positions, int? maximumSubtreeLength, ValueArray<int>? childTypes, bool isAttached)
        {
            Node = node;
            children = positions;
            MaximumSubtreeLength = maximumSubtreeLength;
            ChildTypes = childTypes;
            IsAttached = isAttached;
        }

        internal void Clear()
        {
            var removed = new Stack<Position>(children);
            while (removed.TryPop(out var position))
            {
                position.IsRemoved = true;
                foreach (var child in position.children)
                    removed.Push(child);
            }

            Expand(node: null, [], maximumSubtreeLength: null, childTypes: null, isAttached: false);
        }

        /// <summary>Gets <see cref="MinimumLength"/> and <see cref="MaximumLength"/> together.</summary>
        internal (int Minimum, int Maximum) GetLengthRange()
        {
            if (Existing.IsAttached)
                return (Node!.Length, Node.Length);

            var limits = builder.AddNames(builder.FindWantedLengths(this, builder.maximumLength, hasSubtreeLimits: true, MaximumSubtreeLength));
            var (minimum, maximum) = (int.MaxValue, 0);
            for (var type = 0; type < State.Lengths.Length; type++)
            {
                if (IsWithin(State.Lengths[type], limits[type]))
                    (minimum, maximum) = (Math.Min(minimum, State.Lengths[type]), Math.Max(maximum, limits[type]));
            }

            return (minimum, maximum);
        }
    }
}
