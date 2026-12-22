using HEAL.HeuristicLib.Problems.TravelingSalesman;

namespace HEAL.HeuristicLib.Tests.Problems;

public sealed class TsplibTspInstanceProviderTests
{
    [Theory]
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

    private static string LoadFailure(string content)
    {
        var path = Path.GetTempFileName();
        try
        {
            File.WriteAllText(path, content);
            return Should.Throw<InvalidDataException>(() => TsplibTspInstanceProvider.LoadData(path)).Message;
        }
        finally
        {
            File.Delete(path);
        }
    }
}
