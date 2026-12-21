#region configuration-rewrite-imports
using HEAL.HeuristicLib.Algorithms;
using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Inspection;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.Problems.TestFunctions;
using HEAL.HeuristicLib.Random;
#endregion configuration-rewrite-imports

namespace HEAL.HeuristicLib.Tests.Docs.Fundamentals;

public sealed class ConfigurationDocumentationSpecs
{
    [Fact]
    public void ChildConfigurationsAreIdentifiedByReference()
    {
        var problem = new TestFunctionProblem(new RastriginFunction(2));

        #region configuration-graph
        var mutator = new GaussianMutator(positions: 0.5, mutationStrength: 0.2);
        var lookAlike = new GaussianMutator(positions: 0.5, mutationStrength: 0.2);
        var algorithm = GeneticAlgorithm.For(problem,
            creator: new UniformDistributedCreator(), crossover: new UniformArithmeticCrossover(),
            mutator: mutator, maximumGenerations: 100);

        // Every declared parameter reports the child configurations it holds.
        var children = algorithm.GetParameters()
            .SelectMany(parameter => parameter.GetChildren(algorithm))
            .ToList();

        var holdsMutator = children.Any(child => ReferenceEquals(child, mutator));
        var holdsLookAlike = children.Any(child => ReferenceEquals(child, lookAlike));
        #endregion configuration-graph

        lookAlike.ShouldBe(mutator);
        holdsMutator.ShouldBeTrue();
        holdsLookAlike.ShouldBeFalse();
    }

    [Fact]
    public void ParametersReadAConfigurationAndCreateCopies()
    {
        var algorithm = CreateAlgorithm(new GaussianMutator(positions: 0.5, mutationStrength: 0.2));

        #region configuration-parameters
        var populationSize = GeneticAlgorithm<RealVector>.PopulationSizeParameter;
        var larger = populationSize.With(algorithm, populationSize.Get(algorithm) * 2);

        foreach (var parameter in larger.GetParameters())
            Console.WriteLine($"{parameter.Name}: {parameter.GetValue(larger)}");
        #endregion configuration-parameters

        populationSize.Get(algorithm).ShouldBe(20);
        populationSize.Get(larger).ShouldBe(40);
        larger.GetParameters().Select(parameter => parameter.Name).ShouldContain(nameof(GeneticAlgorithm<RealVector>.PopulationSize));
    }

    [Fact]
    public void ParameterPathsAddressNestedSettingsByName()
    {
        var algorithm = CreateAlgorithm(new GaussianMutator(positions: 0.5, mutationStrength: 0.2));

        #region configuration-parameter-paths
        foreach (var (path, _, value) in algorithm.GetParameterValues())
            Console.WriteLine($"{path} = {value}");

        var finer = algorithm.WithParameterValue("Mutator.MutationStrength", 0.05);
        #endregion configuration-parameter-paths

        finer.ShouldBe(algorithm with { Mutator = new GaussianMutator(positions: 0.5, mutationStrength: 0.05) });
        algorithm.GetParameterValues().Select(value => value.Path).ShouldContain("Mutator.MutationStrength");

        #region configuration-composed-parameter-paths
        var strength = GeneticAlgorithm<RealVector>.MutatorParameter.Then(GaussianMutator.MutationStrengthParameter);
        var composed = algorithm.WithParameterValue(strength, 0.05);
        Console.WriteLine($"{strength.Text} = {composed.GetParameterValue(strength)}");
        #endregion configuration-composed-parameter-paths

        composed.ShouldBe(finer);
        strength.Text.ShouldBe("Mutator.MutationStrength");

        #region configuration-parameter-path-names
        var positions = GeneticAlgorithm<RealVector>.MutatorParameter.Then("Positions");
        var gaussian = positions.WithValue(algorithm, 0.1);
        var polynomial = positions.WithValue(algorithm with { Mutator = new PolynomialMutator() }, 0.1);
        #endregion configuration-parameter-path-names

        gaussian.Mutator.ShouldBe(new GaussianMutator(positions: 0.1, mutationStrength: 0.2));
        polynomial.Mutator.ShouldBe(new PolynomialMutator { Positions = 0.1 });
    }

    [Fact]
    public void SubstitutingByReferenceReturnsTheConfigurationThatRuns()
    {
        var problem = new TestFunctionProblem(new RastriginFunction(2));
        var mutator = new GaussianMutator(positions: 0.5, mutationStrength: 0.2);
        var lookAlike = new GaussianMutator(positions: 0.5, mutationStrength: 0.2);
        var algorithm = CreateAlgorithm(mutator);
        var cancellationToken = TestContext.Current.CancellationToken;

        #region configuration-substitute-by-reference
        var finer = algorithm.Substitute(mutator, gaussian => gaussian with { MutationStrength = 0.05 });
        var finalState = finer.RunToCompletion(problem, RandomNumberGenerator.Create(seed: 42), cancellationToken: cancellationToken);
        #endregion configuration-substitute-by-reference

        ((GaussianMutator)finer.Mutator).MutationStrength.ShouldBe(0.05);
        algorithm.Mutator.ShouldBeSameAs(mutator);
        finer.ShouldNotBeSameAs(algorithm);
        finalState.Population.EvaluatedCandidates.Count.ShouldBe(20);
        Should.Throw<InvalidOperationException>(() => algorithm.Substitute(lookAlike, gaussian => gaussian with { MutationStrength = 0.05 }));
    }

    [Fact]
    public void SubstitutingByTypeOrPredicateReachesEverySelectedConfiguration()
    {
        var problem = new TestFunctionProblem(new RastriginFunction(2));

        #region configuration-substitute-by-type
        // A cycle of two algorithms that differ in the strength of their Gaussian mutator.
        var exploration = GeneticAlgorithm.For(problem,
            creator: new UniformDistributedCreator(), crossover: new UniformArithmeticCrossover(),
            mutator: new GaussianMutator(positions: 0.5, mutationStrength: 0.5), maximumGenerations: 100);
        var exploitation = exploration with { Mutator = new GaussianMutator(positions: 0.5, mutationStrength: 0.01) };
        var cycle = CycleAlgorithm.Create(exploration, exploitation) with { MaximumCycles = 2 };

        // Every GaussianMutator in the graph.
        var narrower = cycle.Substitute((GaussianMutator gaussian) => gaussian with { MutationStrength = 0.05 });

        // Only the Gaussian mutators the predicate accepts.
        var narrowedWide = cycle.Substitute(
            (GaussianMutator gaussian) => gaussian.MutationStrength > 0.1,
            gaussian => gaussian with { MutationStrength = 0.05 });

        // A selection that matches nothing changes nothing.
        var unchanged = cycle.Substitute(
            (GaussianMutator gaussian) => gaussian.MutationStrength > 10,
            gaussian => gaussian with { MutationStrength = 0.05 });
        #endregion configuration-substitute-by-type

        StrengthsOf(narrower).ShouldBe([0.05, 0.05]);
        StrengthsOf(narrowedWide).ShouldBe([0.05, 0.01]);
        StrengthsOf(cycle).ShouldBe([0.5, 0.01]);
        unchanged.ShouldBeSameAs(cycle);
    }

    [Fact]
    public async Task SubstitutionsOfCreateRunApplyToThatRunOnly()
    {
        var problem = new TestFunctionProblem(new RastriginFunction(2));
        var algorithm = CreateAlgorithm(new GaussianMutator(positions: 0.5, mutationStrength: 0.2), maximumGenerations: 3);
        var evaluator = algorithm.Evaluator;
        var cancellationToken = TestContext.Current.CancellationToken;

        #region configuration-substitute-for-one-run
        var evaluations = new Counter();
        var run = algorithm.CreateRun(problem, RandomNumberGenerator.Create(seed: 42),
            [algorithm.Evaluator.Invocations.Counting(evaluations)], cancellationToken: cancellationToken);
        await run.CompleteAsync();

        var evaluationCalls = run.Result(evaluations).CurrentCount;
        #endregion configuration-substitute-for-one-run

        evaluationCalls.ShouldBeGreaterThan(0);
        run.Algorithm.ShouldNotBeSameAs(algorithm);
        ((GeneticAlgorithm<RealVector>)run.Algorithm).Evaluator.ShouldNotBeSameAs(evaluator);
        algorithm.Evaluator.ShouldBeSameAs(evaluator);
    }

    [Fact]
    public async Task SharingKeepsOneExecutorAcrossTheTurnsOfACycle()
    {
        var problem = new TestFunctionProblem(new RastriginFunction(2));
        var cancellationToken = TestContext.Current.CancellationToken;

        #region configuration-sharing
        var terminator = new AfterIterationsTerminator<RealVector>(maximumIterations: 3);
        var inner = GeneticAlgorithm.For(problem,
            creator: new UniformDistributedCreator(), crossover: new UniformArithmeticCrossover(),
            mutator: new GaussianMutator(positions: 0.5, mutationStrength: 0.2),
            terminator: terminator, maximumGenerations: null);
        var cycle = CycleAlgorithm.Create(inner) with { MaximumCycles = 3 };

        var separate = new Counter();
        var separateRun = cycle.CreateRun(problem, RandomNumberGenerator.Create(seed: 42), [inner.Iterations.Counting(separate)], cancellationToken: cancellationToken);
        await separateRun.CompleteAsync();

        var kept = new Counter();
        var keptRun = cycle.Sharing(terminator).CreateRun(problem, RandomNumberGenerator.Create(seed: 42), [inner.Iterations.Counting(kept)], cancellationToken: cancellationToken);
        await keptRun.CompleteAsync();

        Console.WriteLine($"iterations without Sharing: {separateRun.Result(separate).CurrentCount}");
        Console.WriteLine($"iterations with Sharing:    {keptRun.Result(kept).CurrentCount}");
        #endregion configuration-sharing

        separateRun.Result(separate).CurrentCount.ShouldBe(9);
        keptRun.Result(kept).CurrentCount.ShouldBe(5);
    }

    [Fact]
    public async Task SubstitutionOrderDeterminesWhichMutatorCallsAreCounted()
    {
        var cancellationToken = TestContext.Current.CancellationToken;

        #region configuration-shared-mutator
        var problem = new TestFunctionProblem(new RastriginFunction(dimension: 4));
        var a = new GaussianMutator(positions: 0.5, mutationStrength: 0.1);
        var b = a with { }; // Equal settings, separate instance.

        var first = GeneticAlgorithm.Create(
            new UniformDistributedCreator(), new UniformArithmeticCrossover(), a,
            populationSize: 20, maximumGenerations: 3, mutationRate: 1);
        var second = first with { Mutator = a.Then(b) };
        var cycle = CycleAlgorithm.Create(first, second) with { MaximumCycles = 1 };
        #endregion configuration-shared-mutator

        #region configuration-rewrite-rules
        var swap = Substitution.Of<Mutation, RealVector>(a, _ => new PolynomialMutator());

        var calls = new Counter();
        var count = Substitution.Of<IOperator<Mutation, RealVector>>(
            op => op is GaussianMutator,
            op => op.Counted(calls));

        var swapFirst = cycle.Substitute(swap, count);
        var countFirst = cycle.Substitute(count, swap);
        #endregion configuration-rewrite-rules

#pragma warning disable xUnit1051 // The downloaded console program has no cancellation token.
        #region configuration-rewrite-results
        var swapFirstRun = swapFirst.CreateRun(problem, RandomNumberGenerator.Create(seed: 42));
        var countFirstRun = countFirst.CreateRun(problem, RandomNumberGenerator.Create(seed: 42));
        await swapFirstRun.CompleteAsync();
        await countFirstRun.CompleteAsync();

        Console.WriteLine($"Swap first: {swapFirstRun.Result(calls).CurrentCount}");
        Console.WriteLine($"Count first: {countFirstRun.Result(calls).CurrentCount}");
        #endregion configuration-rewrite-results
#pragma warning restore xUnit1051

        PrintedOutput.Lines().ShouldBe(["Swap first: 3", "Count first: 8"]);

        var countedOnly = cycle.Substitute(count).CreateRun(problem, RandomNumberGenerator.Create(seed: 42), cancellationToken: cancellationToken);
        await countedOnly.CompleteAsync();
        countedOnly.Result(calls).CurrentCount.ShouldBe(8L);

        var swappedOnly = cycle.Substitute(swap);
        var replacement = swappedOnly.Algorithms[0].ShouldBeOfType<GeneticAlgorithm<RealVector>>().Mutator;
        var pipeline = swappedOnly.Algorithms[1].ShouldBeOfType<GeneticAlgorithm<RealVector>>().Mutator;
        replacement.ShouldBeOfType<PolynomialMutator>();
        pipeline.ShouldBeOfType<PipelineMutator<RealVector>>().ChildOperators[0].ShouldBeSameAs(replacement);
        pipeline.ShouldBeOfType<PipelineMutator<RealVector>>().ChildOperators[1].ShouldBeSameAs(b);

        var original = second.Mutator.ShouldBeOfType<PipelineMutator<RealVector>>();
        first.Mutator.ShouldBeSameAs(a);
        original.ChildOperators[0].ShouldBeSameAs(a);
        original.ChildOperators[1].ShouldBeSameAs(b);

        var swapped = swapFirst.Algorithms[0].ShouldBeOfType<GeneticAlgorithm<RealVector>>();
        var swappedSecond = swapFirst.Algorithms[1].ShouldBeOfType<GeneticAlgorithm<RealVector>>();
        var swappedPipeline = swappedSecond.Mutator.ShouldBeOfType<PipelineMutator<RealVector>>();
        swapped.Mutator.ShouldBeOfType<PolynomialMutator>();
        swappedPipeline.ChildOperators[0].ShouldBeSameAs(swapped.Mutator);
        swappedPipeline.ChildOperators[1].ShouldBeOfType<CountedOperator<Mutation, RealVector>>().ChildOperator.ShouldBeSameAs(b);
        swapped.Evaluator.ShouldBeSameAs(first.Evaluator);

        var counted = countFirst.Algorithms[0].ShouldBeOfType<GeneticAlgorithm<RealVector>>();
        var countedSecond = countFirst.Algorithms[1].ShouldBeOfType<GeneticAlgorithm<RealVector>>();
        var countedPipeline = countedSecond.Mutator.ShouldBeOfType<PipelineMutator<RealVector>>();
        countedPipeline.ChildOperators[0].ShouldBeSameAs(counted.Mutator);
        counted.Mutator.ShouldBeOfType<CountedOperator<Mutation, RealVector>>().ChildOperator.ShouldBeOfType<PolynomialMutator>();
        countedPipeline.ChildOperators[1].ShouldBeOfType<CountedOperator<Mutation, RealVector>>().ChildOperator.ShouldBeSameAs(b);
    }

    [Theory]
    [InlineData(0, 100)]
    [InlineData(1, 180)]
    [InlineData(2, 140)]
    public async Task ReevaluationAddsAParentBatchWhenDue(int interval, long expected)
    {
        var problem = new TestFunctionProblem(new SphereFunction(dimension: 2));
        var algorithm = CreateAlgorithm(new GaussianMutator(positions: 0.5, mutationStrength: 0.1), maximumGenerations: 5);

        #region reevaluate-parents
        var refreshed = algorithm with { Reevaluation = Trigger.EveryNthIteration(2) };
        #endregion reevaluate-parents

        var selected = interval switch
        {
            0 => algorithm,
            1 => algorithm with { Reevaluation = Trigger.EveryIteration() },
            _ => refreshed
        };
        var evaluations = new Counter();
        var run = selected.CreateRun(problem, RandomNumberGenerator.Create(seed: 42),
            [selected.Evaluator.Invocations.CountingCandidates(evaluations)], cancellationToken: TestContext.Current.CancellationToken);
        await run.CompleteAsync();
        run.Result(evaluations).CurrentCount.ShouldBe(expected);
    }

    private static GeneticAlgorithm<RealVector> CreateAlgorithm(GaussianMutator mutator, int? maximumGenerations = 100)
    {
        var problem = new TestFunctionProblem(new RastriginFunction(2));
        return GeneticAlgorithm.For(problem,
            creator: new UniformDistributedCreator(), crossover: new UniformArithmeticCrossover(),
            mutator: mutator, populationSize: 20, maximumGenerations: maximumGenerations);
    }

    private static double[] StrengthsOf(CycleAlgorithm<RealVector, PopulationState<RealVector>> cycle) =>
        [.. cycle.Algorithms.Cast<GeneticAlgorithm<RealVector>>().Select(algorithm => ((GaussianMutator)algorithm.Mutator).MutationStrength)];
}
