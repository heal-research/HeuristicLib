using System.Runtime.CompilerServices;
using HEAL.HeuristicLib.Algorithms;
using HEAL.HeuristicLib.Configuration.Declarations;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.Random;
using HEAL.HeuristicLib.SearchSpaces;

namespace HEAL.HeuristicLib.Inspection;

/// <summary>
/// The search state an algorithm yielded at the end of one iteration, with the state it followed.
/// </summary>
/// <remarks>
/// The observation is taken outside the algorithm execution, so it reports what the run streams: the state after any
/// interceptor transformed it. Sub-iterations an algorithm does not yield are not observed. <see cref="Iteration"/>
/// counts the states this call of the algorithm has yielded, from 1, as the algorithm sees them: it restarts at each
/// call, such as each turn of a cycle, whatever the cycle's scope policy. A counter of the iterations, placed with
/// <c>algorithm.Iterations.Counting(counter)</c>, keeps counting across calls. The search space and problem are read at the
/// candidate's interfaces, so an observation fits every run of the algorithm.
/// </remarks>
[ConfigurationOption("Iterations")]
public sealed record AlgorithmObservation<TCandidate, TSearchState>(
    IAlgorithm<TCandidate, TSearchState> Algorithm,
    long Iteration,
    TSearchState State,
    TSearchState? PreviousState,
    ISearchSpace<TCandidate> SearchSpace,
    IProblem<TCandidate, ISearchSpace<TCandidate>> Problem)
    : IAlgorithmObservation<TCandidate, TSearchState, AlgorithmObservation<TCandidate, TSearchState>>
    where TSearchState : class, ISearchState
{
    static IAlgorithmExecutor<TSearchState> IAlgorithmObservation<TCandidate, TSearchState, AlgorithmObservation<TCandidate, TSearchState>>.Wrap(
        IAlgorithmExecutor<TSearchState> executor, IAlgorithm<TCandidate, TSearchState> source, Action<AlgorithmObservation<TCandidate, TSearchState>> record,
        IProblem<TCandidate, ISearchSpace<TCandidate>> problem) =>
        new Executor(executor, source, record, problem);

    private sealed class Executor(
        IAlgorithmExecutor<TSearchState> childAlgorithm,
        IAlgorithm<TCandidate, TSearchState> observedAlgorithm,
        Action<AlgorithmObservation<TCandidate, TSearchState>> observe, IProblem<TCandidate, ISearchSpace<TCandidate>> problem)
        : WrappingAlgorithmExecutor<TSearchState>(childAlgorithm)
    {
        // The count belongs to the call, as the algorithm's own iteration count does.
        public override async IAsyncEnumerable<TSearchState> RunStreamingAsync(IRandomNumberGenerator random, TSearchState? initialState = null, [EnumeratorCancellation] CancellationToken ct = default)
        {
            var iteration = 0L;
            var previousState = initialState;
            await foreach (var searchState in ChildAlgorithm.RunStreamingAsync(random, initialState, ct))
            {
                observe(new AlgorithmObservation<TCandidate, TSearchState>(observedAlgorithm, ++iteration, searchState, previousState, problem.SearchSpace, problem));
                previousState = searchState;
                yield return searchState;
            }
        }
    }
}

public static class AlgorithmObservations
{
    extension<TCandidate, TSearchState>(IAlgorithm<TCandidate, TSearchState> algorithm)
        where TSearchState : class, ISearchState
    {
        /// <summary>The observations of the search states this algorithm yields.</summary>
        public AlgorithmSource<TCandidate, TSearchState, AlgorithmObservation<TCandidate, TSearchState>> Iterations =>
            ObservationSource.Create<TCandidate, TSearchState, AlgorithmObservation<TCandidate, TSearchState>>(algorithm);

        /// <summary>Records the search states this algorithm yields into the receiver, wherever this configuration is placed.</summary>
        public ObservedAlgorithm<TCandidate, TSearchState, AlgorithmObservation<TCandidate, TSearchState>> Observed(
            IObservationReceiver<AlgorithmObservation<TCandidate, TSearchState>> receiver) =>
            new(algorithm, receiver);
    }
}
