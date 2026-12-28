using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.Evolutionary;

/// <summary>
/// Keeps every candidate of the previous population and the offspring that no other one dominates, so the population is
/// an archive that grows and shrinks.
/// </summary>
/// <remarks>
/// It ignores the requested count. Of several candidates with equal objective vectors, only the newest stays, so a search
/// can move on among equally good candidates. With a single objective, one candidate remains.
/// <para>
/// The archive can grow without a limit, for example with real-valued objectives. With three or more objectives, the time
/// of a replacement grows with the square of the number of candidates.
/// </para>
/// <para>
/// Described as the population update of the global simple evolutionary multi-objective optimizer (G-SEMO) by Horoba and
/// Neumann (2008), Benefits and Drawbacks for the Use of Epsilon-Dominance in Evolutionary Multi-Objective Optimization,
/// Proceedings of the 10th Annual Conference on Genetic and Evolutionary Computation. <see cref="NSGA2{TCandidate}"/> is
/// that algorithm with this replacer, a population size of one, a <see cref="RandomSelector{TCandidate}"/>, a
/// <see cref="SelectFirstParentCrossover{TCandidate}"/> and a mutation rate of one.
/// </para>
/// </remarks>
[Configuration("NondominatedReplacer")]
public sealed record NondominatedReplacer<TCandidate>
    : StatelessReplacer<TCandidate>
{
    public override IReadOnlyList<EvaluatedCandidate<TCandidate>> Replace(
        IReadOnlyList<EvaluatedCandidate<TCandidate>> previousPopulation, IReadOnlyList<EvaluatedCandidate<TCandidate>> offspringPopulation,
        ObjectiveDirections objective, int count, IRandomNumberGenerator random) =>
        NondominatedReplacer.Replace(previousPopulation, offspringPopulation, objective);
}

public static class NondominatedReplacer
{
    public static NondominatedReplacer<TCandidate> For<TCandidate>(IProblem<TCandidate, ISearchSpace<TCandidate>> problem) => new();

    public static IReadOnlyList<EvaluatedCandidate<TCandidate>> Replace<TCandidate>(
        IReadOnlyList<EvaluatedCandidate<TCandidate>> previousPopulation,
        IReadOnlyList<EvaluatedCandidate<TCandidate>> offspringPopulation,
        ObjectiveDirections objective)
    {
        // After sorting, only an earlier candidate can dominate or equal a later one. With up to two objectives, no earlier
        // one is better in the last objective than the last one kept, so a comparison with that one is enough.
        var newestFirst = previousPopulation.Concat(offspringPopulation).Reverse()
            .OrderBy(static candidate => candidate.ObjectiveVector, new LexicographicComparer(objective.Directions));
        var front = new List<EvaluatedCandidate<TCandidate>>();
        foreach (var candidate in newestFirst)
        {
            var rivals = objective.Directions.Length <= 2 ? front.TakeLast(1) : front;
            if (rivals.All(rival => rival.ObjectiveVector.IsIncomparableTo(candidate.ObjectiveVector, objective)))
                front.Add(candidate);
        }

        return front;
    }
}
