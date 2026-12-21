using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Objectives;
using HEAL.HeuristicLib.Operators.Selectors;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.Random;
using HEAL.HeuristicLib.SearchSpaces;

namespace HEAL.HeuristicLib.Operators;

/// <summary>
/// Selects with <see cref="Selector"/> on one objective of the problem, in that objective's direction, and returns the
/// selected candidates with their complete objective vectors.
/// </summary>
/// <remarks>
/// <para>
/// <see cref="Selector"/> runs on a single-objective view of the problem, so a selector that needs a single objective or
/// a total order, such as <see cref="ProportionalSelector{TCandidate}"/>, serves a problem with several objectives. The
/// view has the problem's search space as an <see cref="ISearchSpace{TCandidate}"/>, so <see cref="Selector"/> must not
/// be written for a specific search space or problem type.
/// </para>
/// <para>
/// <see cref="Selector"/> must return the members of the population it receives, as every selector of the library does.
/// A member it builds itself, even one equal to a member of the population, is rejected when it is selected.
/// </para>
/// <para>
/// Selecting each part of a population on another objective is the scheme of the vector evaluated genetic algorithm of
/// Schaffer (1985), Multiple Objective Optimization with Vector Evaluated Genetic Algorithms, Proceedings of an
/// International Conference on Genetic Algorithms and Their Applications.
/// </para>
/// </remarks>
public record ObjectiveProjectingSelector<TCandidate> : Operator<Selection, TCandidate>
{
    public ObjectiveProjectingSelector(IOperator<Selection, TCandidate> selector, int objective)
    {
        Selector = selector;
        Objective = objective;
    }

    /// <summary>Gets the selector that runs on the single-objective view of the problem.</summary>
    public IOperator<Selection, TCandidate> Selector { get; init; }

    /// <summary>Gets the zero-based index of the objective to select on, which the problem must have.</summary>
    /// <remarks>A negative index is rejected without a problem too.</remarks>
    public int Objective { get; init; }

    public static Parameter<ObjectiveProjectingSelector<TCandidate>, IOperator<Selection, TCandidate>> SelectorParameter { get; } =
        new(nameof(Selector), static selector => selector.Selector, static (selector, value) => selector with { Selector = value })
        {
            ChildExecution = static execution => new ExecutionSignature(typeof(ISearchSpace<TCandidate>), typeof(IProblem<TCandidate, ISearchSpace<TCandidate>>), execution.SearchState),
            ChildSearchSpace = static (_, searchSpace) => searchSpace is ISearchSpace<TCandidate> typed ? TypedSearchSpace.Of(typed) : null
        };

    public static Parameter<ObjectiveProjectingSelector<TCandidate>, int> ObjectiveParameter { get; } =
        new(nameof(Objective), static selector => selector.Objective, static (selector, value) => selector with { Objective = value });

    public static IReadOnlyList<IParameter> Parameters { get; } = [SelectorParameter, ObjectiveParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    protected override void Validate(ValidationContext context)
    {
        base.Validate(context);
        context.Require(Objective >= 0, ObjectiveParameter, "must not be negative");
        if (context.Problem is IProblem problem)
        {
            var objectives = problem.Objective.Directions.Length;
            context.Require(Objective < objectives, ObjectiveParameter, $"must be below the number of objectives of the problem, which is {objectives}");
        }
    }

    protected override IExecutor CreateExecutor<TRunSearchSpace, TRunProblem, TRunSearchState>(
        ResolutionScope<TCandidate, TRunSearchSpace, TRunProblem, TRunSearchState> scope)
    {
        var view = new SingleObjectiveView(scope.Problem, Objective);
        var selector = scope.For<TCandidate, ISearchSpace<TCandidate>, IProblem<TCandidate, ISearchSpace<TCandidate>>, TRunSearchState>(view).Resolve(Selector);
        return new Executor(selector, Objective);
    }

    private sealed class SingleObjectiveView(IProblem<TCandidate, ISearchSpace<TCandidate>> problem, int objective)
        : IProblem<TCandidate, ISearchSpace<TCandidate>>
    {
        public ObjectiveDirections Objective { get; } = SingleObjective.Create(problem.Objective.Directions[objective]);

        public ISearchSpace<TCandidate> SearchSpace => problem.SearchSpace;

        public IReadOnlyList<ObjectiveVector> Evaluate(IReadOnlyList<TCandidate> candidates, IRandomNumberGenerator random, CancellationToken cancellationToken = default)
        {
            return problem.Evaluate(candidates, random, cancellationToken)
                .Select(objectiveVector => new ObjectiveVector(objectiveVector[objective]))
                .ToArray();
        }
    }

    // Carries the population member it stands for, so a selected member leads back to it, also where two members are
    // equal and where the selector returns a copy.
    private sealed record ProjectedMember : EvaluatedCandidate<TCandidate>
    {
        public ProjectedMember(EvaluatedCandidate<TCandidate> original, int objective)
            : base(original.Candidate, new ObjectiveVector(original.ObjectiveVector[objective]))
        {
            Original = original;
        }

        public EvaluatedCandidate<TCandidate> Original { get; }
    }

    private sealed class Executor(ISelectionExecutor<TCandidate> selector, int objective)
        : SelectionExecutor<TCandidate>
    {
        public override IReadOnlyList<EvaluatedCandidate<TCandidate>> Select(IReadOnlyList<EvaluatedCandidate<TCandidate>> population, int count, IRandomNumberGenerator random)
        {
            var projected = population.Select(member => new ProjectedMember(member, objective)).ToArray();

            return selector.Select(projected, count, random)
                .Select(selected => selected is ProjectedMember member
                    ? member.Original
                    : throw new InvalidOperationException("The selector of an objective projecting selector must return the members of the population it receives, and returned one it built itself."))
                .ToArray();
        }
    }
}

public static class ObjectiveProjectingSelector
{
    public static ObjectiveProjectingSelector<TCandidate> Create<TCandidate>(IOperator<Selection, TCandidate> selector, int objective) => new(selector, objective);
}

public static class ObjectiveProjectingSelectorExtensions
{
    extension<TCandidate>(IOperator<Selection, TCandidate> selector)
    {
        /// <summary>Returns a selector that runs <paramref name="selector"/> on the objective at the zero-based index <paramref name="objective"/> of a problem.</summary>
        public ObjectiveProjectingSelector<TCandidate> OnObjective(int objective) => ObjectiveProjectingSelector.Create(selector, objective);
    }
}
