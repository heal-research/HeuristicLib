using HEAL.HeuristicLib.Algorithms;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Objectives;
using HEAL.HeuristicLib.Operators.Terminators;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.Random;
using HEAL.HeuristicLib.SearchSpaces;

namespace HEAL.HeuristicLib.Operators;

/// <summary>
/// Stops once a single candidate is at least as good as the target in every objective.
/// </summary>
/// <remarks>
/// To stop once any objective reaches its value, combine one terminator per objective in an
/// <see cref="AnyTerminator{TCandidate}"/>, for example with <c>Or</c>. In each target, the worst value of the direction
/// leaves an objective out: positive infinity when minimizing and negative infinity when maximizing. A candidate whose
/// value there is <see cref="double.NaN"/> still misses the target.
/// </remarks>
public sealed record TargetTerminator<TCandidate>
    : StatelessTerminator<TCandidate, ISearchSpace<TCandidate>, IProblem<TCandidate, ISearchSpace<TCandidate>>, IPopulationState<TCandidate>>
{
    public ObjectiveVector Target { get; init; }

    public static Parameter<TargetTerminator<TCandidate>, ObjectiveVector> TargetParameter { get; } =
        new(nameof(Target), static terminator => terminator.Target, static (terminator, value) => terminator with { Target = value });

    public static IReadOnlyList<IParameter> Parameters { get; } = [TargetParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    protected override void Validate(ValidationContext context)
    {
        base.Validate(context);
        context.RequireOneValuePerObjective(Target, TargetParameter);
    }

    public TargetTerminator(ObjectiveVector target)
    {
        Target = target;
    }

    public override bool IsTerminalState(IPopulationState<TCandidate> state, IRandomNumberGenerator random, ISearchSpace<TCandidate> searchSpace, IProblem<TCandidate, ISearchSpace<TCandidate>> problem) =>
        TargetTerminator.IsTerminalState(state, problem, Target);
}

public static class TargetTerminator
{
    public static TargetTerminator<TCandidate> For<TCandidate>(IProblem<TCandidate, ISearchSpace<TCandidate>> problem, ObjectiveVector target) => new(target);

    public static bool IsTerminalState<TCandidate>(IPopulationState<TCandidate> state, IProblem<TCandidate, ISearchSpace<TCandidate>> problem, ObjectiveVector target)
    {
        return state.Population.EvaluatedCandidates.Any(x => x.ObjectiveVector.CompareTo(target, problem.Objective) is DominanceRelation.Dominates or DominanceRelation.Equal);
    }
}
