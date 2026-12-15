using HEAL.HeuristicLib.Algorithms;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.SearchSpaces;

namespace HEAL.HeuristicLib.Encodings.Composite;

/// <summary>What every operator on a component shares: its child's execution, search space and binding.</summary>
/// <remarks>
/// Validation checks an operator on a component against the component's search space, which is exact for nested and
/// virtual components alike.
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
    /// Reports <paramref name="parameter"/> when several slots hold one component and, if
    /// <paramref name="everyComponentNeedsASlot"/>, unless the slots hold exactly the components the search space lists.
    /// A search space that lists no components cannot show that, so it is reported as well. While the search space is not
    /// known, only a component with several slots is reported.
    /// </summary>
    /// <param name="context">The validation of the composite operator.</param>
    /// <param name="slots">The slots of the composite operator.</param>
    /// <param name="parameter">The declared parameter that holds the slots.</param>
    /// <param name="operatorRole">The role of the operators, such as <c>mutator</c>, for the message.</param>
    /// <param name="everyComponentNeedsASlot">Whether nothing else supplies a component without a slot.</param>
    internal static void ValidateSlots<TOperation, TCompositeCandidate, TCompositeSearchSpace>(
        ValidationContext context,
        ValueArray<ComponentSlot<TOperation, TCompositeCandidate, TCompositeSearchSpace>> slots,
        IParameter parameter,
        string operatorRole,
        bool everyComponentNeedsASlot)
        where TOperation : IOperation<TOperation>
        where TCompositeSearchSpace : class, ISearchSpace<TCompositeCandidate>
    {
        var components = slots.Select(slot => slot.Component).ToList();
        var repeated = components.GroupBy(component => component).Where(group => group.Count() > 1).Select(group => group.Key).ToList();
        context.Require(repeated.Count == 0, parameter, $"must hold only one {operatorRole} per component, but holds several for {Names(repeated)}");
        if (!everyComponentNeedsASlot)
            return;

        if (context.SearchSpace is not ICompositeSearchSpace<TCompositeCandidate> searchSpace)
        {
            context.Require(context.SearchSpace is not TCompositeSearchSpace, parameter, $"must be combined with Others, because the search space does not list the components that need a {operatorRole}");
            return;
        }

        var missing = searchSpace.Components.Except(components).ToList();
        var unknown = components.Except(searchSpace.Components).ToList();
        context.Require(missing.Count == 0, parameter, $"must hold a {operatorRole} for every component of the search space, but holds none for {Names(missing)}");
        context.Require(unknown.Count == 0, parameter, $"must hold a {operatorRole} only for components the search space lists, but holds one for {Names(unknown)}");
    }

    /// <summary>
    /// Throws when an operator inside a composite operator returned another number of results than it received inputs,
    /// which would otherwise drop or misplace candidates.
    /// </summary>
    internal static void ThrowIfCountDiffers(int resultCount, int inputCount, string operatorDescription)
    {
        if (resultCount != inputCount)
        {
            throw new InvalidOperationException($"The {operatorDescription} returned {resultCount} results for {inputCount} candidates.");
        }
    }

    private static string Names<TCompositeCandidate>(IEnumerable<ICandidateComponent<TCompositeCandidate>> components)
    {
        return string.Join(", ", components.Select(component => component.Name));
    }
}
