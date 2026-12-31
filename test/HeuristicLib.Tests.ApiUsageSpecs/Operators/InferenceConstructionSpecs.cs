using HEAL.HeuristicLib.Composition;
using HEAL.HeuristicLib.Evolutionary;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.RealVectors;
using HEAL.HeuristicLib.TestFunctions;
using UniformDistributedCreator = HEAL.HeuristicLib.RealVectors.UniformDistributedCreator;

namespace HEAL.HeuristicLib.Tests.ApiUsageSpecs.Operators;

public class InferenceConstructionSpecs
{
    [Fact]
    public void Create_AcceptsTheOptionalMembers()
    {
        var problem = new TestFunctionProblem(new RastriginFunction(dimension: 3));
        var algorithm = CreateAlgorithm(problem);
        var adaptation = new ScaleAdaptation();

        var cycle = CycleAlgorithm.Create([algorithm], maximumCycles: 2);
        var repeating = RepeatingEvaluator.Create(
            algorithm.Evaluator, repetitions: 3, ObjectiveVectorAggregation.Median, maxDegreeOfParallelism: -1);
        var relative = RelativeQualityEvaluator.Create(algorithm.Evaluator, bestKnown: 0.0, RelativeQualityZeroBestKnownPolicy.Difference);
        var strategy = EvolutionStrategy.Create(algorithm.Creator, algorithm.Mutator, mutationStrengthAdaptation: adaptation);

        cycle.MaximumCycles.ShouldBe(2);
        repeating.Aggregator.ShouldBe(ObjectiveVectorAggregation.Median);
        repeating.MaxDegreeOfParallelism.ShouldBe(-1);
        relative.ZeroBestKnownPolicy.ShouldBe(RelativeQualityZeroBestKnownPolicy.Difference);
        strategy.MutationStrengthAdaptation.ShouldBeSameAs(adaptation);
    }

    [Fact]
    public void EveryCompositionHasAStaticFactoryEqualToItsFluentForm()
    {
        var problem = new TestFunctionProblem(new RastriginFunction(dimension: 3));
        var (creator, crossover, mutator) = (CreateAlgorithm(problem).Creator, CreateAlgorithm(problem).Crossover, CreateAlgorithm(problem).Mutator);
        var selector = CreateAlgorithm(problem).Selector;
        var evaluator = CreateAlgorithm(problem).Evaluator;
        var refiner = MutationRefiner.Create(mutator);
        var trigger = Trigger.EveryNthIteration(5);
        var outside = new OutsideSearchSpaceCondition<RealVector>();

        mutator.AsRefiner().ShouldBe(refiner);
        refiner.AsMutator().ShouldBe(RefinementMutator.Create(refiner));
        creator.AsMutator().ShouldBe(CreationMutator.Create(creator));
        crossover.AsMutator(creator).ShouldBe(CrossoverMutator.Create(crossover, creator));
        selector.AsReplacer(previousPopulationCompetes: true).ShouldBe(SelectionReplacer.Create(selector, previousPopulationCompetes: true));

        creator.TransformWith(refiner).ShouldBe(RefinedOperator.Create(creator, refiner));
        crossover.TransformWith(refiner).ShouldBe(RefinedOperator.Create(crossover, refiner));
        mutator.TransformWith(refiner).ShouldBe(RefinedOperator.Create(mutator, refiner));

        mutator.Then(mutator, mutator).ShouldBe(PipelineOperator.Create(mutator, mutator, mutator));
        mutator.AsIterated(3).ShouldBe(IteratedOperator.Create(mutator, iterations: 3));
        selector.CycleWith(selector).ShouldBe(CycleOperator.Create(selector, selector));
        selector.CycleWith(selector, trigger).ShouldBe(CycleOperator.Create([selector, selector], trigger));
        evaluator.AppliedWhen(trigger, otherwise: evaluator).ShouldBe(TriggeredOperator.Create(evaluator, trigger, otherwise: evaluator));
        crossover.BestOf(3, evaluator).ShouldBe(BestOfOperator.Create(crossover, trials: 3, evaluator));
        mutator.CheckedForImprovement(evaluator).ShouldBe(ImprovementCheckingOperator.Create(mutator, evaluator));

        mutator.AppliedIf(outside).ShouldBe(ConditionalOperator.Create(mutator, outside, NoChangeMutator<RealVector>.Instance));
        refiner.AppliedIf(outside).ShouldBe(ConditionalOperator.Create(refiner, outside, NoChangeRefiner<RealVector>.Instance));
        evaluator.AppliedIf(outside, evaluator).ShouldBe(ConditionalOperator.Create(evaluator, outside, evaluator));

        selector.Among(selector, poolSize: 0.5).ShouldBe(PreselectingSelector.Create(selector, selector, poolSize: 0.5));
        selector.MixedWith(selector, share: 0.25).ShouldBe(MixedSelector.Create([selector, selector], [0.75, 0.25]));
    }

    [Fact]
    public void StaticAndFluentCompositionHelpers_InferTheirGenericArguments()
    {
        var problem = new TestFunctionProblem(new RastriginFunction(dimension: 3));
        var algorithm = CreateAlgorithm(problem);

        var problemDirectEvaluator = ProblemEvaluator.For(problem);
        var directEvaluator = ProblemEvaluator.For(problem);
        var problemTournamentSelector = TournamentSelector.For(problem, tournamentSize: 3);
        var tournamentSelector = TournamentSelector.For(problem, tournamentSize: 4);
        var randomSelector = RandomSelector.For(problem);
        var bestSelector = BestSelector.For(problem);
        var worstSelector = WorstSelector.For(problem);
        var linearRankSelector = LinearRankSelector.For(problem);
        var generalizedRankSelector = GeneralizedRankSelector.For(problem, pressure: 2.0);
        var proportionalSelector = ProportionalSelector.For(problem, windowing: false);
        var paretoSelector = ParetoCrowdingTournamentSelector.For(problem, dominateOnEqualities: false);
        var commaReplacer = CommaSelectionReplacer.For(problem);
        var plusReplacer = PlusSelectionReplacer.For(problem);
        var elitismReplacer = ElitismReplacer.For(problem, elites: 2);
        var paretoReplacer = ParetoCrowdingReplacer.For(problem, dominateOnEqualities: true);
        var randomCrossover = RandomCrossover.For(problem, bias: 0.75);
        IOperator<Interception<PopulationState<RealVector>>, RealVector> identityInterceptor = new IdentityInterceptor<RealVector, PopulationState<RealVector>>();
        var reconfiguredAlgorithm = algorithm with
        {
            Evaluator = directEvaluator,
            Selector = tournamentSelector,
            Interceptor = identityInterceptor
        };

        var pipelineMutator = PipelineOperator.Create(algorithm.Mutator, algorithm.Mutator);
        var fluentPipelineMutator = algorithm.Mutator.Then(algorithm.Mutator);
        var mutatedCreator = MutatedOperator.Create(algorithm.Creator, algorithm.Mutator);
        var fluentMutatedCreator = algorithm.Creator.TransformWith(algorithm.Mutator);
        var mutatedCrossover = MutatedOperator.Create(algorithm.Crossover, algorithm.Mutator);
        var fluentMutatedCrossover = algorithm.Crossover.TransformWith(algorithm.Mutator);
        var pipelineInterceptor = PipelineOperator.Create(identityInterceptor, identityInterceptor);
        var fluentPipelineInterceptor = identityInterceptor.Then(identityInterceptor);
        var countingInterceptor = new Counter();
        var measuredInterceptor = new Duration();
        var eliteSelector = EliteSelector.Create(algorithm.Selector, elites: 1);
        var fluentEliteSelector = algorithm.Selector.CombinedWithElites(elites: 1);
        var genderSpecificSelector = GenderSpecificSelector.Create(algorithm.Selector, algorithm.Selector);
        var fluentGenderSpecificSelector = algorithm.Selector.PairWith(algorithm.Selector);
        var objectiveProjectingSelector = ObjectiveProjectingSelector.Create(algorithm.Selector, objective: 0);
        var fluentObjectiveProjectingSelector = algorithm.Selector.OnObjective(0);
        var distinctParentPairsSelector = DistinctParentPairsSelector.Create(algorithm.Selector, maximumAttempts: 3);
        var fluentDistinctParentPairsSelector = algorithm.Selector.DistinctParentPairs(maximumAttempts: 3);
        var predefinedCreator = PredefinedCandidatesCreator.Create([RealVector.Create(0.0)], algorithm.Creator);
        var fluentPredefinedCreator = algorithm.Creator.SeededWith([RealVector.Create(0.0)]);
        var unchangedMutator = NoChangeMutator.For(problem);
        var firstParentCrossover = SelectFirstParentCrossover.For(problem);
        var secondParentCrossover = SelectSecondParentCrossover.For(problem);
        var iterationTerminator = AfterIterationsTerminator.For(problem, maximumIterations: 3);
        var stagnationTerminator = StagnationTerminator.For(problem, stagnationThreshold: 4);
        var targetTerminator = TargetTerminator.For(problem, new ObjectiveVector(0.0));
        var neverTerminator = NeverTerminator.For(problem);

        var firstTerminator = algorithm.TerminatedAfterIterations(2).Terminator;
        var secondTerminator = algorithm.TerminatedAfterIterations(3).Terminator;
        var anyTerminator = AnyTerminator.Create(firstTerminator, secondTerminator);
        var fluentAnyTerminator = firstTerminator.Or(secondTerminator);
        var allTerminator = AllTerminator.Create(firstTerminator, secondTerminator);
        var fluentAllTerminator = firstTerminator.And(secondTerminator);
        var countingTerminator = new Counter();
        var measuredTerminator = new Duration();
        var terminatedAlgorithm = StateTerminatedAlgorithm.Create(algorithm, firstTerminator);
        var fluentTerminatedAlgorithm = algorithm.TerminatedBy(firstTerminator);

        var firstStage = algorithm.TerminatedAfterIterations(2);
        var secondStage = algorithm.TerminatedAfterIterations(3);
        var pipelineAlgorithm = PipelineAlgorithm.Create(firstStage, secondStage);
        var fluentPipelineAlgorithm = firstStage.Then(secondStage);
        var cycleAlgorithm = CycleAlgorithm.Create(firstStage, secondStage);
        var fluentCycleAlgorithm = firstStage.CycleWith(secondStage, maximumCycles: 2);
        var fluentMultiCycleAlgorithm = firstStage.CycleWith([secondStage], maximumCycles: 2);
        var interfacePipelineAlgorithm = PipelineAlgorithm.Create(firstStage.Algorithm, firstStage);

        problemDirectEvaluator.ShouldBeOfType<ProblemEvaluator<RealVector>>();
        directEvaluator.ShouldBeOfType<ProblemEvaluator<RealVector>>();
        problemTournamentSelector.TournamentSize.ShouldBe(3);
        tournamentSelector.TournamentSize.ShouldBe(4);
        randomSelector.ShouldBeOfType<RandomSelector<RealVector>>();
        bestSelector.ShouldBeOfType<BestSelector<RealVector>>();
        worstSelector.ShouldBeOfType<WorstSelector<RealVector>>();
        linearRankSelector.ShouldBeOfType<LinearRankSelector<RealVector>>();
        generalizedRankSelector.Pressure.ShouldBe(2.0);
        proportionalSelector.Windowing.ShouldBeFalse();
        paretoSelector.ShouldBeOfType<ParetoCrowdingTournamentSelector<RealVector>>();
        commaReplacer.ShouldBeOfType<CommaSelectionReplacer<RealVector>>();
        plusReplacer.ShouldBeOfType<PlusSelectionReplacer<RealVector>>();
        elitismReplacer.Elites.ShouldBe(2);
        paretoReplacer.ShouldBeOfType<ParetoCrowdingReplacer<RealVector>>();
        randomCrossover.Bias.ShouldBe(0.75);
        fluentCycleAlgorithm.MaximumCycles.ShouldBe(2);
        fluentMultiCycleAlgorithm.MaximumCycles.ShouldBe(2);
        identityInterceptor.ShouldBeOfType<IdentityInterceptor<RealVector, PopulationState<RealVector>>>();
        reconfiguredAlgorithm.Evaluator.ShouldBeSameAs(directEvaluator);
        reconfiguredAlgorithm.Selector.ShouldBeSameAs(tournamentSelector);
        reconfiguredAlgorithm.Interceptor.ShouldBeSameAs(identityInterceptor);
        pipelineMutator.ChildOperators.Count.ShouldBe(2);
        fluentPipelineMutator.ChildOperators.Count.ShouldBe(2);
        mutatedCreator.ChildOperator.ShouldBeSameAs(algorithm.Creator);
        fluentMutatedCreator.ChildOperator.ShouldBeSameAs(algorithm.Creator);
        mutatedCrossover.ChildOperator.ShouldBeSameAs(algorithm.Crossover);
        fluentMutatedCrossover.ChildOperator.ShouldBeSameAs(algorithm.Crossover);
        pipelineInterceptor.ChildOperators.Count.ShouldBe(2);
        fluentPipelineInterceptor.ChildOperators.Count.ShouldBe(2);
        identityInterceptor.Substitute(identityInterceptor.Invocations.Counting(countingInterceptor)).ShouldNotBeSameAs(identityInterceptor);
        identityInterceptor.Substitute(identityInterceptor.Invocations.Timing(measuredInterceptor)).ShouldNotBeSameAs(identityInterceptor);
        eliteSelector.SelectorForRemaining.ShouldBeSameAs(algorithm.Selector);
        fluentEliteSelector.SelectorForRemaining.ShouldBeSameAs(algorithm.Selector);
        genderSpecificSelector.FemaleSelector.ShouldBeSameAs(algorithm.Selector);
        fluentGenderSpecificSelector.MaleSelector.ShouldBeSameAs(algorithm.Selector);
        objectiveProjectingSelector.Selector.ShouldBeSameAs(algorithm.Selector);
        fluentObjectiveProjectingSelector.Selector.ShouldBeSameAs(algorithm.Selector);
        distinctParentPairsSelector.MaximumAttempts.ShouldBe(3);
        fluentDistinctParentPairsSelector.MaximumAttempts.ShouldBe(3);
        predefinedCreator.PredefinedCandidates.Count.ShouldBe(1);
        fluentPredefinedCreator.PredefinedCandidates.Count.ShouldBe(1);
        unchangedMutator.ShouldBeSameAs(NoChangeMutator<RealVector>.Instance);
        firstParentCrossover.ShouldBeSameAs(SelectFirstParentCrossover<RealVector>.Instance);
        secondParentCrossover.ShouldBeSameAs(SelectSecondParentCrossover<RealVector>.Instance);
        iterationTerminator.MaximumIterations.ShouldBe(3);
        stagnationTerminator.ShouldBeOfType<StagnationTerminator<RealVector>>();
        targetTerminator.Target.ShouldBe(new ObjectiveVector(0.0));
        neverTerminator.ShouldBeOfType<NeverTerminator<RealVector>>();
        anyTerminator.ShouldNotBeNull();
        fluentAnyTerminator.ShouldNotBeNull();
        allTerminator.ShouldNotBeNull();
        fluentAllTerminator.ShouldNotBeNull();
        firstTerminator.Substitute(firstTerminator.Invocations.Counting(countingTerminator)).ShouldNotBeSameAs(firstTerminator);
        firstTerminator.Substitute(firstTerminator.Invocations.Timing(measuredTerminator)).ShouldNotBeSameAs(firstTerminator);
        terminatedAlgorithm.Algorithm.ShouldBeSameAs(algorithm);
        fluentTerminatedAlgorithm.Algorithm.ShouldBeSameAs(algorithm);
        pipelineAlgorithm.Algorithms.Count.ShouldBe(2);
        pipelineAlgorithm.Algorithms[0].ShouldBeSameAs(firstStage);
        fluentPipelineAlgorithm.Algorithms.Count.ShouldBe(2);
        fluentPipelineAlgorithm.Algorithms[0].ShouldBeSameAs(firstStage);
        cycleAlgorithm.Algorithms.Count.ShouldBe(2);
        cycleAlgorithm.Algorithms[0].ShouldBeSameAs(firstStage);
        fluentCycleAlgorithm.Algorithms.Count.ShouldBe(2);
        fluentCycleAlgorithm.Algorithms[0].ShouldBeSameAs(firstStage);
        interfacePipelineAlgorithm.Algorithms[0].ShouldBeSameAs(firstStage.Algorithm);
    }

    [Fact]
    public void SmallRecordHelpers_InferTheirGenericArguments()
    {
        var first = RealVector.Repeat(1.0, 3);
        var second = RealVector.Repeat(2.0, 3);
        var parents = Parents.From(first, second);
        var fluentParents = (first, second).ToParents();
        var evaluatedCandidate = EvaluatedCandidate.From(first, new ObjectiveVector(1.0));
        var singleSolutionState = SingleSolutionState.From(evaluatedCandidate);
        var fluentSingleSolutionState = evaluatedCandidate.ToSingleSolutionState();
        var population = Population.From([evaluatedCandidate]);
        var populationState = PopulationState.From(population);
        var fluentPopulationState = population.ToPopulationState();
        var bestMedianWorst = BestMedianWorstEntry.From(evaluatedCandidate, evaluatedCandidate, evaluatedCandidate);

        parents.Parent1.ShouldBeSameAs(first);
        fluentParents.Parent2.ShouldBeSameAs(second);
        singleSolutionState.EvaluatedCandidate.ShouldBeSameAs(evaluatedCandidate);
        fluentSingleSolutionState.EvaluatedCandidate.ShouldBeSameAs(evaluatedCandidate);
        populationState.Population.ShouldBeSameAs(population);
        fluentPopulationState.Population.ShouldBeSameAs(population);
        bestMedianWorst.Best.ShouldBeSameAs(evaluatedCandidate);
    }

    private static GeneticAlgorithm<RealVector> CreateAlgorithm(TestFunctionProblem problem)
    {
        return new GeneticAlgorithm<RealVector>
        {
            PopulationSize = 10,
            MaximumGenerations = 2,
            Creator = new UniformDistributedCreator(problem.SearchSpace),
            Crossover = new UniformArithmeticCrossover(),
            Mutator = new GaussianMutator(positions: 0.2, mutationStrength: 0.1),
            Selector = TournamentSelector.For(problem, tournamentSize: 2)
        };
    }

    /// <summary>
    /// One problem argument yields the problem, the candidate and the search space, all inferred.
    /// </summary>
    /// <remarks>
    /// This is the mechanism the algorithm arity reduction stands on. Once an algorithm names only its candidate,
    /// nothing on the receiver says what search space a run uses, and a plain <c>TProblem problem</c> parameter
    /// cannot supply it: the search space sits in constraint position, where C# inference does not reach. Naming the
    /// problem's own type on <see cref="Problem{TSelf,TCandidate,TSearchSpace}"/> is what makes all three
    /// inferable from the single argument a user already passes.
    /// <para>
    /// Every problem declares it, so this holds for problems that state no operator recommendations at all, which is what
    /// the anchor being a problem contract rather than a defaults one is about.
    /// </para>
    /// </remarks>
    [Fact]
    public void OneProblemArgument_InfersTheProblemTheCandidateAndTheSearchSpace()
    {
        var problem = new TestFunctionProblem(new RastriginFunction(dimension: 3));

        var (problemType, candidate, searchSpace) = DescribeRun(problem);

        problemType.ShouldBe(typeof(TestFunctionProblem));
        candidate.ShouldBe(typeof(RealVector));
        searchSpace.ShouldBe(typeof(BoundedRealVectorSearchSpace));
    }

    /// <summary>Shaped like the run methods the algorithm package will declare, and nothing is named at the call.</summary>
    private static (Type Problem, Type Candidate, Type SearchSpace) DescribeRun<TProblem, TCandidate, TSearchSpace>(
#pragma warning disable S1172 // the argument only supplies the types
        Problem<TProblem, TCandidate, TSearchSpace> problem)
#pragma warning restore S1172
        where TProblem : Problem<TProblem, TCandidate, TSearchSpace>
        where TSearchSpace : class, ISearchSpace<TCandidate> =>
        (typeof(TProblem), typeof(TCandidate), typeof(TSearchSpace));
}
