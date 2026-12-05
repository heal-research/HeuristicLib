using HEAL.HeuristicLib.Encodings.BoolVectors;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Objectives;
using HEAL.HeuristicLib.Operators.Crossovers;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.Tests.TestSupport.Random;

namespace HEAL.HeuristicLib.Tests.Operators.BoolVectors;

public class NPointCrossoverTests
{
    [Fact]
    public void Cross_MatchesReferenceExamplesAndKeepsParentsUnchanged()
    {
        BoolVector first = [false, false, false, false, true, false, false, false, false];
        BoolVector second = [true, true, false, true, false, false, false, false, true];
        NPointCrossover.Cross(first, second, new SequenceRandomNumberGenerator(3.5 / 8), 1)
            .ShouldBe(new BoolVector(false, false, false, false, false, false, false, false, true));
        NPointCrossover.Cross(first, second, new SequenceRandomNumberGenerator(3.5 / 8, 4.5 / 7), 2)
            .ShouldBe(new BoolVector(false, false, false, false, false, false, false, false, false));
        NPointCrossover.Cross(second, first, new SequenceRandomNumberGenerator(3.5 / 8, 4.5 / 7), 2)
            .ShouldBe(new BoolVector(true, true, false, true, true, false, false, false, true));
        first[4].ShouldBeTrue();
        second[4].ShouldBeFalse();
    }

    [Fact]
    public void Cross_CutsOnlyBetweenElements()
    {
        NPointCrossover.Cross([false], [true], new SequenceRandomNumberGenerator(), 1).ShouldBe(new BoolVector(false));
        NPointCrossover.Cross([false, false, false], [true, true, true], new SequenceRandomNumberGenerator(0.99, 0.99), 3)
            .ShouldBe(new BoolVector(false, true, false));
    }

    // Parents of length three have two positions between elements, so the count is clamped to [0, 2], and each zero
    // draw cuts at the first remaining position. Count classes: at most zero copies the first parent without drawing,
    // one cuts once, and a count at or above two switches at every position after the first.
    [Theory]
    [InlineData(int.MinValue, 0, new[] { false, false, false })]
    [InlineData(-1, 0, new[] { false, false, false })]
    [InlineData(0, 0, new[] { false, false, false })]
    [InlineData(1, 1, new[] { false, true, true })]
    [InlineData(2, 2, new[] { false, true, false })]
    [InlineData(3, 2, new[] { false, true, false })]
    [InlineData(int.MaxValue, 2, new[] { false, true, false })]
    public void Cross_ClampsTheCutCountToThePositionsBetweenElements(int numberOfPoints, int draws, bool[] expected)
    {
        var random = new SequenceRandomNumberGenerator(new double[draws]);

        NPointCrossover.Cross([false, false, false], [true, true, true], random, numberOfPoints).ShouldBe(new BoolVector(expected));
    }

    [Fact]
    public void Cross_EmptyParentsGiveAnEmptyChildWithoutDrawing()
    {
        NPointCrossover.Cross([], [], new SequenceRandomNumberGenerator(), 2).ShouldBeEmpty();
    }

    [Fact]
    public void Configuration_ResolvesANonpositiveCutCountAndCopiesTheFirstParent()
    {
        var problem = FuncProblem.Create((BoolVector candidate) => candidate.TrueCount(), new BoolVectorSearchSpace(2), SingleObjective.Minimize);
        var executor = ResolutionScope.Create().For<BoolVector, BoolVectorSearchSpace, IProblem<BoolVector, BoolVectorSearchSpace>>(problem)
            .Resolve(new NPointCrossover { NumberOfPoints = 0 });

        executor.Cross([Parents.From(new BoolVector(false, false), new BoolVector(true, true))], new SequenceRandomNumberGenerator())
            .ShouldHaveSingleItem().ShouldBe(new BoolVector(false, false));
    }

    [Fact]
    public void Cross_UsesExactlyTheRequestedNumberOfDistinctCutsBetweenElementsAcrossSeeds()
    {
        for (var length = 2; length <= 12; length++)
        {
            var first = new BoolVector(Enumerable.Repeat(false, length));
            var second = new BoolVector(Enumerable.Repeat(true, length));
            for (var cuts = 1; cuts < length; cuts++)
            {
                for (var seed = 0; seed < 20; seed++)
                {
                    var child = NPointCrossover.Cross(first, second, RandomNumberGenerator.Create(seed), cuts);
                    child[0].ShouldBeFalse();
                    var transitions = 0;
                    for (var i = 1; i < length; i++)
                        if (child[i] != child[i - 1])
                            transitions++;
                    transitions.ShouldBe(cuts);
                    var reversed = NPointCrossover.Cross(second, first, RandomNumberGenerator.Create(seed), cuts);
                    reversed.ShouldBe(new BoolVector(child.Select(bit => !bit)));
                }
            }
        }
    }
}
