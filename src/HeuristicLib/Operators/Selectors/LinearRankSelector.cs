using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Objectives;
using HEAL.HeuristicLib.Operators.Selectors;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.Random;
using HEAL.HeuristicLib.SearchSpaces;

namespace HEAL.HeuristicLib.Operators;

/// <remarks>
/// Described as linear ranking by Baker (1985), Adaptive Selection Methods for Genetic Algorithms, Proceedings of the
/// First International Conference on Genetic Algorithms and Their Applications.
/// </remarks>
public record LinearRankSelector<TCandidate>
    : StatelessSelector<TCandidate>
{
    protected override void Validate(ValidationContext context)
    {
        base.Validate(context);
        context.RequireTotalOrder();
    }

    public override IReadOnlyList<EvaluatedCandidate<TCandidate>> Select(IReadOnlyList<EvaluatedCandidate<TCandidate>> population, ObjectiveDirections objective, int count, IRandomNumberGenerator random) =>
        LinearRankSelector.Select(population, objective, count, random);
}

public static class LinearRankSelector
{
    public static LinearRankSelector<TCandidate> For<TCandidate>(IProblem<TCandidate, ISearchSpace<TCandidate>> problem) => new();

    public static IReadOnlyList<EvaluatedCandidate<TCandidate>> Select<TCandidate>(IReadOnlyList<EvaluatedCandidate<TCandidate>> population, ObjectiveDirections objective, int count, IRandomNumberGenerator random)
    {
        var list = population.OrderByDescending(x => x.ObjectiveVector, objective.GetRequiredTotalOrder()).ToList();

        int lotSum = list.Count * (list.Count + 1) / 2;
        var selected = new EvaluatedCandidate<TCandidate>[count];
        for (int i = 0; i < count; i++)
        {
            int selectedLot = random.NextInt(lotSum);
            // The candidate at zero-based index k holds the k + 1 lots starting at k(k + 1) / 2.
            var index = (int)((Math.Sqrt(1 + 8 * selectedLot) - 1) / 2.0);
            selected[i] = list[index];
        }

        return selected;
    }
}
