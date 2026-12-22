using System.Reflection;
using HEAL.HeuristicLib.Execution;
using Value = HEAL.HeuristicLib.Configuration.ConfigurationValue;

namespace HEAL.HeuristicLib.Configuration;

/// <summary>Checks one document for a root slot and constructs it from the plan that the check leaves.</summary>
/// <remarks>
/// Construction creates one instance for a referenced definition. Paths start at <c>root</c>. Findings inside a referenced
/// definition use <c>definitions[id]</c>. The references of the document must all resolve without a cycle, and its depth
/// must be within the limit. Use one reader per check or construction.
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

    private readonly ConfigurationBinder binder = new(types, document, settings);
    private readonly List<ValidationDiagnostic> diagnostics = [];
    private readonly Dictionary<string, Plan?> named = new(StringComparer.Ordinal);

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
        binder.ResolveReferences(slot);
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
        var type = binder.ReferencedType(id);
        var actual = type ?? types.GetValueOrDefault(definition.Type);
        if (actual is not null && !GenericBinding.Fits(actual, slot))
            Report(path, $"'{id}' does not fit {ExecutionSignature.Name(slot)}.");
        if (named.TryGetValue(id, out var plan))
            return plan;

        var at = $"definitions[{id}]";
        var alternatives = binder.ConflictingTypes(id);
        if (alternatives.Count > 0)
            Report(at, $"Its uses require different types: {string.Join(", ", alternatives.Select(ExecutionSignature.Name))}.");
        plan = PlanDefinition(definition, type ?? typeof(IConfigurationNode), at, start);
        named.Add(id, plan);
        return plan;
    }

    // Findings since the start make an unresolved argument a consequence, so it is reported only without them.
    private Plan? PlanDefinition(ConfigurationDefinition definition, Type slot, string path, int start)
    {
        var binding = binder.Bind(definition, slot);
        if (binding.Error is not null)
            Report(path, binding.Error);
        var description = binding.Description;
        if (description is null)
            return null;

        var supplied = definition.Parameters;
        // A map enumerates in an order that differs between processes. The order of findings must not.
        foreach (var name in supplied.Select(pair => pair.Key).Where(name => !description.Parameters.ContainsKey(name)).Order(StringComparer.Ordinal))
        {
            // A key that no parameter can have, such as one with a dot, would read as a path to another setting.
            if (ParameterNames.IsValid(name))
                Report($"{path}.{name}", $"unknown setting on '{definition.Type}'.");
            else
                Report(path, $"unknown setting '{name}' on '{definition.Type}'.");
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
        var path = plan.Path;
        try
        {
            var node = (IConfigurationNode)constructor.Invoke(BindingFlags.DoNotWrapExceptions, null, arguments, null);
            foreach (var (name, value) in properties)
            {
                path = $"{plan.Path}.{name}";
                node = node.WithParameterValue(name, value);
            }
            plan.Instance = node;
            return node;
        }
        catch (Exception error) when (IsRejection(ConfigurationDescription.Unwrap(error)))
        {
            throw ValidationReport.Failure(Summary, [new ValidationDiagnostic(path, ConfigurationDescription.Unwrap(error).Message)]);
        }
    }

    // Cancellation and exhausted resources say nothing about the document.
    private static bool IsRejection(Exception error)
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

    private void Report(string path, string message) => diagnostics.Add(new ValidationDiagnostic(path, message));
}
