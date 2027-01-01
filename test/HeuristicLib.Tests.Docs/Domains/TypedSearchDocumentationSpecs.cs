using System.Diagnostics.CodeAnalysis;
using HEAL.HeuristicLib.Composition;
using HEAL.HeuristicLib.Evolutionary;
using HEAL.HeuristicLib.MachineLearning;
using HEAL.HeuristicLib.Numerics;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.SymbolicRegression;
using static HEAL.HeuristicLib.SymbolicRegression.ExpressionDraft;

namespace HEAL.HeuristicLib.Tests.Docs.Domains;

public sealed class TypedSearchDocumentationSpecs
{
    [Fact]
    public async Task ASearchReadsArrays()
    {
        var cancellationToken = TestContext.Current.CancellationToken;

        #region typed-search
        // Each row has a spectrum with 8 values and one temperature.
        var random = RandomNumberGenerator.Create(seed: 7);
        double[][] spectra = [.. Enumerable.Range(0, 40).Select(_ => random.NextDoubles(8))];
        var temperatures = random.NextDoubles(40);
        var quality = spectra.Zip(temperatures, (spectrum, temperature) => (4 * spectrum.Average()) - temperature);
        var data = new RegressionData(
            new DataFrame([Series.FromRows("spectrum", spectra), new Series<double>("temperature", temperatures)]),
            new Series<double>("quality", quality));

        var searchSpace = new ExpressionTreeSearchSpace(inputs: data.Inputs.Schema, maximumLength: 15, maximumDepth: 5);
        var problem = new SymbolicRegressionProblem(data, searchSpace);
        var algorithm = GeneticAlgorithm.Create(
            new RampedHalfAndHalfTreeCreator(),
            new SubtreeCrossover(),
            ChoosePerItemOperator.Create(new SubtreeMutator(), new NodeReplacementMutator(), new LocalPerturbationMutator()),
            selector: TournamentSelector.For(problem, tournamentSize: 3),
            populationSize: 200,
            maximumGenerations: 20,
            mutationRate: 0.2) with
        {
            Refiner = new NumericParameterFittingRefiner().AppliedAtRate(0.25)
        };

        var result = await algorithm.RunToCompletionAsync(problem, RandomNumberGenerator.Create(seed: 1), cancellationToken: cancellationToken);
        #endregion typed-search

        result.Population.EvaluatedCandidates.Select(candidate => candidate.ObjectiveVector[0]).Where(double.IsFinite).Min().ShouldBeLessThan(1e-6);
    }

    [Fact]
    public void ASearchSpaceCanRequireAnotherResult()
    {
        var data = new DataFrame([Series.FromRows("spectrum", [[1.0, 2.0]]), new Series<double>("temperature", [1.0])]);

        #region result-type
        var inputs = data.Schema;
        var searchSpace = new ExpressionTreeSearchSpace(
            inputs: inputs,
            symbols: [.. Symbols.Defaults(inputs), Symbols.Segment, .. Symbols.ComparisonOperations]);

        var conditions = searchSpace.ForResult(new ExpressionType(DType.Boolean));
        #endregion result-type

        conditions.Contains((Mean(Variable("spectrum")[..1]) > Variable("temperature")).Build()).ShouldBeTrue();
        conditions.Contains(Variable("temperature").Build()).ShouldBeFalse();
    }

    [Fact]
    public void OwnOperatorsUseAPlacement()
    {
        var searchSpace = new ExpressionTreeSearchSpace(inputs: new([new("spectrum", DType.Float64, [8]), new("temperature")])).ForResult(new ExpressionType());
        var random = RandomNumberGenerator.Create(seed: 5);

        #region use-own-operators
        var mutator = ChoosePerItemOperator.Create(
            new SubtreeMutator { Creator = new BushyCreator { OperationLevelCount = 2 } },
            new KnownPartMutator { Part = InfixExpressionParser.Parse("max(spectrum) - min(spectrum)") });
        #endregion use-own-operators

        SearchConfigurationValidation.Validate(mutator, searchSpace).IsValid.ShouldBeTrue();

        searchSpace.GetRootPlacement().TryCreate(random, new BushyCreator { OperationLevelCount = 2 }, out var created).ShouldBeTrue();
        created.ShouldNotBeNull().Depth.ShouldBeGreaterThan(2);

        var known = new KnownPartMutator { Part = InfixExpressionParser.Parse("max(spectrum) - min(spectrum)") };
        var parent = InfixExpressionParser.Parse("mean(spectrum) + temperature");
        var children = Enumerable.Range(0, 100).Select(_ => known.MutateCandidate(parent, random, searchSpace).ToInfixString()).Distinct().Order(StringComparer.Ordinal);
        // The spectrum inside the mean cannot become one number, so this choice leaves the parent as it is.
        children.ShouldBe(
        [
            "((max(spectrum) - min(spectrum)) + temperature)",
            "(max(spectrum) - min(spectrum))",
            "(mean(spectrum) + (max(spectrum) - min(spectrum)))",
            "(mean(spectrum) + temperature)"
        ], ignoreOrder: true);
    }

    [Fact]
    public void AnOwnMutatorPutsAFormulaBelowANewOperation()
    {
        var spectrum = Variable("spectrum");
        var searchSpace = new ExpressionTreeSearchSpace(
            inputs: new([new("spectrum", DType.Float64, [8]), new("temperature")]),
            symbols: [Symbols.Addition, Symbols.Mean, Symbols.Variable(["spectrum", "temperature"])]).ForResult(new ExpressionType());
        var random = RandomNumberGenerator.Create(seed: 5);
        var parent = Mean(spectrum).Build();

        var children = Enumerable.Range(0, 100).Select(_ => new WrapMutator().MutateCandidate(parent, random, searchSpace).ToInfixString()).Distinct();

        // A mean needs an array, so the builder always goes on to the sum.
        children.ShouldBe(["(mean(spectrum) + temperature)"]);
    }

    [Fact]
    public void ElementsAndSegmentsUseTheSyntaxOfCSharp()
    {
        #region select-elements
        var spectrum = Variable("spectrum");
        var table = new DataFrame([Series.FromRows("spectrum", [[1.0, 2.0, 4.0, 8.0], [0.0, 1.0, 0.0, 3.0]])]);

        // The last element, compared with the mean of the first two
        var rise = (spectrum[^1] - Mean(spectrum[..2])).Build();
        var values = rise.Evaluate<double>(table);
        #endregion select-elements

        values.GetValues().ToArray().ShouldBe([6.5, 2.5]);
        rise.ToInfixString().ShouldBe("(spectrum[^1] - mean(spectrum[..2]))");
    }
}

#region own-creator
/// <summary>Starts with some levels of operations and then ends every branch as soon as possible.</summary>
public sealed record BushyCreator : ISubtreeCreator
{
    public int OperationLevelCount { get; init; } = 2;

    public bool TryCreateSubtree(
        IRandomNumberGenerator random, ExpressionPlacement placement, [NotNullWhen(true)] out ExpressionTree? subtree)
    {
        subtree = null;
        var builder = placement.CreateBuilder();
        while (builder.Pending.Count > 0)
        {
            var position = builder.Pending[^1];
            var preference = position.Depth < OperationLevelCount ? ExpansionPreference.Operation : ExpansionPreference.Shortest;
            if (!builder.TryExpand(position, random, preference))
                return false;
        }

        return builder.TryBuild(out subtree);
    }
}
#endregion own-creator

#region own-mutator
/// <summary>Replaces a random part of a formula by a known one where this is possible.</summary>
public sealed record KnownPartMutator : SingleCandidateMutator<ExpressionTree, ExpressionTreeSearchSpace>
{
    public required ExpressionTree Part { get; init; }

    public override ExpressionTree MutateCandidate(
        ExpressionTree parent, IRandomNumberGenerator random, ExpressionTreeSearchSpace searchSpace)
    {
        var point = parent.RootPoint.TraversePreOrder().ElementAt(random.NextInt(parent.Length));
        return searchSpace.GetPlacement(point).TryReplace(Part, out var child) ? child : parent;
    }
}
#endregion own-mutator

#region own-insertion
/// <summary>Replaces a formula by a new operation that has the old formula as one of its inputs.</summary>
public sealed record WrapMutator : SingleCandidateMutator<ExpressionTree, ExpressionTreeSearchSpace>
{
    public override ExpressionTree MutateCandidate(
        ExpressionTree parent, IRandomNumberGenerator random, ExpressionTreeSearchSpace searchSpace)
    {
        var placement = searchSpace.GetPlacement(parent.RootPoint);
        var builder = placement.CreateBuilder();

        // The builder draws another operation as long as the parent fits to none of its inputs.
        Symbol[] operations = [.. searchSpace.Symbols.Where(symbol => symbol.Arity > 0)];
        var isPossible = builder.TryExpand(builder.Root, random, allowedSymbols: operations, tryContinue: () =>
            builder.Root.TraverseChildren().Any(input => builder.TryAttach(input, parent)));
        while (isPossible && builder.Pending.Count > 0)
            isPossible = builder.TryExpand(builder.Pending[0], random, ExpansionPreference.Shortest);

        return isPossible && builder.TryBuild(out var part) && placement.TryReplace(part, out var child) ? child : parent;
    }
}
#endregion own-insertion
