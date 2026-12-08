using HEAL.HeuristicLib.SearchSpaces;

namespace HEAL.HeuristicLib.Tests.TestSupport.Random;

/// <summary>Records the random streams that the calls of wrapped operators receive.</summary>
/// <remarks>
/// Each call records the first draw of its generator and of that generator's first forks. Two calls with the same
/// generator repeat the fork draws, and a call whose generator is a fork that another call also makes repeats that draw.
/// Wrap operators that run beside each other, not one inside the other: a child may receive its parent's generator.
/// </remarks>
public sealed class StreamRecorder
{
    private const int RecordedForks = 8;

    private readonly List<ulong> draws = [];

    public int CallCount { get; private set; }

    public IOperator<TOperation, TCandidate> Record<TOperation, TCandidate>(IOperator<TOperation, TCandidate> childOperator)
        where TOperation : IOperation<TOperation> => new RecordingOperator<TOperation, TCandidate>(childOperator, this);

    public void Record(IRandomNumberGenerator random)
    {
        CallCount++;
        draws.Add(random.NextUInt64());
        for (var forkKey = 0; forkKey < RecordedForks; forkKey++)
            draws.Add(random.Fork(forkKey).NextUInt64());
    }

    public void ShouldHaveSeparateStreams(int expectedCalls)
    {
        CallCount.ShouldBe(expectedCalls);
        draws.Distinct().Count().ShouldBe(draws.Count);
    }

    private sealed record RecordingOperator<TOperation, TCandidate>(IOperator<TOperation, TCandidate> Child, StreamRecorder Recorder)
        : WrappingOperator<TOperation, TCandidate>(Child)
        where TOperation : IOperation<TOperation>
    {
        protected override IExecutor CreateExecutor<TSearchSpace, TProblem, TSearchState>(ResolutionScope<TCandidate, TSearchSpace, TProblem, TSearchState> scope) =>
            TOperation.Wrap<TCandidate, TSearchState, RecordingWrapper>(scope.ResolveOperator(ChildOperator), new RecordingWrapper(Recorder));
    }

    private readonly struct RecordingWrapper(StreamRecorder recorder) : IInvocationWrapper
    {
        public TResult Invoke<TInvocation, TResult>(TInvocation invocation) where TInvocation : struct, IInvocation<TResult>
        {
            recorder.Record(invocation.Random);
            return invocation.Proceed();
        }
    }
}
