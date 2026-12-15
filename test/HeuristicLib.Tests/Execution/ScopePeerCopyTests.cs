using HEAL.HeuristicLib.Execution;

namespace HEAL.HeuristicLib.Tests.ExecutionInfrastructure;

public sealed class ScopePeerCopyTests
{
    [Fact]
    public void RootPeersResolveTheOriginalRunsResults_AlsoWhenFirstRequestedOnThePeer()
    {
        var result = new HEAL.HeuristicLib.Inspection.Counter();
        var root = ResolutionScope.Create();
        var peer = root.CreatePeerScope(static _ => null);
        var accumulator = peer.Resolve(result);
        accumulator.IncrementBy(3);

        root.Resolve(result).ShouldBeSameAs(accumulator);
        peer.Results.Result(result).ShouldBeSameAs(accumulator);
        root.Results.Result(result).CurrentCount.ShouldBe(3);
        root.CreatePeerScope(static _ => throw new InvalidOperationException("Results must not be captured"))
            .Resolve(result).ShouldBeSameAs(accumulator);
    }

    [Fact]
    public void CaptureIsImmediate_RestorationIsLazy_AndUnresolvedPeersCanBeCopiedAgain()
    {
        var configuration = new CounterConfiguration();
        var scope = ResolutionScope.Create();
        var original = scope.Resolve(configuration);
        original.Next().ShouldBe(1);
        var peer = scope.CreatePeerScope(CaptureCounter);
        var secondPeer = peer.CreatePeerScope(CaptureCounter);
        original.Next().ShouldBe(2);
        peer.Resolve(configuration).Next().ShouldBe(2);
        peer.Resolve(configuration).Next().ShouldBe(3);
        secondPeer.Resolve(configuration).Next().ShouldBe(2);
        original.Next().ShouldBe(3);
    }

    [Fact]
    public void NonCapturedNodesRebuild_WhileAncestorSharedNodesRemainShared()
    {
        var configuration = new CounterConfiguration();
        var parent = ResolutionScope.Create();
        var child = parent.CreateChildScope();
        child.Resolve(configuration).Next().ShouldBe(1);
        child.CreatePeerScope(static _ => null).Resolve(configuration).Next().ShouldBe(1);
        var shared = new CounterConfiguration();
        parent.Share(shared);
        var incumbent = child.Resolve(shared);
        incumbent.Next().ShouldBe(1);
        var peer = child.CreatePeerScope(CaptureCounter);
        peer.Resolve(shared).ShouldBeSameAs(incumbent);
        peer.Resolve(shared).Next().ShouldBe(2);
        peer.Results.ShouldBeSameAs(child.Results);
    }

    [Fact]
    public void AllCapturesAreInstalledBeforeAParentRestoresItsChildren()
    {
        var child = new CounterConfiguration();
        var parent = new CounterConfiguration(child);
        var scope = ResolutionScope.Create();
        var original = scope.Resolve(parent);
        original.Next().ShouldBe(1);
        var peer = scope.CreatePeerScope(CaptureCounter);
        original.Next().ShouldBe(2);
        var copied = peer.Resolve(parent);
        copied.Next().ShouldBe(2);
        peer.Resolve(child).Next().ShouldBe(3);
        scope.Resolve(child).Next().ShouldBe(3);
    }

    [Fact]
    public void FailedCaptureDoesNotPoisonTheSourceScope()
    {
        var configuration = new CounterConfiguration();
        var scope = ResolutionScope.Create();
        var original = scope.Resolve(configuration);
        Should.Throw<InvalidOperationException>(() => scope.CreatePeerScope(static _ => throw new InvalidOperationException("capture")));
        original.Next().ShouldBe(1);
        scope.Resolve(configuration).ShouldBeSameAs(original);
    }

    private static Func<ResolutionScope, IExecutionNode>? CaptureCounter(IExecutionNode node) =>
        node is Counter counter ? counter.Capture() : null;

    private sealed class CounterConfiguration(CounterConfiguration? child = null) : IConfigurationNode<Counter>
    {
        public Counter CreateExecutionNode(ResolutionScope scope) => new(child, child is null ? null : scope.Resolve(child));
    }

    private sealed class Counter(CounterConfiguration? childConfiguration, Counter? child, int initialCount = 0) : IExecutionNode
    {
        private int count = initialCount;
        public int Next() => child?.Next() ?? ++count;
        public Func<ResolutionScope, IExecutionNode> Capture()
        {
            var captured = count;
            return scope => new Counter(childConfiguration, childConfiguration is null ? null : scope.Resolve(childConfiguration), captured);
        }
    }
}
