using HEAL.HeuristicLib.Analysis;

namespace HEAL.HeuristicLib;

public static class MutationObservations
{
    extension<TCandidate>(IOperator<Mutation, TCandidate> mutator)
    {
        /// <summary>The observations of this mutator's successful calls.</summary>
        public InvocationSource<Mutation, TCandidate, MutationObservation<TCandidate>> Invocations =>
            ObservationSource.Create<Mutation, TCandidate, MutationObservation<TCandidate>>(mutator);

        /// <summary>Records this mutator's successful calls into the receiver, wherever this configuration is placed.</summary>
        public ObservedOperator<Mutation, TCandidate, MutationObservation<TCandidate>> Observed(IObservationReceiver<MutationObservation<TCandidate>> receiver)
        {
            return new(mutator, receiver);
        }
    }
}
