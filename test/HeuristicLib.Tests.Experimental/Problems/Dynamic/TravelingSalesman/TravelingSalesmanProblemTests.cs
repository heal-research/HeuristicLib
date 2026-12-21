using HEAL.HeuristicLib.Encodings.Permutations;
using HEAL.HeuristicLib.Numerics;
using HEAL.HeuristicLib.Problems.Dynamic;
using HEAL.HeuristicLib.Problems.TravelingSalesman;
using HEAL.HeuristicLib.Tests.TestSupport.Random;

namespace HEAL.HeuristicLib.Tests.Problems.Dynamic.TravelingSalesman;

public class TravelingSalesmanProblemTests
{
    private static readonly RealMatrix D = new(new double[,] { { 0, 1, 2, 3 }, { 1, 0, 4, 5 }, { 2, 4, 0, 6 }, { 3, 5, 6, 0 } });

    [Fact]
    public void ActiveCitySnapshots_CannotChangeOutsideAnEpochUpdate()
    {
        var data = new TravelingSalesmanDistanceMatrixProblemData(D);
        bool[] initial = [true, false, true, false];
        using var problem = new ActivatedTravelingSalesmanProblem(data, RandomNumberGenerator.Create(0), initial, 1);
        var before = problem.CurrentState;
        initial[0] = false;

        CheckSnapshot(before);
        problem.ActiveCities.ShouldBe([0, 2]);
        problem.UpdateOnce();

        CheckSnapshot(problem.CurrentState);
        problem.ActiveCities.ShouldBe([1, 3]);
        before.ShouldBe([true, false, true, false]);
        using var generated = new ActivatedTravelingSalesmanProblem(data, RandomNumberGenerator.Create(0), 1.0);
        CheckSnapshot(generated.CurrentState);

        static void CheckSnapshot(IReadOnlyList<bool> snapshot)
        {
            if (snapshot is IList<bool> list)
                Should.Throw<NotSupportedException>(() => list[0] = !list[0]);
        }
    }

    [Fact]
    public void Update_SwitchProbZero_StateUnchanged()
    {
        var data = new TravelingSalesmanDistanceMatrixProblemData(D);
        var env = RandomNumberGenerator.Create(0);
        var p = new ActivatedTravelingSalesmanProblem(data, env, [true, false, true, false], 0.0);

        var before = p.CurrentState.ToArray();
        p.UpdateOnce();
        p.CurrentState.ShouldBe(before);
    }

    [Fact]
    public void Evaluate_AllActive_EqualsFullCycleCost()
    {
        var data = new TravelingSalesmanDistanceMatrixProblemData(D);
        var env = RandomNumberGenerator.Create(0); // irrelevant for evaluation
        var p = new ActivatedTravelingSalesmanProblem(data, env, 1.0, 0.0);
        p.CurrentState.ShouldBe([true, true, true, true]);
        Permutation tour = [0, 1, 2, 3];
        var cost = p.Evaluate([tour], TestRandoms.NoRandom, TestContext.Current.CancellationToken)[0][0];
        // Full cycle: 0->1->2->3->0 = 1 + 4 + 6 + 3 = 14
        cost.ShouldBe(14.0, 1e-10);
        p.UpdateOnce();
        var cost1 = p.Evaluate([tour], TestRandoms.NoRandom, TestContext.Current.CancellationToken)[0][0];
        cost1.ShouldBe(14.0, 1e-10);
    }

    [Fact]
    public void Evaluate_SkipsInactiveCities_ReconnectsTour()
    {
        var data = new TravelingSalesmanDistanceMatrixProblemData(D);
        var env = RandomNumberGenerator.Create(0); // irrelevant for evaluation
        var p = new ActivatedTravelingSalesmanProblem(data, env, [true, false, true, true], 0.0);
        Permutation tour = [0, 1, 2, 3];
        var cost = p.Evaluate([tour], TestRandoms.NoRandom, TestContext.Current.CancellationToken)[0][0];
        // 0->2 (2) + 2->3 (6) + 3->0 (3) = 11
        cost.ShouldBe(11.0, 1e-10);
        p.UpdateOnce();
        var cost1 = p.Evaluate([tour], env, TestContext.Current.CancellationToken)[0][0];
        cost1.ShouldBe(11.0, 1e-10);
    }

    [Fact]
    public void ActiveCities_ExposesCurrentActiveCityIds()
    {
        var data = new TravelingSalesmanDistanceMatrixProblemData(D);
        var env = RandomNumberGenerator.Create(0);
        var p = new ActivatedTravelingSalesmanProblem(data, env, [true, false, true, true], 0.0);

        p.ActiveCities.ShouldBe([0, 2, 3]);
    }

    [Fact]
    public void CreateActiveSubproblemData_UsesCurrentActiveDistances()
    {
        var data = new TravelingSalesmanDistanceMatrixProblemData(D);
        var env = RandomNumberGenerator.Create(0);
        var p = new ActivatedTravelingSalesmanProblem(data, env, [true, false, true, true], 0.0);
        var subproblem = p.CreateActiveSubproblemData();

        subproblem.NumberOfCities.ShouldBe(3);
        subproblem.GetDistance(0, 1).ShouldBe(2.0);
        subproblem.GetDistance(1, 2).ShouldBe(6.0);
        subproblem.GetDistance(2, 0).ShouldBe(3.0);
    }

    [Fact]
    public void HeldKarpExactSolver_FindsBestTourForSmallInstance()
    {
        var distances = new RealMatrix(new double[,]
        {
            { 0, 1, 5, 1 },
            { 1, 0, 1, 5 },
            { 5, 1, 0, 1 },
            { 1, 5, 1, 0 }
        });
        var data = new TravelingSalesmanDistanceMatrixProblemData(distances);
        var solver = new HeldKarpTravelingSalesmanExactSolver();

        var solution = solver.Solve(data, [0, 1, 2, 3], TestContext.Current.CancellationToken);

        solution.Quality.ShouldBe(4.0, 1e-10);
        solution.Tour.Count.ShouldBe(4);
        CanonicalizeCycle(solution.Tour).ShouldBe(CanonicalizeCycle([0, 1, 2, 3]));
    }

    // Only the directed cycle 2 → 3 → 1 → 0 → 2 avoids every edge of length 9.
    [Fact]
    public void HeldKarpExactSolver_ReconstructsDirectedEdgesFromANonzeroStartingCity()
    {
        var distances = new RealMatrix(new double[,]
        {
            { 0, 9, 1, 9 },
            { 1, 0, 9, 9 },
            { 9, 9, 0, 1 },
            { 9, 1, 9, 0 }
        });
        var data = new TravelingSalesmanDistanceMatrixProblemData(distances);
        var solver = new HeldKarpTravelingSalesmanExactSolver();

        var solution = solver.Solve(data, [2, 0, 1, 3], TestContext.Current.CancellationToken);

        solution.Tour.ShouldBe([2, 3, 1, 0]);
        solution.Quality.ShouldBe(4);
    }

    // Subsets that omit the starting city are unreachable, so 16 cities need tables over 2^15 subsets, about 6 MiB.
    [Fact]
    public void HeldKarpExactSolver_StoresOnlySubsetsContainingTheStartingCity()
    {
        var data = new TravelingSalesmanDistanceMatrixProblemData(new RealMatrix(new double[16, 16]));
        var solver = new HeldKarpTravelingSalesmanExactSolver();
        IReadOnlyList<int> cities = [.. Enumerable.Range(0, 16)];

        var before = GC.GetAllocatedBytesForCurrentThread();
        solver.Solve(data, cities, TestContext.Current.CancellationToken);
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        allocated.ShouldBeLessThan((1L << 15) * 16 * 12 + (1 << 20));
    }

    // 2^n * n exceeds Array.MaxLength at 27, the int sign bit is set at 31, and the long shift wraps at 64.
    [Theory]
    [InlineData(27)]
    [InlineData(31)]
    [InlineData(64)]
    public void HeldKarpExactSolver_RejectsUnsupportedCityCountsEvenWithRaisedLimit(int cityCount)
    {
        var data = new TravelingSalesmanDistanceMatrixProblemData(new RealMatrix(new double[cityCount, cityCount]));
        var solver = new HeldKarpTravelingSalesmanExactSolver(cityCount);
        IReadOnlyList<int> cities = [.. Enumerable.Range(0, cityCount)];

        var exception = Should.Throw<ArgumentOutOfRangeException>(
            () => solver.Solve(data, cities, TestContext.Current.CancellationToken));

        exception.ParamName.ShouldBe("cities");
    }

    [Fact]
    public void HeldKarpExactSolver_ObservesCancellationBeforeAllocatingTables()
    {
        var data = new TravelingSalesmanDistanceMatrixProblemData(new RealMatrix(new double[18, 18]));
        var solver = new HeldKarpTravelingSalesmanExactSolver();
        IReadOnlyList<int> cities = [.. Enumerable.Range(0, 18)];
        var canceled = new CancellationToken(canceled: true);

        var before = GC.GetAllocatedBytesForCurrentThread();
        Should.Throw<OperationCanceledException>(() => solver.Solve(data, cities, canceled));
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        // The tables for 18 cities take 2^17 * 18 * 12 bytes, about 27 MiB.
        allocated.ShouldBeLessThan(1 << 20);
    }

    [Fact]
    public void ExactSolverExtension_SolvesActiveSubproblemInOriginalCityIds()
    {
        var distances = new RealMatrix(new double[,]
        {
            { 0, 1, 9, 5 },
            { 1, 0, 9, 2 },
            { 9, 9, 0, 9 },
            { 5, 2, 9, 0 }
        });
        var data = new TravelingSalesmanDistanceMatrixProblemData(distances);
        var env = RandomNumberGenerator.Create(0);
        var problem = new ActivatedTravelingSalesmanProblem(data, env, [true, true, false, true], 0.0);
        var solver = new HeldKarpTravelingSalesmanExactSolver();

        var solution = solver.Solve(problem, TestContext.Current.CancellationToken);

        solution.Quality.ShouldBe(8.0, 1e-10);
        CanonicalizeCycle(solution.Tour).ShouldBe(CanonicalizeCycle([0, 1, 3]));
    }

    [Fact]
    public void DynamicRelativeQualityEvaluator_RefreshesBestKnownAfterEpochAdvance()
    {
        var distances = new RealMatrix(new double[,]
        {
            { 0, 1, 9, 1 },
            { 1, 0, 9, 1 },
            { 9, 9, 0, 9 },
            { 1, 1, 9, 0 }
        });
        var data = new TravelingSalesmanDistanceMatrixProblemData(distances);
        var env = RandomNumberGenerator.Create(0);
        var problem = new ActivatedTravelingSalesmanProblem(data, env, [true, true, true, false], 1.0);
        var evaluator = new ProblemEvaluator<Permutation>().ScaledToDynamicBestKnown(
            new ActivatedTravelingSalesmanExactBestKnownProvider(new HeldKarpTravelingSalesmanExactSolver()));
        var executor = ResolutionScope.Create(TestContext.Current.CancellationToken).Resolve<Permutation, PermutationSearchSpace, ActivatedTravelingSalesmanProblem>(evaluator, problem);

        var before = executor.Evaluate([[0, 1, 2, 3]], TestRandoms.NoRandom)[0];
        problem.UpdateOnce();
        var after = executor.Evaluate([[0, 1, 2, 3]], TestRandoms.NoRandom)[0];

        before.ShouldBe(new ObjectiveVector(0.0));
        after.ShouldBe(new ObjectiveVector(0.0));
    }

    [Fact]
    public void Evaluate_NoActiveCities_ReturnsZero()
    {
        var data = new TravelingSalesmanDistanceMatrixProblemData(D);
        var env = RandomNumberGenerator.Create(0); // irrelevant for evaluation
        var p = new ActivatedTravelingSalesmanProblem(data, env, [false, false, false, false], 0.0);
        Permutation tour = [0, 1, 2, 3];

        var cost = p.Evaluate([tour], TestRandoms.NoRandom, TestContext.Current.CancellationToken)[0][0];
        cost.ShouldBe(0.0, 1e-10);
        p.UpdateOnce();
        var cost1 = p.Evaluate([tour], TestRandoms.NoRandom, TestContext.Current.CancellationToken)[0][0];
        cost1.ShouldBe(0.0, 1e-10);
    }

    [Fact]
    public void Evaluate_OneActiveCity_ReturnsZero()
    {
        var data = new TravelingSalesmanDistanceMatrixProblemData(D);
        var env = RandomNumberGenerator.Create(0); // irrelevant for evaluation
        var p = new ActivatedTravelingSalesmanProblem(data, env, [false, true, false, false], 0.0);

        Permutation tour = [0, 1, 2, 3];

        var cost = p.Evaluate([tour], TestRandoms.NoRandom, TestContext.Current.CancellationToken)[0][0];
        cost.ShouldBe(0.0, 1e-10);
        p.UpdateOnce();
        var cost1 = p.Evaluate([tour], TestRandoms.NoRandom, TestContext.Current.CancellationToken)[0][0];
        cost1.ShouldBe(0.0, 1e-10);
    }

    [Fact]
    public void Update_SwitchProbOne_FlipsAllBits()
    {
        var data = new TravelingSalesmanDistanceMatrixProblemData(D);
        var env = RandomNumberGenerator.Create(0); // irrelevant for evaluation
        var p = new ActivatedTravelingSalesmanProblem(data, env, [true, false, true, false], 1.0);
        p.UpdateOnce();
        p.CurrentState.ShouldBe([false, true, false, true]);
    }

    [Fact]
    public void Evaluate_TwoActiveCities_IsTwoWayEdgeSum()
    {
        var data = new TravelingSalesmanDistanceMatrixProblemData(D);
        var env = RandomNumberGenerator.Create(0);
        var p = new ActivatedTravelingSalesmanProblem(data, env, [true, false, false, true], 0.0);

        Permutation tour = [0, 1, 2, 3];
        var cost = p.Evaluate([tour], TestRandoms.NoRandom, TestContext.Current.CancellationToken)[0][0];

        // filtered tour: [0,3] => 0->3 (3) + 3->0 (3) = 6
        cost.ShouldBe(6.0, 1e-10);
    }

    [Fact]
    public void CachedPerEpoch_ReevaluatesAfterTheEpochChanges()
    {
        var data = new TravelingSalesmanDistanceMatrixProblemData(D);
        var env = RandomNumberGenerator.Create(0);
        var schedule = new EvaluationCountSchedule(200);
        var p = new ActivatedTravelingSalesmanProblem(data, env, [true, false, false, true], 1.0, epochSchedule: schedule);
        Permutation tour = [0, 1, 2, 3];
        var cachedEval = ResolutionScope.Create(TestContext.Current.CancellationToken).Resolve<Permutation, PermutationSearchSpace, ActivatedTravelingSalesmanProblem>(new ProblemEvaluator<Permutation>().CachedPerEpoch(), p);
        p.CurrentEpoch.ShouldBe(0);

        // active [0,3] => 0->3 (3) + 3->0 (3) = 6
        var r1 = cachedEval.Evaluate([tour], TestRandoms.NoRandom)[0];
        var r2 = cachedEval.Evaluate([tour], TestRandoms.NoRandom)[0];
        r1[0].ShouldBe(6.0, 1e-10);
        r2.ToArray().ShouldBe(r1.ToArray());
        // The second call is a cache hit, so the problem counted only one evaluation.
        schedule.EvaluationsInEpoch.ShouldBe(1);

        // A switch probability of 1 swaps every active city with an inactive one.
        p.UpdateOnce();
        p.CurrentEpoch.ShouldBe(1);
        p.CurrentState.ShouldBe([false, true, true, false]);

        // active [1,2] => 1->2 (4) + 2->1 (4) = 8, not the cached 6 of epoch 0
        var r3 = cachedEval.Evaluate([tour], TestRandoms.NoRandom)[0];

        r3[0].ShouldBe(8.0, 1e-10);
    }

    private static int[] CanonicalizeCycle(IReadOnlyList<int> tour)
    {
        if (tour.Count == 0)
        {
            return [];
        }

        var forward = RotateSmallestCityToFront(tour);
        var reverse = RotateSmallestCityToFront(tour.Reverse().ToArray());

        return CompareLexicographically(forward, reverse) <= 0 ? forward : reverse;
    }

    private static int[] RotateSmallestCityToFront(IReadOnlyList<int> tour)
    {
        var start = 0;
        for (var i = 1; i < tour.Count; i++)
        {
            if (tour[i] < tour[start])
            {
                start = i;
            }
        }

        var rotated = new int[tour.Count];
        for (var i = 0; i < tour.Count; i++)
        {
            rotated[i] = tour[(start + i) % tour.Count];
        }

        return rotated;
    }

    private static int CompareLexicographically(IReadOnlyList<int> left, IReadOnlyList<int> right)
    {
        for (var i = 0; i < left.Count; i++)
        {
            var comparison = left[i].CompareTo(right[i]);
            if (comparison != 0)
            {
                return comparison;
            }
        }

        return 0;
    }
}
