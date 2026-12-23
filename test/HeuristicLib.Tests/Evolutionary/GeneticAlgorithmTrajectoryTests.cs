using HEAL.HeuristicLib.Tests.Evolutionary.Fixtures;

namespace HEAL.HeuristicLib.Tests.Evolutionary;

public sealed class GeneticAlgorithmTrajectoryTests
{
    // Baselines cover every candidate and quality in each retained generation.
    // The recommended defaults baseline includes the edge recombination and segment sampling corrections.
    // Every baseline was captured with the PCG64-DXSM default engine and a random stream per operator call.
    [Theory]
    [InlineData("recommendedDefaults", "4761084E32342208F70545375A60E21DE6613B1483DD4D2014223CA620F5BB6A")]
    [InlineData("defaults", "5E1B4BB350FD91FB3E06205BF594AB8D731B9984526DDDEE745C54EA6D671287")]
    [InlineData("seed7", "661868858782C27799142456352E88DC2904744A0418A8B6F0AFD06EA8B84C69")]
    [InlineData("seed42", "0ADFF2F17EF0144B50E8DF18A207694B464DF6D8116CF45B0CC787481DF2F26B")]
    [InlineData("rate0", "1B79CCCA01E4F20F0F073BF761A5533109A6C76C1FC0F2A7412A3877CF538BEA")]
    [InlineData("rate1", "C5DF61D822CFCC4BEE281244B56719407717157B7CD3AB6966DDD3DB621F5873")]
    [InlineData("rateNaN", "1B79CCCA01E4F20F0F073BF761A5533109A6C76C1FC0F2A7412A3877CF538BEA")]
    [InlineData("zeroLimit", "4F53CDA18C2BAA0C0354BB5F9A3ECBE5ED12AB4D8E11BA873C2F11161202B945")]
    [InlineData("negativeLimit", "4F53CDA18C2BAA0C0354BB5F9A3ECBE5ED12AB4D8E11BA873C2F11161202B945")]
    [InlineData("unlimited", "3552EB07573FFDE500FD69CECCA20D35C6F2FAFAA992ADDFD7EE5F90D3B5818E")]
    public async Task GeneticAlgorithm_PreservesEveryCapturedGeneration(string scenario, string baseline) =>
        (await GeneticAlgorithmTrajectoryScenarios.CaptureAsync(scenario)).ShouldBe(baseline);
}
