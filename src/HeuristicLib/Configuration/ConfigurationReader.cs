using System.Reflection;
using System.Runtime.CompilerServices;
using HEAL.HeuristicLib.Execution;
using Value = HEAL.HeuristicLib.Configuration.ConfigurationValue;

namespace HEAL.HeuristicLib.Configuration;

/// <summary>Infers the types in one document to resolve a draft slot, check the document or construct it.</summary>
/// <remarks>
/// A definition's slot binds its type arguments. The children in its declared child slots supply the arguments the slot
/// leaves open. A referenced definition takes the one type its uses determine, wherever they occur, and construction creates
/// one instance for it. Paths start at <c>root</c>. Findings inside a referenced definition use <c>definitions[id]</c>.
/// A check and a construction need a document whose references all resolve without a cycle and whose depth is within the limit.
/// </remarks>
internal sealed class ConfigurationReader(IReadOnlyDictionary<string, Type> types, ConfigurationDocument document, ConfigurationSettings settings)
{
    private const string Summary = "The configuration document cannot be built";

    private static readonly MethodInfo OwnedValueArray = typeof(ValueArray).GetMethod(nameof(ValueArray.FromOwnedArray))!;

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
    // Valid for the current set of resolved references. An inline definition binds the same in every occurrence with the same slot.
    private readonly Dictionary<(ConfigurationDefinition, Type), Binding> bindings = new(new IdentityComparer());
    private readonly Dictionary<string, Type> referenced = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Type[]> conflicts = new(StringComparer.Ordinal);

    private readonly List<ValidationDiagnostic> diagnostics = [];
    private readonly Dictionary<string, object?> visited = new(StringComparer.Ordinal);
    private Dictionary<string, List<Type>> uses = new(StringComparer.Ordinal);
    // Keep the definition id separate because it can itself contain path syntax such as "].ChildOperators[0".
    private readonly Dictionary<(string? Definition, string Path), object?> decoded = [];
    private string? currentDefinition;
    // Inference follows references only when they all resolve without a cycle.
    private bool follow = true;
    private Mode mode;

    /// <summary>Describes the child slot at the path, bound as far as the draft determines it. Reports and constructs nothing.</summary>
    /// <remarks>
    /// Each owner along the path binds as in a check, from its slot, its children and the uses of a referenced definition.
    /// An ambiguous or misfitting owner keeps its partial binding. With a missing or cyclic reference anywhere in the draft,
    /// inference does not follow references, and an owner reached through one binds in the slot that refers to it.
    /// </remarks>
    internal ParameterDescription ResolveSlot(Type root, string path)
    {
        follow = document.ValidateReferences().IsValid;
        document.ValidateDepth(follow).ThrowIfInvalid();
        if (follow && document.Definitions.Count > 0)
            Resolve(root);

        var slot = root;
        ParameterDescription? parameter = null;
        foreach (var step in document.Trace(path))
        {
            if (step.Definition is not null && referenced.TryGetValue(step.Definition, out var type))
                slot = type;
            var binding = Bind(step.Owner, slot);
            var owner = binding.Description ?? throw new InvalidOperationException(binding.Error);
            if (!owner.Parameters.TryGetValue(step.Name, out parameter) || (step.Index is not null && !parameter.IsList))
                throw new ArgumentException($"Unknown slot '{step.Name}' in '{path}'.", nameof(path));
            slot = parameter.ValueType;
        }
        return parameter ?? throw new ArgumentException("Expected a child path.", nameof(path));
    }

    /// <summary>Reports every finding for the root in the slot without invoking a configuration constructor.</summary>
    internal ValidationReport Check(Type slot)
    {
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
                    if (referenced.ContainsKey(id) || conflicts.ContainsKey(id))
                        continue;
                    var own = Bind(document.Definitions[id], typeof(IConfigurationNode)).Type;
                    if (own is not null)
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
        if (mode == Mode.Collect && type is null)
        {
            if (!uses.TryGetValue(id, out var candidates))
            {
                candidates = [];
                uses.Add(id, candidates);
            }
            var candidate = Bind(definition, slot).Type;
            if (candidate is not null && !candidates.Contains(candidate))
                candidates.Add(candidate);
        }

        // A use that the definition cannot fill explains why the definition stays unresolved.
        var start = diagnostics.Count;
        var actual = type ?? types.GetValueOrDefault(definition.Type);
        if (mode != Mode.Collect && actual is not null && !GenericBinding.Fits(actual, slot))
            Report(path, $"'{id}' does not fit {ExecutionSignature.Name(slot)}.");
        if (visited.TryGetValue(id, out var instance))
            return instance;

        visited.Add(id, null);
        var at = $"definitions[{id}]";
        if (conflicts.TryGetValue(id, out var alternatives))
            Report(at, $"Its uses require different types: {string.Join(", ", alternatives.Select(ExecutionSignature.Name))}.");
        var parent = currentDefinition;
        currentDefinition = id;
        instance = Definition(definition, type ?? typeof(IConfigurationNode), at, start);
        currentDefinition = parent;
        visited[id] = instance;
        return instance;
    }

    // Child findings make an unresolved argument a consequence, so it is reported only for a definition without them.
    private object? Definition(ConfigurationDefinition definition, Type slot, string path, int start)
    {
        var binding = Bind(definition, slot);
        if (binding.Error is not null)
            Report(path, binding.Error);
        var description = binding.Description;
        if (description is null)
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

        if (binding.Type is null)
        {
            if (binding.Unresolved is not null && diagnostics.Count == start)
                Report(path, binding.Unresolved);
            return null;
        }
        return values is null || diagnostics.Count > 0 ? null : Construct(description, values, path);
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
        // Constructors accept the array directly. WithParameterValue requires the descriptor's ValueArray<T>.
        if (items is null || parameter.ConstructorArgument is not null)
            return items;
        return OwnedValueArray.MakeGenericMethod(parameter.ValueType).Invoke(null, [items]);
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
        // Construction follows a successful check, which decoded every setting that it reaches.
        if (mode == Mode.Construct)
            return decoded[(currentDefinition, path)];
        decoded[(currentDefinition, path)] = settings.Decode(value, parameter.ValueType, path, diagnostics);
        return null;
    }

    private object? Construct(ConfigurationDescription description, Dictionary<string, object?> values, string path)
    {
        var arguments = new object?[description.Constructor.GetParameters().Length];
        foreach (var parameter in description.Parameters.Values)
        {
            if (parameter.ConstructorArgument is not null)
                arguments[parameter.ConstructorArgument.Position] = values.GetValueOrDefault(parameter.Name, Type.Missing);
        }
        try
        {
            var node = (IConfigurationNode)description.Constructor.Invoke(arguments);
            foreach (var parameter in description.Parameters.Values)
            {
                if (parameter.ConstructorArgument is null && parameter.Parameter is not null && values.TryGetValue(parameter.Name, out var value))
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

    private static string Detail(Exception error)
    {
        return error is TargetInvocationException or TypeInitializationException ? error.GetBaseException().Message : error.Message;
    }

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
        if (description is null)
            return new Binding(null, null, error);

        var matches = GenericBinding.Matches(open, slot);
        if (matches.Count == 0)
            return new Binding(description, null, $"'{definition.Type}' does not fit {ExecutionSignature.Name(slot)}.");

        var (arguments, ambiguous) = GenericBinding.Summarize(open, matches);
        // The child that made an unambiguous binding ambiguous. Without one, the slot leaves the choice.
        string? cause = null;
        var seen = new HashSet<(Type, Type)>();
        var progressed = true;
        // Each step binds at least one more argument, until the children supply nothing new.
        while (progressed && arguments.Any(IsOpen))
        {
            progressed = false;
            foreach (var (name, pattern, actual) in Inputs(definition, description, Partial(description, slot, arguments)))
            {
                if (!seen.Add((pattern, actual)))
                    continue;
                var refined = GenericBinding.Refine(open, matches, pattern, actual);
                // A child that contradicts the others is reported where it does not fit once its owner is bound.
                if (refined.Count == 0)
                    continue;
                matches = refined;
                var (next, multiple) = GenericBinding.Summarize(open, matches);
                if (multiple && !ambiguous)
                    cause = name;
                ambiguous = multiple;
                if (next.SequenceEqual(arguments))
                    continue;
                arguments = next;
                progressed = true;
                break;
            }
        }

        // A semantic choice selects its argument once the other arguments that its constraints read are known.
        // The selection can still disagree with a slot that binds the same argument.
        var pending = description.TypeChoices.Where(choice => definition.Parameters.TryGetValue(choice.Name, out var value) && value is Value.Text).ToList();
        for (var selected = true; selected && pending.Count > 0;)
        {
            selected = false;
            foreach (var choice in pending.Where(choice => choice.IsReady(arguments)).ToArray())
            {
                pending.Remove(choice);
                selected = true;
                var name = ((Value.Text)definition.Parameters[choice.Name]).Value;
                // The setting check reports an unknown option.
                if (!choice.Options.TryGetValue(name, out var option))
                    continue;
                // An option that does not fit these arguments is not offered by the bound description, which the setting check reports.
                var (actual, reason) = TypeChoice.Close(option, choice.Parameter, arguments);
                if (actual is null && reason is null)
                    continue;
                if (actual is null)
                    return new Binding(Partial(description, slot, arguments), null, $"{choice.Name} '{name}' of '{definition.Type}' {reason}.");
                var refined = GenericBinding.Refine(open, matches, choice.Parameter, actual);
                if (refined.Count == 0)
                    return new Binding(Partial(description, slot, arguments), null,
                        $"{choice.Name} '{name}' of '{definition.Type}' does not fit {ExecutionSignature.Name(slot)}.");
                matches = refined;
                (arguments, ambiguous) = GenericBinding.Summarize(open, matches);
            }
        }

        if (arguments.Any(IsOpen))
        {
            var missing = string.Join(", ", open.GetGenericArguments().Where((_, i) => IsOpen(arguments[i])).Select(p => p.Name));
            var reason = $"Cannot infer {missing} for '{definition.Type}'.";
            if (ambiguous)
                reason += cause is null ? " Multiple bindings match the slot." : $" Its {cause} fits in more than one way.";
            return new Binding(Partial(description, slot, arguments), null, Unresolved: reason);
        }

        Type type;
        try
        {
            type = GenericBinding.Close(open, slot, arguments);
        }
        catch (InvalidOperationException)
        {
            return new Binding(description, null, $"'{definition.Type}' does not fit {ExecutionSignature.Name(slot)}. "
                + $"Its constraints reject {string.Join(", ", arguments.Select(ExecutionSignature.Name))}.");
        }
        if (!closed.TryGetValue(type, out var bound))
        {
            try
            {
                bound = description.BindArguments(slot, arguments);
            }
            catch (Exception failure) when (ConfigurationDescription.IsDeclarationError(failure))
            {
                return new Binding(description, null, Detail(failure));
            }
            closed.Add(type, bound);
        }
        return new Binding(bound, type);
    }

    // Each child of a known type supplies the arguments in its declared slot. A list supplies one input per item.
    private IEnumerable<(string Name, Type Pattern, Type Actual)> Inputs(ConfigurationDefinition definition,
        ConfigurationDescription description, ConfigurationDescription partial)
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
                var actual = TypeOf(item, slot);
                if (actual is not null)
                    yield return (name, declared.ValueType, actual);
            }
        }
    }

    private static IEnumerable<Value> Items(Value value, bool list)
    {
        if (!list)
            return [value];
        return value is Value.Sequence sequence ? sequence.Items : [];
    }

    // A referenced type supplies arguments only where it fits, so that its use reports the misfit.
    private Type? TypeOf(Value value, Type slot)
    {
        return value switch
        {
            ConfigurationDefinition definition => Bind(definition, slot).Type,
            Value.Reference when !follow => null,
            Value.Reference link when referenced.TryGetValue(link.Id, out var type) => GenericBinding.Fits(type, slot) ? type : null,
            Value.Reference link when document.Definitions.TryGetValue(link.Id, out var target) => Bind(target, slot).Type,
            _ => null
        };
    }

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

    private static bool IsOpen(Type type) => type.ContainsGenericParameters;

    private sealed class IdentityComparer : IEqualityComparer<(ConfigurationDefinition Definition, Type Slot)>
    {
        public bool Equals((ConfigurationDefinition Definition, Type Slot) x, (ConfigurationDefinition Definition, Type Slot) y)
        {
            return ReferenceEquals(x.Definition, y.Definition) && x.Slot == y.Slot;
        }

        public int GetHashCode((ConfigurationDefinition Definition, Type Slot) key)
        {
            return HashCode.Combine(RuntimeHelpers.GetHashCode(key.Definition), key.Slot);
        }
    }
}
