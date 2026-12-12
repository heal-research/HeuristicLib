using HEAL.HeuristicLib.Encodings.BoolVectors;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.SearchSpaces;
using HEAL.HeuristicLib.Tests.TestSupport.Random;

// Deliberately not mirroring the folder: a HEAL.HeuristicLib.Tests.Encodings namespace would shadow
// HEAL.HeuristicLib.Encodings for every unqualified reference elsewhere in this assembly.
namespace HEAL.HeuristicLib.Tests.Operators.BoolVectors;

public class BoolVectorOperatorTests
{
    /// <summary>
    /// The encoding is only usable if a complete algorithm can be assembled from operators the library ships, so this
    /// runs one rather than checking the three in isolation.
    /// </summary>
    [Fact]
    public async Task GeneticAlgorithmOverBoolVectors_AssemblesFromShippedOperatorsAndImproves()
    {
        var searchSpace = new BoolVectorSearchSpace(24);
        var problem = FuncProblem.Create(
            evaluateFunc: (BoolVector candidate) => -candidate.TrueCount(),
            encoding: searchSpace,
            objective: SingleObjective.Minimize);

        var algorithm = GeneticAlgorithm.Create(
            new RandomBoolVectorCreator(),
            new BitUniformCrossover(),
            new BitFlipMutator(),
            populationSize: 40,
            maximumGenerations: 60);

        var finalState = await algorithm.RunToCompletionAsync(
            problem,
            RandomNumberGenerator.Create(seed: 42),
            cancellationToken: TestContext.Current.CancellationToken);

        var best = finalState.Population.EvaluatedCandidates
            .MinBy(candidate => candidate.ObjectiveVector, problem.Objective.GetRequiredTotalOrder())!;

        best.Candidate.Count.ShouldBe(24);
        searchSpace.Contains(best.Candidate).ShouldBeTrue();
        best.Candidate.TrueCount().ShouldBeGreaterThan(12);
    }

    // NextBool owns the threshold partition. A draw just below the probability sets the first position and a draw at it
    // leaves the second unset, through both the configured operator and the static entry point.
    [Theory]
    [InlineData(null)]
    [InlineData(0.25)]
    public void RandomBoolVectorCreator_ForwardsItsSetProbability(double? setProbability)
    {
        var searchSpace = new BoolVectorSearchSpace(2);
        var probability = setProbability ?? 0.5;
        double[] draws = [Math.BitDecrement(probability), probability];
        var creator = setProbability is double configuredProbability
            ? new RandomBoolVectorCreator { SetProbability = configuredProbability }
            : new RandomBoolVectorCreator();

        var configured = creator.CreateCandidate(new SequenceRandomNumberGenerator(draws), searchSpace);
        var direct = setProbability is double directProbability
            ? RandomBoolVectorCreator.Create(new SequenceRandomNumberGenerator(draws), searchSpace.Length, directProbability)
            : RandomBoolVectorCreator.Create(new SequenceRandomNumberGenerator(draws), searchSpace);

        configured.ShouldBe([true, false]);
        direct.ShouldBe([true, false]);
    }

    [Fact]
    public void BitUniformCrossover_MatchesBothReferenceExamples()
    {
        BoolVector first = [false, false, false, false, true, false, false, false, false];
        BoolVector second = [true, true, false, true, false, false, false, false, true];
        double[] draws = [0.35, 0.62, 0.18, 0.42, 0.83, 0.76, 0.39, 0.51, 0.36];
        BitUniformCrossover.Cross(new SequenceRandomNumberGenerator(draws), [first, second])
            .ShouldBe(new BoolVector(false, true, false, false, false, false, false, false, false));
        BitUniformCrossover.Cross(new SequenceRandomNumberGenerator(draws), [second, first])
            .ShouldBe(new BoolVector(true, false, false, true, true, false, false, false, true));
        first[4].ShouldBeTrue();
        second[4].ShouldBeFalse();
    }

    [Fact]
    public void BitUniformCrossover_ValidatesParentCountAndAcceptsEmptyCandidates()
    {
        Should.Throw<ArgumentException>(() => BitUniformCrossover.Cross(new SequenceRandomNumberGenerator(), []));
        BitUniformCrossover.Cross(new SequenceRandomNumberGenerator(), [[], []]).ShouldBeEmpty();
    }

    /// <remarks>
    /// The two bool vector mutators differ in exactly this, which is why both exist and why the pre-flight check can
    /// tell them apart.
    /// </remarks>
    [Fact]
    public void TheTwoMutators_DisagreeOnCardinality()
    {
        ICandidateInvariant<BoolVector> cardinality = new BoolVectorCardinality(4);

        new BitSwapMutator().Ensures(cardinality).ShouldBe(true);
        new BitFlipMutator().Ensures(cardinality).ShouldBe(false);
    }
}
