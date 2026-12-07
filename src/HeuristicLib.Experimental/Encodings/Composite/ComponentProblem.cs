using HEAL.HeuristicLib.Objectives;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.Random;
using HEAL.HeuristicLib.SearchSpaces;

namespace HEAL.HeuristicLib.Encodings.Composite;

/// <summary>
/// A problem over one component of the candidates of a composite problem. Operators on that component bind to it, so
/// they see the component's search space, the composite problem's objective and, through <see cref="CompositeProblem"/>,
/// the composite problem's data.
/// </summary>
/// <remarks>
/// A component has no quality of its own: the composite problem evaluates composite candidates. A component problem
/// therefore evaluates only <see cref="InContext"/>, where a composite candidate fixes the collaborators, the other
/// components, and each evaluated component replaces its own component in that candidate.
/// <para>
/// Its search space is the component's search space. That is exact when the composite search space is the product of its
/// component spaces. When constraints relate the components, a value of the component's search space can make the
/// candidate in context leave the composite search space, and the composite problem then evaluates that candidate.
/// </para>
/// <para>Create one with <c>problem.Component(component)</c>, which infers the type arguments.</para>
/// </remarks>
public sealed class ComponentProblem<TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace> : IProblem<TComponent, TComponentSearchSpace>
    where TCompositeSearchSpace : class, ISearchSpace<TCompositeCandidate>
    where TComponentSearchSpace : class, ISearchSpace<TComponent>
{
    public ComponentProblem(IProblem<TCompositeCandidate, TCompositeSearchSpace> compositeProblem, ICandidateComponent<TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace> component)
        : this(compositeProblem, component, hasContext: false, context: default!) { }

    private ComponentProblem(IProblem<TCompositeCandidate, TCompositeSearchSpace> compositeProblem, ICandidateComponent<TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace> component, bool hasContext, TCompositeCandidate context)
    {
        CompositeProblem = compositeProblem;
        Component = component;
        SearchSpace = component.SearchSpace(compositeProblem.SearchSpace);
        HasContext = hasContext;
        Context = context;
    }

    public IProblem<TCompositeCandidate, TCompositeSearchSpace> CompositeProblem { get; }

    public ICandidateComponent<TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace> Component { get; }

    public TComponentSearchSpace SearchSpace { get; }

    public ObjectiveDirections Objective => CompositeProblem.Objective;

    /// <summary>Whether a composite candidate fixes the collaborators, so that this problem can evaluate.</summary>
    public bool HasContext { get; }

    /// <summary>The composite candidate that fixes the collaborators during evaluation, when <see cref="HasContext"/>.</summary>
    public TCompositeCandidate Context { get; }

    /// <summary>Returns this component problem with the collaborators fixed by <paramref name="context"/>, so that it evaluates.</summary>
    public ComponentProblem<TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace> InContext(TCompositeCandidate context) => new(CompositeProblem, Component, hasContext: true, context);

    /// <exception cref="InvalidOperationException">No context fixes the collaborators.</exception>
    public IReadOnlyList<ObjectiveVector> Evaluate(IReadOnlyList<TComponent> candidates, IRandomNumberGenerator random)
    {
        if (!HasContext)
        {
            throw new InvalidOperationException(
                $"The component {Component.Name} has no quality of its own. Evaluate it {nameof(InContext)} a composite candidate that fixes its collaborators.");
        }

        return CompositeProblem.Evaluate([.. candidates.Select(candidate => Component.With(Context, candidate))], random);
    }
}

public static class ComponentProblemExtensions
{
    extension<TCompositeCandidate, TCompositeSearchSpace>(IProblem<TCompositeCandidate, TCompositeSearchSpace> problem)
        where TCompositeSearchSpace : class, ISearchSpace<TCompositeCandidate>
    {
        /// <summary>Returns the problem over <paramref name="component"/> of this problem's candidates.</summary>
        public ComponentProblem<TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace> Component<TComponent, TComponentSearchSpace>(
            ICandidateComponent<TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace> component)
            where TComponentSearchSpace : class, ISearchSpace<TComponent>
        {
            return new(problem, component);
        }
    }
}
