using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.Evolutionary;

/// <summary>Keeps the best offspring and discards the whole previous population.</summary>
/// <remarks>
/// Described as (μ, λ) selection by Schwefel (1981), Numerical Optimization of Computer Models, Wiley.
/// </remarks>
[Configuration("CommaSelectionReplacer")]
public sealed record CommaSelectionReplacer<TCandidate>
    : StatelessReplacer<TCandidate>
{
    protected override void Validate(ValidationContext context)
    {
        base.Validate(context);
        context.RequireTotalOrder();
    }

    public override IReadOnlyList<EvaluatedCandidate<TCandidate>> Replace(IReadOnlyList<EvaluatedCandidate<TCandidate>> previousPopulation, IReadOnlyList<EvaluatedCandidate<TCandidate>> offspringPopulation, ObjectiveDirections objective, int count, IRandomNumberGenerator random) =>
        CommaSelectionReplacer.Replace(offspringPopulation, objective, count);
}

public static class CommaSelectionReplacer
{
    public static CommaSelectionReplacer<TCandidate> For<TCandidate>(IProblem<TCandidate, ISearchSpace<TCandidate>> problem) => new();

    public static IReadOnlyList<EvaluatedCandidate<TCandidate>> Replace<TCandidate>(IReadOnlyList<EvaluatedCandidate<TCandidate>> offspringPopulation, ObjectiveDirections objective, int count)
    {
        return offspringPopulation
            .OrderBy(p => p.ObjectiveVector, objective.GetRequiredTotalOrder())
            .Take(count)
            .ToArray();
    }
}
