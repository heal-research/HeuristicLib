using System.Reflection;
using System.Runtime.CompilerServices;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Inspection;
using Value = HEAL.HeuristicLib.Configuration.ConfigurationValue;

namespace HEAL.HeuristicLib.Configuration;

/// <summary>Checks or constructs one document. Construction runs the same checks and bindings as the constructor-free check.</summary>
/// <remarks>
/// A definition's slot binds its type arguments. The children in its declared child slots supply the arguments the slot
/// leaves open. A referenced definition takes the one type its uses determine, wherever they occur, and construction creates
/// one instance for it. Paths start at <c>root</c>. Findings inside a referenced definition use <c>definitions[id]</c>.
/// </remarks>
internal sealed class ConfigurationReader(IReadOnlyDictionary<string, Type> types, ConfigurationDocument document, ConfigurationSettings settings)
{
    private const string Summary = "The configuration document cannot be built";

    private enum Mode
    {
        Collect,
        Check,
        Construct
    }

    /// <summary>A definition's description for a slot. Without a type, the description is the open or partially bound one.</summary>
    /// <remarks>Report an unresolved argument only when no child finding explains it.</remarks>
    private sealed record Binding(ConfigurationDescription? Description, Type? Type, string? Error = null, string? Unresolved = null);

    private readonly Dictionary<string, (ConfigurationDescription? Description, string? Error)> descriptions = new(StringComparer.Ordinal);
    private readonly Dictionary<Type, ConfigurationDescription> closed = [];
    // Valid for the current set of resolved references.
    private readonly Dictionary<(ConfigurationDefinition, Type), Binding> bindings = new(new IdentityComparer());
    private readonly Dictionary<string, Type> referenced = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Type[]> conflicts = new(StringComparer.Ordinal);

    private readonly List<ValidationDiagnostic> diagnostics = [];
    private readonly Dictionary<string, object?> visited = new(StringComparer.Ordinal);
    private Dictionary<string, List<Type>> uses = new(StringComparer.Ordinal);
    // Check and construction visit the same settings in declaration order, once per named definition.
    private readonly Queue<object> decoded = new();
    private Mode mode;

    /// <summary>Reports every finding for the root in the slot without invoking a configuration constructor.</summary>
    internal ValidationReport Check(Type slot)
    {
        ArgumentNullException.ThrowIfNull(slot);
        if (document.Definitions.Count > 0)
            Resolve(slot);
        Walk(Mode.Check, slot);
        return new ValidationReport(diagnostics.ToValueArray());
    }

    /// <summary>Constructs the root after a successful check, with one instance per reachable named definition.</summary>
    internal IConfigurationNode Build(Type slot)
    {
        var report = Check(slot);
        if (!report.IsValid)
            throw ValidationReport.Failure(Summary, report.Diagnostics);
        var root = Walk(Mode.Construct, slot);
        if (diagnostics.Count > 0)
            throw ValidationReport.Failure(Summary, diagnostics);
        return (IConfigurationNode)root!;
    }

    private object? Walk(Mode walk, Type slot)
    {
        mode = walk;
        diagnostics.Clear();
        visited.Clear();
        return Visit(document.Root, slot, "root");
    }

    // Each pass can type further references from their uses. A type, once inferred, stays the same in later passes.
    private void Resolve(Type slot)
    {
        var progressed = true;
        while (progressed)
        {
            uses = new(StringComparer.Ordinal);
            Walk(Mode.Collect, slot);
            progressed = false;
            foreach (var (id, candidates) in uses)
            {
                if (referenced.ContainsKey(id) || conflicts.ContainsKey(id))
                    continue;
                if (candidates.Count == 1)
                {
                    referenced.Add(id, candidates[0]);
                    progressed = true;
                }
                else if (candidates.Count > 1)
                {
                    conflicts.Add(id, [.. candidates]);
                }
            }

            // A definition that no use can type may still determine its own type, for example in a slot it does not fit.
            if (!progressed)
            {
                foreach (var id in uses.Keys)
                {
                    if (!referenced.ContainsKey(id) && !conflicts.ContainsKey(id) &&
                        Bind(document.Definitions[id], typeof(IConfigurationNode)).Type is { } own)
                    {
                        referenced.Add(id, own);
                        progressed = true;
                    }
                }
            }
            if (progressed)
                bindings.Clear();
        }
    }

    private object? Visit(Value value, Type slot, string path)
    {
        switch (value)
        {
            case ConfigurationDefinition definition:
                return Definition(definition, slot, path, diagnostics.Count);
            case Value.Reference link:
                return Referenced(link.Id, slot, path);
            default:
                Report(path, "expected a configuration.");
                return null;
        }
    }

    private object? Referenced(string id, Type slot, string path)
    {
        if (!document.Definitions.TryGetValue(id, out var definition))
        {
            Report(path, $"Missing definition '{id}'.");
            return null;
        }
        var type = referenced.GetValueOrDefault(id);
        if (mode == Mode.Collect && type == null)
        {
            if (!uses.TryGetValue(id, out var candidates))
            {
                candidates = [];
                uses.Add(id, candidates);
            }
            if (Bind(definition, slot).Type is { } candidate && !candidates.Contains(candidate))
                candidates.Add(candidate);
        }
        if (type != null && !slot.ContainsGenericParameters && !slot.IsAssignableFrom(type))
            Report(path, $"'{id}' does not fit {ExecutionSignature.Name(slot)}.");
        if (visited.TryGetValue(id, out var instance))
            return instance;

        visited.Add(id, null);
        var at = $"definitions[{id}]";
        var start = diagnostics.Count;
        if (conflicts.TryGetValue(id, out var alternatives))
            Report(at, $"Its uses require different types: {string.Join(", ", alternatives.Select(ExecutionSignature.Name))}.");
        instance = Definition(definition, type ?? typeof(IConfigurationNode), at, start);
        visited[id] = instance;
        return instance;
    }

    // Child findings make an unresolved argument a consequence, so it is reported only for a definition without them.
    private object? Definition(ConfigurationDefinition definition, Type slot, string path, int start)
    {
        var binding = Bind(definition, slot);
        if (binding.Error != null)
            Report(path, binding.Error);
        if (binding.Description is not { } description)
            return null;

        var supplied = definition.Parameters;
        foreach (var (name, _) in supplied)
        {
            if (!description.Parameters.ContainsKey(name))
                Report(Join(path, name), $"unknown setting on '{definition.Type}'.");
        }

        var values = mode == Mode.Construct ? new Dictionary<string, object?>(StringComparer.Ordinal) : null;
        foreach (var parameter in description.Parameters.Values)
        {
            var at = Join(path, parameter.Name);
            if (supplied.TryGetValue(parameter.Name, out var value))
            {
                var input = Input(value, parameter, at);
                values?.Add(parameter.Name, input);
            }
            else if (parameter.IsRequired)
            {
                Report(at, "missing required setting.");
            }
        }

        if (binding.Type == null)
        {
            if (binding.Unresolved != null && diagnostics.Count == start)
                Report(path, binding.Unresolved);
            return null;
        }
        return values == null || diagnostics.Count > 0 ? null : Construct(description, values, path);
    }

    private object? Input(Value value, ParameterDescription parameter, string path)
    {
        if (value == Value.Null)
        {
            if (!parameter.IsNullable)
                Report(path, "null is not permitted.");
            return null;
        }
        if (parameter.Participation == ParameterParticipation.Setting)
            return Setting(value, parameter, path);
        if (!parameter.IsList)
            return Visit(value, parameter.ValueType, path);
        if (value is not Value.Sequence list)
        {
            Report(path, "expected a configuration list.");
            return null;
        }

        var items = mode == Mode.Construct ? Array.CreateInstance(parameter.ValueType, list.Items.Count) : null;
        for (var i = 0; i < list.Items.Count; i++)
        {
            var item = Visit(list.Items[i], parameter.ValueType, $"{path}[{i}]");
            items?.SetValue(item, i);
        }
        return items;
    }

    private object? Setting(Value value, ParameterDescription parameter, string path)
    {
        // A semantic choice selects a type argument, which binding consumes. The constructor does not receive it.
        if (parameter.Choices.Count > 0)
        {
            if (value is not Value.Text text || !parameter.Choices.Contains(text.Value))
                Report(path, $"expected {string.Join(" or ", parameter.Choices)}.");
            return null;
        }
        // An open setting type is reported as an unresolved argument of its owner.
        if (mode == Mode.Collect || parameter.ValueType.ContainsGenericParameters)
            return null;
        if (mode == Mode.Construct)
            return decoded.Dequeue();
        if (settings.Decode(value, parameter.ValueType, path, diagnostics) is { } result)
            decoded.Enqueue(result);
        return null;
    }

    private object? Construct(ConfigurationDescription description, Dictionary<string, object?> values, string path)
    {
        var arguments = new object?[description.Constructor.GetParameters().Length];
        foreach (var parameter in description.Parameters.Values)
        {
            if (parameter.ConstructorArgument is { } argument)
                arguments[argument.Position] = values.GetValueOrDefault(parameter.Name, Type.Missing);
        }
        try
        {
            var node = (IConfigurationNode)description.Constructor.Invoke(arguments);
            foreach (var parameter in description.Parameters.Values)
            {
                if (parameter.ConstructorArgument == null && parameter.Parameter != null && values.TryGetValue(parameter.Name, out var value))
                    node = node.WithParameterValue(parameter.Name, value);
            }
            return node;
        }
        catch (Exception error) when (error is TargetInvocationException or ArgumentException or InvalidOperationException)
        {
            Report(path, Detail(error));
            return null;
        }
    }

    private void Report(string path, string message)
    {
        if (mode != Mode.Collect)
            diagnostics.Add(new ValidationDiagnostic(path, message));
    }

    private static string Join(string path, string name) => $"{path}.{name}";

    private static string Detail(Exception error) =>
        error is TargetInvocationException or TypeInitializationException ? error.GetBaseException().Message : error.Message;

    private Binding Bind(ConfigurationDefinition definition, Type slot)
    {
        var key = (definition, slot);
        if (bindings.TryGetValue(key, out var binding))
            return binding;
        binding = Infer(definition, slot);
        bindings[key] = binding;
        return binding;
    }

    private Binding Infer(ConfigurationDefinition definition, Type slot)
    {
        if (!types.TryGetValue(definition.Type, out var open))
            return new Binding(null, null, $"Unknown configuration '{definition.Type}'.");
        var (description, error) = Describe(definition.Type, open);
        if (description == null)
            return new Binding(null, null, error);

        var target = Target(slot);
        var inputs = new List<(Type Pattern, Type Actual)>();
        var solution = Solve(open, target, inputs);
        if (solution.Arguments == null && !solution.Ambiguous)
            return new Binding(description, null, $"'{definition.Type}' does not fit {ExecutionSignature.Name(slot)}.");

        var parameters = open.GetGenericArguments();
        var arguments = solution.Arguments ?? parameters;
        var ambiguous = solution.Ambiguous;
        string? conflict = null;
        var progressed = true;
        // Each step binds at least one more argument, until the children supply nothing new.
        while (progressed && conflict == null && arguments.Any(IsOpen))
        {
            progressed = false;
            foreach (var input in Inputs(definition, description, Partial(description, slot, arguments), arguments))
            {
                if (inputs.Contains(input))
                    continue;
                inputs.Add(input);
                solution = Solve(open, target, inputs);
                if ((conflict = solution.Conflict) != null)
                    break;
                ambiguous = solution.Ambiguous;
                if (solution.Arguments == null || solution.Arguments.SequenceEqual(arguments))
                    continue;
                arguments = solution.Arguments;
                progressed = true;
                break;
            }
        }

        // The slot can bind every argument and still disagree with the semantic choice.
        if (conflict == null && !arguments.Any(IsOpen) && Choice(definition, open, arguments) is { } choice && !inputs.Contains(choice))
        {
            inputs.Add(choice);
            conflict = Solve(open, target, inputs).Conflict;
        }

        if (conflict != null)
            return new Binding(Partial(description, slot, arguments), null, conflict);
        if (arguments.Any(IsOpen))
        {
            var missing = string.Join(", ", parameters.Where((_, i) => IsOpen(arguments[i])).Select(p => p.Name));
            var reason = ambiguous
                ? $"'{definition.Type}' implements {ExecutionSignature.Name(slot)} more than once. Its children do not select one."
                : $"Cannot infer {missing} for '{definition.Type}'.";
            return new Binding(Partial(description, slot, arguments), null, Unresolved: reason);
        }
        try
        {
            var type = GenericBinding.Close(open, slot, arguments);
            if (!closed.TryGetValue(type, out var bound))
            {
                bound = description.BindArguments(slot, arguments);
                closed.Add(type, bound);
            }
            return new Binding(bound, type);
        }
        catch (Exception failure) when (ConfigurationDescription.IsDeclarationError(failure))
        {
            return new Binding(description, null, Detail(failure));
        }
    }

    // Each closed child type supplies the arguments in its declared slot. A list supplies one input per item.
    private IEnumerable<(Type Pattern, Type Actual)> Inputs(ConfigurationDefinition definition, ConfigurationDescription description,
        ConfigurationDescription partial, Type[] arguments)
    {
        foreach (var (name, declared) in description.Parameters)
        {
            if (declared.Participation == ParameterParticipation.Setting || !definition.Parameters.TryGetValue(name, out var value))
                continue;
            var slot = partial.Parameters[name].ValueType;
            if (!slot.ContainsGenericParameters)
                continue;
            foreach (var item in Items(value, declared.IsList))
            {
                if (TypeOf(item, slot) is { ContainsGenericParameters: false } actual)
                    yield return (declared.ValueType, Contract(declared.ValueType, actual));
            }
        }
        if (Choice(definition, description.ConfigurationType, arguments) is { } choice)
            yield return choice;
    }

    private static IEnumerable<Value> Items(Value value, bool list)
    {
        if (!list)
            return [value];
        return value is Value.Sequence sequence ? sequence.Items : [];
    }

    // The counted boundary is a semantic choice of a type argument, available once the child has bound the candidate and state.
    private static (Type Pattern, Type Actual)? Choice(ConfigurationDefinition definition, Type open, Type[] arguments)
    {
        if (open != typeof(CountedAlgorithm<,,>) || IsOpen(arguments[0]) || IsOpen(arguments[1]) ||
            !definition.Parameters.TryGetValue("Observation", out var choice))
            return null;
        try
        {
            return (open.GetGenericArguments()[2], ConfigurationSettings.ObservationType(choice, arguments[0], arguments[1], "Observation"));
        }
        catch (Exception error) when (error is InvalidOperationException or ArgumentException)
        {
            // The setting check reports an unknown choice.
            return null;
        }
    }

    private Type? TypeOf(Value value, Type slot) => value switch
    {
        ConfigurationDefinition definition => Bind(definition, slot).Type,
        Value.Reference link when referenced.TryGetValue(link.Id, out var type) => type,
        Value.Reference link when document.Definitions.TryGetValue(link.Id, out var target) => Bind(target, slot).Type,
        _ => null
    };

    private (ConfigurationDescription? Description, string? Error) Describe(string id, Type open)
    {
        if (descriptions.TryGetValue(id, out var entry))
            return entry;
        try
        {
            entry = (new ConfigurationDescription(id, open, settings), null);
        }
        catch (Exception error) when (ConfigurationDescription.IsDeclarationError(error))
        {
            entry = (null, Detail(error));
        }
        descriptions.Add(id, entry);
        return entry;
    }

    private static ConfigurationDescription Partial(ConfigurationDescription description, Type slot, Type[] arguments)
    {
        try
        {
            return description.BindArguments(slot, arguments);
        }
        catch (Exception error) when (ConfigurationDescription.IsDeclarationError(error))
        {
            return description;
        }
    }

    // Without a conflict, missing arguments mean that the slot does not fit or that several of its contracts match.
    private static (Type[]? Arguments, bool Ambiguous, string? Conflict) Solve(Type open, Type slot, List<(Type Pattern, Type Actual)> inputs)
    {
        try
        {
            var arguments = GenericBinding.InferSlot(open, slot, out var ambiguous, [.. inputs]);
            return (arguments, ambiguous, null);
        }
        catch (InvalidOperationException conflict)
        {
            return (null, false, conflict.Message);
        }
    }

    // A generic parameter slot accepts what its constraint accepts. In a partial slot, every argument that is not closed
    // matches anything, so a partial argument such as PopulationState<TCandidate> cannot contradict a closed child.
    private static Type Target(Type slot)
    {
        if (slot.IsGenericParameter)
            return slot.GetGenericParameterConstraints().FirstOrDefault(c => !c.ContainsGenericParameters && typeof(IConfigurationNode).IsAssignableFrom(c))
                ?? typeof(IConfigurationNode);
        if (!slot.IsGenericType || !slot.ContainsGenericParameters || slot.IsGenericTypeDefinition)
            return slot;
        var definition = slot.GetGenericTypeDefinition();
        var wildcards = definition.GetGenericArguments();
        var arguments = slot.GetGenericArguments();
        for (var i = 0; i < arguments.Length; i++)
        {
            if (arguments[i].ContainsGenericParameters && !arguments[i].IsGenericParameter)
                arguments[i] = wildcards[i];
        }
        try
        {
            return definition.MakeGenericType(arguments);
        }
        catch (ArgumentException)
        {
            return definition;
        }
    }

    // A class slot binds through the child's matching base type. An interface slot considers all of the child's contracts.
    private static Type Contract(Type pattern, Type actual)
    {
        if (pattern.IsInterface || !pattern.IsGenericType)
            return actual;
        var definition = pattern.GetGenericTypeDefinition();
        for (var current = actual; current != null; current = current.BaseType)
        {
            if (current.IsGenericType && current.GetGenericTypeDefinition() == definition)
                return current;
        }
        return actual;
    }

    private static bool IsOpen(Type type) => type.ContainsGenericParameters;

    private sealed class IdentityComparer : IEqualityComparer<(ConfigurationDefinition Definition, Type Slot)>
    {
        public bool Equals((ConfigurationDefinition Definition, Type Slot) x, (ConfigurationDefinition Definition, Type Slot) y) =>
            ReferenceEquals(x.Definition, y.Definition) && x.Slot == y.Slot;

        public int GetHashCode((ConfigurationDefinition Definition, Type Slot) key) =>
            HashCode.Combine(RuntimeHelpers.GetHashCode(key.Definition), key.Slot);
    }
}
