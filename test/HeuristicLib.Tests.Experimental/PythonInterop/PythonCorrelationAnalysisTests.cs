using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.PythonInterop;

namespace HEAL.HeuristicLib.Tests.PythonInterop;

public class PythonCorrelationAnalysisTests
{
    // The gradients of SphereRastriginProblem(shift: 0.5) are 2(x - 0.5) and 2x + 20π sin(2πx) per coordinate.
    // Pseudo-correlation is 0.5 - angle / π: 0.5 for aligned, 0 for orthogonal and -0.5 for opposed gradients.
    public static IEnumerable<TheoryDataRow<double[], double>> GradientAngles
    {
        get
        {
            return
            [
                new([1.0], 0.5) { Label = "aligned: sphere 1, rastrigin 2" },
                new([0.25], -0.5) { Label = "opposed: sphere -0.5, rastrigin 0.5 + 20π" },
                new([0.5, 0.0], 0.0) { Label = "orthogonal: sphere (0, -1), rastrigin (1, 0)" },
                new([0.5, 1.0], 0.5 - Math.Acos(2.0 / Math.Sqrt(5.0)) / Math.PI) { Label = "interior: sphere (0, 1), rastrigin (1, 2)" }
            ];
        }
    }

    [Theory]
    [MemberData(nameof(GradientAngles))]
    public void GetPseudoCorrelations_MapsTheGradientAngleLinearly(double[] candidate, double expected)
    {
        var problem = ProblemGeneration.SphereRastriginProblem(candidate.Length, -5, 5, 0.5);
        RealVector x = [.. candidate];

        var correlations = PythonCorrelationAnalysis.GetPseudoCorrelations([x], problem);

        correlations.ShouldHaveSingleItem().ShouldBe(expected, 1e-12);
    }

    [Fact]
    public void GetPseudoCorrelations_ReturnsOneValuePerCandidateInOrder()
    {
        var problem = ProblemGeneration.SphereRastriginProblem(1, -5, 5, 0.5);
        RealVector aligned = [1.0];
        RealVector opposed = [0.25];

        var correlations = PythonCorrelationAnalysis.GetPseudoCorrelations([aligned, opposed], problem);

        correlations.ShouldBe([0.5, -0.5], 1e-12);
    }
}
