using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Tests.TestSupport;
using Value = HEAL.HeuristicLib.Configuration.ConfigurationValue;

namespace HEAL.HeuristicLib.Tests.Configuration;

// A declaration, a constructor and a property setter can each throw. The diagnostic keeps the author's message.
public sealed class ConstructionFailureTests
{
    private static readonly ConfigurationCatalog Catalog = ConfigurationCatalog.Discover(typeof(ConstructionFailureTests).Assembly)
        .Where((id, _) => id == "Inference.Shelf" || id.StartsWith("Failing.", StringComparison.Ordinal));

    // Created reaches the constructor, and Assigned only its setter.
    [Theory]
    [InlineData("Created", Failure.Unsupported, "definitions[\"x\"]: rejected")]
    [InlineData("Assigned", Failure.Unsupported, "definitions[\"x\"].Assigned: rejected")]
    [InlineData("Created", Failure.Nested, "definitions[\"x\"]: outer explanation")]
    [InlineData("Assigned", Failure.Nested, "definitions[\"x\"].Assigned: outer explanation")]
    public void AnOrdinaryExceptionIsReportedWhereItWasThrown(string setting, Failure failure, string diagnostic)
    {
        var document = Failing(setting, failure);

        Catalog.CheckBuild<Shelf>(document).Diagnostics.ShouldBeEmpty();
        var error = Should.Throw<InvalidOperationException>(() => Catalog.Build<Shelf>(document));
        error.Message.ShouldEndWith($"  - {diagnostic}");
        // The rejection keeps its stack trace for the developer.
        diagnostic.ShouldEndWith(error.InnerException.ShouldNotBeNull().Message);
    }

    [Theory]
    [InlineData("Created")]
    [InlineData("Assigned")]
    public void CancellationAndRuntimeFailuresAreNotReportedAsFindings(string setting)
    {
        Should.Throw<OperationCanceledException>(() => Catalog.Build<Shelf>(Failing(setting, Failure.Canceled)));
        Should.Throw<InsufficientExecutionStackException>(() => Catalog.Build<Shelf>(Failing(setting, Failure.StackLimit)));
    }

    // Reflection wraps what a getter throws, and the runtime also wraps what a static initializer throws.
    [Theory]
    [InlineData("Failing.Getter")]
    [InlineData("Failing.Initializer")]
    public void AFailingDeclarationKeepsTheMessageOfItsAuthor(string id)
    {
        var document = new ConfigurationDocument(new ConfigurationDefinition(id));

        Catalog.Where((entry, _) => entry == id).Validate().Diagnostics.ShouldHaveSingleItem()
            .ShouldReport(ConfigurationCodes.InvalidDeclaration, $"[\"{id}\"]", "outer explanation");
        Catalog.CheckBuild<IConfigurationNode>(document).Diagnostics.ShouldHaveSingleItem()
            .ShouldReport(ConfigurationCodes.InvalidDeclaration, "root", "outer explanation");
    }

    [Fact]
    public void ExportKeepsTheMessageOfAFailingDeclaration()
    {
        Catalog.CheckExport(new FailingGetter()).Diagnostics.ShouldHaveSingleItem()
            .ShouldReport(ConfigurationCodes.InvalidDeclaration, "", "outer explanation");
    }

    private static ConfigurationDocument Failing(string setting, Failure failure)
    {
        var shelf = new ConfigurationDefinition("Inference.Shelf", [("Items", new Value.Sequence([new Value.Reference("x")]))]);
        return new ConfigurationDocument(shelf, [("x", new ConfigurationDefinition("Failing.Settings", [(setting, failure.ToString())]))]);
    }

    private static InvalidOperationException Nested() => new("outer explanation", new FormatException("inner detail"));

    public enum Failure
    {
        None,
        Unsupported,
        Nested,
        Canceled,
        StackLimit
    }

    [Configuration("Failing.Settings")]
    public sealed record FailingSettings : IConfigurationNode
    {
        public FailingSettings(Failure created = Failure.None)
        {
            Created = Raise(created);
        }

        public Failure Created { get; init; }

        public Failure Assigned { get; init => field = Raise(value); }

        public static Parameter<FailingSettings, Failure> CreatedParameter { get; } =
            new(nameof(Created), static node => node.Created, static (node, value) => node with { Created = value });

        public static Parameter<FailingSettings, Failure> AssignedParameter { get; } =
            new(nameof(Assigned), static node => node.Assigned, static (node, value) => node with { Assigned = value });

        public static IReadOnlyList<IParameter> Parameters { get; } = [CreatedParameter, AssignedParameter];

        public IReadOnlyList<IParameter> GetParameters() => Parameters;

        private static Failure Raise(Failure failure)
        {
            return failure switch
            {
                Failure.Unsupported => throw new NotSupportedException("rejected"),
                Failure.Nested => throw Nested(),
                Failure.Canceled => throw new OperationCanceledException(),
                Failure.StackLimit => throw new InsufficientExecutionStackException(),
                _ => failure
            };
        }
    }

    [Configuration("Failing.Getter")]
    public sealed record FailingGetter : IConfigurationNode
    {
        public static IReadOnlyList<IParameter> Parameters => throw Nested();

        public IReadOnlyList<IParameter> GetParameters() => [];
    }

    [Configuration("Failing.Initializer")]
    public sealed record FailingInitializer : IConfigurationNode
    {
        public static IReadOnlyList<IParameter> Parameters { get; } = Declare();

        public IReadOnlyList<IParameter> GetParameters() => Parameters;

        private static IReadOnlyList<IParameter> Declare() => throw Nested();
    }
}
