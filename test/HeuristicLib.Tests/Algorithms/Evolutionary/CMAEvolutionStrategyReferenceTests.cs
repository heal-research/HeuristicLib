using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.Tests.TestSupport.Random;

namespace HEAL.HeuristicLib.Tests.Algorithms.Evolutionary;

// Four generations of pycma 4.6.0 that received the same normal draws, with a sample x = m + σ C^½ z. pycma ran with the
// rates of Table 1 and the approximate E‖N(0, I)‖ of the tutorial, because its own defaults have moved on, and started
// from an exact identity matrix. The last draws all point the same way, so the covariance path stalls.
public class CMAEvolutionStrategyReferenceTests
{
    // pycma adds 1e-9 to a norm before dividing by it.
    private const double Tolerance = 1e-8;
    private const double InitialStepSize = 0.5;

    private static readonly RealVector Start = new(1, -2, 0.5);

    private static readonly double[] Draws =
    [
        0.36, 1.51, -1.79, 1.69, -0.05, -0.8, -0.8, -1.08, -0.22, 0.83, 0.58, 0.64, -1.69, -1.57, 1.55, 0.97, 2.18, 1.21, -1.02, 1.29, 0.63,
        0.21, -0.82, 0.0, -0.15, 0.89, 0.12, 1.58, -0.77, 0.47, 0.5, -0.86, -1.18, 1.01, 0.52, -0.16, 0.39, -0.68, 0.24, -0.61, 0.19, 0.99,
        -0.34, 0.85, -1.03, -0.29, -1.36, -0.1, 0.08, -0.2, -0.27, 1.34, 1.42, -1.22, 1.17, -1.72, -0.73, -0.17, 0.11, -1.05, -0.72, 0.08, -0.69,
        2.31, 2.7, 2.78, 2.48, 2.51, 2.49, 2.37, 2.35, 2.19, 2.7, 2.48, 2.46, 2.56, 2.66, 2.93, 2.42, 2.38, 2.56, 2.24, 2.88, 2.78
    ];

    private static readonly Generation[] Expected =
    [
        new([1.3501298849992487, -1.2416996700431893, 0.10439233829882325],
            1.1276008606135275,
            [0.9454825610624701, 0.06952193661579825, -0.08351153932861524, 1.3908233855890682, -0.23969337098635793, 1.1680421994831591],
            [0.8527430146917233, 1.8468440916161348, -0.9635043580325305],
            [0.9436376981490732, 2.043700947914409, -1.0662051977043798]),
        new([1.509655021596844, -0.8532550042616496, -0.008277976896974869],
            1.2324841283222183,
            [0.8392830246641603, 0.3938039322843567, -0.2309772210090783, 1.4337937491923347, -0.2587951000704573, 1.1811409817674543],
            [0.8261060219157985, 1.773441380569658, -0.7098465306232523],
            [0.7976167986814491, 1.8301096500844283, -0.7397045145845553]),
        new([1.400739471119852, -0.6929853191206305, -0.6223474957222742],
            1.330755242267121,
            [0.7227012631158685, 0.23494519011492304, -0.14650137476411243, 1.0698534323657847, -0.373466856808861, 1.4227725428918345],
            [0.05504796764873793, 1.2703970526459236, -1.5626341762964102],
            [0.11373879241448492, 1.157908164852032, -1.6691596648647988]),
        new([2.8626882101266684, 0.874538335573747, 0.8214543357924837],
            2.540658749603094,
            [1.0045401992854235, 0.4907617507903512, 0.03978896352882966, 1.4089614683725, -0.23546790318130723, 1.7342576550582198],
            [3.0063444236460772, 3.6813091939375924, 1.899529172627278],
            [0.050181404749812454, 0.510867550552194, -0.7364310360303653])
    ];

    private static readonly FuncProblem<RealVector, BoundedRealVectorSearchSpace> Problem = FuncProblem.Create(
        static (RealVector x) => Math.Pow(x[0] + x[1], 2) + (100 * Math.Pow(x[1] - x[2], 2)) + (10 * Math.Pow(x[2], 2)),
        new BoundedRealVectorSearchSpace(3, double.NegativeInfinity, double.PositiveInfinity),
        SingleObjective.Minimize);

    private static readonly CMAEvolutionStrategy Algorithm = new()
    {
        Creator = new NormalDistributedCreator(Start, 0.0),
        InitialStepSizes = InitialStepSize
    };

    [Fact]
    public void RunStreaming_FollowsTheTrajectoryOfPycma()
    {
        var states = Run(ScriptedDraws(), generations: 4);

        states.Length.ShouldBe(4);
        foreach (var (state, expected) in states.Zip(Expected))
            ShouldMatch(state.Distribution, expected);
    }

    // The state holds everything the next generation depends on, so a second run goes on where the first one stopped.
    [Fact]
    public void RunStreaming_FromAnEarlierState_ContinuesTheTrajectory()
    {
        var random = ScriptedDraws();

        var first = Run(random, generations: 2);
        var second = Run(random, generations: 2, first[^1]);

        ShouldMatch(second[^1].Distribution, Expected[^1]);
        second[^1].Distribution.Generation.ShouldBe(4);
    }

    private static CMAEvolutionStrategyState[] Run(SequenceRandomNumberGenerator random, int generations, CMAEvolutionStrategyState? initialState = null)
    {
        return (Algorithm with { MaximumGenerations = generations }).RunStreaming(Problem, random, initialState, TestContext.Current.CancellationToken).ToArray();
    }

    private static void ShouldMatch(CMADistribution actual, Generation expected)
    {
        actual.Mean.ShouldBe(expected.Mean, Tolerance);
        actual.StepSize.ShouldBe(expected.StepSize, Tolerance);
        Enumerable.Range(0, 3).SelectMany(row => Enumerable.Range(row, 3 - row).Select(column => actual.Covariance[row, column])).ShouldBe(expected.UpperCovariance, Tolerance);
        actual.StepSizePath.ShouldBe(expected.StepSizePath, Tolerance);
        actual.CovariancePath.ShouldBe(expected.CovariancePath, Tolerance);
    }

    // The creator draws first, and its standard deviation of zero ignores the values.
    private static SequenceRandomNumberGenerator ScriptedDraws()
    {
        return new([.. ((double[])[0, 0, 0, .. Draws]).SelectMany(ToUniforms)]);
    }

    // The two uniform draws that the polar method turns into the given normal draw.
    private static double[] ToUniforms(double normal)
    {
        var u = normal > 0 ? Math.Exp(-normal * normal / 4) : -Math.Exp(-normal * normal / 4);
        return [(u + 1) / 2, 0.5];
    }

    private sealed record Generation(double[] Mean, double StepSize, double[] UpperCovariance, double[] StepSizePath, double[] CovariancePath);
}
