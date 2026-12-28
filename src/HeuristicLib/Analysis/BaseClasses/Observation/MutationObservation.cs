using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.Analysis;

/// <summary>One successful mutation call, with the offspring it returned.</summary>
/// <remarks>
/// A search that draws neighbors builds only those it needs. The mutants of a draw that it builds together are one
/// observation, and a mutant it builds on its own is another. A neighbor that was only scored is not observed.
/// <para>
/// The search space and problem are read at the candidate's interfaces, so an observation fits every run over the
/// candidate.
/// </para>
/// </remarks>
[ConfigurationOption("Mutation")]
public sealed record MutationObservation<TCandidate>(
    IOperator<Mutation, TCandidate> Mutator,
    ValueArray<TCandidate> Parents,
    ValueArray<TCandidate> Offspring,
    ISearchSpace<TCandidate> SearchSpace,
    IProblem<TCandidate, ISearchSpace<TCandidate>> Problem)
    : IInvocationObservation<Mutation, TCandidate, MutationObservation<TCandidate>>
{
    static IExecutor IInvocationObservation<Mutation, TCandidate, MutationObservation<TCandidate>>.Wrap<TSearchState>(
        IExecutor executor, IOperator<Mutation, TCandidate> source, Action<MutationObservation<TCandidate>> record,
        IProblem<TCandidate, ISearchSpace<TCandidate>> problem) =>
        new Executor((IMutationExecutor<TCandidate>)executor, source, record, problem);

    private sealed class Executor(IMutationExecutor<TCandidate> executor,
        IOperator<Mutation, TCandidate> mutator, Action<MutationObservation<TCandidate>> observe, IProblem<TCandidate, ISearchSpace<TCandidate>> problem)
        : MutationExecutor<TCandidate>
    {
        public override IReadOnlyList<TCandidate> Mutate(IReadOnlyList<TCandidate> parents, IRandomNumberGenerator random)
        {
            var offspring = executor.Mutate(parents, random);
            Observe(parents, offspring);
            return offspring;
        }

        public override Neighbors<TCandidate> DrawNeighbors(TCandidate current, int count, IRandomNumberGenerator random)
        {
            return new ObservedNeighbors<TCandidate>(
                executor.DrawNeighbors(current, count, random), built => Observe(Enumerable.Repeat(current, built.Count).ToArray(), built));
        }

        private void Observe(IReadOnlyList<TCandidate> parents, IReadOnlyList<TCandidate> offspring)
        {
            observe(new MutationObservation<TCandidate>(
                mutator, parents.ToValueArray(), offspring.ToValueArray(), problem.SearchSpace, problem));
        }
    }
}
