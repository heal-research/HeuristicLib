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
    public override IReadOnlyList<EvaluatedCandidate<TCandidate>> Select(IReadOnlyList<EvaluatedCandidate<TCandidate>> population, ObjectiveDirections objective, int count, IRandomNumberGenerator random) =>
        WorstSelector.Select(population, objective, count);
}

public static class WorstSelector
{
    public static WorstSelector<TCandidate> For<TCandidate>(IProblem<TCandidate, ISearchSpace<TCandidate>> problem) => new();

    public static IReadOnlyList<int> Select(IReadOnlyList<ObjectiveVector> population, ObjectiveDirections objective, int count = 1)
    {
        return StableOrder.TakeIndices(population, static objectiveVector => objectiveVector, objective.TotalOrderComparer, count, descending: true);
    }

    public static IReadOnlyList<EvaluatedCandidate<TCandidate>> Select<TCandidate>(IReadOnlyList<EvaluatedCandidate<TCandidate>> population, ObjectiveDirections objective, int count)
    {
        return StableOrder.Take(population, static candidate => candidate.ObjectiveVector, objective.TotalOrderComparer, count, descending: true);
    }
}
