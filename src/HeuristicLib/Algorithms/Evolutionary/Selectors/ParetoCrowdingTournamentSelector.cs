using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.Evolutionary;

/// <summary>
/// Selects the best of several randomly drawn candidates for each place, by Pareto front and then by crowding distance.
/// </summary>
/// <remarks>
/// Described as binary tournament selection using the crowded-comparison operator by Deb, Pratap, Agarwal and
/// Meyarivan (2002), A Fast and Elitist Multiobjective Genetic Algorithm: NSGA-II, IEEE Transactions on Evolutionary
/// Computation 6(2).
/// </remarks>
[Configuration("ParetoCrowdingTournamentSelector")]
public record ParetoCrowdingTournamentSelector<TCandidate>
    : StatelessSelector<TCandidate>
{
    /// <summary>
    /// The uniformly drawn participants of each tournament, of which the best one is selected. An integer is an exact count,
    /// which is expected to be positive. A fraction is a share of the population the selector receives, rounded up and
    /// expected in <c>(0, 1]</c>, so <c>0.1</c> draws ten percent.
    /// </summary>
    /// <remarks>
    /// Selection pressure follows from the number of participants, so a share raises it as the population grows. A tenth of
    /// 50 candidates is a tournament of 5, and a tenth of 1000 is one of 100. Use a count to keep the pressure when the
    /// population size varies.
    /// <para>
    /// <see cref="CountOrFraction.ToCount"/> describes the rounding. Participants are drawn with replacement, so a tournament
    /// can have more of them than the population has candidates. Sizes below one, shares at most zero and <c>NaN</c> act as
    /// one participant, a uniform random pick. Validation rejects an infinite share, whose tournament would never end.
    /// </para>
    /// </remarks>
    public CountOrFraction TournamentSize { get; init; } = 2;

    /// <inheritdoc cref="ParetoCrowdingReplacer{TCandidate}.DominateOnEqualities"/>
    public bool DominateOnEqualities { get; init; }

    public static Parameter<ParetoCrowdingTournamentSelector<TCandidate>, CountOrFraction> TournamentSizeParameter { get; } =
        new(nameof(TournamentSize), static selector => selector.TournamentSize, static (selector, value) => selector with { TournamentSize = value });

    public static Parameter<ParetoCrowdingTournamentSelector<TCandidate>, bool> DominateOnEqualitiesParameter { get; } =
        new(nameof(DominateOnEqualities), static selector => selector.DominateOnEqualities, static (selector, value) => selector with { DominateOnEqualities = value });

    public static IReadOnlyList<IParameter> Parameters { get; } = [TournamentSizeParameter, DominateOnEqualitiesParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    protected override void Validate(ValidationContext context)
    {
        base.Validate(context);
        context.Require(TournamentSize.Fraction is not double.PositiveInfinity, TournamentSizeParameter, "must be finite");
    }

    public ParetoCrowdingTournamentSelector(bool dominateOnEqualities)
    {
        DominateOnEqualities = dominateOnEqualities;
    }

    public override IReadOnlyList<EvaluatedCandidate<TCandidate>> Select(IReadOnlyList<EvaluatedCandidate<TCandidate>> population, ObjectiveDirections objective, int count, IRandomNumberGenerator random) =>
        ParetoCrowdingTournamentSelector.Select(population, objective, count, random, DominateOnEqualities, TournamentSize);
}

public static class ParetoCrowdingTournamentSelector
{
    /// <remarks>Without <paramref name="tournamentSize"/>, each tournament has two participants.</remarks>
    public static ParetoCrowdingTournamentSelector<TCandidate> For<TCandidate>(IProblem<TCandidate, ISearchSpace<TCandidate>> problem, bool dominateOnEqualities, CountOrFraction? tournamentSize = null) => new(dominateOnEqualities) { TournamentSize = tournamentSize ?? 2 };

    /// <remarks>Without <paramref name="tournamentSize"/>, each tournament has two participants.</remarks>
    public static IReadOnlyList<EvaluatedCandidate<TCandidate>> Select<TCandidate>(IReadOnlyList<EvaluatedCandidate<TCandidate>> population, ObjectiveDirections objective, int count, IRandomNumberGenerator random, bool dominateOnEqualities, CountOrFraction? tournamentSize = null)
    {
        if (tournamentSize is { Fraction: double.PositiveInfinity })
            throw new ArgumentOutOfRangeException(nameof(tournamentSize), tournamentSize, "The tournament size must be finite.");

        var participants = (tournamentSize ?? 2).ToCount(population.Count);
        var fronts = DominationCalculator.CalculateFrontIndices(population, objective, out var rank, dominateOnEqualities);
        var distances = new double[population.Count];
        var calculated = new bool[fronts.Count];
        var res = new EvaluatedCandidate<TCandidate>[count];

        for (var i = 0; i < count; i++)
        {
            var bestIdx = random.NextInt(population.Count);
            var bestRank = rank[bestIdx];

            for (var j = 1; j < participants; j++)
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
