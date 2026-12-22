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

    /// <summary>A checked definition with its supplied inputs: decoded settings, plans of children and arrays of plans.</summary>
    /// <remarks>All references to one definition share its plan, and with it the constructed instance.</remarks>
    private sealed class Plan(ConfigurationDescription description, string path)
    {
        public ConfigurationDescription Description { get; } = description;
        public string Path { get; } = path;
        public Dictionary<string, object?> Inputs { get; } = new(StringComparer.Ordinal);
        public IConfigurationNode? Instance { get; set; }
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
    // Inference follows references only when they all resolve without a cycle.
    private bool follow = true;

    private readonly List<ValidationDiagnostic> diagnostics = [];
    private readonly Dictionary<string, Plan?> named = new(StringComparer.Ordinal);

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
        if (follow)
            ResolveReferences(root);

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
        PlanRoot(slot);
        return new ValidationReport(diagnostics.ToValueArray());
    }

    /// <summary>Constructs the root after a successful check, with one instance per reachable named definition.</summary>
    internal IConfigurationNode Build(Type slot)
    {
        var root = PlanRoot(slot);
        return diagnostics.Count == 0 ? Construct(root!) : throw ValidationReport.Failure(Summary, diagnostics);
    }

    private Plan? PlanRoot(Type slot)
    {
        ResolveReferences(slot);
        return PlanDefinition(document.Root, slot, "root", diagnostics.Count);
    }

    // A plan without findings holds everything that construction needs. With findings, only the findings matter.
    private Plan? PlanChild(Value value, Type slot, string path)
    {
        switch (value)
        {
            case ConfigurationDefinition definition:
                return PlanDefinition(definition, slot, path, diagnostics.Count);
            case Value.Reference link:
                return PlanReference(link.Id, slot, path);
            default:
                Report(path, "expected a configuration.");
                return null;
        }
    }

    private Plan? PlanReference(string id, Type slot, string path)
    {
        // A use that the definition cannot fill explains why the definition stays unresolved.
        var start = diagnostics.Count;
        var definition = document.Definitions[id];
        var type = referenced.GetValueOrDefault(id);
        var actual = type ?? types.GetValueOrDefault(definition.Type);
        if (actual is not null && !GenericBinding.Fits(actual, slot))
            Report(path, $"'{id}' does not fit {ExecutionSignature.Name(slot)}.");
        if (named.TryGetValue(id, out var plan))
            return plan;

        var at = $"definitions[{id}]";
        if (conflicts.TryGetValue(id, out var alternatives))
            Report(at, $"Its uses require different types: {string.Join(", ", alternatives.Select(ExecutionSignature.Name))}.");
        plan = PlanDefinition(definition, type ?? typeof(IConfigurationNode), at, start);
        named.Add(id, plan);
        return plan;
    }

    // Findings since the start make an unresolved argument a consequence, so it is reported only without them.
    private Plan? PlanDefinition(ConfigurationDefinition definition, Type slot, string path, int start)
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
                Report($"{path}.{name}", $"unknown setting on '{definition.Type}'.");
        }

        var plan = new Plan(description, path);
        foreach (var parameter in description.Parameters.Values)
        {
            var at = $"{path}.{parameter.Name}";
            if (supplied.TryGetValue(parameter.Name, out var value))
                plan.Inputs.Add(parameter.Name, PlanInput(value, parameter, at));
            else if (parameter.IsRequired)
                Report(at, "missing required setting.");
        }
        if (binding.Unresolved is not null && diagnostics.Count == start)
            Report(path, binding.Unresolved);
        return plan;
    }

    private object? PlanInput(Value value, ParameterDescription parameter, string path)
    {
        if (value == Value.Null)
        {
            if (!parameter.IsNullable)
                Report(path, "null is not permitted.");
            return null;
        }
        if (parameter.Participation == ParameterParticipation.Setting)
            return DecodeSetting(value, parameter, path);
        if (!parameter.IsList)
            return PlanChild(value, parameter.ValueType, path);
        if (value is Value.Sequence list)
            return list.Items.Select((item, i) => PlanChild(item, parameter.ValueType, $"{path}[{i}]")).ToArray();
        Report(path, "expected a configuration list.");
        return null;
    }

    private object? DecodeSetting(Value value, ParameterDescription parameter, string path)
    {
        // A semantic choice selects a type argument, which binding consumes. The constructor does not receive it.
        if (parameter.Choices.Count > 0)
        {
            if (value is not Value.Text text || !parameter.Choices.Contains(text.Value))
                Report(path, $"expected {string.Join(" or ", parameter.Choices)}.");
            return null;
        }
        // An open setting type is reported as an unresolved argument of its owner.
        return parameter.ValueType.ContainsGenericParameters ? null : settings.Decode(value, parameter.ValueType, path, diagnostics);
    }

    private static IConfigurationNode Construct(Plan plan)
    {
        if (plan.Instance is not null)
            return plan.Instance;
        // Omitted inputs keep the defaults of the constructor and the property initializers.
        var constructor = plan.Description.Constructor;
        var arguments = new object?[constructor.GetParameters().Length];
        Array.Fill(arguments, Type.Missing);
        var properties = new List<(string Name, object? Value)>();
        foreach (var parameter in plan.Description.Parameters.Values)
        {
            if (!plan.Inputs.TryGetValue(parameter.Name, out var input))
                continue;
            var value = ConstructInput(input, parameter);
            if (parameter.ConstructorArgument is ParameterInfo argument)
                arguments[argument.Position] = value;
            else if (parameter.Parameter is not null)
                properties.Add((parameter.Name, value));
        }
        try
        {
            var node = (IConfigurationNode)constructor.Invoke(arguments);
            foreach (var (name, value) in properties)
                node = node.WithParameterValue(name, value);
            plan.Instance = node;
            return node;
        }
        catch (Exception error) when (error is TargetInvocationException or ArgumentException or InvalidOperationException)
        {
            throw ValidationReport.Failure(Summary, [new ValidationDiagnostic(plan.Path, Detail(error))]);
        }
    }

    private static object? ConstructInput(object? input, ParameterDescription parameter)
    {
        if (input is Plan child)
            return Construct(child);
        if (input is not Plan?[] plans)
            return input;
        var items = Array.CreateInstance(parameter.ValueType, plans.Length);
        for (var i = 0; i < plans.Length; i++)
            items.SetValue(Construct(plans[i]!), i);
        // Constructors accept the array directly. WithParameterValue requires the descriptor's ValueArray<T>.
        return parameter.ConstructorArgument is null ? OwnedValueArray.MakeGenericMethod(parameter.ValueType).Invoke(null, [items]) : items;
    }

    private void Report(string path, string message) => diagnostics.Add(new ValidationDiagnostic(path, message));

    /// <summary>Types each reachable named definition from all its uses. Requires resolvable, acyclic references.</summary>
    /// <remarks>Each pass can type further definitions, because a new type closes further slots. A type, once inferred, stays the same.</remarks>
    private void ResolveReferences(Type root)
    {
        if (document.Definitions.Count == 0)
            return;
        Dictionary<string, List<Type>> uses;
        do
        {
            bindings.Clear();
            uses = new(StringComparer.Ordinal);
            CollectUses(document.Root, root, uses);
        }
        while (AddUsedTypes(uses) || AddOwnTypes(uses.Keys));
    }

    // The types that the uses of each definition require. A definition contributes the uses inside it once.
    private void CollectUses(ConfigurationDefinition definition, Type slot, Dictionary<string, List<Type>> uses)
    {
        var description = Bind(definition, slot).Description;
        if (description is null)
            return;
        foreach (var (parameter, value) in Children(definition, description))
        {
            if (value is ConfigurationDefinition child)
                CollectUses(child, parameter.ValueType, uses);
            if (value is not Value.Reference link)
                continue;
            var target = document.Definitions[link.Id];
            var type = referenced.GetValueOrDefault(link.Id);
            var first = uses.TryAdd(link.Id, []);
            var candidate = type is null ? Bind(target, parameter.ValueType).Type : null;
            if (candidate is not null && !uses[link.Id].Contains(candidate))
                uses[link.Id].Add(candidate);
            if (first)
                CollectUses(target, type ?? typeof(IConfigurationNode), uses);
        }
    }

    private bool AddUsedTypes(Dictionary<string, List<Type>> uses)
    {
        var progressed = false;
        foreach (var (id, candidates) in uses.Where(use => IsUndecided(use.Key)))
        {
            if (candidates.Count > 1)
                conflicts.Add(id, [.. candidates]);
            if (candidates.Count != 1)
                continue;
            referenced.Add(id, candidates[0]);
            progressed = true;
        }
        return progressed;
    }

    // A definition that no use can type may still determine its own type, for example in a slot it does not fit.
    private bool AddOwnTypes(IEnumerable<string> ids)
    {
        var progressed = false;
        foreach (var id in ids.Where(IsUndecided))
        {
            var own = Bind(document.Definitions[id], typeof(IConfigurationNode)).Type;
            if (own is null)
                continue;
            referenced.Add(id, own);
            progressed = true;
        }
        return progressed;
    }

    private bool IsUndecided(string id) => !referenced.ContainsKey(id) && !conflicts.ContainsKey(id);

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
        foreach (var (declared, item) in Children(definition, description))
        {
            var slot = partial.Parameters[declared.Name].ValueType;
            var actual = slot.ContainsGenericParameters ? TypeOf(item, slot) : null;
            if (actual is not null)
                yield return (declared.Name, declared.ValueType, actual);
        }
    }

    // The values supplied for the child slots and reference lists. A list supplies one value per item.
    private static IEnumerable<(ParameterDescription Slot, Value Value)> Children(ConfigurationDefinition definition, ConfigurationDescription description)
    {
        foreach (var slot in description.Parameters.Values)
        {
            if (slot.Participation == ParameterParticipation.Setting || !definition.Parameters.TryGetValue(slot.Name, out var value))
                continue;
            if (!slot.IsList)
            {
                yield return (slot, value);
            }
            else if (value is Value.Sequence list)
            {
                foreach (var item in list.Items)
                    yield return (slot, item);
            }
        }
    }

    // A referenced type supplies arguments only where it fits, so that its use reports the misfit.
    private Type? TypeOf(Value value, Type slot)
    {
        return value switch
        {
            ConfigurationDefinition definition => Bind(definition, slot).Type,
            Value.Reference when !follow => null,
            Value.Reference link when referenced.TryGetValue(link.Id, out var type) => GenericBinding.Fits(type, slot) ? type : null,
            Value.Reference link => Bind(document.Definitions[link.Id], slot).Type,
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
