using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Problems.TestFunctions;

namespace HEAL.HeuristicLib.Tests.Problems.TestFunctions.SingleObjectives;

public class AckleyFunctionTests
{
    [Fact]
    public void Evaluate_ShouldReturnZero_AtOrigin()
    {
        var f = new AckleyFunction(3);
        RealVector x = [0.0, 0.0, 0.0];

        f.Evaluate(x).ShouldBe(0.0, 1e-12);
    }

    [Fact]
    public void EvaluateGradient_ShouldReturnZero_AtOrigin()
    {
        var f = new AckleyFunction(3);
        RealVector x = [0.0, 0.0, 0.0];

        var grad = f.EvaluateGradient(x);

        grad[0].ShouldBe(0.0, 1e-12);
        grad[1].ShouldBe(0.0, 1e-12);
        grad[2].ShouldBe(0.0, 1e-12);
    }

    [Fact]
    public void Evaluate_AtUnitCoordinatesMatchesTheClosedForm()
    {
        var function = new AckleyFunction(2);
        RealVector point = [1.0, 1.0];

        // The cosine term cancels e, giving 20 * (1 - exp(-0.2)).
        // https://www.sfu.ca/~ssurjano/ackley
        function.Evaluate(point).ShouldBe(3.6253849384403628, 1e-12);
    }
}
