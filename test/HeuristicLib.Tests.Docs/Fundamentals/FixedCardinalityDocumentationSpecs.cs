#region fixed-cardinality-imports
using HEAL.HeuristicLib.Algorithms;
using HEAL.HeuristicLib.Encodings.BoolVectors;
using HEAL.HeuristicLib.Objectives;
using HEAL.HeuristicLib.Operators.Creators;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.Random;
#endregion fixed-cardinality-imports
using System.Globalization;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.Tests.Docs.Fundamentals;

#region fixed-cardinality-creator
public sealed record RandomSelectionCreator : SingleCandidateCreator<BoolVector, FixedCardinalityBoolVectorSearchSpace>
{
    public override BoolVector CreateCandidate(
        IRandomNumberGenerator random,
        FixedCardinalityBoolVectorSearchSpace searchSpace)
    {
        var positions = Enumerable.Range(0, searchSpace.Length)
            .Shuffle(random)
            .Take(searchSpace.Cardinality)
            .ToHashSet();

        return new BoolVector(Enumerable.Range(0, searchSpace.Length).Select(positions.Contains));
    }
}
#endregion fixed-cardinality-creator

public sealed class FixedCardinalityDocumentationSpecs
{
    [Fact]
    public async Task ASelectionOfExactlyThreeItemsIsSearchedWithACustomCreatorAndTheSwapMutator()
    {
        // The page shows the output of an invariant-culture console.
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;

#pragma warning disable xUnit1051 // The displayed program has no cancellation token.
        #region fixed-cardinality-run
        double[] scores = [4, 9, 2, 7, 5, 8, 1, 6];
        var selection = new FixedCardinalityBoolVectorSearchSpace(length: scores.Length, cardinality: 3);
        var problem = FuncProblem.Create(
            (BoolVector chosen) => scores.Where((_, item) => chosen[item]).Sum(),
            selection,
            SingleObjective.Maximize);

        var algorithm = HillClimber.Create(new RandomSelectionCreator(), new BitSwapMutator());
        var state = await algorithm.RunToCompletionAsync(problem, RandomNumberGenerator.Create(seed: 42));

        Console.WriteLine($"Total score: {state.EvaluatedCandidate.ObjectiveVector[0]}");
        #endregion fixed-cardinality-run
#pragma warning restore xUnit1051

        // The page quotes this output, the sum of the three highest scores.
        PrintedOutput.Lines().ShouldBe(["Total score: 24"]);
        selection.Contains(state.EvaluatedCandidate.Candidate).ShouldBeTrue();
    }

    [Fact]
    public void TheOperatorsOfTheUnconstrainedSpaceAreRefusedOverAFixedCardinality()
    {
        var selection = new FixedCardinalityBoolVectorSearchSpace(length: 8, cardinality: 3);
        var problem = FuncProblem.Create((BoolVector chosen) => chosen.TrueCount(), selection, SingleObjective.Maximize);
        var valid = EvolutionStrategy.Create(new RandomSelectionCreator(), new BitSwapMutator());

        Refusal(valid).ShouldBeNull();
        Refusal(valid with { Creator = new RandomBoolVectorCreator() }).ShouldNotBeNull().ShouldContain("RandomBoolVectorCreator was not written for an execution over FixedCardinalityBoolVectorSearchSpace");
        Refusal(valid with { Mutator = new BitFlipMutator() }).ShouldNotBeNull().ShouldContain("BitFlipMutator was not written for an execution over FixedCardinalityBoolVectorSearchSpace");
        Refusal(valid with { Crossover = new BitUniformCrossover() }).ShouldNotBeNull().ShouldContain("BitUniformCrossover was not written for an execution over FixedCardinalityBoolVectorSearchSpace");
        Refusal(valid with { Crossover = new NPointCrossover() }).ShouldNotBeNull().ShouldContain("NPointCrossover does not ensure Cardinality(3)");

        // Only a failed validation counts, not any other exception.
        string? Refusal(EvolutionStrategy<BoolVector> algorithm)
        {
            var exception = Record.Exception(() => algorithm.CreateRun(
                problem, RandomNumberGenerator.Create(seed: 1), cancellationToken: TestContext.Current.CancellationToken));
            return exception?.ShouldBeOfType<InvalidOperationException>().Message;
        }
    }

    [Fact]
    public async Task AGeneticAlgorithmKeepsTheCardinalityWithACrossoverThatPassesOnOneParent()
    {
        var selection = new FixedCardinalityBoolVectorSearchSpace(length: 8, cardinality: 3);
        var problem = FuncProblem.Create((BoolVector chosen) => chosen.TrueCount(), selection, SingleObjective.Maximize);
        var algorithm = GeneticAlgorithm.Create(
            new RandomSelectionCreator(), new RandomCrossover<BoolVector>(), new BitSwapMutator(), populationSize: 10, maximumGenerations: 5);

        var state = await algorithm.RunToCompletionAsync(
            problem, RandomNumberGenerator.Create(seed: 1), cancellationToken: TestContext.Current.CancellationToken);

        state.Population.Candidates.ShouldAllBe(candidate => selection.Contains(candidate));
    }
}
