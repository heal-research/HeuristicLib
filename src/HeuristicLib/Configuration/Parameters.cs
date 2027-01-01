using System.Globalization;
using HEAL.HeuristicLib.Execution;

namespace HEAL.HeuristicLib;

/// <summary>One declared parameter of a configuration type: its name and how to read and vary it.</summary>
/// <remarks>
/// A parameter holds metadata per type and no instance data; the configuration's properties stay the source of values.
/// Mark the properties of a partial record with <c>[Parameter]</c> to let the generator of the HeuristicLib analyzers package
/// write a <see cref="Parameter{TOwner, TValue}"/> for each of them, in source order. Where the generator does not support a
/// property, write its descriptor by hand, and the generator uses it. To write all declarations of a record by hand, provide one static member per parameter, list them in a static <c>Parameters</c> collection and override
/// <see cref="IConfigurationNode.GetParameters"/> to add the inherited ones. List the <c>Parameters</c> collection after the
/// parameter members it holds, because static initializers run in textual order; a derived record hides its base's
/// <c>Parameters</c> with <c>new</c>. Parameters serve walks over configurations, such as validation, substitution and
/// parameter grids; executors keep typed fields and look nothing up by parameter during execution.
/// </remarks>
public interface IParameter
{
    /// <summary>The name a path uses for this parameter, which is one a C# identifier can have, usually <c>nameof</c> its property.</summary>
    string Name { get; }

    /// <summary>The declared type of the slot, or of one element for a list.</summary>
    Type ValueType { get; }

    /// <summary>Whether this parameter can be set to <see langword="null"/>, which a list cannot.</summary>
    /// <remarks>
    /// Setting a parameter by path rejects <see langword="null"/> when this is <see langword="false"/>. The nullable annotation of a
    /// reference type, such as <c>ITrigger?</c>, is not part of <see cref="ValueType"/>, so the descriptor states it here.
    /// </remarks>
    bool IsNullable => false;

    /// <summary>Reads this parameter's current value from a configuration of the declaring type.</summary>
    object? GetValue(IConfigurationNode owner);

    /// <summary>The configurations this parameter holds as places in the graph, which a setting, a delegate and a reference list do not.</summary>
    IReadOnlyList<IConfigurationNode> GetChildren(IConfigurationNode owner);

    /// <summary>The execution this parameter's children run under, given the execution of the owner.</summary>
    ExecutionSignature ChildExecution(ExecutionSignature execution) => execution;

    /// <summary>
    /// The search space this parameter's children run over, given the owner and the owner's search space, or
    /// <see langword="null"/> when it is only known during the run, so validation checks no invariants there.
    /// </summary>
    TypedSearchSpace? ChildSearchSpace(IConfigurationNode owner, TypedSearchSpace searchSpace) => searchSpace;

    // Whether the owner runs this parameter's children on another problem, which a walk over the configuration cannot know.
    internal bool HasOtherProblem => false;

    // Whether the value is data even when it is a delegate, so that no configuration can be hidden in it.
    internal bool IsData => false;

    // Whether the value is a list whose entries are places in the graph, which a path indexes.
    internal bool HoldsList => false;

    // Returns the owner with this parameter's slots passed through the rewriter, or the same instance when none changed.
    internal IConfigurationNode Rewrite(IConfigurationNode owner, ISlotRewriter rewriter);

    internal bool AcceptsValue<T>(T value);

    // Reads the value through the typed getter, which converts a stored list to the declared list type.
    internal T GetValue<T>(IConfigurationNode owner);

    internal TNode WithValue<TNode, T>(TNode owner, T value) where TNode : class, IConfigurationNode;
}

/// <summary>Typed access to a declared configuration parameter.</summary>
public interface IParameter<TOwner, TValue> : IParameter
    where TOwner : class, IConfigurationNode
{
    /// <summary>Reads this parameter's value from the supplied configuration.</summary>
    TValue Get(TOwner owner);

    /// <summary>Returns the supplied configuration with this parameter set to the given value.</summary>
    TOwner With(TOwner owner, TValue value);

    bool IParameter.AcceptsValue<T>(T value) => value is TValue || (value is null && IsNullable);

    T IParameter.GetValue<T>(IConfigurationNode owner) => (T)(object?)Get((TOwner)owner)!;

    TNode IParameter.WithValue<TNode, T>(TNode owner, T value)
    {
        if (!AcceptsValue(value))
            throw new ArgumentException($"Value for parameter '{Name}' must match its declared value type.", nameof(value));

        var replacement = value is TValue typedValue ? typedValue : default!;
        return owner is TOwner typedOwner && With(typedOwner, replacement) is TNode configured
            ? configured
            : throw new InvalidOperationException($"Parameter '{Name}' must apply to and preserve the configuration type {typeof(TNode).Name}.");
    }
}

// What a walk supplies for each slot it visits.
internal interface ISlotRewriter
{
    // Returns the node that should occupy a slot of the declared type, which holds child.
    IConfigurationNode Slot(IConfigurationNode owner, string name, Type slotType, IConfigurationNode child);

    // Returns the node a reference list entry should name now.
    IConfigurationNode Reference(string name, IConfigurationNode entry);

    // Records a delegate the walk cannot look into.
    void Boundary(IConfigurationNode owner, string name);
}

// A parameter name is one a C# identifier can have, as nameof returns it, so that a path separates names with dots and
// indexes lists with brackets unambiguously. A keyword counts, as nameof(@event) is "event"; a formatting character does
// not, as C# drops it from a name.
internal static class ParameterNames
{
    internal static string Require(string name)
    {
        if (!IsValid(name))
            throw new ArgumentException($"'{name}' is not a parameter name; use a name a C# identifier can have, such as nameof gives for a property.", nameof(name));
        return name;
    }

    internal static bool IsValid(string name) => name.Length > 0 && IsStart(name[0]) && name.Skip(1).All(IsPart);

    private static bool IsStart(char character)
    {
        return character == '_' || char.GetUnicodeCategory(character) is UnicodeCategory.UppercaseLetter or UnicodeCategory.LowercaseLetter
            or UnicodeCategory.TitlecaseLetter or UnicodeCategory.ModifierLetter or UnicodeCategory.OtherLetter or UnicodeCategory.LetterNumber;
    }

    private static bool IsPart(char character)
    {
        return IsStart(character) || char.GetUnicodeCategory(character) is UnicodeCategory.DecimalDigitNumber or UnicodeCategory.ConnectorPunctuation
            or UnicodeCategory.NonSpacingMark or UnicodeCategory.SpacingCombiningMark;
    }
}

/// <summary>One value of the configuration type <typeparamref name="TOwner"/>, whose declared type says what a walk does with it.</summary>
/// <remarks>
/// A value typed by a configuration, such as a mutator, is a place in the graph, and a null value is an empty place. A
/// delegate is reported, because a walk cannot look into what it creates. Everything else is a setting. A list of
/// configurations is a <see cref="ListParameter{TOwner, TChild}"/> or a <see cref="ReferenceListParameter{TOwner}"/>.
/// <para>
/// This is decided on the closed type. A value typed by a type parameter, such as a candidate, can close over a
/// configuration and is still data, so declare it with a <see cref="DataParameter{TOwner, TValue}"/>.
/// </para>
/// </remarks>
public sealed class Parameter<TOwner, TValue> : IParameter<TOwner, TValue>
    where TOwner : class, IConfigurationNode
{
    private readonly Func<TOwner, TValue> get;
    private readonly Func<TOwner, TValue, TOwner> with;
    private readonly bool holdsConfiguration = typeof(TValue).IsAssignableTo(typeof(IConfigurationNode));
    private readonly bool holdsDelegate = typeof(TValue).IsAssignableTo(typeof(Delegate));

    /// <exception cref="ArgumentException">The name is not one a C# identifier can have, or the value is a list of configurations.</exception>
    public Parameter(string name, Func<TOwner, TValue> get, Func<TOwner, TValue, TOwner> with)
    {
        Name = ParameterNames.Require(name);
        // A list of configurations would otherwise pass as a setting, and a walk would silently skip what it holds.
        if (typeof(TValue).IsAssignableTo(typeof(IReadOnlyList<IConfigurationNode>)))
            throw new ArgumentException($"{name} holds a list of configurations, so declare it with ListParameter, with ReferenceListParameter when it names configurations that live elsewhere, or with DataParameter when they are data, such as candidates.", nameof(name));
        this.get = get;
        this.with = with;
    }

    public string Name { get; }

    public Type ValueType => typeof(TValue);

    /// <summary>Whether this parameter can be set to <see langword="null"/>.</summary>
    /// <remarks>
    /// Set this when the property has a nullable reference type, such as an <c>ITrigger?</c>. The generator does so itself. A nullable
    /// value type, such as <c>int?</c>, is nullable without it, and another value type never is.
    /// </remarks>
    public bool IsNullable
    {
        get => field && default(TValue) is null;
        init;
    } = typeof(TValue).IsValueType;

    /// <summary>
    /// Maps the owner's execution to the one a child in this slot runs under, for a composite that resolves the child over
    /// other types. Leave it out for a child that runs under the owner's execution, which is the usual case.
    /// </summary>
    /// <remarks>
    /// State the same types the owner passes when it resolves the child. State them also when the owner resolves the child
    /// with another problem of its own types: validation then knows that the run's problem and search space say nothing
    /// about the child, and leaves the checks that need them to the child's construction. State the child's search space in
    /// <see cref="ChildSearchSpace"/> when the owner can derive it, so that validation checks the child against it.
    /// </remarks>
    public Func<ExecutionSignature, ExecutionSignature>? ChildExecution { get; init; }

    /// <summary>
    /// Maps the owner and its search space to the search space a child in this slot runs over, for a composite that
    /// resolves the child over a search space it derives, such as an algorithm that searches another representation than
    /// the problem's. Leave it out for a child that runs over the owner's search space, which is the usual case.
    /// </summary>
    /// <remarks>
    /// Return the search space the owner derives when it resolves the child, created with
    /// <see cref="TypedSearchSpace.Of{TCandidate}"/>, and state the child's types in <see cref="ChildExecution"/>. Return
    /// <see langword="null"/> for a search space the owner cannot derive from; validation then checks the child without a
    /// search space, as it does when only <see cref="ChildExecution"/> is stated.
    /// </remarks>
    public Func<TOwner, ISearchSpace, TypedSearchSpace?>? ChildSearchSpace { get; init; }

    public TValue Get(TOwner owner) => get(owner);

    public TOwner With(TOwner owner, TValue value) => with(owner, value);

    public object? GetValue(IConfigurationNode owner) => get((TOwner)owner);

    public IReadOnlyList<IConfigurationNode> GetChildren(IConfigurationNode owner) =>
        holdsConfiguration && get((TOwner)owner) is IConfigurationNode child ? [child] : [];

    bool IParameter.HasOtherProblem => ChildExecution is not null || ChildSearchSpace is not null;

    ExecutionSignature IParameter.ChildExecution(ExecutionSignature execution) => ChildExecution is { } forward ? forward(execution) : execution;

    TypedSearchSpace? IParameter.ChildSearchSpace(IConfigurationNode owner, TypedSearchSpace searchSpace)
    {
        if (ChildSearchSpace is not null)
            return ChildSearchSpace((TOwner)owner, searchSpace.SearchSpace);
        return ChildExecution is null ? searchSpace : null;
    }

    IConfigurationNode IParameter.Rewrite(IConfigurationNode owner, ISlotRewriter rewriter)
    {
        if (holdsDelegate)
            rewriter.Boundary(owner, Name);
        if (!holdsConfiguration)
            return owner;
        var typed = (TOwner)owner;
        if (get(typed) is not IConfigurationNode child)
            return owner;
        var slot = rewriter.Slot(owner, Name, typeof(TValue), child);
        return ReferenceEquals(slot, child) ? owner : with(typed, (TValue)(object)slot);
    }
}

/// <summary>One value of the configuration type <typeparamref name="TOwner"/> that is data whatever its type is.</summary>
/// <remarks>
/// A walk neither enters it nor reports it, even when <typeparamref name="TValue"/> closes over a configuration or a
/// delegate. Use it for a value typed by a type parameter, such as a candidate. A value of a concrete setting type needs
/// only a <see cref="Parameter{TOwner, TValue}"/>, and a delegate that creates configurations should stay one, so that a
/// substitution can report it.
/// </remarks>
public sealed class DataParameter<TOwner, TValue>(string name, Func<TOwner, TValue> get, Func<TOwner, TValue, TOwner> with) : IParameter<TOwner, TValue>
    where TOwner : class, IConfigurationNode
{
    public string Name { get; } = ParameterNames.Require(name);

    public Type ValueType => typeof(TValue);

    /// <summary>Whether this parameter can be set to <see langword="null"/>.</summary>
    /// <remarks>
    /// Set this when the property has a nullable reference type, such as a <c>string?</c>. A nullable value type, such as
    /// <c>int?</c>, is nullable without it, and another value type never is.
    /// </remarks>
    public bool IsNullable
    {
        get => field && default(TValue) is null;
        init;
    } = typeof(TValue).IsValueType;

    public TValue Get(TOwner owner) => get(owner);

    public TOwner With(TOwner owner, TValue value) => with(owner, value);

    public object? GetValue(IConfigurationNode owner) => get((TOwner)owner);

    public IReadOnlyList<IConfigurationNode> GetChildren(IConfigurationNode owner) => [];

    bool IParameter.IsData => true;

    IConfigurationNode IParameter.Rewrite(IConfigurationNode owner, ISlotRewriter rewriter) => owner;
}

/// <summary>An ordered list of configurations, declared on the configuration type <typeparamref name="TOwner"/>.</summary>
public sealed class ListParameter<TOwner, TChild>(string name, Func<TOwner, IReadOnlyList<TChild>> get, Func<TOwner, IReadOnlyList<TChild>, TOwner> with) : IParameter<TOwner, ValueArray<TChild>>
    where TOwner : class, IConfigurationNode
    where TChild : class, IConfigurationNode
{
    public string Name { get; } = ParameterNames.Require(name);

    public Type ValueType => typeof(TChild);

    public IReadOnlyList<TChild> Get(TOwner owner) => get(owner);

    public TOwner With(TOwner owner, IReadOnlyList<TChild> value) => with(owner, value);

    ValueArray<TChild> IParameter<TOwner, ValueArray<TChild>>.Get(TOwner owner) => Get(owner).ToValueArray();

    TOwner IParameter<TOwner, ValueArray<TChild>>.With(TOwner owner, ValueArray<TChild> value) => With(owner, value);

    public object? GetValue(IConfigurationNode owner) => get((TOwner)owner);

    public IReadOnlyList<IConfigurationNode> GetChildren(IConfigurationNode owner) => get((TOwner)owner);

    bool IParameter.HoldsList => true;

    IConfigurationNode IParameter.Rewrite(IConfigurationNode owner, ISlotRewriter rewriter)
    {
        var typed = (TOwner)owner;
        var children = get(typed);
        TChild[]? rewritten = null;
        for (var index = 0; index < children.Count; index++)
        {
            var slot = rewriter.Slot(owner, $"{Name}[{index}]", typeof(TChild), children[index]);
            if (ReferenceEquals(slot, children[index]))
                continue;
            rewritten ??= [.. children];
            rewritten[index] = (TChild)slot;
        }
        return rewritten is null ? owner : with(typed, rewritten);
    }
}

/// <summary>A list naming configurations that live elsewhere in the graph, declared on the configuration type <typeparamref name="TOwner"/>.</summary>
/// <remarks>
/// An entry is not a place in the graph. A substitution keeps it naming the configuration it named while the
/// replacement still contains that configuration, and otherwise lets it follow the replacement.
/// </remarks>
public sealed class ReferenceListParameter<TOwner>(string name, Func<TOwner, IReadOnlyList<IConfigurationNode>> get, Func<TOwner, IReadOnlyList<IConfigurationNode>, TOwner> with) : IParameter<TOwner, ValueArray<IConfigurationNode>>
    where TOwner : class, IConfigurationNode
{
    public string Name { get; } = ParameterNames.Require(name);

    public Type ValueType => typeof(IConfigurationNode);

    public IReadOnlyList<IConfigurationNode> Get(TOwner owner) => get(owner);

    public TOwner With(TOwner owner, IReadOnlyList<IConfigurationNode> value) => with(owner, value);

    ValueArray<IConfigurationNode> IParameter<TOwner, ValueArray<IConfigurationNode>>.Get(TOwner owner) => Get(owner).ToValueArray();

    TOwner IParameter<TOwner, ValueArray<IConfigurationNode>>.With(TOwner owner, ValueArray<IConfigurationNode> value) => With(owner, value);

    public object? GetValue(IConfigurationNode owner) => get((TOwner)owner);

    public IReadOnlyList<IConfigurationNode> GetChildren(IConfigurationNode owner) => [];

    IConfigurationNode IParameter.Rewrite(IConfigurationNode owner, ISlotRewriter rewriter)
    {
        var typed = (TOwner)owner;
        var entries = get(typed);
        IConfigurationNode[]? rewritten = null;
        for (var index = 0; index < entries.Count; index++)
        {
            var entry = rewriter.Reference($"{Name}[{index}]", entries[index]);
            if (ReferenceEquals(entry, entries[index]))
                continue;
            rewritten ??= [.. entries];
            rewritten[index] = entry;
        }
        return rewritten is null ? owner : with(typed, rewritten);
    }
}
