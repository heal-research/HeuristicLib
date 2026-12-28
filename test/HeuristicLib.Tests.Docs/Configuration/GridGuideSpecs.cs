#region imports
using HEAL.HeuristicLib;
using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Evolutionary;
using HEAL.HeuristicLib.Experiments;
using HEAL.HeuristicLib.RealVectors;
using HEAL.HeuristicLib.TestFunctions;
#endregion imports

namespace HEAL.HeuristicLib.Tests.Docs.Configuration;

// The examples of the page on experiment grids and of the grid section of the format reference.
public sealed class GridGuideSpecs
{
    private const string Guide = "guide/configuration/grids.md";
    private const string Reference = "reference/configuration-format.md";

    private const string Selectors = """
        {
          "version": 1,
          "grids": [
            {
              "type": "GeneticAlgorithm",
              "parameters": {
                "Creator": { "type": "RealVector.UniformDistributedCreator" },
                "Crossover": { "type": "RealVector.DiscreteCrossover" },
                "Mutator": {
                  "type": "RealVector.GaussianMutator",
                  "parameters": { "Positions": 1, "MutationStrength": 0.1 }
                },
                "PopulationSize": 20,
                "MaximumGenerations": 30
              },
              "vary": {
                "MutationRate": [0.01, 0.05, 0.1],
                "Selector": [
                  { "type": "TournamentSelector", "vary": { "TournamentSize": [2, 3, 4] } },
                  { "type": "ProportionalSelector" },
                  {
                    "type": "GeneralizedRankSelector",
                    "vary": { "Pressure": { "geometric": { "start": 0.1, "stop": 100, "factor": 10 } } }
                  }
                ]
              }
            }
          ],
          "repetitions": 3,
          "seed": 42
        }
        """;

    private const string Paired = """
        "vary": [
          { "PopulationSize": [20], "MaximumGenerations": [100], "MutationRate": [0.05, 0.1] },
          { "PopulationSize": [100], "MaximumGenerations": [20], "MutationRate": [0.05, 0.1] }
        ]
        """;

    private const string Named = """
        {
          "version": 1,
          "grids": [
            { "$ref": "ga", "vary": { "Mutator.MutationStrength": [0.05, 0.2] } },
            { "$ref": "ga", "vary": { "Mutator": [{ "type": "RealVector.PolynomialMutator" }] } }
          ],
          "definitions": {
            "ga": {
              "type": "GeneticAlgorithm",
              "parameters": {
                "Creator": { "type": "RealVector.UniformDistributedCreator" },
                "Crossover": { "type": "RealVector.DiscreteCrossover" },
                "Mutator": {
                  "type": "RealVector.GaussianMutator",
                  "parameters": { "Positions": 1, "MutationStrength": 0.1 }
                }
              }
            }
          }
        }
        """;

    [Fact]
    public void BuildAndRunAnExperiment()
    {
        PageShows(Guide, Selectors);
        var json = Selectors;

#pragma warning disable xUnit1051 // The displayed program has no cancellation token.

        #region grid-build
        var catalog = ConfigurationCatalog.Discover(typeof(GeneticAlgorithm<>).Assembly);
        var document = ConfigurationGridJson.Read(json);
        var candidates = catalog.BuildGrid<IAlgorithm<RealVector, PopulationState<RealVector>>>(document);
        #endregion grid-build

        #region grid-run
        var problem = new TestFunctionProblem(new SphereFunction(dimension: 4));
        candidates.CheckRun(problem).ThrowIfInvalid();

        var grids = candidates.Select(candidate => candidate.Configuration.AsParameterGrid()).ToArray();
        var experiment = Experiment.Create(grids, document.Repetitions) with
        {
            ShareRandomStreamsAcrossParameterCandidates = document.ShareRandomStreams
        };
        var results = experiment.RunToCompletion(problem, RandomNumberGenerator.Create(document.Seed ?? 0));
        #endregion grid-run

        #region grid-best
        var best = results.MinBy(result => result.State.Population.EvaluatedCandidates.Min(candidate => candidate.ObjectiveVector[0]));
        var candidate = candidates[best.Trial.ParameterCandidateIndex];
        var settings = candidate.Settings;
        var saved = ConfigurationJson.Write(candidate.Document);
        #endregion grid-best
#pragma warning restore xUnit1051

        candidates.Length.ShouldBe(24);
        results.Length.ShouldBe(72);
        settings.ShouldNotBeEmpty();
        catalog.Build<IAlgorithm<RealVector>>(ConfigurationJson.Read(saved)).ShouldBe(candidate.Configuration);
    }

    [Fact]
    public void AMistakeIsReportedAtItsPlaceInTheFile()
    {
        var catalog = ConfigurationCatalog.Discover(typeof(GeneticAlgorithm<>).Assembly);
        var document = ConfigurationGridJson.Read(Selectors
            .Replace("[2, 3, 4]", "[2, 3, \"4\"]", StringComparison.Ordinal)
            .Replace("\"stop\": 100", "\"stop\": 500", StringComparison.Ordinal));

        #region grid-check
        var report = catalog.CheckGrid<IAlgorithm<RealVector, PopulationState<RealVector>>>(document);
        #endregion grid-check

        var sequence = report.Diagnostics.ShouldHaveSingleItem();
        PageShows(Guide, sequence.ToString());
        var repaired = ConfigurationGridJson.Read(Selectors.Replace("[2, 3, 4]", "[2, 3, \"4\"]", StringComparison.Ordinal));
        var value = catalog.CheckGrid<IAlgorithm<RealVector>>(repaired).Diagnostics.ShouldHaveSingleItem();
        PageShows(Guide, value.ToString());
    }

    [Fact]
    public void PairSettingsAndShareDefinitions()
    {
        PageShows(Guide, Paired);
        PageShows(Guide, Named);
        var catalog = ConfigurationCatalog.Discover(typeof(GeneticAlgorithm<>).Assembly);
        var named = ConfigurationGridJson.Read(Named);
        const string single = "\"vary\": { \"Mutator.MutationStrength\": [0.05, 0.2] }";
        var paired = ConfigurationGridJson.Read(Named.Replace(single, Paired, StringComparison.Ordinal));

        catalog.BuildGrid<IAlgorithm<RealVector>>(named)
            .Select(candidate => ((GeneticAlgorithm<RealVector>)candidate.Configuration).Mutator)
            .ShouldBe([new GaussianMutator(1, 0.05), new GaussianMutator(1, 0.2), new PolynomialMutator()]);
        catalog.BuildGrid<IAlgorithm<RealVector>>(paired).Take(4)
            .Select(candidate => (GeneticAlgorithm<RealVector>)candidate.Configuration)
            .Select(algorithm => (algorithm.PopulationSize, algorithm.MaximumGenerations, algorithm.MutationRate))
            .ShouldBe([(20, 100, 0.05), (20, 100, 0.1), (100, 20, 0.05), (100, 20, 0.1)]);
    }

    [Fact]
    public void TooManyCandidatesAreReportedAsThePageQuotes()
    {
        const string sequence = """{ "linear": { "start": 1, "stop": 101, "step": 1 } }""";
        var document = ConfigurationGridJson.Read(Selectors.Replace("\"MutationRate\": [0.01, 0.05, 0.1]",
            $"\"MaximumGenerations\": {sequence}, \"PopulationSize\": {sequence}", StringComparison.Ordinal));
        var catalog = ConfigurationCatalog.Discover(typeof(GeneticAlgorithm<>).Assembly);

        PageShows(Reference, catalog.CheckGrid<IAlgorithm<RealVector>>(document).Diagnostics.ShouldHaveSingleItem().ToString());
    }

    // The table of sequences on the format page.
    [Theory]
    [InlineData("""{"linear":{"start":10,"stop":30,"step":10}}""", "10, 20, 30")]
    [InlineData("""{"linear":{"start":0.1,"stop":0.3,"step":0.1}}""", "0.1, 0.2, 0.3")]
    [InlineData("""{"linear":{"start":5,"stop":1,"step":-2}}""", "5, 3, 1")]
    [InlineData("""{"geometric":{"start":0.1,"stop":100,"factor":10}}""", "0.1, 1.0, 10.0, 100.0")]
    [InlineData("""{"geometric":{"start":16,"stop":64,"factor":2}}""", "16, 32, 64")]
    public void ASequenceEqualsItsList(string sequence, string list)
    {
        PageShows(Reference, $"`{sequence}`");
        PageShows(Reference, $"`{list}`");

        Values(sequence).ShouldBe(Values($"[{list}]"));

        static ConfigurationValue[] Values(string dimension)
        {
            // A tournament size takes counts and fractions, so it keeps the kind of each number.
            var catalog = ConfigurationCatalog.Discover(typeof(GeneticAlgorithm<>).Assembly);
            var document = ConfigurationGridJson.Read($$$"""
                {"version":1,"grids":[{"type":"TournamentSelector","vary":{"TournamentSize":{{{dimension}}}}}]}
                """);
            return catalog.BuildGrid<TournamentSelector<RealVector>>(document).Select(candidate => candidate.Settings[0].Value).ToArray();
        }
    }

    private static void PageShows(string page, string text)
    {
        var content = File.ReadAllText(Path.Combine(FigureData.RepositoryRoot(), "docs", page)).ReplaceLineEndings("\n");
        content.ShouldContain(text.ReplaceLineEndings("\n"));
    }
}
