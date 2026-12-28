using System.Runtime.CompilerServices;
using HEAL.HeuristicLib.Execution;
using Value = HEAL.HeuristicLib.Configuration.ConfigurationValue;

namespace HEAL.HeuristicLib.Configuration;

/// <summary>Infers the type of each definition in one document. Returns errors as data and constructs nothing.</summary>
/// <remarks>
/// A definition's slot binds its type arguments. The children in its declared child slots supply the arguments the slot
/// leaves open. A referenced definition takes the one type its uses determine, wherever they occur.
/// </remarks>
internal sealed class ConfigurationBinder(IReadOnlyDictionary<string, Type> types, ConfigurationDocument document, ConfigurationSettings settings)
{
    /// <summary>A definition's description for a slot. Without a type, the description is the open or partially bound one.</summary>
    /// <remarks>Report an unresolved argument only when no child finding explains it.</remarks>
    internal sealed record Binding(ConfigurationDescription? Description, Type? Type, Finding? Error = null, Finding? Unresolved = null);

    /// <summary>What to report about a definition or one of its inputs. The caller knows where the definition is.</summary>
    internal sealed record Finding(string Code, string Message, string? Input = null);

    private readonly Dictionary<string, (ConfigurationDescription? Description, string? Error)> descriptions = new(StringComparer.Ordinal);
    private readonly Dictionary<Type, ConfigurationDescription> closed = [];
    // Valid for the current set of resolved references. An inline definition binds the same in every occurrence with the same slot.
    private readonly Dictionary<(ConfigurationDefinition, Type), Binding> bindings = new(new IdentityComparer());
    private readonly Dictionary<string, Type> referenced = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Type[]> conflicts = new(StringComparer.Ordinal);
    // Inference follows references only when they all resolve without a cycle.
    private bool follow = true;

    /// <summary>The type that all uses of a definition agree on or that it determines itself, if there is one.</summary>
    internal Type? ReferencedType(string id) => referenced.GetValueOrDefault(id);

    /// <summary>The different types that the uses of a definition require, empty without a conflict.</summary>
    internal IReadOnlyList<Type> ConflictingTypes(string id) => conflicts.GetValueOrDefault(id, []);

    /// <summary>Describes the child slot at the path, bound as far as the draft determines it. Reports and constructs nothing.</summary>
    /// <remarks>
    /// Each owner along the path binds as in a check, from its slot, its children and the uses of a referenced definition.
    /// An ambiguous or misfitting owner keeps its partial binding. With a missing or cyclic reference anywhere in the draft,
    /// inference does not follow references, and an owner reached through one binds in the slot that refers to it.
    /// The execution of the root becomes that of the slot, or null where an owner does not declare what it passes on.
    /// </remarks>
    internal (ParameterDescription Slot, KnownExecution? Execution) ResolveSlot(Type root, string path, KnownExecution? execution = null)
    {
        follow = document.ValidateReferences().IsValid;
        document.ValidateDepth(follow).ThrowIfInvalid();
        if (follow)
        {
            document.ValidateSize().ThrowIfInvalid();
            ResolveReferences(root);
        }

        var slot = root;
        ParameterDescription? parameter = null;
        foreach (var step in document.Trace(path))
        {
            if (step.Definition is not null && referenced.TryGetValue(step.Definition, out var type))
                slot = type;
            var binding = Bind(step.Owner, slot);
            var owner = binding.Description ?? throw new InvalidOperationException(binding.Error!.Message);
            if (!owner.Parameters.TryGetValue(step.Name, out parameter) || (step.Index is not null && !parameter.IsList))
                throw new ArgumentException($"Unknown slot '{step.Name}' in '{path}'.", nameof(path));
            slot = parameter.ValueType;
            execution = ConfigurationMatch.ChildExecution(owner, parameter, execution);
        }
        return (parameter ?? throw new ArgumentException("Expected a child path.", nameof(path)), execution);
    }

    /// <summary>Types each reachable named definition from all its uses. Requires resolvable, acyclic references.</summary>
    /// <remarks>Each pass can type further definitions, because a new type closes further slots. A type, once inferred, stays the same.</remarks>
    internal void ResolveReferences(Type root)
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

    internal Binding Bind(ConfigurationDefinition definition, Type slot)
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
            return new Binding(null, null, new Finding(ConfigurationCodes.UnknownConfiguration, $"Unknown configuration '{definition.Type}'.{Suggestion(definition.Type, slot)}"));
        var (description, error) = Describe(definition.Type, open);
        if (description is null)
            return new Binding(null, null, new Finding(ConfigurationCodes.InvalidDeclaration, error!));

        var matches = GenericBinding.Matches(open, slot);
        if (matches.Count == 0)
            return new Binding(description, null, Misfit($"'{definition.Type}' does not fit {ExecutionSignature.Name(slot)}."));

        var (arguments, ambiguous) = GenericBinding.Summarize(open, matches);
        // The child that made an unambiguous binding ambiguous. Without one, the slot leaves the choice.
        string? cause = null;
        var seen = new HashSet<(Type, Type)>();
        var progressed = true;
        // Each step binds at least one more argument, until the children supply nothing new.
        while (progressed && arguments.Any(IsOpen))
        {
            progressed = false;
            foreach (var (name, pattern, actual) in Inputs(definition, description, arguments))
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
                    return new Binding(Partial(description, arguments), null, Misfit($"{choice.Name} '{name}' of '{definition.Type}' {reason}.", choice.Name));
                var refined = GenericBinding.Refine(open, matches, choice.Parameter, actual);
                if (refined.Count == 0)
                    return new Binding(Partial(description, arguments), null,
                        Misfit($"{choice.Name} '{name}' of '{definition.Type}' does not fit {ExecutionSignature.Name(slot)}.", choice.Name));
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
            return new Binding(Partial(description, arguments), null,
                Unresolved: new Finding(ambiguous ? ConfigurationCodes.AmbiguousBinding : ConfigurationCodes.UnresolvedType, reason));
        }

        var (type, _) = GenericBinding.Close(open, arguments);
        if (type is null)
            return new Binding(description, null, Misfit($"'{definition.Type}' does not fit {ExecutionSignature.Name(slot)}. "
                + $"Its constraints reject {string.Join(", ", arguments.Select(ExecutionSignature.Name))}."));
        if (!closed.TryGetValue(type, out var bound))
        {
            (bound, var failure) = ConfigurationDescription.Attempt(() => description.WithArguments(type, arguments));
            if (bound is null)
            {
                return new Binding(description, null, description.RejectsArguments(type)
                    ? Misfit(failure!)
                    : new Finding(ConfigurationCodes.InvalidDeclaration, failure!));
            }
            closed.Add(type, bound);
        }
        return new Binding(bound, type);
    }

    // Without its prefix, an identifier such as RealVector.UniformMutator could mean several configurations.
    private string Suggestion(string name, Type slot)
    {
        var identifiers = types.Where(pair => pair.Key.EndsWith($".{name}", StringComparison.Ordinal) && GenericBinding.Fits(pair.Value, slot))
            .Select(pair => $"'{pair.Key}'").Order(StringComparer.Ordinal).ToArray();
        return identifiers.Length == 0 ? "" : $" Use {string.Join(" or ", identifiers)}.";
    }

    private static Finding Misfit(string message, string? input = null) => new(ConfigurationCodes.IncompatibleType, message, input);

    // Each child of a known type supplies the arguments in its declared slot. A list supplies one input per item.
    private IEnumerable<(string Name, Type Pattern, Type Actual)> Inputs(ConfigurationDefinition definition,
        ConfigurationDescription description, Type[] arguments)
    {
        foreach (var (declared, item) in Children(definition, description))
        {
            // The choice alone decides its argument. A child may also accept a base type of the chosen one.
            if (description.TypeChoices.Any(choice => GenericBinding.MentionedParameters(declared.ValueType).Contains(choice.Parameter)))
                continue;
            var slot = KnownSlot(declared.ValueType, description.ConfigurationType, arguments);
            var actual = slot.ContainsGenericParameters ? TypeOf(item, slot) : null;
            if (actual is not null)
                yield return (declared.Name, declared.ValueType, actual);
        }
    }

    // The arguments known so far can already violate a constraint of the slot, which is reported once the owner is closed.
    private static Type KnownSlot(Type declared, Type open, Type[] arguments)
    {
        try
        {
            return GenericBinding.Substitute(declared, open, arguments);
        }
        catch (ArgumentException)
        {
            return declared;
        }
    }

    /// <summary>The values supplied for the child slots and reference lists. A list supplies one value per item.</summary>
    internal static IEnumerable<(ParameterDescription Slot, Value Value)> Children(ConfigurationDefinition definition, ConfigurationDescription description)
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
        entry = ConfigurationDescription.Attempt(() => new ConfigurationDescription(id, open, settings, types));
        descriptions.Add(id, entry);
        return entry;
    }

    // The description for the arguments known so far. If they cannot be described, the open description still names the inputs.
    private static ConfigurationDescription Partial(ConfigurationDescription description, Type[] arguments)
    {
        var (type, _) = GenericBinding.Close(description.ConfigurationType, arguments);
        if (type is null)
            return description;
        return ConfigurationDescription.Attempt(() => description.WithArguments(type, arguments)).Description ?? description;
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
