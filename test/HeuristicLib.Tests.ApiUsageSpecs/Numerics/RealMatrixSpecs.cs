using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Numerics;

namespace HEAL.HeuristicLib.Tests.ApiUsageSpecs.Numerics;

public sealed class RealMatrixSpecs
{
    [Fact]
    public void ACovarianceMatrix_ShowsTheDirectionOfTheLargestVariance()
    {
        // Two variables with variance 2 that mostly grow together.
        var covariance = new RealMatrix(new double[,]
        {
            { 2, 1 },
            { 1, 2 }
        });

        var (variances, axes) = covariance.DecomposeSymmetric();
        var largestVariance = variances[^1];
        var direction = new RealVector(axes[0, 1], axes[1, 1]);

        largestVariance.ShouldBe(3, 1e-14);
        direction[0].ShouldBe(direction[1], 1e-14);
        (covariance * direction).ShouldBe(largestVariance * direction, 1e-14);
    }

    [Fact]
    public void TwoTransformations_CombineIntoOneMatrix()
    {
        var stretch = new RealMatrix(new double[,] { { 2, 0 }, { 0, 1 } });
        var quarterTurn = new RealMatrix(new double[,] { { 0, -1 }, { 1, 0 } });

        // The right factor applies first.
        var stretchThenTurn = quarterTurn * stretch;

        (stretchThenTurn * new RealVector(3, 4)).ShouldBe(new RealVector(-4, 6));
    }
}
