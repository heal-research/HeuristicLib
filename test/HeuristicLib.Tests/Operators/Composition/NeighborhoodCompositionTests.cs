using HEAL.HeuristicLib.Permutations;
using HEAL.HeuristicLib.TravelingSalesman;

namespace HEAL.HeuristicLib.Tests.Composition;

public sealed class NeighborhoodCompositionTests
{
    private static readonly Permutation Tour = new(3, 0, 5, 1, 4, 2);

    private static readonly TravelingSalesmanProblem Problem = new(new TravelingSalesmanCoordinatesData([
        (0, 0), (3, 1), (5, 4), (2, 6), (7, 2), (1, 5)
    ]));

    // Six cities have 15 inversions.
    private const int InversionCount = 15;

    [Theory]
    [InlineData(10, 4, new[] { 4, 4, 2 })]
    [InlineData(8, 4, new[] { 4, 4 })]
    [InlineData(3, 100, new[] { 3 })]
    [InlineData(0, 4, new int[0])]
    [InlineData(-1, 4, new int[0])]
    public void Sampled_DrawsTheCountInBatches(int count, int batchSize, int[] expected)
    {
        Explore(new InversionMutator().Sampled(count), batchSize).Select(static neighbors => neighbors.Count).ShouldBe(expected);
    }

    [Fact]
    public void Sampled_DrawsAnotherBatchEachTime()
    {
        var batches = Explore(new InversionMutator().Sampled(40), batchSize: 20);

        Moves(batches[0]).ShouldNotBe(Moves(batches[1]));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(4)]
    [InlineData(100)]
    public void Shuffled_HandsOutEveryNeighborOnceInAnotherOrder(int batchSize)
    {
        var listed = Explore(new InversionNeighborhood(), batchSize).SelectMany(Moves).ToArray();
        var shuffled = Explore(new InversionNeighborhood().Shuffled(), batchSize).SelectMany(Moves).ToArray();

        listed.Length.ShouldBe(InversionCount);
        shuffled.ShouldBe(listed, ignoreOrder: true);
        shuffled.ShouldNotBe(listed);
        Explore(new InversionNeighborhood().Shuffled(), batchSize, seed: 2).SelectMany(Moves).ShouldNotBe(shuffled);
    }

    [Fact]
    public void Union_HandsOutOneNeighborhoodAfterTheOther()
    {
        var moves = Explore(new InversionNeighborhood().UnionWith(new SwapNeighborhood(), new InsertionNeighborhood()), batchSize: 7)
            .SelectMany(Moves)
            .ToArray();

        moves.Take(InversionCount).ShouldAllBe(static move => move is InversionMove);
        moves.Skip(InversionCount).Take(15).ShouldAllBe(static move => move is SwapMove);
        moves.Skip(InversionCount + 15).ShouldAllBe(static move => move is TranslocationMove);
        moves.Length.ShouldBeGreaterThan(InversionCount + 15);
    }

    [Fact]
    public void ShuffledUnion_IsScoredLikeItsNeighbors()
    {
        var quality = Evaluate(Tour);
        var batches = Explore(new InversionNeighborhood().UnionWith(new SwapNeighborhood()).Shuffled(), batchSize: 7);

        foreach (var neighbors in batches)
        {
            var scores = neighbors.ScoreWith(Problem, quality).ShouldNotBeNull();
            for (var i = 0; i < neighbors.Count; i++)
                scores[i][0].ShouldBe(Evaluate(neighbors.Build(i))[0], tolerance: 1e-9);
        }
    }

    [Fact]
    public void ANeighborhoodThatBuildsItsNeighbors_TakesTheScoresFromTheMixedBatch()
    {
        var mixed = Explore(new InversionNeighborhood().UnionWith(new ScrambleMutator().Sampled(5)).Shuffled(), batchSize: 100)
            .ShouldHaveSingleItem();

        mixed.ScoreWith(Problem, Evaluate(Tour)).ShouldBeNull();
        mixed.BuildAll().Count.ShouldBe(InversionCount + 5);
    }

    [Fact]
    public void ChoosePerInvocation_ChoosesOneNeighborhoodForAWholeExploration()
    {
        var choice = ChoosePerInvocationOperator.Create<Exploration, Permutation>(new InversionNeighborhood(), new SwapNeighborhood());

        var kinds = Enumerable.Range(0, 20)
            .Select(seed => Explore(choice, batchSize: 4, seed)
                .SelectMany(Moves)
                .Select(static move => move.GetType())
                .Distinct()
                .ShouldHaveSingleItem())
            .ToArray();

        kinds.Distinct().Count().ShouldBe(2);
    }

    // Both choices belong to the same exploration. With equal draws the inner one would always follow the outer one.
    [Fact]
    public void NestedChoices_ReachEveryNeighborhood()
    {
        var inner = ChoosePerInvocationOperator.Create<Exploration, Permutation>(new SwapNeighborhood(), new InversionNeighborhood());
        var outer = ChoosePerInvocationOperator.Create<Exploration, Permutation>(inner, new InsertionNeighborhood());

        var kinds = Enumerable.Range(0, 60)
            .Select(seed => Explore(outer, batchSize: 4, seed)
                .SelectMany(Moves)
                .Select(static move => move.GetType())
                .Distinct()
                .ShouldHaveSingleItem())
            .ToArray();

        kinds.Distinct().ShouldBe([typeof(SwapMove), typeof(InversionMove), typeof(TranslocationMove)], ignoreOrder: true);
    }

    [Fact]
    public void AnExploration_GivesTheSameNeighborsWhenItIsReadAgain()
    {
        IOperator<Exploration, Permutation>[] neighborhoods =
        [
            new InversionNeighborhood().Shuffled(),
            new InversionNeighborhood().UnionWith(new SwapNeighborhood()).Shuffled(),
            new InversionMutator().Sampled(20),
            ChoosePerInvocationOperator.Create<Exploration, Permutation>(
                new SwapNeighborhood().Shuffled(),
                ChoosePerInvocationOperator.Create<Exploration, Permutation>(new InversionNeighborhood(), new InsertionNeighborhood()))
        ];

        foreach (var neighborhood in neighborhoods)
        {
            for (var seed = 0; seed < 10; seed++)
            {
                var exploration = Resolve(neighborhood).Explore(Tour, 4, RandomNumberGenerator.Create(seed));
                var first = exploration.SelectMany(Moves).ToArray();

                exploration.SelectMany(Moves).ShouldBe(first);
            }
        }
    }

    [Fact]
    public void AWrapperThatDrawsNothing_ChangesNoNeighbor()
    {
        var neighborhood = new InversionNeighborhood().Shuffled();

        Explore(neighborhood.Counted(new Counter()).Timed(new Duration()).Named("inversions"), batchSize: 4).SelectMany(Moves)
            .ShouldBe(Explore(neighborhood, batchSize: 4).SelectMany(Moves));
    }

    // The algorithm may stop reading early, so a counter counts what it read.
    [Fact]
    public void Counted_CountsTheNeighborsTheSearchReads()
    {
        var (calls, candidates) = (new Counter(), new Counter());
        var scope = ResolutionScope.Create(TestContext.Current.CancellationToken);
        var neighborhood = scope.For<Permutation, PermutationSearchSpace, TravelingSalesmanProblem>(Problem)
            .Resolve(new InversionNeighborhood().Counted(calls).Counted(candidates, OperatorCountMetric.Candidates));

        neighborhood.Explore(Tour, 4, RandomNumberGenerator.Create(1)).Take(2).Count().ShouldBe(2);
        scope.Resolve(candidates).CurrentCount.ShouldBe(8);

        neighborhood.Explore(Tour, 4, RandomNumberGenerator.Create(1)).Count().ShouldBe(4);
        scope.Resolve(candidates).CurrentCount.ShouldBe(8 + InversionCount);
        scope.Resolve(calls).CurrentCount.ShouldBe(2 + 4);
    }

    [Fact]
    public void Retry_StartsOverOnlyBeforeTheFirstBatch()
    {
        var attempts = 0;
        var early = new FailingNeighborhood(() => ++attempts > 1, FailAfter: 0);
        Explore(early.Retry(3), batchSize: 2).Sum(static neighbors => neighbors.Count).ShouldBe(4);

        var late = new FailingNeighborhood(static () => false, FailAfter: 2);
        Should.Throw<InvalidOperationException>(() => Explore(late.Retry(3), batchSize: 2)).Message.ShouldContain("cannot continue");
    }

    private static Neighbors<Permutation>[] Explore(IOperator<Exploration, Permutation> neighborhood, int batchSize, int seed = 1)
    {
        return Resolve(neighborhood).Explore(Tour, batchSize, RandomNumberGenerator.Create(seed)).ToArray();
    }

    private static IExplorationExecutor<Permutation> Resolve(IOperator<Exploration, Permutation> neighborhood)
    {
        return ResolutionScope.Create(TestContext.Current.CancellationToken)
            .For<Permutation, PermutationSearchSpace, TravelingSalesmanProblem>(Problem)
            .Resolve(neighborhood);
    }

    private static IMove<Permutation>[] Moves(Neighbors<Permutation> neighbors)
    {
        return [.. Enumerable.Range(0, neighbors.Count).Select(neighbors.GetMove)];
    }

    private static ObjectiveVector Evaluate(Permutation tour)
    {
        return Problem.Evaluate(tour, RandomNumberGenerator.NoRandom, TestContext.Current.CancellationToken);
    }

    // Lists four swaps and fails before the given one, unless the callback says that it succeeds.
    private sealed record FailingNeighborhood(Func<bool> Succeeds, int FailAfter) : MoveNeighborhood<Permutation, SwapMove>
    {
        public override IEnumerable<SwapMove> ListMoves(Permutation current)
        {
            var succeeds = Succeeds();
            for (var i = 0; i < 4; i++)
            {
                if (i == FailAfter && !succeeds)
                    throw new RetryableOperationException("interrupted");
                yield return new SwapMove(i, i + 1);
            }
        }
    }
}
