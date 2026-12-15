using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Objectives;
using HEAL.HeuristicLib.Operators.Selectors;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.Random;
using HEAL.HeuristicLib.SearchSpaces;

namespace HEAL.HeuristicLib.Operators;

/// <remarks>
/// Described as binary tournament selection using the crowded-comparison operator by Deb, Pratap, Agarwal and
/// Meyarivan (2002), A Fast and Elitist Multiobjective Genetic Algorithm: NSGA-II, IEEE Transactions on Evolutionary
/// Computation 6(2).
/// </remarks>
public record ParetoCrowdingTournamentSelector<TCandidate>
    : StatelessSelector<TCandidate>
{
    /// <summary>The number of uniformly drawn participants of each tournament; the best one is selected.</summary>
    /// <remarks>Sizes below one act as one, a uniform random pick.</remarks>
    public int TournamentSize { get; init; } = 2;
    public bool DominateOnEqualities { get; init; }

    public static Parameter<ParetoCrowdingTournamentSelector<TCandidate>, int> TournamentSizeParameter { get; } =
        new(nameof(TournamentSize), static selector => selector.TournamentSize, static (selector, value) => selector with { TournamentSize = value });

    public static Parameter<ParetoCrowdingTournamentSelector<TCandidate>, bool> DominateOnEqualitiesParameter { get; } =
        new(nameof(DominateOnEqualities), static selector => selector.DominateOnEqualities, static (selector, value) => selector with { DominateOnEqualities = value });

    public static IReadOnlyList<IParameter> Parameters { get; } = [TournamentSizeParameter, DominateOnEqualitiesParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    public ParetoCrowdingTournamentSelector(bool dominateOnEqualities)
    {
        DominateOnEqualities = dominateOnEqualities;
    }

    public override IReadOnlyList<EvaluatedCandidate<TCandidate>> Select(IReadOnlyList<EvaluatedCandidate<TCandidate>> population, ObjectiveDirections objective, int count, IRandomNumberGenerator random) =>
        ParetoCrowdingTournamentSelector.Select(population, objective, count, random, DominateOnEqualities, TournamentSize);
}

public static class ParetoCrowdingTournamentSelector
{
    public static ParetoCrowdingTournamentSelector<TCandidate> For<TCandidate>(IProblem<TCandidate, ISearchSpace<TCandidate>> problem, bool dominateOnEqualities, int tournamentSize = 2) => new(dominateOnEqualities) { TournamentSize = tournamentSize };

    public static IReadOnlyList<EvaluatedCandidate<TCandidate>> Select<TCandidate>(IReadOnlyList<EvaluatedCandidate<TCandidate>> population, ObjectiveDirections objective, int count, IRandomNumberGenerator random, bool dominateOnEqualities, int tournamentSize = 2)
    {
        var fronts = DominationCalculator.CalculateFrontIndices(population, objective, out var rank, dominateOnEqualities);
        var distances = new double[population.Count];
        var calculated = new bool[fronts.Count];
        var res = new EvaluatedCandidate<TCandidate>[count];

        for (var i = 0; i < count; i++)
        {
            var bestIdx = random.NextInt(population.Count);
            var bestRank = rank[bestIdx];

            for (var j = 1; j < tournamentSize; j++)
            {
                var idx = random.NextInt(population.Count);
                var idxRank = rank[idx];
                if (idxRank < bestRank)
                {
                    bestIdx = idx;
                    bestRank = rank[bestIdx];
                    continue;
                }

                if (idxRank > bestRank)
                {
                    continue; // worse rank
                }

                // A repeated candidate can have a different crowding distance at each position.
                if (!calculated[bestRank])
                {
                    var positions = fronts[bestRank];
                    var objectives = positions.ConvertAll(position => population[position].ObjectiveVector);
                    var crowding = CrowdingDistance.CalculateCrowdingDistances(objectives);
                    for (var k = 0; k < positions.Count; k++)
                        distances[positions[k]] = crowding[k];
                    calculated[bestRank] = true;
                }

                if (distances[idx] <= distances[bestIdx])
                {
                    continue;
                }

                bestIdx = idx;
                bestRank = idxRank;
            }

            res[i] = population[bestIdx];
        }

        return res;
    }
}
