using HEAL.HeuristicLib.Analysis;

namespace HEAL.HeuristicLib;

public static class CreationObservations
{
    extension<TCandidate>(IOperator<Creation, TCandidate> creator)
    {
        /// <summary>The observations of this creator's successful calls.</summary>
        public InvocationSource<Creation, TCandidate, CreationObservation<TCandidate>> Invocations =>
            ObservationSource.Create<Creation, TCandidate, CreationObservation<TCandidate>>(creator);

        /// <summary>Records this creator's successful calls into the receiver, wherever this configuration is placed.</summary>
        public ObservedOperator<Creation, TCandidate, CreationObservation<TCandidate>> Observed(IObservationReceiver<CreationObservation<TCandidate>> receiver)
        {
            return new(creator, receiver);
        }
    }
}
