using HEAL.HeuristicLib.Analysis;

namespace HEAL.HeuristicLib;

public static class CrossoverObservations
{
    extension<TCandidate>(IOperator<Crossover, TCandidate> crossover)
    {
        /// <summary>The observations of this crossover's successful calls.</summary>
        public InvocationSource<Crossover, TCandidate, CrossoverObservation<TCandidate>> Invocations =>
            ObservationSource.Create<Crossover, TCandidate, CrossoverObservation<TCandidate>>(crossover);

        /// <summary>Records this crossover's successful calls into the receiver, wherever this configuration is placed.</summary>
        public ObservedOperator<Crossover, TCandidate, CrossoverObservation<TCandidate>> Observed(IObservationReceiver<CrossoverObservation<TCandidate>> receiver)
        {
            return new(crossover, receiver);
        }
    }
}
