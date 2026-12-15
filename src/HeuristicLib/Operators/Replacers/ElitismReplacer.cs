using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Objectives;
using HEAL.HeuristicLib.Operators.Replacers;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.Random;
using HEAL.HeuristicLib.SearchSpaces;

namespace HEAL.HeuristicLib.Operators;

/// <remarks>
/// Described as the elitist model by De Jong (1975), An Analysis of the Behavior of a Class of Genetic Adaptive
/// Systems, PhD thesis, University of Michigan.
/// </remarks>
public sealed record ElitismReplacer<TCandidate>
    : StatelessReplacer<TCandidate>
{
    /// <summary>
    /// Gets the number of candidates requested from the previous population. The expected value is nonnegative.
    /// </summary>
    /// <remarks>
    /// A nonpositive value retains no previous candidates. The replacement never returns more than the requested
    /// count, so a value above that count is capped and leaves no places for offspring.
    /// </remarks>
    public int Elites { get; init; }

    public static Parameter<ElitismReplacer<TCandidate>, int> ElitesParameter { get; } =
        new(nameof(Elites), static replacer => replacer.Elites, static (replacer, value) => replacer with { Elites = value });

    public static IReadOnlyList<IParameter> Parameters { get; } = [ElitesParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    protected override void Validate(ValidationContext context)
    {
        base.Validate(context);
        if (Elites > 0)
            context.RequireTotalOrder(ElitesParameter);
    }

    public ElitismReplacer(int elites)
    {
        Elites = elites;
    }

    public override IReadOnlyList<EvaluatedCandidate<TCandidate>> Replace(IReadOnlyList<EvaluatedCandidate<TCandidate>> previousPopulation, IReadOnlyList<EvaluatedCandidate<TCandidate>> offspringPopulation, ObjectiveDirections objective, int count, IRandomNumberGenerator random) =>
        ElitismReplacer.Replace(previousPopulation, offspringPopulation, objective, count, Elites);
}

public static class ElitismReplacer
{
    public static ElitismReplacer<TCandidate> For<TCandidate>(IProblem<TCandidate, ISearchSpace<TCandidate>> problem, int elites) => new(elites);

    public static IReadOnlyList<EvaluatedCandidate<TCandidate>> Replace<TCandidate>(IReadOnlyList<EvaluatedCandidate<TCandidate>> previousPopulation, IReadOnlyList<EvaluatedCandidate<TCandidate>> offspringPopulation, ObjectiveDirections objective, int count, int elites)
    {
        var eliteCount = Math.Clamp(elites, 0, count);
        // Without elites nothing is ranked, so an objective without a total order serves too.
        if (eliteCount == 0)
            return offspringPopulation.Take(count).ToArray();

        // A single elite, the genetic algorithm's default, is found by one scan instead of a sort. Like the stable sort,
        // MinBy keeps the first of equally good candidates.
        IEnumerable<EvaluatedCandidate<TCandidate>> elitesPopulation = eliteCount == 1 && previousPopulation.Count > 0
            ? [previousPopulation.MinBy(p => p.ObjectiveVector, objective.GetRequiredTotalOrder())!]
            : previousPopulation.OrderBy(p => p.ObjectiveVector, objective.GetRequiredTotalOrder()).Take(eliteCount);
        var remainingCount = count - Math.Min(previousPopulation.Count, eliteCount);
        var nonElites = offspringPopulation.Take(remainingCount);

        return elitesPopulation.Concat(nonElites).ToArray();
    }
}
