using HEAL.HeuristicLib.Tests.TestSupport.Random;
using static HEAL.HeuristicLib.SymbolicRegression.ExpressionDraft;

namespace HEAL.HeuristicLib.Tests.SymbolicRegression.Mutators;

public sealed class SubtreeMutatorTests
{
    // A binary replacement fits when the selected leaf has spare depth and space for two more nodes.
    [Theory]
    [InlineData(5, 4, new[] { 0.3, 0.75 }, "(x1 + (x1 * x0))", 5)]
    [InlineData(7, 3, new[] { 0.7, 0.0 }, "(x0 + (x0 * x0))", 5)]
    [InlineData(7, 3, new[] { 0.3, 0.0, 0.75, 0.0 }, "((x1 + x0) + (x1 * x0))", 7)]
    public void MutateCandidate_UsesTheLengthAndDepthAvailableAtTheSelectedPoint(
        int maximumLength, int maximumDepth, double[] draws, string expectedTree, int expectedLength)
    {
        var space = new ExpressionTreeSearchSpace(maximumLength, maximumDepth, [Symbols.Addition, Symbols.Multiplication],
            ["x0", "x1"], constants: []);
        var parent = (Variable("x0") + Variable("x1") * Variable("x0")).Build(space);

        var offspring = new SubtreeMutator().MutateCandidate(parent, new SequenceRandomNumberGenerator(draws), space);

        offspring.ToInfixString().ShouldBe(expectedTree);
        offspring.Length.ShouldBe(expectedLength);
        offspring.Depth.ShouldBe(3);
        space.Contains(offspring).ShouldBeTrue();
    }

    [Fact]
    public void Mutate_PreservesAggregateContainmentForANonCanonicalVariableOrigin()
    {
        var origin = new VariableSymbol(["x0", "x1"]);
        var parent = ExpressionTree.FromNode(origin.CreateNode("x0"));
        var searchSpace = new ExpressionTreeSearchSpace(1, 1,
        [
            new VariableSymbol(["x0"]),
            new VariableSymbol(["x1"])
        ]);

        var offspring = SubtreeMutator.Mutate(
            parent,
            new SequenceRandomNumberGenerator(0.0, 0.9),
            searchSpace);

        searchSpace.Contains(parent).ShouldBeTrue();
        offspring.ToInfixString().ShouldBe("x1");
        searchSpace.Contains(offspring).ShouldBeTrue();
    }

    [Fact]
    public void Mutate_ReplacesTheSelectedSubtreeWithinItsRemainingBudgets()
    {
        var searchSpace = new ExpressionTreeSearchSpace(
            maximumLength: 7,
            maximumDepth: 4,
            operations: [Symbols.Addition, Symbols.Multiplication],
            variables: ["x0", "x1"],
            constants: []);
        var parent = (Variable("x0") + Variable("x1") * Variable("x0")).Build(searchSpace);
        var parentRoot = parent.Root;
        var random = new SequenceRandomNumberGenerator(
            0.5,  // Select the multiplication subtree at preorder index 2.
            0.0,  // Create an addition as the replacement root.
            0.0,  // Allocate one node to the first child.
            0.75, // Sample x1.
            0.0,  // Allocate one node to the second child.
            0.0); // Sample x0.

        var offspring = SubtreeMutator.Mutate(parent, random, searchSpace);

        offspring.ToInfixString().ShouldBe("(x0 + (x1 + x0))");
        offspring.Length.ShouldBe(5);
        offspring.Depth.ShouldBe(3);
        searchSpace.Contains(offspring).ShouldBeTrue();
        parent.ToInfixString().ShouldBe("(x0 + (x1 * x0))");
        offspring.Root.GetChild(0).ShouldBeSameAs(parentRoot.GetChild(0));
    }

    [Fact]
    public void Mutate_ReusesTheValueOfASharedParameter()
    {
        var searchSpace = new ExpressionTreeSearchSpace(3, 2, [Symbols.Parameter("a", 4.0)]);
        var parent = Parameter("a", 4.0).Build(searchSpace).WithParameter("a", 9.0);

        var offspring = SubtreeMutator.Mutate(parent, new SequenceRandomNumberGenerator(0.0, 0.0), searchSpace);

        offspring.GetParameter<double>("a").Value.ShouldBe(9.0);
    }
}
