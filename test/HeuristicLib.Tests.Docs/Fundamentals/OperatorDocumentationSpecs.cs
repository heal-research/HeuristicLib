using HEAL.HeuristicLib.Algorithms;
using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Objectives;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Operators.Selectors;
using HEAL.HeuristicLib.Problems.TestFunctions;
using HEAL.HeuristicLib.Random;

namespace HEAL.HeuristicLib.Tests.Docs.Fundamentals;

public sealed class OperatorDocumentationSpecs
{
    private readonly TestFunctionProblem problem = new(new RastriginFunction(dimension: 4));

    [Fact]
    public async Task AGeneticAlgorithmTakesOneOperatorPerRole()
    {
        #region genetic-algorithm-operators
        var algorithm = GeneticAlgorithm.Create(
            new UniformDistributedCreator(),
            new UniformArithmeticCrossover { Alpha = 0.7 },
            new GaussianMutator(positions: 0.2, mutationStrength: 0.15),
            selector: TournamentSelector.For(problem, tournamentSize: 2),
            populationSize: 50,
            maximumGenerations: 100,
            mutationRate: 0.2);
        #endregion genetic-algorithm-operators

        var state = await algorithm.RunToCompletionAsync(
            problem, RandomNumberGenerator.Create(seed: 1), cancellationToken: TestContext.Current.CancellationToken);

        state.Population.EvaluatedCandidates.Count.ShouldBe(50);
    }

    [Fact]
    public void PositionsIsACountOrAProbability()
    {
        #region positions
        var onePosition = new UniformMutator { Positions = 1 };
        var fivePercent = new UniformMutator { Positions = 0.05 };
        var allPositions = new UniformMutator { Positions = 1.0 };
        #endregion positions

        var random = RandomNumberGenerator.Create(seed: 1);
        var parent = new RealVector(new double[1000]);
        var space = new BoundedRealVectorSearchSpace(length: 1000, minimum: -1.0, maximum: 1.0);
        Changed(onePosition).ShouldBe(1);
        Changed(fivePercent).ShouldBeInRange(20, 100);
        Changed(allPositions).ShouldBe(1000);

        int Changed(UniformMutator mutator)
        {
            return mutator.MutateCandidate(parent, random, space).Count(value => value != 0);
        }
    }

    [Fact]
    public void AnOperatorIsCalledDirectlyOrThroughItsExecutor()
    {
        #region call-operator
        var space = problem.SearchSpace;
        var random = RandomNumberGenerator.Create(seed: 42);

        RealVector parent1 = [-2, 4, 3, 0];
        RealVector parent2 = [3, 1, -5, 2];
        var child = LocalCrossover.Cross(parent1, parent2, random.Fork("crossover"));
        var mutant = UniformMutator.Mutate(child, random.Fork("mutation"), space, positions: 1);
        #endregion call-operator

        child.Index().ShouldAllBe(gene => gene.Item >= Math.Min(parent1[gene.Index], parent2[gene.Index])
            && gene.Item <= Math.Max(parent1[gene.Index], parent2[gene.Index]));
        mutant.Index().Count(gene => Math.Abs(gene.Item - child[gene.Index]) > 1e-12).ShouldBe(1);

#pragma warning disable xUnit1051 // a reader of the published example has no test context
        #region resolve-operator
        var selector = new TournamentSelector<RealVector>(tournamentSize: 2);
        var executor = ResolutionScope.Create()
            .For<RealVector, BoundedRealVectorSearchSpace, TestFunctionProblem>(problem)
            .Resolve(selector);

        EvaluatedCandidate<RealVector>[] population =
        [
            new(parent1, problem.Evaluate(parent1, random)),
            new(parent2, problem.Evaluate(parent2, random)),
        ];
        var selected = executor.Select(population, count: 4, random.Fork("selection"));
        #endregion resolve-operator
#pragma warning restore xUnit1051

        selected.Count.ShouldBe(4);
    }

    [Fact]
    public void TheNonUniformMutatorIsCalledWithAnExplicitIteration()
    {
        var space = problem.SearchSpace;
        var random = RandomNumberGenerator.Create(seed: 42);
        RealVector candidate = [1, 2, 3, 4];

        #region non-uniform-mutation
        var mutator = new NonUniformMutator(maximumIterations: 100) { IterationDependency = 2 };

        // For a custom loop whose iteration does not correspond to one mutation batch.
        var changed = NonUniformMutator.Mutate(
            candidate, random, space,
            currentIteration: 50, maximumIterations: 100, positions: 1, iterationDependency: 2);
        #endregion non-uniform-mutation

        mutator.MaximumIterations.ShouldBe(100);
        changed.Index().Count(gene => Math.Abs(gene.Item - candidate[gene.Index]) > 1e-12).ShouldBe(1);
        // The schedule ends the mutation at its last iteration.
        NonUniformMutator.Mutate(candidate, random, space, currentIteration: 100, maximumIterations: 100, positions: 1, iterationDependency: 2)
            .ShouldBe(candidate);
    }

    [Fact]
    public async Task ParentsAreOrderedForACrossoverThatFavorsTheBetterOne()
    {
        #region ordered-parents
        var algorithm = GeneticAlgorithm.Create(
            new UniformDistributedCreator(),
            new BlendAlphaBetaCrossover { Alpha = 0.75, Beta = 0.25 },
            new UniformMutator(),
            selector: TournamentSelector.For(problem, tournamentSize: 2).OrderedParentPairs());
        #endregion ordered-parents

        var state = await (algorithm with { PopulationSize = 10, MaximumGenerations = 5 }).RunToCompletionAsync(
            problem, RandomNumberGenerator.Create(seed: 1), cancellationToken: TestContext.Current.CancellationToken);

        state.Population.Candidates.ShouldAllBe(candidate => problem.SearchSpace.Contains(candidate));
    }
}
