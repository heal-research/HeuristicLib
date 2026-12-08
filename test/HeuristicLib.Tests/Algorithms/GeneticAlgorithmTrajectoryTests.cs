using HEAL.HeuristicLib.Tests.Algorithms.Fixtures;

namespace HEAL.HeuristicLib.Tests.Algorithms;

public sealed class GeneticAlgorithmTrajectoryTests
{
    // Baselines cover every candidate and quality in each retained generation.
    // The recommended defaults baseline includes the edge recombination and segment sampling corrections.
    // Every baseline was captured with the PCG64-DXSM default engine and a random stream per operator call.
    [Theory]
    [InlineData("recommendedDefaults", "1784BCD93841EF414741564823AF0E1C35AA624A25264496C5D637AB41E15631")]
    [InlineData("defaults", "5CFD02007B3BD7B03BFD83B5E0645126E896F009B2031633057CC387B93E4D44")]
    [InlineData("seed7", "56D0B4AF02C04D7E27012B805F7D44EBB20133C4D618CD2AD9865B4A40937733")]
    [InlineData("seed42", "6898C66A58D7B2326E5CC8993CAB90704E19C43374D67AC030779BD5BB81945D")]
    [InlineData("rate0", "7E0507A29A1F6FE43037E641874876AE97B5D8EFE065D991B0AB39B28425F96A")]
    [InlineData("rate1", "8B0FB469C6F2E179C15D54C7A08856C78B7DFA0625B86C63A914219B3FC44B06")]
    [InlineData("rateNaN", "7E0507A29A1F6FE43037E641874876AE97B5D8EFE065D991B0AB39B28425F96A")]
    [InlineData("zeroLimit", "4F53CDA18C2BAA0C0354BB5F9A3ECBE5ED12AB4D8E11BA873C2F11161202B945")]
    [InlineData("negativeLimit", "4F53CDA18C2BAA0C0354BB5F9A3ECBE5ED12AB4D8E11BA873C2F11161202B945")]
    [InlineData("unlimited", "40027A4410FAF87D5F67C501329163B67A5BD30309E7A14D6B5866EC42F003BA")]
    public async Task GeneticAlgorithm_PreservesEveryCapturedGeneration(string scenario, string baseline) =>
        (await GeneticAlgorithmTrajectoryScenarios.CaptureAsync(scenario)).ShouldBe(baseline);
}
