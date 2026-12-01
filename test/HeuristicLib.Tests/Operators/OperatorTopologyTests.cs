using System.Reflection;
using HEAL.HeuristicLib.Operators.Mutators;

namespace HEAL.HeuristicLib.Tests.Operators;

public class OperatorTopologyTests
{
    /// <summary>
    /// Every operator role namespace. Adding a role means adding it here, which is what keeps the conformance
    /// checks below a complete matrix rather than a sample.
    /// </summary>
    public static TheoryData<string> RoleNamespaces =>
    [
        "HEAL.HeuristicLib.Operators.Creators",
        "HEAL.HeuristicLib.Operators.Crossovers",
        "HEAL.HeuristicLib.Operators.Evaluators",
        "HEAL.HeuristicLib.Operators.Interceptors",
        "HEAL.HeuristicLib.Operators.Mutators",
        "HEAL.HeuristicLib.Operators.Refiners",
        "HEAL.HeuristicLib.Operators.Replacers",
        "HEAL.HeuristicLib.Operators.Selectors",
        "HEAL.HeuristicLib.Operators.Terminators"
    ];

    /// <summary>
    /// The configuration contract names the operation and the candidate alone. The search space, problem and search
    /// state the run supplies arrive as method type arguments when the executor is created, so they are not part of
    /// the type an author stores in a field, passes as a parameter or reuses across problems.
    /// </summary>
    [Fact]
    public void OperatorConfigurationContract_OmitsRunTypes()
    {
        // Read generic parameter metadata because valid assignments alone cannot prove invariance.
        var typeParameters = typeof(IOperator<,>).GetGenericArguments();
        typeParameters.Length.ShouldBe(2);
        foreach (var parameter in typeParameters)
            Variance(parameter).ShouldBe(GenericParameterAttributes.None);
    }

    /// <summary>
    /// The executor role contract has a single generic parameter for the candidate or search state.
    /// </summary>
    [Theory]
    [InlineData(typeof(ICreationExecutor<>))]
    [InlineData(typeof(ICrossoverExecutor<>))]
    [InlineData(typeof(IRefinementExecutor<>))]
    [InlineData(typeof(IEvaluationExecutor<>))]
    [InlineData(typeof(IMutationExecutor<>))]
    [InlineData(typeof(IReplacementExecutor<>))]
    [InlineData(typeof(ISelectionExecutor<>))]
    [InlineData(typeof(IInterceptionExecutor<>))]
    [InlineData(typeof(ITerminationExecutor<>))]
    public void OperatorRoleContracts_OmitTheBoundContext(Type roleContract)
    {
        // Read the parameter names and arity from the compiled role declarations.
        var typeParameters = roleContract.GetGenericArguments();

        typeParameters.ShouldHaveSingleItem();
        typeParameters[0].Name.ShouldBeOneOf("TCandidate", "TSearchState");
    }

    /// <summary>
    /// <c>TSearchState</c> variance is structural rather than stylistic: a terminator only consumes the state, while
    /// an interceptor returns it and therefore cannot be contravariant in it.
    /// </summary>
    [Theory]
    [InlineData(typeof(IInterceptionExecutor<>), GenericParameterAttributes.None)]
    [InlineData(typeof(ITerminationExecutor<>), GenericParameterAttributes.Contravariant)]
    public void SearchStateAwareRoleContracts_DeclareExpectedSearchStateVariance(Type roleContract, GenericParameterAttributes expectedVariance)
    {
        var searchState = roleContract.GetGenericArguments()[0];

        Variance(searchState).ShouldBe(expectedVariance);
    }

    [Theory]
    [MemberData(nameof(RoleNamespaces))]
    public void OperatorConfigurations_RetainedChildOperatorsArePubliclyInspectable(string roleNamespace)
    {
        var hiddenChildProperties = OperatorTypesIn(roleNamespace)
            .Where(type => typeof(IOperator).IsAssignableFrom(type))
            .SelectMany(type => type.GetProperties(
                BindingFlags.Instance |
                BindingFlags.Public |
                BindingFlags.NonPublic |
                BindingFlags.DeclaredOnly))
            .Where(property => property.Name.StartsWith("Child", StringComparison.Ordinal))
            .Where(property => property.GetMethod is not { IsPublic: true })
            .Select(property => $"{property.DeclaringType}.{property.Name}")
            .ToArray();

        hiddenChildProperties.ShouldBeEmpty();
    }

    [Theory]
    [MemberData(nameof(RoleNamespaces))]
    public void OperatorExecutions_DoNotPubliclyExposeChildMachinery(string roleNamespace)
    {
        var publicChildProperties = OperatorTypesIn(roleNamespace)
            .Where(type => typeof(IOperatorExecutor).IsAssignableFrom(type))
            .SelectMany(type => type.GetProperties(BindingFlags.Instance | BindingFlags.Public))
            .Where(property => property.Name.StartsWith("Child", StringComparison.Ordinal))
            .Select(property => $"{property.DeclaringType}.{property.Name}")
            .ToArray();

        publicChildProperties.ShouldBeEmpty();
    }

    /// <summary>
    /// Configuration collections carry structural equality through their member type, so an operator configuration
    /// must not retain an ordered collection as <see cref="ImmutableArray{T}"/>, which compares by array reference.
    /// </summary>
    [Theory]
    [MemberData(nameof(RoleNamespaces))]
    public void OperatorConfigurations_RetainCollectionsAsValueArray(string roleNamespace)
    {
        var referenceEqualCollections = OperatorTypesIn(roleNamespace)
            .Where(type => typeof(IOperator).IsAssignableFrom(type))
            .SelectMany(type => type.GetProperties(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly))
            .Where(property => property.PropertyType.IsGenericType &&
                               property.PropertyType.GetGenericTypeDefinition() == typeof(ImmutableArray<>))
            .Select(property => $"{property.DeclaringType}.{property.Name}")
            .ToArray();

        referenceEqualCollections.ShouldBeEmpty();
    }

    // Metadata records declared variance for both invariant and contravariant parameters.
    private static GenericParameterAttributes Variance(Type typeParameter) =>
        typeParameter.GenericParameterAttributes & GenericParameterAttributes.VarianceMask;

    // Walk the compiled types and their properties so the checks also cover new and nonpublic operators.
    private static IEnumerable<Type> OperatorTypesIn(string roleNamespace) =>
        typeof(Mutator<,,>).Assembly
            .GetTypes()
            .Where(type => type.Namespace?.StartsWith(roleNamespace, StringComparison.Ordinal) == true);
}
