using System.Runtime.CompilerServices;
using HEAL.HeuristicLib.Algorithms;
using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Execution;

namespace HEAL.HeuristicLib.Composition;

/// <summary>
/// Runs its algorithms in order and repeats them, each one continuing from the last state of the one before.
/// </summary>
/// <remarks>
/// Every turn resolves its algorithm in a new child scope, so private executor data such as terminator counts restarts
/// each turn. Share a configuration through <c>Sharing</c> on the Cycle to keep one executor for it across turns.
/// </remarks>
[Configuration("CycleAlgorithm")]
public record CycleAlgorithm<TCandidate, TSearchState>
    : Algorithm<CycleAlgorithm<TCandidate, TSearchState>, TCandidate, TSearchState>
    where TSearchState : class, ISearchState
{
    /// <summary>The algorithms of one cycle, in the order they run. At least one is required.</summary>
    public ValueArray<IAlgorithm<TCandidate, TSearchState>> Algorithms { get; init; }

    public static ListParameter<CycleAlgorithm<TCandidate, TSearchState>, IAlgorithm<TCandidate, TSearchState>> AlgorithmsParameter { get; } =
        new(nameof(Algorithms), static cycle => cycle.Algorithms, static (cycle, value) => cycle with { Algorithms = value.ToValueArray() });

    public static Parameter<CycleAlgorithm<TCandidate, TSearchState>, int?> MaximumCyclesParameter { get; } =
        new(nameof(MaximumCycles), static cycle => cycle.MaximumCycles, static (cycle, value) => cycle with { MaximumCycles = value });

    public static IReadOnlyList<IParameter> Parameters { get; } = [AlgorithmsParameter, MaximumCyclesParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    protected override void Validate(ValidationContext context)
    {
        base.Validate(context);
        context.Require(Algorithms.Count > 0, AlgorithmsParameter, "must not be empty");
    }

    /// <summary>
    /// Gets the cycle limit, or <see langword="null"/> for unlimited cycling. The expected value is positive.
    /// </summary>
    /// <remarks>
    /// A nonpositive limit runs no cycles. Without a limit, algorithms that yield no states cycle until the run is canceled.
    /// </remarks>
    public int? MaximumCycles { get; init; }

    public CycleAlgorithm(IReadOnlyList<IAlgorithm<TCandidate, TSearchState>> algorithms)
    {
        Algorithms = algorithms.ToValueArray();
    }

    protected override IAlgorithmExecutor<TSearchState> CreateExecutor<TSearchSpace, TProblem>(
        ResolutionScope<TCandidate, TSearchSpace, TProblem, TSearchState> scope)
    {
        return new Executor<TSearchSpace, TProblem>(scope, Algorithms, MaximumCycles, scope.Problem);
    }

    private sealed class Executor<TSearchSpace, TProblem>
        : AlgorithmExecutor<TSearchState>
        where TSearchSpace : class, ISearchSpace<TCandidate>
        where TProblem : class, IProblem<TCandidate, TSearchSpace>
    {
        private readonly ResolutionScope scope;
        private readonly TProblem problem;
        private ImmutableArray<IAlgorithm<TCandidate, TSearchState>> Algorithms { get; }
        private int? MaximumCycles { get; }

        public Executor(ResolutionScope scope, IReadOnlyList<IAlgorithm<TCandidate, TSearchState>> algorithms, int? maximumCycles, TProblem problem)
        {
            this.scope = scope;
            this.problem = problem;
            Algorithms = algorithms.ToImmutableArray();
            MaximumCycles = maximumCycles;
        }

        public override async IAsyncEnumerable<TSearchState> RunStreamingAsync(IRandomNumberGenerator random, TSearchState? initialState = null, [EnumeratorCancellation] CancellationToken ct = default)
        {
            var state = initialState;

            var cycleCountGenerator = MaximumCycles.HasValue
                ? Enumerable.Range(0, Math.Max(0, MaximumCycles.Value))
                : Enumerable.InfiniteSequence(0, 1);

            foreach (var cycleCount in cycleCountGenerator)
            {
                ct.ThrowIfCancellationRequested();
                var cycleRng = random.Fork(cycleCount);
                foreach (var (algorithm, algorithmIndex) in Algorithms.Select((a, i) => (a, i)))
                {
                    ct.ThrowIfCancellationRequested();
                    var algorithmRng = cycleRng.Fork(algorithmIndex);
                    var algorithmExecutor = scope.CreateChildScope().Resolve<TCandidate, TSearchSpace, TProblem, TSearchState>(algorithm, problem);

                    await foreach (var newState in algorithmExecutor.RunStreamingAsync(algorithmRng, state, ct))
                    {
                        state = newState;
                        yield return newState;
                    }
                }
            }
        }
    }
}

public static class CycleAlgorithm
{
    public static CycleAlgorithm<TCandidate, TSearchState> Create<TCandidate, TSearchState>(
        params IReadOnlyList<IAlgorithm<TCandidate, TSearchState>> algorithms)
        where TSearchState : class, ISearchState => new([.. algorithms]);

    public static CycleAlgorithm<TCandidate, TSearchState> Create<TCandidate, TSearchState>(
        IReadOnlyList<IAlgorithm<TCandidate, TSearchState>> algorithms, int? maximumCycles)
        where TSearchState : class, ISearchState => new([.. algorithms]) { MaximumCycles = maximumCycles };
}

public static class CycleAlgorithmExtensions
{
    extension<TCandidate, TSearchState>(IAlgorithm<TCandidate, TSearchState> algorithm)
        where TSearchState : class, ISearchState
    {
        /// <summary>Takes turns with other algorithms. On a cycle without a limit they are added to its list.</summary>
        /// <remarks>
        /// A cycle without a limit never hands over, so algorithms after it would not run. A cycle with a limit runs all its
        /// cycles as one turn of the new cycle.
        /// </remarks>
        public CycleAlgorithm<TCandidate, TSearchState> CycleWith(params IReadOnlyList<IAlgorithm<TCandidate, TSearchState>> followingAlgorithms) =>
            algorithm.CycleWith(followingAlgorithms, maximumCycles: null);

        /// <summary>Takes turns with another algorithm for the given number of cycles. It joins a cycle without a limit.</summary>
        public CycleAlgorithm<TCandidate, TSearchState> CycleWith(IAlgorithm<TCandidate, TSearchState> followingAlgorithm, int? maximumCycles) =>
            algorithm.CycleWith([followingAlgorithm], maximumCycles);

        /// <summary>Takes turns with other algorithms for the given number of cycles. They join a cycle without a limit.</summary>
        public CycleAlgorithm<TCandidate, TSearchState> CycleWith(IReadOnlyList<IAlgorithm<TCandidate, TSearchState>> followingAlgorithms, int? maximumCycles) =>
            algorithm is CycleAlgorithm<TCandidate, TSearchState> { MaximumCycles: null } cycle
                ? cycle with { Algorithms = [.. cycle.Algorithms, .. followingAlgorithms], MaximumCycles = maximumCycles }
                : CycleAlgorithm.Create([algorithm, .. followingAlgorithms], maximumCycles);
    }
}
