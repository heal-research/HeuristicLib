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

    [Fact]
    public void Cross_RejectsInvalidInputsBeforeRandomness()
    {
        var random = new SequenceRandomNumberGenerator();
        Should.Throw<ArgumentOutOfRangeException>(() => NPointCrossover.Cross([], [], random, 1));
        Should.Throw<ArgumentOutOfRangeException>(() => NPointCrossover.Cross([true], [false], random, 2));
        Should.Throw<ArgumentOutOfRangeException>(() => NPointCrossover.Cross([true], [false], random, 0));
    }

    [Fact]
    public void Configuration_RejectsNonpositiveCutCountsDuringResolution()
    {
        var problem = FuncProblem.Create((BoolVector candidate) => candidate.TrueCount(), new BoolVectorSearchSpace(2), SingleObjective.Minimize);
        var scope = ResolutionScope.Create().For<BoolVector, BoolVectorSearchSpace, IProblem<BoolVector, BoolVectorSearchSpace>>(problem);
        Should.Throw<InvalidOperationException>(() => scope.Resolve(new NPointCrossover { NumberOfPoints = 0 }));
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
