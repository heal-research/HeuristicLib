using HEAL.HeuristicLib.Tests.TestSupport;
using HEAL.HeuristicLib.Tests.TestSupport.Random;
using static HEAL.HeuristicLib.Encodings.SymbolicExpressions.ExpressionDraft;

namespace HEAL.HeuristicLib.Tests.Operators.Mutators.SymbolicExpressionMutators;

public sealed class ShrinkSubtreeMutatorTests
{
    // Two eligible operation points split the draw range at one-half.
    [Theory]
    [InlineData(0.0, "x2", 1)]
    [InlineData(0.49999999999999994, "x2", 1)] // Math.BitDecrement(0.5)
    [InlineData(0.5, "(x0 + x2)", 3)]
    [InlineData(Boundaries.JustBelowOne, "(x0 + x2)", 3)]
    public void MutateCandidate_SelectsOnlyOperationPoints(double draw, string expectedTree, int expectedLength)
    {
        var space = CreateSearchSpace();
        var parent = (Variable("x0") + Variable("x1") * Variable("x2")).Build(space);

        var offspring = new ShrinkSubtreeMutator().MutateCandidate(parent,
            new SequenceRandomNumberGenerator(draw, 0.75), space);

        offspring.ToInfixString().ShouldBe(expectedTree);
        offspring.Length.ShouldBe(expectedLength);
        space.Contains(offspring).ShouldBeTrue();
        parent.ToInfixString().ShouldBe("(x0 + (x1 * x2))");
    }

    [Fact]
    public void Mutate_RebuildsOnlyTheAncestorsOfANestedSelection()
    {
        var searchSpace = CreateSearchSpace();
        var parent = (Variable("x0") + Variable("x1") * Variable("x2")).Build(searchSpace);
        var parentRoot = parent.Root.ShouldBeOfType<BinaryExpressionNode>();

        var offspring = ShrinkSubtreeMutation.Mutate(
            parent,
            new SequenceRandomNumberGenerator(
                0.75, // Select the multiplication from the two operation points.
                0.75), // Sample x2 from the variable symbol.
            searchSpace);

        var offspringRoot = offspring.Root.ShouldBeOfType<BinaryExpressionNode>();
        offspring.ToInfixString().ShouldBe("(x0 + x2)");
        offspringRoot.Left.ShouldBeSameAs(parentRoot.Left);
        offspring.Length.ShouldBe(3);
        searchSpace.Contains(offspring).ShouldBeTrue();
        parent.ToInfixString().ShouldBe("(x0 + (x1 * x2))");
    }

    [Fact]
    public void Mutate_ReturnsTheOriginalTerminalTreeWithoutUsingRandomness()
    {
        var searchSpace = CreateSearchSpace();
        var parent = Variable("x0").Build(searchSpace);

        var offspring = ShrinkSubtreeMutation.Mutate(
            parent,
            new SequenceRandomNumberGenerator(),
            searchSpace);

        offspring.ShouldBeSameAs(parent);
    }

    private static ExpressionTreeSearchSpace CreateSearchSpace() =>
        new(
            maximumLength: 5,
            maximumDepth: 3,
            operations: [Symbols.Addition, Symbols.Multiplication],
            variables: ["x0", "x1", "x2"],
            constants: []);
}
