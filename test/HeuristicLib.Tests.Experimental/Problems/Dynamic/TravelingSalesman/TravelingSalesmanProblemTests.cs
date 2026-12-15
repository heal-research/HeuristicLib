using HEAL.HeuristicLib.Encodings.Permutations;
using HEAL.HeuristicLib.Operators.Evaluators;
using HEAL.HeuristicLib.Problems.Dynamic;
using HEAL.HeuristicLib.Problems.TravelingSalesman;
using HEAL.HeuristicLib.Random;
using HEAL.HeuristicLib.SearchSpaces;
using HEAL.HeuristicLib.Tests.TestSupport.Random;

namespace HEAL.HeuristicLib.Tests.Problems.Dynamic.TravelingSalesman;

public class TravelingSalesmanProblemTests
{
    private static readonly double[,] D = { { 0, 1, 2, 3 }, { 1, 0, 4, 5 }, { 2, 4, 0, 6 }, { 3, 5, 6, 0 } };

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
        var cost = p.Evaluate([tour], TestRandoms.NoRandom)[0][0];
        // Full cycle: 0->1->2->3->0 = 1 + 4 + 6 + 3 = 14
        cost.ShouldBe(14.0, 1e-10);
        p.UpdateOnce();
        var cost1 = p.Evaluate([tour], TestRandoms.NoRandom)[0][0];
        cost1.ShouldBe(14.0, 1e-10);
    }

    [Fact]
    public void Evaluate_SkipsInactiveCities_ReconnectsTour()
    {
        var data = new TravelingSalesmanDistanceMatrixProblemData(D);
        var env = RandomNumberGenerator.Create(0); // irrelevant for evaluation
        var p = new ActivatedTravelingSalesmanProblem(data, env, [true, false, true, true], 0.0);
        Permutation tour = [0, 1, 2, 3];
        var cost = p.Evaluate([tour], TestRandoms.NoRandom)[0][0];
        // 0->2 (2) + 2->3 (6) + 3->0 (3) = 11
        cost.ShouldBe(11.0, 1e-10);
        p.UpdateOnce();
        var cost1 = p.Evaluate([tour], env)[0][0];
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
        double[,] distances =
        {
            { 0, 1, 5, 1 },
            { 1, 0, 1, 5 },
            { 5, 1, 0, 1 },
            { 1, 5, 1, 0 }
        };
        var data = new TravelingSalesmanDistanceMatrixProblemData(distances);
        var solver = new HeldKarpTravelingSalesmanExactSolver();

        var solution = solver.Solve(data, [0, 1, 2, 3], TestContext.Current.CancellationToken);

        solution.Quality.ShouldBe(4.0, 1e-10);
        solution.Tour.Count.ShouldBe(4);
        CanonicalizeCycle(solution.Tour).ShouldBe(CanonicalizeCycle([0, 1, 2, 3]));
    }

    [Fact]
    public void ExactSolverExtension_SolvesActiveSubproblemInOriginalCityIds()
    {
        double[,] distances =
        {
            { 0, 1, 9, 5 },
            { 1, 0, 9, 2 },
            { 9, 9, 0, 9 },
            { 5, 2, 9, 0 }
        };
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
        double[,] distances =
        {
            { 0, 1, 9, 1 },
            { 1, 0, 9, 1 },
            { 9, 9, 0, 9 },
            { 1, 1, 9, 0 }
        };
        var data = new TravelingSalesmanDistanceMatrixProblemData(distances);
        var env = RandomNumberGenerator.Create(0);
        var problem = new ActivatedTravelingSalesmanProblem(data, env, [true, true, true, false], 1.0);
        var evaluator = new ProblemEvaluator<Permutation>().ScaledToDynamicBestKnown(
            new ActivatedTravelingSalesmanExactBestKnownProvider(new HeldKarpTravelingSalesmanExactSolver()));
        var executor = ResolutionScope.Create().Resolve<Permutation, PermutationSearchSpace, ActivatedTravelingSalesmanProblem>(evaluator, problem);

        var before = executor.Evaluate([[0, 1, 2, 3]], TestRandoms.NoRandom)[0];
        problem.UpdateOnce();
        var after = executor.Evaluate([[0, 1, 2, 3]], TestRandoms.NoRandom)[0];

        before.ShouldBe(new ObjectiveVector(0.0));
        after.ShouldBe(new ObjectiveVector(0.0));
    }

    [Fact]
    public void DynamicRelativeQualityEvaluator_RejectsDifferentProblemInstance()
    {
        var data = new TravelingSalesmanDistanceMatrixProblemData(D);
        var problem = new ActivatedTravelingSalesmanProblem(data, RandomNumberGenerator.Create(0), [true, true, true, true], 0.0);
        var otherProblem = new ActivatedTravelingSalesmanProblem(data, RandomNumberGenerator.Create(0), [true, true, true, true], 0.0);
        var evaluator = new TypedTspDirectEvaluator().ScaledToDynamicBestKnown(new CountingBestKnownProvider<Permutation, PermutationSearchSpace, ActivatedTravelingSalesmanProblem>(_ => new ObjectiveVector(1.0)));
        var instance = ResolutionScope.Create().For<Permutation, PermutationSearchSpace, ActivatedTravelingSalesmanProblem>(problem).Resolve(evaluator);

        var otherInstance = ResolutionScope.Create().For<Permutation, PermutationSearchSpace, ActivatedTravelingSalesmanProblem>(otherProblem).Resolve(evaluator);
        otherInstance.ShouldNotBeSameAs(instance);
        otherInstance.Evaluate([[0, 1, 2, 3]], TestRandoms.NoRandom)
            .ShouldBe(instance.Evaluate([[0, 1, 2, 3]], TestRandoms.NoRandom));
    }

    [Fact]
    public void DynamicRelativeQualityEvaluator_RefreshesBestKnownOnNextEvaluationAfterEpochChange()
    {
        var data = new TravelingSalesmanDistanceMatrixProblemData(D);
        var problem = new ActivatedTravelingSalesmanProblem(data, RandomNumberGenerator.Create(0), [true, true, true, true], 0.0);
        var provider = new CountingBestKnownProvider<Permutation, PermutationSearchSpace, ActivatedTravelingSalesmanProblem>(
            _ => new ObjectiveVector(1.0));
        var evaluator = new TypedTspDirectEvaluator().ScaledToDynamicBestKnown(provider);
        var instance = ResolutionScope.Create().For<Permutation, PermutationSearchSpace, ActivatedTravelingSalesmanProblem>(problem).Resolve(evaluator);

        provider.CallCount.ShouldBe(0);
        _ = instance.Evaluate([[0, 1, 2, 3]], TestRandoms.NoRandom);
        provider.CallCount.ShouldBe(1);
        problem.UpdateOnce();
        provider.CallCount.ShouldBe(1);
        _ = instance.Evaluate([[0, 1, 2, 3]], TestRandoms.NoRandom);
        provider.CallCount.ShouldBe(2);
    }

    [Fact]
    public void Evaluate_NoActiveCities_ReturnsZero()
    {
        var data = new TravelingSalesmanDistanceMatrixProblemData(D);
        var env = RandomNumberGenerator.Create(0); // irrelevant for evaluation
        var p = new ActivatedTravelingSalesmanProblem(data, env, [false, false, false, false], 0.0);
        Permutation tour = [0, 1, 2, 3];

        var cost = p.Evaluate([tour], TestRandoms.NoRandom)[0][0];
        cost.ShouldBe(0.0, 1e-10);
        p.UpdateOnce();
        var cost1 = p.Evaluate([tour], TestRandoms.NoRandom)[0][0];
        cost1.ShouldBe(0.0, 1e-10);
    }

    [Fact]
    public void Evaluate_OneActiveCity_ReturnsZero()
    {
        var data = new TravelingSalesmanDistanceMatrixProblemData(D);
        var env = RandomNumberGenerator.Create(0); // irrelevant for evaluation
        var p = new ActivatedTravelingSalesmanProblem(data, env, [false, true, false, false], 0.0);

        Permutation tour = [0, 1, 2, 3];

        var cost = p.Evaluate([tour], TestRandoms.NoRandom)[0][0];
        cost.ShouldBe(0.0, 1e-10);
        p.UpdateOnce();
        var cost1 = p.Evaluate([tour], TestRandoms.NoRandom)[0][0];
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
        var cost = p.Evaluate([tour], TestRandoms.NoRandom)[0][0];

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
        var cachedEval = ResolutionScope.Create().Resolve<Permutation, PermutationSearchSpace, ActivatedTravelingSalesmanProblem>(new ProblemEvaluator<Permutation>().CachedPerEpoch(), p);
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

    private sealed record TypedTspDirectEvaluator
        : StatelessEvaluator<Permutation, PermutationSearchSpace, ActivatedTravelingSalesmanProblem>
    {
        public override IReadOnlyList<ObjectiveVector> Evaluate(
            IReadOnlyList<Permutation> candidates,
            IRandomNumberGenerator random,
            PermutationSearchSpace searchSpace,
            ActivatedTravelingSalesmanProblem problem) =>
            problem.Evaluate(candidates, random);
    }

    private sealed class CountingBestKnownProvider<TCandidate, TSearchSpace, TProblem>(
        Func<TProblem, ObjectiveVector> getBestKnown)
        : IBestKnownObjectiveProvider<TCandidate, TSearchSpace, TProblem>
        where TSearchSpace : class, ISearchSpace<TCandidate>
        where TProblem : DynamicProblem<TProblem, TCandidate, TSearchSpace>
    {
        public int CallCount { get; private set; }

        public ObjectiveVector GetBestKnown(TProblem problem)
        {
            CallCount++;
            return getBestKnown(problem);
        }
    }
}
