using HEAL.HeuristicLib.Tests.TestSupport.Mocks;

namespace HEAL.HeuristicLib.Tests.SymbolicRegression;

/// <summary>Compares the library with the productions and rules as they are written, for every formula of a tiny world.</summary>
public sealed class RestrictedSearchSpaceTests
{
    private const int SpaceCount = 400;

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Contains_AgreesWithTheWrittenStructure(bool hasData)
    {
        var world = hasData ? SmallWorld.WithData : SmallWorld.Plain;
        var (emptyCount, validCount, comparisonCount) = (0, 0, 0);
        foreach (var (space, formulas, valid) in RestrictedSpace.DrawSmall(world, RandomNumberGenerator.Create(1), SpaceCount))
        {
            emptyCount += valid.Count == 0 ? 1 : 0;
            validCount += valid.Count;
            comparisonCount += formulas.Length;
            foreach (var tree in formulas)
                space.SearchSpace.Contains(tree).ShouldBe(valid.Contains(tree), Describe(space, tree));
        }

        TestContext.Current.TestOutputHelper!.WriteLine($"{comparisonCount} comparisons in {SpaceCount} spaces, {emptyCount} without a formula, {validCount} valid formulas");
    }

    // The parent can itself be invalid, and the part that goes away does not matter.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Allows_IsExactForEveryPlaceAndDonor(bool hasData)
    {
        var world = hasData ? SmallWorld.WithData : SmallWorld.Plain;
        var random = RandomNumberGenerator.Create(2);
        var (pairCount, allowedCount) = (0, 0);
        foreach (var (space, formulas, valid) in RestrictedSpace.DrawSmall(world, random, SpaceCount))
        {
            var donors = ListParts(formulas);
            var parents = valid.OrderBy(tree => tree.Length).TakeLast(4);
            foreach (var parent in parents.Append(formulas[random.NextInt(formulas.Length)]))
            {
                foreach (var place in parent.RootPoint.TraversePreOrder())
                {
                    var placement = space.SearchSpace.GetPlacement(place);
                    foreach (var donor in donors)
                    {
                        var isValid = IsValid(space, place, donor);
                        placement.Allows(donor).ShouldBe(isValid, $"{donor.ToInfixString()} at {place.GetPosition()} of {Describe(space, parent)}");
                        pairCount++;
                        allowedCount += isValid ? 1 : 0;
                    }
                }
            }
        }

        TestContext.Current.TestOutputHelper!.WriteLine($"{pairCount} pairs of a place and a donor, {allowedCount} allowed");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Builder_ReachesExactlyTheValidFormulasByHand(bool hasData)
    {
        var world = hasData ? SmallWorld.WithData : SmallWorld.Plain;
        var random = RandomNumberGenerator.Create(3);
        var (count, undoneCount) = (0, 0);
        foreach (var (space, formulas, valid) in RestrictedSpace.DrawSmall(world, random, SpaceCount))
        {
            foreach (var tree in formulas.Where(tree => valid.Contains(tree) || random.NextInt(10) == 0))
            {
                count++;
                TryBuild(space.SearchSpace.GetRootPlacement(), tree, random, ref undoneCount).ShouldBe(valid.Contains(tree), Describe(space, tree));
            }
        }

        TestContext.Current.TestOutputHelper!.WriteLine($"{count} formulas in random order, {undoneCount} expansions taken back and repeated");
    }

    // The same inside of a formula, where the rest also restricts the part.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Builder_ReachesExactlyTheValidPartsByHand(bool hasData)
    {
        var world = hasData ? SmallWorld.WithData : SmallWorld.Plain;
        var random = RandomNumberGenerator.Create(4);
        var (count, undoneCount, validCount) = (0, 0, 0);
        foreach (var (space, formulas, valid) in RestrictedSpace.DrawSmall(world, random, SpaceCount).Where(entry => entry.Valid.Count > 0))
        {
            var parts = ListParts(formulas);
            foreach (var parent in valid.OrderBy(_ => random.NextDouble()).Take(6))
            {
                var place = parent.GetPoint(random.NextInt(parent.Length));
                foreach (var part in parts)
                {
                    var isValid = IsValid(space, place, part);
                    TryBuild(space.SearchSpace.GetPlacement(place), part, random, ref undoneCount).ShouldBe(isValid, $"{part.ToInfixString()} at {place.GetPosition()} of {Describe(space, parent)}");
                    count++;
                    validCount += isValid ? 1 : 0;
                }
            }
        }

        TestContext.Current.TestOutputHelper!.WriteLine($"{count} parts, {validCount} valid");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RandomExpansions_ReachEveryValidFormulaAndNoOther(bool hasData)
    {
        var world = hasData ? SmallWorld.WithData : SmallWorld.Plain;
        var random = RandomNumberGenerator.Create(5);
        var (builtCount, spaceCount, attemptCount) = (0, 0, 0);
        foreach (var (space, _, valid) in RestrictedSpace.DrawSmall(world, random, SpaceCount).Where(entry => entry.Valid.Count is > 0 and <= 25))
        {
            spaceCount++;
            var own = valid.Select(space.WithOwnDeclarations).ToHashSet();
            var missing = own.Where(space.CanBeDrawn).ToHashSet();
            for (var attempt = 0; attempt < 20_000 && missing.Count > 0; attempt++)
            {
                attemptCount++;
                var builder = space.SearchSpace.GetRootPlacement().CreateBuilder();
                var isExpanded = true;
                while (isExpanded && builder.Pending.Count > 0)
                    isExpanded = builder.TryExpand(builder.Pending[random.NextInt(builder.Pending.Count)], random);
                if (!builder.TryBuild(out var tree))
                    continue;

                own.ShouldContain(space.WithOwnDeclarations(tree), Describe(space, tree));
                missing.Remove(space.WithOwnDeclarations(tree));
                builtCount++;
            }

            missing.ShouldBeEmpty(Describe(space));
        }

        TestContext.Current.TestOutputHelper!.WriteLine($"{spaceCount} spaces, {attemptCount} attempts, {builtCount} formulas");
    }

    // All these rules judge a symbol as soon as it is there, and a grammar says which data it has. So a draw must find whatever
    // the list of symbols names.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ARandomExpansion_SucceedsWheneverASymbolIsOffered(bool hasData)
    {
        var world = hasData ? SmallWorld.WithData : SmallWorld.Plain;
        var random = RandomNumberGenerator.Create(7);
        var (offeredCount, deadCount) = (0, 0);
        foreach (var (space, _, _) in RestrictedSpace.DrawSmall(world, random, SpaceCount).Where(entry => entry.Valid.Count > 0 && (!hasData || entry.Space.SearchSpace.Grammar is not null)))
        {
            for (var i = 0; i < 10; i++)
            {
                var builder = space.SearchSpace.GetRootPlacement().CreateBuilder();
                while (builder.Pending.Count > 0)
                {
                    var position = builder.Pending[random.NextInt(builder.Pending.Count)];
                    var offered = builder.GetAllowedSymbols(position);
                    var wanted = offered.Count == 0 ? null : offered[random.NextInt(offered.Count)];
                    foreach (var single in offered)
                    {
                        builder.TryExpand(position, random, allowedSymbols: [single]).ShouldBeTrue(Describe(space));
                        builder.TryUndo().ShouldBeTrue();
                    }

                    builder.TryExpand(position, random).ShouldBe(wanted is not null, Describe(space));
                    if (wanted is null)
                    {
                        deadCount++;
                        break;
                    }

                    offeredCount++;
                    // A chosen symbol leaves the production open, which makes the next draw harder.
                    if (wanted is FunctionSymbol && random.NextInt(2) == 0)
                    {
                        builder.TryUndo().ShouldBeTrue();
                        builder.TryExpand(position, wanted).ShouldBeTrue();
                    }
                }
            }
        }

        TestContext.Current.TestOutputHelper!.WriteLine($"{offeredCount} expansions, {deadCount} dead ends because of rules");
    }

    // Without rules, nothing else can surprise the builder. So whatever it offers leads to a formula.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void WithAGrammarAlone_NoAttemptFails(bool hasData)
    {
        var world = hasData ? SmallWorld.WithData : SmallWorld.Plain;
        var random = RandomNumberGenerator.Create(6);
        foreach (var (space, _, valid) in RestrictedSpace.DrawSmall(world, random, SpaceCount).Where(entry => entry.Space.Rules.IsEmpty && entry.Space.SearchSpace.Grammar is not null))
        {
            var placement = space.SearchSpace.GetRootPlacement();
            if (valid.Count == 0)
            {
                var emptyBuilder = placement.CreateBuilder();
                emptyBuilder.ProjectedMinimumLength.ShouldBe(int.MaxValue);
                emptyBuilder.TryExpand(emptyBuilder.Root, DummyRandomNumberGenerator.Instance).ShouldBeFalse();
                continue;
            }

            for (var i = 0; i < 50; i++)
            {
                var builder = placement.CreateBuilder();
                builder.ProjectedMinimumLength.ShouldBe(valid.Min(tree => tree.Length));
                while (builder.Pending.Count > 0)
                    builder.TryExpand(builder.Pending[random.NextInt(builder.Pending.Count)], random).ShouldBeTrue();
                builder.TryBuild(out var tree).ShouldBeTrue();
                space.IsValid(tree).ShouldBeTrue(Describe(space, tree));
            }
        }
    }

    /// <summary>Builds a formula by choosing each symbol, and now and then takes one back.</summary>
    private static bool TryBuild(ExpressionPlacement placement, ExpressionTree wanted, IRandomNumberGenerator random, ref int undoneCount)
    {
        var builder = placement.CreateBuilder();
        var nodes = new Dictionary<ExpressionTreeBuilder.Position, ExpressionNode> { [builder.Root] = wanted.Root };
        while (builder.Pending.Count > 0)
        {
            var position = builder.Pending[random.NextInt(builder.Pending.Count)];
            if (!TryExpand(position))
                return false;

            if (random.NextInt(4) == 0)
            {
                builder.TryUndo().ShouldBeTrue();
                undoneCount++;
                TryExpand(position).ShouldBeTrue("what fits before also fits after taking it back");
            }

            foreach (var (index, child) in position.TraverseChildren().Index())
                nodes[child] = nodes[position].GetChild(index);
        }

        return builder.TryBuild(out var tree) && tree.Equals(wanted);

        bool TryExpand(ExpressionTreeBuilder.Position position)
        {
            return nodes[position] switch
            {
                ExpressionNode<string> { Symbol: VariableSymbol variable } node => builder.TryExpand(position, variable, node.Value),
                ExpressionNode<Index> element => builder.TryExpand(position, Symbols.Element, element.Value),
                ExpressionNode<Range> segment => builder.TryExpand(position, Symbols.Segment, segment.Value),
                // Its start can be random, so only a finished formula has a certain value.
                { Symbol: ParameterSymbol } node => builder.TryAttach(position, wanted.Extract(node)),
                var node => builder.TryExpand(position, node.Symbol)
            };
        }
    }

    /// <summary>Lists formulas that are short enough to become a part of another one.</summary>
    private static ExpressionTree[] ListParts(ExpressionTree[] formulas)
    {
        var maximumLength = formulas.Max(tree => tree.Length) - 2;
        return Array.FindAll(formulas, tree => tree.Length <= maximumLength);
    }

    private static bool IsValid(RestrictedSpace space, ExpressionPoint place, ExpressionTree part)
    {
        try
        {
            return space.IsValid(place.Tree.Replace(place, part));
        }
        catch (ArgumentException)
        {
            // The two declare a named parameter differently.
            return false;
        }
    }

    private static string Describe(RestrictedSpace space, ExpressionTree tree) => $"{tree.ToInfixString()} in {Describe(space)}";

    private static string Describe(RestrictedSpace space)
    {
        var searchSpace = space.SearchSpace;
        var productions = searchSpace.Grammar?.Productions.Select(production => $"{production.Head.Name} -> {Describe(production.Pattern)}") ?? [];
        return $"length {searchSpace.MaximumLength}, depth {searchSpace.MaximumDepth}, result {searchSpace.RequiredResult}: "
            + string.Join("; ", productions.Concat(searchSpace.Rules.Select(rule => rule.Description)));
    }

    private static string Describe(ExpressionDraft pattern)
    {
        return pattern switch
        {
            Nonterminal nonterminal => nonterminal.Name,
            VariableDraft variable => variable.Name,
            ParameterDraft parameter => $"{(parameter.IsExplicit ? "declared " : "")}{parameter.Symbol.Description}",
            FunctionDraft function => $"{function.Symbol.Name}({string.Join(", ", function.Inputs.Select(Describe))})",
            ValueDraft<Index> element => $"{Describe(element.Inputs[0])}[{element.Value}]",
            ValueDraft<Range> segment => $"{Describe(segment.Inputs[0])}[{segment.Value}]",
            _ => "2"
        };
    }
}
