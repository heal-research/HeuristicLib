using HEAL.HeuristicLib.Encodings.BoolVectors;
using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Objectives;
using HEAL.HeuristicLib.Problems.TestFunctions;
using HEAL.HeuristicLib.Tests.TestSupport.Mocks;

namespace HEAL.HeuristicLib.Tests.Problems.TestFunctions;

// Pins the test functions to the definitions, domains and optima of the literature that introduced them.
public class LiteratureReferenceTests
{
    // Domains: sphere and Rosenbrock from De Jong (1975), An Analysis of the Behavior of a Class of Genetic Adaptive
    // Systems, PhD thesis, University of Michigan; Rastrigin from Mühlenbein, Schomisch and Born (1991), The Parallel
    // Genetic Algorithm as Function Optimizer, Parallel Computing 17; Griewank from Griewank (1981), Generalized Descent
    // for Global Optimization, Journal of Optimization Theory and Applications 34; Ackley from Bäck (1996), Evolutionary
    // Algorithms in Theory and Practice, Oxford University Press.
    public static TheoryData<string, double, double> SingleObjectiveDomains => new()
    {
        { nameof(SphereFunction), -5.12, 5.12 },
        { nameof(RosenbrockFunction), -2.048, 2.048 },
        { nameof(RastriginFunction), -5.12, 5.12 },
        { nameof(GriewankFunction), -600, 600 },
        { nameof(AckleyFunction), -32.768, 32.768 }
    };

    [Theory]
    [MemberData(nameof(SingleObjectiveDomains))]
    public void SingleObjectiveFunction_ShouldUseLiteratureDomainAndMinimize(string function, double min, double max)
    {
        var testFunction = CreateSingleObjective(function, 10);

        testFunction.Min.ShouldBe(min);
        testFunction.Max.ShouldBe(max);
        testFunction.Objective.ShouldBe(ObjectiveDirection.Minimize);
    }

    [Theory]
    [InlineData(nameof(SphereFunction))]
    [InlineData(nameof(RastriginFunction))]
    [InlineData(nameof(GriewankFunction))]
    [InlineData(nameof(AckleyFunction))]
    public void SingleObjectiveFunction_ShouldReachZero_AtTheOriginInThirtyDimensions(string function)
    {
        var testFunction = CreateSingleObjective(function, 30);

        testFunction.Evaluate(RealVector.FromOwnedArray(new double[30])).ShouldBe(0.0, 1e-12);
    }

    [Fact]
    public void Rosenbrock_ShouldReachZero_AtAllOnesAndEqualDimensionMinusOne_AtTheOrigin()
    {
        var rosenbrock = new RosenbrockFunction(30);

        rosenbrock.Evaluate(RealVector.FromOwnedArray(Enumerable.Repeat(1.0, 30).ToArray())).ShouldBe(0.0, 1e-12);
        rosenbrock.Evaluate(RealVector.FromOwnedArray(new double[30])).ShouldBe(29.0, 1e-12);
    }

    [Fact]
    public void Ackley_ShouldMatchReferenceValue_AtAllOnes()
    {
        // -20 exp(-0.2) - exp(1) + 20 + e = 20 - 20 exp(-0.2)
        new AckleyFunction(2).Evaluate([1.0, 1.0]).ShouldBe(3.6253849384403627, 1e-12);
    }

    [Fact]
    public void Rastrigin_ShouldEqualSquaredNorm_AtIntegerPoints()
    {
        new RastriginFunction(3).Evaluate([1.0, -2.0, 3.0]).ShouldBe(14.0, 1e-10);
    }

    // Zitzler, Deb and Thiele (2000), Comparison of Multiobjective Evolutionary Algorithms: Empirical Results, Evolutionary
    // Computation 8(2): n = 30 for ZDT1 to ZDT3 and n = 10 for ZDT4 and ZDT6, all variables in [0, 1] except x2..xn of
    // ZDT4. The Pareto-optimal front is formed with g(x) = 1, that is x2..xn = 0.
    public static TheoryData<string, int, double, double, double> ZdtParetoFrontPoints => new()
    {
        { nameof(Zdt1), 30, 0.25, 0.25, 0.5 },
        { nameof(Zdt1), 30, 1.0, 1.0, 0.0 },
        { nameof(Zdt2), 30, 0.5, 0.5, 0.75 },
        { nameof(Zdt2), 30, 1.0, 1.0, 0.0 },
        { nameof(Zdt3), 30, 0.25, 0.25, 0.25 },
        { nameof(Zdt3), 30, 0.05, 0.05, 0.726393202250021 },
        { nameof(Zdt4), 10, 0.25, 0.25, 0.5 },
        { nameof(Zdt4), 10, 0.5, 0.5, 0.2928932188134524 },
        { nameof(Zdt6), 10, 1.0 / 12.0, 0.28346868942621073, 0.9196455021149865 },
        { nameof(Zdt6), 10, 0.0, 1.0, 0.0 }
    };

    [Theory]
    [MemberData(nameof(ZdtParetoFrontPoints))]
    public void Zdt_ShouldReachParetoFront_WhenGEqualsOne(string function, int dimension, double x1, double f1, double f2)
    {
        var zdt = CreateZdt(function, dimension);
        var x = new double[dimension];
        x[0] = x1;

        var result = zdt.Evaluate(RealVector.FromOwnedArray(x));

        result[0].ShouldBe(f1, 1e-12);
        result[1].ShouldBe(f2, 1e-12);
    }

    [Fact]
    public void Zdt1_ShouldMatchReferenceValue_AtAllOnes()
    {
        // g = 1 + 9 = 10, f2 = 10 (1 - sqrt(1 / 10))
        var result = new Zdt1(30).Evaluate(RealVector.FromOwnedArray(Enumerable.Repeat(1.0, 30).ToArray()));

        result[0].ShouldBe(1.0, 1e-12);
        result[1].ShouldBe(6.83772233983162, 1e-12);
    }

    [Theory]
    [InlineData(nameof(Zdt1), 30)]
    [InlineData(nameof(Zdt2), 30)]
    [InlineData(nameof(Zdt3), 30)]
    [InlineData(nameof(Zdt6), 10)]
    public void Zdt_ShouldUseUnitDomainAndMinimizeBothObjectives(string function, int dimension)
    {
        var zdt = CreateZdt(function, dimension);

        zdt.Min.ShouldBe(0.0);
        zdt.Max.ShouldBe(1.0);
        zdt.Objective.Directions.ShouldBe([ObjectiveDirection.Minimize, ObjectiveDirection.Minimize]);
    }

    // ZDT5 uses m = 11 with a 30-bit x1 and ten 5-bit blocks, n = 80 bits. Its Pareto-optimal front has g(x) = 10, which
    // all-ones blocks x2..x11 attain, so f2 = 10 / f1 with f1 = 1 + u(x1).
    [Theory]
    [InlineData(0, 1.0, 10.0)]
    [InlineData(9, 10.0, 1.0)]
    [InlineData(30, 31.0, 10.0 / 31.0)]
    public void Zdt5_ShouldReachParetoFront_WhenAllFiveBitBlocksAreOnes(int onesInX1, double f1, double f2)
    {
        var bits = new bool[80];
        for (var i = 0; i < onesInX1; i++)
        {
            bits[i] = true;
        }

        for (var i = 30; i < 80; i++)
        {
            bits[i] = true;
        }

        var result = new Zdt5(80).Evaluate(new BoolVector(bits), DummyRandomNumberGenerator.Instance);

        result[0].ShouldBe(f1, 1e-12);
        result[1].ShouldBe(f2, 1e-12);
    }

    private static ITestFunction CreateSingleObjective(string function, int dimension) => function switch
    {
        nameof(SphereFunction) => new SphereFunction(dimension),
        nameof(RosenbrockFunction) => new RosenbrockFunction(dimension),
        nameof(RastriginFunction) => new RastriginFunction(dimension),
        nameof(GriewankFunction) => new GriewankFunction(dimension),
        nameof(AckleyFunction) => new AckleyFunction(dimension),
        _ => throw new ArgumentOutOfRangeException(nameof(function), function, null)
    };

    private static Zdt CreateZdt(string function, int dimension) => function switch
    {
        nameof(Zdt1) => new Zdt1(dimension),
        nameof(Zdt2) => new Zdt2(dimension),
        nameof(Zdt3) => new Zdt3(dimension),
        nameof(Zdt4) => new Zdt4(dimension),
        nameof(Zdt6) => new Zdt6(dimension),
        _ => throw new ArgumentOutOfRangeException(nameof(function), function, null)
    };
}
