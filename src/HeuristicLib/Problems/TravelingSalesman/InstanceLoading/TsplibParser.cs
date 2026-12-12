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
            do
            {
                var line = NextLine();
                var section = GetSection(line, out var value);
                if (section == TSPLIBSections.Eof)
                    break;

                ReadSection(section, value, line);
            } while (!source.EndOfStream);
        }
        finally
        {
            source.Close();
        }
    }

    private void ReadSection(TSPLIBSections section, string value, string? line)
    {
        switch (section)
        {
            case TSPLIBSections.Unknown:
                break;
            case TSPLIBSections.Name:
                Name += value.Trim();
                break;
            case TSPLIBSections.Type:
                Type = Enum.TryParse(value.Trim(), true, out TSPLIBTypes type) ? type : TSPLIBTypes.Unknown;
                break;
            case TSPLIBSections.Comment:
                Comment += value.Trim() + Environment.NewLine;
                break;
            case TSPLIBSections.Dimension:
                if (!int.TryParse(value.Trim(), out var dimension))
                    throw new InvalidDataException($"Parsing the dimension in line {currentLineNumber} failed. It is not recognized as an integer number.");
                Dimension = dimension;
                break;
            case TSPLIBSections.Capacity:
                if (!double.TryParse(value.Trim(), NumberStyles.Any, CultureInfo.InvariantCulture, out var capacity))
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
                if (!Enum.TryParse(value.Trim().ToUpper(), out TSPLIBEdgeWeightDataFormats _))
                    throw UnsupportedHeader("edge weight data format", value);
                break;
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
                ReadTourSection();
                break;
            case TSPLIBSections.EdgeWeightSection:
                ReadEdgeWeightSection();
                break;
            default:
                throw new InvalidDataException($"Input file contains unknown or unsupported section ({line}) in line {currentLineNumber}");
        }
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

        var name = line.Trim().Replace("_", "");
        return Enum.TryParse(name, true, out TSPLIBSections section) ? section : TSPLIBSections.Unknown;
    }

    private T ParseHeader<T>(string value, string name) where T : struct, Enum
    {
        if (!Enum.TryParse(value.Trim(), true, out T parsed))
            throw UnsupportedHeader(name, value);

        return parsed;
    }

    private InvalidDataException UnsupportedHeader(string name, string value)
    {
        return new InvalidDataException($"Input file contains an unsupported {name} ({value}) in line {currentLineNumber}.");
    }

    private void RequireDimension()
    {
        if (Dimension == 0)
            throw new InvalidDataException("Input file does not contain dimension information.");
    }

    private string[] NextItems() => NextLine()!.Split(ItemSeparator, StringSplitOptions.RemoveEmptyEntries);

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
            if (!int.TryParse(tokens[0], out var node))
                throw new InvalidDataException($"Input file does not specify a valid node in line {currentLineNumber}.");

            for (var j = 0; j < coordinates; j++)
                vertices[node - 1, j] = double.Parse(tokens[j + 1], CultureInfo.InvariantCulture);
        }
    }

    private void ReadDepotSection()
    {
        var depots = new List<int>();
        while (true)
        {
            if (!int.TryParse(NextLine(), out var node))
                throw new InvalidDataException($"Input file contains an unknown depot entry at line {currentLineNumber}.");
            if (node == -1)
                break;

            depots.Add(node);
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
            if (!int.TryParse(tokens[0], out var node))
                throw new InvalidDataException($"Input file contains invalid node information in line {currentLineNumber}.");
            if (!double.TryParse(tokens[1], NumberStyles.Any, CultureInfo.InvariantCulture, out var demand))
                throw new InvalidDataException($"Input file contains invalid demand information in line {currentLineNumber}.");

            Demands[node - 1] = demand;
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
                throw new InvalidDataException($"Input file contains an error in line {currentLineNumber}, exactly two nodes need to be given in each line.");

            var from = int.Parse(tokens[0], CultureInfo.InvariantCulture) - 1;
            var to = int.Parse(tokens[1], CultureInfo.InvariantCulture) - 1;
            edges.Add((from, to));
        }

        FixedEdges = new int[edges.Count, 2];
        for (var i = 0; i < edges.Count; i++)
            (FixedEdges[i, 0], FixedEdges[i, 1]) = edges[i];
    }

    /// <summary>
    ///   Parses the tour section.
    /// </summary>
    /// <remarks>
    ///   Unfortunately, none of the given files for the TSP follow the description
    ///   in the TSPLIB documentation.
    ///   The faulty files use only one -1 to terminate the section as well as the tour
    ///   whereas the documentation says that one -1 terminates the tour and another -1
    ///   terminates the section.
    ///   So the parser peeks at the next character after a -1. If the next character
    ///   is an E as in EOF or the stream ends, the parser ends. Otherwise it will
    ///   continue to read tours until a -1 is followed by a -1.
    /// </remarks>
    private void ReadTourSection()
    {
        RequireDimension();
        var tours = new List<List<int>>();
        var finished = false;
        while (!finished && NextLine() is { Length: > 0 } line)
        {
            var nodes = line.Split(ItemSeparator, StringSplitOptions.RemoveEmptyEntries);
            if (nodes.Length == 0)
                break;

            foreach (var token in nodes)
            {
                var node = int.Parse(token, CultureInfo.InvariantCulture);
                if (node == -1)
                {
                    // An empty tour means this is the second consecutive -1, ending the section.
                    finished = tours.Count > 0 && tours[^1].Count == 0
                        || source.BaseStream.CanSeek && source.Peek() == -1
                        || source.Peek() == 'E';
                    if (finished)
                        break;

                    tours.Add([]);
                    continue;
                }

                if (tours.Count == 0)
                    tours.Add([]);
                tours[^1].Add(node - 1);
            }
        }

        if (tours[^1].Count == 0)
            tours.RemoveAt(tours.Count - 1);

        Tour = tours.Select(tour => tour.ToArray()).ToArray();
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
                if (!double.TryParse(weightString, NumberStyles.Any, CultureInfo.InvariantCulture.NumberFormat, out var weight))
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

    private enum TSPLIBEdgeWeightDataFormats;

    private enum TslplibNodeCoordTypes
    {
        Unknown = 0,
        Twod_Coords = 1,
        Threed_Coords = 2,
        NO_COORDS = 3
    }
    #endregion
}
