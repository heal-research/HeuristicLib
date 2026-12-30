using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.Analysis;

/// <summary>One successful refinement call, with the refined candidates it returned.</summary>
/// <remarks>
/// The search space and problem are read at the candidate's interfaces, so an observation fits every run over the
/// candidate.
/// </remarks>
[ConfigurationOption("Refinement")]
public sealed record RefinementObservation<TCandidate>(
    IOperator<Refinement, TCandidate> Refiner,
    ValueArray<TCandidate> Candidates,
    ValueArray<TCandidate> Refined,
    ISearchSpace<TCandidate> SearchSpace,
    IProblem<TCandidate, ISearchSpace<TCandidate>> Problem)
    : IInvocationObservation<Refinement, TCandidate, RefinementObservation<TCandidate>>
{
    static IExecutor IInvocationObservation<Refinement, TCandidate, RefinementObservation<TCandidate>>.Wrap<TSearchState>(
        IExecutor executor, IOperator<Refinement, TCandidate> source, Action<RefinementObservation<TCandidate>> record,
        IProblem<TCandidate, ISearchSpace<TCandidate>> problem) =>
        new Executor((IRefinementExecutor<TCandidate>)executor, source, record, problem);

    private sealed class Executor(IRefinementExecutor<TCandidate> executor,
        IOperator<Refinement, TCandidate> refiner, Action<RefinementObservation<TCandidate>> observe, IProblem<TCandidate, ISearchSpace<TCandidate>> problem)
        : RefinementExecutor<TCandidate>
    {
        public override IReadOnlyList<TCandidate> Refine(IReadOnlyList<TCandidate> candidates, IRandomNumberGenerator random)
        {
            var refined = executor.Refine(candidates, random);
            observe(new RefinementObservation<TCandidate>(refiner, candidates.ToValueArray(), refined.ToValueArray(), problem.SearchSpace, problem));
            return refined;
        }
    }
}
