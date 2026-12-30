using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.Analysis;

/// <summary>One successful creation call, with the requested count and the candidates it returned.</summary>
/// <remarks>
/// The search space and problem are read at the candidate's interfaces, so an observation fits every run over the
/// candidate.
/// </remarks>
[ConfigurationOption("Creation")]
public sealed record CreationObservation<TCandidate>(
    IOperator<Creation, TCandidate> Creator,
    int Count,
    ValueArray<TCandidate> Candidates,
    ISearchSpace<TCandidate> SearchSpace,
    IProblem<TCandidate, ISearchSpace<TCandidate>> Problem)
    : IInvocationObservation<Creation, TCandidate, CreationObservation<TCandidate>>
{
    static IExecutor IInvocationObservation<Creation, TCandidate, CreationObservation<TCandidate>>.Wrap<TSearchState>(
        IExecutor executor, IOperator<Creation, TCandidate> source, Action<CreationObservation<TCandidate>> record,
        IProblem<TCandidate, ISearchSpace<TCandidate>> problem) =>
        new Executor((ICreationExecutor<TCandidate>)executor, source, record, problem);

    private sealed class Executor(ICreationExecutor<TCandidate> executor,
        IOperator<Creation, TCandidate> creator, Action<CreationObservation<TCandidate>> observe, IProblem<TCandidate, ISearchSpace<TCandidate>> problem)
        : CreationExecutor<TCandidate>
    {
        public override IReadOnlyList<TCandidate> Create(int count, IRandomNumberGenerator random)
        {
            var candidates = executor.Create(count, random);
            observe(new CreationObservation<TCandidate>(creator, count, candidates.ToValueArray(), problem.SearchSpace, problem));
            return candidates;
        }
    }
}
