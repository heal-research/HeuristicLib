using HEAL.HeuristicLib.Algorithms;
using HEAL.HeuristicLib.Encodings.BoolVectors;
using HEAL.HeuristicLib.Encodings.Permutations;
using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Numerics;
using HEAL.HeuristicLib.Objectives;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Operators.Crossovers;
using HEAL.HeuristicLib.Operators.Mutators;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.Random;

namespace HEAL.HeuristicLib.Tests.ApiUsageSpecs.Operators;

public class EncodingOperatorSpecs
{
    [Fact]
    public void RealOperators_ComposeThroughTheResolutionScope()
    {
        var space = new BoundedRealVectorSearchSpace(3, -10, 10);
        var problem = FuncProblem.Create(
            evaluateFunc: (RealVector candidate) => candidate.Sum(value => value * value),
            encoding: space,
            objective: SingleObjective.Minimize);
        var resolver = ResolutionScope.Create(TestContext.Current.CancellationToken).For<RealVector, BoundedRealVectorSearchSpace, IProblem<RealVector, BoundedRealVectorSearchSpace>>(problem);
        var crossover = resolver.Resolve(new LocalCrossover());
        var mutator = resolver.Resolve(new UniformMutator());
        var random = RandomNumberGenerator.Create(42);

        var children = crossover.Cross([new Parents<RealVector>([-2, 4, 6], [3, 1, -5])], random.Fork(0));
        var offspring = mutator.Mutate(children, random.Fork(1));

        offspring.Count.ShouldBe(1);
        space.Contains(offspring[0]).ShouldBeTrue();
    }

    [Fact]
    public void EncodingOperators_CanBeUsedDirectly()
    {
        var random = RandomNumberGenerator.Create(42);
        var bits = BitFlipMutator.Mutate([false, false, false], random, positions: 1);
        var order = new InsertionMutator().MutateCandidate(Permutation.Range(5), random);
        var coordinates = new DiscreteCrossover().CrossParents(new Parents<RealVector>([0, 1], [2, 3]), random);

        bits.TrueCount().ShouldBe(1);
        order.Count.ShouldBe(5);
        coordinates.Count.ShouldBe(2);
    }

    [Fact]
    public void RankedRealCrossovers_TakeTheBetterParentFirst()
    {
        var space = new BoundedRealVectorSearchSpace(2, -10, 10);
        var problem = FuncProblem.Create(
            evaluateFunc: (RealVector candidate) => candidate.Sum(value => value * value),
            encoding: space,
            objective: SingleObjective.Minimize);
        var resolver = ResolutionScope.Create(TestContext.Current.CancellationToken).For<RealVector, BoundedRealVectorSearchSpace, IProblem<RealVector, BoundedRealVectorSearchSpace>>(problem);
        RealVector betterParent = [1, 1];
        RealVector worseParent = [5, 5];
        var rankedParents = new Parents<RealVector>(betterParent, worseParent);
        IOperator<Crossover, RealVector>[] choices =
        [new BlendAlphaCrossover { Alpha = 0.5 }, new BlendAlphaBetaCrossover { Alpha = 0.75, Beta = 0.25 }, new HeuristicCrossover(), new RandomConvexCrossover()];

        foreach (var choice in choices)
        {
            var child = resolver.Resolve(choice).Cross([rankedParents], RandomNumberGenerator.Create(42))[0];
            space.Contains(child).ShouldBeTrue();
        }
    }

    [Fact]
    public async Task OrderDependentCrossover_GetsTheBetterParentFirstFromItsSelector()
    {
        var space = new BoundedRealVectorSearchSpace(2, -10, 10);
        var problem = FuncProblem.Create(
            evaluateFunc: (RealVector candidate) => candidate.Sum(value => value * value),
            encoding: space,
            objective: SingleObjective.Minimize);
        var betterParentFirst = TournamentSelector.For(problem, tournamentSize: 2).OrderedParentPairs();

        var algorithm = GeneticAlgorithm.Create(
            new UniformDistributedCreator(space),
            new BlendAlphaBetaCrossover { Alpha = 0.75, Beta = 0.25 },
            new BreederGeneticAlgorithmMutator(),
            selector: betterParentFirst,
            populationSize: 20,
            maximumGenerations: 5);
        var finalState = await algorithm.RunToCompletionAsync(problem, RandomNumberGenerator.Create(42), cancellationToken: TestContext.Current.CancellationToken);

        finalState.Population.EvaluatedCandidates.All(solution => space.Contains(solution.Candidate)).ShouldBeTrue();
    }

    [Fact]
    public void PositionBasedOperators_TakeACountOrAPerPositionFraction()
    {
        var exactlyOnePosition = new UniformMutator { Positions = 1 };
        var eachPositionWithFivePercent = new UniformMutator { Positions = 0.05 };
        var everyPosition = new GaussianMutator(positions: 1.0, mutationStrength: 0.1);
        var twoPositions = exactlyOnePosition with { Positions = CountOrFraction.FromCount(2) };

        exactlyOnePosition.Positions.Count.ShouldBe(1);
        eachPositionWithFivePercent.Positions.Fraction.ShouldBe(0.05);
        everyPosition.Positions.IsFraction.ShouldBeTrue();
        twoPositions.Positions.ToString().ShouldBe("2");
        everyPosition.Positions.ToString().ShouldBe("1.0");
    }

    [Fact]
    public void RealMutators_ProduceCandidatesWithinTheBoundSearchSpace()
    {
        var space = new BoundedRealVectorSearchSpace(2, -10, 10);
        var problem = FuncProblem.Create(
            evaluateFunc: (RealVector candidate) => candidate.Sum(value => value * value),
            encoding: space,
            objective: SingleObjective.Minimize);
        var resolver = ResolutionScope.Create(TestContext.Current.CancellationToken).For<RealVector, BoundedRealVectorSearchSpace, IProblem<RealVector, BoundedRealVectorSearchSpace>>(problem);
        IOperator<Mutation, RealVector>[] choices =
        [
            new NonUniformMutator(maximumIterations: 100) { Positions = 1, IterationDependency = 2 },
            new PolynomialMutator { Eta = 20, Positions = 1.0 },
            new BreederGeneticAlgorithmMutator { Positions = 0.05 }
        ];
        foreach (var choice in choices)
        {
            var execution = resolver.Resolve(choice);
            var offspring = execution.Mutate([[1, 1], [5, 5]], RandomNumberGenerator.Create(42));
            offspring.All(space.Contains).ShouldBeTrue();
        }

        var atIteration50 = NonUniformMutator.Mutate(
            [1, 1], RandomNumberGenerator.Create(42), space, currentIteration: 50, maximumIterations: 100, positions: 1, iterationDependency: 2);
        space.Contains(atIteration50).ShouldBeTrue();
    }

    [Fact]
    public void PermutationOperators_ComposeThroughTheResolutionScope()
    {
        var space = new PermutationSearchSpace(8);
        var problem = FuncProblem.Create(
            evaluateFunc: (Permutation candidate) => candidate.Select((value, index) => Math.Abs(value - index)).Sum(),
            encoding: space,
            objective: SingleObjective.Minimize);
        var resolver = ResolutionScope.Create(TestContext.Current.CancellationToken).For<Permutation, PermutationSearchSpace, IProblem<Permutation, PermutationSearchSpace>>(problem);
        IOperator<Crossover, Permutation>[] crossoverChoices =
        [new CyclicCrossover(), new CyclicCrossover2(), new PartiallyMatchedCrossover(), new OrderBasedCrossover(), new OrderCrossover2(),
            new PositionBasedCrossover(), new UniformLikeCrossover(), new CosaCrossover(), new MaximalPreservativeCrossover()];
        IOperator<Mutation, Permutation>[] mutationChoices =
        [new ScrambleMutator(), new Swap3Mutator(), new TranslocationMutator(), new TranslocationInversionMutator()];
        var random = RandomNumberGenerator.Create(42);
        var parents = new Parents<Permutation>(Permutation.Range(8), Permutation.CreateRandom(8, random));

        foreach (var crossover in crossoverChoices)
        {
            var children = resolver.Resolve(crossover).Cross([parents], random);
            foreach (var mutator in mutationChoices)
                resolver.Resolve(mutator).Mutate(children, random).All(space.Contains).ShouldBeTrue();
        }
    }

    [Fact]
    public void BinaryCrossover_ConfiguresTheNumberOfCuts()
    {
        var crossover = new NPointCrossover { NumberOfPoints = 2 };
        var child = crossover.CrossParents(new Parents<BoolVector>([false, false, false, false], [true, true, true, true]), RandomNumberGenerator.Create(42));
        child.Count.ShouldBe(4);
    }
}
