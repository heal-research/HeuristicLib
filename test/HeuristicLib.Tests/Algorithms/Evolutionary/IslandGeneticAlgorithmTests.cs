using HEAL.HeuristicLib.Tests.TestSupport.Mocks;

namespace HEAL.HeuristicLib.Tests.Evolutionary;

// Candidates are integers and their own quality, to be minimized. Unless a test says otherwise, every candidate has one
// offspring that is its copy, so an island changes through migration only.
public sealed class IslandGeneticAlgorithmTests
{
    private static readonly IProblem<int, DummySearchSpace<int>> Problem =
        FuncProblem.Create(static (int candidate) => candidate, DummySearchSpace<int>.Instance, SingleObjective.Minimize);

    private static readonly IslandGeneticAlgorithm<int> Copying = new()
    {
        NumberOfIslands = 3,
        IslandSize = 3,
        MigrationInterval = 1,
        Migrants = 1,
        Creator = new NumberCreator(),
        Crossover = SelectFirstParentCrossover<int>.Instance,
        Mutator = NoChangeOperator<Mutation, int>.Instance,
        Selector = new InOrderSelector(),
        Elites = 0
    };

    // Each island sends its best candidate to the next one. The 1 reaches the second island, but not the third in the same
    // migration. The 9 of the third island is the worst of the first and does not stay there.
    [Fact]
    public void Migration_SendsTheBestOfEachIslandToTheNextOne()
    {
        var next = Next(Copying, [[1, 5, 6], [4, 7, 8], [9, 9, 9]]);

        Members(next).ShouldBe(["1 5 6", "1 4 7", "4 9 9"]);
    }

    [Fact]
    public void AnEmigrant_StaysOnItsIslandAndIsTheSameInstanceOnTheOther()
    {
        var next = Next(Copying with { NumberOfIslands = 2 }, [[1, 5, 6], [4, 7, 8]]);

        next.Islands[1].EvaluatedCandidates[0].ShouldBeSameAs(next.Islands[0].EvaluatedCandidates[0]);
    }

    [Fact]
    public void FullyConnected_BringsTheEmigrantsOfAllOtherIslandsInOrder()
    {
        var immigrants = new List<string>();
        var algorithm = Copying with { Topology = MigrationTopology.FullyConnected };
        var observed = algorithm.Substitute(algorithm.ImmigrantReplacer.Invocations.Observing(call => immigrants.Add(Format(call.OffspringPopulation))));

        var next = Next(observed, [[3, 5, 6], [2, 7, 8], [1, 9, 9]]);

        immigrants.ShouldBe(["2 1", "3 1", "3 2"]);
        Members(next).ShouldBe(["1 2 3", "1 2 3", "1 2 3"]);
    }

    // The only elite of the replacer remains, so both immigrants replace a resident although they are worse.
    [Fact]
    public void AnElitismReplacer_LetsEveryImmigrantReplaceOneOfTheWorstResidents()
    {
        var algorithm = Copying with { NumberOfIslands = 2, Migrants = 2, ImmigrantReplacer = new ElitismReplacer<int>(1) };

        var next = Next(algorithm, [[3, 1, 2], [9, 7, 8]]);

        Members(next).ShouldBe(["1 7 8", "7 1 2"]);
    }

    // Only the islands that receive candidates call the replacer.
    [Fact]
    public void ATopologyWithoutSources_LeavesAnIslandAlone()
    {
        var replacements = 0;
        var algorithm = Copying with { Topology = new OutwardTopology() };
        var observed = algorithm.Substitute(algorithm.ImmigrantReplacer.Invocations.Observing(_ => replacements++));

        var next = Next(observed, [[5, 5, 5], [1, 7, 7], [2, 8, 8]]);

        Members(next).ShouldBe(["5 5 5", "1 5 7", "2 5 8"]);
        replacements.ShouldBe(2);
    }

    // Both places of the second island go to copies of the only emigrant.
    [Fact]
    public void ATopologyThatRepeatsASource_DeliversItsEmigrantsAgain()
    {
        var algorithm = Copying with { NumberOfIslands = 2, IslandSize = 2, Topology = new RepeatingTopology() };

        var next = Next(algorithm, [[1, 2], [8, 9]]);

        Members(next).ShouldBe(["1 2", "1 1"]);
    }

    // Offspring are worse than every parent, so the parents that remain are the elites. Half of three places is rounded up.
    [Fact]
    public void AShareOfElites_RefersToTheIslandSize()
    {
        var algorithm = Copying with { NumberOfIslands = 2, Migrants = 0, Elites = 0.5, Mutator = new WorseMutator(), MutationRate = 1 };

        var next = Next(algorithm, [[3, 1, 2], [6, 4, 5]]);

        Members(next).ShouldBe(["1 2 103", "4 5 106"]);
    }

    // The islands swap all their members, so they change in every generation with a migration. interval: as given for
    // interval >= 1; one for interval < 1.
    [Theory]
    [InlineData(int.MinValue, new[] { 1, 2, 3, 4, 5, 6 })]
    [InlineData(0, new[] { 1, 2, 3, 4, 5, 6 })]
    [InlineData(1, new[] { 1, 2, 3, 4, 5, 6 })]
    [InlineData(2, new[] { 2, 4, 6 })]
    [InlineData(3, new[] { 3, 6 })]
    [InlineData(6, new[] { 6 })]
    [InlineData(7, new int[0])]
    public void MigrationInterval_SetsTheGenerationsThatMigrate(int interval, int[] expectedGenerations)
    {
        var algorithm = Copying with { NumberOfIslands = 2, Migrants = 1.0, MigrationInterval = interval, ImmigrantReplacer = new ElitismReplacer<int>(0) };

        var states = Run(algorithm, generations: 7);

        states.Zip(states.Skip(1)).Where(pair => pair.First.Islands != pair.Second.Islands).Select(pair => pair.Second.Generation).ShouldBe(expectedGenerations);
    }

    // migrants of 4 places: none for a count or share <= 0 and for NaN; a share is rounded up; at most the 4 places.
    [Theory]
    [MemberData(nameof(MigrantSettings))]
    public void Migrants_AreACountOrAShareOfTheIslandSize(CountOrFraction migrants, int? expectedCount)
    {
        var requested = new List<int>();
        var algorithm = Copying with { NumberOfIslands = 2, IslandSize = 4, Migrants = migrants };
        var observed = algorithm.Substitute(algorithm.EmigrantSelector.Invocations.Observing(call => requested.Add(call.Count)));

        Run(observed, generations: 2);

        requested.ShouldBe(expectedCount is int count ? [count, count] : []);
    }

    public static TheoryData<CountOrFraction, int?> MigrantSettings => new()
    {
        { -1, null },
        { 0, null },
        { 1, 1 },
        { 4, 4 },
        { 5, 4 },
        { int.MaxValue, 4 },
        { double.NaN, null },
        { 0.0, null },
        { double.Epsilon, 1 },
        { 0.25, 1 },
        { 0.26, 2 },
        { 1.0, 4 },
        { double.PositiveInfinity, 4 }
    };

    [Fact]
    public void WithoutMigrants_TheIslandsStayApart()
    {
        var states = Run(Copying with { Migrants = 0 }, generations: 5);

        states.Count.ShouldBe(5);
        states.Select(Members).ShouldAllBe(islands => islands.SequenceEqual(new[] { "1 2 3", "4 5 6", "7 8 9" }));
    }

    // Mutated offspring are better than their parents, and one elite survives beside them.
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void ASingleIsland_EvolvesLikeAGeneticAlgorithm(double mutationRate)
    {
        var islands = Copying with { NumberOfIslands = 1, Mutator = new StepMutator(), MutationRate = mutationRate, Elites = 1 };
        var genetic = new GeneticAlgorithm<int>
        {
            PopulationSize = islands.IslandSize,
            Creator = islands.Creator,
            Crossover = islands.Crossover,
            Mutator = islands.Mutator,
            Selector = islands.Selector,
            MutationRate = mutationRate,
            Elites = 1,
            MaximumGenerations = 5
        };

        var expected = genetic.RunStreaming(Problem, RandomNumberGenerator.Create(1), cancellationToken: TestContext.Current.CancellationToken).ToList();

        Run(islands, generations: 5).Select(state => state.Population).ShouldBe(expected.Select(state => state.Population));
        expected[^1].Population.ShouldNotBe(expected[0].Population);
    }

    // Three islands with five places each. A generation evaluates four offspring for the places beside the elite, and
    // migration evaluates nothing.
    [Fact]
    public void EachIsland_CallsTheOperatorsForItself()
    {
        var (creations, selections, batches, candidates, refined, emigrations) = (new Counter(), new Counter(), new Counter(), new Counter(), new Counter(), new Counter());
        var refiner = NoChangeOperator<Refinement, int>.Instance;
        var algorithm = Copying with { IslandSize = 5, Elites = 1, MigrationInterval = 2, MaximumGenerations = 5, Refiner = refiner };
        var run = algorithm.Substitute(algorithm.Creator.Invocations.Counting(creations), algorithm.Selector.Invocations.Counting(selections),
                algorithm.Evaluator.Invocations.Counting(batches), algorithm.Evaluator.Invocations.CountingCandidates(candidates),
                refiner.Invocations.CountingCandidates(refined), algorithm.EmigrantSelector.Invocations.Counting(emigrations))
            .CreateRun(Problem, RandomNumberGenerator.Create(1), cancellationToken: TestContext.Current.CancellationToken);

        run.Stream().ToList().Count.ShouldBe(5);

        run.Result(creations).CurrentCount.ShouldBe(3);
        run.Result(selections).CurrentCount.ShouldBe(3 * 4);
        run.Result(batches).CurrentCount.ShouldBe(3 * 5);
        run.Result(candidates).CurrentCount.ShouldBe(3 * (5 + (4 * 4)));
        run.Result(refined).CurrentCount.ShouldBe(3 * (5 + (4 * 4)));
        run.Result(emigrations).CurrentCount.ShouldBe(3 * 2);
    }

    // The emigrants of the two other islands are more than the places, and nothing ranks them.
    [Fact]
    public void SurplusImmigrantsWithoutATotalOrder_FillTheIsland()
    {
        var problem = FuncProblem.Create(static (int candidate) => new ObjectiveVector(candidate, -candidate), DummySearchSpace<int>.Instance, MultiObjective.Minimize(2));
        var algorithm = Copying with
        {
            NumberOfIslands = 3,
            IslandSize = 3,
            Migrants = 2,
            MigrationInterval = 1,
            Topology = MigrationTopology.FullyConnected,
            Elites = 0,
            Selector = new RandomSelector<int>(),
            EmigrantSelector = new RandomSelector<int>(),
            ImmigrantReplacer = new ElitismReplacer<int>(0),
            MaximumGenerations = 2
        };

        var state = algorithm.RunToCompletion(problem, RandomNumberGenerator.Create(1), cancellationToken: TestContext.Current.CancellationToken);

        state.Islands.Select(island => island.EvaluatedCandidates.Count).ShouldBe([3, 3, 3]);
    }

    // The problem changed its sign, so the old scores name the wrong elite.
    [Fact]
    public void Reevaluation_RefreshesEachIslandBeforeItReproduces()
    {
        var problem = FuncProblem.Create(static (int candidate) => -candidate, DummySearchSpace<int>.Instance, SingleObjective.Minimize);
        var algorithm = Copying with { NumberOfIslands = 2, Migrants = 0, Elites = 1, MaximumGenerations = 1, Reevaluation = Trigger.EveryIteration() };
        var batches = new List<string>();
        var parentScores = new List<double[]>();
        var observed = algorithm.Substitute(algorithm.Evaluator.Invocations.Observing(call => batches.Add(string.Join(' ', call.Candidates))),
            algorithm.Selector.Invocations.Observing(call => parentScores.Add([.. call.Population.Select(member => member.ObjectiveVector[0])])));

        var next = observed.RunToCompletion(problem, RandomNumberGenerator.Create(1), State(0, [[1, 2, 3], [4, 5, 6]]), TestContext.Current.CancellationToken);

        batches.ShouldBe(["1 2 3", "1 2", "4 5 6", "4 5"]);
        parentScores[0].ShouldBe([-1, -2, -3]);
        parentScores[1].ShouldBe([-4, -5, -6]);
        Members(next).ShouldBe(["3 1 2", "6 4 5"]);
        next.Population.EvaluatedCandidates.Select(member => member.ObjectiveVector[0]).ShouldBe([-3, -1, -2, -6, -4, -5]);
    }

    // The second generation is due, for both islands. A check for each island would refresh the second one in each generation.
    [Fact]
    public void Reevaluation_ChecksItsTriggerOncePerGeneration()
    {
        var algorithm = Copying with { NumberOfIslands = 2, Migrants = 0, Reevaluation = Trigger.EveryNthIteration(2) };
        var batches = new List<string>();
        var observed = algorithm.Substitute(algorithm.Evaluator.Invocations.Observing(call => batches.Add(string.Join(' ', call.Candidates))));

        Run(observed, State(0, [[1, 2, 3], [4, 5, 6]]), generations: 2);

        batches.ShouldBe(["1 2 3", "4 5 6", "1 2 3", "1 2 3", "4 5 6", "4 5 6"]);
    }

    // The refiner drops a candidate, so an island has a free place for the immigrant.
    [Fact]
    public void Migration_FillsAnIslandUpToItsSize()
    {
        var next = Next(Copying with { NumberOfIslands = 2, Refiner = new DropLastRefiner() }, [[1, 2, 3], [4, 5, 6]]);

        Members(next).ShouldBe(["1 2 4", "1 4 5"]);
    }

    // A limit of zero or below ends the run before its first generation.
    [Theory]
    [InlineData(3, new[] { 0, 1, 2 })]
    [InlineData(0, new int[0])]
    [InlineData(-1, new int[0])]
    public void MaximumGenerations_SetsTheNumberOfStates(int maximumGenerations, int[] expectedGenerations)
    {
        Run(Copying, generations: maximumGenerations).Select(state => state.Generation).ShouldBe(expectedGenerations);
    }

    // Only the last island holds a candidate that reaches the target.
    [Fact]
    public void APopulationTerminator_ReadsTheCandidatesOfAllIslands()
    {
        var algorithm = Copying with { Migrants = 0, Terminator = new TargetTerminator<int>(new ObjectiveVector(1)) };

        var states = Run(algorithm, State(0, [[7, 8, 9], [4, 5, 6], [3, 2, 1]]), generations: 3);

        states.ShouldHaveSingleItem().Population.Candidates.ShouldBe([7, 8, 9, 4, 5, 6, 3, 2, 1]);
    }

    // The run stops after generation 4, and the next migration is due in generation 6.
    [Fact]
    public void ARunFromAnEarlierState_ContinuesTheSchedule()
    {
        var algorithm = Copying with { MigrationInterval = 3 };
        var states = Run(algorithm, generations: 8);

        var continued = Run(algorithm, states[4], generations: 3);

        continued.ShouldBe(states[5..]);
        continued[1].Islands.ShouldNotBe(continued[0].Islands);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    public void ARunFromAStateWithAnotherNumberOfIslands_Fails(int numberOfIslands)
    {
        var exception = Should.Throw<InvalidOperationException>(() => Next(Copying with { NumberOfIslands = numberOfIslands }, [[1, 2, 3], [4, 5, 6]]));

        exception.Message.ShouldContain("NumberOfIslands");
    }

    [Fact]
    public void ARunFromTheLastGenerationAnIntegerHolds_Fails()
    {
        Should.Throw<OverflowException>(() => Run(Copying, State(int.MaxValue, [[1, 2, 3], [4, 5, 6], [7, 8, 9]]), generations: 1));
    }

    private static IslandState<int> State(int generation, int[][] islands)
    {
        return new()
        {
            Generation = generation,
            Islands = [.. islands.Select(members => Population.From(members.Select(member => EvaluatedCandidate.From(member, new ObjectiveVector(member)))))]
        };
    }

    private static string[] Members(IslandState<int> state) => [.. state.Islands.Select(island => Format(island.EvaluatedCandidates))];

    private static string Format(IEnumerable<EvaluatedCandidate<int>> members) => string.Join(' ', members.Select(member => member.Candidate));

    private static List<IslandState<int>> Run(IslandGeneticAlgorithm<int> algorithm, IslandState<int>? initialState = null, int generations = 1)
    {
        return (algorithm with { MaximumGenerations = generations }).RunStreaming(Problem, RandomNumberGenerator.Create(1), initialState, TestContext.Current.CancellationToken).ToList();
    }

    // The next generation migrates, because the interval of the fixture is one.
    private static IslandState<int> Next(IslandGeneticAlgorithm<int> algorithm, int[][] islands)
    {
        return Run(algorithm, State(0, islands), generations: 1).ShouldHaveSingleItem();
    }

    // Creates 1, 2, 3 and so on over a run.
    private sealed record NumberCreator : Creator<int>
    {
        protected override ICreationExecutor<int> CreateExecutor<TRunSearchState>(ResolutionScope<int, ISearchSpace<int>, IProblem<int, ISearchSpace<int>>, TRunSearchState> scope) => new Executor();

        private sealed class Executor : CreationExecutor<int>
        {
            private int created;

            public override IReadOnlyList<int> Create(int count, IRandomNumberGenerator random) => [.. Enumerable.Range(0, count).Select(_ => ++created)];
        }
    }

    // Pairs each candidate with itself, in the order of the population.
    private sealed record InOrderSelector : StatelessSelector<int>
    {
        public override IReadOnlyList<EvaluatedCandidate<int>> Select(IReadOnlyList<EvaluatedCandidate<int>> population, ObjectiveDirections objective, int count, IRandomNumberGenerator random)
        {
            return [.. Enumerable.Range(0, count).Select(i => population[i / 2 % population.Count])];
        }
    }

    private sealed record DropLastRefiner : StatelessRefiner<int>
    {
        public override IReadOnlyList<int> Refine(IReadOnlyList<int> candidates, IRandomNumberGenerator random) => [.. candidates.SkipLast(1)];
    }

    private sealed record StepMutator : SingleCandidateMutator<int>
    {
        public override int MutateCandidate(int parent, IRandomNumberGenerator random) => parent - 1;
    }

    private sealed record WorseMutator : SingleCandidateMutator<int>
    {
        public override int MutateCandidate(int parent, IRandomNumberGenerator random) => parent + 100;
    }

    private sealed record RepeatingTopology : MigrationTopology
    {
        public override IReadOnlyList<int> GetSources(int island, int numberOfIslands) => island == 1 ? [0, 0] : [];
    }

    // The first island sends candidates to all others and receives none.
    private sealed record OutwardTopology : MigrationTopology
    {
        public override IReadOnlyList<int> GetSources(int island, int numberOfIslands) => island == 0 ? [] : [0];
    }
}
