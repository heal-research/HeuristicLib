using HEAL.HeuristicLib.Analysis;

namespace HEAL.HeuristicLib;

public static class ExplorationObservations
{
    extension<TCandidate>(IOperator<Exploration, TCandidate> neighborhood)
    {
        /// <summary>The observations of this neighborhood's built neighbors.</summary>
        public InvocationSource<Exploration, TCandidate, ExplorationObservation<TCandidate>> Invocations =>
            ObservationSource.Create<Exploration, TCandidate, ExplorationObservation<TCandidate>>(neighborhood);

        /// <summary>Records this neighborhood's built neighbors into the receiver, wherever this configuration is placed.</summary>
        public ObservedOperator<Exploration, TCandidate, ExplorationObservation<TCandidate>> Observed(
            IObservationReceiver<ExplorationObservation<TCandidate>> receiver)
        {
            return new(neighborhood, receiver);
        }
    }
}
