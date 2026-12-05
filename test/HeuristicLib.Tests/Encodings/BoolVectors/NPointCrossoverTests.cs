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
        NPointCrossover.Cross(first, second, new SequenceRandomNumberGenerator(4.0 / 9), 1)
            .ShouldBe(new BoolVector(false, false, false, false, false, false, false, false, true));
        NPointCrossover.Cross(first, second, new SequenceRandomNumberGenerator(4.0 / 9, 5.0 / 8), 2)
            .ShouldBe(new BoolVector(false, false, false, false, false, false, false, false, false));
        NPointCrossover.Cross(second, first, new SequenceRandomNumberGenerator(4.0 / 9, 5.0 / 8), 2)
            .ShouldBe(new BoolVector(true, true, false, true, true, false, false, false, true));
        first[4].ShouldBeTrue();
        second[4].ShouldBeFalse();
    }

    [Fact]
    public void Cross_CanCutAtZeroAndAtEveryPosition()
    {
        NPointCrossover.Cross([false], [true], new SequenceRandomNumberGenerator(0), 1).ShouldBe(new BoolVector(true));
        NPointCrossover.Cross([false, false, false], [true, true, true], new SequenceRandomNumberGenerator(0, 0, 0), 3)
            .ShouldBe(new BoolVector(true, false, true));
    }

    // The count is clamped to [0, 3] for parents of length three, and each zero draw cuts at the first remaining
    // position. Count classes: at most zero copies the first parent without drawing, one and two are the edges of the
    // interior, and a count at or above the length cuts at every position.
    [Theory]
    [InlineData(int.MinValue, 0, new[] { false, false, false })]
    [InlineData(-1, 0, new[] { false, false, false })]
    [InlineData(0, 0, new[] { false, false, false })]
    [InlineData(1, 1, new[] { true, true, true })]
    [InlineData(2, 2, new[] { true, false, false })]
    [InlineData(3, 3, new[] { true, false, true })]
    [InlineData(4, 3, new[] { true, false, true })]
    [InlineData(int.MaxValue, 3, new[] { true, false, true })]
    public void Cross_ClampsTheCutCountToTheParentLength(int numberOfPoints, int draws, bool[] expected)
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
    public void Cross_UsesExactlyTheRequestedNumberOfDistinctCutsAcrossSeeds()
    {
        for (var length = 1; length <= 12; length++)
        {
            var first = new BoolVector(Enumerable.Repeat(false, length));
            var second = new BoolVector(Enumerable.Repeat(true, length));
            for (var cuts = 1; cuts <= length; cuts++)
            {
                for (var seed = 0; seed < 20; seed++)
                {
                    var child = NPointCrossover.Cross(first, second, RandomNumberGenerator.Create(seed), cuts);
                    var transitions = child[0] ? 1 : 0;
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
