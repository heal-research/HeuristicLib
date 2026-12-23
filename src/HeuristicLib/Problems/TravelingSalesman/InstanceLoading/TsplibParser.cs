using System.Globalization;

namespace HEAL.HeuristicLib.Problems.TravelingSalesman;

/// <summary>
/// Reads a traveling salesman instance or tour file in the TSPLIB format.
/// </summary>
/// <remarks>
/// The format is that of Reinelt (1991), TSPLIB: A Traveling Salesman Problem Library, ORSA Journal on Computing 3(4),
/// as specified in Reinelt (1995), TSPLIB 95, Universität Heidelberg.
/// </remarks>
public class TsplibParser
{
    private const char SectionSeparator = ':';
    private static readonly char[] ItemSeparator = [' ', '\t'];

    private readonly StreamReader source;
    private int currentLineNumber;
    private TSPLIBDisplayDataTypes displayDataType;
    private TSPLIBEdgeWeightFormats edgeWeightFormat;
    private TslplibNodeCoordTypes nodeCoordType;

    public TsplibParser(string path)
    {
        source = new StreamReader(path);
    }

    public TsplibParser(Stream stream)
    {
        source = new StreamReader(stream);
    }

    public string Name { get; private set; } = string.Empty;
    public TSPLIBTypes Type { get; private set; }
    public string Comment { get; private set; } = string.Empty;
    public int Dimension { get; private set; }
    public double? Capacity { get; private set; }
    public TSPLIBEdgeWeightTypes EdgeWeightType { get; private set; }
    public double[,] Vertices { get; private set; } = null!;
    public double[,] DisplayVertices { get; private set; } = null!;
    public double[,]? Distances { get; private set; }
    public int[,] FixedEdges { get; private set; } = null!;

    /// <summary>The zero-based indices of the depots.</summary>
    public int[] Depots { get; private set; } = null!;

    public double[] Demands { get; private set; } = null!;
    public int[][] Tour { get; private set; } = null!;

    /// <summary>
    ///   Reads the TSPLIB file and parses the elements.
    /// </summary>
    /// <exception cref="InvalidDataException">Thrown if the file has an invalid format or contains invalid data.</exception>
    public void Parse()
    {
        currentLineNumber = 0;

        try
        {
            var line = NextLine();
            while (line is not null)
            {
                var section = GetSection(line, out var value);
                if (section == TSPLIBSections.Eof)
                    break;

                line = ReadSection(section, value, line);
            }
        }
        finally
        {
            source.Close();
        }
    }

    // Return the next unprocessed line, including any header read ahead by a tour section.
    private string? ReadSection(TSPLIBSections section, string value, string line)
    {
        switch (section)
        {
            case TSPLIBSections.Unknown:
                break;
            case TSPLIBSections.Name:
                Name += value.Trim();
                break;
            case TSPLIBSections.Type:
                Type = Keyword<TSPLIBTypes>(value);
                break;
            case TSPLIBSections.Comment:
                Comment += value.Trim() + Environment.NewLine;
                break;
            case TSPLIBSections.Dimension:
                if (!int.TryParse(value.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var dimension) || dimension < 1)
                {
                    throw new InvalidDataException($"Parsing the dimension in line {currentLineNumber} failed. It is not recognized as a positive integer number.");
                }

                Dimension = dimension;
                break;
            case TSPLIBSections.Capacity:
                if (!TryParseNumber(value, out var capacity))
                    throw new InvalidDataException($"Parsing the capacity in line {currentLineNumber} failed. It is not recognized as double value.");
                Capacity = capacity;
                break;
            case TSPLIBSections.EdgeWeightType:
                EdgeWeightType = ParseHeader<TSPLIBEdgeWeightTypes>(value, "edge weight type");
                break;
            case TSPLIBSections.EdgeWeightFormat:
                edgeWeightFormat = ParseHeader<TSPLIBEdgeWeightFormats>(value, "edge weight format");
                break;
            case TSPLIBSections.EdgeDataFormat:
                throw UnsupportedHeader("edge data format", value);
            case TSPLIBSections.NodeCoordType:
                nodeCoordType = ParseHeader<TslplibNodeCoordTypes>(value, "node coordinates type");
                break;
            case TSPLIBSections.DisplayDataType:
                displayDataType = ParseHeader<TSPLIBDisplayDataTypes>(value, "display data type");
                break;
            case TSPLIBSections.NodeCoordSection:
                ReadNodeCoordsSection();
                break;
            case TSPLIBSections.DepotSection:
                ReadDepotSection();
                break;
            case TSPLIBSections.DemandSection:
                ReadDemandSection();
                break;
            case TSPLIBSections.EdgeDataSection:
                throw new NotSupportedException("Files with an edge data section are not supported.");
            case TSPLIBSections.FixedEdgesSection:
                ReadFixedEdgesSection();
                break;
            case TSPLIBSections.DisplayDataSection:
                ReadDisplayDataSection();
                break;
            case TSPLIBSections.TourSection:
                return ReadTourSection();
            case TSPLIBSections.EdgeWeightSection:
                ReadEdgeWeightSection();
                break;
            default:
                throw new InvalidDataException($"Input file contains unknown or unsupported section ({line}) in line {currentLineNumber}");
        }

        return NextLine();
    }

    private string? NextLine()
    {
        currentLineNumber++;

        return source.ReadLine();
    }

    private static TSPLIBSections GetSection(string? line, out string value)
    {
        value = string.Empty;
        if (line is null)
            return TSPLIBSections.Unknown;

        var separator = line.IndexOf(SectionSeparator);
        if (separator >= 0)
        {
            value = line[(separator + 1)..];
            line = line[..separator];
        }

        return Keyword<TSPLIBSections>(line.Replace("_", ""));
    }

    // The member a TSPLIB keyword names, in any case, and the default Unknown for any other value. Unlike
    // Enum.TryParse, this reads no numbers or comma-separated lists of names as members.
    private static T Keyword<T>(string value) where T : struct, Enum
    {
        var name = value.Trim();

        return Enum.GetValues<T>().FirstOrDefault(keyword => keyword.ToString().Equals(name, StringComparison.OrdinalIgnoreCase));
    }

    private T ParseHeader<T>(string value, string name) where T : struct, Enum
    {
        var keyword = Keyword<T>(value);
        if (keyword.Equals(default(T)))
            throw UnsupportedHeader(name, value);

        return keyword;
    }

    private InvalidDataException UnsupportedHeader(string name, string value)
    {
        return new InvalidDataException($"Input file contains an unsupported {name} ({value.Trim()}) in line {currentLineNumber}.");
    }

    // Reads a sign, a decimal point and an exponent. A group separator would turn "1,5" into 15. TryParse also reads
    // "NaN" and "Infinity", and reads a number beyond the range of double as infinite.
    private static bool TryParseNumber(string token, out double number)
    {
        return double.TryParse(token, NumberStyles.Float, CultureInfo.InvariantCulture, out number) && double.IsFinite(number);
    }

    private void RequireDimension()
    {
        if (Dimension == 0)
            throw new InvalidDataException("Input file does not contain dimension information.");
    }

    private string[] NextItems()
    {
        var line = NextLine() ?? throw new InvalidDataException(
            $"Input file ends after line {currentLineNumber - 1}, before the section is complete.");

        return line.Split(ItemSeparator, StringSplitOptions.RemoveEmptyEntries);
    }

    // The zero-based index of a node that a data line names by its one-based number.
    private int NodeIndex(string token)
    {
        if (!int.TryParse(token, NumberStyles.Integer, CultureInfo.InvariantCulture, out var node) || node < 1 || node > Dimension)
            throw new InvalidDataException($"Input file does not specify a valid node ({token}) in line {currentLineNumber}.");

        return node - 1;
    }

    private void ReadNodeCoordsSection()
    {
        RequireDimension();
        if (nodeCoordType == TslplibNodeCoordTypes.NO_COORDS)
            return;

        var coordinates = nodeCoordType switch
        {
            // Many files omit the coordinate type for two-dimensional instances.
            TslplibNodeCoordTypes.Unknown or TslplibNodeCoordTypes.Twod_Coords => 2,
            TslplibNodeCoordTypes.Threed_Coords => 3,
            _ => throw new InvalidDataException("Input files does not specify a valid node coord type.")
        };
        Vertices = new double[Dimension, coordinates];
        ReadCoordinates(Vertices, "node");
    }

    private void ReadDisplayDataSection()
    {
        RequireDimension();
        if (displayDataType is TSPLIBDisplayDataTypes.NO_DISPLAY or TSPLIBDisplayDataTypes.COORD_DISPLAY)
            return;
        if (displayDataType != TSPLIBDisplayDataTypes.TWOD_DISPLAY)
            throw new InvalidDataException("Input files does not specify a valid display data type.");

        DisplayVertices = new double[Dimension, 2];
        ReadCoordinates(DisplayVertices, "display data");
    }

    private void ReadCoordinates(double[,] vertices, string kind)
    {
        var coordinates = vertices.GetLength(1);
        for (var i = 0; i < Dimension; i++)
        {
            var tokens = NextItems();
            if (tokens.Length != coordinates + 1)
                throw new InvalidDataException($"Input file contains invalid number of {kind} coordinates in line {currentLineNumber}.");

            var node = NodeIndex(tokens[0]);
            for (var j = 0; j < coordinates; j++)
            {
                if (!TryParseNumber(tokens[j + 1], out var coordinate))
                    throw new InvalidDataException($"Input file contains an unreadable {kind} coordinate ({tokens[j + 1]}) in line {currentLineNumber}.");

                vertices[node, j] = coordinate;
            }
        }
    }

    private void ReadDepotSection()
    {
        RequireDimension();
        var depots = new List<int>();
        while (true)
        {
            var tokens = NextItems();
            if (tokens.Length != 1)
                throw new InvalidDataException($"Input file contains an error in line {currentLineNumber}, exactly one depot needs to be given in each line.");
            if (tokens[0] == "-1")
                break;

            depots.Add(NodeIndex(tokens[0]));
        }

        Depots = depots.ToArray();
    }

    private void ReadDemandSection()
    {
        RequireDimension();
        Demands = new double[Dimension];
        for (var i = 0; i < Dimension; i++)
        {
            var tokens = NextItems();
            if (tokens.Length != 2)
                throw new InvalidDataException($"Input file contains an error in line {currentLineNumber}, exactly a node and its demand need to be given in each line.");

            var node = NodeIndex(tokens[0]);
            if (!TryParseNumber(tokens[1], out var demand))
                throw new InvalidDataException($"Input file contains invalid demand information in line {currentLineNumber}.");

            Demands[node] = demand;
        }
    }

    private void ReadFixedEdgesSection()
    {
        var edges = new List<(int From, int To)>();
        while (true)
        {
            var tokens = NextItems();
            if (tokens.Length == 1)
            {
                if (!int.TryParse(tokens[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out var number))
                    throw new InvalidDataException($"Input file does not end the fixed edges section with \"-1\" in line {currentLineNumber}.");
                if (number != -1)
                    throw new InvalidDataException($"Input file must end the fixed edges section with a -1 in line {currentLineNumber}.");
                break;
            }

            if (tokens.Length != 2)
            {
                throw new InvalidDataException($"Input file contains an error in line {currentLineNumber}, exactly two nodes need to be given in each line.");
            }

            edges.Add((NodeIndex(tokens[0]), NodeIndex(tokens[1])));
        }

        FixedEdges = new int[edges.Count, 2];
        for (var i = 0; i < edges.Count; i++)
            (FixedEdges[i, 0], FixedEdges[i, 1]) = edges[i];
    }

    /// <summary>
    ///   Parses the tour section.
    /// </summary>
    /// <remarks>
    ///   TSPLIB 95 terminates every tour with a -1 and the section with another -1, so an empty section is a single
    ///   -1. Some tour files omit the second -1. Accept a single terminator before a header, a blank line or
    ///   the end of input. Every tour still needs its own terminator.
    /// </remarks>
    private string? ReadTourSection()
    {
        RequireDimension();
        var tours = new List<int[]>();
        var tour = new List<int>();
        // Whether the last token was a -1, after which the section may end.
        var terminated = false;
        var finished = false;
        while (!finished)
        {
            var line = NextLine()?.TrimStart();
            if (string.IsNullOrEmpty(line) || (char.IsAsciiLetter(line[0]) && GetSection(line, out _) != TSPLIBSections.Unknown))
            {
                if (!terminated)
                {
                    throw new InvalidDataException($"Input file ends the tour section in line {currentLineNumber} before a -1 terminates it.");
                }

                Tour = tours.ToArray();
                return line;
            }

            foreach (var token in line.Split(ItemSeparator, StringSplitOptions.RemoveEmptyEntries))
            {
                if (finished)
                {
                    throw new InvalidDataException($"Input file continues after the end of the tour section in line {currentLineNumber}.");
                }

                if (!int.TryParse(token, NumberStyles.Integer, CultureInfo.InvariantCulture, out var number) || number != -1)
                {
                    tour.Add(NodeIndex(token));
                    terminated = false;
                    continue;
                }

                // A second consecutive -1 ends the section.
                finished = terminated;
                terminated = true;
                if (tour.Count > 0)
                {
                    tours.Add(tour.ToArray());
                    tour.Clear();
                }
            }
        }

        Tour = tours.ToArray();
        return NextLine();
    }

    private void ReadEdgeWeightSection()
    {
        RequireDimension();
        switch (edgeWeightFormat)
        {
            case TSPLIBEdgeWeightFormats.Unknown:
                throw new InvalidDataException("Input file does not specify an edge weight format.");
            case TSPLIBEdgeWeightFormats.Function:
                return;
        }

        Distances = new double[Dimension, Dimension];
        var symmetric = edgeWeightFormat != TSPLIBEdgeWeightFormats.FULL_MATRIX;
        var expectedWeights = ExpectedWeightCount(edgeWeightFormat, Dimension);
        using var cells = EdgeWeightCells(edgeWeightFormat, Dimension).GetEnumerator();
        for (var readWeights = 0L; readWeights < expectedWeights;)
        {
            var line = NextLine() ?? throw new InvalidDataException(
                $"Input file ends after {readWeights} of {expectedWeights} edge weights.");
            foreach (var weightString in line.Split(ItemSeparator, StringSplitOptions.RemoveEmptyEntries))
            {
                if (!TryParseNumber(weightString, out var weight))
                {
                    throw new InvalidDataException(
                        $"Input file contains unreadable weight ({weightString}) in line {currentLineNumber}.");
                }

                if (!cells.MoveNext())
                {
                    throw new InvalidDataException(
                        $"Input file contains more than {expectedWeights} edge weights in line {currentLineNumber}.");
                }

                var (row, column) = cells.Current;
                Distances[row, column] = weight;
                if (symmetric)
                {
                    Distances[column, row] = weight;
                }

                readWeights++;
            }
        }
    }

    private static long ExpectedWeightCount(TSPLIBEdgeWeightFormats format, int dimension)
    {
        long n = dimension;

        return format switch
        {
            TSPLIBEdgeWeightFormats.FULL_MATRIX => n * n,
            TSPLIBEdgeWeightFormats.UPPER_ROW or TSPLIBEdgeWeightFormats.LOWER_ROW
                or TSPLIBEdgeWeightFormats.UPPER_COL or TSPLIBEdgeWeightFormats.LOWER_COL => n * (n - 1) / 2,
            _ => n * (n + 1) / 2
        };
    }

    // The matrix cells in the order in which a TSPLIB 95 edge weight format lists them.
    private static IEnumerable<(int Row, int Column)> EdgeWeightCells(TSPLIBEdgeWeightFormats format, int dimension)
    {
        for (var outer = 0; outer < dimension; outer++)
        {
            var (first, last) = format switch
            {
                TSPLIBEdgeWeightFormats.FULL_MATRIX => (0, dimension - 1),
                TSPLIBEdgeWeightFormats.UPPER_ROW or TSPLIBEdgeWeightFormats.LOWER_COL => (outer + 1, dimension - 1),
                TSPLIBEdgeWeightFormats.UPPER_DIAG_ROW or TSPLIBEdgeWeightFormats.LOWER_DIAG_COL
                    => (outer, dimension - 1),
                TSPLIBEdgeWeightFormats.LOWER_ROW or TSPLIBEdgeWeightFormats.UPPER_COL => (0, outer - 1),
                _ => (0, outer)
            };
            var columnWise = format is TSPLIBEdgeWeightFormats.UPPER_COL or TSPLIBEdgeWeightFormats.LOWER_COL
                or TSPLIBEdgeWeightFormats.UPPER_DIAG_COL or TSPLIBEdgeWeightFormats.LOWER_DIAG_COL;
            for (var inner = first; inner <= last; inner++)
            {
                yield return columnWise ? (inner, outer) : (outer, inner);
            }
        }
    }

    #region Private Enums
    private enum TSPLIBSections
    {
        Unknown = 0,
        Eof = 1,
        Name = 2,
        Type = 3,
        Comment = 4,
        Dimension = 5,
        Capacity = 6,
        EdgeWeightType = 7,
        EdgeWeightFormat = 8,
        EdgeDataFormat = 9,
        NodeCoordType = 10,
        DisplayDataType = 11,
        NodeCoordSection = 12,
        DepotSection = 13,
        DemandSection = 14,
        EdgeDataSection = 15,
        FixedEdgesSection = 16,
        DisplayDataSection = 17,
        TourSection = 18,
        EdgeWeightSection = 19
    }

    private enum TSPLIBEdgeWeightFormats
    {
        Unknown = 0,
        Function = 1,
        FULL_MATRIX = 2,
        UPPER_ROW = 3,
        LOWER_ROW = 4,
        UPPER_DIAG_ROW = 5,
        LOWER_DIAG_ROW = 6,
        UPPER_COL = 7,
        LOWER_COL = 8,
        UPPER_DIAG_COL = 9,
        LOWER_DIAG_COL = 10
    }

    private enum TslplibNodeCoordTypes
    {
        Unknown = 0,
        Twod_Coords = 1,
        Threed_Coords = 2,
        NO_COORDS = 3
    }
    #endregion
}
