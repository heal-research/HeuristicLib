using HEAL.HeuristicLib.Algorithms;
using HEAL.HeuristicLib.Configuration.Declarations;
using HEAL.HeuristicLib.Inspection;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.SearchSpaces;

namespace HEAL.HeuristicLib.Tests.Consumer;

/// <summary>A consumer's algorithm boundary that a counter counts at every second iteration of a call.</summary>
/// <remarks>It reuses the library's iteration boundary. As an option, it serves the library's <c>Observation</c> choice.</remarks>
[ConfigurationOption("Consumer.EvenIterations")]
public sealed record EvenIterationObservation<TCandidate, TSearchState>(AlgorithmObservation<TCandidate, TSearchState> Observation)
    : IAlgorithmObservation<TCandidate, TSearchState, EvenIterationObservation<TCandidate, TSearchState>>
    where TSearchState : class, ISearchState
{
    bool IAlgorithmObservation<TCandidate, TSearchState, EvenIterationObservation<TCandidate, TSearchState>>.Counts =>
        Observation.Iteration % 2 == 0;

    static IAlgorithmExecutor<TSearchState> IAlgorithmObservation<TCandidate, TSearchState, EvenIterationObservation<TCandidate, TSearchState>>.Wrap(
        IAlgorithmExecutor<TSearchState> executor, IAlgorithm<TCandidate, TSearchState> source,
        Action<EvenIterationObservation<TCandidate, TSearchState>> record, IProblem<TCandidate, ISearchSpace<TCandidate>> problem)
    {
        return Wrap<AlgorithmObservation<TCandidate, TSearchState>>(executor, source, observation => record(new(observation)), problem);
    }

    private static IAlgorithmExecutor<TSearchState> Wrap<TInner>(IAlgorithmExecutor<TSearchState> executor,
        IAlgorithm<TCandidate, TSearchState> source, Action<TInner> record, IProblem<TCandidate, ISearchSpace<TCandidate>> problem)
        where TInner : IAlgorithmObservation<TCandidate, TSearchState, TInner>
    {
        return TInner.Wrap(executor, source, record, problem);
    }
}
