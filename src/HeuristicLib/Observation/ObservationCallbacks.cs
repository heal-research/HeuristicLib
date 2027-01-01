using HEAL.HeuristicLib.Analysis;
using HEAL.HeuristicLib.Execution;

namespace HEAL.HeuristicLib;

/// <summary>Passes the observations of a source to a callback.</summary>
/// <remarks>
/// It is an observation rather than an analyzer, because it derives and publishes nothing, so content such as a meta
/// algorithm that tracks its contenders can use it.
/// </remarks>
public static class ObservationCallbacks
{
    extension<TObservation>(ObservationSource<TObservation> source)
    {
        /// <summary>Creates an analyzer that passes each observation of this source to the callback.</summary>
        /// <remarks>
        /// Place it with <c>CreateRun</c> or <c>Substitute</c>. The callback runs on the thread that made the observation.
        /// It is not synchronized and can be called concurrently, including from independent runs. The caller owns any
        /// captured state and its synchronization. Exceptions propagate into execution. A configuration holding it is
        /// not serializable, as with every analyzer that holds a delegate. No run result is created.
        /// </remarks>
        public ISubstitution Observing(Action<TObservation> callback) => new CallbackAnalyzer<TObservation>(source, callback);
    }

    // Passes each observation of a source to a callback; it collects no result.
    private sealed class CallbackAnalyzer<TObservation>(ObservationSource<TObservation> source, Action<TObservation> callback)
        : SubstitutionGroup, IObservationReceiver<TObservation>
    {
        private static readonly IReadOnlyList<IParameter> Declared =
        [
            new Parameter<CallbackAnalyzer<TObservation>, Action<TObservation>>("Callback", static analyzer => analyzer.Callback,
                static (analyzer, value) => new(analyzer.Source, value)) { StopsWalk = true }
        ];

        // The wrapper that holds a placed analyzer says what it observes, so this is not a parameter.
#pragma warning disable HLib0004
        private ObservationSource<TObservation> Source { get; } = source;
#pragma warning restore HLib0004

        private Action<TObservation> Callback { get; } = callback;

        public IReadOnlyList<IParameter> GetParameters() => Declared;

        protected override IReadOnlyList<ISubstitution> CreateSubstitutions() => [Source.RecordingInto(this)];

        public Action<TObservation> CreateRecorder(RunResults results) => Callback;
    }
}
