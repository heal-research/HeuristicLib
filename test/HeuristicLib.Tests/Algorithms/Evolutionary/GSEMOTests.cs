using HEAL.HeuristicLib.BoolVectors;
using HEAL.HeuristicLib.Permutations;
using HEAL.HeuristicLib.Tests.TestSupport.Mocks;
using HEAL.HeuristicLib.TravelingSalesman;

namespace HEAL.HeuristicLib.Tests.Evolutionary;

public class GSEMOTests
{
    private const string Child = "new";

    // The leading ones and trailing zeros of six bits have a front of seven points, one for each number of leading ones.
    private static readonly FuncProblem<BoolVector, BoolVectorSearchSpace> LeadingOnesTrailingZeros = FuncProblem.Create(
        (BoolVector bits) => new ObjectiveVector(bits.TakeWhile(bit => bit).Count(), bits.Reverse().TakeWhile(bit => !bit).Count()),
        new BoolVectorSearchSpace(6), MultiObjective.Maximize(2));

    private static readonly GSEMO<BoolVector> BitAlgorithm = GSEMO.Create(new RandomBoolVectorCreator(), new BitFlipMutator());

    [Fact]
    public void Run_FindsTheWholeFrontAndNothingElse()
    {
        var states = (BitAlgorithm with { MaximumIterations = 3000 })
            .RunStreaming(
                LeadingOnesTrailingZeros, RandomNumberGenerator.Create(1), cancellationToken: TestContext.Current.CancellationToken)
            .ToBlockingEnumerable(TestContext.Current.CancellationToken)
            .ToArray();

        states[0].Population.EvaluatedCandidates.Count.ShouldBe(1);
        states[^1].Population.EvaluatedCandidates.Select(member => (member.ObjectiveVector[0], member.ObjectiveVector[1])).Order()
            .ShouldBe([(0, 6), (1, 5), (2, 4), (3, 3), (4, 2), (5, 1), (6, 0)]);
    }

    // The archive is a (0, 4), b (2, 2) and c (4, 0), all minimized.
    // Partitions of the child: dominated, incomparable, dominating one, two and all members, and equal to one member.
    [Theory]
    [InlineData(3, 3, new[] { "a", "b", "c" })]
    [InlineData(1, 3, new[] { "a", "b", "c", Child })]
    [InlineData(2, 1, new[] { "a", "c", Child })]
    [InlineData(2, 0, new[] { "a", Child })]
    [InlineData(0, 0, new[] { Child })]
    [InlineData(2, 2, new[] { "a", "c", Child })]
    public void AChild_EntersUnlessItIsDominatedAndRemovesWhatItDominatesOrEquals(double first, double second, string[] expected)
    {
        ArchiveAfter(new ObjectiveVector(first, second), MultiObjective.Minimize(2), Named("a", 0, 4), Named("b", 2, 2), Named("c", 4, 0))
            .ShouldBe(expected);
    }

    // The archive is a (1, 2) and b (infinity, 1), all minimized. An undefined value is worse than any other, also than
    // infinity, and equal to another undefined one.
    // Partitions of the child: undefined and dominated, undefined but best in the other objective, negative infinity
    // dominating one and both, and equal to an infinite member.
    [Theory]
    [InlineData(double.NaN, 1, new[] { "a", "b" })]
    [InlineData(double.NaN, 0, new[] { "a", "b", Child })]
    [InlineData(double.NegativeInfinity, 2, new[] { "b", Child })]
    [InlineData(double.NegativeInfinity, 1, new[] { Child })]
    [InlineData(double.PositiveInfinity, 1, new[] { "a", Child })]
    public void AChildWithUndefinedOrInfiniteValues_RanksUndefinedValuesLast(double first, double second, string[] expected)
    {
        ArchiveAfter(
            new ObjectiveVector(first, second), MultiObjective.Minimize(2),
            Named("a", 1, 2), Named("b", double.PositiveInfinity, 1))
            .ShouldBe(expected);
    }

    // The start state is a (1, 1) and b (3, 3), both minimized, so a dominates b.
    // Partitions of the child: dominated by both, dominated by a and dominating b, incomparable to both, dominating both.
    [Theory]
    [InlineData(4, 4, new[] { "a", "b" })]
    [InlineData(2, 2, new[] { "a" })]
    [InlineData(0, 9, new[] { "a", "b", Child })]
    [InlineData(0, 0, new[] { Child })]
    public void ADominatedMemberOfTheStartState_StaysUntilAChildRemovesIt(double first, double second, string[] expected)
    {
        var child = new ObjectiveVector(first, second);

        ArchiveAfter(child, MultiObjective.Minimize(2), Named("a", 1, 1), Named("b", 3, 3)).ShouldBe(expected);
        ArchiveAfter(child, MultiObjective.Minimize(2), Named("b", 3, 3), Named("a", 1, 1)).ShouldBe(expected, ignoreOrder: true);
    }

    [Fact]
    public void AChild_IsComparedInTheObjectiveDirections()
    {
        var objective = MultiObjective.Create(ObjectiveDirection.Minimize, ObjectiveDirection.Maximize);

        ArchiveAfter(new ObjectiveVector(0, 2), objective, Named("a", 1, 1)).ShouldBe([Child]);
    }

    // Partitions: better, equal and worse than the only member.
    [Theory]
    [InlineData(1, Child)]
    [InlineData(2, Child)]
    [InlineData(3, "a")]
    public void WithASingleObjective_TheArchiveIsTheBestCandidate(double child, string expected)
    {
        ArchiveAfter(new ObjectiveVector(child), SingleObjective.Minimize, Named("a", 2)).ShouldBe([expected]);
    }

    // Each candidate is an index into random objective vectors. Few distinct values make ties, equal vectors and undefined
    // values frequent.
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void TheArchive_HoldsTheNewestOfAllCandidatesThatNothingDominates(int objectiveCount)
    {
        const int candidateCount = 30;
        double[] values = [double.NaN, double.PositiveInfinity, double.NegativeInfinity, -0.0, 0.0, 1, 2, 3];
        var random = RandomNumberGenerator.Create(1);
        var objective = MultiObjective.Create(random.NextInts(objectiveCount, 2).Select(value => value == 1).ToArray());
        var vectors = Enumerable.Range(0, candidateCount)
            .Select(_ => new ObjectiveVector(random.NextInts(objectiveCount, values.Length).Select(value => values[value]).ToArray()))
            .ToArray();
        var problem = FuncProblem.Create((int index) => vectors[index], DummySearchSpace<int>.Instance, objective);
        var algorithm = GSEMO.Create(
            new RandomIndexCreator(candidateCount), new RandomIndexMutator(candidateCount), maximumIterations: 200);
        var evaluated = new List<int>();
        var run = algorithm.CreateRun(problem, RandomNumberGenerator.Create(2),
            [algorithm.Evaluator.Invocations.Observing(call => evaluated.AddRange(call.Candidates))],
            cancellationToken: TestContext.Current.CancellationToken);

        foreach (var state in run.Stream())
        {
            var expected = evaluated.Distinct().Where(candidate => !evaluated.Any(other =>
                vectors[other].Dominates(vectors[candidate], objective)
                || (evaluated.LastIndexOf(other) > evaluated.LastIndexOf(candidate)
                    && vectors[other].IsEqualTo(vectors[candidate], objective))));
            state.Population.Candidates.Order().ShouldBe(expected.Order(), $"after {evaluated.Count} candidates");
        }
        evaluated.Count.ShouldBe(200);
    }

    // The archive is a (0, 4) and d (4, 0), both minimized. The children of one step score in the given order.
    // Partitions: all enter, a later child is dominated by, dominates or equals an earlier one, and one child is dominated
    // by a member while the next one enters.
    [Theory]
    [InlineData(new double[] { 1, 3, 3, 1 }, new[] { "a", "d", "1", "2" })]
    [InlineData(new double[] { 1, 1, 2, 2 }, new[] { "a", "d", "1" })]
    [InlineData(new double[] { 2, 2, 1, 1 }, new[] { "a", "d", "2" })]
    [InlineData(new double[] { 2, 2, 2, 2 }, new[] { "a", "d", "2" })]
    [InlineData(new double[] { 5, 5, 2, 2 }, new[] { "a", "d", "2" })]
    public void TheChildrenOfABatch_EnterOneAfterAnother(double[] scores, string[] expected)
    {
        var problem = FuncProblem.Create(
            (string name) => name == "1" ? new ObjectiveVector(scores[0], scores[1]) : new ObjectiveVector(scores[2], scores[3]),
            DummySearchSpace<string>.Instance, MultiObjective.Minimize(2));
        var algorithm = GSEMO.Create(new ConstantCreator(Child), new NumberingMutator(), maximumIterations: 1, batchSize: 2);

        algorithm.RunToCompletion(
                problem, RandomNumberGenerator.Create(1), Archive(Named("a", 0, 4), Named("d", 4, 0)),
                TestContext.Current.CancellationToken)
            .Population.Candidates.ShouldBe(expected);
    }

    // The first step creates the first member. Every other step calls the evaluator once with a whole batch, and sizes below
    // one act as one.
    [Theory]
    [InlineData(-1, 1)]
    [InlineData(0, 1)]
    [InlineData(1, 1)]
    [InlineData(2, 2)]
    [InlineData(5, 5)]
    public void EveryStepAfterTheFirst_EvaluatesOneBatch(int batchSize, int expected)
    {
        var algorithm = BitAlgorithm with { BatchSize = batchSize, MaximumIterations = 3 };
        var batches = new List<int>();
        algorithm.CreateRun(LeadingOnesTrailingZeros, RandomNumberGenerator.Create(1),
            [algorithm.Evaluator.Invocations.Observing(call => batches.Add(call.Candidates.Count))],
            cancellationToken: TestContext.Current.CancellationToken).Complete();

        batches.ShouldBe([1, expected, expected]);
    }

    // The probability that 60 random picks from three members miss one of them is below 1 in a billion.
    [Fact]
    public void EveryChildOfABatch_HasAParentOfItsOwn()
    {
        var algorithm = Constant() with { BatchSize = 60 };
        var parents = new List<string>();
        algorithm.CreateRun(
            Problem(new ObjectiveVector(1, 3), MultiObjective.Minimize(2)), RandomNumberGenerator.Create(1),
            [algorithm.Mutator.Invocations.Observing(call => parents.AddRange(call.Parents))],
            cancellationToken: TestContext.Current.CancellationToken)
            .Complete(Archive(Named("a", 0, 4), Named("b", 2, 2), Named("c", 4, 0)));

        parents.Count.ShouldBe(60);
        parents.Distinct().Order().ShouldBe(["a", "b", "c"]);
    }

    // With 300 runs, each of the three members is expected 100 times with a standard deviation of about 8.
    [Fact]
    public void EveryMember_IsEquallyLikelyToBeTheParent()
    {
        var algorithm = Constant();
        var archive = Archive(Named("a", 0, 4), Named("b", 2, 2), Named("c", 4, 0));
        var problem = Problem(new ObjectiveVector(1, 3), MultiObjective.Minimize(2));

        var parents = Enumerable.Range(0, 300).SelectMany(seed =>
        {
            var selected = new List<string>();
            algorithm.CreateRun(problem, RandomNumberGenerator.Create(seed),
                [algorithm.Mutator.Invocations.Observing(call => selected.AddRange(call.Parents))],
                cancellationToken: TestContext.Current.CancellationToken).Complete(archive);
            return selected;
        }).ToArray();

        parents.Length.ShouldBe(300);
        foreach (var member in archive.Population.Candidates)
            parents.Count(parent => parent == member).ShouldBeInRange(70, 130);
    }

    // The old scores make a, b and c the front, and a dominates the child. The new scores put b before a.
    [Theory]
    [InlineData(false, new[] { "a", "b", "c" }, new double[] { 0, 2, 4 })]
    [InlineData(true, new[] { "b", "c", Child }, new double[] { 2, 4, 0 })]
    public void Reevaluation_RebuildsTheArchiveFromTheNewScores(bool reevaluate, string[] expected, double[] expectedFirstValues)
    {
        var problem = FuncProblem.Create((string name) => name switch
        {
            "a" => new ObjectiveVector(3, 3),
            "b" => new ObjectiveVector(2, 2),
            "c" => new ObjectiveVector(4, 0),
            _ => new ObjectiveVector(0, 9)
        }, DummySearchSpace<string>.Instance, MultiObjective.Minimize(2));

        var members = (Constant() with { Reevaluation = reevaluate ? Trigger.EveryIteration() : null })
            .RunToCompletion(problem, RandomNumberGenerator.Create(1), Archive(Named("a", 0, 4), Named("b", 2, 2), Named("c", 4, 0)),
                TestContext.Current.CancellationToken)
            .Population.EvaluatedCandidates;

        members.Select(member => member.Candidate).ShouldBe(expected);
        members.Select(member => member.ObjectiveVector[0]).ShouldBe(expectedFirstValues);
    }

    [Fact]
    public void Reevaluation_KeepsOneOfTheMembersThatAreNowEqual()
    {
        var problem = FuncProblem.Create((string name) => name switch
        {
            "a" or "b" => new ObjectiveVector(2, 2),
            "c" => new ObjectiveVector(4, 0),
            _ => new ObjectiveVector(9, 9)
        }, DummySearchSpace<string>.Instance, MultiObjective.Minimize(2));

        var state = (Constant() with { Reevaluation = Trigger.EveryIteration() }).RunToCompletion(
            problem, RandomNumberGenerator.Create(1), Archive(Named("a", 0, 4), Named("b", 2, 2), Named("c", 4, 0)),
            TestContext.Current.CancellationToken);

        state.Population.Candidates.ShouldBe(["b", "c"]);
    }

    [Fact]
    public void ARefiner_ReplacesTheFirstMemberAndTheChildrenBeforeTheyAreEvaluated()
    {
        var problem = FuncProblem.Create((string name) => name switch
        {
            "created, refined" => new ObjectiveVector(0, 1),
            "mutated, refined" => new ObjectiveVector(1, 0),
            _ => new ObjectiveVector(9, 9)
        }, DummySearchSpace<string>.Instance, MultiObjective.Minimize(2));
        var algorithm = GSEMO.Create(
            new ConstantCreator("created"), new ConstantMutator("mutated"), refiner: new MarkingRefiner(), maximumIterations: 2);

        var members = algorithm
            .RunToCompletion(problem, RandomNumberGenerator.Create(1), cancellationToken: TestContext.Current.CancellationToken)
            .Population.EvaluatedCandidates;

        members.Select(member => member.Candidate).ShouldBe(["created, refined", "mutated, refined"]);
        members.Select(member => member.ObjectiveVector[0]).ShouldBe([0, 1]);
    }

    [Fact]
    public void TheFactories_UseEveryArgument()
    {
        var problem = new TravelingSalesmanProblem();
        var creator = new RandomPermutationCreator();
        var mutator = new InversionMutator();
        var evaluator = new ProblemEvaluator<Permutation>();
        var refiner = NoChangeOperator<Refinement, Permutation>.Instance;
        var interceptor = new NoChangeOperator<Interception<PopulationState<Permutation>>, Permutation>();
        var reevaluation = Trigger.EveryIteration();
        GSEMO<Permutation>[] algorithms =
        [
            GSEMO.Create(creator, mutator, evaluator, refiner, interceptor, maximumIterations: 7, batchSize: 3, reevaluation: reevaluation),
            GSEMO.For(problem, creator, mutator, evaluator, refiner, interceptor,
                maximumIterations: 7, batchSize: 3, reevaluation: reevaluation),
            GSEMO.For(problem.SearchSpace, creator, mutator, evaluator, refiner, interceptor,
                maximumIterations: 7, batchSize: 3, reevaluation: reevaluation)
        ];

        foreach (var algorithm in algorithms)
        {
            algorithm.Creator.ShouldBeSameAs(creator);
            algorithm.Mutator.ShouldBeSameAs(mutator);
            algorithm.Evaluator.ShouldBeSameAs(evaluator);
            algorithm.Refiner.ShouldBeSameAs(refiner);
            algorithm.Interceptor.ShouldBeSameAs(interceptor);
            algorithm.Reevaluation.ShouldBeSameAs(reevaluation);
            algorithm.MaximumIterations.ShouldBe(7);
            algorithm.BatchSize.ShouldBe(3);
        }
    }

    // A nonpositive limit creates no candidate. A positive limit includes the first member, and with the default batch size
    // each iteration evaluates one candidate.
    [Theory]
    [InlineData(-1, 0)]
    [InlineData(0, 0)]
    [InlineData(1, 1)]
    [InlineData(3, 3)]
    [InlineData(null, 20)]
    public void Run_EndsAtTheIterationLimit(int? limit, int expectedStates)
    {
        var algorithm = BitAlgorithm with { MaximumIterations = limit };
        var evaluated = 0;
        var run = algorithm.CreateRun(LeadingOnesTrailingZeros, RandomNumberGenerator.Create(1),
            [algorithm.Evaluator.Invocations.Observing(call => evaluated += call.Candidates.Count)],
            cancellationToken: TestContext.Current.CancellationToken);

        run.Stream().ToBlockingEnumerable(TestContext.Current.CancellationToken).Take(20).Count().ShouldBe(expectedStates);
        evaluated.ShouldBe(expectedStates);
    }

    private static GSEMO<string> Constant()
    {
        return GSEMO.Create(new ConstantCreator(Child), new ConstantMutator(Child), maximumIterations: 1);
    }

    private static FuncProblem<string, DummySearchSpace<string>> Problem(ObjectiveVector child, ObjectiveDirections objective)
    {
        return FuncProblem.Create((string _) => child, DummySearchSpace<string>.Instance, objective);
    }

    private static EvaluatedCandidate<string> Named(string name, params double[] objectives)
    {
        return EvaluatedCandidate.From(name, new ObjectiveVector(objectives));
    }

    private static PopulationState<string> Archive(params EvaluatedCandidate<string>[] members)
    {
        return Population.From(members).ToPopulationState();
    }

    // One step from the archive, with a child that has the given objective vector.
    private static IReadOnlyList<string> ArchiveAfter(
        ObjectiveVector child, ObjectiveDirections objective, params EvaluatedCandidate<string>[] archive)
    {
        return Constant()
            .RunToCompletion(
                Problem(child, objective), RandomNumberGenerator.Create(1), Archive(archive), TestContext.Current.CancellationToken)
            .Population.Candidates;
    }

    private sealed record ConstantCreator(string Value) : StatelessCreator<string>
    {
        public override IReadOnlyList<string> Create(int count, IRandomNumberGenerator random) => [.. Enumerable.Repeat(Value, count)];
    }

    private sealed record ConstantMutator(string Value) : StatelessMutator<string>
    {
        public override IReadOnlyList<string> Mutate(IReadOnlyList<string> parents, IRandomNumberGenerator random)
        {
            return [.. Enumerable.Repeat(Value, parents.Count)];
        }
    }

    private sealed record NumberingMutator : StatelessMutator<string>
    {
        public override IReadOnlyList<string> Mutate(IReadOnlyList<string> parents, IRandomNumberGenerator random)
        {
            return [.. parents.Select((_, index) => $"{index + 1}")];
        }
    }

    private sealed record MarkingRefiner : StatelessRefiner<string>
    {
        public override IReadOnlyList<string> Refine(IReadOnlyList<string> candidates, IRandomNumberGenerator random)
        {
            return [.. candidates.Select(candidate => $"{candidate}, refined")];
        }
    }

    private sealed record RandomIndexCreator(int Count) : StatelessCreator<int>
    {
        public override IReadOnlyList<int> Create(int count, IRandomNumberGenerator random) => random.NextInts(count, Count);
    }

    private sealed record RandomIndexMutator(int Count) : StatelessMutator<int>
    {
        public override IReadOnlyList<int> Mutate(IReadOnlyList<int> parents, IRandomNumberGenerator random)
        {
            return random.NextInts(parents.Count, Count);
        }
    }
}
