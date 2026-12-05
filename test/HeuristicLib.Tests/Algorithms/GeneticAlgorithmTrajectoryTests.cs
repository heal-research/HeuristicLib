using HEAL.HeuristicLib.Tests.Algorithms.Fixtures;

namespace HEAL.HeuristicLib.Tests.Algorithms;

public sealed class GeneticAlgorithmTrajectoryTests
{
    // Baselines cover every candidate and quality in each retained generation.
    // The recommended defaults baseline includes the edge recombination and segment sampling corrections.
    // Every baseline was captured with the PCG64-DXSM default engine.
    [Theory]
    [InlineData("recommendedDefaults", "5AD449A586F37CBC375D653C25CFB0348E87BD6F2E6D14D32AD3220BB4F9E71A")]
    [InlineData("defaults", "CF1809F5D506DDB7277ADC7A9A116FF1DE8A9479FB1AE3003C3751F2265FE737")]
    [InlineData("seed7", "7327408E1B9D6BB436DB4711CAC7B4BA39497A6E0CBAA00210B4A50FB1B53CCD")]
    [InlineData("seed42", "0D62C7235F663C37283D1BC5F7C9EAF9A788FA206C987676AE682E281206EB7E")]
    [InlineData("rate0", "CB91643E057DECA43DE29C00B4A8F37C343C1AC1D6E167BE63E701DC325E5CCE")]
    [InlineData("rate1", "B859F733218F913B3F7972BED28C443233DD9DD013AD0416D3496C50A5526E14")]
    [InlineData("rateNaN", "CB91643E057DECA43DE29C00B4A8F37C343C1AC1D6E167BE63E701DC325E5CCE")]
    [InlineData("zeroLimit", "4F53CDA18C2BAA0C0354BB5F9A3ECBE5ED12AB4D8E11BA873C2F11161202B945")]
    [InlineData("negativeLimit", "4F53CDA18C2BAA0C0354BB5F9A3ECBE5ED12AB4D8E11BA873C2F11161202B945")]
    [InlineData("unlimited", "C2A74647C9C1EF496DE16941BBD126E60C2A5A8A4BA32D7CCD60BF0A9CCC1431")]
    public async Task GeneticAlgorithm_PreservesEveryCapturedGeneration(string scenario, string baseline) =>
        (await GeneticAlgorithmTrajectoryScenarios.CaptureAsync(scenario)).ShouldBe(baseline);
}
