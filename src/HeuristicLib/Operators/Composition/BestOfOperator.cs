using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.Composition;

/// <summary>Runs the child several times on the same input and keeps the best candidate for each item.</summary>
/// <remarks>
/// <para>
/// A later candidate replaces an earlier one only when it is better by the problem's total objective order, or dominates it
/// where there is none. Each trial draws from its own random stream.
/// </para>
/// <para>
/// Every trial evaluates all its candidates, and the algorithm evaluates the kept ones again. Share one caching evaluator
/// with the algorithm to turn those into cache hits. One trial evaluates nothing.
/// </para>
/// </remarks>
[Configuration("BestOfOperator")]
public sealed record BestOfOperator<TOperation, TCandidate> : WrappingOperator<TOperation, TCandidate>
    where TOperation : ICandidateOperation<TOperation>
{
    public BestOfOperator(IOperator<TOperation, TCandidate> childOperator, int trials) : base(childOperator)
    {
        Trials = trials;
    }

    /// <summary>How often the child runs for each call. Validation rejects zero or less.</summary>
    public int Trials { get; init; }

    /// <summary>Evaluates the candidates that are compared.</summary>
    public IOperator<Evaluation, TCandidate> Evaluator { get; init; } = new ProblemEvaluator<TCandidate>();

    public static Parameter<BestOfOperator<TOperation, TCandidate>, int> TrialsParameter { get; } =
        new(nameof(Trials), static owner => owner.Trials, static (owner, value) => owner with { Trials = value });

    public static Parameter<BestOfOperator<TOperation, TCandidate>, IOperator<Evaluation, TCandidate>> EvaluatorParameter { get; } =
        new(nameof(Evaluator), static owner => owner.Evaluator, static (owner, value) => owner with { Evaluator = value });

    public new static IReadOnlyList<IParameter> Parameters { get; } = [TrialsParameter, EvaluatorParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    protected override void Validate(ValidationContext context)
    {
        base.Validate(context);
        context.Require(Trials > 0, TrialsParameter, "must be positive");
    }

    protected override IExecutor CreateExecutor<TSearchSpace, TProblem, TSearchState>(ResolutionScope<TCandidate, TSearchSpace, TProblem, TSearchState> scope) =>
        TOperation.Wrap<TCandidate, TSearchState, BestOfWrapper>(scope.ResolveOperator(ChildOperator),
            new BestOfWrapper(Trials, scope.Resolve(Evaluator), scope.Problem.Objective, scope.CancellationToken));

    private readonly struct BestOfWrapper(int trials, IEvaluationExecutor<TCandidate> evaluator, ObjectiveDirections objective, CancellationToken cancellationToken) : IInvocationWrapper
    {
        public TResult Invoke<TInvocation, TResult>(TInvocation invocation) where TInvocation : struct, IInvocation<TResult>
        {
            cancellationToken.ThrowIfCancellationRequested();
            var first = invocation.Proceed(random: invocation.Random.Fork(0).Fork(nameof(ChildOperator)));
            if (trials <= 1)
                return first;

            // A candidate operation returns its candidates as a read-only list.
            var candidates = ((IReadOnlyList<TCandidate>)(object)first!).ToArray();
            if (candidates.Length == 0)
                return first;

            var qualities = evaluator.Evaluate(candidates, invocation.Random.Fork(0).Fork(nameof(Evaluator))).ToArray();
            for (var trial = 1; trial < trials; trial++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var random = invocation.Random.Fork(trial);
                var others = (IReadOnlyList<TCandidate>)(object)invocation.Proceed(random: random.Fork(nameof(ChildOperator)))!;
                if (others.Count != candidates.Length)
                    throw new InvalidOperationException($"The operator returned {others.Count} candidates in one trial and {candidates.Length} in another. Comparing trials needs one candidate per item.");

                var otherQualities = evaluator.Evaluate(others, random.Fork(nameof(Evaluator)));
                for (var i = 0; i < candidates.Length; i++)
                {
                    if (otherQualities[i].IsBetterThan(qualities[i], objective))
                        (candidates[i], qualities[i]) = (others[i], otherQualities[i]);
                }
            }

            return (TResult)(object)candidates;
        }
    }
}

public static class BestOfOperator
{
    public static BestOfOperator<TOperation, TCandidate> Create<TOperation, TCandidate>(IOperator<TOperation, TCandidate> childOperator, int trials)
        where TOperation : ICandidateOperation<TOperation> => new(childOperator, trials);

    public static BestOfOperator<TOperation, TCandidate> Create<TOperation, TCandidate>(IOperator<TOperation, TCandidate> childOperator, int trials, IOperator<Evaluation, TCandidate> evaluator)
        where TOperation : ICandidateOperation<TOperation> => new(childOperator, trials) { Evaluator = evaluator };
}

public static class BestOfOperatorExtensions
{
    extension<TOperation, TCandidate>(IOperator<TOperation, TCandidate> source)
        where TOperation : ICandidateOperation<TOperation>
    {
        /// <summary>Runs the operator several times for each call and keeps the best candidate for each item.</summary>
        public BestOfOperator<TOperation, TCandidate> BestOf(int trials) => BestOfOperator.Create(source, trials);

        /// <summary>Runs the operator several times for each call and keeps the candidate for each item that the evaluator rates best.</summary>
        public BestOfOperator<TOperation, TCandidate> BestOf(int trials, IOperator<Evaluation, TCandidate> evaluator) => BestOfOperator.Create(source, trials, evaluator);
    }
}
