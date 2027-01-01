using System.Diagnostics.CodeAnalysis;
using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.RealVectors;

namespace HEAL.HeuristicLib.Tests.Configuration;

// A constructor argument initializes the declared parameter of its own name, or the one its attribute names.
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

        diagnostic.Code.ShouldBe(ConfigurationCodes.InvalidDeclaration);
        diagnostic.Location.Segments.ShouldBe([new ValidationSegment.Key(id)]);
        diagnostic.Message.ShouldContain(reason);
    }

    // A list parameter and an argument for one element share the element type. Neither can receive the other's value.
    [Theory]
    [InlineData("Mapping.ListForOne")]
    [InlineData("Mapping.OneForList")]
    public void AListAndASingleValueDoNotInitializeEachOther(string id)
    {
        Catalog.Where((entry, _) => entry == id).Validate().Diagnostics.ShouldHaveSingleItem()
            .Message.ShouldBe($"'{id}' needs one unambiguous constructor, found 0.");
    }

    [Fact]
    public void AConvenienceConstructorForOneElementIsNotAmbiguous()
    {
        var original = new Group([new Group([]), new Group([])]);

        Catalog.Where((entry, _) => entry == "Mapping.Group").Validate().Diagnostics.ShouldBeEmpty();
        Catalog.Build<Group>(Catalog.Export(original)).ShouldBe(original);
    }

    // An argument's attributes can accept more or less than its type.
    [Fact]
    public void AnArgumentStatesWhetherItAcceptsNull()
    {
        var inputs = Catalog.Describe("Mapping.Labels").Parameters;

        (inputs["Accepting"].IsRequired, inputs["Accepting"].IsNullable).ShouldBe((true, true));
        (inputs["Rejecting"].IsRequired, inputs["Rejecting"].IsNullable).ShouldBe((true, false));
    }

    // Core wrappers name each child argument after the slot it initializes, also where no catalog exposes them yet.
    [Theory]
    [InlineData(typeof(PipelineOperator<Mutation, RealVector>), "ChildOperators", "childOperators")]
    [InlineData(typeof(PipelineOperator<Refinement, RealVector>), "ChildOperators", "childOperators")]
    [InlineData(typeof(PipelineOperator<Interception<PopulationState<RealVector>>, RealVector>), "ChildOperators", "childOperators")]
    [InlineData(typeof(AllTerminator<RealVector>), "ChildOperators", "childOperators")]
    [InlineData(typeof(AnyTerminator<RealVector>), "ChildOperators", "childOperators")]
    [InlineData(typeof(IteratedOperator<Refinement, RealVector>), "ChildOperator", "childOperator")]
    [InlineData(typeof(CachingEvaluator<RealVector>), "ChildOperator", "childOperator")]
    [InlineData(typeof(LimitEvaluator<RealVector>), "ChildOperator", "childOperator")]
    [InlineData(typeof(RelativeQualityEvaluator<RealVector>), "ChildOperator", "childOperator")]
    [InlineData(typeof(RepeatingEvaluator<RealVector>), "ChildOperator", "childOperator")]
    [InlineData(typeof(DistinctParentPairsSelector<RealVector>), "ChildOperator", "childOperator")]
    [InlineData(typeof(OrderedParentPairsSelector<RealVector>), "ChildOperator", "childOperator")]
    public void ACoreWrapperNamesItsChildArgumentAfterItsSlot(Type type, string key, string argument)
    {
        var description = new ConfigurationDescription(type.Name, type, new ConfigurationSettings(), new Dictionary<string, Type>());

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

    [Configuration("Mapping.ListForOne")]
    public sealed record ListForOne(IConfigurationNode Members) : IConfigurationNode
    {
        public static ListParameter<ListForOne, IConfigurationNode> MembersParameter { get; } =
            new(nameof(Members), static owner => [owner.Members], static (owner, value) => owner with { Members = value[0] });

        public static IReadOnlyList<IParameter> Parameters { get; } = [MembersParameter];

        public IReadOnlyList<IParameter> GetParameters() => Parameters;
    }

    [Configuration("Mapping.OneForList")]
    public sealed record OneForList(IReadOnlyList<int> Count) : IConfigurationNode
    {
        public static SettingParameter<OneForList, int> CountParameter { get; } =
            new(nameof(Count), static owner => owner.Count[0], static (owner, value) => owner with { Count = [value] });

        public static IReadOnlyList<IParameter> Parameters { get; } = [CountParameter];

        public IReadOnlyList<IParameter> GetParameters() => Parameters;
    }

    [Configuration("Mapping.Labels")]
    public sealed record Labels : IConfigurationNode
    {
        public Labels([AllowNull] string accepting, [DisallowNull] string? rejecting)
        {
            Accepting = accepting ?? "";
            Rejecting = rejecting;
        }

        public string Accepting { get; init; }

        public string? Rejecting { get; init; }

        public static SettingParameter<Labels, string> AcceptingParameter { get; } =
            new(nameof(Accepting), static labels => labels.Accepting, static (labels, value) => labels with { Accepting = value });

        public static SettingParameter<Labels, string?> RejectingParameter { get; } =
            new(nameof(Rejecting), static labels => labels.Rejecting, static (labels, value) => labels with { Rejecting = value }) { IsNullable = true };

        public static IReadOnlyList<IParameter> Parameters { get; } = [AcceptingParameter, RejectingParameter];

        public IReadOnlyList<IParameter> GetParameters() => Parameters;
    }

    [Configuration("Mapping.Group")]
    public sealed record Group : IConfigurationNode
    {
        public Group(IConfigurationNode members) : this([members]) { }

        public Group(IReadOnlyList<IConfigurationNode> members)
        {
            Members = members.ToValueArray();
        }

        public ValueArray<IConfigurationNode> Members { get; init; }

        public static ListParameter<Group, IConfigurationNode> MembersParameter { get; } =
            new(nameof(Members), static group => group.Members, static (group, value) => group with { Members = value.ToValueArray() });

        public static IReadOnlyList<IParameter> Parameters { get; } = [MembersParameter];

        public IReadOnlyList<IParameter> GetParameters() => Parameters;
    }
}
