using HEAL.HeuristicLib.Analysis;

namespace HEAL.HeuristicLib;

public static class EvaluationObservations
{
    extension<TCandidate>(IOperator<Evaluation, TCandidate> evaluator)
    {
        /// <summary>The observations of this evaluator's successful calls.</summary>
        public InvocationSource<Evaluation, TCandidate, EvaluationObservation<TCandidate>> Invocations =>
            ObservationSource.Create<Evaluation, TCandidate, EvaluationObservation<TCandidate>>(evaluator);

        /// <summary>Records this evaluator's successful calls into the receiver, wherever this configuration is placed.</summary>
        public ObservedOperator<Evaluation, TCandidate, EvaluationObservation<TCandidate>> Observed(IObservationReceiver<EvaluationObservation<TCandidate>> receiver)
        {
            return new(evaluator, receiver);
        }
    }
}
