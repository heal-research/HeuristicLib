using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.Composition;

/// <summary>Crosses parents and then always mutates the result.</summary>
/// <param name="SourceCrossover">Supplies the candidates.</param>
/// <param name="Mutator">Runs once on every complete result.</param>
[Configuration("MutatedCrossover")]
public sealed record MutatedCrossover<TCandidate>(
    IOperator<Crossover, TCandidate> SourceCrossover,
    IOperator<Mutation, TCandidate> Mutator)
    : Operator<Crossover, TCandidate>, IOperatorContract<TCandidate>, ISequentialOperator
{
    public static Parameter<MutatedCrossover<TCandidate>, IOperator<Crossover, TCandidate>> SourceCrossoverParameter { get; } =
        new(nameof(SourceCrossover), static owner => owner.SourceCrossover, static (owner, value) => owner with { SourceCrossover = value });

    public static Parameter<MutatedCrossover<TCandidate>, IOperator<Mutation, TCandidate>> MutatorParameter { get; } =
        new(nameof(Mutator), static owner => owner.Mutator, static (owner, value) => owner with { Mutator = value });

    public static IReadOnlyList<IParameter> Parameters { get; } = [SourceCrossoverParameter, MutatorParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    public IReadOnlyList<IOperator> Stages => [SourceCrossover, Mutator];

    public bool? Ensures(ICandidateInvariant<TCandidate> invariant) => OperatorContractComposition.EnsuresInSequence(Stages, invariant);

    public bool Restores(ICandidateInvariant<TCandidate> invariant) => OperatorContractComposition.RestoresInSequence(Stages, invariant);

    public ValueArray<ICandidateInvariant<TCandidate>> Requires => OperatorContractComposition.RequiresInSequence<TCandidate>(Stages);

    protected override IExecutor CreateExecutor<TSearchSpace, TProblem, TSearchState>(ResolutionScope<TCandidate, TSearchSpace, TProblem, TSearchState> scope) =>
        new Executor(scope.Resolve(SourceCrossover), scope.Resolve(Mutator));

    private sealed class Executor(ICrossoverExecutor<TCandidate> source, IMutationExecutor<TCandidate> mutator) : CrossoverExecutor<TCandidate>
    {
        public override IReadOnlyList<TCandidate> Cross(IReadOnlyList<Parents<TCandidate>> parents, IRandomNumberGenerator random) =>
            mutator.Mutate(source.Cross(parents, random.Fork(nameof(SourceCrossover))), random.Fork(nameof(Mutator)));
    }
}

public static class MutatedCrossover
{
    public static MutatedCrossover<TCandidate> Create<TCandidate>(IOperator<Crossover, TCandidate> crossover, IOperator<Mutation, TCandidate> mutator) => new(crossover, mutator);
}

public static class MutatedCrossoverExtensions
{
    extension<TCandidate>(IOperator<Crossover, TCandidate> crossover)
    {
        /// <summary>Mutates the offspring of every call.</summary>
        public MutatedCrossover<TCandidate> TransformWith(IOperator<Mutation, TCandidate> mutator) => MutatedCrossover.Create(crossover, mutator);
    }
}
