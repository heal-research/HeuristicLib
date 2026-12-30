using HEAL.HeuristicLib.Analysis;

namespace HEAL.HeuristicLib;

public static class SelectionObservations
{
    extension<TCandidate>(IOperator<Selection, TCandidate> selector)
    {
        /// <summary>The observations of this selector's successful calls.</summary>
        public InvocationSource<Selection, TCandidate, SelectionObservation<TCandidate>> Invocations =>
            ObservationSource.Create<Selection, TCandidate, SelectionObservation<TCandidate>>(selector);

        /// <summary>Records this selector's successful calls into the receiver, wherever this configuration is placed.</summary>
        public ObservedOperator<Selection, TCandidate, SelectionObservation<TCandidate>> Observed(IObservationReceiver<SelectionObservation<TCandidate>> receiver)
        {
            return new(selector, receiver);
        }
    }
}
