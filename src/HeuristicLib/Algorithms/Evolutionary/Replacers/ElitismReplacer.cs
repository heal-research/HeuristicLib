using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.Evolutionary;

/// <summary>
/// Fills the next population with the best candidates of the previous one and the offspring. If they are more than the
/// requested count, the best of them survive.
/// </summary>
/// <remarks>
/// Described as the elitist model by De Jong (1975), An Analysis of the Behavior of a Class of Genetic Adaptive
/// Systems, PhD thesis, University of Michigan.
/// </remarks>
[Configuration("ElitismReplacer")]
public sealed record ElitismReplacer<TCandidate>
    : StatelessReplacer<TCandidate>
{
    /// <summary>
    /// Gets the best candidates of the previous population that compete with the offspring. An integer is an exact count, which
    /// is expected to be nonnegative. A fraction is a share of the requested count, rounded up and expected in
    /// <c>[0, 1]</c>.
    /// </summary>
    /// <remarks>
    /// The requested count is the size of the next population, so the share depends on the size of neither the previous
    /// population nor the offspring. <see cref="CountOrFraction.ToCount"/> describes the rounding, by which a positive share
    /// retains at least one candidate. A value at most zero and <c>NaN</c> retain no previous candidates. A value above the
    /// requested count is capped at it.
    /// <para>
    /// An elite loses its place only to better offspring, and only when there are more offspring than the elites leave
    /// places for. Without elites, an objective without a total order serves too. Its surplus offspring cannot be ranked, so
    /// the first ones survive.
    /// </para>
    /// </remarks>
    public CountOrFraction Elites { get; init; }

    public static Parameter<ElitismReplacer<TCandidate>, CountOrFraction> ElitesParameter { get; } =
        new(nameof(Elites), static replacer => replacer.Elites, static (replacer, value) => replacer with { Elites = value });

    public static IReadOnlyList<IParameter> Parameters { get; } = [ElitesParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    protected override void Validate(ValidationContext context)
    {
        base.Validate(context);
        if (Elites.ToCount(referenceCount: 1) > 0)
            context.RequireTotalOrder(ElitesParameter);
    }

    public ElitismReplacer(CountOrFraction elites)
    {
        Elites = elites;
    }

    public override IReadOnlyList<EvaluatedCandidate<TCandidate>> Replace(IReadOnlyList<EvaluatedCandidate<TCandidate>> previousPopulation, IReadOnlyList<EvaluatedCandidate<TCandidate>> offspringPopulation, ObjectiveDirections objective, int count, IRandomNumberGenerator random) =>
        ElitismReplacer.Replace(previousPopulation, offspringPopulation, objective, count, Elites);
}

public static class ElitismReplacer
{
    public static ElitismReplacer<TCandidate> For<TCandidate>(IProblem<TCandidate, ISearchSpace<TCandidate>> problem, CountOrFraction elites) => new(elites);

    public static IReadOnlyList<EvaluatedCandidate<TCandidate>> Replace<TCandidate>(IReadOnlyList<EvaluatedCandidate<TCandidate>> previousPopulation, IReadOnlyList<EvaluatedCandidate<TCandidate>> offspringPopulation, ObjectiveDirections objective, int count, CountOrFraction elites)
    {
        var eliteCount = Math.Clamp(elites.ToCount(count), 0, count);
        if (eliteCount == 0 && (offspringPopulation.Count <= count || !objective.HasTotalOrder))
            return offspringPopulation.Take(count).ToArray();

        var order = objective.GetRequiredTotalOrder();
        // A single elite, the genetic algorithm's default, is found by one scan instead of a sort. Like the stable sort,
        // MinBy keeps the first of equally good candidates.
        IEnumerable<EvaluatedCandidate<TCandidate>> elitesPopulation = eliteCount == 1 && previousPopulation.Count > 0
            ? [previousPopulation.MinBy(p => p.ObjectiveVector, order)!]
            : previousPopulation.OrderBy(p => p.ObjectiveVector, order).Take(eliteCount);
        var competitors = elitesPopulation.Concat(offspringPopulation).ToArray();
        return competitors.Length <= count
            ? competitors
            : competitors.OrderBy(p => p.ObjectiveVector, order).Take(count).ToArray();
    }
}
