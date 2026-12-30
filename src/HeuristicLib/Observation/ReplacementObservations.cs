using HEAL.HeuristicLib.Analysis;

namespace HEAL.HeuristicLib;

public static class ReplacementObservations
{
    extension<TCandidate>(IOperator<Replacement, TCandidate> replacer)
    {
        /// <summary>The observations of this replacer's successful calls.</summary>
        public InvocationSource<Replacement, TCandidate, ReplacementObservation<TCandidate>> Invocations =>
            ObservationSource.Create<Replacement, TCandidate, ReplacementObservation<TCandidate>>(replacer);

        /// <summary>Records this replacer's successful calls into the receiver, wherever this configuration is placed.</summary>
        public ObservedOperator<Replacement, TCandidate, ReplacementObservation<TCandidate>> Observed(IObservationReceiver<ReplacementObservation<TCandidate>> receiver)
        {
            return new(replacer, receiver);
        }
    }
}
