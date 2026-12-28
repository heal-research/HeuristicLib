using HEAL.HeuristicLib.Execution;

namespace HEAL.HeuristicLib.Configuration;

/// <summary>What is known about the execution at a slot. The search state is null until an algorithm determines it.</summary>
internal readonly record struct KnownExecution(Type SearchSpace, Type Problem, Type? SearchState)
{
    public static implicit operator KnownExecution(ExecutionSignature execution) => new(execution.SearchSpace, execution.Problem, execution.SearchState);

    public static implicit operator KnownExecution(ProblemSignature problem) => new(problem.SearchSpace, problem.Problem, null);

    /// <summary>Adds the search state that an algorithm of this type produces, unless the state is known or the type leaves it open.</summary>
    /// <remarks>
    /// A type that also has another role, such as an operator or a strategy, leaves it open, because in that role it runs
    /// under the state of the algorithm around it. A base class can be a role as well. A name is no role.
    /// </remarks>
    public KnownExecution WithStateOf(Type configuration)
    {
        if (SearchState is not null)
            return this;
        var roles = configuration.GetInterfaces().Where(contract => contract.IsAssignableTo(typeof(IConfigurationNode))
            && contract != typeof(IConfigurationNode) && contract != typeof(INamedConfiguration)).ToArray();
        if (!roles.Concat(Bases(configuration)).All(role => role.GetInterfaces().Append(role).Any(contract => IsOf(contract, typeof(IAlgorithm<>)))))
            return this;
        var states = roles.Where(role => IsOf(role, typeof(IAlgorithm<,>))).Select(role => role.GetGenericArguments()[1]).Distinct().ToArray();
        return states is [{ ContainsGenericParameters: false } state] ? this with { SearchState = state } : this;
    }

    private static IEnumerable<Type> Bases(Type configuration)
    {
        for (var current = configuration.BaseType; current is not null; current = current.BaseType)
        {
            if (current.IsAssignableTo(typeof(IConfigurationNode)))
                yield return current;
        }
    }

    private static bool IsOf(Type contract, Type definition) => contract.IsGenericType && contract.GetGenericTypeDefinition() == definition;
}
