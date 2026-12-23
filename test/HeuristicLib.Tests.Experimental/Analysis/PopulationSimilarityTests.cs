using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Numerics;

namespace HEAL.HeuristicLib.Tests.Experimental.Analysis;

public sealed class PopulationSimilarityTests
{
    private static readonly RealMatrix FixedMatrix = new(new double[,]
    {
        { 1.0, 0.2, 0.8 },
        { 0.2, 1.0, 0.5 },
        { 0.8, 0.5, 1.0 }
    });

    [Fact]
    public void Similarity_PreservesMatrixAndComputesSummary()
    {
        var population = ThreeCandidates();

        var similarity = population.Similarity(new FixedSimilarity(FixedMatrix), SingleObjective.Minimize);

        similarity.Matrix.ShouldBe(FixedMatrix);
        similarity.Average.Min.ShouldBe((0.2 + 0.2 + 0.5) / 3.0, 1e-12);
        similarity.Average.Mean.ShouldBe((0.5 + 0.35 + 0.65) / 3.0, 1e-12);
        similarity.Average.Max.ShouldBe((0.8 + 0.5 + 0.8) / 3.0, 1e-12);
    }

    [Fact]
    public void Similarity_OfASingleCandidate_HasNoAverage()
    {
        EvaluatedCandidate<RealVector>[] population = [new(new RealVector(1.0), 1.0)];
        var matrix = new RealMatrix(new double[,] { { 1.0 } });

        var similarity = population.Similarity(new FixedSimilarity(matrix), SingleObjective.Minimize);

        similarity.Matrix.ShouldBe(matrix);
        similarity.Average.ShouldBe(new MinMeanMax(double.NaN, double.NaN, double.NaN));
    }

    [Fact]
    public void Equality_ComparesMatrixByValue()
    {
        var population = ThreeCandidates();
        var same = new RealMatrix(new double[,]
        {
            { 1.0, 0.2, 0.8 },
            { 0.2, 1.0, 0.5 },
            { 0.8, 0.5, 1.0 }
        });
        var different = new RealMatrix(new double[,]
        {
            { 1.0, 0.3, 0.8 },
            { 0.3, 1.0, 0.5 },
            { 0.8, 0.5, 1.0 }
        });

        var a = population.Similarity(new FixedSimilarity(FixedMatrix), SingleObjective.Minimize);
        var b = population.Similarity(new FixedSimilarity(same), SingleObjective.Minimize);
        var c = population.Similarity(new FixedSimilarity(different), SingleObjective.Minimize);

        a.ShouldBe(b);
        a.GetHashCode().ShouldBe(b.GetHashCode());
        a.ShouldNotBe(c);
    }

    [Theory]
    [InlineData(2, 2)]
    [InlineData(4, 4)]
    [InlineData(3, 2)]
    public void Similarity_Throws_WhenMatrixShapeDoesNotMatchPopulationCount(int rows, int columns)
    {
        var population = ThreeCandidates();
        var wrongShape = new RealMatrix(new double[rows, columns]);

        Should.Throw<InvalidOperationException>(() =>
            population.Similarity(new FixedSimilarity(wrongShape), SingleObjective.Minimize));
    }

    private static EvaluatedCandidate<RealVector>[] ThreeCandidates() =>
    [
        new(new RealVector(1.0), 1.0),
        new(new RealVector(2.0), 2.0),
        new(new RealVector(3.0), 3.0)
    ];

    private sealed class FixedSimilarity(RealMatrix matrix) : ICandidateSimilarityCalculator<RealVector>
    {
        public RealMatrix CalculateSimilarity(IReadOnlyList<EvaluatedCandidate<RealVector>> candidate) => matrix;
    }
}
