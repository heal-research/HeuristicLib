using HEAL.HeuristicLib.TravelingSalesman;

namespace HEAL.HeuristicLib.Tests.TravelingSalesman.InstanceLoading;

// Edge weight types as defined by Reinelt (1995), TSPLIB 95, Universität Heidelberg, § 1.1 and § 2.
public sealed class TsplibTspInstanceProviderTests
{
    [Theory]
    [InlineData("EUC_2D", DistanceMeasure.RoundedEuclidean)]
    [InlineData("CEIL_2D", DistanceMeasure.UpperEuclidean)]
    [InlineData("MAN_2D", DistanceMeasure.Manhattan)]
    [InlineData("MAX_2D", DistanceMeasure.Maximum)]
    [InlineData("GEO", DistanceMeasure.Geo)]
    [InlineData("ATT", DistanceMeasure.Att)]
    public void LoadData_MeasuresCoordinatesByTheEdgeWeightTypeOfTheFile(string edgeWeightType, DistanceMeasure expected)
    {
        using var file = new TemporaryFile(
            $"NAME : two\nTYPE : TSP\nDIMENSION : 2\nEDGE_WEIGHT_TYPE : {edgeWeightType}\nNODE_COORD_SECTION\n2 5.5 3.25\n1 1 2\nEOF\n");

        var data = TsplibTspInstanceProvider.LoadData(file.Path);

        data.Name.ShouldBe("two");
        data.Dimension.ShouldBe(2);
        data.DistanceMeasure.ShouldBe(expected);
        data.Coordinates.ShouldBe(new[,] { { 1, 2 }, { 5.5, 3.25 } });
        data.ToCoordinatesData().DistanceMeasure.ShouldBe(expected);
    }

    [Fact]
    public void LoadData_KeepsTheDirectionsOfAnExplicitAsymmetricMatrix()
    {
        using var file = new TemporaryFile(
            "NAME : explicit\nTYPE : ATSP\nDIMENSION : 2\nEDGE_WEIGHT_TYPE : EXPLICIT\nEDGE_WEIGHT_FORMAT : FULL_MATRIX\nEDGE_WEIGHT_SECTION\n0 3\n8 0\nEOF\n");

        var data = TsplibTspInstanceProvider.LoadData(file.Path);

        data.DistanceMeasure.ShouldBe(DistanceMeasure.Direct);
        var distances = data.ToDistanceMatrixData();
        distances.GetDistance(0, 1).ShouldBe(3);
        distances.GetDistance(1, 0).ShouldBe(8);
        Should.Throw<InvalidOperationException>(data.ToCoordinatesData);
    }

    // Dropping the third coordinate of a 3D type would silently give wrong tour lengths.
    [Theory]
    [InlineData("EUC_3D", "EUC_3D")]
    [InlineData("MAN_3D", "MAN_3D")]
    [InlineData("MAX_3D", "MAX_3D")]
    [InlineData("XRAY1", "Xray1")]
    [InlineData("XRAY2", "Xray2")]
    [InlineData("SPECIAL", "Special")]
    public void LoadData_NamesTheUnsupportedEdgeWeightType(string edgeWeightType, string expectedName)
    {
        var message = LoadFailure($"NAME: test\nTYPE: TSP\nDIMENSION: 2\nEDGE_WEIGHT_TYPE: {edgeWeightType}\nNODE_COORD_SECTION\n1 0 0\n2 1 1\nEOF\n");

        message.ShouldBe($"The edge weight type {expectedName} is not supported.");
    }

    [Fact]
    public void LoadData_NamesTheInstanceWithoutAnEdgeWeightType()
    {
        var message = LoadFailure("NAME: test\nTYPE: TSP\nDIMENSION: 2\nNODE_COORD_SECTION\n1 0 0\n2 1 1\nEOF\n");

        message.ShouldBe("The TSP instance test does not specify an EDGE_WEIGHT_TYPE.");
    }

    [Fact]
    public void LoadData_NamesTheInstanceWithUnsupportedFixedEdges()
    {
        var message = LoadFailure("NAME: test\nTYPE: TSP\nDIMENSION: 2\nEDGE_WEIGHT_TYPE: EUC_2D\nNODE_COORD_SECTION\n1 0 0\n2 1 1\nFIXED_EDGES_SECTION\n1 2\n-1\nEOF\n");

        message.ShouldBe("The TSP instance test contains fixed edges, which are not supported.");
    }

    [Fact]
    public void LoadData_ReadsTheBestKnownTourAndQualityOnlyWhenGiven()
    {
        using var instance = new TemporaryFile(
            "NAME : three\nTYPE : TSP\nDIMENSION : 3\nEDGE_WEIGHT_TYPE : EUC_2D\nNODE_COORD_SECTION\n1 0 0\n2 3 0\n3 0 4\nEOF\n");
        using var tour = new TemporaryFile("NAME : three.opt\nTYPE : TOUR\nDIMENSION : 3\nTOUR_SECTION\n1 3 2 -1\nEOF\n");

        var withTour = TsplibTspInstanceProvider.LoadData(instance.Path, tour.Path, bestQuality: 12);
        var withoutTour = TsplibTspInstanceProvider.LoadData(instance.Path);

        withTour.BestKnownTour.ShouldBe([0, 2, 1]);
        withTour.BestKnownQuality.ShouldBe(12);
        withoutTour.BestKnownTour.ShouldBeNull();
        withoutTour.BestKnownQuality.ShouldBeNull();
    }

    // The parser keeps one line per COMMENT and adds a line break after each.
    [Theory]
    [InlineData("", "")]
    [InlineData("COMMENT :  29 cities \n", "29 cities")]
    [InlineData("COMMENT : 29 cities\nCOMMENT : (Groetschel)\n", "29 cities\n(Groetschel)")]
    public void LoadData_DescribesTheInstanceByItsComment(string comment, string expected)
    {
        using var file = new TemporaryFile($"NAME : one\n{comment}TYPE : TSP\nDIMENSION : 1\nEDGE_WEIGHT_TYPE : EUC_2D\nNODE_COORD_SECTION\n1 0 0\nEOF\n");

        TsplibTspInstanceProvider.LoadData(file.Path).Description.ReplaceLineEndings("\n").ShouldBe(expected);
    }

    private static string LoadFailure(string content)
    {
        using var file = new TemporaryFile(content);

        return Should.Throw<InvalidDataException>(() => TsplibTspInstanceProvider.LoadData(file.Path)).Message;
    }

    private sealed class TemporaryFile : IDisposable
    {
        public TemporaryFile(string content)
        {
            Path = System.IO.Path.GetTempFileName();
            File.WriteAllText(Path, content);
        }

        public string Path { get; }

        public void Dispose()
        {
            File.Delete(Path);
        }
    }
}
