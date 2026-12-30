using HEAL.HeuristicLib.Analysis;

namespace HEAL.HeuristicLib;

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
