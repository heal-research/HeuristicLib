using System.Diagnostics.CodeAnalysis;
using HEAL.HeuristicLib.Composition;
using HEAL.HeuristicLib.Evolutionary;
using HEAL.HeuristicLib.MachineLearning;
using HEAL.HeuristicLib.Numerics;
using HEAL.HeuristicLib.SymbolicRegression;
using static HEAL.HeuristicLib.SymbolicRegression.ExpressionDraft;

namespace HEAL.HeuristicLib.Tests.ApiUsageSpecs.SymbolicRegression;

// Shows searches over tables with arrays, and operators that respect the types of a formula.
public class TypedSearchSpecs
{
    private static readonly RegressionData Spectra = CreateSpectra();

    // The table alone describes the search. No column needs a feature that is calculated before.
    [Fact]
    public async Task ASearchFindsAFormulaOverAnArray()
    {
        var searchSpace = new ExpressionTreeSearchSpace(inputs: Spectra.Inputs.Schema, maximumLength: 12, maximumDepth: 5);
        var problem = new SymbolicRegressionProblem(Spectra, searchSpace, useLinearScaling: true);
        var algorithm = GeneticAlgorithm.Create(
            new RampedHalfAndHalfTreeCreator(),
            new SubtreeCrossover(),
            ChoosePerItemOperator.Create(new SubtreeMutator(), new NodeReplacementMutator(), new LocalPerturbationMutator()),
            selector: TournamentSelector.For(problem, tournamentSize: 3),
            populationSize: 200,
            maximumGenerations: 20,
            mutationRate: 0.25);

        var result = await algorithm.RunToCompletionAsync(problem, RandomNumberGenerator.Create(1), cancellationToken: TestContext.Current.CancellationToken);

        result.Population.EvaluatedCandidates.BestMedianWorst(problem.Objective).Best.ObjectiveVector[0].ShouldBe(0.0, tolerance: 1e-12);
    }

    [Fact]
    public void ASearchSpaceIsLimitedToOneTypeOfResult()
    {
        var inputs = Spectra.Inputs.Schema;
        var searchSpace = new ExpressionTreeSearchSpace(inputs: inputs, symbols: [.. Symbols.Defaults(inputs), .. Symbols.ComparisonOperations]);

        var conditions = searchSpace.ForResult(new ExpressionType(DType.Boolean));

        conditions.Contains((Mean(Variable("spectrum")) > Variable("temperature")).Build()).ShouldBeTrue();
        conditions.Contains(Variable("temperature").Build()).ShouldBeFalse();
        // One truth value for each element of the spectrum
        conditions.Contains((Variable("spectrum") > Variable("temperature")).Build()).ShouldBeFalse();
    }

    [Fact]
    public void AFormulaReadsElementsAndSegments()
    {
        var spectrum = Variable("spectrum");
        var table = new DataFrame([Series.FromRows("spectrum", [[1.0, 2.0, 4.0, 8.0], [0.0, 1.0, 0.0, 3.0]])]);

        var formula = (spectrum[^1] - Mean(spectrum[..2])).Build();

        formula.Evaluate<double>(table).GetValues().ToArray().ShouldBe([6.5, 2.5]);
        formula.ToInfixString().ShouldBe("(spectrum[^1] - mean(spectrum[..2]))");
        InfixExpressionParser.Parse("spectrum[^1] - mean(spectrum[..2])").ShouldBe(formula);
    }

    // Some languages count positions from one and include the end of a segment.
    [Fact]
    public void AnOwnFormatterWritesPositionsInItsLanguage()
    {
        var formatter = new OneBasedFormatter();

        formatter.Format(Variable("spectrum")[0].Build()).ShouldBe("spectrum[1]");
        formatter.Format(Mean(Variable("spectrum")[1..3]).Build()).ShouldBe("mean(spectrum[2:3])");
    }

    // The creator chooses the shape. The builder offers only what fits to the types, the length and the depth.
    [Fact]
    public void AnOwnCreatorBuildsAFormulaStepByStep()
    {
        var searchSpace = new ExpressionTreeSearchSpace(inputs: Spectra.Inputs.Schema).ForResult(new ExpressionType());
        var random = RandomNumberGenerator.Create(42);
        var parent = InfixExpressionParser.Parse("mean(spectrum) + temperature");

        searchSpace.GetRootPlacement().TryCreate(random, new ReductionCreator(), out var formula).ShouldBeTrue();
        var mutated = new SubtreeMutator { Creator = new ReductionCreator() }.MutateCandidate(parent, random, searchSpace);

        formula.ShouldNotBeNull();
        searchSpace.Contains(formula).ShouldBeTrue();
        searchSpace.Contains(mutated).ShouldBeTrue();
    }

    // Prior knowledge can replace any part of a formula where it fits.
    [Fact]
    public void AnOwnMutatorReplacesAPartOnlyWhereItFits()
    {
        var searchSpace = new ExpressionTreeSearchSpace(inputs: Spectra.Inputs.Schema).ForResult(new ExpressionType());
        var parent = InfixExpressionParser.Parse("mean(spectrum) + temperature");
        var spectrum = parent.RootPoint.Child(0).Child(0);
        var temperature = parent.RootPoint.Child(1);
        var range = InfixExpressionParser.Parse("max(spectrum) - min(spectrum)");

        searchSpace.GetPlacement(temperature).TryReplace(range, out var changed).ShouldBeTrue();
        changed.ShouldNotBeNull().ToInfixString().ShouldBe("(mean(spectrum) + (max(spectrum) - min(spectrum)))");
        // The mean needs an array.
        searchSpace.GetPlacement(spectrum).TryReplace(range, out _).ShouldBeFalse();
    }

    private sealed class OneBasedFormatter : ExpressionFormatter
    {
        protected override string FormatOperation(FunctionSymbol symbol, IReadOnlyList<string> children) => FormatFunction(children, symbol.Name);

        protected override string FormatSelection(ExpressionNode array, string formattedArray, Index index) => $"{formattedArray}[{index.Value + 1}]";

        protected override string FormatSelection(ExpressionNode array, string formattedArray, Range range) =>
            $"{formattedArray}[{range.Start.Value + 1}:{range.End.Value}]";
    }

    private sealed record ReductionCreator : ISubtreeCreator
    {
        public bool TryCreateSubtree(IRandomNumberGenerator random, ExpressionPlacement placement, [NotNullWhen(true)] out ExpressionTree? subtree)
        {
            subtree = null;
            var builder = placement.CreateBuilder();
            FunctionSymbol[] reductions = [.. builder.GetAllowedSymbols(builder.Root, arity: 1).OfType<FunctionSymbol>().Where(symbol => symbol != Symbols.Not)];
            if (reductions.Length > 0)
                builder.TryExpand(builder.Root, reductions[random.NextInt(reductions.Length)]);

            while (builder.Pending.Count > 0)
            {
                if (!builder.TryExpand(builder.Pending[^1], random, ExpansionPreference.Shortest))
                    return false;
            }

            return builder.TryBuild(out subtree);
        }
    }

    // The target is 3 * (mean(spectrum) + temperature) + 1.
    private static RegressionData CreateSpectra()
    {
        var random = RandomNumberGenerator.Create(7);
        double[][] spectra = [.. Enumerable.Range(0, 30).Select(_ => random.NextDoubles(5))];
        var temperatures = random.NextDoubles(30);
        var target = spectra.Zip(temperatures, (spectrum, temperature) => (3.0 * (spectrum.Average() + temperature)) + 1.0);
        return new RegressionData(
            new DataFrame([Series.FromRows("spectrum", spectra), new Series<double>("temperature", temperatures)]),
            new Series<double>("y", target));
    }
}
