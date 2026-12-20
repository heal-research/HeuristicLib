using System.Reflection;
using HEAL.HeuristicLib.Algorithms;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.Configuration;

/// <summary>What can be established for a child slot before constructing a candidate.</summary>
public enum ConfigurationCompatibility
{
    Compatible,
    Conditional,
    Incompatible
}

/// <summary>A catalog entry with the bindings inferred for a slot and any remaining requirement or mismatch.</summary>
/// <remarks>Compatibility concerns the declared slot and execution. Check the actual graph after choosing settings and children.</remarks>
public sealed record ConfigurationMatch(ConfigurationDescription Description, ConfigurationCompatibility Compatibility, string? Reason)
{
    /// <summary>Returns the candidate identifier and decision without any CLR types.</summary>
    public PortableConfigurationMatch ToPortable() => new(Description.Id, Compatibility, Reason);

    internal static ConfigurationMatch For(ConfigurationDescription candidate, Type slot, ExecutionSignature? execution)
    {
        if (slot.IsGenericParameter)
        {
            foreach (var constraint in slot.GetGenericParameterConstraints())
                if (GenericBinding.InferSlot(candidate.ConfigurationType, constraint, out var multiple) == null && !multiple)
                    return new(candidate, ConfigurationCompatibility.Incompatible, "The configuration does not satisfy the slot constraints.");
            return new(candidate, ConfigurationCompatibility.Conditional, "The slot type remains unresolved.");
        }
        var arguments = GenericBinding.InferSlot(candidate.ConfigurationType, slot, out var ambiguous);
        if (ambiguous)
            return new(candidate, ConfigurationCompatibility.Conditional, "Multiple contracts match. Refine the slot to select one.");
        if (arguments == null)
            return new(candidate, ConfigurationCompatibility.Incompatible, "The configuration does not implement the slot contract.");

        ConfigurationDescription bound;
        try
        {
            bound = candidate.BindArguments(slot, arguments);
        }
        catch (InvalidOperationException error) when (error.InnerException is ArgumentException)
        {
            return new(candidate, ConfigurationCompatibility.Incompatible, "The inferred arguments violate a generic constraint.");
        }
        catch (Exception error) when (ConfigurationDescription.IsDeclarationError(error))
        {
            return new(candidate, ConfigurationCompatibility.Incompatible, "The bound declaration cannot be described.");
        }

        if (!bound.IsBound || slot.ContainsGenericParameters)
            return new(bound, ConfigurationCompatibility.Conditional, "Type arguments remain unresolved.");

        var support = DeclaredSupport(bound.ConfigurationType, execution);
        if (support == false)
            return new(bound, ConfigurationCompatibility.Incompatible, "The declared search space, problem or search state rejects this execution.");
        if (support == null)
            return new(bound, ConfigurationCompatibility.Conditional, execution == null
                ? "Execution requirements remain unchecked." : "Execution support depends on the instance.");
        if (bound.Parameters.Values.Any(p => p.Participation == ParameterParticipation.Child && (p.IsRequired || !p.IsNullable)))
            return new(bound, ConfigurationCompatibility.Conditional, "Execution support depends on the selected children.");
        return new(bound, ConfigurationCompatibility.Compatible, null);
    }

    // Only infer requirements when the actual interface implementation is a known authoring base.
    // In particular, a consumer can override Supports or implement it explicitly.
    private static bool? DeclaredSupport(Type type, ExecutionSignature? execution)
    {
        var map = type.GetInterfaceMap(typeof(IConfigurationNode));
        var index = Array.FindIndex(map.InterfaceMethods, method => method.Name == nameof(IConfigurationNode.Supports));
        var owner = map.TargetMethods[index].DeclaringType!;
        var definition = owner.IsGenericType ? owner.GetGenericTypeDefinition() : owner;
        if (definition == typeof(IConfigurationNode) || definition == typeof(Operator<,>))
            return true;
        if (execution is not { } run || owner.Assembly != typeof(IConfigurationNode).Assembly)
            return null;

        // Only use the predicate declared alongside this implementation of Supports.
        // An inherited predicate would bypass a more specific override.
        var predicate = owner.GetTypeInfo().GetDeclaredMethod(nameof(Algorithm<,,>.SupportsExecution));
        return predicate?.CreateDelegate<Func<ExecutionSignature, bool>>()(run);
    }
}

/// <summary>One on-demand decision. The identifier selects the corresponding catalog description.</summary>
public sealed record PortableConfigurationMatch(string Id, ConfigurationCompatibility Compatibility, string? Reason);
