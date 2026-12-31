using HEAL.HeuristicLib.Composition;
using HEAL.HeuristicLib.Evolutionary;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.RealVectors;
using HEAL.HeuristicLib.TestFunctions;

namespace HEAL.HeuristicLib.Tests.Docs.Fundamentals;

// The examples of the operator composition page.
public sealed class OperatorCompositionDocumentationSpecs
{
    private static readonly TestFunctionProblem Problem = new(new SphereFunction(dimension: 4));

    private static readonly GeneticAlgorithm<RealVector> Algorithm = GeneticAlgorithm.Create(
        new UniformDistributedCreator(), new DiscreteCrossover(), new GaussianMutator(1.0, 0.1), populationSize: 20, maximumGenerations: 10);

    private static readonly IOperator<Mutation, RealVector> Mutator = Algorithm.Mutator;

    [Fact]
    public void ChainedCallsMakeOneList()
    {
        var first = Mutator;
        IOperator<Mutation, RealVector> second = new PolynomialMutator();
        IOperator<Mutation, RealVector> third = new UniformMutator();

        #region chain-list
        var chained = first.Then(second).Then(third);
        var atOnce = first.Then(second, third);
        var created = PipelineOperator.Create(first, second, third);
        #endregion chain-list

        chained.ShouldBe(created);
        atOnce.ShouldBe(created);
        ShouldRun(Algorithm with { Mutator = chained });
    }

    [Fact]
    public void OperatorsTakeTurns()
    {
        var fine = Mutator;
        IOperator<Mutation, RealVector> coarse = new UniformMutator();
        IOperator<Mutation, RealVector> polynomial = new PolynomialMutator();

        #region cycle
        var everyCall = fine.CycleWith(coarse, polynomial);
        var everyTenCalls = fine.CycleWith([coarse, polynomial], Trigger.EveryNthIteration(10));
        #endregion cycle

        everyCall.ChildOperators.Count.ShouldBe(3);
        ShouldRun(Algorithm with { Mutator = everyCall });
        ShouldRun(Algorithm with { Mutator = everyTenCalls });
    }

    [Fact]
    public void ATriggerOrAConditionDecides()
    {
        var problemEvaluator = Algorithm.Evaluator;
        var localSearch = Mutator.AsRefiner().CheckedForImprovement();
        IOperator<Selection, RealVector> tournament = new TournamentSelector<RealVector>(3);
        IOperator<Selection, RealVector> random = new RandomSelector<RealVector>();

        #region trigger
        var refiner = localSearch.AppliedWhen(Trigger.EveryNthIteration(10));
        var selector = tournament.AppliedWhen(Trigger.EveryNthIteration(2), otherwise: random);
        #endregion trigger

        #region condition
        var outside = new OutsideSearchSpaceCondition<RealVector>();
        var repairOnlyInvalid = localSearch.AppliedIf(outside);
        #endregion condition

        ShouldRun(Algorithm with { Refiner = refiner, Selector = selector, Evaluator = problemEvaluator });
        ShouldRun(Algorithm with { Refiner = repairOnlyInvalid });
    }

    [Fact]
    public void ManyTrialsKeepTheBest()
    {
        var algorithm = Algorithm;

        #region best-of
        var cached = algorithm.Evaluator.Cached();
        var greedy = algorithm with
        {
            Mutator = algorithm.Mutator.BestOf(5, cached),
            Evaluator = cached
        };
        #endregion best-of

        ShouldRun(greedy);
    }

    [Fact]
    public void ARoleIsConverted()
    {
        var algorithm = Algorithm;

        #region conversion
        // Twenty mutations in a row, each kept only if it improves the candidate.
        var localSearch = algorithm.Mutator.AsRefiner().CheckedForImprovement().AsIterated(20);

        // Replaces one candidate in twenty with a new one.
        var immigration = algorithm.Creator.AsMutator().AppliedAtRate(0.05);

        // Crosses each candidate with a newly created partner.
        var withNewPartner = algorithm.Crossover.AsMutator(algorithm.Creator);

        // On each island, a tournament among residents and immigrants decides who stays.
        var immigrantReplacer = algorithm.Selector.AsReplacer(previousPopulationCompetes: true);
        #endregion conversion

        ShouldRun(algorithm with { Refiner = localSearch, Mutator = immigration });
        ShouldRun(algorithm with { Mutator = withNewPartner });
        (IslandGeneticAlgorithm.Create(algorithm.Creator, algorithm.Crossover, algorithm.Mutator, numberOfIslands: 2, islandSize: 10, migrationInterval: 2, maximumGenerations: 5) with { ImmigrantReplacer = immigrantReplacer })
            .CreateRun(Problem, RandomNumberGenerator.Create(1), cancellationToken: TestContext.Current.CancellationToken).Complete()
            .Islands.Select(island => island.EvaluatedCandidates.Count).ShouldBe([10, 10]);
    }

    [Fact]
    public void SelectorsAreCombined()
    {
        IOperator<Selection, RealVector> tournament = new TournamentSelector<RealVector>(3);
        IOperator<Selection, RealVector> random = new RandomSelector<RealVector>();
        IOperator<Selection, RealVector> best = new BestSelector<RealVector>();

        #region selectors
        var mixed = tournament.MixedWith(random, share: 0.3);
        var weighted = MixedSelector.Create([tournament, random, best], [0.6, 0.3, 0.1]);
        var truncation = random.Among(best, poolSize: 0.2);
        #endregion selectors

        ShouldRun(Algorithm with { Selector = mixed });
        ShouldRun(Algorithm with { Selector = weighted });
        ShouldRun(Algorithm with { Selector = truncation });
    }

    private static void ShouldRun<TSearchState>(IAlgorithm<RealVector, TSearchState> algorithm) where TSearchState : PopulationState<RealVector>
    {
        algorithm.CreateRun(Problem, RandomNumberGenerator.Create(1), cancellationToken: TestContext.Current.CancellationToken).Complete()
            .Population.EvaluatedCandidates.Count.ShouldBe(20);
    }
}
