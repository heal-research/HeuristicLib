using HEAL.HeuristicLib.Configuration.Declarations;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Objectives;
using HEAL.HeuristicLib.Operators.Selectors;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.Random;
using HEAL.HeuristicLib.SearchSpaces;

namespace HEAL.HeuristicLib.Operators;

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
    /// <summary>The number of uniformly drawn participants of each tournament; the best one is selected.</summary>
    /// <remarks>Sizes below one act as one, a uniform random pick.</remarks>
    public int TournamentSize { get; init; }

    public static Parameter<TournamentSelector<TCandidate>, int> TournamentSizeParameter { get; } =
        new(nameof(TournamentSize), static selector => selector.TournamentSize, static (selector, value) => selector with { TournamentSize = value });

    public static IReadOnlyList<IParameter> Parameters { get; } = [TournamentSizeParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    public TournamentSelector(int tournamentSize)
    {
        TournamentSize = tournamentSize;
    }

    public override IReadOnlyList<EvaluatedCandidate<TCandidate>> Select(IReadOnlyList<EvaluatedCandidate<TCandidate>> population, ObjectiveDirections objective, int count, IRandomNumberGenerator random) =>
        TournamentSelector.Select(population, objective, count, random, TournamentSize);
}

public static class TournamentSelector
{
    public static TournamentSelector<TCandidate> For<TCandidate>(IProblem<TCandidate, ISearchSpace<TCandidate>> problem, int tournamentSize) => new(tournamentSize);


    public static IReadOnlyList<EvaluatedCandidate<TCandidate>> Select<TCandidate>(IReadOnlyList<EvaluatedCandidate<TCandidate>> population, ObjectiveDirections objective, int count, IRandomNumberGenerator random, int tournamentSize)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);

        // Participants are drawn one at a time, so even the largest tournament needs no participant buffer.
        var selected = new EvaluatedCandidate<TCandidate>[count];
        for (var i = 0; i < count; i++)
        {
            var best = population[random.NextInt(population.Count)];
            for (var participant = 1; participant < tournamentSize; participant++)
            {
                var challenger = population[random.NextInt(population.Count)];
                if (challenger.ObjectiveVector.IsBetterThan(best.ObjectiveVector, objective))
                    best = challenger;
            }

            selected[i] = best;
        }

        return selected;
    }
}
