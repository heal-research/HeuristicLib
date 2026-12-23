using HEAL.HeuristicLib.Analysis;

namespace HEAL.HeuristicLib;

public static class AlgorithmCalls
{
    extension<TCandidate, TSearchState>(IAlgorithm<TCandidate, TSearchState> algorithm)
        where TSearchState : class, ISearchState
    {
        /// <summary>The start and end of each call of this algorithm's executor, such as each turn of a cycle.</summary>
        public AlgorithmSource<TCandidate, TSearchState, AlgorithmCallObservation<TCandidate, TSearchState>> Calls =>
            ObservationSource.Create<TCandidate, TSearchState, AlgorithmCallObservation<TCandidate, TSearchState>>(algorithm);

        /// <summary>Records the start and end of each call of this algorithm into the receiver, wherever this configuration is placed.</summary>
        public ObservedAlgorithm<TCandidate, TSearchState, AlgorithmCallObservation<TCandidate, TSearchState>> Observed(
            IObservationReceiver<AlgorithmCallObservation<TCandidate, TSearchState>> receiver) =>
            new(algorithm, receiver);
    }
}
