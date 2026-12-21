using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Encodings.RealVectors;

namespace HEAL.HeuristicLib.Tests.Configuration;

/// <summary>A constructor argument initializes the declared parameter of its own name, or the one its attribute names.</summary>
public sealed class ConstructorMappingTests
{
    private static readonly ConfigurationCatalog Catalog =
        ConfigurationCatalog.Discover(typeof(GeneticAlgorithm<>).Assembly, typeof(ConstructorMappingTests).Assembly)
            .Where((id, type) => type.Assembly == typeof(GeneticAlgorithm<>).Assembly || id.StartsWith("Mapping.", StringComparison.Ordinal));

    [Fact]
    public void AMappedChildKeepsTheArgumentNameAndRoundTrips()
    {
        var child = Catalog.Describe("Mapping.Pairs").Parameters["ChildOperator"];
        var original = new MappedPairs(new TournamentSelector<RealVector>(3));
        var document = Catalog.Export(original);

        child.ConstructorArgument.ShouldNotBeNull().Name.ShouldBe("pairSource");
        child.IsRequired.ShouldBeTrue();
        Catalog.CheckBuild<IOperator<Selection, RealVector>>(document).ThrowIfInvalid();
        Catalog.Build<IOperator<Selection, RealVector>>(document).ShouldBe(original);
    }

    [Fact]
    public void ASettingIsMappedLikeAChild()
    {
        var strength = Catalog.Describe("Mapping.Strength").Parameters["MutationStrength"];
        var document = new ConfigurationDocument(new ConfigurationDefinition("Mapping.Strength", [("MutationStrength", 0.3)]));

        strength.ConstructorArgument.ShouldNotBeNull().Name.ShouldBe("sigma");
        strength.IsRequired.ShouldBeTrue();
        Catalog.Build<IOperator<Mutation, RealVector>>(document).ShouldBeOfType<MappedStrength>().MutationStrength.ShouldBe(0.3);
    }

    // Without the attribute, a child-prefixed argument name matches no declared parameter, so no constructor fits.
    // With it, the named parameter must exist and the argument must be able to receive its value.
    [Theory]
    [InlineData("Mapping.Unmapped", "found 0")]
    [InlineData("Mapping.Undeclared", "sigma: [ConfigurationArgument] names 'Sigma'")]
    [InlineData("Mapping.Mismatched", "sigma: [ConfigurationArgument] names 'MutationStrength' of type Double, which String cannot receive")]
    public void AnArgumentWithoutAParameterIsReportedForItsEntry(string id, string reason)
    {
        var diagnostic = Catalog.Where((entry, _) => entry == id).Validate().Diagnostics.ShouldHaveSingleItem();

        diagnostic.Path.ShouldBe(id);
        diagnostic.Message.ShouldContain(reason);
    }

    // Core wrappers keep argument names that say what they hold, also where no catalog exposes them yet.
    [Theory]
    [InlineData(typeof(PipelineMutator<RealVector>), "ChildOperators", "childMutators")]
    [InlineData(typeof(PipelineRefiner<RealVector>), "ChildOperators", "childRefiners")]
    [InlineData(typeof(PipelineInterceptor<RealVector, PopulationState<RealVector>>), "ChildOperators", "childInterceptors")]
    [InlineData(typeof(AllTerminator<RealVector>), "ChildOperators", "childTerminators")]
    [InlineData(typeof(AnyTerminator<RealVector>), "ChildOperators", "childTerminators")]
    [InlineData(typeof(IteratedRefiner<RealVector>), "ChildOperator", "childRefiner")]
    [InlineData(typeof(CachingEvaluator<RealVector>), "ChildOperator", "childEvaluator")]
    [InlineData(typeof(LimitEvaluator<RealVector>), "ChildOperator", "childEvaluator")]
    [InlineData(typeof(RelativeQualityEvaluator<RealVector>), "ChildOperator", "childEvaluator")]
    [InlineData(typeof(RepeatingEvaluator<RealVector>), "ChildOperator", "childEvaluator")]
    [InlineData(typeof(DistinctParentPairsSelector<RealVector>), "ChildOperator", "childSelector")]
    [InlineData(typeof(OrderedParentPairsSelector<RealVector>), "ChildOperator", "childSelector")]
    public void ACoreWrapperMapsItsChildToItsOwnArgumentName(Type type, string key, string argument)
    {
        var description = new ConfigurationDescription(type.Name, type, new ConfigurationSettings());

        description.Parameters[key].ConstructorArgument.ShouldNotBeNull().Name.ShouldBe(argument);
    }

    [Configuration("Mapping.Pairs")]
    public sealed record MappedPairs : OrderedParentPairsSelector<RealVector>
    {
        public MappedPairs([ConfigurationArgument(nameof(ChildOperator))] IOperator<Selection, RealVector> pairSource) : base(pairSource) { }
    }

    [Configuration("Mapping.Unmapped")]
    public sealed record UnmappedPairs : OrderedParentPairsSelector<RealVector>
    {
        public UnmappedPairs(IOperator<Selection, RealVector> childSelector) : base(childSelector) { }
    }

    [Configuration("Mapping.Strength")]
    public sealed record MappedStrength : GaussianMutator
    {
        public MappedStrength([ConfigurationArgument(nameof(MutationStrength))] double sigma) : base(1, sigma) { }
    }

    [Configuration("Mapping.Undeclared")]
    public sealed record UndeclaredStrength : GaussianMutator
    {
        public UndeclaredStrength([ConfigurationArgument("Sigma")] double sigma) : base(1, sigma) { }
    }

    [Configuration("Mapping.Mismatched")]
    public sealed record MismatchedStrength : GaussianMutator
    {
        public MismatchedStrength([ConfigurationArgument(nameof(MutationStrength))] string sigma) : base(1, sigma.Length) { }
    }
}
