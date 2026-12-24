using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.Evolutionary;

/// <summary>Selects the best candidates first and fills the remaining places with another selector.</summary>
[Configuration("EliteSelector")]
public record EliteSelector<TCandidate>
    : Operator<Selection, TCandidate>
{
    public EliteSelector(IOperator<Selection, TCandidate> selectorForRemaining)
    {
        SelectorForRemaining = selectorForRemaining;
    }

    /// <summary>
    /// Gets the selector that fills the places remaining after the elites have been taken. It is asked for the
    /// reduced count rather than for the complete selection.
    /// </summary>
    /// <remarks>
    /// It is not called at all when the elites already fill the requested count, so it consumes no random draws in
    /// that case.
    /// </remarks>
    public IOperator<Selection, TCandidate> SelectorForRemaining { get; init; }

    /// <summary>
    /// Gets the best candidates taken before the remaining places are filled. An integer is an exact count, which is
    /// expected to be nonnegative. A fraction is a share of the requested count, rounded up and expected in <c>[0, 1]</c>.
    /// </summary>
    /// <remarks>
    /// The share does not depend on the population size. A genetic algorithm requests two parents for each offspring, so
    /// <c>0.05</c> takes 10 elites for a population of 100. <see cref="CountOrFraction.ToCount"/> describes the rounding, by
    /// which a positive share takes at least one elite. The selection never returns more than the requested count, so a
    /// larger value is capped and leaves no remaining places. It takes each candidate at most once, so the population caps
    /// the elites too. A value at most zero and <c>NaN</c> take no elites.
    /// </remarks>
    public CountOrFraction Elites { get; init; } = 1;

    public static Parameter<EliteSelector<TCandidate>, IOperator<Selection, TCandidate>> SelectorForRemainingParameter { get; } =
        new(nameof(SelectorForRemaining), static selector => selector.SelectorForRemaining, static (selector, value) => selector with { SelectorForRemaining = value });

    public static Parameter<EliteSelector<TCandidate>, CountOrFraction> ElitesParameter { get; } =
        new(nameof(Elites), static selector => selector.Elites, static (selector, value) => selector with { Elites = value });

    public static IReadOnlyList<IParameter> Parameters { get; } = [SelectorForRemainingParameter, ElitesParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    protected override void Validate(ValidationContext context)
    {
        base.Validate(context);
        if (Elites.ToCount(referenceCount: 1) > 0)
            context.RequireTotalOrder(ElitesParameter);
    }

    protected override IExecutor CreateExecutor<TRunSearchSpace, TRunProblem, TRunSearchState>(
        ResolutionScope<TCandidate, TRunSearchSpace, TRunProblem, TRunSearchState> scope)
    {
        var selectorForRemaining = scope.Resolve(SelectorForRemaining);
        return new Executor(selectorForRemaining, Elites, scope.Problem);
    }

    private sealed class Executor(ISelectionExecutor<TCandidate> selectorForRemaining, CountOrFraction elites, IProblem problem)
        : SelectionExecutor<TCandidate>
    {
        public override IReadOnlyList<EvaluatedCandidate<TCandidate>> Select(IReadOnlyList<EvaluatedCandidate<TCandidate>> population, int count, IRandomNumberGenerator random)
        {
            // Without elites nothing is ranked, so an objective without a total order serves too.
            var eliteCount = Math.Min(elites.ToCount(count), count);
            IReadOnlyList<EvaluatedCandidate<TCandidate>> selectedElites = eliteCount > 0 ? BestSelector.Select(population, problem.Objective, eliteCount) : [];
            var remainingCount = count - selectedElites.Count;
            if (remainingCount <= 0)
                return selectedElites;

            var selectedRemaining = selectorForRemaining.Select(population, remainingCount, random);

            return selectedElites.Concat(selectedRemaining).ToArray();
        }
    }
}

public static class EliteSelector
{
    /// <remarks>Without <paramref name="elites"/>, the selector takes one elite.</remarks>
    public static EliteSelector<TCandidate> Create<TCandidate>(IOperator<Selection, TCandidate> selector, CountOrFraction? elites = null) => new(selector) { Elites = elites ?? 1 };
}

public static class EliteSelectorExtensions
{
    extension<TCandidate>(IOperator<Selection, TCandidate> selector)
    {
        /// <inheritdoc cref="EliteSelector.Create"/>
        public EliteSelector<TCandidate> CombinedWithElites(CountOrFraction? elites = null) => EliteSelector.Create(selector, elites);
    }
}
