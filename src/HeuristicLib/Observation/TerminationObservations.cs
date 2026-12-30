using HEAL.HeuristicLib.Analysis;

namespace HEAL.HeuristicLib;

public static class TerminationObservations
{
    extension<TCandidate>(IOperator<Termination, TCandidate> terminator)
    {
        /// <summary>The observations of this terminator's successful calls.</summary>
        public InvocationSource<Termination, TCandidate, TerminationObservation<TCandidate>> Invocations =>
            ObservationSource.Create<Termination, TCandidate, TerminationObservation<TCandidate>>(terminator);

        /// <summary>Records this terminator's successful calls into the receiver, wherever this configuration is placed.</summary>
        public ObservedOperator<Termination, TCandidate, TerminationObservation<TCandidate>> Observed(IObservationReceiver<TerminationObservation<TCandidate>> receiver)
        {
            return new(terminator, receiver);
        }
    }
}
