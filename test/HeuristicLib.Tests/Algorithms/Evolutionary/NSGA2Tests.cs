using HEAL.HeuristicLib.Permutations;
using HEAL.HeuristicLib.RealVectors;
using HEAL.HeuristicLib.TestFunctions;
using HEAL.HeuristicLib.Tests.Algorithms;
using HEAL.HeuristicLib.Tests.TestSupport;
using HEAL.HeuristicLib.Tests.TestSupport.Mocks;
using HEAL.HeuristicLib.TravelingSalesman;

namespace HEAL.HeuristicLib.Tests.Evolutionary;

public class NSGA2Tests
{
    // The population is a, b and c with the same objective vector (1, 1) and d with (0, 3), both minimized. The children are
    // x with (0, 4), which only d dominates, and three bad ones, which all of them dominate.
    // Survival, equal vectors do not dominate: the first front is a, b, c and d, which fills the population.
    // Survival, equal vectors dominate: the fronts are a and d, then b and x, then c, so x takes the place of c.
    // Parents: with 100 participants a and d take part in every tournament in practice. The copies b and c can win only if
    // a does not dominate them.
    [Theory]
    [InlineData(true, true, new[] { "a", "b", "d", "x" })]
    [InlineData(false, false, new[] { "a", "b", "c", "d" })]
    [InlineData(false, true, new[] { "a", "b", "d", "x" })]
    [InlineData(true, false, new[] { "a", "b", "c", "d" })]
    public void DominateOnEqualities_DecidesSurvivalAndASuppliedSelectorKeepsItsOwnOption(
        bool selectorOption, bool dominateOnEqualities, string[] expectedSurvivors)
    {
        var problem = FuncProblem.Create(
            (string name) => name == "x" ? new ObjectiveVector(0, 4) : new ObjectiveVector(9, 9),
            DummySearchSpace<string>.Instance, MultiObjective.Minimize(2));
        var population = Population.From(
            ["a", "b", "c", "d"],
            [new ObjectiveVector(1, 1), new ObjectiveVector(1, 1), new ObjectiveVector(1, 1), new ObjectiveVector(0, 3)])
            .ToPopulationState();
        var algorithm = NSGA2.Create(
            new UnusedCreator(), SelectFirstParentCrossover<string>.Instance, new OneGoodChildMutator(),
            selector: new ParetoCrowdingTournamentSelector<string>(selectorOption) { TournamentSize = 100 },
            populationSize: 4, maximumGenerations: 1, mutationRate: 1, dominateOnEqualities: dominateOnEqualities);
        var parents = new List<string>();

        var state = algorithm.CreateRun(problem, RandomNumberGenerator.Create(1),
            [algorithm.Selector.Invocations.Observing(call => parents.AddRange(call.Selected.Select(parent => parent.Candidate)))],
            cancellationToken: TestContext.Current.CancellationToken).Complete(population);

        state.Population.Candidates.Order().ShouldBe(expectedSurvivors);
        parents.Any(parent => parent is "b" or "c").ShouldBe(!selectorOption);
    }

    [Fact]
    public void ByDefault_EqualObjectiveVectorsDominateInSelectionAndSurvival()
    {
        var algorithm = AlgorithmTrial.Nsga2(ExecutorConstruction.RealVectorSpace);

        algorithm.DominateOnEqualities.ShouldBeTrue();
        algorithm.Selector.ShouldBeOfType<ParetoCrowdingTournamentSelector<RealVector>>().DominateOnEqualities.ShouldBeTrue();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TheFactories_GiveTheDefaultSelectorTheOptionOfTheAlgorithm(bool dominateOnEqualities)
    {
        var problem = new TravelingSalesmanProblem();
        NSGA2<Permutation>[] algorithms =
        [
            NSGA2.For(problem, dominateOnEqualities: dominateOnEqualities),
            NSGA2.For(problem.SearchSpace, dominateOnEqualities: dominateOnEqualities),
            NSGA2.Create(new RandomPermutationCreator(), new OrderCrossover(), new InversionMutator(),
                dominateOnEqualities: dominateOnEqualities)
        ];

        foreach (var algorithm in algorithms)
        {
            algorithm.DominateOnEqualities.ShouldBe(dominateOnEqualities);
            algorithm.Selector.ShouldBeOfType<ParetoCrowdingTournamentSelector<Permutation>>()
                .DominateOnEqualities.ShouldBe(dominateOnEqualities);
        }
    }

    [Fact]
    public void Reevaluation_SuppliesTheSameRefreshedParentsToSelectionAndSurvival()
    {
        var problem = new MultiObjectiveTestFunctionProblem(new Zdt1(dimension: 3));
        var algorithm = AlgorithmTrial.Nsga2(problem.SearchSpace) with { MaximumGenerations = 2, Reevaluation = Trigger.EveryIteration() };
        var evaluations = new List<EvaluationObservation<RealVector>>();
        var selectedFrom = new List<EvaluatedCandidate<RealVector>>();
        var run = algorithm.CreateRun(problem, RandomNumberGenerator.Create(42),
            [algorithm.Evaluator.Invocations.Observing(evaluations.Add),
             algorithm.Selector.Invocations.Observing(call => selectedFrom.AddRange(call.Population))],
            cancellationToken: TestContext.Current.CancellationToken);

        var states = run.Stream().ToList();

        // The initial population, its reevaluation and the offspring.
        evaluations.Count.ShouldBe(3);
        selectedFrom.Count.ShouldBe(algorithm.PopulationSize);
        for (var i = 0; i < selectedFrom.Count; i++)
            selectedFrom[i].ShouldNotBeSameAs(states[0].Population.EvaluatedCandidates[i]);

        var survivors = states[1].Population.EvaluatedCandidates;
        var survivingParents = survivors.Where(survivor => selectedFrom.Any(parent => ReferenceEquals(parent, survivor))).ToArray();
        survivingParents.ShouldNotBeEmpty();
        survivors.Except(survivingParents).ShouldAllBe(survivor => evaluations[2].Candidates.Contains(survivor.Candidate));
    }

    // A lone candidate is the whole first front, so selection must pick it and a nondominated candidate must survive.
    [Fact]
    public void SingletonPopulation_EvolvesThroughDefaultParetoSelectionAndSurvival()
    {
        var problem = new MultiObjectiveTestFunctionProblem(new Zdt1(dimension: 3));
        var algorithm = AlgorithmTrial.Nsga2(problem.SearchSpace) with { PopulationSize = 1, MaximumGenerations = 4 };
        algorithm.Selector.ShouldBeOfType<ParetoCrowdingTournamentSelector<RealVector>>();
        var selections = new List<SelectionObservation<RealVector>>();
        var evaluations = new List<EvaluationObservation<RealVector>>();
        var run = algorithm.CreateRun(problem, RandomNumberGenerator.Create(42),
            [algorithm.Selector.Invocations.Observing(selections.Add),
             algorithm.Evaluator.Invocations.Observing(evaluations.Add)], cancellationToken: TestContext.Current.CancellationToken);

        var states = run.Stream().ToList();

        states.Count.ShouldBe(4);
        selections.Count.ShouldBe(3);
        evaluations.Count.ShouldBe(4);
        for (var i = 0; i < selections.Count; i++)
        {
            var parent = states[i].Population.EvaluatedCandidates.ShouldHaveSingleItem();
            selections[i].Population.ShouldHaveSingleItem().ShouldBeSameAs(parent);
            selections[i].Selected.Count.ShouldBe(2);
            selections[i].Selected.ShouldAllBe(selected => ReferenceEquals(selected, parent));

            var child = evaluations[i + 1].Candidates.ShouldHaveSingleItem();
            var childObjectives = evaluations[i + 1].ObjectiveVectors.ShouldHaveSingleItem();
            var survivor = states[i + 1].Population.EvaluatedCandidates.ShouldHaveSingleItem();
            (ReferenceEquals(survivor, parent) || ReferenceEquals(survivor.Candidate, child)).ShouldBeTrue();
            var other = ReferenceEquals(survivor, parent) ? childObjectives : parent.ObjectiveVector;
            survivor.ObjectiveVector.IsDominatedBy(other, problem.Objective).ShouldBeFalse();
        }
    }

    // A nonpositive limit produces no generations. A positive limit includes the initial population.
    [Theory]
    [InlineData(-1, 0)]
    [InlineData(0, 0)]
    [InlineData(1, 1)]
    [InlineData(3, 3)]
    public void RunStreaming_StopsAtTheGenerationLimit(int limit, int expectedGenerations)
    {
        var problem = new MultiObjectiveTestFunctionProblem(new Zdt1(dimension: 3));
        var algorithm = AlgorithmTrial.Nsga2(problem.SearchSpace) with { MaximumGenerations = limit };
        var calls = new Counter();
        var run = algorithm.CreateRun(problem, RandomNumberGenerator.Create(42), [algorithm.Evaluator.Invocations.Counting(calls)], cancellationToken: TestContext.Current.CancellationToken);
        IEnumerable<PopulationState<RealVector>> states = run.Stream();

        var generations = states.Take(expectedGenerations + 1).ToArray();

        generations.Length.ShouldBe(expectedGenerations);
        run.Result(calls).CurrentCount.ShouldBe(expectedGenerations);
        generations.SelectMany(state => state.Population.EvaluatedCandidates)
            .ShouldAllBe(candidate => candidate.ObjectiveVector.Count == 2);
    }

    // populationSize: rejected for size <= 0; built for size >= 1.
    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    [InlineData(2, true)]
    public void CreateExecutor_RequiresAPositivePopulationSize(int populationSize, bool builds)
    {
        var algorithm = AlgorithmTrial.Nsga2(ExecutorConstruction.RealVectorSpace) with { PopulationSize = populationSize };

        ExecutorConstruction.ShouldBuildOnlyWhen(builds,
            () => ExecutorConstruction.BuildAlgorithm<PopulationState<RealVector>>(algorithm, MultiObjective.Minimize(2)),
            nameof(NSGA2<>.PopulationSize));
    }

    private sealed record UnusedCreator : StatelessCreator<string>
    {
        public override IReadOnlyList<string> Create(int count, IRandomNumberGenerator random) => throw new NotSupportedException();
    }

    private sealed record OneGoodChildMutator : StatelessMutator<string>
    {
        public override IReadOnlyList<string> Mutate(IReadOnlyList<string> parents, IRandomNumberGenerator random)
        {
            return ["x", .. Enumerable.Repeat("bad", parents.Count - 1)];
        }
    }
}
