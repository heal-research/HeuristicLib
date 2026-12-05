using HEAL.HeuristicLib.Tests.Algorithms.Fixtures;

namespace HEAL.HeuristicLib.Tests.Algorithms;

public sealed class GeneticAlgorithmTrajectoryTests
{
    // Baselines cover every candidate and quality in each retained generation.
    // The recommended defaults baseline includes the edge recombination and segment sampling corrections.
    // The other baselines follow the engines' raw 64-bit draws.
    [Theory]
    [InlineData("recommendedDefaults", "F63C79B2805D3C1ED10CFE5A4B4527A1FB81EC07B4285D723347CCC8677B27E1")]
    [InlineData("defaults", "42FB1FD0A496AE6BEC4CF5FC9D94658ED6C5DF46E96B8B019D10F39E3363FF98")]
    [InlineData("seed7", "78C1CA0353C4776EBCDD3EDB85E78443374A4E84E7C128ACD2338941DA2E3C1C")]
    [InlineData("seed42", "6292D63FECC07DCC069B2C811D1130D4570CDFF548AD1B5BEEE1A4AE56A51480")]
    [InlineData("rate0", "3C4C6F2E498EC2AB74525F58644C4B36E543C0FD5E3678D1E9BCE999FD5690F8")]
    [InlineData("rate1", "63F6BC9174B57CD14C736731DE66BD3E95EDE9CA4E53E38C3FD08C81F697996B")]
    [InlineData("rateNaN", "3C4C6F2E498EC2AB74525F58644C4B36E543C0FD5E3678D1E9BCE999FD5690F8")]
    [InlineData("zeroLimit", "4F53CDA18C2BAA0C0354BB5F9A3ECBE5ED12AB4D8E11BA873C2F11161202B945")]
    [InlineData("negativeLimit", "4F53CDA18C2BAA0C0354BB5F9A3ECBE5ED12AB4D8E11BA873C2F11161202B945")]
    [InlineData("unlimited", "BAB20ECDED41344C01DBAEDD8596EE42FA33DC5151AC1C654C49096E4F31429B")]
    public async Task GeneticAlgorithm_PreservesEveryCapturedGeneration(string scenario, string baseline) =>
        (await GeneticAlgorithmTrajectoryScenarios.CaptureAsync(scenario)).ShouldBe(baseline);
}
