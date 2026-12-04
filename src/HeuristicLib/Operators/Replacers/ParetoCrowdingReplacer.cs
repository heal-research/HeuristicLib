using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Objectives;
using HEAL.HeuristicLib.Operators.Replacers;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.Random;
using HEAL.HeuristicLib.SearchSpaces;

namespace HEAL.HeuristicLib.Operators;

/// <remarks>
/// Described as the elitist replacement of NSGA-II, by nondominated sorting and crowding distance, by Deb, Pratap,
/// Agarwal and Meyarivan (2002), A Fast and Elitist Multiobjective Genetic Algorithm: NSGA-II, IEEE Transactions on
/// Evolutionary Computation 6(2).
/// </remarks>
public sealed record ParetoCrowdingReplacer<TCandidate>
    : StatelessReplacer<TCandidate>
{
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
        var all = new EvaluatedCandidate<TCandidate>[previousPopulation.Count + offspringPopulation.Count];
        for (var i = 0; i < previousPopulation.Count; i++)
        {
            all[i] = previousPopulation[i];
        }

        for (var i = 0; i < offspringPopulation.Count; i++)
        {
            all[previousPopulation.Count + i] = offspringPopulation[i];
        }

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

            var objectiveVectors = new ObjectiveVector[front.Count];
            for (var i = 0; i < objectiveVectors.Length; i++)
            {
                objectiveVectors[i] = front[i].ObjectiveVector;
            }

            // The least crowded candidates of the last front fill the remaining places; equal distances keep front order.
            var dist = CrowdingDistance.CalculateCrowdingDistances(objectiveVectors);
            foreach (var index in StableOrder.TakeIndices(dist, static distance => distance, Comparer<double>.Default, size, descending: true))
            {
                l.Add(front[index]);
            }

            break;
        }

        return l;
    }
}
