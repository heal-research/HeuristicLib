using HEAL.HeuristicLib.Algorithms;
using HEAL.HeuristicLib.Encodings.Permutations;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Problems.TravelingSalesman;
using HEAL.HeuristicLib.Random;

namespace HEAL.HeuristicLib.Tests.ApiUsageSpecs.Algorithms;

public class OffspringSelectionSpecs
{
    [Fact]
    public void FactoryAndConstructorFormsInferAndRetainTheSameConfiguration()
    {
        var problem = new TravelingSalesmanProblem();
        var recommended = OffspringSelectionGeneticAlgorithm.For(problem, populationSize: 20, maximumGenerations: 4);
        var explicitOperators = OffspringSelectionGeneticAlgorithm.Create(
            recommended.Creator, recommended.Crossover, recommended.Mutator,
            selector: recommended.Selector, evaluator: recommended.Evaluator,
            populationSize: 20, maximumGenerations: 4);
        var constructed = new OffspringSelectionGeneticAlgorithm<Permutation>
        {
            Creator = recommended.Creator,
            Crossover = recommended.Crossover,
            Mutator = recommended.Mutator,
            Selector = recommended.Selector,
            Evaluator = recommended.Evaluator,
            PopulationSize = 20,
            MaximumGenerations = 4,
            ComparisonFactor = 1
        };
        recommended.ShouldBe(explicitOperators);
        recommended.ShouldBe(constructed);
        OffspringSelectionGeneticAlgorithm.For(problem.SearchSpace, populationSize: 20)
            .Creator.ShouldBeOfType<RandomPermutationCreator>();
    }

    [Fact]
    public void ExternalImmutableScheduleWorksWithoutAControlInterface()
    {
        // Without required successes, every generation fills up at a pressure of one and the run lasts all generations.
        var problem = new TravelingSalesmanProblem();
        var algorithm = OffspringSelectionGeneticAlgorithm.For(problem,
            populationSize: 10, maximumGenerations: 3, successRatio: 0, maximumSelectionPressure: null,
            comparisonFactor: new StepFactor());
        var states = algorithm.RunStreaming(problem, RandomNumberGenerator.Create(7), cancellationToken: TestContext.Current.CancellationToken).ToList();

        states.Skip(1).Select(state => state.ComparisonFactor).ShouldBe([0.25, 0.75]);
    }

    [Fact]
    public void FixedAndRampedSettingsRemainOneConfigurationProperty()
    {
        var problem = new TravelingSalesmanProblem();
        var algorithm = OffspringSelectionGeneticAlgorithm.For(problem, comparisonFactor: 1);
        var fixedFactor = algorithm with { ComparisonFactor = 0.8, MaximumGenerations = null };
        var derivedRamp = algorithm with { ComparisonFactor = new LinearComparisonFactor(0, 1) };
        var explicitRamp = algorithm with { ComparisonFactor = new LinearComparisonFactor(0, 1, Generations: 200), MaximumGenerations = null };
        fixedFactor.ComparisonFactor.GetValue(0, null).ShouldBe(0.8);
        derivedRamp.ComparisonFactor.GetValue(0, 999).ShouldBe(0);
        explicitRamp.ComparisonFactor.GetValue(199, null).ShouldBe(1);
    }

    [Fact]
    public void AConfiguredFactorExposesItsSettingsForVariation()
    {
        var algorithm = OffspringSelectionGeneticAlgorithm.For(new TravelingSalesmanProblem(), comparisonFactor: 0.8);
        algorithm.ComparisonFactor.ShouldBe(new FixedComparisonFactor(0.8));

        var ramp = new LinearComparisonFactor(0, 1);
        var softerRamps = new[] { 0.8, 0.9 }.Select(end => algorithm with { ComparisonFactor = ramp with { End = end } }).ToList();

        softerRamps.Select(variant => variant.ComparisonFactor).ShouldBe([new LinearComparisonFactor(0, 0.8), new LinearComparisonFactor(0, 0.9)]);
        softerRamps[0].ComparisonFactor.ShouldBeOfType<LinearComparisonFactor>().End.ShouldBe(0.8);
    }

    private sealed record StepFactor : ComparisonFactor
    {
        public override double GetValue(int generation, int? maximumOffspringGenerations) => generation == 0 ? 0.25 : 0.75;
    }
}
