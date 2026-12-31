using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.Composition;

/// <summary>Runs the child and then always refines the candidates it returns.</summary>
[Configuration("RefinedOperator")]
public sealed record RefinedOperator<TOperation, TCandidate> : WrappingOperator<TOperation, TCandidate>, ISequentialOperator
    where TOperation : ICandidateOperation<TOperation>
{
    public RefinedOperator(IOperator<TOperation, TCandidate> childOperator, IOperator<Refinement, TCandidate> refiner) : base(childOperator)
    {
        Refiner = refiner;
    }

    /// <summary>Runs once on the complete result of every call.</summary>
    public IOperator<Refinement, TCandidate> Refiner { get; init; }

    public static Parameter<RefinedOperator<TOperation, TCandidate>, IOperator<Refinement, TCandidate>> RefinerParameter { get; } =
        new(nameof(Refiner), static owner => owner.Refiner, static (owner, value) => owner with { Refiner = value });

    public new static IReadOnlyList<IParameter> Parameters { get; } = [RefinerParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    public IReadOnlyList<IOperator> Stages => [ChildOperator, Refiner];

    public override bool? Ensures(ICandidateInvariant<TCandidate> invariant) => OperatorContractComposition.EnsuresInSequence(Stages, invariant);

    public override bool Restores(ICandidateInvariant<TCandidate> invariant) => OperatorContractComposition.RestoresInSequence(Stages, invariant);

    public override ValueArray<ICandidateInvariant<TCandidate>> Requires => OperatorContractComposition.RequiresInSequence<TCandidate>(Stages);

    protected override IExecutor CreateExecutor<TSearchSpace, TProblem, TSearchState>(ResolutionScope<TCandidate, TSearchSpace, TProblem, TSearchState> scope) =>
        TOperation.Wrap<TCandidate, TSearchState, RefinementWrapper>(scope.ResolveOperator(ChildOperator), new RefinementWrapper(scope.Resolve(Refiner), scope.CancellationToken));

    private readonly struct RefinementWrapper(IRefinementExecutor<TCandidate> refiner, CancellationToken cancellationToken) : IInvocationWrapper
    {
        public TResult Invoke<TInvocation, TResult>(TInvocation invocation) where TInvocation : struct, IInvocation<TResult>
        {
            cancellationToken.ThrowIfCancellationRequested();
            // A candidate operation returns its candidates as a read-only list.
            var candidates = (IReadOnlyList<TCandidate>)(object)invocation.Proceed(random: invocation.Random.Fork(nameof(ChildOperator)))!;
            cancellationToken.ThrowIfCancellationRequested();
            return (TResult)(object)refiner.Refine(candidates, invocation.Random.Fork(nameof(Refiner)));
        }
    }
}

public static class RefinedOperator
{
    public static RefinedOperator<TOperation, TCandidate> Create<TOperation, TCandidate>(IOperator<TOperation, TCandidate> childOperator, IOperator<Refinement, TCandidate> refiner)
        where TOperation : ICandidateOperation<TOperation> => new(childOperator, refiner);
}

public static class RefinedOperatorExtensions
{
    extension<TOperation, TCandidate>(IOperator<TOperation, TCandidate> source)
        where TOperation : ICandidateOperation<TOperation>
    {
        /// <summary>Refines the candidates that every call returns.</summary>
        public RefinedOperator<TOperation, TCandidate> TransformWith(IOperator<Refinement, TCandidate> refiner) => RefinedOperator.Create(source, refiner);
    }
}
