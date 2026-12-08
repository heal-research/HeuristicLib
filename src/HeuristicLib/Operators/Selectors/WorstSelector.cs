using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Objectives;
using HEAL.HeuristicLib.Operators.Selectors;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.Random;
using HEAL.HeuristicLib.SearchSpaces;

namespace HEAL.HeuristicLib.Operators;

/// <summary>
/// Selects the worst candidates in the objective's total order, each at most once.
/// </summary>
/// <remarks>
/// A count above the population size returns the whole population, ordered from the worst.
/// </remarks>
public record WorstSelector<TCandidate>
    : StatelessSelector<TCandidate>
{
    protected override void Validate(ValidationContext context)
    {
        base.Validate(context);
        context.RequireTotalOrder();
    }

    public override IReadOnlyList<EvaluatedCandidate<TCandidate>> Select(IReadOnlyList<EvaluatedCandidate<TCandidate>> population, ObjectiveDirections objective, int count, IRandomNumberGenerator random) =>
        WorstSelector.Select(population, objective, count);
}

public static class WorstSelector
{
    public static WorstSelector<TCandidate> For<TCandidate>(IProblem<TCandidate, ISearchSpace<TCandidate>> problem) => new();

    public static IReadOnlyList<int> Select(IReadOnlyList<ObjectiveVector> population, ObjectiveDirections objective, int count = 1)
    {
        return Enumerable.Range(0, population.Count).OrderByDescending(index => population[index], objective.GetRequiredTotalOrder()).Take(count).ToList();
    }

    public static IReadOnlyList<EvaluatedCandidate<TCandidate>> Select<TCandidate>(IReadOnlyList<EvaluatedCandidate<TCandidate>> population, ObjectiveDirections objective, int count)
    {
        return population.OrderByDescending(x => x.ObjectiveVector, objective.GetRequiredTotalOrder()).Take(count).ToList();
    }
}
