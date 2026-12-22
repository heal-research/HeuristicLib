using HEAL.HeuristicLib.Inspection;
using HEAL.HeuristicLib.Operators.Selectors;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.Tests.TestSupport.Mocks;
using HEAL.HeuristicLib.Tests.TestSupport.Random;

namespace HEAL.HeuristicLib.Tests.Operators.Selectors;

public class SelectorCompositionTests
{
    [Fact]
    public void DistinctParentPairsSelector_AcceptsDistinctPairsWithoutRetrying()
    {
        var problem = CreateProblem();
        var observed = BestSelector.For(problem);
        var selector = observed.DistinctParentPairs(maximumAttempts: 3);
        var scope = ResolutionScope.Create(TestContext.Current.CancellationToken);
        var executor = scope.Resolve<int, DummySearchSpace<int>, FuncProblem<int, DummySearchSpace<int>>>(selector.Counting(observed, out var counted), problem);
        var counter = scope.Results.Result(counted);
        var population = new[]
        {
            EvaluatedCandidate.From(1, new ObjectiveVector(1.0)),
            EvaluatedCandidate.From(2, new ObjectiveVector(2.0))
        };

        var selected = executor.Select(population, 2, RandomNumberGenerator.Create(1));

        selected.ShouldBe(population);
        counter.CurrentCount.ShouldBe(1);
    }

    [Theory]
    [InlineData(1, new[] { 1 })]
    [InlineData(3, new[] { 1, 2, 3 })]
    public void DistinctParentPairsSelector_KeepsTheTrailingCandidateOfAnOddCount(int count, int[] expected)
    {
        var executor = ResolutionScope.Create(TestContext.Current.CancellationToken).Resolve<int, DummySearchSpace<int>, FuncProblem<int, DummySearchSpace<int>>>(
            new RangeSelector(0).DistinctParentPairs(maximumAttempts: 2), CreateProblem());

        var selected = executor.Select(CreatePopulation(1, 2, 3), count, RandomNumberGenerator.Create(1));

        selected.Select(candidate => candidate.Candidate).ShouldBe(expected);
    }

    [Fact]
    public void DistinctParentPairsSelector_RetriesPairsWithEqualObjectiveVectors()
    {
        // Each draw below 0.5 returns [1, 2, 3, 4]: the pair (1, 2) has equal vectors, the pair (3, 4) differs.
        var executor = ResolutionScope.Create(TestContext.Current.CancellationToken).Resolve<int, DummySearchSpace<int>, FuncProblem<int, DummySearchSpace<int>>>(
            new ScriptedPairsSelector().DistinctParentPairs(maximumAttempts: 3), CreateProblem());

        var selected = executor.Select(CreatePairPopulation(), 4, new SequenceRandomNumberGenerator(0.0, 0.0));

        selected.Select(candidate => candidate.Candidate).ShouldBe([3, 4, 3, 4]);
    }

    [Fact]
    public void DistinctParentPairsSelector_FillsRemainingPlacesWithEqualPairsFromTheLastAttempt()
    {
        // The first draw returns [1, 2, 3, 4]; the last attempt's draw returns [1, 2, 1, 2], only equal pairs.
        var executor = ResolutionScope.Create(TestContext.Current.CancellationToken).Resolve<int, DummySearchSpace<int>, FuncProblem<int, DummySearchSpace<int>>>(
            new ScriptedPairsSelector().DistinctParentPairs(maximumAttempts: 2), CreateProblem());

        var selected = executor.Select(CreatePairPopulation(), 4, new SequenceRandomNumberGenerator(0.0, 0.9));

        selected.Select(candidate => candidate.Candidate).ShouldBe([3, 4, 1, 2]);
    }

    [Theory]
    [InlineData(3)]
    [InlineData(4)]
    public void DistinctParentPairsSelector_ReturnsOnlyWhatTheChildSupplies(int count)
    {
        var executor = ResolutionScope.Create(TestContext.Current.CancellationToken).Resolve<int, DummySearchSpace<int>, FuncProblem<int, DummySearchSpace<int>>>(
            new RangeSelector(0).DistinctParentPairs(maximumAttempts: 1), CreateProblem());

        var selected = executor.Select(CreatePopulation(1, 2), count, RandomNumberGenerator.Create(1));

        selected.Select(candidate => candidate.Candidate).ShouldBe([1, 2]);
    }

    // Attempt classes: one, zero, negative and the smallest integer make a single selection whose equal pairs fill the
    // result. Two is the control that retries: the first draw returns [1, 2, 1, 2], the second [1, 2, 3, 4].
    [Theory]
    [InlineData(int.MinValue, new[] { 1, 2, 1, 2 })]
    [InlineData(-1, new[] { 1, 2, 1, 2 })]
    [InlineData(0, new[] { 1, 2, 1, 2 })]
    [InlineData(1, new[] { 1, 2, 1, 2 })]
    [InlineData(2, new[] { 3, 4, 1, 2 })]
    public void DistinctParentPairsSelector_WithoutPositiveMaxAttemptsSelectsOnceWithoutRetrying(int maximumAttempts, int[] expected)
    {
        var executor = ResolutionScope.Create(TestContext.Current.CancellationToken).Resolve<int, DummySearchSpace<int>, FuncProblem<int, DummySearchSpace<int>>>(
            new ScriptedPairsSelector().DistinctParentPairs(maximumAttempts), CreateProblem());

        var selected = executor.Select(CreatePairPopulation(), 4, new SequenceRandomNumberGenerator(0.9, 0.0));

        selected.Select(candidate => candidate.Candidate).ShouldBe(expected);
    }

    [Fact]
    public void OrderedParentPairsSelector_PutsTheBetterCandidateFirstInEachConsecutivePair()
    {
        var selector = new RangeSelector(0).OrderedParentPairs();
        var executor = ResolutionScope.Create(TestContext.Current.CancellationToken).Resolve<int, DummySearchSpace<int>, FuncProblem<int, DummySearchSpace<int>>>(selector, CreateProblem());
        EvaluatedCandidate<int>[] population =
        [
            EvaluatedCandidate.From(30, new ObjectiveVector(3.0)),
            EvaluatedCandidate.From(10, new ObjectiveVector(1.0)),
            EvaluatedCandidate.From(20, new ObjectiveVector(2.0)),
            EvaluatedCandidate.From(21, new ObjectiveVector(2.0)),
            EvaluatedCandidate.From(40, new ObjectiveVector(4.0)),
            EvaluatedCandidate.From(50, new ObjectiveVector(5.0)),
            EvaluatedCandidate.From(70, new ObjectiveVector(7.0))
        ];

        var selected = executor.Select(population, population.Length, RandomNumberGenerator.Create(1));

        selector.ChildOperator.ShouldBeOfType<RangeSelector>();
        selected.Select(candidate => candidate.Candidate).ShouldBe([10, 30, 20, 21, 40, 50, 70]);
        population.Select(candidate => candidate.Candidate).ShouldBe([30, 10, 20, 21, 40, 50, 70]);
    }

    [Fact]
    public void OrderedParentPairsSelector_FollowsTheObjectiveDirection()
    {
        var problem = FuncProblem.Create(static (int candidate) => candidate, DummySearchSpace<int>.Instance, SingleObjective.Maximize);
        var executor = ResolutionScope.Create(TestContext.Current.CancellationToken).Resolve<int, DummySearchSpace<int>, FuncProblem<int, DummySearchSpace<int>>>(
            OrderedParentPairsSelector.Create(new RangeSelector(0)), problem);

        var selected = executor.Select(CreatePopulation(1, 3, 4, 2), 4, RandomNumberGenerator.Create(1));

        selected.Select(candidate => candidate.Candidate).ShouldBe([3, 1, 4, 2]);
    }

    [Fact]
    public void OrderedParentPairsSelector_WithoutATotalOrderSwapsOnlyDominatedFirstCandidates()
    {
        var problem = FuncProblem.Create(static (int candidate) => candidate, DummySearchSpace<int>.Instance, MultiObjective.Minimize(2));
        var executor = ResolutionScope.Create(TestContext.Current.CancellationToken).Resolve<int, DummySearchSpace<int>, FuncProblem<int, DummySearchSpace<int>>>(
            new RangeSelector(0).OrderedParentPairs(), problem);

        var selected = executor.Select(CreateTwoObjectivePopulation(), 6, RandomNumberGenerator.Create(1));

        selected.Select(candidate => candidate.Candidate).ShouldBe([2, 1, 3, 4, 5, 6]);
    }

    [Fact]
    public void ToParents_OrdersEachPairLikeOrderedParentPairsSelector()
    {
        var population = CreateTwoObjectivePopulation();

        population.ToParents(MultiObjective.Minimize(2)).ShouldBe([Parents.From(2, 1), Parents.From(3, 4), Parents.From(5, 6)]);
        population.ToParents().ShouldBe([Parents.From(1, 2), Parents.From(3, 4), Parents.From(5, 6)]);
        CreatePopulation(3, 1, 4).ToParents(SingleObjective.Minimize).ShouldBe([Parents.From(1, 3)]);
    }

    [Fact]
    public void OrderedParentPairsSelector_ComposesWithDistinctParentPairsInEitherOrder()
    {
        var problem = CreateProblem();
        var population = CreatePopulation(4, 3, 2, 2, 1, 1, 6, 5);
        var distinctThenOrdered = new RangeSelector(0).DistinctParentPairs(maximumAttempts: 1).OrderedParentPairs();
        var orderedThenDistinct = new RangeSelector(0).OrderedParentPairs().DistinctParentPairs(maximumAttempts: 1);

        var first = ResolutionScope.Create(TestContext.Current.CancellationToken).Resolve<int, DummySearchSpace<int>, FuncProblem<int, DummySearchSpace<int>>>(distinctThenOrdered, problem)
            .Select(population, 8, RandomNumberGenerator.Create(1));
        var second = ResolutionScope.Create(TestContext.Current.CancellationToken).Resolve<int, DummySearchSpace<int>, FuncProblem<int, DummySearchSpace<int>>>(orderedThenDistinct, problem)
            .Select(population, 8, RandomNumberGenerator.Create(1));

        first.Select(candidate => candidate.Candidate).ShouldBe([3, 4, 5, 6, 2, 2, 1, 1]);
        second.Select(candidate => candidate.Candidate).ShouldBe([3, 4, 5, 6, 2, 2, 1, 1]);
    }

    [Fact]
    public void GenderSpecificSelector_AlignsFemaleAndMaleSelectionsAsPairs()
    {
        var femaleSelector = new RangeSelector(0);
        var maleSelector = new RangeSelector(2);
        var selector = GenderSpecificSelector.Create(femaleSelector, maleSelector);
        var problem = CreateProblem();
        var executor = ResolutionScope.Create(TestContext.Current.CancellationToken).Resolve<int, DummySearchSpace<int>, FuncProblem<int, DummySearchSpace<int>>>(selector, problem);
        var population = CreatePopulation(1, 2, 3, 4);

        var selected = executor.Select(population, 4, RandomNumberGenerator.Create(1));

        selector.FemaleSelector.ShouldBeSameAs(femaleSelector);
        selector.MaleSelector.ShouldBeSameAs(maleSelector);
        selected.Select(candidate => candidate.Candidate).ShouldBe([1, 3, 2, 4]);
    }

    [Fact]
    public void GenderSpecificSelector_UsesFemaleSelectorForUnpairedFinalCandidate()
    {
        var selector = new RangeSelector(0).PairWith(new RangeSelector(2));
        var problem = CreateProblem();
        var executor = ResolutionScope.Create(TestContext.Current.CancellationToken).Resolve<int, DummySearchSpace<int>, FuncProblem<int, DummySearchSpace<int>>>(selector, problem);

        var selected = executor.Select(CreatePopulation(1, 2, 3, 4), 3, RandomNumberGenerator.Create(1));

        selected.Select(candidate => candidate.Candidate).ShouldBe([1, 3, 2]);
    }

    private static FuncProblem<int, DummySearchSpace<int>> CreateProblem() =>
        FuncProblem.Create(static (int candidate) => candidate, DummySearchSpace<int>.Instance, SingleObjective.Minimize);

    private static IReadOnlyList<EvaluatedCandidate<int>> CreatePopulation(params int[] candidates) =>
        candidates.Select(candidate => EvaluatedCandidate.From(candidate, new ObjectiveVector(candidate))).ToArray();

    // Pairs: 2 dominates 1; 3 and 4 are mutually nondominated; 5 and 6 are equal.
    private static EvaluatedCandidate<int>[] CreateTwoObjectivePopulation() =>
    [
        EvaluatedCandidate.From(1, new ObjectiveVector(2.0, 2.0)),
        EvaluatedCandidate.From(2, new ObjectiveVector(1.0, 1.0)),
        EvaluatedCandidate.From(3, new ObjectiveVector(1.0, 2.0)),
        EvaluatedCandidate.From(4, new ObjectiveVector(2.0, 1.0)),
        EvaluatedCandidate.From(5, new ObjectiveVector(1.0, 1.0)),
        EvaluatedCandidate.From(6, new ObjectiveVector(1.0, 1.0))
    ];

    private static EvaluatedCandidate<int>[] CreatePairPopulation() =>
    [
        EvaluatedCandidate.From(1, new ObjectiveVector(1.0)),
        EvaluatedCandidate.From(2, new ObjectiveVector(1.0)),
        EvaluatedCandidate.From(3, new ObjectiveVector(2.0)),
        EvaluatedCandidate.From(4, new ObjectiveVector(3.0))
    ];

    private sealed record ScriptedPairsSelector : StatelessSelector<int, DummySearchSpace<int>, FuncProblem<int, DummySearchSpace<int>>>
    {
        public override IReadOnlyList<EvaluatedCandidate<int>> Select(IReadOnlyList<EvaluatedCandidate<int>> population, ObjectiveDirections objective, int count, IRandomNumberGenerator random, DummySearchSpace<int> searchSpace, FuncProblem<int, DummySearchSpace<int>> problem) =>
            random.NextDouble() < 0.5
                ? [population[0], population[1], population[2], population[3]]
                : [population[0], population[1], population[0], population[1]];
    }

    private sealed record RangeSelector(int Offset) : StatelessSelector<int, DummySearchSpace<int>, FuncProblem<int, DummySearchSpace<int>>>
    {
        public override IReadOnlyList<EvaluatedCandidate<int>> Select(IReadOnlyList<EvaluatedCandidate<int>> population, ObjectiveDirections objective, int count, IRandomNumberGenerator random, DummySearchSpace<int> searchSpace, FuncProblem<int, DummySearchSpace<int>> problem) =>
            population.Skip(Offset).Take(count).ToArray();
    }
}
