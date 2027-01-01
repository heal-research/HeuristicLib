using System.Globalization;
using System.Text.Json.Nodes;
using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Evolutionary;
using HEAL.HeuristicLib.Experiments;
using HEAL.HeuristicLib.RealVectors;
using HEAL.HeuristicLib.TestFunctions;
using HEAL.HeuristicLib.Tests.TestSupport;
using Algorithm = HEAL.HeuristicLib.IAlgorithm<
    HEAL.HeuristicLib.RealVectors.RealVector, HEAL.HeuristicLib.PopulationState<HEAL.HeuristicLib.RealVectors.RealVector>>;
using Value = HEAL.HeuristicLib.Configuration.ConfigurationValue;

namespace HEAL.HeuristicLib.Tests.Configuration;

public sealed class ConfigurationGridTests
{
    private static readonly ConfigurationCatalog Catalog = ConfigurationCatalog.Discover(typeof(GeneticAlgorithm<>).Assembly);

    private const string Operators = """
        "Creator": { "type": "RealVector.UniformDistributedCreator" },
        "Crossover": { "type": "RealVector.DiscreteCrossover" },
        "Mutator": { "type": "RealVector.GaussianMutator", "parameters": { "Positions": 1, "MutationStrength": 0.1 } }
        """;

    // The example of issue 27: three rates times three tournament sizes, one proportional selector and four pressures.
    private const string Selectors = $$"""
        {
          "version": 1,
          "grids": [{
            "type": "GeneticAlgorithm",
            "parameters": { {{Operators}}, "PopulationSize": 10, "MaximumGenerations": 3 },
            "vary": {
              "MutationRate": [0.01, 0.05, 0.1],
              "Selector": [
                { "type": "TournamentSelector", "vary": { "TournamentSize": [2, 3, 4] } },
                { "type": "ProportionalSelector" },
                { "type": "GeneralizedRankSelector", "vary": { "Pressure": { "geometric": { "start": 0.1, "stop": 100, "factor": 10 } } } }
              ]
            }
          }],
          "repetitions": 2,
          "seed": 42
        }
        """;

    // Two algorithms that share a mutator, with paired settings and a nested list.
    private const string Algorithms = $$"""
        {
          "version": 1,
          "grids": [
            {
              "$ref": "ga",
              "vary": [
                { "PopulationSize": [10], "MaximumGenerations": [4], "Mutator.MutationStrength": [0.05, 0.2] },
                { "PopulationSize": [20], "MaximumGenerations": [2], "Mutator.MutationStrength": [0.05, 0.2] }
              ]
            },
            {
              "type": "EvolutionStrategy",
              "parameters": { "Creator": { "type": "RealVector.UniformDistributedCreator" }, "PopulationSize": 5, "MaximumGenerations": 3 },
              "vary": {
                "Mutator": [
                  { "$ref": "gaussian" },
                  {
                    "type": "PipelineMutator",
                    "parameters": { "ChildOperators": [{ "$ref": "gaussian" }, { "type": "RealVector.PolynomialMutator" }] },
                    "vary": { "ChildOperators[1].Eta": [5.0, 20.0] }
                  }
                ]
              }
            }
          ],
          "definitions": {
            "ga": {
              "type": "GeneticAlgorithm",
              "parameters": {
                "Creator": { "type": "RealVector.UniformDistributedCreator" },
                "Crossover": { "type": "RealVector.DiscreteCrossover" },
                "Mutator": { "$ref": "gaussian" }
              }
            },
            "gaussian": { "type": "RealVector.GaussianMutator", "parameters": { "Positions": 1, "MutationStrength": 0.1 } }
          },
          "seed": 7
        }
        """;

    [Fact]
    public void TheSelectorExampleGivesItsTwentyFourCandidatesInOrder()
    {
        var candidates = Build(Selectors);

        string[] selectors =
        [
            "TournamentSelector 2", "TournamentSelector 3", "TournamentSelector 4", "ProportionalSelector",
            "GeneralizedRankSelector 0.1", "GeneralizedRankSelector 1", "GeneralizedRankSelector 10", "GeneralizedRankSelector 100"
        ];
        candidates.Select(Describe)
            .ShouldBe(new[] { "0.01", "0.05", "0.1" }.SelectMany(rate => selectors.Select(selector => $"{rate} {selector}")));

        static string Describe(ParameterCandidate<Algorithm> candidate)
        {
            var algorithm = candidate.Configuration.ShouldBeOfType<GeneticAlgorithm<RealVector>>();
            var selector = algorithm.Selector switch
            {
                TournamentSelector<RealVector> tournament => $"TournamentSelector {tournament.TournamentSize.Count}",
                GeneralizedRankSelector<RealVector> rank =>
                    string.Create(CultureInfo.InvariantCulture, $"GeneralizedRankSelector {rank.Pressure}"),
                _ => "ProportionalSelector"
            };
            return string.Create(CultureInfo.InvariantCulture, $"{algorithm.MutationRate} {selector}");
        }
    }

    [Fact]
    public void SettingsNameWhatACandidateVaries()
    {
        var candidates = Build(Selectors);

        candidates[1].Settings.ShouldBe(
        [
            ("MutationRate", 0.01), ("Selector", new ConfigurationDefinition("TournamentSelector")), ("Selector.TournamentSize", 3)
        ]);
        candidates[3].Settings.ShouldBe([("MutationRate", 0.01), ("Selector", new ConfigurationDefinition("ProportionalSelector"))]);
        candidates[1].Document.GetParameterValue("Selector.TournamentSize").ShouldBe(3);
        Catalog.Build<Algorithm>(candidates[1].Document).ShouldBe(candidates[1].Configuration);
    }

    [Theory]
    [InlineData(Selectors, 24)]
    [InlineData(Algorithms, 7)]
    public void OrderAndResultsSurviveARoundTripWithReorderedProperties(string json, int count)
    {
        var document = ConfigurationGridJson.Read(json);
        var reordered = ConfigurationGridJson.Read(Reverse(JsonNode.Parse(ConfigurationGridJson.Write(document))!).ToJsonString());
        var (expected, actual) = (Catalog.BuildGrid<Algorithm>(document), Catalog.BuildGrid<Algorithm>(reordered));

        actual.Length.ShouldBe(count);
        actual.Select(candidate => candidate.Document).ShouldBe(expected.Select(candidate => candidate.Document));
        actual.Select(candidate => candidate.Settings).ShouldBe(expected.Select(candidate => candidate.Settings));
        Run(reordered, actual).ShouldBe(Run(document, expected));
        // Independent streams depend on the index of a candidate.
        Run(reordered with { ShareRandomStreams = false }, actual).ShouldBe(Run(document with { ShareRandomStreams = false }, expected));
        Run(document with { ShareRandomStreams = false }, expected).ShouldNotBe(Run(document, expected));
    }

    [Fact]
    public void AGeneratedSequenceEqualsTheExplicitList()
    {
        const string sequence = """{ "geometric": { "start": 0.1, "stop": 100, "factor": 10 } }""";
        var listed = Selectors.Replace(sequence, "[0.1, 1.0, 10.0, 100.0]", StringComparison.Ordinal);
        listed.ShouldNotBe(Selectors);

        Build(listed).Select(candidate => candidate.Document).ShouldBe(Build(Selectors).Select(candidate => candidate.Document));
    }

    [Fact]
    public void SeveralMapsPairSettingsAndTheLastPathVariesFastest()
    {
        Build(Algorithms).Take(4).Select(candidate => (GeneticAlgorithm<RealVector>)candidate.Configuration)
            .Select(algorithm => (
                algorithm.PopulationSize, algorithm.MaximumGenerations, ((GaussianMutator)algorithm.Mutator).MutationStrength))
            .ShouldBe([(10, 4, 0.05), (10, 4, 0.2), (20, 2, 0.05), (20, 2, 0.2)]);
    }

    // A path through a reference changes the definition for this candidate only, and unused definitions are left out.
    [Fact]
    public void ACandidateKeepsItsOwnCopyOfTheDefinitionsItUses()
    {
        var candidates = Build(Algorithms);

        candidates[1].Document.Definitions.Select(pair => pair.Key).ShouldBe(["gaussian"]);
        candidates[1].Document.GetParameterValue("Mutator.MutationStrength").ShouldBe(0.2);
        candidates[4].Document.GetParameterValue("Mutator.MutationStrength").ShouldBe(0.1);
        candidates[4].Settings.ShouldBe([("Mutator", new Value.Reference("gaussian"))]);
        var pipeline = ((EvolutionStrategy<RealVector>)candidates[6].Configuration).Mutator;
        pipeline.GetParameterValue("ChildOperators[1].Eta").ShouldBe(20.0);
    }

    [Fact]
    public void APrototypeCanLeaveOutWhatEveryCandidateStates()
    {
        var candidates = Build("""
            {"version":1,"grids":[{"type":"GeneticAlgorithm","vary":{
              "Creator":[{"type":"RealVector.UniformDistributedCreator"}],
              "Crossover":[{"type":"RealVector.DiscreteCrossover"},{"type":"RealVector.SinglePointCrossover"}],
              "Mutator":[{"type":"RealVector.PolynomialMutator"}]}}]}
            """);

        candidates.Select(candidate => ((GeneticAlgorithm<RealVector>)candidate.Configuration).Crossover)
            .ShouldBe([new DiscreteCrossover(), new HEAL.HeuristicLib.RealVectors.SinglePointCrossover()]);
    }

    [Theory]
    [InlineData("""{ "MutationRate": [0.1, "high"] }""",
        """grids[0].vary["MutationRate"][1]""", "invalid-value", "expected a real number.")]
    [InlineData("""{ "MutationRatio": [0.1, 0.2] }""",
        """grids[0].vary["MutationRatio"]""", "unknown-input", "unknown setting on 'GeneticAlgorithm'.")]
    [InlineData("""{ "Selector": [{ "type": "TournamentSelector", "parameters": { "TournamentSize": 2 }, "vary": { "Size": [2, 3] } }] }""",
        """grids[0].vary["Selector"][0].vary["Size"]""", "unknown-input", "unknown setting on 'TournamentSelector'.")]
    [InlineData("""{ "Elites": [1, 2], "Selector": [{ "type": "TournamentSelector", "parameters": { "TournamentSize": true } }] }""",
        """grids[0].vary["Selector"][0].TournamentSize""", "invalid-value", "expected an integer count or a real fraction.")]
    [InlineData("""{ "Selector.TournamentSize": [2, 3] }""", """grids[0].vary["Selector.TournamentSize"]""", "unknown-path",
        "does not lead to a setting of a configuration that the document states. A default is not stated.")]
    [InlineData("""{ "Mutator.ChildOperators[0]": [{ "type": "NoChangeMutator" }] }""",
        """grids[0].vary["Mutator.ChildOperators[0]"]""", "unknown-path",
        "does not lead to a setting of a configuration that the document states. A default is not stated.")]
    [InlineData("""{ "Mutator.ChildOperators[0]": [{ "type": "PipelineMutator", "vary": { "ChildOperators": [1, 2] } }] }""",
        """grids[0].vary["Mutator.ChildOperators[0]"]""", "unknown-path",
        "does not lead to a setting of a configuration that the document states. A default is not stated.")]
    [InlineData("""{ "Selector": [{ "$ref": "missing", "vary": { "TournamentSize": [2, 3] } }] }""",
        """grids[0].vary["Selector"][0]""", "missing-reference", "Missing definition 'missing'.")]
    [InlineData("""{ "Mutator..Positions": [1] }""", """grids[0].vary["Mutator..Positions"]""", "unknown-path",
        "is not a parameter path such as 'Selector.TournamentSize' or 'Algorithms[1].PopulationSize'.")]
    [InlineData("""{ "MutationRate": [] }""", """grids[0].vary["MutationRate"]""", "invalid-dimension", "supply at least one value.")]
    [InlineData("""{ "MutationRate": { "linear": { "start": 0.1, "stop": 1.0, "step": 0.4 } } }""",
        """grids[0].vary["MutationRate"].linear""",
        "invalid-dimension", "does not reach 'stop'. The last value before it is 0.9.")]
    [InlineData("""{ "MutationRate": { "geometric": { "start": 0, "stop": 1.0, "factor": 10 } } }""",
        """grids[0].vary["MutationRate"].geometric""",
        "invalid-dimension", "'start' and 'stop' must have the same sign and not be zero.")]
    [InlineData("""{ "PopulationSize": { "linear": { "start": 10.0, "stop": 20, "step": 5 } } }""",
        """grids[0].vary["PopulationSize"].linear""",
        "invalid-value", "expected an integer.")]
    [InlineData("""{ "Selector": [{ "$ref": "missing" }] }""",
        """grids[0].vary["Selector"][0]""", "missing-reference", "Missing definition 'missing'.")]
    [InlineData("""{ "Selector": [{ "type": "TournamentSelector", "vary": { "TournamentSize": [2] } }], "Selector.TournamentSize": [3] }""",
        """grids[0].vary["Selector.TournamentSize"]""", "overwritten-setting",
        """replaces the value that grids[0].vary["Selector"][0].vary["TournamentSize"] sets.""")]
    public void AMistakeIsReportedOnceAtItsPlace(string vary, string path, string code, string message)
    {
        var document = ConfigurationGridJson.Read(GeneticAlgorithm(vary));

        Catalog.CheckGrid<Algorithm>(document).Diagnostics.ShouldHaveSingleItem().ShouldReport(code, path, message);
        Should.Throw<InvalidOperationException>(() => Catalog.BuildGrid<Algorithm>(document)).Message.ShouldContain($"{path}: {message}");
    }

    [Fact]
    public void AMistakeOutsideTheDimensionsIsReportedAtThePrototype()
    {
        Report("""{"version":1,"grids":[{"type":"GeneticAlgorithm","vary":{"MutationRate":[0.1,0.2]}}]}""")
            .ShouldBe(["grids[0].Creator missing-input", "grids[0].Crossover missing-input", "grids[0].Mutator missing-input"]);
        Report("""{"version":1,"grids":[{"$ref":"a","vary":{"X":[1]}}],"definitions":{"a":{"type":"Unknown"}}}""")
            .ShouldBe(["""definitions["a"] unknown-configuration"""]);
        Report("""{"version":1,"grids":[{"$ref":"a","vary":{"X":[1]}},{"$ref":"b"}]}""")
            .ShouldBe(["grids[0] missing-reference", "grids[1] missing-reference"]);
        Report("""{"version":1,"grids":[{"type":"A","vary":[{"X":[1]},{"Y":[]}]}]}""")
            .ShouldBe(["""grids[0].vary[1]["Y"] invalid-dimension"""]);
        Report("""{"version":1,"grids":[{"type":"A","vary":[{"X":[]}]}]}""").ShouldBe(["""grids[0].vary[0]["X"] invalid-dimension"""]);
        Report("""{"version":2,"grids":[{"type":"A"}]}""").ShouldBe(["version unsupported-version"]);
    }

    // Both children are one definition, so the paths name the same setting.
    [Theory]
    [InlineData("""{"ChildOperators[0].MutationStrength":[0.1],"ChildOperators[1].MutationStrength":[0.2]}""",
        """replaces the value that grids[0].vary["ChildOperators[0].MutationStrength"] sets.""")]
    [InlineData("""{"ChildOperators[0].MutationStrength":[0.1],"ChildOperators[00].MutationStrength":[0.2]}""",
        """replaces the value that grids[0].vary["ChildOperators[00].MutationStrength"] sets.""")]
    public void TwoPathsToOneSettingAreReported(string vary, string message)
    {
        var document = ConfigurationGridJson.Read($$"""
            {"version":1,"grids":[{"type":"PipelineMutator","parameters":{"ChildOperators":[{"$ref":"g"},{"$ref":"g"}]},"vary":{{vary}} }],
             "definitions":{"g":{"type":"RealVector.GaussianMutator","parameters":{"Positions":1,"MutationStrength":0.1} } } }
            """);

        var finding = Catalog.CheckGrid<IOperator<Mutation, RealVector>>(document).Diagnostics.ShouldHaveSingleItem();
        finding.Code.ShouldBe(ConfigurationCodes.OverwrittenSetting);
        finding.Message.ShouldBe(message);
    }

    // The second path replaces the shared child that the first one changed, so its strength reaches no mutator.
    [Fact]
    public void ASettingThatALaterOneCutsOffIsReported()
    {
        var document = ConfigurationGridJson.Read("""
            {"version":1,"grids":[{"type":"PipelineMutator","parameters":{"ChildOperators":[{"$ref":"p"},{"$ref":"p"}]},
              "vary":{
                "ChildOperators[0].ChildOperators[0].MutationStrength":[0.3],
                "ChildOperators[1].ChildOperators[0]":[{"type":"NoChangeMutator"}]}}],
             "definitions":{
              "p":{"type":"PipelineMutator","parameters":{"ChildOperators":[{"$ref":"g"}]}},
              "g":{"type":"RealVector.GaussianMutator","parameters":{"Positions":1,"MutationStrength":0.1}}}}
            """);

        Catalog.CheckGrid<IOperator<Mutation, RealVector>>(document).Diagnostics.ShouldHaveSingleItem().ShouldReport(
            ConfigurationCodes.OverwrittenSetting, """grids[0].vary["ChildOperators[0].ChildOperators[0].MutationStrength"]""",
            "no longer leads to the value that it sets, because another varied setting replaces a configuration on the way.");
    }

    // Both children are one definition, so the second path discards the strength that the first one sets.
    [Fact]
    public void ReplacingTheOwnerOfAVariedSettingIsReported()
    {
        var document = ConfigurationGridJson.Read("""
            {"version":1,"grids":[{"type":"PipelineMutator","parameters":{"ChildOperators":[{"$ref":"p"},{"$ref":"p"}]},
              "vary":{
                "ChildOperators[0].ChildOperators[0].MutationStrength":[0.3],
                "ChildOperators[1].ChildOperators[0]":[
                  {"type":"RealVector.GaussianMutator","parameters":{"Positions":1,"MutationStrength":0.2}}]}}],
             "definitions":{"p":{"type":"PipelineMutator","parameters":{"ChildOperators":[
              {"type":"RealVector.GaussianMutator","parameters":{"Positions":1,"MutationStrength":0.1}}]}}}}
            """);

        Catalog.CheckGrid<IOperator<Mutation, RealVector>>(document).Diagnostics.ShouldHaveSingleItem().ShouldReport(
            ConfigurationCodes.OverwrittenSetting, """grids[0].vary["ChildOperators[1].ChildOperators[0]"]""",
            """replaces the value that grids[0].vary["ChildOperators[0].ChildOperators[0].MutationStrength"] sets.""");
    }

    [Fact]
    public void AListedReferenceCanVaryItsDefinition()
    {
        var document = ConfigurationGridJson.Read("""
            {"version":1,"grids":[{"type":"PipelineMutator","parameters":{"ChildOperators":[1]},
              "vary":{"ChildOperators[0]":[{"$ref":"g","vary":{"MutationStrength":[0.2,0.3]}},{"$ref":"g"}]}}],
             "definitions":{"g":{"type":"RealVector.GaussianMutator","parameters":{"Positions":1,"MutationStrength":0.1}}}}
            """);

        Catalog.BuildGrid<PipelineMutator<RealVector>>(document)
            .Select(candidate => ((GaussianMutator)candidate.Configuration.ChildOperators[0]).MutationStrength)
            .ShouldBe([0.2, 0.3, 0.1]);
    }

    // The root is the definition with varied settings, so a reference to it from inside is a cycle.
    [Theory]
    [InlineData("""{"ChildOperator.ChildOperator":[{"type":"NoChangeMutator"}]}""", """definitions["a"].ChildOperator""")]
    [InlineData("""{"MaximumAttempts":[5]}""", """definitions["a"].ChildOperator""")]
    [InlineData("""{"ChildOperator":[{"$ref":"a"}]}""", """grids[0].vary["ChildOperator"][0]""")]
    [InlineData("""{"ChildOperator":[{"type":"NoChangeMutator"}]}""", null)]
    public void AGridCannotContainTheDefinitionThatItStartsFrom(string vary, string? path)
    {
        var document = ConfigurationGridJson.Read($$"""
            {"version":1,"grids":[{"$ref":"a","vary":{{vary}} }],
             "definitions":{"a":{"type":"RetryOperator","parameters":{"MaximumAttempts":1,"ChildOperator":{"$ref":"a"} } } } }
            """);

        var report = Catalog.CheckGrid<IOperator<Mutation, RealVector>>(document);

        if (path is null)
            report.IsValid.ShouldBeTrue();
        else
            report.Diagnostics.ShouldHaveSingleItem().ShouldReport(ConfigurationCodes.CyclicReference, path, "Cyclic reference to 'a'.");
    }

    [Fact]
    public void WhatNoCandidateUsesIsNotChecked()
    {
        var document = ConfigurationGridJson.Read("""
            {"version":1,"grids":[{"type":"RetryOperator",
              "parameters":{"MaximumAttempts":"many","ChildOperator":{"type":"NoChangeMutator"}},
              "vary":{"MaximumAttempts":[1,2]}}],
             "definitions":{"cycle":{"type":"RetryOperator","parameters":{"ChildOperator":{"$ref":"cycle"}}}}}
            """);

        Catalog.CheckGrid<IOperator<Mutation, RealVector>>(document).IsValid.ShouldBeTrue();
    }

    // The limit is checked before any candidate exists, so the size of the product does not matter.
    [Theory]
    [InlineData("""{"A":{"linear":{"start":1,"stop":10000,"step":1}}}""", null)]
    [InlineData("""{"A":{"linear":{"start":1,"stop":10001,"step":1}}}""", """grids[0].vary["A"].linear""")]
    [InlineData("""{"A":{"linear":{"start":1,"stop":100,"step":1}},"B":{"linear":{"start":1,"stop":100,"step":1}},"C":[1,2]}""",
        "grids[0].vary")]
    [InlineData("""[{"A":{"linear":{"start":1,"stop":9999,"step":1}}},{},{}]""", "grids[0].vary")]
    [InlineData("""{"A":[{"type":"B","vary":{"C":{"linear":{"start":1,"stop":10000,"step":1}}}},1]}""", """grids[0].vary["A"]""")]
    [InlineData("""{"A":{"linear":{"start":0,"stop":1e300,"step":1}},"B":{"linear":{"start":0,"stop":1e300,"step":1}}}""",
        """grids[0].vary["A"].linear""")]
    public void TooManyCandidatesAreRefused(string vary, string? path)
    {
        var document = ConfigurationGridJson.Read($$"""{"version":1,"grids":[{"type":"A","vary":{{vary}} }]}""");

        var finding = Catalog.CheckGrid<Algorithm>(document).Diagnostics.ShouldHaveSingleItem();
        if (path is null)
            finding.Code.ShouldBe(ConfigurationCodes.UnknownConfiguration);
        else
            finding.ShouldReport(ConfigurationCodes.ExcessiveSize, path,
                "gives more than 10000 candidates. Vary fewer settings or list fewer values.");
    }

    // Two faulty sequences of 9,999 values each still exceed the limit, which ends the search for more of them.
    [Fact]
    public void FaultySequencesCountTowardsTheLimit()
    {
        const string faulty = """{"linear":{"start":1,"stop":9999.5,"step":1}}""";

        Report($$"""{"version":1,"grids":[{"type":"A","vary":{"A":{{faulty}},"B":{{faulty}},"C":{{faulty}} } }]}""").ShouldBe(
        [
            """grids[0].vary["A"].linear invalid-dimension""", """grids[0].vary["B"].linear invalid-dimension""",
            "grids[0].vary excessive-size"
        ]);
    }

    [Fact]
    public void AllGridsShareTheLimit()
    {
        const string half = """{"type":"A","vary":{"B":{"linear":{"start":1,"stop":5001,"step":1}}}}""";

        Report($$"""{"version":1,"grids":[{{half}},{{half}}]}""").ShouldBe(["grids excessive-size"]);
    }

    // Through a cyclic definition, a path can go on without an end.
    [Fact]
    public void ALongPathIsRefused()
    {
        static string Path(int steps) => string.Join('.', Enumerable.Repeat("A", steps));
        static string Grid(int steps) => $$"""
            {
              "version": 1,
              "grids": [{ "$ref": "a", "vary": { "{{Path(steps)}}": [1] } }],
              "definitions": { "a": { "type": "T", "parameters": { "A": { "$ref": "a" } } } }
            }
            """;

        Report(Grid(64)).ShouldNotContain(finding => finding.EndsWith(" excessive-depth", StringComparison.Ordinal));
        Report(Grid(65)).ShouldHaveSingleItem().ShouldEndWith(" excessive-depth");
    }

    [Fact]
    public void AReportListsTheFirstThousandFindings()
    {
        var values = string.Join(',', Enumerable.Range(0, 1_002).Select(i => $"\"{i}\""));

        var document = ConfigurationGridJson.Read(GeneticAlgorithm($$"""{ "MutationRate": [{{values}}] }"""));
        var findings = Catalog.CheckGrid<Algorithm>(document).Diagnostics;

        findings.Count.ShouldBe(1_001);
        findings[999].Path.ShouldBe("""grids[0].vary["MutationRate"][999]""");
        findings[1_000].ShouldReport(ValidationCodes.OmittedFindings, "", "The report is too long. It lists the first 1000 findings.");
    }

    // The sequence fails if the report asks for a finding that it cannot list.
    [Fact]
    public void AReportEndsWithoutLookingForMoreFindings()
    {
        var nested = new ValidationDiagnostic(ValidationCodes.OmittedFindings, ValidationLocation.Empty, "Nested.");

        ValidationReport.OfDistinct(Findings([Finding(0), Finding(0), Finding(1), nested])).Diagnostics
            .Select(finding => finding.Message)
            .ShouldBe(["0", "1", "The report is too long. It lists the first 2 findings."]);
        ValidationReport.OfDistinct(Findings(Enumerable.Range(0, 1_001).Select(Finding))).Diagnostics.Count.ShouldBe(1_001);

        static ValidationDiagnostic Finding(int i) => new(ConfigurationCodes.InvalidValue, ValidationLocation.Empty, $"{i}");

        static IEnumerable<ValidationDiagnostic> Findings(IEnumerable<ValidationDiagnostic> findings)
        {
            foreach (var finding in findings)
                yield return finding;
            throw new InvalidOperationException("The report is complete.");
        }
    }

    // The finding is about the selector itself, and not about the slot of each algorithm that refers to it.
    [Fact]
    public void AFindingAboutASharedConfigurationIsReportedOnceAtItsDefinition()
    {
        const string grid = $$"""
            { "type": "GeneticAlgorithm", "parameters": { {{Operators}}, "Selector": { "$ref": "selector" }, "Elites": 0 } }
            """;
        var candidates = Build($$"""
            { "version": 1, "grids": [{{grid}}, {{grid}}], "definitions": { "selector": { "type": "ProportionalSelector" } } }
            """);
        var problem = new MultiObjectiveTestFunctionProblem(new Zdt1(4));

        var report = candidates.CheckRun(problem);

        report.Diagnostics.Count(finding => finding.Path == """definitions["selector"]""").ShouldBe(1);
        report.Diagnostics.ShouldNotContain(finding => finding.Path.EndsWith("Selector", StringComparison.Ordinal));
        candidates.CheckRun((IProblem<RealVector, BoundedRealVectorSearchSpace>)problem).ShouldBe(report);
    }

    [Fact]
    public void ACandidateLocatesFindingsAboutItsOperator()
    {
        var document = ConfigurationGridJson.Read("""
            {"version":1,"grids":[{"type":"RetryOperator","parameters":{"ChildOperator":{"type":"NoChangeMutator"}},
              "vary":{"MaximumAttempts":[1,0]}}]}
            """);
        var candidate = Catalog.BuildGrid<IOperator<Mutation, RealVector>>(document)[1];

        var searchSpace = new TestFunctionProblem(new SphereFunction(dimension: 2)).SearchSpace;
        var report = SearchConfigurationValidation.Validate(candidate.Configuration, searchSpace);

        candidate.Locate(report.Diagnostics.ShouldHaveSingleItem()).Path.ShouldBe("""grids[0].vary["MaximumAttempts"][1]""");
    }

    // Both the setting and the shared configuration behind it can be at fault, and only some codes tell which.
    [Theory]
    [InlineData(ValidationCodes.InvalidSetting, "grids[0].ChildOperator")]
    [InlineData("custom.code", "grids[0].ChildOperator")]
    [InlineData(ValidationCodes.InvalidConfiguration, "definitions[\"shared\"]")]
    [InlineData(ValidationCodes.UnsupportedExecution, "definitions[\"shared\"]")]
    [InlineData(ValidationCodes.IncompatibleInvariant, "definitions[\"shared\"]")]
    public void ACodeTellsWhetherTheSharedConfigurationIsAtFault(string code, string location)
    {
        var document = ConfigurationGridJson.Read("""
            {"version":1,"grids":[{"type":"RetryOperator","parameters":{"MaximumAttempts":1,"ChildOperator":{"$ref":"shared"}}}],
             "definitions":{"shared":{"type":"NoChangeMutator"}}}
            """);
        var candidate = Catalog.BuildGrid<IOperator<Mutation, RealVector>>(document).ShouldHaveSingleItem();

        var finding = new ValidationDiagnostic(code, new ValidationLocation([new ValidationSegment.Name("ChildOperator")]), "message");

        candidate.Locate(finding).Path.ShouldBe(location);
    }

    // The finding is about the report, and not about a configuration in the grid document.
    [Fact]
    public void TheNoticeOfALongReportKeepsTheEmptyLocation()
    {
        var document = ConfigurationGridJson.Read("""
            {"version":1,"grids":[{"type":"NoChangeMutator"},{"$ref":"shared"}],"definitions":{"shared":{"type":"NoChangeMutator"}}}
            """);
        var notice = new ValidationDiagnostic(ValidationCodes.OmittedFindings, new ValidationLocation([]), "message");

        foreach (var candidate in Catalog.BuildGrid<IOperator<Mutation, RealVector>>(document))
            candidate.Locate(notice).ShouldBe(notice);
    }

    // The values fit their settings, so only the validation before a run finds them.
    [Fact]
    public void WhatOnlyARunCanTellIsLocatedInTheGridDocument()
    {
        var problem = new TestFunctionProblem(new SphereFunction(dimension: 2));
        var document = ConfigurationGridJson.Read("""
            {"version":1,"grids":[
              {"$ref":"ga","vary":{
                "PopulationSize":[0,10],
                "Selector":[
                  {"type":"ProportionalSelector"},
                  {"type":"TournamentSelector","vary":{"TournamentSize":[{"$real":"Infinity"},2]}}]}},
              {"$ref":"ga"}],
             "definitions":{
              "ga":{"type":"GeneticAlgorithm","parameters":{"MaximumGenerations":2,
                "Creator":{"type":"RealVector.UniformDistributedCreator"},
                "Crossover":{"type":"RealVector.DiscreteCrossover"},
                "Mutator":{"type":"PipelineMutator","parameters":{"ChildOperators":[{"$ref":"retry"}]}}}},
              "retry":{"type":"RetryOperator","parameters":{"MaximumAttempts":0,"ChildOperator":{"type":"RealVector.PolynomialMutator"}}}}}
            """);
        var candidates = Catalog.BuildGrid<Algorithm>(document);

        candidates.CheckRun(problem).Diagnostics.Select(finding => (finding.Path, finding.Code)).ShouldBe(
        [
            ("""grids[0].vary["PopulationSize"][0]""", ValidationCodes.InvalidSetting),
            ("""definitions["retry"].MaximumAttempts""", ValidationCodes.InvalidSetting),
            ("""grids[0].vary["Selector"][1].vary["TournamentSize"][0]""", ValidationCodes.InvalidSetting)
        ], ignoreOrder: true);
        Build(Selectors).CheckRun(problem).IsValid.ShouldBeTrue();
    }

    [Fact]
    public void ARejectedCandidateNamesItsSettings()
    {
        // The catalog lacks the default selector, which only construction can notice.
        var catalog = Catalog.Where((id, _) => id != "TournamentSelector");
        var document = ConfigurationGridJson.Read(GeneticAlgorithm("""{ "MutationRate": [0.1], "Elites": [0, 1] }"""));

        catalog.CheckGrid<Algorithm>(document).IsValid.ShouldBeTrue();
        Should.Throw<InvalidOperationException>(() => catalog.BuildGrid<Algorithm>(document)).Message.ShouldStartWith(
            "Parameter candidate 0 (grids[0], " +
            """Elites from grids[0].vary["Elites"][0], MutationRate from grids[0].vary["MutationRate"][0]): Selector: """);
    }

    private static string GeneticAlgorithm(string vary)
    {
        return $$"""{ "version": 1, "grids": [{ "type": "GeneticAlgorithm", "parameters": { {{Operators}} }, "vary": {{vary}} }] }""";
    }

    private static ImmutableArray<ParameterCandidate<Algorithm>> Build(string json)
    {
        return Catalog.BuildGrid<Algorithm>(ConfigurationGridJson.Read(json));
    }

    private static string[] Report(string json)
    {
        return Catalog.CheckGrid<Algorithm>(ConfigurationGridJson.Read(json)).Diagnostics
            .Select(finding => $"{finding.Path} {finding.Code}")
            .ToArray();
    }

    private static (int Candidate, int Repetition, double Best)[] Run(
        ConfigurationGridDocument document, ImmutableArray<ParameterCandidate<Algorithm>> candidates)
    {
        var problem = new TestFunctionProblem(new SphereFunction(dimension: 2));
        var grids = candidates.Select(candidate => candidate.Configuration.AsParameterGrid()).ToArray();
        var experiment = Experiment.Create(grids, document.Repetitions) with
        {
            ShareRandomStreamsAcrossParameterCandidates = document.ShareRandomStreams
        };
        var random = RandomNumberGenerator.Create(document.Seed!.Value);
        return experiment.RunToCompletion(problem, random, cancellationToken: TestContext.Current.CancellationToken)
            .Select(result => (result.Trial.ParameterCandidateIndex, result.Trial.Repetition,
                result.State.Population.EvaluatedCandidates.Min(candidate => candidate.ObjectiveVector[0])))
            .ToArray();
    }

    // The same JSON with the properties of each object in reverse order.
    private static JsonNode Reverse(JsonNode node)
    {
        return node switch
        {
            JsonObject properties =>
                new JsonObject(properties.Reverse().Select(pair => KeyValuePair.Create(pair.Key, ReverseItem(pair.Value)))),
            JsonArray items => new JsonArray([.. items.Select(ReverseItem)]),
            _ => node.DeepClone()
        };

        static JsonNode? ReverseItem(JsonNode? item) => item is null ? null : Reverse(item);
    }
}
