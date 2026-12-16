using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Numerics;
using HEAL.HeuristicLib.Operators.Evaluators;
using HEAL.HeuristicLib.Operators.Interceptors;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.Problems.TestFunctions;

namespace HEAL.HeuristicLib.Tests.Algorithms.Evolutionary;

public class CMAEvolutionStrategyTests
{
    private const int Dimension = 8;

    // The ellipsoids scale their variables from 1 to 1000, so their Hessian has a condition number of a million. The
    // rotated one makes every variable depend on every other. Rosenbrock's valley is curved, and Rastrigin has millions
    // of local optima, which need a larger population.
    private static readonly Dictionary<string, (ITestFunction Function, int? PopulationSize)> Functions = new()
    {
        ["Sphere"] = (new SphereFunction(Dimension), null),
        ["Shifted sphere"] = (new ShiftedTestFunction(2.5, new SphereFunction(Dimension)), null),
        ["Ill-conditioned ellipsoid"] = (Ellipsoid(), null),
        ["Rotated ill-conditioned ellipsoid"] = (new RotatedTestFunction(Reflection(), Ellipsoid()), null),
        ["Rosenbrock in two dimensions"] = (new RosenbrockFunction(2), null),
        ["Rastrigin"] = (new RastriginFunction(Dimension), 1000)
    };

    public static TheoryData<string> FunctionNames => [.. Functions.Keys];

    [Theory]
    [MemberData(nameof(FunctionNames))]
    public void Run_FindsTheMinimumOfATestFunction(string name)
    {
        var (function, populationSize) = Functions[name];

        for (var seed = 0; seed < 5; seed++)
            Best(Run(new CMAEvolutionStrategy { PopulationSize = populationSize }, new TestFunctionProblem(function), seed)).ObjectiveVector[0].ShouldBeLessThan(1e-12, $"seed {seed}");
    }

    // From this start, the run follows the whole valley instead of falling into the local optimum near x[0] = -1.
    [Fact]
    public void Run_FollowsTheCurvedValleyOfRosenbrock()
    {
        var algorithm = new CMAEvolutionStrategy { Creator = new NormalDistributedCreator(0.0, 0.0), InitialStepSizes = 0.1 };

        for (var seed = 0; seed < 5; seed++)
            Best(Run(algorithm, new TestFunctionProblem(new RosenbrockFunction(Dimension)), seed)).Candidate.ShouldAllBe(value => Math.Abs(value - 1) < 1e-6);
    }

    // The sphere's unconstrained optimum at 3 lies outside, on and inside the upper bound of the three variables.
    [Fact]
    public void Run_FindsAnOptimumOnTheBounds()
    {
        var problem = Problem(static x => x.Sum(value => (value - 3) * (value - 3)), new(3, new RealVector(-1, -1, -1), new RealVector(1, 3, 5)));

        for (var seed = 0; seed < 5; seed++)
        {
            var best = Best(Run(new CMAEvolutionStrategy(), problem, seed)).Candidate;
            best.ShouldBe([1.0, 3.0, 3.0], 1e-6, $"seed {seed}");
        }
    }

    [Fact]
    public void Run_EvaluatesOnlyCandidatesWithinTheBounds()
    {
        var space = new BoundedRealVectorSearchSpace(3, new RealVector(-1, 0, 2), new RealVector(1, double.PositiveInfinity, 2));
        var algorithm = new CMAEvolutionStrategy { Creator = new NormalDistributedCreator(0.5, 0.0), InitialStepSizes = new RealVector(50, 1, 1), MaximumGenerations = 50 };

        foreach (var state in Stream(algorithm, Problem(static x => x.Sum(), space)))
            state.Population.Candidates.ShouldAllBe(candidate => space.Contains(candidate));
    }

    // The unit of a variable changes nothing, because its initial step size follows from its bounds.
    [Fact]
    public void Run_WithVariablesOfDifferentMagnitude_VisitsTheSameCandidatesInOtherUnits()
    {
        double[] units = [1, 1024, 1.0 / 1048576];
        var scaled = new BoundedRealVectorSearchSpace(3, new RealVector(units.Select(unit => -5 * unit)), new RealVector(units.Select(unit => 5 * unit)));

        var expected = Run(new CMAEvolutionStrategy(), Problem(Tilted, new(3, -5, 5)));
        var actual = Run(new CMAEvolutionStrategy(), Problem(x => Tilted(new RealVector(x.Select((value, i) => value / units[i]))), scaled));

        actual.Distribution.Generation.ShouldBe(expected.Distribution.Generation);
        actual.Population.EvaluatedCandidates.Select(candidate => candidate.ObjectiveVector).ShouldBe(expected.Population.EvaluatedCandidates.Select(candidate => candidate.ObjectiveVector));
    }

    // Only the ranking counts, so maximizing the negated function and a monotone transformation change nothing.
    [Fact]
    public void Run_DependsOnlyOnTheRanking()
    {
        var space = new BoundedRealVectorSearchSpace(3, -5, 5);
        var algorithm = new CMAEvolutionStrategy { MaximumGenerations = 40 };

        var minimized = Run(algorithm, Problem(Tilted, space));
        var maximized = Run(algorithm, FuncProblem.Create(static (RealVector x) => -Tilted(x), space, SingleObjective.Maximize));
        var transformed = Run(algorithm, Problem(static x => Math.Sqrt(Tilted(x)), space));

        maximized.Distribution.ShouldBe(minimized.Distribution);
        transformed.Distribution.ShouldBe(minimized.Distribution);
    }

    [Fact]
    public void FirstGeneration_IsSampledAroundTheCreatedCandidateWithTheInitialStepSizes()
    {
        var algorithm = new CMAEvolutionStrategy { Creator = new NormalDistributedCreator(new RealVector(1, -2), 0.0), InitialStepSizes = new RealVector(0.5, -0.01), PopulationSize = 10000, MaximumGenerations = 1 };

        var candidates = Run(algorithm, Problem(static x => x[0], new(2, -10, 10))).Population.Candidates;

        // Four standard errors of 10,000 draws: 4% of a standard deviation for the mean and 2.8% for the deviation.
        foreach (var (variable, mean, deviation) in ((int, double, double)[])[(0, 1, 0.5), (1, -2, 0.01)])
        {
            var values = candidates.Select(candidate => candidate[variable]).ToArray();
            values.Average().ShouldBe(mean, 0.04 * deviation);
            Math.Sqrt(values.Average(value => Math.Pow(value - mean, 2))).ShouldBe(deviation, 0.03 * deviation);
        }
    }

    [Fact]
    public void InitialStepSizes_DefaultToAShareOfTheDistanceBetweenTheBounds()
    {
        var space = new BoundedRealVectorSearchSpace(4, new RealVector(0, -50, 7, double.MinValue), new RealVector(1, 50, 7, double.MaxValue));

        var scales = Run(new CMAEvolutionStrategy { Creator = new NormalDistributedCreator(1.0, 0.0), MaximumGenerations = 1 }, Problem(static x => x[0], space)).Distribution.Scales;

        scales[0].ShouldBe(0.3, 1e-15);
        scales[1].ShouldBe(30, 1e-13);
        scales[2].ShouldBe(0);
        scales[3].ShouldBe(0.6 * double.MaxValue, 1e294);
    }

    [Fact]
    public void Run_WithAFixedVariable_OptimizesTheOthers()
    {
        var problem = Problem(static x => x.Sum(value => value * value), new(3, new RealVector(-5, 2, -5), new RealVector(5, 2, 5)));

        for (var seed = 0; seed < 5; seed++)
            Best(Run(new CMAEvolutionStrategy(), problem, seed)).Candidate.ShouldBe([0.0, 2.0, 0.0], 1e-5, $"seed {seed}");
    }

    // At 1e20, no ordinary step changes a number. That must not end the search in the other variable.
    [Theory]
    [InlineData(null)]
    [InlineData(1.0)]
    public void Run_WithALargeFixedVariable_StillOptimizesTheOther(double? stepSize)
    {
        var problem = Problem(static x => (x[0] - 1) * (x[0] - 1), new(2, new RealVector(-5, 1e20), new RealVector(5, 1e20)));
        var algorithm = new CMAEvolutionStrategy { InitialStepSizes = stepSize is null ? null : new RealVector(stepSize.Value) };

        for (var seed = 0; seed < 5; seed++)
            Best(Run(algorithm, problem, seed)).Candidate.ShouldBe([1.0, 1e20], 1e-6, $"seed {seed}");
    }

    [Fact]
    public void Run_WithOnlyFixedVariables_EndsAfterOneGeneration()
    {
        var states = Stream(new CMAEvolutionStrategy(), Problem(static x => x[0], new(2, 3, 3)));

        states.ShouldHaveSingleItem().StopReason.ShouldBe(CMAStopReason.Converged);
    }

    [Fact]
    public void InitialStepSizes_ThatAreNegative_ActAsTheirAbsoluteValues()
    {
        var problem = Problem(Tilted, new(3, -5, 5));
        var positive = new CMAEvolutionStrategy { InitialStepSizes = new RealVector(1, 2, 3), MaximumGenerations = 5 };

        Run(positive with { InitialStepSizes = new RealVector(-1, 2, -3) }, problem).Distribution.ShouldBe(Run(positive, problem).Distribution);
    }

    // One variable and two candidates are the smallest sizes.
    [Theory]
    [InlineData(1, null)]
    [InlineData(1, 2)]
    [InlineData(2, 2)]
    public void Run_WithTheSmallestSizes_StillConverges(int dimension, int? populationSize)
    {
        var algorithm = new CMAEvolutionStrategy { PopulationSize = populationSize, MaximumGenerations = null };

        for (var seed = 0; seed < 5; seed++)
            Best(Run(algorithm, new TestFunctionProblem(new SphereFunction(dimension)), seed)).ObjectiveVector[0].ShouldBeLessThan(1e-12, $"seed {seed}");
    }

    // Each problem ends a run for one reason, long before the generation limit. A slope without an end, and a step size
    // far too small for the distance, make the samples spread. At an optimum of 1e6, double precision ends before the
    // relative step size reaches 1e-12. A second variable that counts 1e-20 times as much needs a worse condition
    // number than the matrix may have.
    private static readonly Dictionary<string, (Func<RealVector, double> Function, double Minimum, double Maximum, CMAStopReason Reason)> Endings = new()
    {
        ["Optimum at zero"] = (static x => x.Sum(value => value * value), -5, 5, CMAStopReason.Converged),
        ["Unbounded slope"] = (static x => x[0], double.NegativeInfinity, double.PositiveInfinity, CMAStopReason.Diverged),
        ["Constant"] = (static _ => 1, -5, 5, CMAStopReason.EqualBest),
        ["Always NaN"] = (static _ => double.NaN, -5, 5, CMAStopReason.EqualBest),
        ["Always infinite"] = (static _ => double.PositiveInfinity, -5, 5, CMAStopReason.EqualBest),
        ["Optimum far from zero"] = (static x => x.Sum(value => Math.Abs(value - 1e6)), 1e6 - 5, 1e6 + 5, CMAStopReason.PrecisionExhausted),
        ["Nearly irrelevant variable"] = (static x => (x[0] * x[0]) + (1e-20 * x[1] * x[1]), -5, 5, CMAStopReason.IllConditioned)
    };

    public static TheoryData<string> EndingNames => [.. Endings.Keys];

    [Theory]
    [MemberData(nameof(EndingNames))]
    public void Run_EndsByItselfWithAReason(string name)
    {
        var (function, minimum, maximum, reason) = Endings[name];
        var algorithm = new CMAEvolutionStrategy { Creator = new NormalDistributedCreator(double.IsFinite(minimum) ? minimum + 4 : 0, 0.0), InitialStepSizes = 3.0, MaximumGenerations = 2000 };

        var states = Stream(algorithm, Problem(function, new(2, minimum, maximum)));

        states[^1].StopReason.ShouldBe(reason);
        states.SkipLast(1).ShouldAllBe(state => state.StopReason == null);
    }

    // Two variables and six candidates: 10 + 30 * 2 / 6 generations.
    [Fact]
    public void Run_OnAConstantFunction_EndsAfterTheDocumentedNumberOfGenerations()
    {
        var states = Stream(new CMAEvolutionStrategy(), Problem(static _ => 1, new(2, -5, 5)));

        states.Select(state => state.GenerationsWithEqualBest).ShouldBe(Enumerable.Range(1, 20));
    }

    // Half of the space has no quality, and the start lies in the other half.
    [Fact]
    public void Run_RanksNaNLast()
    {
        var algorithm = new CMAEvolutionStrategy { Creator = new NormalDistributedCreator(3.0, 0.0) };
        var space = new BoundedRealVectorSearchSpace(2, -5, 5);
        var minimized = Problem(static x => x[0] < 0 ? double.NaN : SquaredDistance(x), space);
        var maximized = FuncProblem.Create(static (RealVector x) => x[0] < 0 ? double.NaN : -SquaredDistance(x), space, SingleObjective.Maximize);

        for (var seed = 0; seed < 5; seed++)
        {
            Run(algorithm, minimized, seed).Population.Candidates.ShouldAllBe(candidate => SquaredDistance(candidate) < 1e-12);
            Run(algorithm, maximized, seed).Population.Candidates.ShouldAllBe(candidate => SquaredDistance(candidate) < 1e-12);
        }
    }

    // Steps far wider than the bounds would move the mean away, where the mapping into the bounds loses precision.
    [Fact]
    public void Run_WithStepsWiderThanTheBounds_KeepsTheMeanNextToThem()
    {
        var states = Stream(new CMAEvolutionStrategy { InitialStepSizes = 1e4 }, Problem(static x => x.Sum(value => value * value), new(2, -5, 5)));

        states.ShouldAllBe(state => state.Distribution.Mean.All(value => Math.Abs(value) <= 11.5));
        Best(states[^1]).ObjectiveVector[0].ShouldBeLessThan(1e-12);
    }

    [Fact]
    public void Run_WithoutVariables_IsRejected()
    {
        Should.Throw<Exception>(() => Run(new CMAEvolutionStrategy(), Problem(static _ => 0, new(0, -1, 1)))).Message.ShouldContain("at least one variable");
    }

    [Fact]
    public void Run_FromAStateThatEnded_ProducesNoFurtherState()
    {
        var problem = new TestFunctionProblem(new SphereFunction(2));
        var ended = Run(new CMAEvolutionStrategy(), problem);

        new CMAEvolutionStrategy().RunStreaming(problem, RandomNumberGenerator.Create(1), ended, TestContext.Current.CancellationToken).AsEnumerable().ShouldBeEmpty();
    }

    [Fact]
    public void Run_FromAStateWithOtherVariables_Fails()
    {
        var state = Run(new CMAEvolutionStrategy { MaximumGenerations = 1 }, new TestFunctionProblem(new SphereFunction(2)));

        Should.Throw<InvalidOperationException>(() => new CMAEvolutionStrategy().RunToCompletion(new TestFunctionProblem(new SphereFunction(3)), RandomNumberGenerator.Create(1), state, TestContext.Current.CancellationToken))
            .Message.ShouldContain("The search space has 3 variables");
    }

    public static TheoryData<string> UnusableDistributionNames => [.. UnusableDistributions.Keys];

    // Each change would fail only after the evaluation, or end the search for a wrong reason.
    private static readonly Dictionary<string, Func<CMADistribution, CMADistribution>> UnusableDistributions = new()
    {
        ["Short scales"] = static distribution => distribution with { Scales = 1.0 },
        ["Short step size path"] = static distribution => distribution with { StepSizePath = 0.0 },
        ["Short covariance path"] = static distribution => distribution with { CovariancePath = 0.0 },
        ["Small covariance matrix"] = static distribution => distribution with { Covariance = RealMatrix.Identity(1) },
        ["Covariance matrix that is not square"] = static distribution => distribution with { Covariance = new(new double[2, 3]) },
        ["Indefinite covariance matrix"] = static distribution => distribution with { Covariance = new(new double[,] { { 1, 2 }, { 2, 1 } }) },
        ["Mean that is not finite"] = static distribution => distribution with { Mean = new(0, double.NaN) },
        ["Scale that is not finite"] = static distribution => distribution with { Scales = new(1, double.PositiveInfinity) },
        ["Path that is not finite"] = static distribution => distribution with { StepSizePath = new(0, double.NaN) },
        ["Step size of zero"] = static distribution => distribution with { StepSize = 0 },
        ["Negative step size"] = static distribution => distribution with { StepSize = -1 },
        ["Step size that is not finite"] = static distribution => distribution with { StepSize = double.NaN },
        ["Negative generation"] = static distribution => distribution with { Generation = -2 }
    };

    [Theory]
    [MemberData(nameof(UnusableDistributionNames))]
    public void Run_FromAnUnusableDistribution_FailsBeforeTheEvaluation(string name)
    {
        var evaluations = 0;
        var problem = Problem(x => x[0] + Interlocked.Increment(ref evaluations), new(2, -5, 5));
        var state = Run(new CMAEvolutionStrategy { MaximumGenerations = 1 }, problem);
        evaluations = 0;

        Should.Throw<InvalidOperationException>(() => new CMAEvolutionStrategy().RunToCompletion(problem, RandomNumberGenerator.Create(1), state with { Distribution = UnusableDistributions[name](state.Distribution) }, TestContext.Current.CancellationToken))
            .Message.ShouldContain("distribution");
        evaluations.ShouldBe(0);
    }

    // Moving the mean and shrinking the step size after the first generation puts the second one at the new place.
    [Fact]
    public void AnInterceptor_ReplacesTheDistributionOfTheNextGeneration()
    {
        var algorithm = new CMAEvolutionStrategy { Interceptor = new MoveMean(new RealVector(4, 4)), MaximumGenerations = 2 };

        Run(algorithm, new TestFunctionProblem(new SphereFunction(2))).Population.Candidates.ShouldAllBe(candidate => candidate.All(value => Math.Abs(value - 4) < 1e-3));
    }

    // Steps of the distribution in its own coordinates, worked out by hand: 2 * |-3| * √4 and 2 * 0.5 * √9.
    [Fact]
    public void StandardDeviations_CombineStepSizeScaleAndVariance()
    {
        var distribution = CovarianceMatrixAdaptation.CreateInitial(new RealVector(0, 0), new RealVector(-3, 0.5)) with { StepSize = 2, Covariance = new(new double[,] { { 4, 1 }, { 1, 9 } }) };

        distribution.StandardDeviations.ShouldBe([12.0, 3.0], 1e-15);
    }

    // The mapping mirrors at -5.5, so a mean of -12 stands for 1.
    [Fact]
    public void GetMeanCandidate_MapsTheMeanIntoTheBounds()
    {
        var distribution = CovarianceMatrixAdaptation.CreateInitial(new RealVector(-12, 2), 1.0);

        distribution.GetMeanCandidate(new(2, -5, 5)).ShouldBe([1.0, 2.0], 1e-14);
    }

    // The evaluator ignores the token, so only the algorithm can stop before it.
    [Fact]
    public void CancelingTheRun_EndsTheSampling()
    {
        using var cancellation = new CancellationTokenSource();
        var evaluations = 0;
        var algorithm = new CMAEvolutionStrategy { Evaluator = new ActingEvaluator(() => evaluations++) };
        var run = algorithm.CreateRun(new TestFunctionProblem(new SphereFunction(2)), RandomNumberGenerator.Create(42), [algorithm.Creator.Invocations.Observing(_ => cancellation.Cancel())], cancellationToken: cancellation.Token);

        Should.Throw<OperationCanceledException>(() => run.Complete());

        run.LifecycleState.ShouldBe(RunLifecycleState.Canceled);
        evaluations.ShouldBe(0);
    }

    private static double SquaredDistance(RealVector x)
    {
        return x.Sum(value => (value - 1) * (value - 1));
    }

    private static double Tilted(RealVector x)
    {
        return Math.Pow(x[0] + x[1], 2) + (100 * Math.Pow(x[1] - x[2], 2)) + (10 * Math.Pow(x[2] - 1, 2));
    }

    private static ScaledTestFunction Ellipsoid()
    {
        return new([.. Enumerable.Range(0, Dimension).Select(i => Math.Pow(1000, i / (Dimension - 1.0)))], 1, new SphereFunction(Dimension));
    }

    // I - 2vvᵀ / vᵀv for v = (1, 2, ..., n) is orthogonal, and none of its elements is zero.
    private static RealMatrix Reflection()
    {
        var squaredLength = Enumerable.Range(1, Dimension).Sum(i => i * i);
        var matrix = new double[Dimension, Dimension];
        for (var i = 0; i < Dimension; i++)
            for (var j = 0; j < Dimension; j++)
                matrix[i, j] = (i == j ? 1 : 0) - (2.0 * (i + 1) * (j + 1) / squaredLength);
        return new(matrix);
    }

    private static FuncProblem<RealVector, BoundedRealVectorSearchSpace> Problem(Func<RealVector, double> function, BoundedRealVectorSearchSpace searchSpace)
    {
        return FuncProblem.Create(function, searchSpace, SingleObjective.Minimize);
    }

    private static CMAEvolutionStrategyState Run(CMAEvolutionStrategy algorithm, IProblem<RealVector, BoundedRealVectorSearchSpace> problem, int seed = 42)
    {
        return algorithm.RunToCompletion(problem, RandomNumberGenerator.Create(seed), cancellationToken: TestContext.Current.CancellationToken);
    }

    private static CMAEvolutionStrategyState[] Stream(CMAEvolutionStrategy algorithm, IProblem<RealVector, BoundedRealVectorSearchSpace> problem)
    {
        return algorithm.RunStreaming(problem, RandomNumberGenerator.Create(42), cancellationToken: TestContext.Current.CancellationToken).ToArray();
    }

    private static EvaluatedCandidate<RealVector> Best(CMAEvolutionStrategyState state)
    {
        return state.Population.EvaluatedCandidates.MinBy(candidate => candidate.ObjectiveVector[0])!;
    }

    private sealed record ActingEvaluator(Action Act) : StatelessEvaluator<RealVector>
    {
        public override IReadOnlyList<ObjectiveVector> Evaluate(IReadOnlyList<RealVector> candidates, IRandomNumberGenerator random)
        {
            Act();
            return [.. candidates.Select(candidate => new ObjectiveVector(candidate[0]))];
        }
    }

    private sealed record MoveMean(RealVector Mean) : StatelessInterceptor<RealVector, CMAEvolutionStrategyState>
    {
        public override CMAEvolutionStrategyState Transform(CMAEvolutionStrategyState currentState, CMAEvolutionStrategyState? previousState, IRandomNumberGenerator random)
        {
            return currentState with { Distribution = currentState.Distribution with { Mean = Mean, StepSize = 1e-5 } };
        }
    }
}
