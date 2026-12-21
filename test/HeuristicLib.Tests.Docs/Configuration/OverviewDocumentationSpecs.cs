#region overview-imports
using HEAL.HeuristicLib.Algorithms;
using HEAL.HeuristicLib.Encodings.RealVectors;
#endregion overview-imports
using HEAL.HeuristicLib.Configuration;

namespace HEAL.HeuristicLib.Tests.Docs.Configuration;

public sealed class OverviewDocumentationSpecs
{
    [Fact]
    public void AnEditorChangesOneSettingWithoutChangingTheOriginalSearch()
    {
        #region overview-typed
        var algorithm = GeneticAlgorithm.Create(
            new UniformDistributedCreator(),
            new DiscreteCrossover(),
            new GaussianMutator(1, 0.1));
        #endregion overview-typed

        #region overview-with
        var stronger = algorithm with { Mutator = new GaussianMutator(1, 0.25) };
        #endregion overview-with

        #region overview-edit
        var catalog = ConfigurationCatalog.Discover(typeof(GeneticAlgorithm<>).Assembly);
        var draft = catalog.Export(algorithm);
        var edited = draft.WithParameterValue("Mutator.MutationStrength", 0.25);

        var restored = catalog.Build<GeneticAlgorithm<RealVector>>(edited);
        #endregion overview-edit

        algorithm.Mutator.ShouldBeOfType<GaussianMutator>().MutationStrength.ShouldBe(0.1);
        restored.Mutator.ShouldBeOfType<GaussianMutator>().MutationStrength.ShouldBe(0.25);
        restored.ShouldBe(stronger);
    }
}
