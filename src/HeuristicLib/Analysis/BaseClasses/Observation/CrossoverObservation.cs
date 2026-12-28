using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.Analysis;

/// <summary>One successful crossover call, with the offspring it returned.</summary>
/// <remarks>
/// The search space and problem are read at the candidate's interfaces, so an observation fits every run over the
/// candidate.
/// </remarks>
[ConfigurationOption("Crossover")]
public sealed record CrossoverObservation<TCandidate>(
    IOperator<Crossover, TCandidate> Crossover,
    ValueArray<Parents<TCandidate>> Parents,
    ValueArray<TCandidate> Offspring,
    ISearchSpace<TCandidate> SearchSpace,
    IProblem<TCandidate, ISearchSpace<TCandidate>> Problem)
    : IInvocationObservation<Crossover, TCandidate, CrossoverObservation<TCandidate>>
{
    static IExecutor IInvocationObservation<Crossover, TCandidate, CrossoverObservation<TCandidate>>.Wrap<TSearchState>(
        IExecutor executor, IOperator<Crossover, TCandidate> source, Action<CrossoverObservation<TCandidate>> record,
        IProblem<TCandidate, ISearchSpace<TCandidate>> problem) =>
        new Executor((ICrossoverExecutor<TCandidate>)executor, source, record, problem);

    private sealed class Executor(ICrossoverExecutor<TCandidate> executor,
        IOperator<Crossover, TCandidate> crossover, Action<CrossoverObservation<TCandidate>> observe, IProblem<TCandidate, ISearchSpace<TCandidate>> problem)
        : CrossoverExecutor<TCandidate>
    {
        public override IReadOnlyList<TCandidate> Cross(IReadOnlyList<Parents<TCandidate>> parents, IRandomNumberGenerator random)
        {
            var offspring = executor.Cross(parents, random);
            observe(new CrossoverObservation<TCandidate>(crossover, parents.ToValueArray(), offspring.ToValueArray(), problem.SearchSpace, problem));
            return offspring;
        }
    }
}
