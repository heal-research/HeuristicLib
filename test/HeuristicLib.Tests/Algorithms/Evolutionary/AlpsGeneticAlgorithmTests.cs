using HEAL.HeuristicLib.RealVectors;
using HEAL.HeuristicLib.Tests.TestSupport.Mocks;

namespace HEAL.HeuristicLib.Tests.Evolutionary;

// Candidates are integers and their own quality, to be minimized. Unless a test says otherwise, offspring are copies of
// their first parent, so a layer's candidates show where its members come from.
public sealed class AlpsGeneticAlgorithmTests
{
    private static readonly IProblem<int, DummySearchSpace<int>> Problem =
        FuncProblem.Create(static (int candidate) => candidate, DummySearchSpace<int>.Instance, SingleObjective.Minimize);

    private static readonly AlpsGeneticAlgorithm<int> Copying = new()
    {
        LayerSize = 2,
        Creator = new NumberCreator(),
        Crossover = SelectFirstParentCrossover<int>.Instance,
        Mutator = NoChangeOperator<Mutation, int>.Instance,
        Selector = new InOrderSelector(),
        Elites = 0
    };

    [Fact]
    public void ReevaluationRefreshesEachLayerSeparatelyAndPreservesBirthGenerations()
    {
        var algorithm = Copying with { AgeGap = 10, Elites = 2, NumberOfLayers = 2, MaximumGenerations = 1, Reevaluation = Trigger.EveryIteration() };
        var initial = State(12, [(1, 2), (2, 1)], [(3, 11), (4, 10)]);
        var problem = FuncProblem.Create(static (int candidate) => -candidate, DummySearchSpace<int>.Instance, SingleObjective.Minimize);
        var calls = new List<int[]>();
        var observed = algorithm.Substitute(algorithm.Evaluator.Invocations.Observing(call => calls.Add([.. call.Candidates])));
        var result = observed.RunToCompletion(problem, RandomNumberGenerator.Create(1), initialState: initial, cancellationToken: TestContext.Current.CancellationToken);

        calls.Count.ShouldBe(2);
        calls[0].ShouldBe([1, 2]);
        calls[1].ShouldBe([3, 4]);
        Members(result, 0).ShouldBe([(2, 2.0), (1, 3.0)]);
        Members(result, 1).ShouldBe([(4, 11.0), (3, 12.0)]);
        result.Population.EvaluatedCandidates.Select(member => member.ObjectiveVector[0]).ShouldBe([-2.0, -1.0, -4.0, -3.0]);
        Members(initial, 0).ShouldBe([(1, 2.0), (2, 1.0)]);
    }

    // The example of Hornby (2006): an age gap of 7 creates new candidates at generations 0, 7, 14 and 21.
    [Fact]
    public void BottomLayer_IsReseededEveryAgeGap()
    {
        var creations = new Counter();
        var algorithm = Copying with { AgeGap = 7, MaximumGenerations = 22 };
        var run = algorithm.Substitute(algorithm.Creator.Invocations.Counting(creations)).CreateRun(Problem, RandomNumberGenerator.Create(1), cancellationToken: TestContext.Current.CancellationToken);

        var states = run.Stream().ToList();

        Generations(states, state => Ages(state, 0).All(age => age is 0)).ShouldBe([0, 7, 14, 21]);
        run.Result(creations).CurrentCount.ShouldBe(4);
    }

    // The example of Hornby (2006): an age gap of 15 and the exponential scheme.
    [Fact]
    public void Layers_OpenWhenTheRunReachesTheAgeLimitOfTheLayerBelow()
    {
        var states = Run(Copying with { AgeGap = 15, AgingScheme = AgingScheme.Exponential, NumberOfLayers = 5, MaximumGenerations = 300 });

        Generations(states.Skip(1).Zip(states), pair => pair.First.Layers.Count > pair.Second.Layers.Count).Select(index => index + 1)
            .ShouldBe([15, 30, 60, 120]);
        states[^1].Layers.Count.ShouldBe(5);
    }

    [Fact]
    public void WithNoLayerLimit_OpensLayersBeyondTheDefaultCap()
    {
        var states = Run(Copying with { AgeGap = 2, AgingScheme = AgingScheme.Linear, NumberOfLayers = null, MaximumGenerations = 21 });

        states[19].Layers.Count.ShouldBe(10);
        states[20].Layers.Count.ShouldBe(11);
    }

    // A layer without members selects among those of the layer below, also when its mating pool holds no younger layer.
    [Theory]
    [InlineData(1)]
    [InlineData(0)]
    public void ANewLayer_StartsWithTheOffspringOfTheLayerBelow_InTheGenerationThatReseedsIt(int matingPoolRange)
    {
        var states = Run(Copying with { AgeGap = 3, MatingPoolRange = matingPoolRange, MaximumGenerations = 4 });

        Members(states[2], 0).ShouldBe([(1, 2), (2, 2)]);
        Members(states[3], 0).ShouldBe([(3, 0), (4, 0)]);
        Members(states[3], 1).ShouldBe([(1, 3), (2, 3)]);
    }

    // The problem's candidates are equal, so only the birth generations tell the parents apart. The pairs are young and
    // young, young and old, old and young, and old and old. The weights 1, 0 and 0.5 are in the expected range, and -1 and
    // 2 lie beyond it and follow the same formula.
    [Theory]
    [InlineData(1, new[] { 4, 9, 9, 9.0 })]
    [InlineData(0, new[] { 4, 4, 4, 9.0 })]
    [InlineData(0.5, new[] { 4, 6.5, 6.5, 9 })]
    [InlineData(-1, new[] { 4, -1, -1, 9.0 })]
    [InlineData(2, new[] { 4, 14, 14, 9.0 })]
    public void Offspring_AreOneGenerationOlderThanTheirParents_WeightedByTheAgeInheritance(double ageInheritance, double[] expectedAges)
    {
        var algorithm = Copying with
        {
            LayerSize = 4,
            NumberOfLayers = 1,
            AgeInheritance = ageInheritance,
            Selector = new PositionSelector([0, 0, 0, 1, 1, 0, 1, 1])
        };

        var next = Next(algorithm, generation: 10, [(5, 3), (5, 8)]);

        Ages(next, 0).ShouldBe(expectedAges);
    }

    // Each offspring has a parent born in generation 6 twice, so at generation 10 it is exactly at the age limit of 4 and
    // stays. A weight of 0.3 rounds when it blends two equal birth generations as 0.3 * 6 + 0.7 * 6.
    [Fact]
    public void AnOffspringOfParentsOfEqualAge_StaysAtTheAgeLimit()
    {
        var algorithm = Copying with { AgeGap = 4, AgingScheme = AgingScheme.Linear, NumberOfLayers = 2, AgeInheritance = 0.3 };

        var next = Next(algorithm, generation: 9, [(5, 3), (6, 3)], [(1, 20), (2, 20)]);

        Members(next, 0).ShouldBe([(5, 4), (6, 4)]);
    }

    // The birth generation travels with the candidate, so a selector may return copies.
    [Fact]
    public void ASelectorThatReturnsCopies_KeepsTheAgesOfTheParents()
    {
        var algorithm = Copying with { NumberOfLayers = 1, Selector = new CopyingSelector() };

        var next = Next(algorithm, generation: 10, [(5, 3), (6, 8)]);

        Members(next, 0).ShouldBe([(5, 4), (5, 4)]);
    }

    // With as many elites as places there are no offspring. The younger layer's better members stay where they are.
    [Fact]
    public void Elites_AreTheBestOfTheirOwnLayer_AndAgeByOneGeneration()
    {
        var state = State(generation: 21, [(10, 1), (1, 2)], [(7, 30), (5, 30)]);

        var next = Next(Copying with { Elites = 2 }, state);

        Members(next, 0).ShouldBe([(1, 3), (10, 2)]);
        Members(next, 1).ShouldBe([(5, 31), (7, 31)]);
        next.Layers[0].EvaluatedCandidates[0].ShouldBeSameAs(state.Layers[0].EvaluatedCandidates[1]);
    }

    // elites as a share of the 4 places, also in a layer with fewer members: none for NaN or share <= 0; rounded up for
    // share > 0, capped at the members. Offspring are copies of the first members and start at the age of their parents.
    [Theory]
    [InlineData(double.NaN, new[] { 9, 5, 9, 5 }, new[] { 7, 7, 7, 7 })]
    [InlineData(0.0, new[] { 9, 5, 9, 5 }, new[] { 7, 7, 7, 7 })]
    [InlineData(0.05, new[] { 5, 9, 5, 9 }, new[] { 7, 7, 7, 7 })]
    [InlineData(0.5, new[] { 5, 9, 9, 5 }, new[] { 7, 7, 7, 7 })]
    public void AShareOfElites_RefersToTheLayerSize(double share, int[] expectedBottom, int[] expectedTop)
    {
        var state = State(generation: 21, [(9, 1), (5, 1)], [(7, 30)]);

        var next = Next(Copying with { LayerSize = 4, Elites = share, MatingPoolRange = 0 }, state);

        Members(next, 0).Select(member => member.Candidate).ShouldBe(expectedBottom);
        Members(next, 1).Select(member => member.Candidate).ShouldBe(expectedTop);
        // Only an elite keeps its evaluation.
        next.Layers[0].EvaluatedCandidates.Count(member => state.Layers[0].EvaluatedCandidates.Any(previous => ReferenceEquals(previous, member)))
            .ShouldBe(CountOrFraction.FromFraction(share).ToCount(4));
    }

    // The member of the bottom layer passes the limit of 10 and joins an equal candidate in the next layer.
    [Fact]
    public void EqualCandidatesInTheSameLayer_AreSeparateMembers()
    {
        var algorithm = Copying with { Elites = 2, AgeGap = 10, AgingScheme = AgingScheme.Linear, NumberOfLayers = 2 };

        var next = Next(algorithm, generation: 21, [(5, 10), (9, 1)], [(5, 30), (7, 30)]);

        Members(next, 0).ShouldBe([(9, 2)]);
        Members(next, 1).ShouldBe([(5, 31), (5, 11)]);
    }

    // The limits are 10 and 20, so no member moves. Each layer selects twice as many parents as it has places.
    [Theory]
    [InlineData(-1, new[] { "1 2", "3 4", "5 6" })]
    [InlineData(0, new[] { "1 2", "3 4", "5 6" })]
    [InlineData(1, new[] { "1 2", "3 4 1 2", "5 6 3 4" })]
    [InlineData(2, new[] { "1 2", "3 4 1 2", "5 6 3 4 1 2" })]
    public void MatingPoolRange_SetsTheYoungerLayersThatAreParentsToo(int matingPoolRange, string[] expectedPools)
    {
        var algorithm = Copying with { AgeGap = 10, AgingScheme = AgingScheme.Linear, NumberOfLayers = 3, MatingPoolRange = matingPoolRange, MaximumGenerations = 1 };
        var pools = algorithm.Selector.Invocations.Trace(observation => string.Join(' ', observation.Population.Select(member => member.Candidate.Candidate)));
        var state = State(generation: 31, [(1, 1), (2, 1)], [(3, 15), (4, 15)], [(5, 99), (6, 99)]);

        var run = algorithm.CreateRun(Problem, RandomNumberGenerator.Create(1), [pools], cancellationToken: TestContext.Current.CancellationToken);
        run.Stream(state).ToList();

        run.Result(pools).Snapshot().Select(entry => entry.Value).ShouldBe(expectedPools);
    }

    // The last layer has no members, like a layer that just opened. Without a younger layer in its mating pool it takes
    // the layer below.
    [Theory]
    [InlineData(0, "3 4")]
    [InlineData(1, "3 4")]
    [InlineData(2, "3 4 1 2")]
    public void ALayerWithoutMembers_SelectsAmongTheYoungerLayersOfItsMatingPool(int matingPoolRange, string expectedPool)
    {
        var algorithm = Copying with { AgeGap = 10, AgingScheme = AgingScheme.Linear, NumberOfLayers = 3, MatingPoolRange = matingPoolRange, MaximumGenerations = 1 };
        var pools = algorithm.Selector.Invocations.Trace(observation => string.Join(' ', observation.Population.Select(member => member.Candidate.Candidate)));
        var state = State(generation: 31, [(1, 1), (2, 1)], [(3, 15), (4, 15)], []);

        var run = algorithm.CreateRun(Problem, RandomNumberGenerator.Create(1), [pools], cancellationToken: TestContext.Current.CancellationToken);
        run.Stream(state).ToList();

        run.Result(pools).Snapshot()[^1].Value.ShouldBe(expectedPool);
    }

    // The limits are 10 and 20. In the middle layer one offspring reaches age 20 and stays, the other reaches 21 and moves.
    [Theory]
    [InlineData(6, new[] { 5, 6 })]
    [InlineData(12, new[] { 5, 9 })]
    public void AMemberAboveTheAgeLimit_CompetesForAPlaceInTheNextLayer(int tooOld, int[] expectedTopLayer)
    {
        var algorithm = Copying with { AgeGap = 10, AgingScheme = AgingScheme.Linear, NumberOfLayers = 3 };

        var next = Next(algorithm, generation: 31, [(50, 1), (51, 1)], [(40, 19), (tooOld, 20)], [(5, 99), (9, 99)]);

        Members(next, 0).ShouldBe([(50, 2), (51, 2)]);
        Members(next, 1).ShouldBe([(40, 20)]);
        Members(next, 2).Select(member => member.Candidate).ShouldBe(expectedTopLayer);

        // The place that became free goes to offspring of the younger layer, while the other member gets too old in turn.
        Members(Next(algorithm, next), 1).ShouldBe([(50, 3)]);
    }

    [Fact]
    public void AMemberAboveSeveralAgeLimits_MovesOneLayerPerGeneration()
    {
        var algorithm = Copying with { AgeGap = 10, AgingScheme = AgingScheme.Linear, NumberOfLayers = 3 };

        var next = Next(algorithm, generation: 31, [(1, 60), (50, 1)], [(30, 15), (31, 15)], [(20, 99), (21, 99)]);

        Members(next, 0).ShouldBe([(50, 2)]);
        Members(next, 1).ShouldBe([(1, 61), (30, 16)]);
        Members(next, 2).ShouldBe([(20, 100), (21, 100)]);
    }

    // The bottom layer's limit is half the age gap, so its members leave before the next regular reseeding.
    [Fact]
    public void AnEmptyBottomLayer_IsReseededAtOnce()
    {
        var states = Run(Copying with { AgeGap = 10, AgingScheme = new HalfGapScheme(), MaximumGenerations = 8 });

        Ages(states[5], 0).Distinct().ShouldBe([5]);
        states[6].Layers[0].EvaluatedCandidates.ShouldBeEmpty();
        Ages(states[6], 1).Distinct().ShouldBe([6]);
        Ages(states[7], 0).ShouldBe([0, 0]);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(0)]
    public void ASingleLayer_IsReseededEveryAgeGap(int numberOfLayers)
    {
        var states = Run(Copying with { NumberOfLayers = numberOfLayers, AgeGap = 2, MaximumGenerations = 6 });

        states.ShouldAllBe(state => state.Layers.Count == 1);
        states.Select(state => Members(state, 0)[0]).ShouldBe([(1, 0), (1, 1), (3, 0), (3, 1), (5, 0), (5, 1)]);
    }

    [Fact]
    public void AnAgeGapBelowOne_ActsAsOne()
    {
        var algorithm = Copying with { AgeGap = 1, MaximumGenerations = 6 };

        Run(algorithm with { AgeGap = 0 }).ShouldBe(Run(algorithm));
    }

    // Five places with two elites leave three offspring. The fourth generation reseeds the bottom layer and opens the
    // second, which has no elites of its own yet.
    [Fact]
    public void EachLayer_RefinesAndEvaluatesItsNewCandidatesInABatchOfItsOwn()
    {
        var (batches, candidates, selections) = (new Counter(), new Counter(), new Counter());
        var (refinedBatches, refinedCandidates) = (new Counter(), new Counter());
        var refiner = NoChangeOperator<Refinement, int>.Instance;
        var algorithm = Copying with { LayerSize = 5, Elites = 2, AgeGap = 3, MaximumGenerations = 4, Refiner = refiner };
        var run = algorithm.Substitute(algorithm.Evaluator.Invocations.Counting(batches), algorithm.Evaluator.Invocations.CountingCandidates(candidates),
                algorithm.Selector.Invocations.Counting(selections), refiner.Invocations.Counting(refinedBatches), refiner.Invocations.CountingCandidates(refinedCandidates))
            .CreateRun(Problem, RandomNumberGenerator.Create(1), cancellationToken: TestContext.Current.CancellationToken);

        run.Stream().ToList().Count.ShouldBe(4);

        run.Result(batches).CurrentCount.ShouldBe(1 + 1 + 1 + 2);
        run.Result(candidates).CurrentCount.ShouldBe(5 + 3 + 3 + (5 + 5));
        run.Result(selections).CurrentCount.ShouldBe(0 + 1 + 1 + 1);
        run.Result(refinedBatches).CurrentCount.ShouldBe(run.Result(batches).CurrentCount);
        run.Result(refinedCandidates).CurrentCount.ShouldBe(run.Result(candidates).CurrentCount);
    }

    [Fact]
    public void ARefinerThatChangesNothing_LeavesTheRunUnchanged()
    {
        var algorithm = Searching(layerSize: 8) with { MaximumGenerations = 10 };
        var problem = RastriginLike(SingleObjective.Minimize);

        var states = RunWith(algorithm);

        algorithm.Refiner.ShouldBeNull();
        RunWith(algorithm with { Refiner = NoChangeOperator<Refinement, RealVector>.Instance }).ShouldBe(states);

        List<AlpsState<RealVector>> RunWith(AlpsGeneticAlgorithm<RealVector> searching) =>
            searching.RunStreaming(problem, RandomNumberGenerator.Create(5), cancellationToken: TestContext.Current.CancellationToken).ToList();
    }

    // A limit of zero or below ends the run before its first generation.
    [Theory]
    [InlineData(3, new[] { 0, 1, 2 })]
    [InlineData(0, new int[0])]
    [InlineData(-1, new int[0])]
    public void MaximumGenerations_SetsTheNumberOfStates(int maximumGenerations, int[] expectedGenerations)
    {
        Run(Copying with { MaximumGenerations = maximumGenerations }).Select(state => state.Generation).ShouldBe(expectedGenerations);
    }

    [Fact]
    public void ATerminator_CanEndTheRun()
    {
        var states = Run(Copying with { Terminator = new AfterIterationsTerminator<int>(3), MaximumGenerations = null });

        states.Count.ShouldBe(3);
    }

    // Only the second layer holds a candidate that reaches the target.
    [Fact]
    public void APopulationTerminator_ReadsTheCandidatesOfAllLayers()
    {
        var algorithm = Copying with { Terminator = new TargetTerminator<int>(new ObjectiveVector(1)), MaximumGenerations = 3 };

        var states = Run(algorithm, initialState: State(3, [(7, 0), (8, 0)], [(1, 3), (2, 3)]));

        states.ShouldHaveSingleItem().Population.Candidates.ShouldBe([7, 8, 1, 2]);
    }

    [Fact]
    public void ThePopulation_HoldsTheProblemsCandidatesOfAllLayers_FromTheYoungest()
    {
        var state = State(3, [(7, 0), (8, 0)], [], [(1, 3), (2, 3)]);

        state.Population.EvaluatedCandidates.ShouldBe([
            EvaluatedCandidate.From(7, new ObjectiveVector(7)), EvaluatedCandidate.From(8, new ObjectiveVector(8)),
            EvaluatedCandidate.From(1, new ObjectiveVector(1)), EvaluatedCandidate.From(2, new ObjectiveVector(2))]);
    }

    [Fact]
    public void TheAgedPopulation_HoldsTheMembersOfAllLayers_FromTheYoungest()
    {
        var state = State(3, [(7, 0), (8, 0)], [], [(1, 3), (2, 3)]);

        state.AgedPopulation.EvaluatedCandidates.ShouldBe([.. state.Layers.SelectMany(layer => layer.EvaluatedCandidates)]);
        state.AgedPopulation.EvaluatedCandidates.Select(member => state.GetAge(member.Candidate)).ShouldBe([0, 0, 3, 3]);
    }

    // A candidate's birth generation follows from its position, so an operator has to return one candidate for each it
    // receives. The mutator's router checks that already.
    [Theory]
    [InlineData("Creator")]
    [InlineData("Crossover")]
    [InlineData("Refiner")]
    public void AnOperatorThatDropsACandidate_FailsTheRun(string slot)
    {
        var algorithm = slot switch
        {
            "Creator" => Copying with { Creator = new DroppingCreator() },
            "Crossover" => Copying with { Crossover = new DroppingCrossover() },
            _ => Copying with { Refiner = new DroppingRefiner() }
        };

        var exception = Should.Throw<InvalidOperationException>(() => Run(algorithm with { MaximumGenerations = 2 }));

        exception.Message.ShouldContain(slot);
    }

    [Fact]
    public void AnEvaluatorThatDropsAnObjectiveVector_FailsTheRun()
    {
        Should.Throw<ArgumentException>(() => Run(Copying with { Evaluator = new DroppingEvaluator(), MaximumGenerations = 1 }));
    }

    [Fact]
    public void ARunFromTheLastGenerationAnIntegerHolds_Fails()
    {
        Should.Throw<OverflowException>(() => Next(Copying, State(int.MaxValue, [(1, 0), (2, 0)])));
    }

    [Fact]
    public void ARunFromAStateWithMoreLayersThanAllowed_Fails()
    {
        var algorithm = Copying with { NumberOfLayers = 1, MaximumGenerations = 1 };

        var exception = Should.Throw<InvalidOperationException>(() => Run(algorithm, initialState: State(3, [(7, 0), (8, 0)], [(1, 3), (2, 3)])));

        exception.Message.ShouldContain("NumberOfLayers");
    }

    [Fact]
    public void ARunFromAnEarlierState_ContinuesTheScheduleAndTheAges()
    {
        var algorithm = Copying with { AgeGap = 3, MaximumGenerations = 5 };
        var states = Run(algorithm);

        var continued = Run(algorithm with { MaximumGenerations = 2 }, initialState: states[2]);

        continued.Select(state => state.Generation).ShouldBe([3, 4]);
        Ages(continued[0], 0).Distinct().ShouldBe([0]);
        Members(continued[0], 1).ShouldBe(Members(states[3], 1));
    }

    // Holds for every state of a long run, here with age limits of 3, 6, 12 and 27.
    [Theory]
    [InlineData(ObjectiveDirection.Minimize)]
    [InlineData(ObjectiveDirection.Maximize)]
    public void ALongRun_KeepsTheLayerRules(ObjectiveDirection direction)
    {
        const int layerSize = 8;
        double[] ageLimits = [3, 6, 12, 27, double.PositiveInfinity];
        var objective = direction == ObjectiveDirection.Minimize ? SingleObjective.Minimize : SingleObjective.Maximize;
        var problem = RastriginLike(objective);

        var states = Searching(layerSize).RunStreaming(problem, RandomNumberGenerator.Create(3), cancellationToken: TestContext.Current.CancellationToken).ToList();

        // Reseeding can replace the best member of the bottom layer, but every other layer keeps its best or passes it on.
        var order = objective.GetRequiredTotalOrder();
        var best = states.Where(state => state.Layers.Count > 1)
            .Select(state => state.Layers.Skip(1).SelectMany(layer => layer.EvaluatedCandidates).Select(member => member.ObjectiveVector).Order(order).First())
            .ToArray();
        best.Zip(best.Skip(1)).ShouldAllBe(pair => order.Compare(pair.Second, pair.First) <= 0);
        foreach (var state in states)
        {
            var members = state.AgedPopulation.EvaluatedCandidates;
            members.Distinct(ReferenceEqualityComparer.Instance).Count().ShouldBe(members.Count);
            Ages(state, 0).Distinct().ShouldBe([state.Generation % 3]);
            foreach (var (index, layer) in state.Layers.Index())
            {
                // All members of a layer can leave it together, but never those of two neighboring layers.
                layer.EvaluatedCandidates.Count.ShouldBeInRange(0, layerSize);
                (layer.EvaluatedCandidates.Count + state.Layers[Math.Max(index - 1, 0)].EvaluatedCandidates.Count).ShouldBePositive();
                Ages(state, index).ShouldAllBe(age => age <= ageLimits[index]);
            }
        }

        // The run reaches what the rules are about: every layer is open and members have left a layer for the next one.
        states[^1].Layers.Count.ShouldBe(5);
        states.ShouldContain(state => state.Layers.Any(layer => layer.EvaluatedCandidates.Count < layerSize));
    }

    [Fact]
    public void EqualSeeds_GiveEqualRuns_WhateverTheConcurrency()
    {
        var problem = RastriginLike(SingleObjective.Minimize);
        var sequential = Searching(layerSize: 8) with { Mutator = new NoiseMutator { MaxDegreeOfParallelism = 1 } };
        var concurrent = sequential with { Mutator = new NoiseMutator { MaxDegreeOfParallelism = 4 } };

        var states = RunWith(sequential, seed: 5);

        RunWith(sequential, seed: 5).ShouldBe(states);
        RunWith(concurrent, seed: 5).ShouldBe(states);
        RunWith(sequential, seed: 6).ShouldNotBe(states);

        List<AlpsState<RealVector>> RunWith(AlpsGeneticAlgorithm<RealVector> algorithm, int seed) =>
            algorithm.RunStreaming(problem, RandomNumberGenerator.Create(seed), cancellationToken: TestContext.Current.CancellationToken).ToList();
    }

    private static AlpsGeneticAlgorithm<RealVector> Searching(int layerSize) => new()
    {
        LayerSize = layerSize,
        NumberOfLayers = 5,
        AgeGap = 3,
        Creator = new UniformDistributedCreator(),
        Crossover = new SinglePointCrossover(),
        Mutator = new NoiseMutator(),
        MutationRate = 0.5,
        Elites = 2,
        MaximumGenerations = 120
    };

    private static FuncProblem<RealVector, BoundedRealVectorSearchSpace> RastriginLike(ObjectiveDirections objective) =>
        FuncProblem.Create(static (RealVector point) => point.Sum(value => (value * value) - (10 * Math.Cos(2 * Math.PI * value))),
            new BoundedRealVectorSearchSpace(3, -5, 5), objective);

    // Each layer lists its members as candidates and their ages in the given generation.
    private static AlpsState<int> State(int generation, params (int Candidate, double Age)[][] layers) => new()
    {
        Generation = generation,
        Layers = [.. layers.Select(members => Population.From(members.Select(member =>
            EvaluatedCandidate.From(new AgedCandidate<int>(member.Candidate, generation - member.Age), new ObjectiveVector(member.Candidate)))))]
    };

    private static (int Candidate, double Age)[] Members(AlpsState<int> state, int layer) =>
        [.. state.Layers[layer].EvaluatedCandidates.Select(member => (member.Candidate.Candidate, state.GetAge(member.Candidate)))];

    private static double[] Ages<TCandidate>(AlpsState<TCandidate> state, int layer) =>
        [.. state.Layers[layer].EvaluatedCandidates.Select(member => state.GetAge(member.Candidate))];

    private static IEnumerable<int> Generations<T>(IEnumerable<T> states, Func<T, bool> condition) =>
        states.Index().Where(entry => condition(entry.Item)).Select(entry => entry.Index);

    private static List<AlpsState<int>> Run(AlpsGeneticAlgorithm<int> algorithm, AlpsState<int>? initialState = null) =>
        algorithm.RunStreaming(Problem, RandomNumberGenerator.Create(1), initialState, TestContext.Current.CancellationToken).ToList();

    private static AlpsState<int> Next(AlpsGeneticAlgorithm<int> algorithm, AlpsState<int> state) =>
        Run(algorithm with { MaximumGenerations = 1 }, state).ShouldHaveSingleItem();

    private static AlpsState<int> Next(AlpsGeneticAlgorithm<int> algorithm, int generation, params (int Candidate, double Age)[][] layers) =>
        Next(algorithm, State(generation, layers));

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

    // Pairs each candidate with itself, in the order of the population: first the layer's own members, then the younger layer's.
    private sealed record InOrderSelector : StatelessSelector<AgedCandidate<int>>
    {
        public override IReadOnlyList<EvaluatedCandidate<AgedCandidate<int>>> Select(IReadOnlyList<EvaluatedCandidate<AgedCandidate<int>>> population, ObjectiveDirections objective, int count, IRandomNumberGenerator random) =>
            [.. Enumerable.Range(0, count).Select(i => population[i / 2 % population.Count])];
    }

    private sealed record PositionSelector(ValueArray<int> Positions) : StatelessSelector<AgedCandidate<int>>
    {
        public override IReadOnlyList<EvaluatedCandidate<AgedCandidate<int>>> Select(IReadOnlyList<EvaluatedCandidate<AgedCandidate<int>>> population, ObjectiveDirections objective, int count, IRandomNumberGenerator random) =>
            [.. Positions.Take(count).Select(position => population[position])];
    }

    // Returns new copies of the first member, which equal it as values.
    private sealed record CopyingSelector : StatelessSelector<AgedCandidate<int>>
    {
        public override IReadOnlyList<EvaluatedCandidate<AgedCandidate<int>>> Select(IReadOnlyList<EvaluatedCandidate<AgedCandidate<int>>> population, ObjectiveDirections objective, int count, IRandomNumberGenerator random) =>
            [.. Enumerable.Range(0, count).Select(_ => EvaluatedCandidate.From(population[0].Candidate with { }, population[0].ObjectiveVector))];
    }

    private sealed record DroppingCreator : StatelessCreator<int>
    {
        public override IReadOnlyList<int> Create(int count, IRandomNumberGenerator random) => [.. Enumerable.Range(1, count - 1)];
    }

    private sealed record DroppingCrossover : StatelessCrossover<int>
    {
        public override IReadOnlyList<int> Cross(IReadOnlyList<Parents<int>> parents, IRandomNumberGenerator random) => [.. parents.Skip(1).Select(pair => pair.Parent1)];
    }

    private sealed record DroppingRefiner : StatelessRefiner<int>
    {
        public override IReadOnlyList<int> Refine(IReadOnlyList<int> candidates, IRandomNumberGenerator random) => [.. candidates.Skip(1)];
    }

    private sealed record DroppingEvaluator : StatelessEvaluator<int>
    {
        public override IReadOnlyList<ObjectiveVector> Evaluate(IReadOnlyList<int> candidates, IRandomNumberGenerator random) => [.. candidates.Skip(1).Select(candidate => new ObjectiveVector(candidate))];
    }

    private sealed record NoiseMutator : SingleCandidateMutator<RealVector>
    {
        public override RealVector MutateCandidate(RealVector parent, IRandomNumberGenerator random) =>
            RealVector.Create(parent.Select(value => Math.Clamp(value + random.NextDouble() - 0.5, -5, 5)));
    }

    private sealed record HalfGapScheme : AgingScheme
    {
        public override double GetAgeLimit(int layer) => layer + 0.5;
    }
}
