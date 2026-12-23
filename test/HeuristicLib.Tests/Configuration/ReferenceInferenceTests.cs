using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Tests.TestSupport;
using static HEAL.HeuristicLib.Tests.Configuration.DraftSlotTests;
using Value = HEAL.HeuristicLib.Configuration.ConfigurationValue;

namespace HEAL.HeuristicLib.Tests.Configuration;

// The uses of a named definition determine its type. That type in turn closes the owners that refer to it.
public sealed class ReferenceInferenceTests
{
    private static readonly ConfigurationCatalog Catalog =
        ConfigurationCatalog.Discover(typeof(GeneticAlgorithm<>).Assembly, typeof(ReferenceInferenceTests).Assembly)
            .Where((id, _) => id is "Counter" or "TournamentSelector" or "Review.Constrained"
                || id.StartsWith("Draft.", StringComparison.Ordinal) || id.StartsWith("Inference.", StringComparison.Ordinal));

    private static readonly ConfigurationDefinition Int = new("Draft.IntRole");
    private static readonly ConfigurationDefinition Text = new("Draft.TextRole");
    private static readonly ConfigurationDefinition Generic = new("Draft.GenericRole");
    private static readonly Value X = new Value.Reference("x");
    private static readonly Value Y = new Value.Reference("y");

    [Fact]
    public void AnOwnerVisitedBeforeTheTypingUseIsBoundAgain()
    {
        // The first holder stays open until the second one types x.
        var document = Document(Shelf(Holder(X), Holder(X, Int)), ("x", Generic));

        var shelf = Build<Shelf>(document);

        var first = shelf.Items[0].ShouldBeOfType<Holder<int>>();
        first.Main.ShouldBeOfType<GenericRole<int>>();
        shelf.Items[1].ShouldBeOfType<Holder<int>>().Main.ShouldBeSameAs(first.Main);
    }

    [Fact]
    public void ATypedDefinitionTypesFurtherDefinitions()
    {
        // x is typed first. Only then does the first holder type y.
        var document = Document(Shelf(Holder(X, Y), Holder(X, Int)), ("x", Generic), ("y", Generic));

        Build<Shelf>(document).Items[0].ShouldBeOfType<Holder<int>>().Hint.ShouldBeOfType<GenericRole<int>>();
    }

    [Fact]
    public void ADefinitionThatNoUseCanTypeTakesItsOwnType()
    {
        // The text slot matches the sized role but violates its constraint, so only the int child types x.
        var document = Document(Holder(X), ("x", new ConfigurationDefinition("Inference.Sized", [("Main", Int)])));

        var diagnostic = Check<IRole<string>>(document).ShouldHaveSingleItem();

        diagnostic.Path.ShouldBe("root.Main");
        diagnostic.Message.ShouldStartWith("'x' does not fit");
    }

    [Fact]
    public void ConflictingUsesAreReportedAtTheDefinitionWithoutPreferringTheFirst()
    {
        var document = Document(Shelf(Holder(X, Int), Holder(X, Text)), ("x", Generic));

        var diagnostic = Check<Shelf>(document).ShouldHaveSingleItem();

        diagnostic.ShouldReport(ConfigurationCodes.IncompatibleType, "definitions[\"x\"]",
            "Its uses require different types: GenericRole<Int32>, GenericRole<String>.");
    }

    // The slot of the constrained owner is its type argument, so a counter could bind it although it is no mutator.
    [Fact]
    public void AReferencedChildThatDoesNotFitSuppliesNoTypeArgument()
    {
        var document = Document(new ConfigurationDefinition("Review.Constrained", [("Inner", X)]), ("x", new ConfigurationDefinition("Counter")));

        var diagnostic = Check<IOperator<Mutation, RealVector>>(document).ShouldHaveSingleItem();

        diagnostic.Path.ShouldBe("root.Inner");
        diagnostic.Message.ShouldStartWith("'x' does not fit");
    }

    // No use can supply the candidate of a selector in a role slot. The misfit already explains that.
    [Fact]
    public void AMisfitExplainsWhyTheDefinitionStaysUnresolved()
    {
        var selector = new ConfigurationDefinition("TournamentSelector", [("TournamentSize", 3)]);

        Check<IRole<int>>(Document(Holder(X), ("x", selector))).ShouldHaveSingleItem().Path.ShouldBe("root.Main");
        // Without a misfit, the unresolved argument is the finding.
        Check<Shelf>(Document(Shelf(X), ("x", selector))).ShouldHaveSingleItem()
            .ShouldReport(ConfigurationCodes.UnresolvedType, "definitions[\"x\"]", "Cannot infer TCandidate for 'TournamentSelector'.");
    }

    [Fact]
    public void AnArgumentThatSeveralBindingsWouldFillIsAmbiguous()
    {
        // A nested role of lists has the contract that the slot names, and so has one of integers.
        Check<IRole<List<int>>>(Document(new ConfigurationDefinition("Inference.NestedRole"))).ShouldHaveSingleItem()
            .ShouldReport(ConfigurationCodes.AmbiguousBinding, "root", "Cannot infer T for 'Inference.NestedRole'. Multiple bindings match the slot.");
        // Its child would let the holder be one of integers or one of texts.
        Check<Shelf>(Document(Shelf(Holder(new ConfigurationDefinition("Inference.DualRole"))))).ShouldHaveSingleItem()
            .ShouldReport(ConfigurationCodes.AmbiguousBinding, "root.Items[0]", "Cannot infer T for 'Draft.Holder'. Its Main fits in more than one way.");
    }

    private static ValueArray<ValidationDiagnostic> Check<T>(ConfigurationDocument document) where T : class, IConfigurationNode
    {
        return Catalog.CheckBuild<T>(document).Diagnostics;
    }

    private static T Build<T>(ConfigurationDocument document) where T : class, IConfigurationNode
    {
        Check<T>(document).ShouldBeEmpty();
        return Catalog.Build<T>(document);
    }

    private static ConfigurationDocument Document(ConfigurationDefinition root, params (string Id, ConfigurationDefinition Definition)[] definitions)
    {
        return new(root, [.. definitions]);
    }

    private static ConfigurationDefinition Holder(Value main, Value? hint = null)
    {
        return new("Draft.Holder", hint is null ? [("Main", main)] : [("Main", main), ("Hint", hint)]);
    }

    private static ConfigurationDefinition Shelf(params Value[] items) => new("Inference.Shelf", [("Items", new Value.Sequence([.. items]))]);
}

// Its items share no type argument, so each is typed alone.
[Configuration("Inference.Shelf")]
public sealed record Shelf : IConfigurationNode
{
    public ValueArray<IConfigurationNode> Items { get; init; }

    public static ReferenceListParameter<Shelf> ItemsParameter { get; } =
        new(nameof(Items), static shelf => shelf.Items, static (shelf, items) => shelf with { Items = items.ToValueArray() });

    public static IReadOnlyList<IParameter> Parameters { get; } = [ItemsParameter];

    public IReadOnlyList<IParameter> GetParameters() => Parameters;
}

[Configuration("Inference.NestedRole")]
public sealed record NestedRole<T> : IRole<T>, IRole<List<T>>;

[Configuration("Inference.DualRole")]
public sealed record DualRole : IRole<int>, IRole<string>;

[Configuration("Inference.Sized")]
public sealed record Sized<T>(IRole<T> Main) : IRole<T> where T : struct
{
    public static Parameter<Sized<T>, IRole<T>> MainParameter { get; } =
        new(nameof(Main), static sized => sized.Main, static (sized, value) => sized with { Main = value });

    public static IReadOnlyList<IParameter> Parameters { get; } = [MainParameter];

    public IReadOnlyList<IParameter> GetParameters() => Parameters;
}
