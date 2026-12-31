using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.RealVectors;

namespace HEAL.HeuristicLib.Tests.Configuration;

// Strategies such as criteria, aggregators and comparison factors are configurations, so other assemblies can add their own.
public sealed class ValueStrategyTests
{
    private static readonly ConfigurationCatalog Catalog = ConfigurationCatalog
        .Discover(typeof(GeneticAlgorithm<>).Assembly, typeof(ValueStrategyTests).Assembly)
        .Where((id, type) => type.Assembly == typeof(GeneticAlgorithm<>).Assembly || id == "Strategy.Tolerance");

    [Fact]
    public void ACustomCriterionIsOfferedNextToTheBuiltInOnes()
    {
        Catalog.FindCompatible(typeof(IImprovementCriterion))
            .Where(match => match.Compatibility == ConfigurationCompatibility.Compatible)
            .Select(match => match.Description.Id)
            .ShouldBe(
            [
                "DefaultImprovementCriterion", "DominanceCriterion", "MinimumImprovementCriterion", "MinimumRelativeImprovementCriterion",
                "NotWorseCriterion", "Strategy.Tolerance", "StrictlyBetterCriterion"
            ], ignoreOrder: true);
    }

    [Fact]
    public void ACustomCriterionSurvivesSavingAndLoading()
    {
        var refiner = new ImprovementCheckingOperator<Refinement, RealVector>(new NoChangeRefiner<RealVector>()) { Criterion = new Tolerance(0.25) };

        var loaded = Catalog.Build<IOperator<Refinement, RealVector>>(ConfigurationJson.Read(ConfigurationJson.Write(Catalog.Export(refiner))));

        loaded.ShouldBe(refiner);
    }

    [Fact]
    public void AStrategySettingIsReachedByPath()
    {
        var refiner = new ImprovementCheckingOperator<Refinement, RealVector>(new NoChangeRefiner<RealVector>()) { Criterion = new Tolerance(0.25) };

        refiner.WithParameterValue("Criterion.Allowed", 0.5).Criterion.ShouldBe(new Tolerance(0.5));
        refiner.Criterion.ShouldBe(new Tolerance(0.25));
    }

    [Fact]
    public void ACacheTakesItsKeyTypeFromTheSelector()
    {
        var cache = new CachingEvaluator<RealVector, RealVector>(new ProblemEvaluator<RealVector>(), CacheKeySelection<RealVector>.Identity) { SizeLimit = 10 };

        var document = Catalog.Export(cache);

        Catalog.Build<IOperator<Evaluation, RealVector>>(document).ShouldBe(cache);
    }

    [Configuration("Strategy.Tolerance")]
    public sealed record Tolerance(double Allowed) : IImprovementCriterion
    {
        public static Parameter<Tolerance, double> AllowedParameter { get; } =
            new(nameof(Allowed), static criterion => criterion.Allowed, static (criterion, value) => criterion with { Allowed = value });

        public static IReadOnlyList<IParameter> Parameters { get; } = [AllowedParameter];

        public IReadOnlyList<IParameter> GetParameters() => Parameters;

        public bool IsImprovement(ObjectiveVector refined, ObjectiveVector original, ObjectiveDirections objectiveDirections)
        {
            return refined[0] <= original[0] + Allowed;
        }
    }
}
