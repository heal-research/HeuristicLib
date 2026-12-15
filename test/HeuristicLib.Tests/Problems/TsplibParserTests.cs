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
    [InlineData("UPPER_ROW", "1 2 3 4 5 6")]
    [InlineData("LOWER_ROW", "1 2 4 3 5 6")]
    [InlineData("UPPER_DIAG_ROW", "0 1 2 3 0 4 5 0 6 0")]
    [InlineData("LOWER_DIAG_ROW", "0 1 0 2 4 0 3 5 6 0")]
    [InlineData("UPPER_COL", "1 2 4 3 5 6")]
    [InlineData("LOWER_COL", "1 2 3 4 5 6")]
    [InlineData("UPPER_DIAG_COL", "0 1 0 2 4 0 3 5 6 0")]
    [InlineData("LOWER_DIAG_COL", "0 1 2 3 0 4 5 0 6 0")]
    public void Parse_ShouldReadExplicitWeights_ForEveryTriangularTsplibEdgeWeightFormat(string format, string weights)
    {
        var parser = CreateParser(format, 4, weights);

        parser.Parse();

        parser.Distances.ShouldBe(ExpectedDistances);
    }

    [Fact]
    public void Parse_ShouldReadFullMatrixRowByRow_WithoutMirroring()
    {
        var parser = CreateParser("FULL_MATRIX", 3, "0 1 2 3 0 4 5 6 0");

        parser.Parse();

        parser.Distances.ShouldBe(new double[,] { { 0, 1, 2 }, { 3, 0, 4 }, { 5, 6, 0 } });
    }

    [Fact]
    public void Parse_ShouldReadWeightsSplitOverLines_AndContinueWithTheNextSection()
    {
        var instance = """
            NAME : split4
            TYPE : TSP
            DIMENSION : 4
            EDGE_WEIGHT_TYPE : EXPLICIT
            EDGE_WEIGHT_FORMAT : UPPER_ROW
            DISPLAY_DATA_TYPE : TWOD_DISPLAY
            EDGE_WEIGHT_SECTION
            1 2
            3 4 5
            6
            DISPLAY_DATA_SECTION
            1 0 0
            2 1 0
            3 1 1
            4 0 1
            EOF
            """;
        var parser = new TsplibParser(new MemoryStream(Encoding.ASCII.GetBytes(instance)));

        parser.Parse();

        parser.Distances.ShouldBe(ExpectedDistances);
        parser.DisplayVertices.ShouldBe(new double[,] { { 0, 0 }, { 1, 0 }, { 1, 1 }, { 0, 1 } });
    }

    // A single city has no off-diagonal weights, so the formats without diagonal list none.
    [Theory]
    [InlineData("UPPER_ROW")]
    [InlineData("LOWER_ROW")]
    [InlineData("UPPER_COL")]
    [InlineData("LOWER_COL")]
    public void Parse_ShouldAcceptAnEmptyWeightSection_ForOneCityWithoutDiagonal(string format)
    {
        var parser = CreateParser(format, 1, "");

        parser.Parse();

        parser.Distances.ShouldBe(new double[,] { { 0 } });
    }

    [Fact]
    public void Parse_ShouldRejectAWeightSection_ThatEndsBeforeAllWeights()
    {
        var instance = """
            NAME : truncated4
            TYPE : TSP
            DIMENSION : 4
            EDGE_WEIGHT_TYPE : EXPLICIT
            EDGE_WEIGHT_FORMAT : LOWER_DIAG_COL
            EDGE_WEIGHT_SECTION
            0 1 2 3 0
            """;
        var parser = new TsplibParser(new MemoryStream(Encoding.ASCII.GetBytes(instance)));

        Should.Throw<InvalidDataException>(parser.Parse);
    }

    [Fact]
    public void Parse_ShouldRejectAWeightLine_WithMoreWeightsThanTheFormatDefines()
    {
        var parser = CreateParser("LOWER_COL", 4, "1 2 3 4 5 6 7");

        Should.Throw<InvalidDataException>(parser.Parse);
    }

    private static TsplibParser CreateParser(string format, int dimension, string weights)
    {
        var weightLines = weights.Length == 0 ? "" : weights + "\n";
        var instance = "NAME : formats\nTYPE : TSP\n" +
                       $"DIMENSION : {dimension}\nEDGE_WEIGHT_TYPE : EXPLICIT\nEDGE_WEIGHT_FORMAT : {format}\n" +
                       $"EDGE_WEIGHT_SECTION\n{weightLines}EOF\n";

        return new TsplibParser(new MemoryStream(Encoding.ASCII.GetBytes(instance)));
    }
}
