using System.Text;
using HEAL.HeuristicLib.TravelingSalesman;

namespace HEAL.HeuristicLib.Tests.TravelingSalesman.InstanceLoading;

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
        var parser = ParserFor(instance);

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
        var parser = ParserFor(instance);

        Should.Throw<InvalidDataException>(parser.Parse);
    }

    [Fact]
    public void Parse_ShouldRejectAWeightLine_WithMoreWeightsThanTheFormatDefines()
    {
        var parser = CreateParser("LOWER_COL", 4, "1 2 3 4 5 6 7");

        Should.Throw<InvalidDataException>(parser.Parse);
    }

    // Header values: a TSPLIB keyword in any case; rejected otherwise, including a number, a comma-separated list of
    // keywords and the name of the missing value. The one-city instance would read with any diagonal format.
    [Theory]
    [InlineData("EDGE_WEIGHT_FORMAT", "99")]
    [InlineData("EDGE_WEIGHT_FORMAT", "6")]
    [InlineData("EDGE_WEIGHT_FORMAT", "FULL_MATRIX, LOWER_ROW")]
    [InlineData("EDGE_WEIGHT_TYPE", "99")]
    [InlineData("NODE_COORD_TYPE", "99")]
    [InlineData("NODE_COORD_TYPE", "UNKNOWN")]
    [InlineData("DISPLAY_DATA_TYPE", "99")]
    [InlineData("EDGE_DATA_FORMAT", "0")]
    public void Parse_ShouldRejectAHeaderValue_ThatIsNoTsplibKeyword(string header, string value)
    {
        var parser = ParserFor("NAME : keywords\nTYPE : TSP\nDIMENSION : 1\nEDGE_WEIGHT_TYPE : EXPLICIT\n" +
                               $"EDGE_WEIGHT_FORMAT : LOWER_DIAG_ROW\n{header} : {value}\nEDGE_WEIGHT_SECTION\n0\nEOF\n");

        Should.Throw<InvalidDataException>(parser.Parse);
    }

    // TYPE: the keyword in any case, and Unknown for any other value.
    [Theory]
    [InlineData("atsp", TSPLIBTypes.Atsp)]
    [InlineData("99", TSPLIBTypes.Unknown)]
    [InlineData("TSP, ATSP", TSPLIBTypes.Unknown)]
    public void Parse_ShouldReadTheType_OnlyFromATsplibKeyword(string type, TSPLIBTypes expected)
    {
        var parser = ParserFor($"NAME : types\nTYPE : {type}\nDIMENSION : 1\nEOF\n");

        parser.Parse();

        parser.Type.ShouldBe(expected);
    }

    // DIMENSION: rejected below 1.
    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    public void Parse_ShouldRejectADimension_BelowOne(string dimension)
    {
        var parser = ParserFor($"NAME : empty\nTYPE : TSP\nDIMENSION : {dimension}\nEOF\n");

        Should.Throw<InvalidDataException>(parser.Parse);
    }

    // A line that is only a number names no section, so the parser skips it like any other unknown line.
    [Theory]
    [InlineData("1")]
    [InlineData("18")]
    public void Parse_ShouldReadNoSection_FromANumericLine(string line)
    {
        var parser = ParserFor($"NAME : numbers\nTYPE : TSP\nDIMENSION : 1\n{line}\nNODE_COORD_SECTION\n1 2 3\nEOF\n");

        parser.Parse();

        parser.Vertices.ShouldBe(new double[,] { { 2, 3 } });
    }

    [Theory]
    [InlineData("NODE_COORD_SECTION")]
    [InlineData("DISPLAY_DATA_SECTION")]
    [InlineData("DEMAND_SECTION")]
    [InlineData("FIXED_EDGES_SECTION")]
    public void Parse_ShouldRejectASection_ThatEndsWithTheInput(string section)
    {
        var parser = ParserFor($"NAME : truncated\nTYPE : TSP\nDIMENSION : 1\nDISPLAY_DATA_TYPE : TWOD_DISPLAY\n{section}\n");

        Should.Throw<InvalidDataException>(parser.Parse);
    }

    // A data line names a node from 1 to DIMENSION and gives readable numbers.
    [Theory]
    [InlineData("NODE_COORD_SECTION", "0 0 0")]
    [InlineData("NODE_COORD_SECTION", "2 0 0")]
    [InlineData("NODE_COORD_SECTION", "1 0 x")]
    [InlineData("DEMAND_SECTION", "")]
    [InlineData("DEMAND_SECTION", "1")]
    [InlineData("DEMAND_SECTION", "1 0 0")]
    [InlineData("DEMAND_SECTION", "2 0")]
    [InlineData("FIXED_EDGES_SECTION", "1 x")]
    [InlineData("FIXED_EDGES_SECTION", "0 1\n-1")]
    [InlineData("FIXED_EDGES_SECTION", "1 2\n-1")]
    [InlineData("TOUR_SECTION", "1 x -1")]
    [InlineData("TOUR_SECTION", "0 -1")]
    [InlineData("TOUR_SECTION", "2 -1")]
    public void Parse_ShouldRejectAMalformedDataLine(string section, string line)
    {
        var parser = ParserFor($"NAME : lines\nTYPE : TSP\nDIMENSION : 1\n{section}\n{line}\nEOF\n");

        Should.Throw<InvalidDataException>(parser.Parse);
    }

    // Numbers: an optional leading sign, a decimal point and an exponent; rejected with a group separator, a currency
    // sign, parentheses or a trailing sign, or when not finite. Every section that reads real numbers applies the rule.
    [Theory]
    [InlineData("CAPACITY : 1,5")]
    [InlineData("CAPACITY : ¤5")]
    [InlineData("CAPACITY : (5)")]
    [InlineData("CAPACITY : 5-")]
    [InlineData("DEMAND_SECTION\n1 1,5")]
    [InlineData("EDGE_WEIGHT_SECTION\n1,5")]
    [InlineData("NODE_COORD_SECTION\n1 1,5 0")]
    [InlineData("DISPLAY_DATA_SECTION\n1 1,5 0")]
    [InlineData("CAPACITY : NaN")]
    [InlineData("DEMAND_SECTION\n1 NaN")]
    [InlineData("EDGE_WEIGHT_SECTION\nNaN")]
    [InlineData("NODE_COORD_SECTION\n1 NaN 0")]
    [InlineData("NODE_COORD_SECTION\n1 0 -Infinity")]
    [InlineData("NODE_COORD_SECTION\n1 0 1e999")]
    [InlineData("DISPLAY_DATA_SECTION\n1 NaN 0")]
    public void Parse_ShouldRejectANumber_ThatIsNotPlainAndFinite(string section)
    {
        var parser = ParserFor("NAME : numbers\nTYPE : CVRP\nDIMENSION : 1\nEDGE_WEIGHT_FORMAT : FULL_MATRIX\n" +
                               $"DISPLAY_DATA_TYPE : TWOD_DISPLAY\n{section}\nEOF\n");

        Should.Throw<InvalidDataException>(parser.Parse);
    }

    [Fact]
    public void Parse_ShouldReadSignedDecimalsAndExponents_InEverySection()
    {
        var parser = ParserFor("NAME : numbers\nTYPE : CVRP\nDIMENSION : 1\nEDGE_WEIGHT_FORMAT : FULL_MATRIX\n" +
                               "DISPLAY_DATA_TYPE : TWOD_DISPLAY\nCAPACITY : -1.5e+2\nDEMAND_SECTION\n1 -1.5e+2\n" +
                               "EDGE_WEIGHT_SECTION\n-1.5e+2\nNODE_COORD_SECTION\n1 -1.5e+2 .5\n" +
                               "DISPLAY_DATA_SECTION\n1 -1.5e+2 .5\nEOF\n");

        parser.Parse();

        parser.Capacity.ShouldBe(-150);
        parser.Demands.ShouldBe([-150]);
        parser.Distances.ShouldBe(new double[,] { { -150 } });
        parser.Vertices.ShouldBe(new[,] { { -150, 0.5 } });
        parser.DisplayVertices.ShouldBe(new[,] { { -150, 0.5 } });
    }

    [Fact]
    public void Parse_ShouldReadDemands_ByTheirNode()
    {
        var parser = ParserFor("NAME : demands\nTYPE : CVRP\nDIMENSION : 2\nDEMAND_SECTION\n2 7\n1 0\nEOF\n");

        parser.Parse();

        parser.Demands.ShouldBe([0, 7]);
    }

    [Fact]
    public void Parse_ShouldReadFixedEdges_ByTheirNodes()
    {
        var parser = ParserFor("NAME : edges\nTYPE : TSP\nDIMENSION : 3\nFIXED_EDGES_SECTION\n1 3\n3 2\n-1\nEOF\n");

        parser.Parse();

        parser.FixedEdges.ShouldBe(new[,] { { 0, 2 }, { 2, 1 } });
    }

    [Fact]
    public void Parse_ShouldReadDepots_AsZeroBasedNodes()
    {
        var parser = ParserFor("NAME : depots\nTYPE : CVRP\nDIMENSION : 3\nDEPOT_SECTION\n 1\n3 \n-1\nEOF\n");

        parser.Parse();

        parser.Depots.ShouldBe([0, 2]);
    }

    // Nodes run from 1 to DIMENSION, one per line, and need the DIMENSION before them. A -1 ends the section.
    [Theory]
    [InlineData("DIMENSION : 3\nDEPOT_SECTION\n0\n-1\nEOF\n")]
    [InlineData("DIMENSION : 3\nDEPOT_SECTION\n4\n-1\nEOF\n")]
    [InlineData("DIMENSION : 3\nDEPOT_SECTION\none\n-1\nEOF\n")]
    [InlineData("DIMENSION : 3\nDEPOT_SECTION\n1 2\n-1\nEOF\n")]
    [InlineData("DIMENSION : 3\nDEPOT_SECTION\n1\n")]
    [InlineData("DEPOT_SECTION\n1\n-1\nEOF\n")]
    public void Parse_ShouldRejectInvalidDepots(string content)
    {
        Should.Throw<InvalidDataException>(ParserFor(content).Parse);
    }

    // TSPLIB 95 ends each tour and then the section with -1. TSPLIB's own tour files use a single -1 before EOF.
    [Theory]
    [InlineData("1\n2\n3\n-1\n-1\nEOF\n")]
    [InlineData("1\n2\n3\n-1\nEOF\n")]
    [InlineData("1 2 3 -1 -1\n")]
    [InlineData("1 2 3 -1\n")]
    [InlineData("1 2 3 -1\n  eof\nDIMENSION : 0\n")]
    public void Parse_ShouldReadATour_EndedBySingleOrDoubleTerminators(string section)
    {
        var parser = ParserFor($"NAME : tour\nTYPE : TOUR\nDIMENSION : 3\nTOUR_SECTION\n{section}");

        parser.Parse();

        parser.Tour.ShouldBe([[0, 1, 2]]);
    }

    [Theory]
    [InlineData("-1")]
    [InlineData("-1 -1")]
    public void Parse_ProcessesTheHeaderAfterATourSection(string ending)
    {
        var parser = ParserFor($"DIMENSION : 2\nTOUR_SECTION\n1 2 {ending}\nCOMMENT : next\nEOF\n");

        parser.Parse();

        parser.Tour.ShouldBe([[0, 1]]);
        parser.Comment.Trim().ShouldBe("next");
    }

    [Theory]
    [InlineData("1 2 -1 3 4 -1 -1\nEOF\n")]
    [InlineData("1 2 -1 3 4 -1\nEOF\n")]
    [InlineData("1 2 -1\n3 4 -1\n-1\nEOF\n")]
    public void Parse_ShouldReadEveryTour_OnOneLineOrSeveral(string section)
    {
        var parser = ParserFor($"NAME : tours\nTYPE : TOUR\nDIMENSION : 4\nTOUR_SECTION\n{section}");

        parser.Parse();

        parser.Tour.ShouldBe([[0, 1], [2, 3]]);
    }

    [Theory]
    [InlineData("-1\n-1\nEOF\n")]
    [InlineData("-1\nEOF\n")]
    [InlineData("-1 -1\n")]
    [InlineData("-1\n")]
    public void Parse_ShouldReadNoTour_FromAnEmptyTourSection(string section)
    {
        var parser = ParserFor($"NAME : tour\nTYPE : TOUR\nDIMENSION : 3\nTOUR_SECTION\n{section}");

        parser.Parse();

        parser.Tour.ShouldBeEmpty();
    }

    // Every tour, and an empty section, needs its -1 before the section ends with the input, at EOF or at a blank line.
    [Theory]
    [InlineData("")]
    [InlineData("EOF\n")]
    [InlineData("\nEOF\n")]
    [InlineData("1 2 3 4\n")]
    [InlineData("1 2 3 4\nEOF\n")]
    [InlineData("1 2 3 4\n\nEOF\n")]
    [InlineData("1 2 -1\n3 4\n")]
    [InlineData("1 2 -1 3 4\nEOF\n")]
    [InlineData("1 2 -1\n3 4\n\nEOF\n")]
    public void Parse_ShouldRejectATourSection_ThatEndsBeforeATerminator(string section)
    {
        var parser = ParserFor($"NAME : tours\nTYPE : TOUR\nDIMENSION : 4\nTOUR_SECTION\n{section}");

        Should.Throw<InvalidDataException>(parser.Parse);
    }

    [Fact]
    public void Parse_ShouldRejectATourSection_WithNodesAfterItsEnd()
    {
        var parser = ParserFor("NAME : tours\nTYPE : TOUR\nDIMENSION : 4\nTOUR_SECTION\n1 2 -1 -1 3 4 -1 -1\nEOF\n");

        Should.Throw<InvalidDataException>(parser.Parse);
    }

    private static TsplibParser CreateParser(string format, int dimension, string weights)
    {
        var weightLines = weights.Length == 0 ? "" : weights + "\n";
        var instance = "NAME : formats\nTYPE : TSP\n" +
                       $"DIMENSION : {dimension}\nEDGE_WEIGHT_TYPE : EXPLICIT\nEDGE_WEIGHT_FORMAT : {format}\n" +
                       $"EDGE_WEIGHT_SECTION\n{weightLines}EOF\n";

        return ParserFor(instance);
    }

    private static TsplibParser ParserFor(string instance)
    {
        return new TsplibParser(new MemoryStream(Encoding.UTF8.GetBytes(instance)));
    }
}
