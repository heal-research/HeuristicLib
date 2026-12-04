using HEAL.HeuristicLib.Objectives;
using HEAL.HeuristicLib.Operators.Replacers;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.Random;
using HEAL.HeuristicLib.SearchSpaces;

namespace HEAL.HeuristicLib.Operators;

/// <remarks>
/// Described as (μ + λ) selection by Schwefel (1981), Numerical Optimization of Computer Models, Wiley.
/// </remarks>
public sealed record PlusSelectionReplacer<TCandidate>
    : StatelessReplacer<TCandidate>
{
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
        var combinedPopulation = new EvaluatedCandidate<TCandidate>[previousPopulation.Count + offspringPopulation.Count];
        for (var i = 0; i < previousPopulation.Count; i++)
        {
            combinedPopulation[i] = previousPopulation[i];
        }

        for (var i = 0; i < offspringPopulation.Count; i++)
        {
            combinedPopulation[previousPopulation.Count + i] = offspringPopulation[i];
        }

        return StableOrder.Take(combinedPopulation, static candidate => candidate.ObjectiveVector, objective.TotalOrderComparer, count);
    }
}
