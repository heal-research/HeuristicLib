using System.Text;
using HEAL.HeuristicLib.Problems.TravelingSalesman;

namespace HEAL.HeuristicLib.Tests.Problems;

// Edge weight formats as defined by Reinelt (1995), TSPLIB 95, Universität Heidelberg, § 1.1.
public class TsplibParserTests
{
    private static readonly double[,] ExpectedDistances =
    {
        { 0, 1, 2, 3 },
        { 1, 0, 4, 5 },
        { 2, 4, 0, 6 },
        { 3, 5, 6, 0 }
    };

    [Theory]
    [InlineData("FULL_MATRIX", "0 1 2 3 1 0 4 5 2 4 0 6 3 5 6 0")]
    [InlineData("UPPER_ROW", "1 2 3 4 5 6")]
    [InlineData("LOWER_ROW", "1 2 4 3 5 6")]
    [InlineData("UPPER_DIAG_ROW", "0 1 2 3 0 4 5 0 6 0")]
    [InlineData("LOWER_DIAG_ROW", "0 1 0 2 4 0 3 5 6 0")]
    [InlineData("UPPER_COL", "1 2 4 3 5 6")]
    [InlineData("LOWER_COL", "1 2 3 4 5 6")]
    [InlineData("UPPER_DIAG_COL", "0 1 0 2 4 0 3 5 6 0")]
    [InlineData("LOWER_DIAG_COL", "0 1 2 3 0 4 5 0 6 0")]
    public void Parse_ShouldReadExplicitWeights_ForEveryTsplibEdgeWeightFormat(string format, string weights)
    {
        var instance = $"""
            NAME : formats4
            TYPE : TSP
            DIMENSION : 4
            EDGE_WEIGHT_TYPE : EXPLICIT
            EDGE_WEIGHT_FORMAT : {format}
            EDGE_WEIGHT_SECTION
            {weights}
            EOF
            """;
        var parser = new TsplibParser(new MemoryStream(Encoding.ASCII.GetBytes(instance)));

        parser.Parse();

        parser.Distances.ShouldBe(ExpectedDistances);
    }
}
