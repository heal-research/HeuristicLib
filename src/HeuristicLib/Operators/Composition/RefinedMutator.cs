using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.Composition;

/// <summary>Mutates parents and then always refines the result.</summary>
/// <param name="SourceMutator">Supplies the candidates.</param>
/// <param name="Refiner">Runs once on every complete result.</param>
[Configuration("RefinedMutator")]
public sealed record RefinedMutator<TCandidate>(
    IOperator<Mutation, TCandidate> SourceMutator,
    IOperator<Refinement, TCandidate> Refiner)
    : Operator<Mutation, TCandidate>, IOperatorContract<TCandidate>, ISequentialOperator
{
    public static Parameter<RefinedMutator<TCandidate>, IOperator<Mutation, TCandidate>> SourceMutatorParameter { get; } =
        new(nameof(SourceMutator), static owner => owner.SourceMutator, static (owner, value) => owner with { SourceMutator = value });

    public static Parameter<RefinedMutator<TCandidate>, IOperator<Refinement, TCandidate>> RefinerParameter { get; } =
        new(nameof(Refiner), static owner => owner.Refiner, static (owner, value) => owner with { Refiner = value });

    public static IReadOnlyList<IParameter> Parameters { get; } = [SourceMutatorParameter, RefinerParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    public IReadOnlyList<IOperator> Stages => [SourceMutator, Refiner];

    public bool? Ensures(ICandidateInvariant<TCandidate> invariant) => OperatorContractComposition.EnsuresInSequence(Stages, invariant);

    public bool Restores(ICandidateInvariant<TCandidate> invariant) => OperatorContractComposition.RestoresInSequence(Stages, invariant);

    public ValueArray<ICandidateInvariant<TCandidate>> Requires => OperatorContractComposition.RequiresInSequence<TCandidate>(Stages);

    protected override IExecutor CreateExecutor<TSearchSpace, TProblem, TSearchState>(ResolutionScope<TCandidate, TSearchSpace, TProblem, TSearchState> scope) =>
        new Executor(scope.Resolve(SourceMutator), scope.Resolve(Refiner));

    private sealed class Executor(IMutationExecutor<TCandidate> source, IRefinementExecutor<TCandidate> refiner) : MutationExecutor<TCandidate>
    {
        public override IReadOnlyList<TCandidate> Mutate(IReadOnlyList<TCandidate> parents, IRandomNumberGenerator random) =>
            refiner.Refine(source.Mutate(parents, random.Fork(nameof(SourceMutator))), random.Fork(nameof(Refiner)));
    }
}

public static class RefinedMutator
{
    public static RefinedMutator<TCandidate> Create<TCandidate>(IOperator<Mutation, TCandidate> mutator, IOperator<Refinement, TCandidate> refiner) => new(mutator, refiner);
}

public static class RefinedMutatorExtensions
{
    extension<TCandidate>(IOperator<Mutation, TCandidate> mutator)
    {
        /// <summary>Refines the mutated candidates of every call.</summary>
        public RefinedMutator<TCandidate> TransformWith(IOperator<Refinement, TCandidate> refiner) => RefinedMutator.Create(mutator, refiner);
    }
}
