using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.Evolutionary;

/// <summary>
/// Keeps the best Pareto fronts of the previous population and the offspring together, and the least crowded candidates
/// of the last front that fits only partly.
/// </summary>
/// <remarks>
/// Described as the elitist replacement of NSGA-II, by nondominated sorting and crowding distance, by Deb, Pratap,
/// Agarwal and Meyarivan (2002), A Fast and Elitist Multiobjective Genetic Algorithm: NSGA-II, IEEE Transactions on
/// Evolutionary Computation 6(2).
/// </remarks>
[Configuration("ParetoCrowdingReplacer")]
public sealed record ParetoCrowdingReplacer<TCandidate>
    : StatelessReplacer<TCandidate>
{
    /// <summary>
    /// Whether a candidate dominates later ones with the same objective vector, which keeps duplicates from filling the
    /// best front.
    /// </summary>
    public bool DominateOnEqualities { get; init; }

    public static Parameter<ParetoCrowdingReplacer<TCandidate>, bool> DominateOnEqualitiesParameter { get; } =
        new(nameof(DominateOnEqualities), static replacer => replacer.DominateOnEqualities, static (replacer, value) => replacer with { DominateOnEqualities = value });

    public static IReadOnlyList<IParameter> Parameters { get; } = [DominateOnEqualitiesParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    public ParetoCrowdingReplacer(bool dominateOnEqualities)
    {
        DominateOnEqualities = dominateOnEqualities;
    }

    public override IReadOnlyList<EvaluatedCandidate<TCandidate>> Replace(IReadOnlyList<EvaluatedCandidate<TCandidate>> previousPopulation, IReadOnlyList<EvaluatedCandidate<TCandidate>> offspringPopulation, ObjectiveDirections objective, int count, IRandomNumberGenerator random) =>
        ParetoCrowdingReplacer.Replace(previousPopulation, offspringPopulation, objective, count, DominateOnEqualities);
}

public static class ParetoCrowdingReplacer
{
    public static ParetoCrowdingReplacer<TCandidate> For<TCandidate>(IProblem<TCandidate, ISearchSpace<TCandidate>> problem, bool dominateOnEqualities) => new(dominateOnEqualities);

    public static IReadOnlyList<EvaluatedCandidate<TCandidate>> Replace<TCandidate>(
        IReadOnlyList<EvaluatedCandidate<TCandidate>> previousPopulation,
        IReadOnlyList<EvaluatedCandidate<TCandidate>> offspringPopulation,
        ObjectiveDirections objective,
        int count,
        bool dominateOnEqualities)
    {
        var all = previousPopulation.Concat(offspringPopulation).ToArray();
        var fronts = DominationCalculator.CalculateAllParetoFronts(all, objective, out _, dominateOnEqualities);

        var l = new List<EvaluatedCandidate<TCandidate>>(Math.Clamp(count, 0, all.Length));
        var size = count;
        foreach (var front in fronts)
        {
            if (front.Count < size)
            {
                l.AddRange(front);
                size -= front.Count;

                continue;
            }

            // The least crowded candidates of the last front fill the remaining places; equal distances keep front order.
            var dist = CrowdingDistance.CalculateCrowdingDistances(front.Select(x => x.ObjectiveVector).ToList());
            l.AddRange(Enumerable.Range(0, front.Count).OrderByDescending(index => dist[index]).Take(size).Select(index => front[index]));

            break;
        }

        return l;
    }
}
