using HEAL.HeuristicLib.Tests.TestSupport;
using HEAL.HeuristicLib.Tests.TestSupport.Random;
using static HEAL.HeuristicLib.SymbolicRegression.ExpressionDraft;

namespace HEAL.HeuristicLib.Tests.SymbolicRegression.Crossovers;

public sealed class SubtreeCrossoverTests
{
    // The donor root adds two nodes at depth one, so it fits only when both limits admit it.
    [Theory]
    [InlineData(3, 3, false, 3, 2)]
    [InlineData(5, 2, false, 3, 2)]
    [InlineData(5, 3, true, 5, 3)]
    public void Cross_UsesTheDonorRootOnlyWhenBothLimitsAllowIt(
        int maximumLength, int maximumDepth, bool donorRootFits, int expectedLength, int expectedDepth)
    {
        var space = new ExpressionTreeSearchSpace(
            maximumLength, maximumDepth,
            [Symbols.Addition, Symbols.Variable(["x0", "x1", "x2", "x3"])]);
        var recipient = (Variable("x0") + Variable("x1")).Build(space);
        var donor = (Variable("x2") + Variable("x3")).Build(space);
        var expected = donorRootFits ? donor.Root : donor.Root.GetChild(0);
        var random = new SequenceRandomNumberGenerator(0.9, 0.0); // Select the right leaf and then the first eligible donor.

        var offspring = SubtreeCrossover.Cross(recipient, donor, random, space);

        offspring.Root.GetChild(0).ShouldBeSameAs(recipient.Root.GetChild(0));
        offspring.Root.GetChild(1).ShouldBeSameAs(expected);
        offspring.Length.ShouldBe(expectedLength);
        offspring.Depth.ShouldBe(expectedDepth);
        space.Contains(offspring).ShouldBeTrue();
    }

    [Fact]
    public void CrossParents_FallsBackToTerminalsInBothParentsWhenInternalNodesAreAbsent()
    {
        var space = new ExpressionTreeSearchSpace(1, 1, [Symbols.Variable(["x0", "x1"])]);
        var parents = Parents.From(Variable("x0").Build(space), Variable("x1").Build(space));
        const double nextDraw = 0.625;
        var random = new SequenceRandomNumberGenerator(0.0, 0.0, nextDraw);

        var offspring = CreateCrossover(1.0).CrossParents(parents, random, space);

        offspring.Root.ShouldBeSameAs(parents.Parent2.Root);
        random.NextDouble().ShouldBe(nextDraw);
    }

    [Fact]
    public void CrossParents_FallsBackWhenThePreferredDonorCategoryDoesNotFit()
    {
        var space = new ExpressionTreeSearchSpace(2, 3, [Symbols.Negation, Symbols.Variable(["x0", "x1"])]);
        var parents = Parents.From(Negate(Variable("x0")).Build(space), Negate(Variable("x1")).Build(space));
        const double nextDraw = 0.625;
        var random = new SequenceRandomNumberGenerator(0.5, 0.0, nextDraw); // Choose a terminal destination and prefer an internal donor.

        var offspring = CreateCrossover(0.5).CrossParents(parents, random, space);

        offspring.ToInfixString().ShouldBe("negate(x1)");
        offspring.Root.GetChild(0).ShouldBeSameAs(parents.Parent2.Root.GetChild(0));
        random.NextDouble().ShouldBe(nextDraw);
    }

    // The second eligible terminal replaces the first selection when its index draw lands below one-half.
    [Theory]
    [InlineData(0.49999999999999994, "(x0 + x2)")] // Math.BitDecrement(0.5)
    [InlineData(0.5, "(x2 + x1)")]
    public void CrossParents_SelectsBetweenMultipleTerminalsInThePreferredCategory(double destinationDraw, string expectedTree)
    {
        var space = new ExpressionTreeSearchSpace(3, 2, [Symbols.Addition, Symbols.Variable(["x0", "x1", "x2"])]);
        var parents = Parents.From((Variable("x0") + Variable("x1")).Build(space), Variable("x2").Build(space));
        const double nextDraw = 0.625;
        var random = new SequenceRandomNumberGenerator(0.0, destinationDraw, 0.0, nextDraw);

        var offspring = CreateCrossover(0.0).CrossParents(parents, random, space);

        offspring.ToInfixString().ShouldBe(expectedTree);
        random.NextDouble().ShouldBe(nextDraw);
    }

    [Fact]
    public void Cross_PreservesAggregateContainmentForNonCanonicalVariableOrigins()
    {
        var origin = new VariableSymbol(["x0", "x1"]);
        var parent1 = ExpressionTree.FromNode(origin.CreateNode("x0"));
        var parent2 = ExpressionTree.FromNode(origin.CreateNode("x1"));
        var searchSpace = new ExpressionTreeSearchSpace(1, 1,
        [
            new VariableSymbol(["x0"]),
            new VariableSymbol(["x1"])
        ]);

        var offspring = SubtreeCrossover.Cross(
            parent1,
            parent2,
            new SequenceRandomNumberGenerator(0.0),
            searchSpace);

        searchSpace.Contains(parent1).ShouldBeTrue();
        searchSpace.Contains(parent2).ShouldBeTrue();
        offspring.ToInfixString().ShouldBe("x1");
        searchSpace.Contains(offspring).ShouldBeTrue();
    }

    [Fact]
    public void Cross_SelectsTheConfiguredDestinationAndDonor()
    {
        var searchSpace = new ExpressionTreeSearchSpace(
            maximumLength: 9, maximumDepth: 4,
            symbols: [Symbols.Addition, Symbols.Multiplication, Symbols.Variable(["x0", "x1"]), Symbols.Constant(2.0)]);
        var parent1 = (Variable("x0") + Constant(2.0) * Variable("x1")).Build(searchSpace);
        var parent2 = ((Variable("x1") + Variable("x0")) * Constant(2.0)).Build(searchSpace);
        var parent1Root = parent1.Root;
        var parent2Root = parent2.Root;
        var donor = parent2Root.GetChild(0).GetChild(1);
        var random = new SequenceRandomNumberGenerator(
            0.5,   // Destination: parent1's multiplication subtree at preorder index 2.
            0.75); // Donor: all five of parent2's nodes fit the limits, and this picks the fourth, its x0 node.

        var offspring = SubtreeCrossover.Cross(
            parent1,
            parent2,
            random,
            searchSpace);

        offspring.ToInfixString().ShouldBe("(x0 + x0)");
        searchSpace.Contains(offspring).ShouldBeTrue();
        parent1.ToInfixString().ShouldBe("(x0 + (2 * x1))");
        parent2.ToInfixString().ShouldBe("((x1 + x0) * 2)");
        var offspringRoot = offspring.Root;
        offspringRoot.GetChild(0).ShouldBeSameAs(parent1Root.GetChild(0));
        offspringRoot.GetChild(1).ShouldBeSameAs(donor);
    }

    [Fact]
    public void Cross_RejectsDonorBranchesThatWouldExceedTheLimits()
    {
        var searchSpace = new ExpressionTreeSearchSpace(
            maximumLength: 1, maximumDepth: 1,
            symbols: [Symbols.Addition, Symbols.Variable(["x0", "x1"]), Symbols.Parameter()]);
        var parent1 = Variable("x1").Build(searchSpace);
        var unrestricted = new ExpressionTreeSearchSpace(7, 3, [Symbols.Addition, Symbols.Variable(["x0", "x1"]), Symbols.Parameter()]);
        var parent2 = (Variable("x0") + Variable("x1")).Build(unrestricted);
        var random = new SequenceRandomNumberGenerator(
            0.0,  // The only destination node.
            0.25); // Choose x0, the first of the two terminal donors that fit the limits.

        var offspring = SubtreeCrossover.Cross(
            parent1,
            parent2,
            random,
            searchSpace);

        offspring.ToInfixString().ShouldBe("x0");
        offspring.Length.ShouldBe(1);
        offspring.Depth.ShouldBe(1);
        searchSpace.Contains(offspring).ShouldBeTrue();
    }

    [Theory]
    [InlineData(double.NaN, 0.0, 0.0, "negate(x1)")]
    [InlineData(double.NegativeInfinity, 0.0, 0.0, "negate(x1)")]
    [InlineData(Boundaries.JustBelowZero, 0.0, 0.0, "negate(x1)")]
    [InlineData(0.0, 0.0, 0.0, "negate(x1)")]
    [InlineData(Boundaries.JustAboveZero, 0.0, 0.0, "sqrt(x1)")]
    [InlineData(0.5, 0.49999999999999994, 0.5, "x1")]
    [InlineData(0.5, 0.5, 0.49999999999999994, "negate(sqrt(x1))")]
    [InlineData(Boundaries.JustBelowOne, Boundaries.JustBelowOne, Boundaries.JustBelowOne, "negate(x1)")]
    [InlineData(1.0, Boundaries.JustBelowOne, Boundaries.JustBelowOne, "sqrt(x1)")]
    [InlineData(Boundaries.JustAboveOne, Boundaries.JustBelowOne, Boundaries.JustBelowOne, "sqrt(x1)")]
    [InlineData(double.PositiveInfinity, Boundaries.JustBelowOne, Boundaries.JustBelowOne, "sqrt(x1)")]
    public void PreferInternalNodes_ChoosesDestinationAndDonorIndependently(
        double probability, double destinationDraw, double donorDraw, string expected)
    {
        var searchSpace = new ExpressionTreeSearchSpace(
            maximumLength: 3, maximumDepth: 3,
            symbols: [Symbols.Negation, Symbols.SquareRoot, Symbols.Variable(["x0", "x1"]), Symbols.Parameter()]);
        var parents = Parents.From(Negate(Variable("x0")).Build(searchSpace), Sqrt(Variable("x1")).Build(searchSpace));
        var crossover = CreateCrossover(probability);

        var offspring = crossover.CrossParents(parents, new SequenceRandomNumberGenerator(destinationDraw, donorDraw), searchSpace);

        offspring.ToInfixString().ShouldBe(expected);
        searchSpace.Contains(offspring).ShouldBeTrue();
    }

    // The donor is the root k * m of the second parent. Its k gives way to the k that stays, and its m is new.
    [Fact]
    public void Cross_KeepsTheSharedNumbersOfTheRecipientAndImportsNewOnes()
    {
        var k = Symbols.Parameter("k", 0.0);
        var m = Symbols.Parameter("m", 0.0);
        var space = new ExpressionTreeSearchSpace(5, 3, [Symbols.Multiplication, k, m]);
        var recipient = (Parameter("k", 2.0) * Parameter("m", 3.0)).Build(space);
        var donor = (Parameter("k", 5.0) * Parameter("m", 7.0)).Build(space);
        var random = new SequenceRandomNumberGenerator(0.9, 0.0); // Select the right leaf and then the donor root.

        var offspring = SubtreeCrossover.Cross(recipient, donor, random, space);

        offspring.ToInfixString().ShouldBe("(2 * (2 * 7))");
        offspring.GetParameters().Select(parameter => parameter.Name).ShouldBe(["k", "m"]);
        space.Contains(offspring).ShouldBeTrue();
        recipient.ToInfixString().ShouldBe("(2 * 3)");
        donor.ToInfixString().ShouldBe("(5 * 7)");
    }

    private static SubtreeCrossover CreateCrossover(double internalNodeProbability)
    {
        var selection = PointSelection.PreferInternalNodes(internalNodeProbability);
        return new SubtreeCrossover { DestinationSelection = selection, DonorSelection = selection };
    }

    // The children come from the version in which the crossover had the probability as a number of its own.
    [Fact]
    public void PreferInternalNodes_GivesTheSameChildrenAsTheEarlierSetting()
    {
        var searchSpace = new ExpressionTreeSearchSpace(12, 5, [Symbols.Addition, Symbols.Multiplication, Symbols.Logarithm, Symbols.Variable(["x", "y", "z"])]);

        CrossWithSixSeeds(searchSpace, "x * y + log(z)", "log(x + z) * y").ShouldBe(
        [
            "x", "((z * y) + log(z))", "((x * y) + (x + z))", "(log((x + z)) * y)", "(log((x + z)) + log(z))", "((x * log((x + z))) + log(z))"
        ]);
    }

    // The draw depends on the order of the possible parts, which is that of the donor from its root.
    [Fact]
    public void ACrossoverWithTypes_GivesTheSameChildrenForTheSameSeed()
    {
        var inputs = new DataSchema([new("x"), new("y"), new("b", DType.Boolean)]);
        var searchSpace = new ExpressionTreeSearchSpace(12, 5, [Symbols.Addition, Symbols.Less, Symbols.If, Symbols.Logarithm, Symbols.Variable(["x", "y", "b"])], inputs);

        CrossWithSixSeeds(searchSpace, "if(less(x, y), x, log(y))", "log(x) + if(b, y, x + y)").ShouldBe(
        [
            "y", "if(less(log(x), y), x, log(y))", "if(less(x, y), x, if(b, y, (x + y)))", "(log(x) + if(b, y, (x + y)))", "if(b, x, log(y))", "if(less(x, (x + y)), x, log(y))"
        ]);
    }

    private static IEnumerable<string> CrossWithSixSeeds(ExpressionTreeSearchSpace searchSpace, string first, string second)
    {
        var selection = PointSelection.PreferInternalNodes(0.7);
        return Enumerable.Range(1, 6).Select(seed => SubtreeCrossover.Cross(
            InfixExpressionParser.Parse(first), InfixExpressionParser.Parse(second), RandomNumberGenerator.Create(seed), searchSpace, selection, selection).ToInfixString());
    }
}
