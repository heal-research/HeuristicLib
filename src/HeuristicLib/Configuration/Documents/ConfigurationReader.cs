using System.Reflection;
using HEAL.HeuristicLib.Execution;
using Value = HEAL.HeuristicLib.Configuration.ConfigurationValue;

namespace HEAL.HeuristicLib.Configuration;

/// <summary>Checks one document for a root slot and constructs it from the plan that the check leaves.</summary>
/// <remarks>
/// Construction creates one instance for a referenced definition. Locations start at <c>root</c>, and inside a referenced
/// definition at <c>definitions</c> and its identifier. The references of the document must all resolve without a cycle,
/// and its depth and size must be within the limits. Use one reader per check or construction.
/// </remarks>
internal sealed class ConfigurationReader(IReadOnlyDictionary<string, Type> types, ConfigurationDocument document, ConfigurationSettings settings)
{
    private const string Summary = "The configuration document cannot be built";

    private static readonly MethodInfo OwnedValueArray = typeof(ValueArray).GetMethod(nameof(ValueArray.FromOwnedArray))!;

    /// <summary>A checked definition with its supplied inputs: decoded settings, plans of children and arrays of plans.</summary>
    /// <remarks>All references to one definition share its plan, and with it the constructed instance.</remarks>
    private sealed class Plan(ConfigurationDescription description, ValidationLocation location)
    {
        public ConfigurationDescription Description { get; } = description;
        public ValidationLocation Location { get; } = location;
        public Dictionary<string, object?> Inputs { get; } = new(StringComparer.Ordinal);
        public IConfigurationNode? Instance { get; set; }
    }

    private readonly ConfigurationBinder binder = new(types, document, settings);
    private readonly List<ValidationDiagnostic> diagnostics = [];
    private readonly Dictionary<string, Plan?> named = new(StringComparer.Ordinal);

    /// <summary>Reports every finding for the root in the slot without invoking a configuration constructor.</summary>
    internal ValidationReport Check(Type slot)
    {
        PlanRoot(slot);
        return ValidationReport.Of(diagnostics);
    }

    /// <summary>Constructs the root after a successful check, with one instance per reachable named definition.</summary>
    internal IConfigurationNode Build(Type slot)
    {
        var root = PlanRoot(slot);
        return diagnostics.Count == 0 ? Construct(root!) : throw ValidationReport.Failure(Summary, ValidationReport.Of(diagnostics).Diagnostics);
    }

    /// <summary>The instance of each named definition that the root reaches, after construction.</summary>
    internal IReadOnlyDictionary<string, IConfigurationNode> Named =>
        named.ToDictionary(pair => pair.Key, pair => pair.Value!.Instance!, StringComparer.Ordinal);

    private Plan? PlanRoot(Type slot)
    {
        binder.ResolveReferences(slot);
        return PlanDefinition(document.Root, slot, ConfigurationDocument.RootLocation, diagnostics.Count);
    }

    // A plan without findings holds everything that construction needs. With findings, only the findings matter.
    private Plan? PlanChild(Value value, Type slot, ValidationLocation location)
    {
        switch (value)
        {
            case ConfigurationDefinition definition:
                return PlanDefinition(definition, slot, location, diagnostics.Count);
            case Value.Reference link:
                return PlanReference(link.Id, slot, location);
            default:
                Report(location, ConfigurationCodes.InvalidValue, "expected a configuration.");
                return null;
        }
    }

    private Plan? PlanReference(string id, Type slot, ValidationLocation location)
    {
        // A use that the definition cannot fill explains why the definition stays unresolved.
        var start = diagnostics.Count;
        var definition = document.Definitions[id];
        var type = binder.ReferencedType(id);
        var actual = type ?? types.GetValueOrDefault(definition.Type);
        if (actual is not null && !GenericBinding.Fits(actual, slot))
            Report(location, ConfigurationCodes.IncompatibleType, $"'{id}' does not fit {ExecutionSignature.Name(slot)}.");
        if (named.TryGetValue(id, out var plan))
            return plan;

        var at = ConfigurationDocument.DefinitionLocation(id);
        var alternatives = binder.ConflictingTypes(id);
        if (alternatives.Count > 0)
        {
            Report(at, ConfigurationCodes.IncompatibleType,
                $"Its uses require different types: {string.Join(", ", alternatives.Select(ExecutionSignature.Name))}.");
        }
        // An unknown configuration gets a suggestion for the slot that refers to it first.
        var unresolved = types.ContainsKey(definition.Type) ? typeof(IConfigurationNode) : slot;
        plan = PlanDefinition(definition, type ?? unresolved, at, start);
        named.Add(id, plan);
        return plan;
    }

    // Findings since the start make an unresolved argument a consequence, so it is reported only without them.
    private Plan? PlanDefinition(ConfigurationDefinition definition, Type slot, ValidationLocation location, int start)
    {
        var binding = binder.Bind(definition, slot);
        if (binding.Error is not null)
            Report(binding.Error.Input is null ? location : location.Then(binding.Error.Input), binding.Error.Code, binding.Error.Message);
        var description = binding.Description;
        if (description is null)
            return null;

        var supplied = definition.Parameters;
        // A map enumerates in an order that differs between processes. The order of findings must not.
        foreach (var name in supplied.Select(pair => pair.Key).Where(name => !description.Parameters.ContainsKey(name)).Order(StringComparer.Ordinal))
            Report(location.Then(name), ConfigurationCodes.UnknownInput, $"unknown setting on '{definition.Type}'.");

        var plan = new Plan(description, location);
        foreach (var parameter in description.Parameters.Values)
        {
            var at = location.Then(parameter.Name);
            if (supplied.TryGetValue(parameter.Name, out var value))
                plan.Inputs.Add(parameter.Name, PlanInput(value, parameter, at));
            else if (parameter.IsRequired)
                ReportAbsent(parameter, at, ConfigurationCodes.MissingInput, "missing required setting.");
        }
        if (binding.Unresolved is not null && diagnostics.Count == start)
            Report(location, binding.Unresolved.Code, binding.Unresolved.Message);
        return plan;
    }

    private object? PlanInput(Value value, ParameterDescription parameter, ValidationLocation location)
    {
        if (value == Value.Null)
        {
            if (!parameter.IsNullable)
                ReportAbsent(parameter, location, ConfigurationCodes.InvalidValue, "null is not permitted.");
            return null;
        }
        if (parameter.Participation == ParameterParticipation.Setting)
            return DecodeSetting(value, parameter, location);
        if (!parameter.IsList)
            return PlanChild(value, parameter.ValueType, location);
        if (value is Value.Sequence list)
            return list.Items.Select((item, i) => PlanChild(item, parameter.ValueType, location.At(i))).ToArray();
        Report(location, ConfigurationCodes.InvalidValue, "expected a configuration list.");
        return null;
    }

    // Asking for a value does not help where no document can hold one, so that reason takes precedence.
    private void ReportAbsent(ParameterDescription parameter, ValidationLocation location, string code, string message)
    {
        var unavailable = parameter.Participation == ParameterParticipation.Setting ? settings.Unavailable(parameter.ValueType) : null;
        Report(location, unavailable?.Code ?? code, unavailable?.Message ?? message);
    }

    private object? DecodeSetting(Value value, ParameterDescription parameter, ValidationLocation location)
    {
        // A semantic choice selects a type argument, which binding consumes. The constructor does not receive it.
        if (parameter.Choices.Count > 0)
        {
            if (value is not Value.Text text || !parameter.Choices.Contains(text.Value))
                Report(location, ConfigurationCodes.InvalidValue, $"expected {string.Join(" or ", parameter.Choices)}.");
            return null;
        }
        // An open setting type is reported as an unresolved argument of its owner.
        return parameter.ValueType.ContainsGenericParameters ? null : settings.Decode(value, parameter.ValueType, location, diagnostics);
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
        var location = plan.Location;
        try
        {
            var node = (IConfigurationNode)constructor.Invoke(BindingFlags.DoNotWrapExceptions, null, arguments, null);
            foreach (var (name, value) in properties)
            {
                location = plan.Location.Then(name);
                node = node.WithParameterValue(name, value);
            }
            plan.Instance = node;
            return node;
        }
        catch (Exception error) when (IsRejection(ConfigurationDescription.Unwrap(error)))
        {
            var rejection = ConfigurationDescription.Unwrap(error);
            throw new InvalidOperationException($"{Summary}:{Environment.NewLine}  - {location}: {rejection.Message}", rejection);
        }
    }

    // Cancellation and exhausted resources say nothing about the document.
    internal static bool IsRejection(Exception error)
    {
        return error is not (OperationCanceledException or OutOfMemoryException or InsufficientExecutionStackException);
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

    private void Report(ValidationLocation location, string code, string message)
    {
        diagnostics.Add(new ValidationDiagnostic(code, location, message));
    }
}
