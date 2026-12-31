using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.Composition;

/// <summary>Creates candidates and then always refines the result.</summary>
/// <param name="SourceCreator">Supplies the candidates.</param>
/// <param name="Refiner">Runs once on every complete result.</param>
[Configuration("RefinedCreator")]
public sealed record RefinedCreator<TCandidate>(
    IOperator<Creation, TCandidate> SourceCreator,
    IOperator<Refinement, TCandidate> Refiner)
    : Operator<Creation, TCandidate>, IOperatorContract<TCandidate>, ISequentialOperator
{
    public static Parameter<RefinedCreator<TCandidate>, IOperator<Creation, TCandidate>> SourceCreatorParameter { get; } =
        new(nameof(SourceCreator), static owner => owner.SourceCreator, static (owner, value) => owner with { SourceCreator = value });

    public static Parameter<RefinedCreator<TCandidate>, IOperator<Refinement, TCandidate>> RefinerParameter { get; } =
        new(nameof(Refiner), static owner => owner.Refiner, static (owner, value) => owner with { Refiner = value });

    public static IReadOnlyList<IParameter> Parameters { get; } = [SourceCreatorParameter, RefinerParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    public IReadOnlyList<IOperator> Stages => [SourceCreator, Refiner];

    public bool? Ensures(ICandidateInvariant<TCandidate> invariant) => OperatorContractComposition.EnsuresInSequence(Stages, invariant);

    public bool Restores(ICandidateInvariant<TCandidate> invariant) => OperatorContractComposition.RestoresInSequence(Stages, invariant);

    public ValueArray<ICandidateInvariant<TCandidate>> Requires => OperatorContractComposition.RequiresInSequence<TCandidate>(Stages);

    protected override IExecutor CreateExecutor<TSearchSpace, TProblem, TSearchState>(ResolutionScope<TCandidate, TSearchSpace, TProblem, TSearchState> scope) =>
        new Executor(scope.Resolve(SourceCreator), scope.Resolve(Refiner));

    private sealed class Executor(ICreationExecutor<TCandidate> source, IRefinementExecutor<TCandidate> refiner) : CreationExecutor<TCandidate>
    {
        public override IReadOnlyList<TCandidate> Create(int count, IRandomNumberGenerator random) =>
            refiner.Refine(source.Create(count, random.Fork(nameof(SourceCreator))), random.Fork(nameof(Refiner)));
    }
}

public static class RefinedCreator
{
    public static RefinedCreator<TCandidate> Create<TCandidate>(IOperator<Creation, TCandidate> creator, IOperator<Refinement, TCandidate> refiner) => new(creator, refiner);
}

public static class RefinedCreatorExtensions
{
    extension<TCandidate>(IOperator<Creation, TCandidate> creator)
    {
        /// <summary>Refines the created candidates of every call.</summary>
        public RefinedCreator<TCandidate> TransformWith(IOperator<Refinement, TCandidate> refiner) => RefinedCreator.Create(creator, refiner);
    }
}
