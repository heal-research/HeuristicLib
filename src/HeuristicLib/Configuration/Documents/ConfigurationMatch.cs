using System.Reflection;
using System.Text.Json.Serialization;
using HEAL.HeuristicLib.Algorithms;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.LocalSearch;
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
    internal static ConfigurationMatch For(ConfigurationDescription candidate, Type slot, KnownExecution? execution)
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
        var (support, needsInstance) = bound.IsBound ? DeclaredSupport(bound.ConfigurationType, execution) : default;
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
            return needsInstance
                ? Conditional(bound, ConfigurationCodes.InstanceRequired, "Execution support depends on the instance.")
                : Conditional(bound, ConfigurationCodes.ExecutionUnknown, "Execution requirements remain unchecked.");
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
    // Without an answer, either only the instance can tell or a part of the execution is unknown.
    private static (bool? Support, bool NeedsInstance) DeclaredSupport(Type type, KnownExecution? execution)
    {
        var (owner, definition) = Implementer(type, nameof(IConfigurationNode.Supports));
        if (definition == typeof(IConfigurationNode) || definition == typeof(Operator<,>))
            return (true, false);
        if (execution is not KnownExecution slot)
            return (null, false);
        if (owner.Assembly != typeof(IConfigurationNode).Assembly)
            return (null, true);

        // Only use the predicate declared alongside this implementation of Supports.
        // An inherited predicate would bypass a more specific override.
        var predicate = owner.GetTypeInfo().GetDeclaredMethod(nameof(Algorithm<,,>.SupportsExecution));
        if (predicate is null)
            return (null, true);
        var known = slot.WithStateOf(type);
        // The type's own search state always suits it, so a rejection is due to the search space or problem.
        var required = known.SearchState is null ? RequiredState(type) : null;
        var supported = predicate.CreateDelegate<Func<ExecutionSignature, bool>>()(
            new ExecutionSignature(known.SearchSpace, known.Problem, known.SearchState ?? required ?? typeof(ISearchState)));
        return (supported && required is not null ? null : supported, false);
    }

    // The search state that a library base is written for, or null for one that accepts any.
    private static Type? RequiredState(Type type)
    {
        for (var current = type; current is not null; current = current.BaseType)
        {
            var definition = current.IsGenericType ? current.GetGenericTypeDefinition() : null;
            if (definition == typeof(Operator<,,,,,>))
                return current.GetGenericArguments()[4] is var state && state == typeof(ISearchState) ? null : state;
            // An interceptor returns the state, so it fits only the exact one.
            if (definition == typeof(Interceptor<,,,>))
                return current.GetGenericArguments()[3];
            // An algorithm still lacks a known state when it implements the contract for several or has another role.
            if (definition == typeof(Algorithm<,,>) || definition == typeof(WrappingAlgorithm<,>))
                return current.GetGenericArguments()[^1];
        }
        return null;
    }

    /// <summary>The execution that the owner passes on to a child slot, or null when only an instance knows it.</summary>
    internal static KnownExecution? ChildExecution(ConfigurationDescription owner, ParameterDescription slot, KnownExecution? execution)
    {
        if (execution is not KnownExecution known || !owner.IsBound || slot.Parameter is null || slot.Parameter.HasOtherProblem)
            return null;
        // A reference does not say where its target runs.
        if (slot.Participation == ParameterParticipation.Reference)
            return null;
        var (_, definition) = Implementer(owner.ConfigurationType, nameof(IConfigurationNode.ChildExecution));
        // It replaces the search state only.
        if (definition == typeof(LocalSearchRefiner<,>))
            return known with { SearchState = owner.ConfigurationType.GetGenericArguments()[1] };
        // These implementations return the execution unchanged.
        return definition == typeof(IConfigurationNode) || definition == typeof(Operator<,>) || definition == typeof(Algorithm<,,>)
            ? known.WithStateOf(owner.ConfigurationType) : null;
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
