using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.Analysis;

/// <summary>One successful selection call, with the requested count and the candidates it selected.</summary>
/// <remarks>
/// The search space and problem are read at the candidate's interfaces, so an observation fits every run over the
/// candidate. Read the bound objective through <c>Problem.Objective</c>.
/// </remarks>
[ConfigurationOption("Selection")]
public sealed record SelectionObservation<TCandidate>(
    IOperator<Selection, TCandidate> Selector,
    ValueArray<EvaluatedCandidate<TCandidate>> Population,
    int Count,
    ValueArray<EvaluatedCandidate<TCandidate>> Selected,
    ISearchSpace<TCandidate> SearchSpace,
    IProblem<TCandidate, ISearchSpace<TCandidate>> Problem)
    : IInvocationObservation<Selection, TCandidate, SelectionObservation<TCandidate>>
{
    static IExecutor IInvocationObservation<Selection, TCandidate, SelectionObservation<TCandidate>>.Wrap<TSearchState>(
        IExecutor executor, IOperator<Selection, TCandidate> source, Action<SelectionObservation<TCandidate>> record,
        IProblem<TCandidate, ISearchSpace<TCandidate>> problem) =>
        new Executor((ISelectionExecutor<TCandidate>)executor, source, record, problem);

    private sealed class Executor(ISelectionExecutor<TCandidate> executor,
        IOperator<Selection, TCandidate> selector, Action<SelectionObservation<TCandidate>> observe, IProblem<TCandidate, ISearchSpace<TCandidate>> problem)
        : SelectionExecutor<TCandidate>
    {
        public override IReadOnlyList<EvaluatedCandidate<TCandidate>> Select(IReadOnlyList<EvaluatedCandidate<TCandidate>> population, int count, IRandomNumberGenerator random)
        {
            var selected = executor.Select(population, count, random);
            observe(new SelectionObservation<TCandidate>(selector, population.ToValueArray(), count, selected.ToValueArray(), problem.SearchSpace, problem));
            return selected;
        }
    }
}
