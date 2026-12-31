using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.Evolutionary;

/// <summary>Uses a selector to choose the survivors.</summary>
/// <param name="Selector">Chooses the survivors.</param>
/// <param name="PreviousPopulationCompetes">Whether the previous population competes with the offspring. Otherwise only offspring survive.</param>
/// <remarks>Many selectors can choose the same candidate more than once, and it then survives as often as it was chosen.</remarks>
[Configuration("SelectionReplacer")]
public sealed record SelectionReplacer<TCandidate>(
    IOperator<Selection, TCandidate> Selector,
    bool PreviousPopulationCompetes)
    : Operator<Replacement, TCandidate>
{
    public static Parameter<SelectionReplacer<TCandidate>, IOperator<Selection, TCandidate>> SelectorParameter { get; } =
        new(nameof(Selector), static owner => owner.Selector, static (owner, value) => owner with { Selector = value });

    public static Parameter<SelectionReplacer<TCandidate>, bool> PreviousPopulationCompetesParameter { get; } =
        new(nameof(PreviousPopulationCompetes), static owner => owner.PreviousPopulationCompetes, static (owner, value) => owner with { PreviousPopulationCompetes = value });

    public static IReadOnlyList<IParameter> Parameters { get; } = [SelectorParameter, PreviousPopulationCompetesParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    protected override IExecutor CreateExecutor<TSearchSpace, TProblem, TSearchState>(ResolutionScope<TCandidate, TSearchSpace, TProblem, TSearchState> scope) =>
        new Executor(scope.Resolve(Selector), PreviousPopulationCompetes);

    private sealed class Executor(ISelectionExecutor<TCandidate> selector, bool previousPopulationCompetes) : ReplacementExecutor<TCandidate>
    {
        public override IReadOnlyList<EvaluatedCandidate<TCandidate>> Replace(IReadOnlyList<EvaluatedCandidate<TCandidate>> previousPopulation,
            IReadOnlyList<EvaluatedCandidate<TCandidate>> offspringPopulation, int count, IRandomNumberGenerator random) =>
            selector.Select(previousPopulationCompetes ? [.. previousPopulation, .. offspringPopulation] : offspringPopulation, count, random);
    }
}

public static class SelectionReplacer
{
    public static SelectionReplacer<TCandidate> Create<TCandidate>(IOperator<Selection, TCandidate> selector, bool previousPopulationCompetes) => new(selector, previousPopulationCompetes);
}

public static class SelectionReplacerExtensions
{
    extension<TCandidate>(IOperator<Selection, TCandidate> selector)
    {
        /// <summary>Uses the selector to choose the survivors from the offspring and, if they compete, the previous population.</summary>
        public SelectionReplacer<TCandidate> AsReplacer(bool previousPopulationCompetes) => new(selector, previousPopulationCompetes);
    }
}
