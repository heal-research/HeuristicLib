using HEAL.HeuristicLib.Algorithms;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.SearchSpaces;

namespace HEAL.HeuristicLib.Encodings.Composite;

/// <summary>What every operator on a component shares: its child's execution, search space and binding.</summary>
/// <remarks>
/// An operator on a component declares no invariant contract of its own. Validation checks the operator it lifts
/// against the component's search space instead, which is exact for nested and virtual components alike.
/// </remarks>
public static class ComponentExecution
{
    /// <summary>
    /// The execution an operator on the component runs under: the component's search space and component problem, with
    /// the run's search state.
    /// </summary>
    public static ExecutionSignature ChildExecution<TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace>(ExecutionSignature execution)
        where TCompositeSearchSpace : class, ISearchSpace<TCompositeCandidate>
        where TComponentSearchSpace : class, ISearchSpace<TComponent>
    {
        return new(typeof(TComponentSearchSpace), typeof(ComponentProblem<TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace>), execution.SearchState);
    }

    /// <summary>A scope that binds operators on the component to the component problem of the scope's problem.</summary>
    public static ResolutionScope<TComponent, TComponentSearchSpace, ComponentProblem<TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace>, TSearchState> Scope<TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace, TSearchState>(
        ResolutionScope<TCompositeCandidate, TCompositeSearchSpace, IProblem<TCompositeCandidate, TCompositeSearchSpace>, TSearchState> scope,
        ICandidateComponent<TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace> component)
        where TCompositeSearchSpace : class, ISearchSpace<TCompositeCandidate>
        where TComponentSearchSpace : class, ISearchSpace<TComponent>
        where TSearchState : class, ISearchState
    {
        return scope.For<TComponent, TComponentSearchSpace, ComponentProblem<TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace>, TSearchState>(new ComponentProblem<TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace>(scope.Problem, component));
    }

    /// <summary>
    /// The search space an operator on the component runs over: the component's search space within
    /// <paramref name="searchSpace"/>, or <see langword="null"/> when that is no search space of the composite.
    /// </summary>
    public static TypedSearchSpace? ChildSearchSpace<TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace>(ICandidateComponent<TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace> component, ISearchSpace searchSpace)
        where TCompositeSearchSpace : class, ISearchSpace<TCompositeCandidate>
        where TComponentSearchSpace : class, ISearchSpace<TComponent>
    {
        return searchSpace is TCompositeSearchSpace compositeSearchSpace ? TypedSearchSpace.Of(component.SearchSpace(compositeSearchSpace)) : null;
    }

    /// <summary>
    /// Reports <paramref name="parameter"/> unless the operators of a composite operator cover each component of the
    /// search space exactly once and no other component. While the search space is not known, it reports only a component
    /// with several operators.
    /// </summary>
    /// <param name="context">The validation of the composite operator.</param>
    /// <param name="components">The component of each operator of the composite operator.</param>
    /// <param name="parameter">The declared parameter that holds the operators.</param>
    /// <param name="operatorRole">The role of the operators, such as <c>mutator</c>, for the message.</param>
    internal static void RequireOneOperatorPerComponent<TCompositeCandidate>(ValidationContext context, IReadOnlyList<ICandidateComponent> components, IParameter parameter, string operatorRole)
    {
        var repeated = components.GroupBy(component => component).Where(group => group.Count() > 1).Select(group => group.Key).ToList();
        context.Require(repeated.Count == 0, parameter, $"must hold only one {operatorRole} per component, but holds several for {Names(repeated)}");
        if (context.SearchSpace is not ICompositeSearchSpace<TCompositeCandidate> searchSpace)
            return;

        var missing = searchSpace.Components.Except(components).ToList();
        var unknown = components.Except(searchSpace.Components).ToList();
        context.Require(missing.Count == 0, parameter, $"must hold a {operatorRole} for every component of the search space, but holds none for {Names(missing)}");
        context.Require(unknown.Count == 0, parameter, $"must hold a {operatorRole} only for components the search space lists, but holds one for {Names(unknown)}");
    }

    /// <summary>
    /// Throws when the operator of <paramref name="component"/> returned another number of results than it received
    /// inputs, which would otherwise drop or misplace candidates.
    /// </summary>
    internal static void ThrowIfCountDiffers(int resultCount, int inputCount, ICandidateComponent component, string operatorRole)
    {
        if (resultCount != inputCount)
        {
            throw new InvalidOperationException($"The {operatorRole} of the component {component.Name} returned {resultCount} results for {inputCount} candidates.");
        }
    }

    private static string Names(IEnumerable<ICandidateComponent> components)
    {
        return string.Join(", ", components.Select(component => component.Name));
    }
}
