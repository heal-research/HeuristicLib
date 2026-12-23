using HEAL.HeuristicLib.Inspection;
using HEAL.HeuristicLib.Operators.Creators;
using HEAL.HeuristicLib.Operators.Evaluators;
using HEAL.HeuristicLib.Operators.Interceptors;
using HEAL.HeuristicLib.Operators.Mutators;
using HEAL.HeuristicLib.Operators.Refiners;
using HEAL.HeuristicLib.Operators.Replacers;
using HEAL.HeuristicLib.Operators.Selectors;
using HEAL.HeuristicLib.Operators.Terminators;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.SearchSpaces;
using HEAL.HeuristicLib.Tests.TestSupport;
using HEAL.HeuristicLib.Tests.TestSupport.Mocks;
using HEAL.HeuristicLib.Tests.TestSupport.Random;

namespace HEAL.HeuristicLib.Tests.Operators;

public class RoutedOperatorTests
{
    [Fact]
    public void ChoosePerItem_SnapshotsChildrenAndWeightsWithStructuralEquality()
    {
        var first = new AddOffsetMutator(1);
        var second = new AddOffsetMutator(2);
        var mutators = new List<IOperator<Mutation, int>> { first, second };
        var weightValues = new[] { 1.0, 2.0 };
        var configuration = ChoosePerItemOperator.Create(mutators, weightValues);

        mutators.Clear();
        weightValues[0] = 100.0;

        configuration.ChildOperators.ShouldBe([first, second]);
        configuration.Weights.ShouldBe([1.0, 2.0]);
        var equal = ChoosePerItemOperator.Create([first, second], [1.0, 2.0]);
        configuration.ShouldBe(equal);
        configuration.GetHashCode().ShouldBe(equal.GetHashCode());
        configuration.ShouldNotBe(configuration with { Weights = [2.0, 1.0] });

        var unweighted = ChoosePerItemOperator.Create(first, second);
        unweighted.Weights.ShouldBeEmpty();
        unweighted.ShouldNotBe(unweighted with { Weights = [0.5, 0.5] });
    }

    [Fact]
    public void ChoosePerItemCreation_ShouldPreserveAssignmentOrder()
    {
        var creator = ChoosePerItemOperator.Create(
            [new ConstantCreator(100), new ConstantCreator(200)],
            [1.0, 1.0]);
        var executor = ResolutionScope.Create(TestContext.Current.CancellationToken).ResolveCreator(creator);

        var result = executor.Create(3, new SequenceRandomNumberGenerator(0.2, 0.8, 0.3));

        result.ShouldBe([100, 200, 100]);
    }

    [Fact]
    public void TransformedCreator_ShouldApplyMutatorToCreatedCandidates()
    {
        var creator = new ConstantCreator(5).TransformWith(new AddOffsetMutator(10));
        var executor = ResolutionScope.Create(TestContext.Current.CancellationToken).ResolveCreator(creator);

        var result = executor.Create(3, RandomNumberGenerator.Create(0));

        result.ShouldBe([15, 15, 15]);
    }

    [Fact]
    public void TransformedCrossover_ShouldAlwaysApplyMutatorToCrossedCandidates()
    {
        var crossover = new FirstParentCrossover(100).TransformWith(new AddOffsetMutator(10));
        var executor = ResolutionScope.Create(TestContext.Current.CancellationToken).ResolveCrossover(crossover);

        var result = executor.Cross([Parents.From(1, 10), Parents.From(2, 20)], RandomNumberGenerator.Create(0));

        result.ShouldBe([111, 112]);
    }

    [Fact]
    public void ChoosePerItemMutation_ShouldPreserveOriginalOrder()
    {
        var mutator = ChoosePerItemOperator.Create(
            [new AddOffsetMutator(100), new AddOffsetMutator(200)],
            [1.0, 1.0]);

        var rng = new SequenceRandomNumberGenerator(0.2, 0.8, 0.3);
        var executor = ResolutionScope.Create(TestContext.Current.CancellationToken).ResolveMutator(mutator);

        var result = executor.Mutate([1, 2, 3], rng);

        result.ShouldBe([101, 202, 103]);
    }

    [Fact]
    public void ChoosePerItemEvaluation_ShouldPreserveOriginalOrder()
    {
        var evaluator = ChoosePerItemOperator.Create(
            [new OffsetEvaluator(100), new OffsetEvaluator(200)],
            [1.0, 1.0]);
        var executor = ResolutionScope.Create(TestContext.Current.CancellationToken).ResolveEvaluator(evaluator);

        var objectives = executor.Evaluate([1, 2, 3], new SequenceRandomNumberGenerator(0.2, 0.8, 0.3));

        objectives.Select(vector => vector[0]).ShouldBe([101.0, 202.0, 103.0]);
    }

    [Fact]
    public void ChoosePerInvocationSelector_ShouldChooseOneSelectorForCompleteCall()
    {
        var selector = ChoosePerInvocationOperator.Create(
            [new FirstCandidatesSelector(), new LastCandidatesSelector()],
            [1.0, 1.0]);
        var population = CreateEvaluatedCandidates(1, 2, 3);
        var executor = ResolutionScope.Create(TestContext.Current.CancellationToken).ResolveSelector(selector);

        var selected = executor.Select(population, 2, new SequenceRandomNumberGenerator(0.8));

        selected.Select(candidate => candidate.Candidate).ShouldBe([2, 3]);
    }

    [Fact]
    public void ChoosePerInvocationReplacer_ShouldChooseOneReplacerForCompleteCall()
    {
        var replacer = ChoosePerInvocationOperator.Create(
            [new PreviousCandidatesReplacer(), new OffspringCandidatesReplacer()],
            [1.0, 1.0]);
        var executor = ResolutionScope.Create(TestContext.Current.CancellationToken).ResolveReplacer(replacer);

        var replaced = executor.Replace(CreateEvaluatedCandidates(1, 2), CreateEvaluatedCandidates(3, 4), 2, new SequenceRandomNumberGenerator(0.8));

        replaced.Select(candidate => candidate.Candidate).ShouldBe([3, 4]);
    }

    [Fact]
    public void RoutedOperators_ImplicitWeights_UseUniformSelection()
    {
        ImmutableArray<IOperator<Creation, int>> creators = [new ConstantCreator(100), new ConstantCreator(200)];
        ImmutableArray<IOperator<Crossover, int>> crossovers = [new FirstParentCrossover(100), new SecondParentCrossover(200)];
        ImmutableArray<IOperator<Mutation, int>> mutators = [new AddOffsetMutator(100), new AddOffsetMutator(200)];
        ImmutableArray<IOperator<Selection, int>> selectors = [new FirstCandidatesSelector(), new LastCandidatesSelector()];
        ImmutableArray<IOperator<Replacement, int>> replacers = [new PreviousCandidatesReplacer(), new OffspringCandidatesReplacer()];
        var creatorFromFactory = ChoosePerItemOperator.Create(new ConstantCreator(100), new ConstantCreator(200));
        var crossoverFromFactory = ChoosePerItemOperator.Create(new FirstParentCrossover(100), new SecondParentCrossover(200));
        var mutatorFromFactory = ChoosePerItemOperator.Create(new AddOffsetMutator(100), new AddOffsetMutator(200));
        var selectorFromFactory = ChoosePerInvocationOperator.Create(new FirstCandidatesSelector(), new LastCandidatesSelector());
        var replacerFromFactory = ChoosePerInvocationOperator.Create(new PreviousCandidatesReplacer(), new OffspringCandidatesReplacer());

        new ChoosePerItemOperator<Creation, int>(creators).Weights.ShouldBeEmpty();
        creatorFromFactory.Weights.ShouldBeEmpty();
        new ChoosePerItemOperator<Crossover, int>(crossovers).Weights.ShouldBeEmpty();
        crossoverFromFactory.Weights.ShouldBeEmpty();
        new ChoosePerItemOperator<Mutation, int>(mutators).Weights.ShouldBeEmpty();
        mutatorFromFactory.Weights.ShouldBeEmpty();
        new ChoosePerInvocationOperator<Selection, int>(selectors).Weights.ShouldBeEmpty();
        selectorFromFactory.Weights.ShouldBeEmpty();
        new ChoosePerInvocationOperator<Replacement, int>(replacers).Weights.ShouldBeEmpty();
        replacerFromFactory.Weights.ShouldBeEmpty();
    }

    [Fact]
    public void ChoosePerItemMutation_EmptyWeights_AreRetainedAsUniformSelection()
    {
        var mutators = new IOperator<Mutation, int>[]
        {
            new AddOffsetMutator(1),
            new AddOffsetMutator(2),
        };

        ImmutableArray<double> defaultWeights = default;
        var emptyWeightsMutator = new ChoosePerItemOperator<Mutation, int>(mutators) { Weights = [] };
        var defaultWeightsMutator = new ChoosePerItemOperator<Mutation, int>(mutators) { Weights = defaultWeights.ToValueArray() };

        emptyWeightsMutator.Weights.ShouldBeEmpty();
        defaultWeightsMutator.Weights.ShouldBeEmpty();
    }

    [Fact]
    public void WeightedRouter_RoutesEachInputAndRestoresInputOrder()
    {
        var router = WeightedRouter.Create(100, 200);
        var random = new SequenceRandomNumberGenerator(0.1, 0.6, 0.9);

        var result = router.Route([1, 2, 3], random, static (value, batch, _) => Enumerable.Repeat(value, batch.Count).ToArray());

        result.ShouldBe([100, 200, 200]);
    }

    [Fact]
    public void WeightedRouter_RoutesARequestedCountWithoutPlaceholderInputs()
    {
        var router = WeightedRouter.Create(100, 200, 300);
        var random = new SequenceRandomNumberGenerator(0.9, 0.1, 0.8);

        var result = router.Route(3, random, static (value, positions, _) =>
        {
            positions.ShouldNotBeEmpty();
            return positions.Select(position => value + position).ToArray();
        });

        result.ShouldBe([300, 101, 302]);
    }

    [Fact]
    public void WeightedRouter_HandsTheOriginalInputsToASingleCertainChoice()
    {
        var router = WeightedRouter.Create([100, 200], [0.0, 1.0]);
        IReadOnlyList<int> inputs = [1, 2, 3];
        IReadOnlyList<int>? received = null;

        // The empty sequence throws on any draw, so this also shows that a certain choice draws nothing.
        var result = router.Route(inputs, new SequenceRandomNumberGenerator(), (offset, batch, _) =>
        {
            received = batch;
            return batch.Select(input => input + offset).ToArray();
        });

        received.ShouldBeSameAs(inputs);
        result.ShouldBe([201, 202, 203]);
    }

    [Fact]
    public void WeightedRouter_RejectsABatchResultOfTheWrongSize()
    {
        var router = WeightedRouter.Create(100, 200);

        Should.Throw<InvalidOperationException>(() =>
            router.Route([1, 2, 3], new SequenceRandomNumberGenerator(0.1, 0.6, 0.9), static (_, batch, _) => batch.Skip(1).ToArray()));
    }

    [Fact]
    public void WeightedRouter_AtRate_RoutesAsAThreshold()
    {
        var result = WeightedRouter.AtRate(0.3).Route([1, 2, 3], new SequenceRandomNumberGenerator(0.1, 0.5, 0.29), static (routed, batch, _) => batch.Select(_ => routed).ToArray());

        result.ShouldBe([true, false, true]);
    }

    // At and just outside either endpoint, one route is certain. NaN and infinities exercise special weights.
    [Theory]
    [InlineData(0.0, false)]
    [InlineData(Boundaries.JustBelowZero, false)]
    [InlineData(double.NegativeInfinity, false)]
    [InlineData(double.NaN, false)]
    [InlineData(1.0, true)]
    [InlineData(Boundaries.JustAboveOne, true)]
    [InlineData(double.PositiveInfinity, true)]
    public void WeightedRouter_AtRate_RoutesTheSuppliedReferenceOrNullWithoutDrawing(double rate, bool applied)
    {
        var choice = new object();
        var result = WeightedRouter.AtRate(choice, rate).Route([1, 2], new SequenceRandomNumberGenerator(),
            static (selected, batch, _) => Enumerable.Repeat(selected, batch.Count).ToArray());

        result.ShouldAllBe(selected => ReferenceEquals(selected, applied ? choice : null));
    }

    // Rates just above zero, in the interior and just below one. Each row draws below the rate, then exactly at it.
    [Theory]
    [InlineData(Boundaries.JustAboveZero, 0.0)]
    [InlineData(0.5, 0.49999999999999994)]
    [InlineData(Boundaries.JustBelowOne, 0.5)]
    [InlineData(Boundaries.JustBelowOne, 0.99999999999999978)]
    public void WeightedRouter_AtRate_TreatsTheThresholdAsExclusive(double rate, double drawBelowRate)
    {
        var random = new SequenceRandomNumberGenerator(drawBelowRate, rate);

        var result = WeightedRouter.AtRate("mutate", rate).Route([1, 2], random,
            static (selected, batch, _) => Enumerable.Repeat(selected, batch.Count).ToArray());

        result.ShouldBe(["mutate", null]);
    }

    [Fact]
    public void RoutedOperators_ShouldRejectInvalidWeights()
    {
        // Weights are an optional setting rather than a constructor argument, so a count that disagrees with the
        // children is detected when the executor is built rather than when the configuration is created.
        var tooManyWeights = ChoosePerItemOperator.Create([new AddOffsetMutator(100)], [1.0, 1.0]);
        var tooFewWeights = ChoosePerItemOperator.Create([new ConstantCreator(100), new ConstantCreator(200)], [1.0]);

        Should.Throw<InvalidOperationException>(() => ResolutionScope.Create().ResolveMutator(tooManyWeights));
        Should.Throw<InvalidOperationException>(() => ResolutionScope.Create().ResolveCreator(tooFewWeights));

        var emptyCreator = ChoosePerItemOperator.Create<Creation, int>();
        var emptyCrossover = ChoosePerItemOperator.Create<Crossover, int>();
        var emptyMutator = ChoosePerItemOperator.Create<Mutation, int>();
        var emptySelector = ChoosePerInvocationOperator.Create<Selection, int>();
        var emptyReplacer = ChoosePerInvocationOperator.Create<Replacement, int>();
        var scope = ResolutionScope.Create(TestContext.Current.CancellationToken);

        emptyCreator.ChildOperators.ShouldBeEmpty();
        emptyCrossover.ChildOperators.ShouldBeEmpty();
        emptyMutator.ChildOperators.ShouldBeEmpty();
        emptySelector.ChildOperators.ShouldBeEmpty();
        emptyReplacer.ChildOperators.ShouldBeEmpty();
        Should.Throw<InvalidOperationException>(() => scope.ResolveCreator(emptyCreator));
        Should.Throw<InvalidOperationException>(() => scope.ResolveCrossover(emptyCrossover));
        Should.Throw<InvalidOperationException>(() => scope.ResolveMutator(emptyMutator));
        Should.Throw<InvalidOperationException>(() => scope.ResolveSelector(emptySelector));
        Should.Throw<InvalidOperationException>(() => scope.ResolveReplacer(emptyReplacer));
    }

    [Fact]
    public void RoutedOperators_ShouldRejectChildrenRemovedByReconfiguration()
    {
        var creator = ChoosePerItemOperator.Create(new ConstantCreator(1)) with { ChildOperators = [] };
        var crossover = ChoosePerItemOperator.Create(new FirstParentCrossover(1)) with { ChildOperators = [] };
        var mutator = ChoosePerItemOperator.Create(new AddOffsetMutator(1)) with { ChildOperators = [] };
        var selector = ChoosePerInvocationOperator.Create(new FirstCandidatesSelector()) with { ChildOperators = [] };
        var replacer = ChoosePerInvocationOperator.Create(new PreviousCandidatesReplacer()) with { ChildOperators = [] };
        var scope = ResolutionScope.Create(TestContext.Current.CancellationToken);

        Should.Throw<InvalidOperationException>(() => scope.ResolveCreator(creator));
        Should.Throw<InvalidOperationException>(() => scope.ResolveCrossover(crossover));
        Should.Throw<InvalidOperationException>(() => scope.ResolveMutator(mutator));
        Should.Throw<InvalidOperationException>(() => scope.ResolveSelector(selector));
        Should.Throw<InvalidOperationException>(() => scope.ResolveReplacer(replacer));
    }

    // At 0 and 1 every item takes the same route. At 0.5 the two draws straddle the exclusive threshold.
    [Theory]
    [InlineData(0.0, 1, 2)]
    [InlineData(0.5, 101, 2)]
    [InlineData(1.0, 101, 102)]
    public void MutatorWithRate_ForwardsTheRateAndKeepsUnchangedParents(double rate, int first, int second)
    {
        var mutator = new AddOffsetMutator(100).AppliedAtRate(rate);
        var executor = ResolutionScope.Create(TestContext.Current.CancellationToken).ResolveMutator(mutator);
        var random = new SequenceRandomNumberGenerator(Math.BitDecrement(0.5), 0.5);

        executor.Mutate([1, 2], random).ShouldBe([first, second]);
    }

    // One forwarding row per rate class: never (0), in between (0.5) and always (1). AtRate owns the full table.
    [Theory]
    [InlineData(0.0, 1, 2)]
    [InlineData(0.5, 101, 2)]
    [InlineData(1.0, 101, 102)]
    public void CrossoverWithRate_ForwardsTheRateAndKeepsFirstParents(double rate, int first, int second)
    {
        var crossover = new FirstParentCrossover(100).AppliedAtRate(rate);
        var executor = ResolutionScope.Create(TestContext.Current.CancellationToken).ResolveCrossover(crossover);
        var random = new SequenceRandomNumberGenerator(Math.BitDecrement(0.5), 0.5);

        executor.Cross([Parents.From(1, 10), Parents.From(2, 20)], random).ShouldBe([first, second]);
    }

    [Fact]
    public void ChoosePerItemCrossover_ShouldPreserveOriginalOrder()
    {
        var crossover = ChoosePerItemOperator.Create(
            [new FirstParentCrossover(100), new SecondParentCrossover(200)],
            [1.0, 1.0]);

        var rng = new SequenceRandomNumberGenerator(0.2, 0.8, 0.3);
        var executor = ResolutionScope.Create(TestContext.Current.CancellationToken).ResolveCrossover(crossover);

        var result = executor.Cross(
            [Parents.From(1, 10), Parents.From(2, 20), Parents.From(3, 30)],
            rng);

        result.ShouldBe([101, 220, 103]);
    }

    [Fact]
    public void PipelineMutator_ShouldApplyMutatorsInSequence()
    {
        var mutator = new AddOffsetMutator(10).Then(new AddOffsetMutator(100));

        var executor = ResolutionScope.Create(TestContext.Current.CancellationToken).ResolveMutator(mutator);

        var result = executor.Mutate([1, 2, 3], RandomNumberGenerator.Create(0));

        result.ShouldBe([111, 112, 113]);
    }

    [Fact]
    public void PipelineMutator_ShouldForwardSameInvocationDataAndAStreamPerStageToContractOnlyStages()
    {
        IReadOnlyList<int> parents = [1, 2, 3];
        var random = RandomNumberGenerator.Create(0);
        var problem = FuncProblem.Create((int x) => x, DummySearchSpace<int>.Instance, SingleObjective.Minimize);
        var stageOrder = new List<int>();
        var firstDraws = new List<ulong>();
        var first = new CallbackExecutionMutator((actualParents, actualRandom, actualSearchSpace, actualProblem) =>
        {
            actualParents.ShouldBeSameAs(parents);
            actualSearchSpace.ShouldBeSameAs(problem.SearchSpace);
            actualProblem.ShouldBeSameAs(problem);
            firstDraws.Add(actualRandom.NextUInt64());
            stageOrder.Add(1);
            return actualParents;
        });
        var second = new CallbackExecutionMutator((actualParents, actualRandom, actualSearchSpace, actualProblem) =>
        {
            actualParents.ShouldBeSameAs(parents);
            actualSearchSpace.ShouldBeSameAs(problem.SearchSpace);
            actualProblem.ShouldBeSameAs(problem);
            firstDraws.Add(actualRandom.NextUInt64());
            stageOrder.Add(2);
            return actualParents;
        });
        var executor = ResolutionScope.Create(TestContext.Current.CancellationToken).Resolve<int, DummySearchSpace<int>, FuncProblem<int, DummySearchSpace<int>>>(PipelineMutator.Create(first, second), problem);

        var result = executor.Mutate(parents, random);

        result.ShouldBeSameAs(parents);
        stageOrder.ShouldBe([1, 2]);
        firstDraws.ShouldBe([random.Fork(0).NextUInt64(), random.Fork(1).NextUInt64()]);
        firstDraws.Distinct().Count().ShouldBe(2);
    }

    [Fact]
    public void PipelineMutator_ShouldStopAfterAStageThrows()
    {
        var finalStageCalled = false;
        var first = new CallbackExecutionMutator((parents, _, _, _) => parents);
        var throwing = new CallbackExecutionMutator((_, _, _, _) => throw new InvalidOperationException());
        var final = new CallbackExecutionMutator((parents, _, _, _) =>
        {
            finalStageCalled = true;
            return parents;
        });
        var executor = PipelineMutator.Create(first, throwing, final).CreateMutatorExecutor();

        Should.Throw<InvalidOperationException>(() =>
            executor.Mutate([1], RandomNumberGenerator.Create(0)));

        finalStageCalled.ShouldBeFalse();
    }

    [Fact]
    public void PipelineMutator_ShouldResolveChildMutatorsOncePerExecution()
    {
        var countingMutator = new CountingExecutionMutator();
        var mutator = PipelineMutator.Create(countingMutator);

        var executor = ResolutionScope.Create(TestContext.Current.CancellationToken).ResolveMutator(mutator);

        var first = executor.Mutate([1], RandomNumberGenerator.Create(0));
        var second = executor.Mutate([1], RandomNumberGenerator.Create(1));

        countingMutator.ExecutionsCreated.ShouldBe(1);
        first.ShouldBe([2]);
        second.ShouldBe([3]);
    }

    [Fact]
    public void DurationWrappers_SharingAChildConfiguration_CreateIndependentExecutors()
    {
        var innerOperator = new CountingExecutionMutator();
        var firstWrapper = innerOperator.Timed(new Duration());
        var secondWrapper = innerOperator.Timed(new Duration());
        var scope = ResolutionScope.Create(TestContext.Current.CancellationToken);
        var firstExecutor = scope.CreateChildScope().ResolveMutator(firstWrapper);
        var secondExecutor = scope.CreateChildScope().ResolveMutator(secondWrapper);

        var first = firstExecutor.Mutate([1], RandomNumberGenerator.Create(0));
        var second = secondExecutor.Mutate([1], RandomNumberGenerator.Create(1));

        innerOperator.ExecutionsCreated.ShouldBe(2);
        first.ShouldBe([2]);
        second.ShouldBe([2]);
    }

    [Fact]
    public void ChoosePerItemMutation_RepeatedChildMutator_SharesOneExecutor()
    {
        var innerOperator = new CountingExecutionMutator();
        var chooseOne = ChoosePerItemOperator.Create(innerOperator, innerOperator);

        _ = ResolutionScope.Create(TestContext.Current.CancellationToken).ResolveMutator(chooseOne);

        innerOperator.ExecutionsCreated.ShouldBe(1);
    }

    [Fact]
    public void PipelineMutator_EmptyPipeline_IsIdentity()
    {
        var pipeline = new PipelineMutator<int>([]);
        var executor = ResolutionScope.Create(TestContext.Current.CancellationToken).ResolveMutator(pipeline);
        var parents = new[] { 1, 2, 3 };

        var result = executor.Mutate(parents, RandomNumberGenerator.Create(0));

        result.ShouldBeSameAs(parents);
    }

    [Fact]
    public void PipelineMutator_DefaultImmutableArray_IsNormalizedToEmpty()
    {
        ImmutableArray<IOperator<Mutation, int>> childMutators = default;

        var pipeline = new PipelineMutator<int>(childMutators);

        pipeline.ChildOperators.ShouldBeEmpty();
    }

    [Fact]
    public void PipelineInterceptor_ShouldApplyInterceptorsInSequence()
    {
        var interceptor = new AddToStateInterceptor(10).Then(new AddToStateInterceptor(100));

        var problem = FuncProblem.Create(
            evaluateFunc: (int x) => x,
            encoding: DummySearchSpace<int>.Instance,
            objective: SingleObjective.Minimize);
        var executor = ResolutionScope.Create(TestContext.Current.CancellationToken).Resolve<int, DummySearchSpace<int>, FuncProblem<int, DummySearchSpace<int>>, TestAlgorithmState>(interceptor, problem);

        var result = executor.Transform(new TestAlgorithmState { Value = 1 }, previousState: null, RandomNumberGenerator.Create(1));

        result.Value.ShouldBe(111);
    }

    [Fact]
    public void PipelineInterceptor_EmptyPipeline_ShouldBeIdentity()
    {
        var interceptor = new PipelineInterceptor<int, TestAlgorithmState>([]);
        var problem = FuncProblem.Create((int x) => x, DummySearchSpace<int>.Instance, SingleObjective.Minimize);
        var executor = ResolutionScope.Create(TestContext.Current.CancellationToken).Resolve<int, DummySearchSpace<int>, FuncProblem<int, DummySearchSpace<int>>, TestAlgorithmState>(interceptor, problem);
        var state = new TestAlgorithmState { Value = 1 };

        executor.Transform(state, previousState: null, RandomNumberGenerator.Create(1)).ShouldBeSameAs(state);
    }

    [Fact]
    public void PipelineInterceptor_PassesTheOriginalPreviousStateAndAStreamPerStageToEveryStage()
    {
        var observations = new List<(TestAlgorithmState? PreviousState, IRandomNumberGenerator Random)>();
        var interceptor = new RecordingStateInterceptor(observations.Add).Then(new RecordingStateInterceptor(observations.Add));
        var problem = FuncProblem.Create((int x) => x, DummySearchSpace<int>.Instance, SingleObjective.Minimize);
        var previousState = new TestAlgorithmState { Value = 0 };
        var random = RandomNumberGenerator.Create(1);

        ResolutionScope.Create(TestContext.Current.CancellationToken).Resolve<int, DummySearchSpace<int>, FuncProblem<int, DummySearchSpace<int>>, TestAlgorithmState>(interceptor, problem)
            .Transform(new TestAlgorithmState { Value = 1 }, previousState, random);

        observations.Count.ShouldBe(2);
        observations.ShouldAllBe(observation => ReferenceEquals(observation.PreviousState, previousState));
        observations.Select(observation => observation.Random.NextUInt64()).ShouldBe([random.Fork(0).NextUInt64(), random.Fork(1).NextUInt64()]);
    }

    [Fact]
    public void AnyTerminator_StopsAtTheFirstMetChild_AndAllTerminatorChecksEveryChild()
    {
        var problem = FuncProblem.Create((int x) => x, DummySearchSpace<int>.Instance, SingleObjective.Minimize);
        var state = new TestAlgorithmState { Value = 1 };
        var scope = ResolutionScope.Create(TestContext.Current.CancellationToken);
        var any = scope.Resolve<int, DummySearchSpace<int>, FuncProblem<int, DummySearchSpace<int>>, TestAlgorithmState>(new ConstantTerminator(true).Or(new ThrowingTerminator()), problem);
        var all = scope.Resolve<int, DummySearchSpace<int>, FuncProblem<int, DummySearchSpace<int>>, TestAlgorithmState>(new ConstantTerminator(false).And(new ThrowingTerminator()), problem);

        any.IsTerminalState(state, RandomNumberGenerator.Create(0)).ShouldBeTrue();
        Should.Throw<InvalidOperationException>(() => all.IsTerminalState(state, RandomNumberGenerator.Create(0)));
    }

    [Fact]
    public void EmptyLogicalTerminators_ShouldUseBooleanIdentity()
    {
        var problem = FuncProblem.Create((int x) => x, DummySearchSpace<int>.Instance, SingleObjective.Minimize);
        var state = new TestAlgorithmState { Value = 1 };
        var scope = ResolutionScope.Create(TestContext.Current.CancellationToken);
        var any = scope.Resolve<int, DummySearchSpace<int>, FuncProblem<int, DummySearchSpace<int>>, TestAlgorithmState>(new AnyTerminator<int>(), problem);
        var all = scope.Resolve<int, DummySearchSpace<int>, FuncProblem<int, DummySearchSpace<int>>, TestAlgorithmState>(new AllTerminator<int>(), problem);

        any.IsTerminalState(state, RandomNumberGenerator.Create(0)).ShouldBeFalse();
        all.IsTerminalState(state, RandomNumberGenerator.Create(0)).ShouldBeTrue();
    }

    [Theory]
    [InlineData("creation")]
    [InlineData("crossover")]
    [InlineData("mutation")]
    [InlineData("refinement")]
    public void PerItemRouting_SkipsEmptyBatchesAndRejectsWrongCardinality(string role)
    {
        var source = new SingleResultOperator();
        Routed(role, source, 0).ShouldBeEmpty();
        source.Invocations.ShouldBe(0);
        Should.Throw<InvalidOperationException>(() => Routed(role, source, 2));
        source.Invocations.ShouldBe(1);
    }

    [Theory]
    [InlineData("creation")]
    [InlineData("crossover")]
    [InlineData("mutation")]
    [InlineData("refinement")]
    public void PerItemRouting_ConcurrentChildrenPreserveSeededResultsAndDraws(string role)
    {
        var sequential = DrawingRouting(role, maxDegreeOfParallelism: 1);
        var concurrent = DrawingRouting(role, maxDegreeOfParallelism: 4);
        concurrent.Results.ShouldBe(sequential.Results);
        concurrent.NextDraw.ShouldBe(sequential.NextDraw);
    }

    [Theory]
    [InlineData("creation")]
    [InlineData("crossover")]
    [InlineData("mutation")]
    [InlineData("refinement")]
    public void PerItemRouting_PreservesDegenerateWeightSemanticsAndDraws(string role)
    {
        var uniform = DrawingRouting(role, maxDegreeOfParallelism: 1, [1, 1]);
        foreach (double[] weights in new double[][] { [double.NaN, double.NegativeInfinity], [double.PositiveInfinity, double.PositiveInfinity] })
        {
            var actual = DrawingRouting(role, maxDegreeOfParallelism: 1, weights);
            actual.Results.ShouldBe(uniform.Results);
            actual.NextDraw.ShouldBe(uniform.NextDraw);
        }

        var certain = DrawingRouting(role, maxDegreeOfParallelism: 1, [0, 1]);
        foreach (double[] weights in new double[][] { [-1, double.PositiveInfinity], [double.NaN, 2], [double.NegativeInfinity, 1] })
        {
            var actual = DrawingRouting(role, maxDegreeOfParallelism: 1, weights);
            actual.Results.ShouldBe(certain.Results);
            actual.NextDraw.ShouldBe(certain.NextDraw);
        }
    }

    private static readonly IProblem<int, DummySearchSpace<int>> RoutingProblem = FuncProblem.Create((int x) => x, DummySearchSpace<int>.Instance, SingleObjective.Minimize);

    private static IReadOnlyList<int> Routed(string role, SingleResultOperator source, int count)
    {
        var scope = ResolutionScope.Create().For<int, DummySearchSpace<int>, IProblem<int, DummySearchSpace<int>>>(RoutingProblem);
        var random = new SequenceRandomNumberGenerator();
        var inputs = Enumerable.Range(0, count).ToArray();
        return role switch
        {
            "creation" => scope.Resolve(new ChoosePerItemOperator<Creation, int>([(IOperator<Creation, int>)source])).Create(count, random),
            "crossover" => scope.Resolve(new ChoosePerItemOperator<Crossover, int>([(IOperator<Crossover, int>)source])).Cross(inputs.Select(x => Parents.From(x, x)).ToArray(), random),
            "mutation" => scope.Resolve(new ChoosePerItemOperator<Mutation, int>([(IOperator<Mutation, int>)source])).Mutate(inputs, random),
            "refinement" => scope.Resolve(new ChoosePerItemOperator<Refinement, int>([(IOperator<Refinement, int>)source])).Refine(inputs, random),
            _ => throw new ArgumentOutOfRangeException(nameof(role))
        };
    }

    private static (IReadOnlyList<int> Results, int NextDraw) DrawingRouting(string role, int maxDegreeOfParallelism, IReadOnlyList<double>? suppliedWeights = null)
    {
        var scope = ResolutionScope.Create().For<int, DummySearchSpace<int>, IProblem<int, DummySearchSpace<int>>>(RoutingProblem);
        var random = RandomNumberGenerator.Create(42);
        var inputs = Enumerable.Range(0, 32).ToArray();
        IReadOnlyList<double> weights = suppliedWeights ?? [1, 3];
        IReadOnlyList<int> result = role switch
        {
            "creation" => scope.Resolve(ChoosePerItemOperator.Create([new DrawingCreator(100) { MaxDegreeOfParallelism = maxDegreeOfParallelism }, new DrawingCreator(200) { MaxDegreeOfParallelism = maxDegreeOfParallelism }], weights)).Create(32, random),
            "crossover" => scope.Resolve(ChoosePerItemOperator.Create([new DrawingCrossover(100) { MaxDegreeOfParallelism = maxDegreeOfParallelism }, new DrawingCrossover(200) { MaxDegreeOfParallelism = maxDegreeOfParallelism }], weights)).Cross(inputs.Select(x => Parents.From(x, x)).ToArray(), random),
            "mutation" => scope.Resolve(ChoosePerItemOperator.Create([new DrawingMutator(100) { MaxDegreeOfParallelism = maxDegreeOfParallelism }, new DrawingMutator(200) { MaxDegreeOfParallelism = maxDegreeOfParallelism }], weights)).Mutate(inputs, random),
            "refinement" => scope.Resolve(ChoosePerItemOperator.Create([new DrawingRefiner(100) { MaxDegreeOfParallelism = maxDegreeOfParallelism }, new DrawingRefiner(200) { MaxDegreeOfParallelism = maxDegreeOfParallelism }], weights)).Refine(inputs, random),
            _ => throw new ArgumentOutOfRangeException(nameof(role))
        };
        return (result, random.NextInt(int.MaxValue));
    }

    private sealed record DrawingCreator(int Offset) : SingleCandidateCreator<int>
    {
        public override int CreateCandidate(IRandomNumberGenerator random) => Offset + random.NextInt(1000);
    }

    private sealed record DrawingCrossover(int Offset) : SingleCandidateCrossover<int>
    {
        public override int CrossParents(Parents<int> parents, IRandomNumberGenerator random) => parents.Parent1 + Offset + random.NextInt(1000);
    }

    private sealed record DrawingMutator(int Offset) : SingleCandidateMutator<int>
    {
        public override int MutateCandidate(int parent, IRandomNumberGenerator random) => parent + Offset + random.NextInt(1000);
    }

    private sealed record DrawingRefiner(int Offset) : SingleCandidateRefiner<int>
    {
        public override int RefineCandidate(int candidate, IRandomNumberGenerator random) => candidate + Offset + random.NextInt(1000);
    }

    private sealed record AddOffsetMutator(int Offset) : SingleCandidateMutator<int, DummySearchSpace<int>>
    {
        public override int MutateCandidate(int parent, IRandomNumberGenerator random, DummySearchSpace<int> searchSpace) => parent + Offset;
    }

    private sealed record ConstantCreator(int Value) : SingleCandidateCreator<int, DummySearchSpace<int>>
    {
        public override int CreateCandidate(IRandomNumberGenerator random, DummySearchSpace<int> searchSpace) => Value;
    }

    private sealed record FirstParentCrossover(int Offset) : SingleCandidateCrossover<int, DummySearchSpace<int>>
    {
        public override int CrossParents(Parents<int> parents, IRandomNumberGenerator random, DummySearchSpace<int> searchSpace) => parents.Parent1 + Offset;
    }

    private sealed record SecondParentCrossover(int Offset) : SingleCandidateCrossover<int, DummySearchSpace<int>>
    {
        public override int CrossParents(Parents<int> parents, IRandomNumberGenerator random, DummySearchSpace<int> searchSpace) => parents.Parent2 + Offset;
    }

    private sealed record AddToStateInterceptor(int Offset)
        : StatelessInterceptor<int, DummySearchSpace<int>, IProblem<int, DummySearchSpace<int>>, TestAlgorithmState>
    {
        public override TestAlgorithmState Transform(TestAlgorithmState currentState, TestAlgorithmState? previousState, IRandomNumberGenerator random, DummySearchSpace<int> searchSpace, IProblem<int, DummySearchSpace<int>> problem) =>
            currentState with { Value = currentState.Value + Offset };
    }

    private sealed record RecordingStateInterceptor(Action<(TestAlgorithmState? PreviousState, IRandomNumberGenerator Random)> RecordObservation)
        : StatelessInterceptor<int, DummySearchSpace<int>, IProblem<int, DummySearchSpace<int>>, TestAlgorithmState>
    {
        public override TestAlgorithmState Transform(TestAlgorithmState currentState, TestAlgorithmState? previousState, IRandomNumberGenerator random, DummySearchSpace<int> searchSpace, IProblem<int, DummySearchSpace<int>> problem)
        {
            RecordObservation((previousState, random));
            return currentState;
        }
    }

    private sealed record OffsetEvaluator(int Offset) : SingleCandidateEvaluator<int>
    {
        public override ObjectiveVector EvaluateCandidate(int candidate, IRandomNumberGenerator random) => new(candidate + Offset);
    }

    private sealed record FirstCandidatesSelector : StatelessSelector<int>
    {
        public override IReadOnlyList<EvaluatedCandidate<int>> Select(IReadOnlyList<EvaluatedCandidate<int>> population, ObjectiveDirections objective, int count, IRandomNumberGenerator random) =>
            population.Take(count).ToArray();
    }

    private sealed record LastCandidatesSelector : StatelessSelector<int>
    {
        public override IReadOnlyList<EvaluatedCandidate<int>> Select(IReadOnlyList<EvaluatedCandidate<int>> population, ObjectiveDirections objective, int count, IRandomNumberGenerator random) =>
            population.TakeLast(count).ToArray();
    }

    private sealed record PreviousCandidatesReplacer : StatelessReplacer<int>
    {
        public override IReadOnlyList<EvaluatedCandidate<int>> Replace(IReadOnlyList<EvaluatedCandidate<int>> previousPopulation, IReadOnlyList<EvaluatedCandidate<int>> offspringPopulation, ObjectiveDirections objective, int count, IRandomNumberGenerator random) =>
            previousPopulation.Take(count).ToArray();
    }

    private sealed record OffspringCandidatesReplacer : StatelessReplacer<int>
    {
        public override IReadOnlyList<EvaluatedCandidate<int>> Replace(IReadOnlyList<EvaluatedCandidate<int>> previousPopulation, IReadOnlyList<EvaluatedCandidate<int>> offspringPopulation, ObjectiveDirections objective, int count, IRandomNumberGenerator random) =>
            offspringPopulation.Take(count).ToArray();
    }

    private sealed record ConstantTerminator(bool Result)
        : StatelessTerminator<int, DummySearchSpace<int>, IProblem<int, DummySearchSpace<int>>, TestAlgorithmState>
    {
        public override bool IsTerminalState(TestAlgorithmState state, IRandomNumberGenerator random, DummySearchSpace<int> searchSpace, IProblem<int, DummySearchSpace<int>> problem) => Result;
    }

    private sealed record ThrowingTerminator
        : StatelessTerminator<int, DummySearchSpace<int>, IProblem<int, DummySearchSpace<int>>, TestAlgorithmState>
    {
        public override bool IsTerminalState(TestAlgorithmState state, IRandomNumberGenerator random, DummySearchSpace<int> searchSpace, IProblem<int, DummySearchSpace<int>> problem) =>
            throw new InvalidOperationException("This terminator should not be reached.");
    }

    private static IReadOnlyList<EvaluatedCandidate<int>> CreateEvaluatedCandidates(params int[] candidates) =>
        candidates.Select(candidate => EvaluatedCandidate.From(candidate, new ObjectiveVector(candidate))).ToArray();

    private sealed record TestAlgorithmState : SearchState
    {
        public required int Value { get; init; }
    }

    private sealed class CountingExecutionMutator : IOperator<Mutation, int>
    {
        public int ExecutionsCreated { get; private set; }

        // Each executor owns its call count.
        IExecutor IOperator<int>.CreateExecutor<TSearchSpace, TProblem, TSearchState>(
            ResolutionScope<int, TSearchSpace, TProblem, TSearchState> scope)
        {
            ExecutionsCreated++;
            return new Executor();
        }

        private sealed class Executor : MutationExecutor<int>
        {
            private int invocations;

            public override IReadOnlyList<int> Mutate(IReadOnlyList<int> parents, IRandomNumberGenerator random)
            {
                var calls = ++invocations;
                return parents.Select(parent => parent + calls).ToArray();
            }
        }
    }

    private delegate IReadOnlyList<int> MutationCallback(
        IReadOnlyList<int> parents,
        IRandomNumberGenerator random,
        DummySearchSpace<int> searchSpace,
        IProblem<int, DummySearchSpace<int>> problem);

    private sealed record CallbackExecutionMutator(MutationCallback Callback)
        : Mutator<int, DummySearchSpace<int>, IProblem<int, DummySearchSpace<int>>>
    {
        protected override IMutationExecutor<int> CreateExecutor<TSearchState>(ResolutionScope<int, DummySearchSpace<int>, IProblem<int, DummySearchSpace<int>>, TSearchState> scope) =>
            new Executor(Callback, scope.Problem);

        private sealed class Executor(MutationCallback callback, IProblem<int, DummySearchSpace<int>> problem)
            : MutationExecutor<int>
        {
            private readonly DummySearchSpace<int> searchSpace = problem.SearchSpace;

            public override IReadOnlyList<int> Mutate(
                IReadOnlyList<int> parents, IRandomNumberGenerator random) =>
                callback(parents, random, searchSpace, problem);
        }
    }
}

/// <summary>
/// Names the run's triple once for this file. Every mutator exercised here is authored over
/// <see cref="DummySearchSpace{T}"/>, so the triple is the same at every call site and repeating it per resolution
/// would only obscure what each test is actually asserting.
/// </summary>

/// <summary>
/// Names the run's triple once for this file. Every operator exercised here is authored over
/// <see cref="DummySearchSpace{T}"/>, so the triple is the same at every call site and repeating it per resolution
/// would only obscure what each test is actually asserting.
/// </summary>
file static class OperatorResolution
{
    private static readonly FuncProblem<int, DummySearchSpace<int>> Problem = FuncProblem.Create(static (int x) => x, DummySearchSpace<int>.Instance, SingleObjective.Minimize);
    extension(ResolutionScope scope)
    {
        public ICreationExecutor<int> ResolveCreator(IOperator<Creation, int> creator) =>
            scope.Resolve<int, DummySearchSpace<int>, FuncProblem<int, DummySearchSpace<int>>>(creator, Problem);

        public ICrossoverExecutor<int> ResolveCrossover(IOperator<Crossover, int> crossover) =>
            scope.Resolve<int, DummySearchSpace<int>, FuncProblem<int, DummySearchSpace<int>>>(crossover, Problem);

        public IMutationExecutor<int> ResolveMutator(IOperator<Mutation, int> mutator) =>
            scope.Resolve<int, DummySearchSpace<int>, FuncProblem<int, DummySearchSpace<int>>>(mutator, Problem);

        public IEvaluationExecutor<int> ResolveEvaluator(IOperator<Evaluation, int> evaluator) =>
            scope.Resolve<int, DummySearchSpace<int>, FuncProblem<int, DummySearchSpace<int>>>(evaluator, Problem);

        public ISelectionExecutor<int> ResolveSelector(IOperator<Selection, int> selector) =>
            scope.Resolve<int, DummySearchSpace<int>, FuncProblem<int, DummySearchSpace<int>>>(selector, Problem);

        public IReplacementExecutor<int> ResolveReplacer(IOperator<Replacement, int> replacer) =>
            scope.Resolve<int, DummySearchSpace<int>, FuncProblem<int, DummySearchSpace<int>>>(replacer, Problem);
    }

    extension(IOperator<Creation, int> creator)
    {
        public ICreationExecutor<int> CreateCreatorExecutor() =>
            ResolutionScope.Create().ResolveCreator(creator);
    }

    extension(IOperator<Crossover, int> crossover)
    {
        public ICrossoverExecutor<int> CreateCrossoverExecutor() =>
            ResolutionScope.Create().ResolveCrossover(crossover);
    }

    extension(IOperator<Mutation, int> mutator)
    {
        public IMutationExecutor<int> CreateMutatorExecutor() =>
            ResolutionScope.Create().ResolveMutator(mutator);
    }
}
