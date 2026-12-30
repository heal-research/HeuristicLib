using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.Evolutionary;

/// <summary>Keeps the best candidates of the previous population and the offspring together.</summary>
/// <remarks>
/// Described as (μ + λ) selection by Schwefel (1981), Numerical Optimization of Computer Models, Wiley.
/// </remarks>
[Configuration("PlusSelectionReplacer")]
public sealed record PlusSelectionReplacer<TCandidate>
    : StatelessReplacer<TCandidate>
{
    protected override void Validate(ValidationContext context)
    {
        base.Validate(context);
        context.RequireTotalOrder();
    }

    public override IReadOnlyList<EvaluatedCandidate<TCandidate>> Replace(IReadOnlyList<EvaluatedCandidate<TCandidate>> previousPopulation, IReadOnlyList<EvaluatedCandidate<TCandidate>> offspringPopulation, ObjectiveDirections objective, int count, IRandomNumberGenerator random)
    {
        return PlusSelectionReplacer.Replace(previousPopulation, offspringPopulation, objective, count);
    }
}

public static class PlusSelectionReplacer
{
    public static PlusSelectionReplacer<TCandidate> For<TCandidate>(IProblem<TCandidate, ISearchSpace<TCandidate>> problem) => new();

    public static IReadOnlyList<EvaluatedCandidate<TCandidate>> Replace<TCandidate>(
        IReadOnlyList<EvaluatedCandidate<TCandidate>> previousPopulation,
        IReadOnlyList<EvaluatedCandidate<TCandidate>> offspringPopulation,
        ObjectiveDirections objective,
        int count)
    {
        return previousPopulation
               .Concat(offspringPopulation)
               .OrderBy(p => p.ObjectiveVector, objective.GetRequiredTotalOrder())
               .Take(count)
               .ToArray();
    }
}
