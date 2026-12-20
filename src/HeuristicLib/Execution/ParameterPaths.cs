using System.Globalization;
using HEAL.HeuristicLib.Numerics;

namespace HEAL.HeuristicLib.Execution;

/// <summary>A parameter reached from a root configuration, with the path that names it and its current value.</summary>
/// <param name="Path">The parameter names from the root, such as <c>Mutator.MutationStrength</c>.</param>
/// <param name="Parameter">The descriptor declared by the configuration that holds the value.</param>
/// <param name="Value">The value the configuration stores, which for a list is the stored list.</param>
public readonly record struct ParameterValue(string Path, IParameter Parameter, object? Value);

/// <summary>A sequence of steps from a root configuration, which names one parameter or list entry of a configuration graph.</summary>
/// <remarks>
/// <para>
/// Each step is a descriptor or a name. A descriptor requires a configuration that declares it. A name matches the
/// parameter of that name on whichever configuration is there, so <c>Positions</c> fits every mutator that declares one. A
/// step of a list parameter may select one configuration by index.
/// </para>
/// <para>
/// Compose a path from descriptors with <c>Then</c> and <c>At</c>, continue it by name with <see cref="Then(string)"/>, or
/// read one made only of names with <see cref="Parse"/>. A path belongs to no configuration: each use follows the steps from
/// the root it is given. Two paths are equal when they have the same type and the same steps, so a descriptor and its name
/// differ although their <see cref="Text"/> is the same.
/// </para>
/// </remarks>
public record ParameterPath
{
    internal ParameterPath(ValueArray<ParameterStep> steps)
    {
        Steps = steps;
    }

    internal ValueArray<ParameterStep> Steps { get; }

    /// <summary>The path as a string, such as <c>Mutator.MutationStrength</c> or <c>Algorithms[1].PopulationSize</c>.</summary>
    public string Text => ParameterPathResolution.Format(Steps);

    /// <summary>Reads a path of names separated by dots, such as <c>Mutator.MutationStrength</c> or <c>Algorithms[1].PopulationSize</c>.</summary>
    /// <remarks>Whether a configuration has parameters of these names is checked when the path is applied.</remarks>
    /// <exception cref="ArgumentException">The string is not a parameter path.</exception>
    public static ParameterPath Parse(string path) => new(ParameterPathResolution.Parse(path));

    /// <summary>Continues by name, whichever configuration is there, such as with <c>Positions</c> from a mutator slot.</summary>
    /// <remarks>The string may hold several names and indices, as for <see cref="Parse"/>.</remarks>
    /// <exception cref="ArgumentException">The string is not a parameter path.</exception>
    public ParameterPath Then(string path) => new([.. Steps, .. ParameterPathResolution.Parse(path)]);

    /// <summary>Returns the descriptor of the parameter this path names on the configuration graph, which states its declared type.</summary>
    /// <remarks>For a list entry, such as <c>Algorithms[1]</c>, this is the list parameter.</remarks>
    /// <exception cref="ArgumentException">A configuration on the path does not declare the next parameter, or a slot on it is empty.</exception>
    public IParameter GetParameter(IConfigurationNode root)
    {
        ArgumentNullException.ThrowIfNull(root);
        return ParameterPathResolution.Resolve(root, this).Parameter;
    }

    /// <summary>Reads the value this path names.</summary>
    /// <exception cref="ArgumentException">A configuration on the path does not declare the next parameter, or a slot on it is empty.</exception>
    public object? GetValue(IConfigurationNode root)
    {
        ArgumentNullException.ThrowIfNull(root);
        return ParameterPathResolution.Resolve(root, this).Value;
    }

    /// <summary>Returns the configuration graph with the parameter this path names set to the value.</summary>
    /// <remarks>
    /// A numeric parameter also takes a number of any other type that has a numeric <see cref="TypeCode"/>, from
    /// <see langword="sbyte"/> to <see langword="decimal"/>, when converting the result back gives the same number, so that
    /// values from interop or serialized data fit. A
    /// <see cref="CountOrFraction"/> parameter takes an integer as a count and any other number as a fraction, so <c>1</c>
    /// and <c>1.0</c> stay distinct. The configuration that declares the parameter changes wherever the graph holds it. For a
    /// typed path, <c>WithParameterValue</c> checks the value type at compile time instead.
    /// </remarks>
    /// <exception cref="ArgumentException">A configuration on the path does not declare the next parameter, a slot on it is empty, or the value does not fit the declared type.</exception>
    public TRoot WithValue<TRoot>(TRoot root, object? value)
        where TRoot : class, IConfigurationNode
    {
        ArgumentNullException.ThrowIfNull(root);
        return ParameterPathResolution.With(root, this, value);
    }

    public sealed override string ToString() => Text;
}

/// <summary>A parameter path composed from descriptors, which names a <typeparamref name="TValue"/> reached from a <typeparamref name="TRoot"/>.</summary>
/// <remarks>
/// Compose one with <c>Then</c> and <c>At</c>, as in <c>GeneticAlgorithm&lt;RealVector&gt;.MutatorParameter.Then(GaussianMutator.MutationStrengthParameter)</c>,
/// and apply it through the configuration with <c>GetParameterValue</c> and <c>WithParameterValue</c>. The compiler checks
/// that each configuration fits the slot that holds it and that values have the declared type. Whether each slot holds a
/// configuration that declares the next descriptor is checked when the path is applied.
/// </remarks>
public sealed record ParameterPath<TRoot, TValue> : ParameterPath
    where TRoot : class, IConfigurationNode
{
    /// <summary>Creates the path of one descriptor.</summary>
    public ParameterPath(IParameter<TRoot, TValue> parameter)
        : base([ParameterPathResolution.StepOf(parameter)])
    {
    }

    internal ParameterPath(ValueArray<ParameterStep> steps)
        : base(steps)
    {
    }

    /// <summary>A descriptor is a path of length one.</summary>
    public static implicit operator ParameterPath<TRoot, TValue>(Parameter<TRoot, TValue> parameter) => new((IParameter<TRoot, TValue>)parameter);

    /// <inheritdoc cref="op_Implicit(Parameter{TRoot, TValue})"/>
    public static implicit operator ParameterPath<TRoot, TValue>(SettingParameter<TRoot, TValue> parameter) => new((IParameter<TRoot, TValue>)parameter);
}

// One step of a path: a parameter name, the descriptor it must be unless any of that name fits, and an optional list index.
internal readonly record struct ParameterStep(string Name, IParameter? Descriptor, int? Index);

/// <summary>Reads and sets parameters by path, for callers that address settings by descriptor path or by name rather than by typed property.</summary>
/// <remarks>
/// <para>
/// Typed code reads properties and copies configurations with <c>with</c>. A path serves experiments, interop and user
/// interfaces. A string path names parameters from the root, separated by dots, such as <c>Mutator.MutationStrength</c>,
/// and a zero-based index selects one configuration of a list parameter, such as <c>Algorithms[1].PopulationSize</c>.
/// The methods that take a string apply the path <see cref="ParameterPath.Parse"/> reads from it. A path reaches what the
/// configurations declare, so a reference list entry or what a delegate creates is not part of one.
/// </para>
/// <para>
/// A path locates a configuration node, and setting a value changes that node wherever the graph holds it, as a
/// <see cref="Substitution"/> would. The receiver is not changed.
/// </para>
/// </remarks>
public static class ParameterPathExtensions
{
    extension(IConfigurationNode root)
    {
        /// <summary>Lists every parameter reachable from this configuration with its path and value, depth first in declaration order.</summary>
        /// <remarks>
        /// A configuration's parameters follow the parameter that holds it. A configuration the graph holds in several places
        /// lists its parameters once, under the first path that reaches it.
        /// </remarks>
        public IReadOnlyList<ParameterValue> GetParameterValues()
        {
            var values = new List<ParameterValue>();
            ParameterPathResolution.Collect(root, "", values, new HashSet<IConfigurationNode>(ReferenceEqualityComparer.Instance));
            return values;
        }

        /// <summary>Returns the descriptor of the parameter the path names, which states its declared type.</summary>
        /// <remarks>For a list entry, such as <c>Algorithms[1]</c>, this is the list parameter.</remarks>
        /// <exception cref="ArgumentException">The path does not name a parameter of this configuration graph.</exception>
        public IParameter GetParameter(string path) => ParameterPath.Parse(path).GetParameter(root);

        /// <summary>Reads the value the path names.</summary>
        /// <exception cref="ArgumentException">The path does not name a parameter of this configuration graph.</exception>
        public object? GetParameterValue(string path) => ParameterPath.Parse(path).GetValue(root);

        /// <inheritdoc cref="WithParameterValue{TRoot}(TRoot, string, object?)"/>
        /// <remarks>
        /// For callers that hold a configuration without its static type, such as a user interface or interop, which cannot
        /// infer a type argument.
        /// </remarks>
        public IConfigurationNode WithParameterValue(string path, object? value) => ParameterPath.Parse(path).WithValue(root, value);
    }

    extension<TRoot>(TRoot root) where TRoot : class, IConfigurationNode
    {
        /// <summary>Returns this configuration graph with the parameter the path names set to the value.</summary>
        /// <remarks>Numbers convert as <see cref="ParameterPath.WithValue{TRoot}(TRoot, object?)"/> describes.</remarks>
        /// <exception cref="ArgumentException">The path does not name a parameter, or the value does not fit its declared type.</exception>
        public TRoot WithParameterValue(string path, object? value) => ParameterPath.Parse(path).WithValue(root, value);
    }

    extension<TRoot, TOwner, TValue>(TRoot root)
        where TRoot : class, TOwner
        where TOwner : class, IConfigurationNode
    {
        /// <summary>Reads the value the path names.</summary>
        /// <exception cref="ArgumentException">A configuration on the path does not declare the next descriptor, or a slot on it is empty.</exception>
        public TValue GetParameterValue(ParameterPath<TOwner, TValue> path) => ParameterPathResolution.Read<TValue>(root, path);

        /// <summary>Returns this configuration graph with the parameter the path names set to the value.</summary>
        /// <remarks>The configuration that declares the parameter changes wherever the graph holds it.</remarks>
        /// <exception cref="ArgumentException">A configuration on the path does not declare the next descriptor, or a slot on it is empty.</exception>
        public TRoot WithParameterValue(ParameterPath<TOwner, TValue> path, TValue value) => ParameterPathResolution.With(root, path, value);
    }

    extension(IParameter slot)
    {
        /// <summary>Continues by name from the configuration this slot holds, whichever it is.</summary>
        /// <remarks>
        /// <c>GeneticAlgorithm&lt;RealVector&gt;.MutatorParameter.Then("Positions")</c> names the positions of any mutator that
        /// declares them, where a descriptor would require one mutator type. The string may hold several names and indices, as
        /// for <see cref="ParameterPath.Parse"/>.
        /// </remarks>
        /// <exception cref="ArgumentException">The string is not a parameter path.</exception>
        public ParameterPath Then(string path) => new([ParameterPathResolution.StepOf(slot), .. ParameterPathResolution.Parse(path)]);
    }

    extension<TOwner, TSlot>(IParameter<TOwner, TSlot> slot) where TOwner : class, IConfigurationNode
    {
        /// <summary>Continues from the configuration this slot holds to one of its parameters.</summary>
        /// <remarks>The configuration type must fit the slot; whether the slot holds one is checked when the path is applied.</remarks>
        public ParameterPath<TOwner, TNext> Then<TChild, TNext>(IParameter<TChild, TNext> next)
            where TChild : class, IConfigurationNode, TSlot
        {
            return new([ParameterPathResolution.StepOf(slot), ParameterPathResolution.StepOf(next)]);
        }
    }

    extension<TRoot, TSlot>(ParameterPath<TRoot, TSlot> path) where TRoot : class, IConfigurationNode
    {
        /// <inheritdoc cref="Then{TOwner, TSlot, TChild, TNext}(IParameter{TOwner, TSlot}, IParameter{TChild, TNext})"/>
        public ParameterPath<TRoot, TNext> Then<TChild, TNext>(IParameter<TChild, TNext> next)
            where TChild : class, IConfigurationNode, TSlot
        {
            return new([.. path.Steps, ParameterPathResolution.StepOf(next)]);
        }
    }

    extension<TOwner, TChild>(ListParameter<TOwner, TChild> list)
        where TOwner : class, IConfigurationNode
        where TChild : class, IConfigurationNode
    {
        /// <summary>Selects the configuration at a zero-based index of this list.</summary>
        /// <exception cref="ArgumentOutOfRangeException">The index is negative.</exception>
        public ParameterPath<TOwner, TChild> At(int index)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(index);
            return new([ParameterPathResolution.StepOf(list) with { Index = index }]);
        }
    }

    extension<TRoot, TChild>(ParameterPath<TRoot, ValueArray<TChild>> path)
        where TRoot : class, IConfigurationNode
        where TChild : class, IConfigurationNode
    {
        /// <summary>Selects the configuration at a zero-based index of the list this path names.</summary>
        /// <exception cref="ArgumentException">The path names a setting rather than a list of configurations.</exception>
        /// <exception cref="ArgumentOutOfRangeException">The index is negative.</exception>
        public ParameterPath<TRoot, TChild> At(int index)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(index);
            var last = path.Steps[^1];
            if (last.Index is not null || !last.Descriptor!.HoldsList)
                throw new ArgumentException($"'{path.Text}' names no list of configurations to index.", nameof(path));
            return new([.. path.Steps.Take(path.Steps.Count - 1), last with { Index = index }]);
        }
    }
}

// Reads string paths and applies paths to a configuration graph. ParameterPaths.Conversion.cs fits the values a path sets.
internal static partial class ParameterPathResolution
{
    // What one step of a path reaches: the configuration that declares the parameter, its descriptor, and the path text up to it.
    internal readonly record struct Target(IConfigurationNode Owner, IParameter Parameter, ParameterStep Step, string Path)
    {
        internal int? Index => Step.Index;

        // The value stored, or for a list entry the configuration at the index.
        internal object? Value => Index is int index ? Parameter.GetChildren(Owner)[index] : Parameter.GetValue(Owner);
    }

    internal static ParameterStep StepOf(IParameter parameter)
    {
        ArgumentNullException.ThrowIfNull(parameter);
        return new ParameterStep(parameter.Name, parameter, null);
    }

    internal static string Format(IEnumerable<ParameterStep> steps) => string.Join('.', steps.Select(Segment));

    // Reads a string path as one name step per segment.
    internal static ValueArray<ParameterStep> Parse(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        return path.Split('.').Select(segment => ParseSegment(segment, path)).ToValueArray();
    }

    // Follows the steps of a path from the root and returns what the last one reaches.
    internal static Target Resolve(IConfigurationNode root, ParameterPath path)
    {
        var text = path.Text;
        var target = Reach(root, path.Steps[0], "", text);
        foreach (var step in path.Steps.Skip(1))
            target = Reach(Child(target, text), step, target.Path, text);
        return target;
    }

    // Reads through the descriptor's typed getter, which converts a stored list to the declared list type.
    internal static TValue Read<TValue>(IConfigurationNode root, ParameterPath path)
    {
        var target = Resolve(root, path);
        return target.Index is null ? target.Parameter.GetValue<TValue>(target.Owner) : (TValue)target.Value!;
    }

    internal static TRoot With<TRoot>(TRoot root, ParameterPath path, object? value)
        where TRoot : class, IConfigurationNode
    {
        var target = Resolve(root, path);
        var fitted = Fit(target, value, path.Text);
        return root.Substitute(Substitution.Of<IConfigurationNode>(target.Owner, owner => target.Index is null
            ? target.Parameter.WithValue(owner, fitted)
            : target.Parameter.Rewrite(owner, new EntryRewriter(Segment(target.Step), (IConfigurationNode)fitted!))));
    }

    internal static void Collect(IConfigurationNode node, string path, List<ParameterValue> values, HashSet<IConfigurationNode> listed)
    {
        if (!listed.Add(node))
            return;
        foreach (var parameter in node.GetParameters())
        {
            values.Add(new ParameterValue(Combine(path, parameter.Name), parameter, parameter.GetValue(node)));
            foreach (var (child, childPath) in Children(node, parameter, path))
            {
                if (child == null)
                    throw new InvalidOperationException($"{childPath}: expected a configuration.");
                Collect(child, childPath, values, listed);
            }
        }
    }

    // The configurations one parameter of a node holds, each with its path. The path given is that of the node.
    internal static IEnumerable<(IConfigurationNode Child, string Path)> Children(IConfigurationNode node, IParameter parameter, string path)
    {
        return parameter.GetChildren(node).Select((child, index) => (child, Combine(path, parameter.HoldsList ? $"{parameter.Name}[{index}]" : parameter.Name)));
    }

    // Appends a parameter name to the path of the configuration declaring it.
    internal static string Combine(string path, string name) => path.Length == 0 ? name : $"{path}.{name}";

    // What the step reaches on the owner, which must declare the parameter and, for an index, hold that many configurations.
    private static Target Reach(IConfigurationNode owner, ParameterStep step, string reached, string path)
    {
        var parameter = step.Descriptor is { } descriptor ? Declared(owner, descriptor, reached, path) : Named(owner, step.Name, reached, path);
        if (step.Index is int index)
        {
            var list = Combine(reached, parameter.Name);
            if (!parameter.HoldsList)
                throw new ArgumentException($"'{path}' indexes '{list}', which holds no list of configurations.", nameof(path));
            var count = parameter.GetChildren(owner).Count;
            if (index >= count)
                throw new ArgumentException($"'{path}' indexes '{list}', which holds {count} configurations.", nameof(path));
        }

        return new Target(owner, parameter, step, Combine(reached, Segment(step)));
    }

    // The descriptor itself, which the owner must declare.
    private static IParameter Declared(IConfigurationNode owner, IParameter descriptor, string reached, string path)
    {
        return owner.GetParameters().Any(declared => ReferenceEquals(declared, descriptor))
            ? descriptor
            : throw new ArgumentException($"'{path}' names a {descriptor.Name} descriptor that {ExecutionSignature.Name(owner.GetType())} at {Location(reached)} does not declare.", nameof(path));
    }

    // The one parameter of the name that the owner declares.
    private static IParameter Named(IConfigurationNode owner, string name, string reached, string path)
    {
        var parameters = owner.GetParameters();
        var matches = parameters.Where(declared => declared.Name == name).ToArray();
        if (matches.Length > 1)
            throw new ArgumentException($"'{path}' is ambiguous: {ExecutionSignature.Name(owner.GetType())} at {Location(reached)} declares {matches.Length} parameters named {name}.", nameof(path));
        if (matches.Length == 0)
        {
            var declared = parameters.Count == 0 ? "no parameters" : $"the parameters {string.Join(", ", parameters.Select(candidate => candidate.Name))}";
            throw new ArgumentException($"'{path}' does not name a parameter: {ExecutionSignature.Name(owner.GetType())} at {Location(reached)} declares {declared}.", nameof(path));
        }

        return matches[0];
    }

    // The configuration a target holds, from which the next step continues.
    private static IConfigurationNode Child(Target target, string path)
    {
        if (target.Index is int index)
            return target.Parameter.GetChildren(target.Owner)[index];
        if (target.Parameter.HoldsList)
            throw new ArgumentException($"'{path}' continues past the list '{target.Path}'; select one configuration by index, as in '{target.Path}[0]'.", nameof(path));
        var children = target.Parameter.GetChildren(target.Owner);
        if (children.Count == 1)
            return children[0];
        var value = target.Value;
        throw new ArgumentException(value is null
            ? $"'{path}' continues past '{target.Path}', which is empty."
            : $"'{path}' continues past '{target.Path}', which holds the setting {Describe(value)} rather than a configuration.", nameof(path));
    }

    private static ParameterStep ParseSegment(string segment, string path)
    {
        var open = segment.IndexOf('[');
        var name = open < 0 ? segment : segment[..open];
        if (!ParameterNames.IsValid(name))
            throw Malformed(path);
        if (open < 0)
            return new ParameterStep(name, null, null);
        if (!segment.EndsWith(']'))
            throw Malformed(path);
        // Integer parsing tolerates trailing NUL characters, so the digits are checked first.
        var digits = segment.AsSpan(open + 1, segment.Length - open - 2);
        if (digits.ContainsAnyExceptInRange('0', '9') || !int.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out var index))
            throw Malformed(path);
        return new ParameterStep(name, null, index);
    }

    private static string Segment(ParameterStep step) => step.Index is int index ? $"{step.Name}[{index}]" : step.Name;

    private static string Location(string reached) => reached.Length == 0 ? "the root" : $"'{reached}'";

    private static string Describe(object? value)
    {
        return value switch
        {
            null => "null",
            IConfigurationNode or System.Collections.IEnumerable and not string => $"a {ExecutionSignature.Name(value.GetType())}",
            _ => string.Create(CultureInfo.InvariantCulture, $"the {ExecutionSignature.Name(value.GetType())} {value}"),
        };
    }

    private static ArgumentException Malformed(string path)
    {
        return new($"'{path}' is not a parameter path: separate parameter names with dots and index a list as in 'Algorithms[1]'.", nameof(path));
    }

    // Puts the entry into one list slot and leaves every other slot as it is.
    private sealed class EntryRewriter(string slot, IConfigurationNode entry) : ISlotRewriter
    {
        public IConfigurationNode Slot(IConfigurationNode owner, string name, Type slotType, IConfigurationNode child) => name == slot ? entry : child;

        public IConfigurationNode Reference(string name, IConfigurationNode entry) => entry;

        public void Boundary(IConfigurationNode owner, string name)
        {
        }
    }
}
