using System.Globalization;
using HEAL.HeuristicLib.Numerics;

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
/// <see cref="Text"/> matches by name instead, so text stored and read back also resolves where another configuration
/// declares a parameter of the same name.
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

        /// <summary>Returns the descriptor of the parameter the path names, which states its declared type.</summary>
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
            ParameterPathResolution.With(root, path, ParameterPathResolution.Parse(path), value);
    }

    extension<TRoot>(TRoot root) where TRoot : class, IConfigurationNode
    {
        /// <summary>Returns this configuration graph with the parameter the path names set to the value.</summary>
        /// <remarks>
        /// An <see langword="int"/>, <see langword="long"/> or <see langword="double"/> parameter also takes a number of
        /// another type when the conversion loses nothing, so that values from interop or serialized data fit. A
        /// <see cref="CountOrFraction"/> parameter takes an integer as a count and a real number as a fraction, so <c>1</c>
        /// and <c>1.0</c> stay distinct. The configuration that declares the parameter changes wherever the graph holds it.
        /// </remarks>
        /// <exception cref="ArgumentException">The path does not name a parameter, or the value does not fit its declared type.</exception>
        public TRoot WithParameterValue(string path, object? value) =>
            ParameterPathResolution.With(root, path, ParameterPathResolution.Parse(path), value);
    }

    /// <summary>Reads the value the path names.</summary>
    /// <exception cref="ArgumentException">A slot on the path holds a configuration that does not declare the next parameter, or is empty.</exception>
    public static TValue GetParameterValue<TRoot, TOwner, TValue>(this TRoot root, ParameterPath<TOwner, TValue> path)
        where TRoot : class, TOwner
        where TOwner : class, IConfigurationNode =>
        ParameterPathResolution.Read<TValue>(root, path.Text, path.Steps);

    /// <summary>Returns this configuration graph with the parameter the path names set to the value.</summary>
    /// <remarks>The configuration that declares the parameter changes wherever the graph holds it.</remarks>
    /// <exception cref="ArgumentException">A slot on the path holds a configuration that does not declare the next parameter, or is empty.</exception>
    public static TRoot WithParameterValue<TRoot, TOwner, TValue>(this TRoot root, ParameterPath<TOwner, TValue> path, TValue value)
        where TRoot : class, TOwner
        where TOwner : class, IConfigurationNode =>
        ParameterPathResolution.With(root, path.Text, path.Steps, value);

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
    internal readonly record struct Target(IConfigurationNode Owner, IParameter Parameter, int? Index)
    {
        // The value stored, or for a list entry the configuration at the index.
        internal object? Value => Index is int index ? Parameter.GetChildren(Owner)[index] : Parameter.GetValue(Owner);
    }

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

    internal static object? Read(IConfigurationNode root, string path, IReadOnlyList<ParameterPathStep> steps) =>
        Resolve(root, path, steps).Value;

    // Reads through the descriptor's typed getter, which converts a stored list to the declared list type.
    internal static TValue Read<TValue>(IConfigurationNode root, string path, IReadOnlyList<ParameterPathStep> steps)
    {
        var target = Resolve(root, path, steps);
        return target.Index is null ? target.Parameter.GetValue<TValue>(target.Owner) : (TValue)target.Value!;
    }

    internal static TRoot With<TRoot>(TRoot root, string path, IReadOnlyList<ParameterPathStep> steps, object? value)
        where TRoot : class, IConfigurationNode
    {
        var target = Resolve(root, path, steps);
        var fitted = Fit(target, value, path);
        return root.Substitute(Substitution.Of<IConfigurationNode>(target.Owner, owner => target.Index is int index
            ? target.Parameter.Rewrite(owner, new EntryRewriter($"{target.Parameter.Name}[{index}]", (IConfigurationNode)fitted!))
            : target.Parameter.WithValue(owner, fitted)));
    }

    // Returns the value as the parameter or list entry a path names holds it, or throws when that cannot hold it.
    internal static object? Fit(Target target, object? value, string path)
    {
        var converted = Convert(value, target, path);
        var fits = target.Index is null
            ? target.Parameter.AcceptsValue(converted)
            : converted is IConfigurationNode && target.Parameter.ValueType.IsInstanceOfType(converted);
        return fits ? converted : throw new ArgumentException(Rejection(path, target, value), nameof(value));
    }

    internal static void Collect(IConfigurationNode node, string path, List<ParameterValue> values, HashSet<IConfigurationNode> listed)
    {
        if (!listed.Add(node))
            return;
        foreach (var parameter in node.GetParameters())
        {
            values.Add(new ParameterValue(Combine(path, parameter.Name), parameter, parameter.GetValue(node)));
            foreach (var (child, childPath) in Children(node, parameter, path))
                Collect(child, childPath, values, listed);
        }
    }

    // The configurations one parameter of a node holds, each with its path. The path given is that of the node.
    internal static IEnumerable<(IConfigurationNode Child, string Path)> Children(IConfigurationNode node, IParameter parameter, string path) =>
        parameter.GetChildren(node).Select((child, index) => (child, Combine(path, parameter.HoldsList ? $"{parameter.Name}[{index}]" : parameter.Name)));

    // Appends a parameter name to the path of the configuration declaring it.
    internal static string Combine(string path, string name) => path.Length == 0 ? name : $"{path}.{name}";

    // Converts a number to the declared numeric type when nothing is lost, which is what values from interop and serialized
    // data need; anything else is left for the parameter to reject. A value is read through IConvertible, so that numbers
    // of other runtimes, such as Python integers, convert as well. An enumeration value is not a number here.
    private static object? Convert(object? value, Target target, string path)
    {
        var type = Nullable.GetUnderlyingType(target.Parameter.ValueType) ?? target.Parameter.ValueType;
        var code = Type.GetTypeCode(type);
        if (value is null or Enum || type.IsEnum || type.IsInstanceOfType(value) || value is not IConvertible number ||
            (code is not (TypeCode.Int32 or TypeCode.Int64 or TypeCode.Double) && type != typeof(CountOrFraction)))
            return value;
        var widened = Widen(number, value, target, path);
        return code switch
        {
            TypeCode.Int32 when Count(widened) is int integer => integer,
            TypeCode.Int64 when Integer(widened) is Int128 integer && integer >= long.MinValue && integer <= long.MaxValue => (long)integer,
            TypeCode.Double when Real(widened) is double real => real,
            // The type left is CountOrFraction, where the type of the number decides as in C#: 1 is a count and 1.0 a fraction.
            TypeCode.Object when widened is long or ulong => Count(widened) is int count ? CountOrFraction.FromCount(count) : value,
            TypeCode.Object when Real(widened) is double fraction => CountOrFraction.FromFraction(fraction),
            _ => value,
        };
    }

    // 2^63 and 2^64, the first doubles beyond the range of a long and of an unsigned long.
    private const double LongLimit = 9223372036854775808d;
    private const double UnsignedLongLimit = 18446744073709551616d;

    // Reads a number as a long, unsigned long, decimal or double, which hold every value of the narrower types. A number of
    // another runtime can report a type its value does not fit, such as a Python integer beyond the range of a long.
    private static object? Widen(IConvertible number, object value, Target target, string path)
    {
        try
        {
            return number.GetTypeCode() switch
            {
                TypeCode.SByte or TypeCode.Byte or TypeCode.Int16 or TypeCode.UInt16 or TypeCode.Int32 or TypeCode.UInt32 or TypeCode.Int64 =>
                    number.ToInt64(CultureInfo.InvariantCulture),
                TypeCode.UInt64 => number.ToUInt64(CultureInfo.InvariantCulture),
                TypeCode.Decimal => number.ToDecimal(CultureInfo.InvariantCulture),
                TypeCode.Single or TypeCode.Double => number.ToDouble(CultureInfo.InvariantCulture),
                _ => null,
            };
        }
        catch (Exception exception) when (exception is InvalidCastException or OverflowException)
        {
            throw new ArgumentException(Rejection(path, target, value), nameof(value), exception);
        }
    }

    // The widened number as an integer, or null when it has a fraction or is a double beyond the range of a long.
    private static Int128? Integer(object? number) => number switch
    {
        long integer => integer,
        ulong integer => integer,
        decimal integer when decimal.IsInteger(integer) => (Int128)integer,
        double real when double.IsInteger(real) && real >= -LongLimit && real < LongLimit => (long)real,
        _ => null,
    };

    // The widened number as an int, or null when it has a fraction or is out of range.
    private static int? Count(object? number) =>
        Integer(number) is Int128 integer && integer >= int.MinValue && integer <= int.MaxValue ? (int)integer : null;

    // The widened number as a double, or null when the double does not convert back to the same value. The limits keep the
    // conversion back from saturating, which would turn the rounded 2^63 back into long.MaxValue.
    private static double? Real(object? number) => number switch
    {
        double real => real,
        long integer when (double)integer is var real && real < LongLimit && (long)real == integer => real,
        ulong integer when (double)integer is var real && real < UnsignedLongLimit && (ulong)real == integer => real,
        decimal value when (double)value is var real && (decimal)real == value => real,
        _ => null,
    };

    private static string Rejection(string path, Target target, object? value)
    {
        var declared = ExecutionSignature.Name(target.Parameter.ValueType);
        return $"'{path}' is declared as {(target.Parameter.HoldsList && target.Index is null ? $"a ValueArray<{declared}>" : declared)} and cannot hold {Describe(value)}.";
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
                ?? throw new ArgumentException(step.Owner!.IsInstanceOfType(owner)
                    ? $"'{path}' was composed from a {step.Name} descriptor that {ExecutionSignature.Name(owner.GetType())} at {at} does not declare."
                    : $"'{path}' expects {ExecutionSignature.Name(step.Owner)} at {at}, which holds {ExecutionSignature.Name(owner.GetType())}.", nameof(path));
        }
        else
        {
            var matches = parameters.Where(declared => declared.Name == step.Name).ToArray();
            if (matches.Length > 1)
                throw new ArgumentException($"'{path}' is ambiguous: {ExecutionSignature.Name(owner.GetType())} at {at} declares {matches.Length} parameters named {step.Name}.", nameof(path));
            if (matches.Length == 0)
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
