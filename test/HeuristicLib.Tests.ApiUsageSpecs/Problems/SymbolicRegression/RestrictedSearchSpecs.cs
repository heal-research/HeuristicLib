using System.Diagnostics.CodeAnalysis;
using HEAL.HeuristicLib.Composition;
using HEAL.HeuristicLib.Evolutionary;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.MachineLearning;
using HEAL.HeuristicLib.Numerics;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.SymbolicRegression;
using static HEAL.HeuristicLib.SymbolicRegression.ExpressionDraft;

namespace HEAL.HeuristicLib.Tests.ApiUsageSpecs.SymbolicRegression;

// Shows searches that only look at formulas with a certain structure, and operators that prefer certain places.
public class RestrictedSearchSpecs
{
    private static readonly DataSchema Inputs = new([new("pressure"), new("speed"), new("temperature")]);

    [Fact]
    public void AGrammarDescribesAllFormulas()
    {
        var model = new Nonterminal("model");
        var input = new Nonterminal("input");
        var grammar = new ExpressionGrammar(model,
        [
            model.Produces(model + model),
            model.Produces(Log(input)),
            model.Produces(input, weight: 3),
            .. input.ProducesAny(Variable("pressure"), Variable("speed"))
        ]);

        var searchSpace = new ExpressionTreeSearchSpace(maximumLength: 9, maximumDepth: 4, grammar: grammar);
        var formulas = new RampedHalfAndHalfTreeCreator().Create(100, RandomNumberGenerator.Create(1), searchSpace);

        formulas.ShouldAllBe(formula => grammar.Contains(formula));
        searchSpace.Contains((Log(Variable("pressure")) + Variable("speed")).Build()).ShouldBeTrue();
        searchSpace.Contains(Log(Variable("pressure") + Variable("speed")).Build()).ShouldBeFalse();
        grammar.GetMatchingNonterminals(Variable("speed").Build()).ShouldBe([model, input]);
    }

    // One line adds any number of columns.
    [Fact]
    public void AGrammarReadsTheColumnsOfATable()
    {
        var model = new Nonterminal("model");

        var grammar = new ExpressionGrammar(model,
        [
            model.Produces(model * model),
            .. model.ProducesAny([.. Inputs.Columns.Select(column => Variable(column.Name))])
        ]);

        grammar.Contains((Variable("speed") * Variable("temperature")).Build()).ShouldBeTrue();
    }

    [Fact]
    public void RulesForbidOrRequireSingleThings()
    {
        var searchSpace = new ExpressionTreeSearchSpace(
            inputs: Inputs,
            symbols: [.. Symbols.NumericOperations, Symbols.Variable(["pressure", "speed", "temperature"]), Symbols.Constant(2.0)],
            rules:
            [
                Symbols.Logarithm.OnlyOver("pressure", "speed"),
                Symbols.Power.OnlyOver(ExpressionRule.AnyConstant, argument: 1),
                Symbols.Exponential.NoNesting(),
                Symbols.Sine.NotInside(Symbols.Cosine),
                ExpressionRule.AnyOf(Symbols.Sine, Symbols.Cosine).AtMost(2),
                ExpressionRule.RequireVariable("pressure")
            ]);

        var allowed = Log(Variable("pressure")) + Power(Variable("speed"), Constant(2.0));
        var forbidden = Power(Variable("speed"), Variable("temperature"));

        searchSpace.Contains(allowed.Build()).ShouldBeTrue();
        searchSpace.GetRuleViolations(forbidden.Build()).Select(violation => violation.Rule)
            .ShouldBe([Symbols.Power.OnlyOver(ExpressionRule.AnyConstant, argument: 1), ExpressionRule.RequireVariable("pressure")]);
    }

    // The last operand of a sum must be a number. No built-in rule says this.
    [Fact]
    public void AnOwnRuleWorksLikeABuiltInOne()
    {
        var searchSpace = new ExpressionTreeSearchSpace(maximumLength: 11, maximumDepth: 5, inputs: Inputs, rules: [new NumberLast()]);

        var formulas = new RampedHalfAndHalfTreeCreator().Create(100, RandomNumberGenerator.Create(1), searchSpace);

        formulas.ShouldContain(formula => formula.TraversePreOrder().Any(node => node.Symbol == Symbols.Addition));
        formulas.ShouldAllBe(formula => searchSpace.Contains(formula));
        searchSpace.Contains((Parameter(1.0) + Variable("speed")).Build()).ShouldBeFalse();
    }

    // The same draws show that the own rule stops a formula at the same step as the built-in one.
    [Fact]
    public void AnOwnRuleCanDoEverythingABuiltInOneDoes()
    {
        var searchSpace = new ExpressionTreeSearchSpace(maximumLength: 15, maximumDepth: 5, inputs: Inputs);
        var own = searchSpace with { Rules = [new AtMostVariables(2, "pressure", "speed")] };
        var builtIn = searchSpace with { Rules = [ExpressionRule.Variables("pressure", "speed").AtMost(2)] };

        // Before the run
        var misspelled = searchSpace with { Rules = [new AtMostVariables(2, "pressure", "sped")] };
        SearchConfigurationValidation.Validate(new RampedHalfAndHalfTreeCreator(), own).IsValid.ShouldBeTrue();
        SearchConfigurationValidation.Validate(new RampedHalfAndHalfTreeCreator(), misspelled).Diagnostics.ShouldHaveSingleItem()
            .Message.ShouldEndWith("No variable is called 'sped'.");

        // During the search
        var creator = new RampedHalfAndHalfTreeCreator();
        var parents = creator.Create(100, RandomNumberGenerator.Create(1), own);
        parents.ShouldBe(creator.Create(100, RandomNumberGenerator.Create(1), builtIn));
        foreach (var parent in parents)
        {
            new SubtreeMutator().MutateCandidate(parent, RandomNumberGenerator.Create(2), own)
                .ShouldBe(new SubtreeMutator().MutateCandidate(parent, RandomNumberGenerator.Create(2), builtIn));
        }

        // For a formula from elsewhere
        var formula = InfixExpressionParser.Parse("pressure * speed + log(speed)");
        own.GetRuleViolations(formula).ShouldHaveSingleItem().Points.Select(point => point.ToExpression().ToInfixString()).ShouldBe(["speed"]);
        builtIn.GetRuleViolations(formula).ShouldHaveSingleItem().Points.Select(point => point.ToExpression().ToInfixString()).ShouldBe(["speed"]);
    }

    [Fact]
    public void AFormulaFromElsewhereIsChangedUntilItFits()
    {
        var searchSpace = new ExpressionTreeSearchSpace(inputs: Inputs, rules: [Symbols.Logarithm.OnlyOver("pressure", "speed")]);
        var published = InfixExpressionParser.Parse("log(speed + density) * temperature");

        searchSpace.TryRepair(published, out var repaired).ShouldBeTrue();

        searchSpace.Contains(published).ShouldBeFalse();
        searchSpace.Contains(repaired.ShouldNotBeNull()).ShouldBeTrue();
    }

    [Fact]
    public void OperatorsPreferPlaces()
    {
        var searchSpace = new ExpressionTreeSearchSpace(inputs: Inputs);
        var parent = InfixExpressionParser.Parse("log(pressure) + speed");
        var random = RandomNumberGenerator.Create(1);

        var mutator = new SubtreeMutator { PointSelection = PointSelection.PreferInternalNodes(0.9) };
        var crossover = new SubtreeCrossover
        {
            DestinationSelection = PointSelection.Prefer(new PreferDeepPlaces()).ThenSelectWith(new TakeFirst()),
            DonorSelection = new TakeFirst()
        };

        searchSpace.Contains(mutator.MutateCandidate(parent, random, searchSpace)).ShouldBeTrue();
        // The deepest place is the pressure, and the first donor is the whole second parent.
        crossover.CrossParents(new Parents<ExpressionTree>(parent, InfixExpressionParser.Parse("speed * speed")), random, searchSpace)
            .ToInfixString().ShouldBe("(log((speed * speed)) + speed)");
    }

    // Two mutators change the size of a formula without replacing what it already has.
    [Fact]
    public void AMutationKeepsAPartOfTheFormula()
    {
        var searchSpace = new ExpressionTreeSearchSpace(inputs: Inputs);
        var parent = InfixExpressionParser.Parse("log(pressure)");
        var random = RandomNumberGenerator.Create(1);

        var longer = new SubtreeInsertionMutator { PointSelection = new TakeFirst() }.MutateCandidate(parent, random, searchSpace);
        var shorter = new ChildPromotionMutator().MutateCandidate(parent, random, searchSpace);

        longer.ToInfixString().ShouldContain("log(pressure)");
        longer.Length.ShouldBeGreaterThan(parent.Length);
        shorter.ToInfixString().ShouldBe("pressure");
    }

    // The heavy production fits to the grammar, but has no place for the part. The symbol alone does not tell them apart.
    [Fact]
    public void AnOwnMutatorPutsAPartBelowANewOperation()
    {
        var model = new Nonterminal("model");
        var arrays = new DataSchema([new("v", DType.Float64, [2]), new("w", DType.Float64, [2])]);
        var scale = Symbols.Define("scale", t => t * Parameter(Symbols.Parameter(new UniformDoubleDistribution(0.0, 1.0))));
        var elements = new ExpressionTreeSearchSpace(2, 2, inputs: arrays, grammar: new ExpressionGrammar(model,
            [model.Produces(Variable("v")), model.Produces(Variable("w")[0], weight: 1e9), model.Produces(Variable("v")[1])]));
        var factors = new ExpressionTreeSearchSpace(2, 2, grammar: new ExpressionGrammar(model,
            [model.Produces(Variable("pressure")), model.Produces(Apply(scale, Variable("speed")), weight: 1e9), model.Produces(Apply(scale, Variable("pressure")))]));

        foreach (var (searchSpace, part) in new[] { (elements, Variable("v").Build()), (factors, Variable("pressure").Build()) })
        {
            for (var seed = 0; seed < 50; seed++)
            {
                var child = new OwnInsertion().MutateCandidate(part, RandomNumberGenerator.Create(seed), searchSpace);

                searchSpace.Contains(child).ShouldBeTrue();
                child.Root.GetChild(0).ShouldBe(part.Root);
                new SubtreeInsertionMutator().MutateCandidate(part, RandomNumberGenerator.Create(seed), searchSpace).Root.GetChild(0).ShouldBe(part.Root);
            }
        }
    }

    [Fact]
    public void AnOwnMutatorReplacesOnlyOperations()
    {
        var searchSpace = new ExpressionTreeSearchSpace(inputs: Inputs, rules: [Symbols.Logarithm.NoNesting()]);
        var parent = InfixExpressionParser.Parse("log(pressure) + speed");

        var children = Enumerable.Range(0, 50).Select(seed => new OwnNodeReplacement().MutateCandidate(parent, RandomNumberGenerator.Create(seed), searchSpace)).ToArray();

        children.ShouldAllBe(child => searchSpace.Contains(child) && child.Length == parent.Length);
        children.Distinct().Count().ShouldBeGreaterThan(5);
        children.SelectMany(child => child.TraversePreOrder()).OfType<ExpressionNode<string>>().Select(node => node.Value).Distinct().ShouldBe(["pressure", "speed"]);
    }

    [Fact]
    public void AnOwnCreatorReportsAnImpossibleSearchSpace()
    {
        var model = new Nonterminal("model");
        var possible = new ExpressionTreeSearchSpace(grammar: new ExpressionGrammar(model, [model.Produces(Log(Variable("speed")))]));
        var creator = new OwnCreator { MaximumDepth = 2 };

        SearchConfigurationValidation.Validate(creator, possible).IsValid.ShouldBeTrue();
        possible.Contains(creator.CreateCandidate(RandomNumberGenerator.Create(1), possible)).ShouldBeTrue();

        SearchConfigurationValidation.Validate(creator with { MaximumDepth = 1 }, possible).Diagnostics.ShouldHaveSingleItem().Message.ShouldContain("needs a depth of more than 1");
        SearchConfigurationValidation.Validate(creator, possible with { Rules = [ExpressionRule.RequireVariable("sped")] }).Diagnostics
            .ShouldHaveSingleItem().Message.ShouldEndWith("No variable is called 'sped'.");
    }

    // The mutator only has to declare its parts as parameters, as the built-in ones do.
    [Fact]
    public void ThePartsOfAnOwnMutatorAreCheckedBeforeARun()
    {
        var searchSpace = new ExpressionTreeSearchSpace(9, 4, [Symbols.Addition, Symbols.Variable(["speed"])], Inputs);
        var mutator = new OwnSubtreeMutator { Creator = new SingleVariable("speed"), PointSelection = PointSelection.Prefer(new PreferDepth(1)).ThenSelectWith(new TakePosition(0)) };

        SearchConfigurationValidation.Validate(mutator, searchSpace).IsValid.ShouldBeTrue();

        var wrong = new OwnSubtreeMutator { Creator = new SingleVariable(""), PointSelection = PointSelection.Prefer(new PreferDepth(-1)).ThenSelectWith(new TakePosition(-2)) };
        SearchConfigurationValidation.Validate(wrong, searchSpace).Diagnostics.Select(diagnostic => diagnostic.Path)
            .ShouldBe(["Creator", "PointSelection.Preferences[0]", "PointSelection.FinalSelector"], ignoreOrder: true);
        SearchConfigurationValidation.Validate(new SubtreeMutator { Creator = wrong.Creator, PointSelection = wrong.PointSelection }, searchSpace).Diagnostics
            .ShouldBe(SearchConfigurationValidation.Validate(wrong, searchSpace).Diagnostics);
    }

    private sealed record OwnInsertion : SingleCandidateMutator<ExpressionTree, ExpressionTreeSearchSpace>
    {
        public override ExpressionTree MutateCandidate(ExpressionTree parent, IRandomNumberGenerator random, ExpressionTreeSearchSpace searchSpace)
        {
            var point = parent.RootPoint.TraversePreOrder().ElementAt(random.NextInt(parent.Length));
            var placement = searchSpace.GetPlacement(point);
            var part = point.ToExpression();
            var builder = placement.CreateBuilder();
            Symbol[] operations = [.. searchSpace.Symbols.Where(symbol => symbol.Arity > 0)];

            var isPossible = builder.TryExpand(builder.Root, random, allowedSymbols: operations, tryContinue: () =>
                builder.Root.TraverseChildren().Any(child => builder.TryAttach(child, part)));
            while (isPossible && builder.Pending.Count > 0)
                isPossible = builder.TryExpand(builder.Pending[0], random);

            return isPossible && builder.TryBuild(out var inserted) && placement.TryReplace(inserted, out var child) ? child : parent;
        }
    }

    private sealed record OwnNodeReplacement : SingleCandidateMutator<ExpressionTree, ExpressionTreeSearchSpace>
    {
        public override ExpressionTree MutateCandidate(ExpressionTree parent, IRandomNumberGenerator random, ExpressionTreeSearchSpace searchSpace)
        {
            var operations = parent.RootPoint.TraversePreOrder().Where(point => point.Node.Arity > 0).ToArray();
            if (operations.Length == 0)
                return parent;

            var placement = searchSpace.GetPlacement(operations[random.NextInt(operations.Length)]);
            return placement.TryReplaceNode(random, out var child) ? child : parent;
        }
    }

    private sealed record OwnCreator : SingleCandidateCreator<ExpressionTree, ExpressionTreeSearchSpace>
    {
        public int MaximumDepth { get; init; } = 3;

        protected override void Validate(ValidationContext context)
        {
            base.Validate(context);
            if (context.SearchSpace is not ExpressionTreeSearchSpace searchSpace)
                return;

            foreach (var problem in searchSpace.FindProblems(MaximumDepth))
                context.Require(false, $"cannot use this search space. {problem}");
        }

        public override ExpressionTree CreateCandidate(IRandomNumberGenerator random, ExpressionTreeSearchSpace searchSpace)
        {
            var builder = searchSpace.GetRootPlacement().CreateBuilder(LeafDepth.AtMost(MaximumDepth));
            var isPossible = true;
            while (isPossible && builder.Pending.Count > 0)
                isPossible = builder.TryExpand(builder.Pending[0], random);

            return isPossible && builder.TryBuild(out var tree) ? tree : throw new RetryableOperationException("No formula was found.");
        }
    }

    private sealed record NumberLast : ExpressionRule
    {
        public override string Description => "a sum ends with a number";

        public override bool IsSatisfiedBy(ExpressionTree tree)
        {
            return tree.TraversePreOrder().Where(node => node.Symbol == Symbols.Addition).All(node => node.GetChild(1).Symbol is ParameterSymbol);
        }

        // Stops a formula as soon as a sum gets another last operand.
        protected override bool RejectsPartial(ExpressionPlacement placement, ExpressionTreeBuilder.Position root)
        {
            return root.TraversePreOrder().Any(position =>
                position.Parent?.Symbol == Symbols.Addition && position.ChildIndex == 1 && position.Symbol is not null and not ParameterSymbol);
        }
    }

    private sealed record AtMostVariables(int Maximum, params ValueArray<string> Names) : ExpressionRule
    {
        private readonly ExpressionSelector selector = Variables(Names);

        public override string Description => $"at most {Maximum} of {string.Join(" or ", Names)}";

        public override bool IsSatisfiedBy(ExpressionTree tree) => tree.RootPoint.TraversePreOrder().Count(selector.Matches) <= Maximum;

        protected override bool RejectsPartial(ExpressionPlacement placement, ExpressionTreeBuilder.Position root)
        {
            return placement.TraverseRetainedPoints().Count(selector.Matches) + root.TraversePreOrder().Count(selector.Matches) > Maximum;
        }

        protected override ValueArray<ExpressionPoint> FindViolations(ExpressionTree tree)
        {
            return [.. tree.RootPoint.TraversePreOrder().Where(selector.Matches).Skip(Maximum)];
        }

        protected override string? FindMistake(ExpressionTreeSearchSpace searchSpace)
        {
            var known = searchSpace.Symbols.OfType<VariableSymbol>().SelectMany(symbol => symbol.Variables);
            return Names.Except(known).FirstOrDefault() is string name ? $"No variable is called '{name}'." : null;
        }
    }

    private sealed record PreferDeepPlaces : IExpressionPointPreference
    {
        public void Rank(IRandomNumberGenerator random, IReadOnlyList<ExpressionPoint> candidates, ExpressionPoint? destination, Span<int> priorities)
        {
            for (var i = 0; i < candidates.Count; i++)
                priorities[i] = candidates[i].Depth;
        }
    }

    private sealed record OwnSubtreeMutator : SingleCandidateMutator<ExpressionTree, ExpressionTreeSearchSpace>
    {
        public ISubtreeCreator Creator { get; init; } = new GrowTreeCreator();

        public IExpressionPointSelector PointSelection { get; init; } = HeuristicLib.SymbolicRegression.PointSelection.Uniform;

        // A part can be possible where a whole formula is not, so the creator is checked without the search space.
        public static Parameter<OwnSubtreeMutator, ISubtreeCreator> CreatorParameter { get; } =
            new(nameof(Creator), static mutator => mutator.Creator, static (mutator, value) => mutator with { Creator = value }) { ChildSearchSpace = static (_, _) => null };

        public static Parameter<OwnSubtreeMutator, IExpressionPointSelector> PointSelectionParameter { get; } =
            new(nameof(PointSelection), static mutator => mutator.PointSelection, static (mutator, value) => mutator with { PointSelection = value });

        public new static IReadOnlyList<IParameter> Parameters { get; } = [CreatorParameter, PointSelectionParameter];

        public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

        public override ExpressionTree MutateCandidate(ExpressionTree parent, IRandomNumberGenerator random, ExpressionTreeSearchSpace searchSpace)
        {
            ExpressionPoint[] points = [.. parent.RootPoint.TraversePreOrder()];
            var placement = searchSpace.GetPlacement(points[PointSelection.Select(random, points, destination: null)]);
            return placement.TryCreate(random, Creator, out var part) && placement.TryReplace(part, out var child) ? child : parent;
        }
    }

    private sealed record SingleVariable(string Name) : ISubtreeCreator
    {
        public bool TryCreateSubtree(IRandomNumberGenerator random, ExpressionPlacement placement, [NotNullWhen(true)] out ExpressionTree? subtree)
        {
            subtree = Variable(Name).Build();
            return true;
        }

        public void Validate(ValidationContext context) => context.Require(Name.Length > 0, "needs the name of a variable");
    }

    private sealed record PreferDepth(int Depth) : IExpressionPointPreference
    {
        public void Rank(IRandomNumberGenerator random, IReadOnlyList<ExpressionPoint> candidates, ExpressionPoint? destination, Span<int> priorities)
        {
            for (var i = 0; i < candidates.Count; i++)
                priorities[i] = candidates[i].Depth == Depth ? 1 : 0;
        }

        public void Validate(ValidationContext context) => context.Require(Depth >= 0, "needs a depth that is not negative");
    }

    private sealed record TakePosition(int Position) : IExpressionPointSelector
    {
        public int Select(IRandomNumberGenerator random, IReadOnlyList<ExpressionPoint> candidates, ExpressionPoint? destination) => Position;

        public void Validate(ValidationContext context) => context.Require(Position >= 0, "needs a position that is not negative");
    }

    private sealed record TakeFirst : IExpressionPointSelector
    {
        public int Select(IRandomNumberGenerator random, IReadOnlyList<ExpressionPoint> candidates, ExpressionPoint? destination) => 0;
    }
}
