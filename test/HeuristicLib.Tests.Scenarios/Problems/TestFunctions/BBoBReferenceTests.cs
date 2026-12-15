using System.Globalization;
using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Problems.TestFunctions.BBoB;

namespace HEAL.HeuristicLib.Tests.Scenarios.Problems.TestFunctions;

// The reference data comes from COCO's own implementation. TestData/BBoB/generate.py writes and describes it.
public class BBoBReferenceTests
{
    // COCO itself differs between Windows and Linux by up to 6.5e-10 of the value and 1.2e-10 of max(|f|, |fopt|), as
    // their math libraries round differently. The scale includes fopt because it can nearly cancel the rest of the value.
    private const double RelativeTolerance = 1e-9;

    private static readonly ILookup<int, RealVector> Points =
        ReadRows("points.tsv").ToLookup(row => (int)row[0], row => new RealVector(row.Skip(1)));

    private static readonly ILookup<int, double[]> Values = ReadRows("values.tsv").ToLookup(row => (int)row[0]);

    public static TheoryData<int> FunctionNumbers => new(Enumerable.Range(1, 24));

    [Theory]
    [MemberData(nameof(FunctionNumbers))]
    public void GetProblem_ReturnsTheValuesOfCoco(int function)
    {
        // 6 dimensions with 15 instances each.
        Values[function].Count().ShouldBe(90);

        foreach (var row in Values[function])
        {
            var dimension = (int)row[1];
            var instance = (int)row[2];
            var problem = BBoBSuite.GetProblem(function, dimension, instance);
            var xOpt = row[^dimension..];

            // Only a point close to xopt reaches the innermost plateau of f7.
            RealVector[] points = [new(xOpt), new(xOpt.Select(x => x + 0.01)), .. Points[dimension]];
            var expected = row[3..^dimension];
            expected.Length.ShouldBe(points.Length);
            var fOpt = expected[0];

            for (var i = 0; i < points.Length; i++)
            {
                problem.Evaluate(points[i]).ShouldBe(
                    expected[i],
                    RelativeTolerance * Math.Max(Math.Abs(expected[i]), Math.Abs(fOpt)),
                    $"f{function}, dimension {dimension}, instance {instance}, at {points[i]}");
            }
        }
    }

    private static IEnumerable<double[]> ReadRows(string file) =>
        File.ReadLines(Path.Combine("TestData", "BBoB", file))
            .Select(line => line.Split('\t'))
            .Select(cells => Array.ConvertAll(cells, cell => double.Parse(cell, CultureInfo.InvariantCulture)));
}
