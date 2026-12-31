using System.Diagnostics.CodeAnalysis;
using CsCheck;
using HEAL.HeuristicLib.RealVectors;
using HEAL.HeuristicLib.TestFunctions;

namespace HEAL.HeuristicLib.Tests.Algorithms;

[SuppressMessage("Usage", "xUnit1015", Justification = "Concrete fixtures supply Names for inherited MemberData.")]
public abstract class IterativeAlgorithmContractTests<TCandidate, TSearchSpace, TProblem, TState>
    where TSearchSpace : class, ISearchSpace<TCandidate>
    where TProblem : class, IProblem<TCandidate, TSearchSpace>
    where TState : class, ISearchState
{
    protected abstract TProblem Problem { get; }
    protected abstract IReadOnlyDictionary<string, Func<IAlgorithm<TCandidate, TState>>> Implementations { get; }
    protected abstract IReadOnlyList<EvaluatedCandidate<TCandidate>> Members(TState state);
    protected virtual int? PopulationSize => null;
    protected virtual IReadOnlyDictionary<(string Fact, string Implementation), string> FactExemptions => new Dictionary<(string, string), string>();

    [Theory]
    [MemberData("Names")]
    public void SameSeed_ReproducesEveryState(string name)
    {
        ExemptIfDeclared(nameof(SameSeed_ReproducesEveryState), name);
        var first = Stream(name, 42);
        var second = Stream(name, 42);

        first.ShouldNotBeEmpty();
        second.Length.ShouldBe(first.Length);
        for (var i = 0; i < first.Length; i++)
            AssertSameState(first[i], second[i]);
    }

    [Theory]
    [MemberData("Names")]
    public void Complete_EqualsLastStreamState(string name)
    {
        ExemptIfDeclared(nameof(Complete_EqualsLastStreamState), name);
        var complete = Implementations[name]().RunToCompletion(Problem, RandomNumberGenerator.Create(42), cancellationToken: TestContext.Current.CancellationToken);
        AssertSameState(Stream(name, 42)[^1], complete);
    }

    [Theory]
    [MemberData("Names")]
    public void EveryState_ContainsOnlySearchSpaceMembers(string name)
    {
        ExemptIfDeclared(nameof(EveryState_ContainsOnlySearchSpaceMembers), name);
        Should.NotThrow(() => Gen.Int.Sample(seed =>
        {
            var states = Stream(name, seed);
            states.ShouldNotBeEmpty();
            foreach (var state in states)
                foreach (var member in Members(state))
                    Problem.SearchSpace.Contains(member.Candidate).ShouldBeTrue();
        }, iter: 10));
    }

    [Theory]
    [MemberData("Names")]
    public void EveryState_HasConfiguredPopulationSize(string name)
    {
        ExemptIfDeclared(nameof(EveryState_HasConfiguredPopulationSize), name);
        if (PopulationSize is not { } size)
            Assert.Skip("Not applicable: the algorithm has no population size setting.");
        else
            foreach (var state in Stream(name, 42))
                Members(state).Count.ShouldBe(size);
    }

    private TState[] Stream(string name, int seed)
    {
        return Implementations[name]()
            .RunStreaming(Problem, RandomNumberGenerator.Create(seed), cancellationToken: TestContext.Current.CancellationToken).ToArray();
    }

    private void AssertSameState(TState expected, TState actual)
    {
        Members(actual).Select(member => member.Candidate).ShouldBe(Members(expected).Select(member => member.Candidate));
        Members(actual).Select(member => member.ObjectiveVector).ShouldBe(Members(expected).Select(member => member.ObjectiveVector));
    }

    private void ExemptIfDeclared(string fact, string name)
    {
        if (FactExemptions.TryGetValue((fact, name), out var reason))
            Assert.Skip(reason);
    }
}

public sealed class SphereAlgorithmContractTests
    : IterativeAlgorithmContractTests<RealVector, BoundedRealVectorSearchSpace, TestFunctionProblem, PopulationState<RealVector>>
{
    public static TheoryData<string> Names => new() { "GeneticAlgorithm", "EvolutionStrategy.Plus", "EvolutionStrategy.Comma" };
    protected override TestFunctionProblem Problem { get; } = new(new SphereFunction(3));
    protected override int? PopulationSize => 6;
    protected override IReadOnlyList<EvaluatedCandidate<RealVector>> Members(PopulationState<RealVector> state) => state.Population.EvaluatedCandidates;
    protected override IReadOnlyDictionary<string, Func<IAlgorithm<RealVector, PopulationState<RealVector>>>> Implementations =>
        new Dictionary<string, Func<IAlgorithm<RealVector, PopulationState<RealVector>>>>
        {
            ["GeneticAlgorithm"] = () => AlgorithmTrial.Genetic(Problem.SearchSpace),
            ["EvolutionStrategy.Plus"] = () => AlgorithmTrial.Strategy(Problem.SearchSpace, EvolutionStrategyType.Plus),
            ["EvolutionStrategy.Comma"] = () => AlgorithmTrial.Strategy(Problem.SearchSpace, EvolutionStrategyType.Comma)
        };
}

public sealed class OffspringSelectionAlgorithmContractTests
    : IterativeAlgorithmContractTests<RealVector, BoundedRealVectorSearchSpace, TestFunctionProblem, OffspringSelectionState<RealVector>>
{
    public static TheoryData<string> Names => new() { "OffspringSelectionGeneticAlgorithm" };
    protected override TestFunctionProblem Problem { get; } = new(new SphereFunction(3));
    protected override int? PopulationSize => 6;
    protected override IReadOnlyList<EvaluatedCandidate<RealVector>> Members(OffspringSelectionState<RealVector> state) => state.Population.EvaluatedCandidates;
    protected override IReadOnlyDictionary<string, Func<IAlgorithm<RealVector, OffspringSelectionState<RealVector>>>> Implementations =>
        new Dictionary<string, Func<IAlgorithm<RealVector, OffspringSelectionState<RealVector>>>> { ["OffspringSelectionGeneticAlgorithm"] = () => AlgorithmTrial.OffspringSelection(Problem.SearchSpace) };
}

public sealed class IslandAlgorithmContractTests
    : IterativeAlgorithmContractTests<RealVector, BoundedRealVectorSearchSpace, TestFunctionProblem, IslandState<RealVector>>
{
    public static TheoryData<string> Names => new() { "IslandGeneticAlgorithm" };
    protected override TestFunctionProblem Problem { get; } = new(new SphereFunction(3));
    protected override int? PopulationSize => 3 * 6;
    protected override IReadOnlyList<EvaluatedCandidate<RealVector>> Members(IslandState<RealVector> state) => state.Population.EvaluatedCandidates;
    protected override IReadOnlyDictionary<string, Func<IAlgorithm<RealVector, IslandState<RealVector>>>> Implementations =>
        new Dictionary<string, Func<IAlgorithm<RealVector, IslandState<RealVector>>>> { ["IslandGeneticAlgorithm"] = () => AlgorithmTrial.Islands(Problem.SearchSpace) };
}

public sealed class Nsga2AlgorithmContractTests
    : IterativeAlgorithmContractTests<RealVector, BoundedRealVectorSearchSpace, MultiObjectiveTestFunctionProblem, PopulationState<RealVector>>
{
    public static TheoryData<string> Names => new() { "NSGA2" };
    protected override MultiObjectiveTestFunctionProblem Problem { get; } = new(new Zdt1(5));
    protected override int? PopulationSize => 6;
    protected override IReadOnlyList<EvaluatedCandidate<RealVector>> Members(PopulationState<RealVector> state) => state.Population.EvaluatedCandidates;
    protected override IReadOnlyDictionary<string, Func<IAlgorithm<RealVector, PopulationState<RealVector>>>> Implementations =>
        new Dictionary<string, Func<IAlgorithm<RealVector, PopulationState<RealVector>>>> { ["NSGA2"] = () => AlgorithmTrial.Nsga2(Problem.SearchSpace) };
}

public sealed class GsemoAlgorithmContractTests
    : IterativeAlgorithmContractTests<
        RealVector, BoundedRealVectorSearchSpace, MultiObjectiveTestFunctionProblem, PopulationState<RealVector>>
{
    public static TheoryData<string> Names => new() { "GSEMO" };
    protected override MultiObjectiveTestFunctionProblem Problem { get; } = new(new Zdt1(5));
    protected override IReadOnlyList<EvaluatedCandidate<RealVector>> Members(PopulationState<RealVector> state)
    {
        return state.Population.EvaluatedCandidates;
    }

    protected override IReadOnlyDictionary<string, Func<IAlgorithm<RealVector, PopulationState<RealVector>>>> Implementations =>
        new Dictionary<string, Func<IAlgorithm<RealVector, PopulationState<RealVector>>>>
        {
            ["GSEMO"] = () => new GSEMO<RealVector>
            {
                Creator = new UniformDistributedCreator(Problem.SearchSpace),
                Mutator = new GaussianMutator(1.0, 0.1),
                MaximumIterations = 20
            }
        };
}

public sealed class CMAEvolutionStrategyContractTests
    : IterativeAlgorithmContractTests<RealVector, BoundedRealVectorSearchSpace, TestFunctionProblem, CMAEvolutionStrategyState>
{
    public static TheoryData<string> Names => new() { "CMAEvolutionStrategy" };
    protected override TestFunctionProblem Problem { get; } = new(new SphereFunction(3));
    protected override int? PopulationSize => 6;
    protected override IReadOnlyList<EvaluatedCandidate<RealVector>> Members(CMAEvolutionStrategyState state) => state.Population.EvaluatedCandidates;
    protected override IReadOnlyDictionary<string, Func<IAlgorithm<RealVector, CMAEvolutionStrategyState>>> Implementations =>
        new Dictionary<string, Func<IAlgorithm<RealVector, CMAEvolutionStrategyState>>> { ["CMAEvolutionStrategy"] = () => new CMAEvolutionStrategy { PopulationSize = 6, MaximumGenerations = 5 } };
}

public sealed class ParticleSwarmOptimizationContractTests
    : IterativeAlgorithmContractTests<RealVector, BoundedRealVectorSearchSpace, TestFunctionProblem, ParticleSwarmState>
{
    public static TheoryData<string> Names => new() { "ParticleSwarmOptimization" };
    protected override TestFunctionProblem Problem { get; } = new(new SphereFunction(3));
    protected override int? PopulationSize => 6;
    protected override IReadOnlyList<EvaluatedCandidate<RealVector>> Members(ParticleSwarmState state) =>
        state.Population.EvaluatedCandidates;
    protected override IReadOnlyDictionary<string, Func<IAlgorithm<RealVector, ParticleSwarmState>>> Implementations =>
        new Dictionary<string, Func<IAlgorithm<RealVector, ParticleSwarmState>>>
        {
            ["ParticleSwarmOptimization"] = () => new ParticleSwarmOptimization { SwarmSize = 6, MaximumIterations = 5 }
        };
}

public sealed class HillClimberAlgorithmContractTests
    : IterativeAlgorithmContractTests<RealVector, BoundedRealVectorSearchSpace, TestFunctionProblem, SingleSolutionState<RealVector>>
{
    public static TheoryData<string> Names => new() { "HillClimber" };
    protected override TestFunctionProblem Problem { get; } = new(new SphereFunction(3));
    protected override IReadOnlyList<EvaluatedCandidate<RealVector>> Members(SingleSolutionState<RealVector> state) => [state.EvaluatedCandidate];
    protected override IReadOnlyDictionary<string, Func<IAlgorithm<RealVector, SingleSolutionState<RealVector>>>> Implementations =>
        new Dictionary<string, Func<IAlgorithm<RealVector, SingleSolutionState<RealVector>>>> { ["HillClimber"] = () => AlgorithmTrial.Climber(Problem.SearchSpace).TerminatedAfterIterations(5) };
}

public sealed class RandomSearchAlgorithmContractTests
    : IterativeAlgorithmContractTests<RealVector, BoundedRealVectorSearchSpace, TestFunctionProblem, SingleSolutionState<RealVector>>
{
    public static TheoryData<string> Names => new() { "RandomSearch" };
    protected override TestFunctionProblem Problem { get; } = new(new SphereFunction(3));
    protected override IReadOnlyList<EvaluatedCandidate<RealVector>> Members(SingleSolutionState<RealVector> state) => [state.EvaluatedCandidate];
    protected override IReadOnlyDictionary<string, Func<IAlgorithm<RealVector, SingleSolutionState<RealVector>>>> Implementations =>
        new Dictionary<string, Func<IAlgorithm<RealVector, SingleSolutionState<RealVector>>>>
        {
            ["RandomSearch"] = () => new RandomSearch<RealVector> { Creator = new UniformDistributedCreator(Problem.SearchSpace), MaximumCandidates = 18, BatchSize = 4 }
        };
}

internal static class AlgorithmTrial
{
    internal static GeneticAlgorithm<RealVector> Genetic(BoundedRealVectorSearchSpace space)
    {
        return new()
        {
            Creator = new UniformDistributedCreator(space),
            Crossover = new SinglePointCrossover(),
            Mutator = new GaussianMutator(1.0, 0.1),
            Selector = new TournamentSelector<RealVector>(2),
            PopulationSize = 6,
            MaximumGenerations = 5,
            Elites = 1,
            MutationRate = 1
        };
    }

    internal static OffspringSelectionGeneticAlgorithm<RealVector> OffspringSelection(BoundedRealVectorSearchSpace space)
    {
        return new()
        {
            Creator = new UniformDistributedCreator(space),
            Crossover = new SinglePointCrossover(),
            Mutator = new GaussianMutator(1.0, 0.1),
            PopulationSize = 6,
            OffspringBatchSize = 4,
            MaximumGenerations = 5,
            MutationRate = 1
        };
    }

    internal static IslandGeneticAlgorithm<RealVector> Islands(BoundedRealVectorSearchSpace space)
    {
        return new()
        {
            Creator = new UniformDistributedCreator(space),
            Crossover = new SinglePointCrossover(),
            Mutator = new GaussianMutator(1.0, 0.1),
            NumberOfIslands = 3,
            IslandSize = 6,
            MigrationInterval = 2,
            MaximumGenerations = 5,
            MutationRate = 1
        };
    }

    internal static EvolutionStrategy<RealVector> Strategy(BoundedRealVectorSearchSpace space, EvolutionStrategyType strategy)
    {
        var adaptation = new ScaleAdaptation();
        return new EvolutionStrategy<RealVector>
        {
            Creator = new UniformDistributedCreator(space),
            Mutator = new GaussianMutator(1.0, 0.1) { MutationStrengthAdaptation = adaptation },
            MutationStrengthAdaptation = adaptation,
            Selector = new TournamentSelector<RealVector>(2),
            PopulationSize = 6,
            NumberOfOffspring = 8,
            MaximumGenerations = 5,
            Strategy = strategy
        };
    }

    internal static NSGA2<RealVector> Nsga2(BoundedRealVectorSearchSpace space)
    {
        return new()
        {
            Creator = new UniformDistributedCreator(space),
            Crossover = new SinglePointCrossover(),
            Mutator = new GaussianMutator(1.0, 0.1),
            PopulationSize = 6,
            MaximumGenerations = 5,
            MutationRate = 1
        };
    }

    internal static HillClimber<RealVector> Climber(BoundedRealVectorSearchSpace space)
    {
        return new()
        {
            Creator = new UniformDistributedCreator(space),
            Mutator = new GaussianMutator(1.0, 0.1),
            MaxNeighbors = 32,
            BatchSize = 4,
            Direction = LocalSearchDirection.FirstImprovement
        };
    }
}
