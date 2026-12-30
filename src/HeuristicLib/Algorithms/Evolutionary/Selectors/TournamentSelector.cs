using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.Evolutionary;

/// <summary>Selects the best of several randomly drawn candidates for each place.</summary>
/// <remarks>
/// <para>
/// Described as tournament selection by Goldberg and Deb (1991), A Comparative Analysis of Selection Schemes Used in
/// Genetic Algorithms, Foundations of Genetic Algorithms.
/// </para>
/// <para>
/// An objective without a total order, as an ordinary Pareto multi-objective problem has, is compared by dominance. A
/// later participant then wins only by dominating the winner so far, so no participant dominates the selected one. With
/// many objectives or a population close to the Pareto front this comes close to a random pick, where
/// <see cref="ParetoCrowdingTournamentSelector{TCandidate}"/> still tells participants apart.
/// </para>
/// </remarks>
[Configuration("TournamentSelector")]
public record TournamentSelector<TCandidate>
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
    public CountOrFraction TournamentSize { get; init; }

    public static Parameter<TournamentSelector<TCandidate>, CountOrFraction> TournamentSizeParameter { get; } =
        new(nameof(TournamentSize), static selector => selector.TournamentSize, static (selector, value) => selector with { TournamentSize = value });

    public static IReadOnlyList<IParameter> Parameters { get; } = [TournamentSizeParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    protected override void Validate(ValidationContext context)
    {
        base.Validate(context);
        context.Require(TournamentSize.Fraction is not double.PositiveInfinity, TournamentSizeParameter, "must be finite");
    }

    public TournamentSelector(CountOrFraction tournamentSize)
    {
        TournamentSize = tournamentSize;
    }

    public override IReadOnlyList<EvaluatedCandidate<TCandidate>> Select(IReadOnlyList<EvaluatedCandidate<TCandidate>> population, ObjectiveDirections objective, int count, IRandomNumberGenerator random) =>
        TournamentSelector.Select(population, objective, count, random, TournamentSize);
}

public static class TournamentSelector
{
    public static TournamentSelector<TCandidate> For<TCandidate>(IProblem<TCandidate, ISearchSpace<TCandidate>> problem, CountOrFraction tournamentSize) => new(tournamentSize);

    public static IReadOnlyList<EvaluatedCandidate<TCandidate>> Select<TCandidate>(IReadOnlyList<EvaluatedCandidate<TCandidate>> population, ObjectiveDirections objective, int count, IRandomNumberGenerator random, CountOrFraction tournamentSize)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        if (tournamentSize.Fraction is double.PositiveInfinity)
            throw new ArgumentOutOfRangeException(nameof(tournamentSize), tournamentSize, "The tournament size must be finite.");

        var popCount = population.Count;
        var participants = tournamentSize.ToCount(popCount);

        // Participants are drawn one at a time, so even the largest tournament needs no participant buffer.
        var selected = new EvaluatedCandidate<TCandidate>[count];
        if (participants <= 1)
        {
            for (var i = 0; i < count; i++)
                selected[i] = population[random.NextInt(popCount)];
            return selected;
        }

        if (objective.HasTotalOrder)
        {
            var comparer = objective.TotalOrderComparer;
            for (var i = 0; i < count; i++)
            {
                var best = population[random.NextInt(popCount)];
                for (var participant = 1; participant < participants; participant++)
                {
                    var challenger = population[random.NextInt(popCount)];
                    if (comparer.Compare(challenger.ObjectiveVector, best.ObjectiveVector) < 0)
                        best = challenger;
                }

                selected[i] = best;
            }

            return selected;
        }

        for (var i = 0; i < count; i++)
        {
            var best = population[random.NextInt(popCount)];
            for (var participant = 1; participant < participants; participant++)
            {
                var challenger = population[random.NextInt(popCount)];
                if (challenger.ObjectiveVector.Dominates(best.ObjectiveVector, objective))
                    best = challenger;
            }

            selected[i] = best;
        }

        return selected;
    }
}
