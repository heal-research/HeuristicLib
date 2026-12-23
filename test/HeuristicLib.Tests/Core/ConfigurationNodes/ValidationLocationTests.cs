namespace HEAL.HeuristicLib.Tests.Core.ConfigurationNodes;

// How a location reads, which the guides document: names, indices and keys stay distinguishable whatever a key contains.
public class ValidationLocationTests
{
    public static TheoryData<string, ValidationSegment[], string> Locations => new()
    {
        { "empty: the validated configuration itself", [], "" },
        { "names and an index", [Name("root"), Name("Mutator"), Name("ChildOperators"), Index(0)], "root.Mutator.ChildOperators[0]" },
        { "a key with punctuation stays one key", [Name("definitions"), Key("mutation.v2"), Name("MutationStrength")], "definitions[\"mutation.v2\"].MutationStrength" },
        { "a key of digits is not an index", [Name("Field"), Key("0")], "Field[\"0\"]" },
        { "a key alone, as a catalog entry", [Key("RealVector.GaussianMutator")], "[\"RealVector.GaussianMutator\"]" },
        { "quotes, backslashes and control characters are escaped", [Key("a\"]\\.b\n")], "[\"a\\\"]\\\\.b\\u000a\"]" },
        { "a name that is no identifier is quoted", [Name("root"), Name("Mutation Strength")], "root.\"Mutation Strength\"" },
        { "an index after a key", [Name("definitions"), Key("list"), Name("Items"), Index(12)], "definitions[\"list\"].Items[12]" }
    };

    [Theory]
    [MemberData(nameof(Locations))]
    public void ALocationReadsAsItsSegments(string rule, ValidationSegment[] segments, string text)
    {
        _ = rule;
        var location = new ValidationLocation(segments.ToValueArray());

        location.ToString().ShouldBe(text);
        new ValidationDiagnostic("any", location, "message").Path.ShouldBe(text);
    }

    // index: rejected for -1; accepted from 0
    [Fact]
    public void AnIndexIsNotNegative()
    {
        Should.Throw<ArgumentOutOfRangeException>(() => new ValidationSegment.Index(-1));
        new ValidationSegment.Index(0).Value.ShouldBe(0);
    }

    [Fact]
    public void ADiagnosticReadsAsItsPathAndMessage()
    {
        new ValidationDiagnostic(ValidationCodes.InvalidSetting, new ValidationLocation([Name("Limit")]), "must be positive").ToString()
            .ShouldBe("Limit: must be positive");
        new ValidationDiagnostic(ValidationCodes.InvalidConfiguration, new ValidationLocation([]), "Limited needs a problem").ToString()
            .ShouldBe("Limited needs a problem");
    }

    private static ValidationSegment Name(string name) => new ValidationSegment.Name(name);

    private static ValidationSegment Index(int index) => new ValidationSegment.Index(index);

    private static ValidationSegment Key(string key) => new ValidationSegment.Key(key);
}
