using System.Reflection;
using System.Text.Json.Serialization;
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
/// <param name="Description">The candidate, bound as far as the slot determines it.</param>
/// <param name="Compatibility">What can be established before constructing the candidate.</param>
/// <param name="Reason">Why the candidate is incompatible or what the answer still depends on. Null when it is compatible.</param>
[JsonConverter(typeof(ConfigurationMatchConverter))]
public sealed record ConfigurationMatch(ConfigurationDescription Description, ConfigurationCompatibility Compatibility, CompatibilityReason? Reason)
{
    internal static ConfigurationMatch For(ConfigurationDescription candidate, Type slot, ExecutionSignature? execution)
    {
        var matches = GenericBinding.Matches(candidate.ConfigurationType, slot, candidate.TypeArguments);
        if (matches.Count == 0)
            return Incompatible(candidate, ConfigurationCodes.IncompatibleType, slot.IsGenericParameter
                ? "The configuration does not satisfy the slot constraints."
                : "The configuration does not implement the slot contract.");
        // With several matches, the description keeps the arguments they agree on.
        var (arguments, _) = GenericBinding.Summarize(candidate.ConfigurationType, matches);

        var (type, _) = GenericBinding.Close(candidate.ConfigurationType, arguments);
        var (bound, _) = type is null ? default : ConfigurationDescription.Attempt(() => candidate.WithArguments(type, arguments));
        if (type is null || (bound is null && candidate.RejectsArguments(type)))
            return Incompatible(candidate, ConfigurationCodes.IncompatibleType, "The configuration does not accept the types inferred from the slot.");
        if (bound is null)
            return Incompatible(candidate, ConfigurationCodes.InvalidDeclaration, "The bound declaration cannot be described.");

        // Refining the slot cannot make a bound type support an execution that it rejects.
        var support = bound.IsBound ? DeclaredSupport(bound.ConfigurationType, execution) : null;
        if (support == false)
            return Incompatible(bound, ValidationCodes.UnsupportedExecution, "The declared search space, problem or search state rejects this execution.");
        // A configuration can fill an open slot in several ways, each binding that slot differently.
        if (matches.Count > 1)
            return Conditional(bound, ConfigurationCodes.AmbiguousBinding, "Multiple contracts match. Refine the slot to select one.");
        if (!bound.IsBound)
            return Conditional(bound, ConfigurationCodes.UnresolvedType, "Type arguments remain unresolved.");
        if (slot.ContainsGenericParameters)
            return Conditional(bound, ConfigurationCodes.UnresolvedSlot, "The slot type remains unresolved.");
        if (support is null)
            return execution is null
                ? Conditional(bound, ConfigurationCodes.ExecutionUnknown, "Execution requirements remain unchecked.")
                : Conditional(bound, ConfigurationCodes.InstanceRequired, "Execution support depends on the instance.");
        if (bound.Parameters.Values.Any(p => p.Participation == ParameterParticipation.Child && (p.IsRequired || !p.IsNullable)))
            return Conditional(bound, ConfigurationCodes.ChildrenRequired, "Execution support depends on the selected children.");
        return new(bound, ConfigurationCompatibility.Compatible, null);
    }

    private static ConfigurationMatch Incompatible(ConfigurationDescription description, string code, string message)
    {
        return new(description, ConfigurationCompatibility.Incompatible, new CompatibilityReason(code, message));
    }

    private static ConfigurationMatch Conditional(ConfigurationDescription description, string code, string message)
    {
        return new(description, ConfigurationCompatibility.Conditional, new CompatibilityReason(code, message));
    }

    // Only infer requirements when the actual interface implementation is a known authoring base.
    // In particular, a consumer can override Supports or implement it explicitly.
    private static bool? DeclaredSupport(Type type, ExecutionSignature? execution)
    {
        var (owner, definition) = Implementer(type, nameof(IConfigurationNode.Supports));
        if (definition == typeof(IConfigurationNode) || definition == typeof(Operator<,>))
            return true;
        if (execution is null || owner.Assembly != typeof(IConfigurationNode).Assembly)
            return null;

        // Only use the predicate declared alongside this implementation of Supports.
        // An inherited predicate would bypass a more specific override.
        var predicate = owner.GetTypeInfo().GetDeclaredMethod(nameof(Algorithm<,,>.SupportsExecution));
        return predicate?.CreateDelegate<Func<ExecutionSignature, bool>>()(execution.Value);
    }

    /// <summary>The execution that the owner passes on to a child slot, or null when only an instance knows it.</summary>
    internal static ExecutionSignature? ChildExecution(ConfigurationDescription owner, ParameterDescription slot, ExecutionSignature? execution)
    {
        if (execution is null || !owner.IsBound || slot.Parameter is null || slot.Parameter.HasOtherProblem)
            return null;
        var (_, definition) = Implementer(owner.ConfigurationType, nameof(IConfigurationNode.ChildExecution));
        // These implementations return the execution unchanged.
        return definition == typeof(IConfigurationNode) || definition == typeof(Operator<,>) || definition == typeof(Algorithm<,,>) ? execution : null;
    }

    // The type that implements a member of the node contract for a closed configuration type, and its generic definition.
    private static (Type Type, Type Definition) Implementer(Type type, string member)
    {
        var map = type.GetInterfaceMap(typeof(IConfigurationNode));
        var index = Array.FindIndex(map.InterfaceMethods, method => method.Name == member);
        var owner = map.TargetMethods[index].DeclaringType!;
        return (owner, owner.IsGenericType ? owner.GetGenericTypeDefinition() : owner);
    }
}

/// <summary>The one reason that decides a conditional or incompatible <see cref="ConfigurationMatch"/>.</summary>
/// <remarks>A candidate can fail several requirements. The reason names the first one that the query checks.</remarks>
/// <param name="Code">
/// A stable code for a client to act on. It is a code of <see cref="ConfigurationCodes"/>, such as
/// <see cref="ConfigurationCodes.ChildrenRequired"/>, or <see cref="ValidationCodes.UnsupportedExecution"/>.
/// </param>
/// <param name="Message">The reason in words, for the person who chooses a candidate.</param>
public sealed record CompatibilityReason(string Code, string Message);
