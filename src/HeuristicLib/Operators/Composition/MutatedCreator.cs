using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.Composition;

/// <summary>Creates candidates and then always mutates the result.</summary>
/// <param name="SourceCreator">Supplies the candidates.</param>
/// <param name="Mutator">Runs once on every complete result.</param>
[Configuration("MutatedCreator")]
public sealed record MutatedCreator<TCandidate>(
    IOperator<Creation, TCandidate> SourceCreator,
    IOperator<Mutation, TCandidate> Mutator)
    : Operator<Creation, TCandidate>, IOperatorContract<TCandidate>, ISequentialOperator
{
    public static Parameter<MutatedCreator<TCandidate>, IOperator<Creation, TCandidate>> SourceCreatorParameter { get; } =
        new(nameof(SourceCreator), static owner => owner.SourceCreator, static (owner, value) => owner with { SourceCreator = value });

    public static Parameter<MutatedCreator<TCandidate>, IOperator<Mutation, TCandidate>> MutatorParameter { get; } =
        new(nameof(Mutator), static owner => owner.Mutator, static (owner, value) => owner with { Mutator = value });

    public static IReadOnlyList<IParameter> Parameters { get; } = [SourceCreatorParameter, MutatorParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    public IReadOnlyList<IOperator> Stages => [SourceCreator, Mutator];

    public bool? Ensures(ICandidateInvariant<TCandidate> invariant) => OperatorContractComposition.EnsuresInSequence(Stages, invariant);

    public bool Restores(ICandidateInvariant<TCandidate> invariant) => OperatorContractComposition.RestoresInSequence(Stages, invariant);

    public ValueArray<ICandidateInvariant<TCandidate>> Requires => OperatorContractComposition.RequiresInSequence<TCandidate>(Stages);

    protected override IExecutor CreateExecutor<TSearchSpace, TProblem, TSearchState>(ResolutionScope<TCandidate, TSearchSpace, TProblem, TSearchState> scope) =>
        new Executor(scope.Resolve(SourceCreator), scope.Resolve(Mutator));

    private sealed class Executor(ICreationExecutor<TCandidate> source, IMutationExecutor<TCandidate> mutator) : CreationExecutor<TCandidate>
    {
        public override IReadOnlyList<TCandidate> Create(int count, IRandomNumberGenerator random) =>
            mutator.Mutate(source.Create(count, random.Fork(nameof(SourceCreator))), random.Fork(nameof(Mutator)));
    }
}

public static class MutatedCreator
{
    public static MutatedCreator<TCandidate> Create<TCandidate>(IOperator<Creation, TCandidate> creator, IOperator<Mutation, TCandidate> mutator) => new(creator, mutator);
}

public static class MutatedCreatorExtensions
{
    extension<TCandidate>(IOperator<Creation, TCandidate> creator)
    {
        /// <summary>Mutates the created candidates of every call.</summary>
        public MutatedCreator<TCandidate> TransformWith(IOperator<Mutation, TCandidate> mutator) => MutatedCreator.Create(creator, mutator);
    }
}
