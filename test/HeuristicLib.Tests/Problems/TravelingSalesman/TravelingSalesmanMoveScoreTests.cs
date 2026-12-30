using HEAL.HeuristicLib.LocalSearch;
using HEAL.HeuristicLib.Permutations;
using HEAL.HeuristicLib.TravelingSalesman;

namespace HEAL.HeuristicLib.Tests.TravelingSalesman;

// The full evaluation of the changed tour is the independent expected result. Integer distances keep both sums exact.
public class TravelingSalesmanMoveScoreTests
{
    public enum Distances
    {
        Coordinates,
        SymmetricMatrix,
        AsymmetricMatrix
    }

    // Lengths: 1 has no segment to move, 2 and 3 have cities that are neighbors on both sides, 7 has moves whose changed
    // connections are all apart.
    public static TheoryData<Distances, int> Instances =>
        new MatrixTheoryData<Distances, int>(Enum.GetValues<Distances>(), [1, 2, 3, 4, 5, 7]);

    [Theory]
    [MemberData(nameof(Instances))]
    public void InversionScores_EqualTheFullEvaluation(Distances distances, int cities)
    {
        ShouldScoreLikeTheFullEvaluation(distances, cities,
            Enumerable.Range(0, cities)
                .SelectMany(start => Enumerable.Range(start, cities - start).Select(end => new InversionMove(start, end))));
    }

    [Theory]
    [MemberData(nameof(Instances))]
    public void SwapScores_EqualTheFullEvaluation(Distances distances, int cities)
    {
        ShouldScoreLikeTheFullEvaluation(distances, cities,
            Enumerable.Range(0, cities).SelectMany(first => Enumerable.Range(0, cities).Select(second => new SwapMove(first, second))));
    }

    [Theory]
    [MemberData(nameof(Instances))]
    public void TranslocationScores_EqualTheFullEvaluation(Distances distances, int cities)
    {
        ShouldScoreLikeTheFullEvaluation(distances, cities, AllTranslocations(cities));
    }

    // Every connection outside the tour can be forbidden, so many neighbors are infinitely long, and the long distances
    // must not reach the scores of the others.
    [Theory]
    [InlineData(4, double.PositiveInfinity)]
    [InlineData(5, double.PositiveInfinity)]
    [InlineData(7, double.PositiveInfinity)]
    [InlineData(4, 1e20)]
    [InlineData(5, 1e20)]
    [InlineData(7, 1e20)]
    public void ForbiddenConnections_AreScoredLikeTheFullEvaluation(int cities, double forbidden)
    {
        for (var seed = 0; seed < 20; seed++)
        {
            var random = RandomNumberGenerator.Create(seed);
            var tour = random.Fork("tour").NextPermutation(cities);
            var matrix = CreateMatrix(cities, random.Fork("distances"), isSymmetric: false);
            for (var from = 0; from < cities; from++)
            {
                for (var to = 0; to < cities; to++)
                {
                    var isUsed = Enumerable.Range(0, cities).Any(i => tour[i] == from && tour[(i + 1) % cities] == to);
                    if (!isUsed && random.NextInt(3) == 0)
                        matrix[from, to] = forbidden;
                }
            }

            var problem = CreateMatrixProblem(matrix);
            ShouldNotContradict(problem, tour, new InversionNeighborhood().ListMoves(tour));
            ShouldNotContradict(problem, tour, new SwapNeighborhood().ListMoves(tour));
            ShouldNotContradict(problem, tour, AllTranslocations(cities));
        }
    }

    // The start uses the expensive connection from city 0 to city 1, and every other direction avoids it.
    [Theory]
    [InlineData(double.PositiveInfinity)]
    [InlineData(1e20)]
    public void AClimbFromAnExpensiveTour_ReachesTheOrdinaryOne(double cost)
    {
        var problem = CreateMatrixProblem(new[,] { { 0, cost, 1 }, { 1, 0, 1 }, { 1, 1, 0 } });
        var climber = HillClimber.For(problem, new SwapNeighborhood());

        foreach (var evaluator in (IOperator<Evaluation, Permutation>[])[climber.Evaluator, climber.Evaluator.VerifyingScores()])
        {
            var final = Climb(climber with { Evaluator = evaluator }, problem, new Permutation(0, 1, 2));

            final.ObjectiveVector[0].ShouldBe(3);
        }
    }

    // One connection of the start is expensive in both directions. The end must be a local optimum of the ordinary lengths.
    [Theory]
    [InlineData(double.PositiveInfinity, LocalSearchDirection.FirstImprovement)]
    [InlineData(double.PositiveInfinity, LocalSearchDirection.BestImprovement)]
    [InlineData(1e20, LocalSearchDirection.FirstImprovement)]
    [InlineData(1e20, LocalSearchDirection.BestImprovement)]
    public void AClimbFromAnExpensiveTour_EndsAtALocalOptimum(double cost, LocalSearchDirection direction)
    {
        const int cities = 9;
        var matrix = CreateMatrix(cities, RandomNumberGenerator.Create(3), isSymmetric: true);
        matrix[4, 5] = matrix[5, 4] = cost;
        var problem = CreateMatrixProblem(matrix);

        var final = Climb(
            HillClimber.For(problem, new InversionNeighborhood(), direction: direction, batchSize: 5), problem,
            new Permutation(Enumerable.Range(0, cities)));

        final.ObjectiveVector[0].ShouldBeLessThan(1000 * cities);
        final.ObjectiveVector.ShouldBe(Evaluate(problem, final.Candidate));
        new InversionNeighborhood()
            .ListMoves(final.Candidate)
            .ShouldAllBe(move => Evaluate(problem, move.Apply(final.Candidate))[0] >= final.ObjectiveVector[0]);
    }

    // Data of a user can change. The scores must follow the quality of the current tour, also when they were symmetric before.
    [Fact]
    public void DistancesThatChange_AreReadAnew()
    {
        var data = new ChangingDistances();
        var problem = new TravelingSalesmanProblem(data);
        var tour = new Permutation(0, 1, 2, 3);
        var move = new InversionMove(1, 2);

        problem.ScoreMoves(tour, Evaluate(problem, tour), [move]).ShouldBe([Evaluate(problem, move.Apply(tour))]);
        data.DistanceFrom2To1 = 8;
        problem.ScoreMoves(tour, Evaluate(problem, tour), [move]).ShouldBe([Evaluate(problem, move.Apply(tour))]);
    }

    // The base calls every tour equally long, so its scores would end the climb at the start.
    [Fact]
    public void AProblemWithAnotherObjective_IsClimbedWithoutTheInheritedScores()
    {
        var problem = new LateCityProblem();
        MoveScores.Of<Permutation, SwapMove>(problem).ShouldBeNull();

        Climb(HillClimber.For(problem, new SwapNeighborhood()), problem, new Permutation(3, 0, 1, 2)).ObjectiveVector[0].ShouldBe(0);
    }

    private static IEnumerable<TranslocationMove> AllTranslocations(int cities)
    {
        for (var start = 0; start < cities; start++)
        {
            for (var end = start; end < cities; end++)
            {
                for (var destination = 0; destination < cities - (end - start); destination++)
                {
                    yield return new TranslocationMove(start, end, destination);
                    yield return new TranslocationMove(start, end, destination, Inverted: true);
                }
            }
        }
    }

    private static EvaluatedCandidate<Permutation> Climb(
        HillClimber<Permutation> climber, TravelingSalesmanProblem problem, Permutation start)
    {
        return climber.RunToCompletion(
            problem, RandomNumberGenerator.Create(1), SingleSolutionState.From(start, Evaluate(problem, start)),
            TestContext.Current.CancellationToken).EvaluatedCandidate;
    }

    private static ObjectiveVector Evaluate(TravelingSalesmanProblem problem, Permutation tour)
    {
        return problem.Evaluate(tour, RandomNumberGenerator.NoRandom, TestContext.Current.CancellationToken);
    }

    private static void ShouldNotContradict<TMove>(TravelingSalesmanProblem problem, Permutation tour, IEnumerable<TMove> allMoves)
        where TMove : IMove<Permutation>
    {
        var length = Evaluate(problem, tour);
        var moves = allMoves.ToArray();
        var scorer = MoveScores.Of<Permutation, TMove>(problem).ShouldNotBeNull();
        var together = scorer.ScoreMoves(tour, length, moves);
        for (var i = 0; i < moves.Length; i++)
        {
            var evaluated = Evaluate(problem, moves[i].Apply(tour));
            MoveScores.ThrowIfContradicted(problem, moves[i], length, together[i], evaluated);
            MoveScores.ThrowIfContradicted(problem, moves[i], length, scorer.ScoreMoves(tour, length, [moves[i]])[0], evaluated);
        }
    }

    // Scoring one move and scoring all moves together take different paths for asymmetric distances.
    private static void ShouldScoreLikeTheFullEvaluation<TMove>(Distances distances, int cities, IEnumerable<TMove> allMoves)
        where TMove : IMove<Permutation>
    {
        var random = RandomNumberGenerator.Create(42);
        var problem = CreateProblem(distances, cities, random.Fork("distances"));
        var tour = random.Fork("tour").NextPermutation(cities);
        var length = problem.Evaluate(tour, RandomNumberGenerator.NoRandom, TestContext.Current.CancellationToken);
        var moves = allMoves.ToArray();
        var scores = MoveScores.Of<Permutation, TMove>(problem).ShouldNotBeNull();
        var expected = moves.Select(move => problem.Evaluate(
            move.Apply(tour), RandomNumberGenerator.NoRandom, TestContext.Current.CancellationToken))
            .ToArray();

        var together = scores.ScoreMoves(tour, length, moves);
        var oneByOne = moves.Select(move => scores.ScoreMoves(tour, length, [move]).ShouldHaveSingleItem()).ToArray();

        for (var i = 0; i < moves.Length; i++)
        {
            together[i].ShouldBe(expected[i], moves[i].ToString());
            oneByOne[i].ShouldBe(expected[i], moves[i].ToString());
        }
    }

    private static TravelingSalesmanProblem CreateProblem(Distances distances, int cities, IRandomNumberGenerator random)
    {
        if (distances == Distances.Coordinates)
        {
            var coordinates = Enumerable.Range(0, cities).Select(_ => ((double)random.NextInt(100), (double)random.NextInt(100))).ToArray();
            return new TravelingSalesmanProblem(new TravelingSalesmanCoordinatesData(coordinates, DistanceMeasure.Manhattan));
        }

        return CreateMatrixProblem(CreateMatrix(cities, random, isSymmetric: distances == Distances.SymmetricMatrix));
    }

    private static TravelingSalesmanProblem CreateMatrixProblem(double[,] matrix)
    {
        return new(new TravelingSalesmanDistanceMatrixProblemData(new RealMatrix(matrix)));
    }

    // A tour never uses the diagonal, except as the only connection of a single city, so a value there must not matter.
    private static double[,] CreateMatrix(int cities, IRandomNumberGenerator random, bool isSymmetric)
    {
        var matrix = new double[cities, cities];
        for (var from = 0; from < cities; from++)
        {
            for (var to = 0; to < cities; to++)
                matrix[from, to] = isSymmetric && to < from ? matrix[to, from] : 1 + random.NextInt(1000);
        }

        return matrix;
    }

    private sealed class ChangingDistances : ITravelingSalesmanProblemData
    {
        public double DistanceFrom2To1 { get; set; } = 1;

        public int NumberOfCities => 4;

        public double GetDistance(int fromCity, int toCity) => (fromCity, toCity) == (2, 1) ? DistanceFrom2To1 : 1;
    }

    // Wants city 3 at the end and ignores the distances.
    private sealed class LateCityProblem()
        : TravelingSalesmanProblem(new TravelingSalesmanDistanceMatrixProblemData(new RealMatrix(new double[4, 4])))
    {
        public override ObjectiveVector Evaluate(
            Permutation solution, IRandomNumberGenerator random, CancellationToken cancellationToken = default)
        {
            return solution[3] == 3 ? 0 : 10;
        }
    }
}
