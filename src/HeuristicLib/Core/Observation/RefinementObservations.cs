using HEAL.HeuristicLib.Analysis;

namespace HEAL.HeuristicLib;

public static class RefinementObservations
{
    extension<TCandidate>(IOperator<Refinement, TCandidate> refiner)
    {
        /// <summary>The observations of this refiner's successful calls.</summary>
        public InvocationSource<Refinement, TCandidate, RefinementObservation<TCandidate>> Invocations =>
            ObservationSource.Create<Refinement, TCandidate, RefinementObservation<TCandidate>>(refiner);

        /// <summary>Records this refiner's successful calls into the receiver, wherever this configuration is placed.</summary>
        public ObservedOperator<Refinement, TCandidate, RefinementObservation<TCandidate>> Observed(IObservationReceiver<RefinementObservation<TCandidate>> receiver)
        {
            return new(refiner, receiver);
        }
    }
}
