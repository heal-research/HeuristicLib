using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.Composition;

/// <summary>Crosses parents and then always refines the result.</summary>
/// <param name="SourceCrossover">Supplies the candidates.</param>
/// <param name="Refiner">Runs once on every complete result.</param>
[Configuration("RefinedCrossover")]
public sealed record RefinedCrossover<TCandidate>(
    IOperator<Crossover, TCandidate> SourceCrossover,
    IOperator<Refinement, TCandidate> Refiner)
    : Operator<Crossover, TCandidate>, IOperatorContract<TCandidate>, ISequentialOperator
{
    public static Parameter<RefinedCrossover<TCandidate>, IOperator<Crossover, TCandidate>> SourceCrossoverParameter { get; } =
        new(nameof(SourceCrossover), static owner => owner.SourceCrossover, static (owner, value) => owner with { SourceCrossover = value });

    public static Parameter<RefinedCrossover<TCandidate>, IOperator<Refinement, TCandidate>> RefinerParameter { get; } =
        new(nameof(Refiner), static owner => owner.Refiner, static (owner, value) => owner with { Refiner = value });

    public static IReadOnlyList<IParameter> Parameters { get; } = [SourceCrossoverParameter, RefinerParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    public IReadOnlyList<IOperator> Stages => [SourceCrossover, Refiner];

    public bool? Ensures(ICandidateInvariant<TCandidate> invariant) => OperatorContractComposition.EnsuresInSequence(Stages, invariant);

    public bool Restores(ICandidateInvariant<TCandidate> invariant) => OperatorContractComposition.RestoresInSequence(Stages, invariant);

    public ValueArray<ICandidateInvariant<TCandidate>> Requires => OperatorContractComposition.RequiresInSequence<TCandidate>(Stages);

    protected override IExecutor CreateExecutor<TSearchSpace, TProblem, TSearchState>(ResolutionScope<TCandidate, TSearchSpace, TProblem, TSearchState> scope) =>
        new Executor(scope.Resolve(SourceCrossover), scope.Resolve(Refiner));

    private sealed class Executor(ICrossoverExecutor<TCandidate> source, IRefinementExecutor<TCandidate> refiner) : CrossoverExecutor<TCandidate>
    {
        public override IReadOnlyList<TCandidate> Cross(IReadOnlyList<Parents<TCandidate>> parents, IRandomNumberGenerator random) =>
            refiner.Refine(source.Cross(parents, random.Fork(nameof(SourceCrossover))), random.Fork(nameof(Refiner)));
    }
}

public static class RefinedCrossover
{
    public static RefinedCrossover<TCandidate> Create<TCandidate>(IOperator<Crossover, TCandidate> crossover, IOperator<Refinement, TCandidate> refiner) => new(crossover, refiner);
}

public static class RefinedCrossoverExtensions
{
    extension<TCandidate>(IOperator<Crossover, TCandidate> crossover)
    {
        /// <summary>Refines the offspring of every call.</summary>
        public RefinedCrossover<TCandidate> TransformWith(IOperator<Refinement, TCandidate> refiner) => RefinedCrossover.Create(crossover, refiner);
    }
}
