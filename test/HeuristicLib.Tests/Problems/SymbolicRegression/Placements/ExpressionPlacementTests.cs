using System.Diagnostics.CodeAnalysis;
using HEAL.HeuristicLib.Composition;
using HEAL.HeuristicLib.Operators;
using static HEAL.HeuristicLib.SymbolicRegression.ExpressionDraft;

namespace HEAL.HeuristicLib.Tests.SymbolicRegression;

public sealed class ExpressionPlacementTests
{
    private static readonly DataSchema Inputs = new([new("x"), new("b", DType.Boolean), new("v", DType.Float64, [2]), new("w", DType.Float64, [3])]);

    private static readonly ExpressionTreeSearchSpace Space = new ExpressionTreeSearchSpace(
        9, 4, [Symbols.Mean, Symbols.Addition, Symbols.If, Symbols.Segment, Symbols.Variable(["x", "b", "v", "w"]), Symbols.Parameter()], Inputs)
        .ForResult(new ExpressionType());

    [Theory]
    [InlineData("w", "(x + mean(w))")]
    [InlineData("(x + v)", "(x + mean((x + v)))")]
    [InlineData("w[1..]", "(x + mean(w[1..]))")]
    // mean needs an array, and the segment does not exist.
    [InlineData("x", null)]
    [InlineData("b", null)]
    [InlineData("v[1..3]", null)]
    // Another symbol, too long and too deep.
    [InlineData("mean(v) * v", null)]
    [InlineData("v + (v + (v + v))", null)]
    [InlineData("v + (v + v)", null)]
    public void AReplacement_FitsToThePlaceOrChangesNothing(string part, string? expected)
    {
        var parent = InfixExpressionParser.Parse("x + mean(v)");
        var placement = Space.GetPlacement(parent.RootPoint.Child(1).Child(0));
        var subtree = InfixExpressionParser.Parse(part);

        placement.Allows(subtree).ShouldBe(expected is not null);
        placement.Allows(subtree.RootPoint).ShouldBe(expected is not null);
        placement.TryReplace(subtree, out var child).ShouldBe(expected is not null);
        child?.ToInfixString().ShouldBe(expected);
        parent.ToInfixString().ShouldBe("(x + mean(v))");
    }

    [Fact]
    public void APlace_KnowsItsLimitsAndWhatStays()
    {
        var parent = InfixExpressionParser.Parse("x + mean(v + w[0..2])");
        var placement = Space.GetPlacement(parent.RootPoint.Child(1).Child(0));

        placement.HasRestrictions.ShouldBeTrue();
        placement.MaximumLength.ShouldBe(6);
        placement.MaximumDepth.ShouldBe(2);
        placement.GetCandidateFullDepths().ShouldBe([1, 2]);
        placement.TraverseRetainedPoints().Select(point => point.Node.Name).ShouldBe(["+", "variable", "mean"]);
        Space.GetRootPlacement().TraverseRetainedPoints().ShouldBeEmpty();
        Space.GetRootPlacement().Destination.ShouldBeNull();
    }

    // The parent can come from another search space. Its other parts then prevent every replacement.
    [Theory]
    [InlineData("sin(x) + mean(v)")]
    [InlineData("b + mean(v)")]
    [InlineData("(x + x) + ((x + x) + ((x + x) + mean(v)))")]
    public void AParentOutsideTheSearchSpace_AllowsNothing(string formula)
    {
        var parent = InfixExpressionParser.Parse(formula);
        var destination = parent.RootPoint.TraversePreOrder().Last();
        var placement = Space.GetPlacement(destination);

        placement.Allows(InfixExpressionParser.Parse("w")).ShouldBeFalse();
        foreach (var creator in new ISubtreeCreator[] { new GrowTreeCreator(), new FullTreeCreator(), new BalancedTreeCreator(), new ProbabilisticTreeCreator() })
            placement.TryCreate(RandomNumberGenerator.Create(1), creator, out _).ShouldBeFalse();
    }

    [Fact]
    public void AnOwnCreator_NeedNotKnowTheRules()
    {
        var placement = Space.GetRootPlacement();
        var random = RandomNumberGenerator.Create(1);

        placement.TryCreate(random, new FixedCreator("x + mean(v)"), out var fitting).ShouldBeTrue();
        placement.TryCreate(random, new FixedCreator("v + w"), out var misfit).ShouldBeFalse();
        fitting.ShouldNotBeNull().ToInfixString().ShouldBe("(x + mean(v))");
        misfit.ShouldBeNull();
        var parent = InfixExpressionParser.Parse("x + x");
        SubtreeMutator.Mutate(parent, random, Space, new FixedCreator("v")).ShouldBeSameAs(parent);
    }

    // Ordinary search spaces have the same tools, so that an own operator needs no second version.
    [Fact]
    public void AnOrdinarySearchSpace_HasPlacementsToo()
    {
        var space = new ExpressionTreeSearchSpace(7, 3, [Symbols.Addition, Symbols.Sine, Symbols.Variable(["x", "y"])]);
        var random = RandomNumberGenerator.Create(1);
        var parent = InfixExpressionParser.Parse("x + sin(y)");
        var placement = space.GetPlacement(parent.RootPoint.Child(1));
        var builder = placement.CreateBuilder();

        placement.HasRestrictions.ShouldBeFalse();
        while (builder.Pending.Count > 0)
            builder.TryExpand(builder.Pending[^1], random).ShouldBeTrue();
        builder.TryBuild(out var part).ShouldBeTrue();
        placement.TryReplace(part, out var child).ShouldBeTrue();
        space.Contains(child).ShouldBeTrue();
        foreach (var creator in new ISubtreeCreator[] { new GrowTreeCreator(), new FullTreeCreator(), new BalancedTreeCreator(), new ProbabilisticTreeCreator() })
        {
            placement.TryCreate(random, creator, out var created).ShouldBeTrue();
            placement.TryReplace(created, out var changed).ShouldBeTrue();
            space.Contains(changed).ShouldBeTrue();
            space.Contains(SubtreeMutator.Mutate(parent, random, space, creator)).ShouldBeTrue();
        }
    }

    [Fact]
    public void TheMethodsThatDoNotKnowThePlace_NameTheOneThatDoes()
    {
        var random = RandomNumberGenerator.Create(1);

        Action[] calls =
        [
            () => GrowTreeCreator.CreateSubtree(random, Space, 5, 3), () => FullTreeCreator.CreateSubtreeAtDepth(random, Space, 5, 2),
            () => BalancedTreeCreator.CreateSubtree(random, Space, 5, 3), () => ProbabilisticTreeCreator.CreateSubtree(random, Space, 5, 3)
        ];
        calls.ShouldAllBe(call => Should.Throw<ArgumentException>(call, null as string).Message.Contains("ExpressionPlacement.TryCreate"));
    }

    // A full formula needs a depth of 3 because of the mean, but a vector alone would also have depth 1.
    [Fact]
    public void TheFullCreators_UseOnlyPossibleDepths()
    {
        var space = new ExpressionTreeSearchSpace(20, 6, [Symbols.Mean, Symbols.Sine, Symbols.Variable(["v"])], Inputs).ForResult(new ExpressionType());
        var random = RandomNumberGenerator.Create(1);

        space.GetRootPlacement().GetCandidateFullDepths().ShouldBe([2, 3, 4, 5, 6]);
        FullTreeCreator.GetMaximumFeasibleDepth(space).ShouldBe(6);
        FullTreeCreator.Create(random, space, depth: 3).Depth.ShouldBe(3);
        new RampedHalfAndHalfTreeCreator { MaximumDepth = 4 }.Create(6, random, space).Where((_, i) => i % 2 == 0).Select(tree => tree.Depth).ShouldBe([2, 3, 4]);
        SearchConfigurationValidation.Validate(new FullTreeCreator { Depth = 1 }, space).Diagnostics.ShouldHaveSingleItem().Path.ShouldBe("Depth");
    }

    public static TheoryData<string, ExpressionTreeSearchSpace> ImpossibleSpaces { get; } = new()
    {
        { "No formula with these symbols returns Boolean.", Restrict([Symbols.Addition, Symbols.Variable(["x"])], new ExpressionType(DType.Boolean)) },
        { "No formula with these symbols returns Boolean.", Restrict([Symbols.Any, Symbols.Not, Symbols.Variable(["x"])], new ExpressionType(DType.Boolean)) },
        { "A formula that returns Float64 needs a depth of more than 1.", Restrict([Symbols.Mean, Symbols.Variable(["v"])], new ExpressionType()) with { MaximumDepth = 1 } },
        { "A formula that returns Boolean needs at least 3 nodes within a depth of 4, but the maximum length is 2.", Restrict([Symbols.Greater, Symbols.Variable(["x"])], new ExpressionType(DType.Boolean)) with { MaximumLength = 2 } }
    };

    [Theory]
    [MemberData(nameof(ImpossibleSpaces))]
    public void ASearchSpaceWithoutAnyFormula_IsReportedBeforeTheRun(string reason, ExpressionTreeSearchSpace space)
    {
        StatelessCreator<ExpressionTree, ExpressionTreeSearchSpace>[] creators =
            [new GrowTreeCreator(), new FullTreeCreator(), new BalancedTreeCreator(), new ProbabilisticTreeCreator(), new RampedHalfAndHalfTreeCreator()];

        space.FindProblems().ShouldBe([reason]);
        foreach (var creator in creators)
        {
            SearchConfigurationValidation.Validate(creator, space).Diagnostics.ShouldHaveSingleItem().Message.ShouldEndWith($"cannot use this search space. {reason}");
            Should.Throw<RetryableOperationException>(() => creator.Create(1, RandomNumberGenerator.Create(1), space));
        }
    }

    // A number is possible at every second depth, because each repetition needs a mean.
    [Theory]
    [InlineData("v", 2, null, true)]
    [InlineData("v", 1, 1, false)]
    [InlineData("v", 3, 3, false)]
    [InlineData("v", 1, 4, true)]
    [InlineData("v", 3, 4, true)]
    [InlineData("x", 1, 5, true)]
    [InlineData("x", 2, 2, false)]
    [InlineData("x", 2, null, true)]
    [InlineData("x", 4, 5, true)]
    public void ARamp_NeedsAPossibleDepth(string column, int minimumDepth, int? maximumDepth, bool isPossible)
    {
        var space = new ExpressionTreeSearchSpace(9, 5, [Symbols.Mean, ArrayFunctions.Repeat, Symbols.Variable([column])], Inputs).ForResult(new ExpressionType());
        var creator = new RampedHalfAndHalfTreeCreator { MinimumDepth = minimumDepth, MaximumDepth = maximumDepth };

        space.GetRootPlacement().GetCandidateFullDepths().ShouldBe(column == "v" ? [2, 4] : [1, 3, 5]);
        SearchConfigurationValidation.Validate(creator, space).IsValid.ShouldBe(isPossible);
        if (isPossible)
            creator.Create(6, RandomNumberGenerator.Create(1), space).Where((_, i) => i % 2 == 0).ShouldAllBe(tree => tree.Depth >= minimumDepth && tree.Depth <= (maximumDepth ?? 5));
        else
            Should.Throw<RetryableOperationException>(() => creator.Create(2, RandomNumberGenerator.Create(1), space));
    }

    // Only the default minimum of the ramp gives way, and only if nothing deeper exists.
    [Fact]
    public void ARampOverSingleNodes_StartsAtDepthOne()
    {
        var space = new ExpressionTreeSearchSpace(9, 5, [Symbols.Mean, Symbols.Variable(["x", "b"])], Inputs).ForResult(new ExpressionType());

        SearchConfigurationValidation.Validate(new RampedHalfAndHalfTreeCreator(), space).IsValid.ShouldBeTrue();
        new RampedHalfAndHalfTreeCreator().Create(4, RandomNumberGenerator.Create(1), space).ShouldAllBe(tree => tree.ToInfixString() == "x");
    }

    [Fact]
    public void AGrowCreator_ChecksItsOwnDepth()
    {
        var space = new ExpressionTreeSearchSpace(9, 5, [Symbols.Mean, Symbols.Variable(["v"])], Inputs).ForResult(new ExpressionType());

        SearchConfigurationValidation.Validate(new GrowTreeCreator { MaximumDepth = 1 }, space).Diagnostics.ShouldHaveSingleItem()
            .Message.ShouldContain("a formula that returns Float64 needs a depth of more than 1");
        SearchConfigurationValidation.Validate(new GrowTreeCreator { MaximumDepth = 2 }, space).IsValid.ShouldBeTrue();
    }

    [Fact]
    public void FullDepths_AreCorrectWithoutAPracticalLimitOfTheLength()
    {
        var space = new ExpressionTreeSearchSpace(int.MaxValue, 4, [Symbols.Mean, Symbols.Variable(["v"])], Inputs).ForResult(new ExpressionType());

        space.GetRootPlacement().GetCandidateFullDepths().ShouldBe([2]);
    }

    [Fact]
    public void AChangedVariable_HasAFittingType()
    {
        string[] names = [.. Enumerable.Range(0, 300).Select(i => $"c{i}"), "x", "y"];
        var inputs = new DataSchema([.. names.Select((name, i) => i < 300 ? new ColumnSchema(name, DType.Float64, [3]) : new ColumnSchema(name))]);
        var columns = Symbols.Variable(names);
        var space = new ExpressionTreeSearchSpace(3, 2, [Symbols.Addition, columns], inputs).ForResult(new ExpressionType());
        var parent = Variable("x", columns).Build();
        var random = RandomNumberGenerator.Create(1);

        for (var i = 0; i < 100; i++)
            LocalPerturbationMutator.Mutate(parent, random, LocalPerturbationTargets.One, space).ToInfixString().ShouldBe("y");
    }

    // The value belongs to the formula at the place, so the new part must not start another one.
    [Fact]
    public void EveryCreator_TakesTheValueOfANamedParameter()
    {
        var k = Symbols.Parameter("k", 1.0);
        var space = new ExpressionTreeSearchSpace(9, 4, [Symbols.Addition, k, Symbols.Variable(["x"])]);
        var parent = (Parameter(k, 5.0) + Variable("x")).Build(space);
        var placement = space.GetPlacement(parent.RootPoint.Child(1));
        foreach (var creator in new ISubtreeCreator[] { new GrowTreeCreator(), new FullTreeCreator(), new BalancedTreeCreator(), new ProbabilisticTreeCreator() })
        {
            var random = RandomNumberGenerator.Create(2);
            var values = new List<double>();
            for (var i = 0; i < 30; i++)
            {
                creator.TryCreateSubtree(random, placement, out var part).ShouldBeTrue();
                values.AddRange(part.SharedParameters.Items.Select(parameter => parameter.Value));
            }

            values.Distinct().ShouldBe([5.0]);
        }
    }

    [Fact]
    public void AMutator_ChecksTheSettingsOfItsCreator()
    {
        var diagnostic = SearchConfigurationValidation.Validate(new SubtreeMutator { Creator = new FullTreeCreator { Depth = 0 } }, Space).Diagnostics.ShouldHaveSingleItem();
        diagnostic.Path.ShouldBe("Creator.Depth");
        diagnostic.Message.ShouldContain("must be positive");
        // The depth is impossible for a whole formula, but not for a part.
        SearchConfigurationValidation.Validate(new SubtreeMutator { Creator = new FullTreeCreator { Depth = 1 } }, Space).IsValid.ShouldBeTrue();
        SearchConfigurationValidation.Validate(new SubtreeMutator { Creator = new FixedCreator("x") }, Space).IsValid.ShouldBeTrue();
    }

    // The part has a length that the search does not list.
    [Fact]
    public void AReplacedSymbol_AlsoFitsToUnlistedTypes()
    {
        var inputs = new DataSchema([new("v", DType.Float64, [1000])]);
        var digit = new DigitSymbol();
        var space = new ExpressionTreeSearchSpace(9, 4, [Symbols.Dot, Symbols.Negation, Symbols.Segment, digit, Symbols.Variable(["v"])], inputs);
        var parent = InfixExpressionParser.Parse("dot(v[0..501], -v[0..501])");
        space.Types.Table.Types.ShouldNotContain(new ExpressionType(DType.Float64, [501]));

        space.GetPlacement(parent.RootPoint.Child(1)).TryReplaceSymbol(digit, RandomNumberGenerator.Create(1), out var child).ShouldBeTrue();

        space.ShouldFit(child);
    }

    // Every element of this symbol lies outside the array, which its attempts cannot prove.
    [Fact]
    public void ASymbolThatNeverFits_EndsTheAttempts()
    {
        var space = new ExpressionTreeSearchSpace(3, 2, [new MissingElementSymbol(), Symbols.Variable(["v"])], Inputs).ForResult(new ExpressionType());

        Should.Throw<RetryableOperationException>(() => GrowTreeCreator.Create(RandomNumberGenerator.Create(1), space))
            .Message.ShouldBe("No formula that returns Float64 was found in 100 attempts, with a length of at most 3 and a depth of at most 2.");
    }

    private static ExpressionTreeSearchSpace Restrict(Symbol[] symbols, ExpressionType result) => new ExpressionTreeSearchSpace(9, 4, symbols, Inputs).ForResult(result);

    private sealed class FixedCreator(string formula) : ISubtreeCreator
    {
        public bool TryCreateSubtree(IRandomNumberGenerator random, ExpressionPlacement placement, [NotNullWhen(true)] out ExpressionTree? subtree)
        {
            subtree = InfixExpressionParser.Parse(formula);
            return true;
        }
    }

    private sealed record MissingElementSymbol() : Symbol<int>("missingElement", 1)
    {
        protected override int CreateValue(IRandomNumberGenerator random) => 100;

        protected override void Emit(ExpressionNode<int> node, IExpressionEmitter emitter)
        {
            emitter.EmitChild(0);
            emitter.EmitElement(node.Value);
        }
    }
}
