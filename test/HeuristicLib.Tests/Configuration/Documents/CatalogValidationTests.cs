using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.RealVectors;

namespace HEAL.HeuristicLib.Tests.Configuration;

public sealed class CatalogValidationTests
{
    private static readonly ConfigurationCatalog Catalog =
        ConfigurationCatalog.Discover(typeof(GeneticAlgorithm<>).Assembly, typeof(CatalogValidationTests).Assembly)
            .Where((id, type) => type.Assembly == typeof(GeneticAlgorithm<>).Assembly || id.StartsWith("Review.", StringComparison.Ordinal));

    [Fact]
    public void OneMalformedDeclarationDoesNotHideTheOtherCandidates()
    {
        var report = Catalog.Validate();
        report.Diagnostics.Single().Location.Segments.ShouldBe([new ValidationSegment.Key("Review.Ambiguous")]);
        Catalog.Where((_, type) => type != typeof(Ambiguous)).Validate().IsValid.ShouldBeTrue();

        var slot = Catalog.Describe("GeneticAlgorithm").Bind<IAlgorithm<RealVector>>().Parameters["Mutator"];
        var matches = Catalog.FindCompatible(slot);

        matches.ShouldNotContain(match => match.Description.Id == "Review.Ambiguous");
        matches.ShouldContain(match => match.Description.Id == "RealVector.GaussianMutator");
    }

    [Fact]
    public void ASecondContractRemainsAnOptionUntilTheSlotIsRefined()
    {
        var counted = Catalog.Describe("CountedOperator");
        var open = Catalog.FindCompatible(counted.Parameters["ChildOperator"]);
        var bound = Catalog.FindCompatible(counted.Bind<IOperator<Mutation, RealVector>>().Parameters["ChildOperator"]);

        var undecided = open.Single(match => match.Description.Id == "Review.Dual");
        undecided.Compatibility.ShouldBe(ConfigurationCompatibility.Conditional);
        undecided.Reason.ShouldNotBeNull().Code.ShouldBe(ConfigurationCodes.AmbiguousBinding);
        bound.Single(match => match.Description.Id == "Review.Dual").Description.IsBound.ShouldBeTrue();
    }

    [Fact]
    public void AnOptionalStructWithoutABoxedDefaultDoesNotAdvertiseExplicitNull()
    {
        var description = Catalog.Describe("Review.Default");
        var parameter = description.Parameters["Positions"];
        parameter.IsRequired.ShouldBeFalse();
        parameter.IsNullable.ShouldBeFalse();
        // Reflection reports null for such a default, so it comes from an instance.
        (parameter.HasKnownDefault, parameter.DefaultValue).ShouldBe((true, default(CountOrFraction)));
        var draft = new ConfigurationDocument(new ConfigurationDefinition("Review.Default"));
        Catalog.Build<DefaultPositions>(draft).Positions.ShouldBe(default);
        description.ToJson().ShouldContain("\"defaultValue\":0");
    }

    [Fact]
    public void AnUnresolvedChildCanStillExcludeTypesThatViolateItsConstraint()
    {
        var slot = Catalog.Describe("Review.Constrained").Parameters["Inner"];

        var matches = Catalog.FindCompatible(slot);

        matches.Single(m => m.Description.Id == "RealVector.GaussianMutator").Compatibility.ShouldBe(ConfigurationCompatibility.Conditional);
        var violating = matches.Single(m => m.Description.Id == "TournamentSelector");
        violating.Compatibility.ShouldBe(ConfigurationCompatibility.Incompatible);
        violating.Reason.ShouldNotBeNull().Code.ShouldBe(ConfigurationCodes.IncompatibleType);
    }

    [Fact]
    public void AChildCanSupplyTheConcreteTypeOfAConstrainedParameter()
    {
        var original = new Constrained<GaussianMutator>(new GaussianMutator(1, 0.1));
        var document = Catalog.Export(original);

        Catalog.CheckBuild<IOperator<Mutation, RealVector>>(document).ThrowIfInvalid();
        Catalog.Build<IOperator<Mutation, RealVector>>(document).ShouldBe(original);
    }

    [Configuration("Review.Constrained")]
    public sealed record Constrained<T> : GaussianMutator where T : class, IOperator<Mutation, RealVector>
    {
        public Constrained(T inner) : base(1, 0.1)
        {
            Inner = inner;
        }

        public T Inner { get; init; }
        public static Parameter<Constrained<T>, T> InnerParameter { get; } =
            new(nameof(Inner), owner => owner.Inner, (owner, inner) => owner with { Inner = inner });

        public new static IReadOnlyList<IParameter> Parameters => [InnerParameter];
        public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), InnerParameter];
    }

    [Configuration("Review.Ambiguous")]
    public sealed record Ambiguous : GaussianMutator
    {
        public Ambiguous() : base(1, 0.1) { }
        public Ambiguous(double mutationStrength) : base(1, mutationStrength) { }
    }

    [Configuration("Review.Dual")]
    public sealed record Dual : GaussianMutator, IOperator<Crossover, RealVector>
    {
        public Dual() : base(1, 0.1) { }
    }

    [Configuration("Review.Default")]
    public sealed record DefaultPositions : GaussianMutator
    {
        public DefaultPositions(CountOrFraction positions = default) : base(positions, 0.1) { }
    }
}
