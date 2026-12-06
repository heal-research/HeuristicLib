using System.Globalization;

namespace HEAL.HeuristicLib.Execution;

/// <summary>A parameter reached from a root configuration, with the path that names it and its current value.</summary>
/// <param name="Path">The parameter names from the root, such as <c>Mutator.MutationStrength</c>.</param>
/// <param name="Parameter">The descriptor declared by the configuration that holds the value.</param>
/// <param name="Value">The value the configuration stores, which for a list is the stored list.</param>
public readonly record struct ParameterValue(string Path, IParameter Parameter, object? Value);

/// <summary>A parameter path composed from descriptors, which names a <typeparamref name="TValue"/> reached from a <typeparamref name="TRoot"/>.</summary>
/// <remarks>
/// <para>
/// Compose one with <c>Then</c> and <c>At</c>, as in <c>GeneticAlgorithm&lt;RealVector&gt;.MutatorParameter.Then(GaussianMutator.MutationStrengthParameter)</c>,
/// and apply it through the configuration with <c>GetParameterValue</c> and <c>WithParameterValue</c>. It names the same
/// parameter as the string <see cref="Text"/> and yields the same labels. The compiler checks that each configuration fits
/// the slot that holds it and that values have the declared type; whether a slot holds that configuration is checked when
/// the path is applied.
/// </para>
/// <para>
/// Each step matches the descriptor it was composed from by identity, so a path does not resolve when a slot holds a
/// configuration that does not declare that descriptor. Two paths are equal when they consist of the same steps.
/// </para>
/// </remarks>
public sealed record ParameterPath<TRoot, TValue>
    where TRoot : class, IConfigurationNode
{
    internal ParameterPath(ValueArray<ParameterPathStep> steps)
    {
        Steps = steps;
    }

    internal ValueArray<ParameterPathStep> Steps { get; }

    /// <summary>The path as a string, such as <c>Mutator.MutationStrength</c>.</summary>
    public string Text => ParameterPathResolution.Format(Steps);

    /// <summary>The descriptor of the last parameter on the path, which for a list entry is the list parameter.</summary>
    public IParameter Parameter => Steps[^1].Descriptor!;

    public override string ToString() => Text;

    /// <summary>A descriptor is a path of length one.</summary>
    public static implicit operator ParameterPath<TRoot, TValue>(Parameter<TRoot, TValue> parameter) =>
        new([ParameterPathResolution.Step(parameter, typeof(TRoot))]);

    /// <inheritdoc cref="op_Implicit(Parameter{TRoot, TValue})"/>
    public static implicit operator ParameterPath<TRoot, TValue>(SettingParameter<TRoot, TValue> parameter) =>
        new([ParameterPathResolution.Step(parameter, typeof(TRoot))]);
}

// One step of a path: a parameter, by name or as a descriptor declared by the expected owner type, and an optional list index.
internal readonly record struct ParameterPathStep(string Name, IParameter? Descriptor, Type? Owner, int? Index);

/// <summary>Reads and sets parameters by path, for callers that address settings by name rather than by typed property.</summary>
/// <remarks>
/// <para>
/// Typed code reads properties and copies configurations with <c>with</c>. A path serves experiments, interop and user
/// interfaces, which receive parameter names as data. It names parameters from the root, separated by dots, such as
/// <c>Mutator.MutationStrength</c>, and a zero-based index selects one configuration of a list parameter, such as
/// <c>Algorithms[1].PopulationSize</c>. A path reaches what the configurations declare, so a reference list entry or what
/// a delegate creates is not part of one. A <see cref="ParameterPath{TRoot, TValue}"/> names the same parameters by
/// descriptor.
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

        /// <summary>Returns the descriptor of the parameter the path names, which states its type and intended range.</summary>
        /// <remarks>For a list entry, such as <c>Algorithms[1]</c>, this is the list parameter.</remarks>
        /// <exception cref="ArgumentException">The path does not name a parameter of this configuration graph.</exception>
        public IParameter GetParameter(string path) => ParameterPathResolution.Resolve(root, path, ParameterPathResolution.Parse(path)).Parameter;

        /// <summary>Reads the value the path names.</summary>
        /// <exception cref="ArgumentException">The path does not name a parameter of this configuration graph.</exception>
        public object? GetParameterValue(string path) => ParameterPathResolution.Read(root, path, ParameterPathResolution.Parse(path));

        /// <inheritdoc cref="WithParameterValue{TRoot}(TRoot, string, object?)"/>
        /// <remarks>
        /// For callers that hold a configuration without its static type, such as a user interface or interop, which cannot
        /// infer a type argument.
        /// </remarks>
        public IConfigurationNode WithParameterValue(string path, object? value) =>
            ParameterPathResolution.With(root, path, ParameterPathResolution.Parse(path), value, fit: true);
    }

    extension<TRoot>(TRoot root) where TRoot : class, IConfigurationNode
    {
        /// <summary>Returns this configuration graph with the parameter the path names set to the value.</summary>
        /// <remarks>
        /// A value of another numeric type is converted when the conversion loses nothing, so that values from interop or
        /// serialized data fit. The configuration that declares the parameter changes wherever the graph holds it.
        /// </remarks>
        /// <exception cref="ArgumentException">The path does not name a parameter, or the value does not fit its declared type.</exception>
        public TRoot WithParameterValue(string path, object? value) =>
            ParameterPathResolution.With(root, path, ParameterPathResolution.Parse(path), value, fit: true);
    }

    /// <summary>Reads the value the path names.</summary>
    /// <exception cref="ArgumentException">A slot on the path holds a configuration that does not declare the next parameter, or is empty.</exception>
    public static TValue GetParameterValue<TRoot, TOwner, TValue>(this TRoot root, ParameterPath<TOwner, TValue> path)
        where TRoot : class, TOwner
        where TOwner : class, IConfigurationNode =>
        (TValue)ParameterPathResolution.Read(root, path.Text, path.Steps)!;

    /// <summary>Returns this configuration graph with the parameter the path names set to the value.</summary>
    /// <remarks>The configuration that declares the parameter changes wherever the graph holds it.</remarks>
    /// <exception cref="ArgumentException">A slot on the path holds a configuration that does not declare the next parameter, or is empty.</exception>
    public static TRoot WithParameterValue<TRoot, TOwner, TValue>(this TRoot root, ParameterPath<TOwner, TValue> path, TValue value)
        where TRoot : class, TOwner
        where TOwner : class, IConfigurationNode =>
        ParameterPathResolution.With(root, path.Text, path.Steps, value, fit: false);

    extension<TOwner, TSlot>(IParameter<TOwner, TSlot> slot) where TOwner : class, IConfigurationNode
    {
        /// <summary>Continues from the configuration this slot holds to one of its parameters.</summary>
        /// <remarks>The configuration type must fit the slot; whether the slot holds one is checked when the path is applied.</remarks>
        public ParameterPath<TOwner, TNext> Then<TChild, TNext>(IParameter<TChild, TNext> next)
            where TChild : class, IConfigurationNode, TSlot =>
            new([ParameterPathResolution.Step(slot, typeof(TOwner)), ParameterPathResolution.Step(next, typeof(TChild))]);
    }

    extension<TRoot, TSlot>(ParameterPath<TRoot, TSlot> path) where TRoot : class, IConfigurationNode
    {
        /// <inheritdoc cref="Then{TOwner, TSlot, TChild, TNext}(IParameter{TOwner, TSlot}, IParameter{TChild, TNext})"/>
        public ParameterPath<TRoot, TNext> Then<TChild, TNext>(IParameter<TChild, TNext> next)
            where TChild : class, IConfigurationNode, TSlot =>
            new([.. path.Steps, ParameterPathResolution.Step(next, typeof(TChild))]);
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
            return new([ParameterPathResolution.Step(list, typeof(TOwner)) with { Index = index }]);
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

// Resolves paths against a configuration graph.
internal static class ParameterPathResolution
{
    // What a path names: the parameter, the configuration that declares it and, for a list entry, its index.
    internal readonly record struct Target(IConfigurationNode Owner, IParameter Parameter, int? Index);

    internal static ParameterPathStep Step(IParameter descriptor, Type owner) => new(descriptor.Name, descriptor, owner, null);

    internal static ValueArray<ParameterPathStep> Parse(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        return path.Split('.').Select(segment => ParseSegment(segment, path)).ToValueArray();
    }

    internal static string Format(IReadOnlyList<ParameterPathStep> steps) =>
        string.Join('.', steps.Select(step => step.Index is int index ? $"{step.Name}[{index}]" : step.Name));

    internal static Target Resolve(IConfigurationNode root, string path, IReadOnlyList<ParameterPathStep> steps)
    {
        var owner = root;
        for (var position = 0; position < steps.Count - 1; position++)
        {
            var parameter = Find(owner, steps, position, path);
            owner = Child(owner, parameter, steps[position].Index, path, Format([.. steps.Take(position + 1)]));
        }
        return new Target(owner, Find(owner, steps, steps.Count - 1, path), steps[^1].Index);
    }

    internal static object? Read(IConfigurationNode root, string path, IReadOnlyList<ParameterPathStep> steps)
    {
        var target = Resolve(root, path, steps);
        return target.Index is int index ? target.Parameter.GetChildren(target.Owner)[index] : target.Parameter.GetValue(target.Owner);
    }

    internal static TRoot With<TRoot>(TRoot root, string path, IReadOnlyList<ParameterPathStep> steps, object? value, bool fit)
        where TRoot : class, IConfigurationNode
    {
        var target = Resolve(root, path, steps);
        var fitted = fit ? Fit(value, target.Parameter.ValueType) : value;
        return root.Substitute(Substitution.Of<IConfigurationNode>(target.Owner, owner => target.Index is int index
            ? WithEntry(owner, target.Parameter, index, fitted, path)
            : WithValue(owner, target.Parameter, fitted, path)));
    }

    internal static void Collect(IConfigurationNode node, string prefix, List<ParameterValue> values, HashSet<IConfigurationNode> listed)
    {
        if (!listed.Add(node))
            return;
        foreach (var parameter in node.GetParameters())
        {
            var path = prefix + parameter.Name;
            values.Add(new ParameterValue(path, parameter, parameter.GetValue(node)));
            var children = parameter.GetChildren(node);
            if (parameter.HoldsList)
            {
                for (var index = 0; index < children.Count; index++)
                    Collect(children[index], $"{path}[{index}].", values, listed);
            }
            else if (children.Count == 1)
            {
                Collect(children[0], path + ".", values, listed);
            }
        }
    }

    // Converts an integer or floating-point value to the declared numeric type when the conversion loses nothing, which is
    // what values from interop and serialized data need; anything else is left for the parameter to reject. A value is read
    // through IConvertible, so that number types of other runtimes, such as Python integers, convert as well.
    internal static object? Fit(object? value, Type declared)
    {
        var type = Nullable.GetUnderlyingType(declared) ?? declared;
        if (value is null || type.IsInstanceOfType(value) || value is not IConvertible number)
            return value;
        var source = number.GetTypeCode();
        return (Type.GetTypeCode(type), Integral(source), source is TypeCode.Double or TypeCode.Single) switch
        {
            (TypeCode.Int32, true, _) when number.ToInt64(CultureInfo.InvariantCulture) is var integer and >= int.MinValue and <= int.MaxValue => (int)integer,
            (TypeCode.Int32, _, true) when number.ToDouble(CultureInfo.InvariantCulture) is var real && double.IsInteger(real) && real is >= int.MinValue and <= int.MaxValue => (int)real,
            (TypeCode.Int64, true, _) => number.ToInt64(CultureInfo.InvariantCulture),
            (TypeCode.Int64, _, true) when number.ToDouble(CultureInfo.InvariantCulture) is var real && double.IsInteger(real) && real is >= long.MinValue and < long.MaxValue => (long)real,
            (TypeCode.Double, true, _) when number.ToInt64(CultureInfo.InvariantCulture) is var integer && (long)(double)integer == integer => (double)integer,
            (TypeCode.Double, _, true) => number.ToDouble(CultureInfo.InvariantCulture),
            _ => value,
        };
    }

    // Integer type codes whose values fit a long.
    private static bool Integral(TypeCode code) => code is >= TypeCode.SByte and <= TypeCode.Int64 and not TypeCode.UInt64;

    internal static IConfigurationNode WithValue(IConfigurationNode owner, IParameter parameter, object? value, string path)
    {
        if (!parameter.AcceptsValue(value))
            throw new ArgumentException($"'{path}' is declared as {ExecutionSignature.Name(parameter.ValueType)} and cannot hold {Describe(value)}.", nameof(value));
        return parameter.WithValue(owner, value);
    }

    internal static IConfigurationNode WithEntry(IConfigurationNode owner, IParameter parameter, int index, object? value, string path)
    {
        if (value is not IConfigurationNode entry || !parameter.ValueType.IsInstanceOfType(entry))
            throw new ArgumentException($"'{path}' holds {ExecutionSignature.Name(parameter.ValueType)} and cannot hold {Describe(value)}.", nameof(value));
        return parameter.Rewrite(owner, new EntryRewriter($"{parameter.Name}[{index}]", entry));
    }

    private static ParameterPathStep ParseSegment(string segment, string path)
    {
        var open = segment.IndexOf('[');
        if (open < 0)
            return segment.Length > 0 ? new(segment, null, null, null) : throw Malformed(path);
        if (open == 0 || !segment.EndsWith(']') ||
            !int.TryParse(segment.AsSpan(open + 1, segment.Length - open - 2), NumberStyles.None, CultureInfo.InvariantCulture, out var index))
            throw Malformed(path);
        return new(segment[..open], null, null, index);
    }

    // Finds the step's parameter on the owner, by descriptor identity for a composed path and by name for a string, and
    // checks its index.
    private static IParameter Find(IConfigurationNode owner, IReadOnlyList<ParameterPathStep> steps, int position, string path)
    {
        var step = steps[position];
        var reached = Format([.. steps.Take(position)]);
        var at = reached.Length == 0 ? "the root" : $"'{reached}'";
        var parameters = owner.GetParameters();
        IParameter parameter;
        if (step.Descriptor is not null)
        {
            parameter = parameters.FirstOrDefault(declared => ReferenceEquals(declared, step.Descriptor))
                ?? throw new ArgumentException($"'{path}' expects {ExecutionSignature.Name(step.Owner!)} at {at}, which holds {ExecutionSignature.Name(owner.GetType())}.", nameof(path));
        }
        else
        {
            var matches = parameters.Where(declared => declared.Name == step.Name).ToArray();
            if (matches.Length != 1)
            {
                var declared = parameters.Count == 0 ? "no parameters" : $"the parameters {string.Join(", ", parameters.Select(candidate => candidate.Name))}";
                throw new ArgumentException($"'{path}' does not name a parameter: {ExecutionSignature.Name(owner.GetType())} at {at} declares {declared}.", nameof(path));
            }
            parameter = matches[0];
        }
        if (step.Index is int index)
            CheckEntry(owner, parameter, index, path, reached);
        return parameter;
    }

    private static void CheckEntry(IConfigurationNode owner, IParameter parameter, int index, string path, string reached)
    {
        if (!parameter.HoldsList)
            throw new ArgumentException($"'{path}' indexes {Describe(reached, parameter)}, which holds no list of configurations.", nameof(path));
        var count = parameter.GetChildren(owner).Count;
        if (index >= count)
            throw new ArgumentException($"'{path}' indexes {Describe(reached, parameter)}, which holds {count} configurations.", nameof(path));
    }

    private static IConfigurationNode Child(IConfigurationNode owner, IParameter parameter, int? index, string path, string reached)
    {
        if (index is int entry)
            return parameter.GetChildren(owner)[entry];
        if (parameter.HoldsList)
            throw new ArgumentException($"'{path}' continues past the list '{reached}'; select one configuration by index, as in '{reached}[0]'.", nameof(path));
        var children = parameter.GetChildren(owner);
        if (children.Count == 1)
            return children[0];
        var value = parameter.GetValue(owner);
        throw new ArgumentException(value is null
            ? $"'{path}' continues past '{reached}', which is empty."
            : $"'{path}' continues past '{reached}', which holds the setting {Describe(value)} rather than a configuration.", nameof(path));
    }

    private static string Describe(string reached, IParameter parameter) =>
        reached.Length == 0 ? $"'{parameter.Name}'" : $"'{reached}.{parameter.Name}'";

    private static string Describe(object? value) => value switch
    {
        null => "null",
        IConfigurationNode or System.Collections.IEnumerable and not string => $"a {ExecutionSignature.Name(value.GetType())}",
        _ => string.Create(CultureInfo.InvariantCulture, $"the {ExecutionSignature.Name(value.GetType())} {value}"),
    };

    private static ArgumentException Malformed(string path) =>
        new($"'{path}' is not a parameter path: separate parameter names with dots and index a list as in 'Algorithms[1]'.", nameof(path));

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
