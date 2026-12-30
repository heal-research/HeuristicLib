using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.Evolutionary;

/// <summary>Selects candidates by rank, with an adjustable preference for better ranks.</summary>
/// <param name="Pressure">
/// The selection pressure. One selects uniformly from all candidates, and larger values favour better ranks. The expected value is
/// finite and at least one.
/// </param>
/// <remarks>
/// Every rank, including the worst, can be selected at any finite positive pressure until the pressure is so large,
/// around <c>1e16</c>, that the scale <c>(n + 1)^(1 / pressure) - 1</c> for <c>n</c> candidates rounds to zero. From
/// there on, as at infinity, the best candidate is always selected. Pressures between zero and one favour worse ranks.
/// Zero also always selects the best candidate, and <c>NaN</c> acts as one.
/// <para/>
/// Implements the rank-based selection of Tate and Smith (1995), A Genetic Approach to the Quadratic Assignment
/// Problem, Computers &amp; Operations Research 22(1), which raises a uniform random number to a power and suggests
/// varying that power to adjust the preference. Misevičius and Rubliauskas (2009), Testing of Hybrid Genetic
/// Algorithms for Structured Quadratic Assignment Problems, Informatica 20(2), call it a selection factor, use it
/// between one and two, and note that one selects uniformly. Here the pressure takes any value, and the scale uses the
/// population size plus one so that a pressure of one selects uniformly with ranks counted from zero for the best.
/// </remarks>
[Configuration("GeneralizedRankSelector")]
public record GeneralizedRankSelector<TCandidate>(double Pressure) : StatelessSelector<TCandidate>
{
    public static Parameter<GeneralizedRankSelector<TCandidate>, double> PressureParameter { get; } =
        new(nameof(Pressure), static selector => selector.Pressure, static (selector, value) => selector with { Pressure = value });

    public static IReadOnlyList<IParameter> Parameters { get; } = [PressureParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    protected override void Validate(ValidationContext context)
    {
        base.Validate(context);
        context.RequireTotalOrder();
    }

    public override IReadOnlyList<EvaluatedCandidate<TCandidate>> Select(IReadOnlyList<EvaluatedCandidate<TCandidate>> population, ObjectiveDirections objective, int count, IRandomNumberGenerator random) =>
        GeneralizedRankSelector.Select(population, objective, count, random, Pressure);
}

public static class GeneralizedRankSelector
{
    public static GeneralizedRankSelector<TCandidate> For<TCandidate>(IProblem<TCandidate, ISearchSpace<TCandidate>> problem, double pressure) => new(pressure);

    public static IReadOnlyList<EvaluatedCandidate<TCandidate>> Select<TCandidate>(IReadOnlyList<EvaluatedCandidate<TCandidate>> population, ObjectiveDirections objective, int count, IRandomNumberGenerator random, double pressure)
    {
        var selected = new EvaluatedCandidate<TCandidate>[count];
        var source = population.OrderBy(x => x.ObjectiveVector, objective.GetRequiredTotalOrder()).ToArray();
        if (double.IsNaN(pressure))
            pressure = 1;
        var scale = Math.Pow(population.Count + 1, 1.0 / pressure) - 1;
        for (var i = 0; i < count; i++)
        {
            var rand = 1 + random.NextDouble() * scale;
            // A pressure close to zero overflows the scale; the rank then saturates at the population's ends.
            var rank = Math.Floor(Math.Pow(rand, pressure) - 1);
            selected[i] = source[double.IsNaN(rank) ? 0 : (int)Math.Clamp(rank, 0, source.Length - 1)];
        }

        return selected;
    }
}
