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
        var previousCount = previousPopulation.Count;
        var offspringCount = offspringPopulation.Count;
        var total = previousCount + offspringCount;
        var all = new EvaluatedCandidate<TCandidate>[total];
        for (var i = 0; i < previousCount; i++)
            all[i] = previousPopulation[i];
        for (var i = 0; i < offspringCount; i++)
            all[previousCount + i] = offspringPopulation[i];

        var targetCount = Math.Clamp(count, 0, total);
        var fronts = DominationCalculator.CalculateFrontIndices(all, objective, out _, dominateOnEqualities, targetCount);

        var result = new EvaluatedCandidate<TCandidate>[targetCount];
        var written = 0;
        var remaining = targetCount;
        for (var f = 0; f < fronts.Count && remaining > 0; f++)
        {
            var front = fronts[f];
            if (front.Count < remaining)
            {
                for (var i = 0; i < front.Count; i++)
                    result[written++] = all[front[i]];
                remaining -= front.Count;
                continue;
            }

            // The least crowded candidates of the last front fill the remaining places; equal distances keep front order.
            var dist = CrowdingDistance.CalculateCrowdingDistances(all, front);
            var order = new int[front.Count];
            for (var i = 0; i < order.Length; i++)
                order[i] = i;

            order.AsSpan().Sort(new DescendingDistanceComparer(dist));
            for (var i = 0; i < remaining; i++)
                result[written++] = all[front[order[i]]];
            break;
        }

        return result;
    }

    private readonly struct DescendingDistanceComparer(double[] distances) : IComparer<int>
    {
        public int Compare(int x, int y)
        {
            var cmp = distances[y].CompareTo(distances[x]);
            return cmp != 0 ? cmp : x.CompareTo(y);
        }
    }
}
