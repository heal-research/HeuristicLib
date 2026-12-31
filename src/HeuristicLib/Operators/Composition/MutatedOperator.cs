using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.Composition;

/// <summary>Runs the child and then always mutates the candidates it returns.</summary>
[Configuration("MutatedOperator")]
public sealed record MutatedOperator<TOperation, TCandidate> : WrappingOperator<TOperation, TCandidate>, ISequentialOperator
    where TOperation : ICandidateOperation<TOperation>
{
    public MutatedOperator(IOperator<TOperation, TCandidate> childOperator, IOperator<Mutation, TCandidate> mutator) : base(childOperator)
    {
        Mutator = mutator;
    }

    /// <summary>Runs once on the complete result of every call.</summary>
    public IOperator<Mutation, TCandidate> Mutator { get; init; }

    public static Parameter<MutatedOperator<TOperation, TCandidate>, IOperator<Mutation, TCandidate>> MutatorParameter { get; } =
        new(nameof(Mutator), static owner => owner.Mutator, static (owner, value) => owner with { Mutator = value });

    public new static IReadOnlyList<IParameter> Parameters { get; } = [MutatorParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    public IReadOnlyList<IOperator> Stages => [ChildOperator, Mutator];

    public override bool? Ensures(ICandidateInvariant<TCandidate> invariant) => OperatorContractComposition.EnsuresInSequence(Stages, invariant);

    public override bool Restores(ICandidateInvariant<TCandidate> invariant) => OperatorContractComposition.RestoresInSequence(Stages, invariant);

    public override ValueArray<ICandidateInvariant<TCandidate>> Requires => OperatorContractComposition.RequiresInSequence<TCandidate>(Stages);

    protected override IExecutor CreateExecutor<TSearchSpace, TProblem, TSearchState>(ResolutionScope<TCandidate, TSearchSpace, TProblem, TSearchState> scope) =>
        TOperation.Wrap<TCandidate, TSearchState, MutationWrapper>(scope.ResolveOperator(ChildOperator), new MutationWrapper(scope.Resolve(Mutator), scope.CancellationToken));

    private readonly struct MutationWrapper(IMutationExecutor<TCandidate> mutator, CancellationToken cancellationToken) : IInvocationWrapper
    {
        public TResult Invoke<TInvocation, TResult>(TInvocation invocation) where TInvocation : struct, IInvocation<TResult>
        {
            cancellationToken.ThrowIfCancellationRequested();
            // A candidate operation returns its candidates as a read-only list.
            var candidates = (IReadOnlyList<TCandidate>)(object)invocation.Proceed(random: invocation.Random.Fork(nameof(ChildOperator)))!;
            cancellationToken.ThrowIfCancellationRequested();
            return (TResult)(object)mutator.Mutate(candidates, invocation.Random.Fork(nameof(Mutator)));
        }
    }
}

public static class MutatedOperator
{
    public static MutatedOperator<TOperation, TCandidate> Create<TOperation, TCandidate>(IOperator<TOperation, TCandidate> childOperator, IOperator<Mutation, TCandidate> mutator)
        where TOperation : ICandidateOperation<TOperation> => new(childOperator, mutator);
}

public static class MutatedOperatorExtensions
{
    extension<TOperation, TCandidate>(IOperator<TOperation, TCandidate> source)
        where TOperation : ICandidateOperation<TOperation>
    {
        /// <summary>Mutates the candidates that every call returns.</summary>
        public MutatedOperator<TOperation, TCandidate> TransformWith(IOperator<Mutation, TCandidate> mutator) => MutatedOperator.Create(source, mutator);
    }
}
