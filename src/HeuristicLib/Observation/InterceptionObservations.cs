using HEAL.HeuristicLib.Analysis;

namespace HEAL.HeuristicLib;

public static class InterceptionObservations
{
    extension<TCandidate, TSearchState>(IOperator<Interception<TSearchState>, TCandidate> interceptor)
        where TSearchState : class, ISearchState
    {
        /// <summary>The observations of this interceptor's successful calls.</summary>
        public InvocationSource<Interception<TSearchState>, TCandidate, InterceptionObservation<TCandidate, TSearchState>> Invocations =>
            ObservationSource.Create<Interception<TSearchState>, TCandidate, InterceptionObservation<TCandidate, TSearchState>>(interceptor);

        /// <summary>Records this interceptor's successful calls into the receiver, wherever this configuration is placed.</summary>
        public ObservedOperator<Interception<TSearchState>, TCandidate, InterceptionObservation<TCandidate, TSearchState>> Observed(IObservationReceiver<InterceptionObservation<TCandidate, TSearchState>> receiver)
        {
            return new(interceptor, receiver);
        }
    }
}
