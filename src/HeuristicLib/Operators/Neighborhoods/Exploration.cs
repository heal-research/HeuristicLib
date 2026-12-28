using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib;

/// <summary>Identifies going through the neighbors of a candidate when declaring an operator slot.</summary>
/// <remarks>
/// Local searches need this, while <see cref="Mutation"/> draws one random neighbor at a time. A mutator with a number of
/// mutants is a neighborhood too, see <see cref="Composition.SampledNeighborhood{TCandidate}"/>.
/// <para>
/// The neighbors are created while a search reads them. A wrapper therefore sees one call for each batch the search
/// reads, and one more call that finds the end when the search reads that far. A counter of candidates counts the
/// neighbors handed out, built or not. Every call of one exploration gets an equal random number generator, so a wrapper
/// that draws decides the same for all of its batches. Nested wrappers draw from different streams.
/// <see cref="Composition.ChoosePerInvocationOperator{TOperation, TCandidate}"/> thus chooses one neighborhood for each exploration.
/// </para>
/// </remarks>
public sealed class Exploration : IOperation<Exploration>
{
    static bool IOperation<Exploration>.IsExecutor<TCandidate, TSearchState>(IExecutor executor)
    {
        return executor is IExplorationExecutor<TCandidate>;
    }

    static IExecutor IOperation<Exploration>.Wrap<TCandidate, TSearchState, TWrapper>(IExecutor executor, TWrapper wrapper)
    {
        return new WrappedExecutor<TCandidate, TWrapper>(executor, wrapper);
    }

    static bool IOperation<Exploration>.SupportsCandidateWork => true;

    // Reads the next batch. The result is null at the end.
    private readonly struct Invocation<TCandidate>(
        Reader<TCandidate> reader, IExplorationExecutor<TCandidate> executor, IRandomNumberGenerator random)
        : IInvocation<Neighbors<TCandidate>?>
    {
        private readonly IExplorationExecutor<TCandidate> executor = executor;
        private readonly IRandomNumberGenerator random = random;

        // A fork, because the draws of a wrapper must neither differ between batches nor reach the wrapped executor.
        public IRandomNumberGenerator Random
        {
            get
            {
                reader.HasDrawingWrapper = true;
                return random.Fork("Wrapper");
            }
        }

        // The executor may have a wrapper of its own, which must not repeat the draws of this one. Without draws it gets the
        // original generator, so that a counter around a neighborhood changes nothing.
        public Neighbors<TCandidate>? Proceed(IExecutor? executor = null, IRandomNumberGenerator? random = null)
        {
            return reader.ReadNext(
                (IExplorationExecutor<TCandidate>?)executor ?? this.executor,
                random ?? (reader.HasDrawingWrapper ? this.random.Fork("Wrapped") : this.random));
        }

        public int CountCandidateWork(Neighbors<TCandidate>? result) => result?.Count ?? 0;
    }

    // Starts at the first call and then continues what it started, whatever random number generator a later call passes.
    private sealed class Reader<TCandidate>(TCandidate current, int batchSize) : IDisposable
    {
        private IExplorationExecutor<TCandidate>? started;
        private IEnumerator<Neighbors<TCandidate>>? batches;
        private bool failed;

        /// <summary>Whether the wrapper has asked for its random number generator.</summary>
        public bool HasDrawingWrapper { get; set; }

        public Neighbors<TCandidate>? ReadNext(IExplorationExecutor<TCandidate> executor, IRandomNumberGenerator random)
        {
            if (batches is not null)
                return Continue(executor, batches);

            // Nothing is handed out yet when the first batch fails, so another attempt may start over.
            var first = executor.Explore(current, batchSize, random).GetEnumerator();
            var hasBatch = false;
            try
            {
                hasBatch = first.MoveNext();
            }
            finally
            {
                if (!hasBatch)
                    first.Dispose();
            }

            if (!hasBatch)
                return null;

            (started, batches) = (executor, first);
            return first.Current;
        }

        private Neighbors<TCandidate>? Continue(IExplorationExecutor<TCandidate> executor, IEnumerator<Neighbors<TCandidate>> batches)
        {
            if (!ReferenceEquals(executor, started))
                throw new NotSupportedException("An exploration cannot change to another executor after its first batch.");

            // After a failure the enumerator would report the end, and a retry would pass off a part as the whole.
            if (failed)
                throw new InvalidOperationException("Exploring the neighbors failed after the first batch and cannot continue.");

            failed = true;
            var next = batches.MoveNext() ? batches.Current : null;
            failed = false;
            return next;
        }

        public void Dispose() => batches?.Dispose();
    }

    private sealed class WrappedExecutor<TCandidate, TWrapper>(IExecutor executor, TWrapper wrapper)
        : WrappingExecutor<IExplorationExecutor<TCandidate>, TWrapper>(executor, wrapper), IExplorationExecutor<TCandidate>
        where TWrapper : struct, IInvocationWrapper
    {
        public IEnumerable<Neighbors<TCandidate>> Explore(TCandidate current, int batchSize, IRandomNumberGenerator random)
        {
            using var reader = new Reader<TCandidate>(current, batchSize);
            while (Wrapper.Invoke<Invocation<TCandidate>, Neighbors<TCandidate>?>(new(reader, Executor, random))
                is Neighbors<TCandidate> neighbors)
                yield return neighbors;
        }
    }
}
