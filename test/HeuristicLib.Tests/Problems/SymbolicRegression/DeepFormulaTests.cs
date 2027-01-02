using HEAL.HeuristicLib.Operators;
using static HEAL.HeuristicLib.SymbolicRegression.ExpressionDraft;

namespace HEAL.HeuristicLib.Tests.SymbolicRegression;

/// <summary>Changes formulas that are nested far deeper than the stack allows. A recursion over the depth would end the process.</summary>
public sealed class DeepFormulaTests
{
    private const int ChainLevelCount = 200_000;
    private const int SumLevelCount = 20_000;
    private const int Limit = ChainLevelCount + 2;
    private const int SmallStackSize = 256 * 1024;

    private static readonly Nonterminal Model = new("model");

    private static readonly ParameterSymbol<double> Shared = Symbols.Parameter("a", 1.0);

    private static readonly ExpressionTreeSearchSpace Plain = new(Limit, Limit, [Symbols.Sine, Symbols.Addition, Symbols.Variable(["x", "y"]), Shared]);

    /// <summary>Gets one search space for each kind of restriction.</summary>
    private static readonly Dictionary<string, ExpressionTreeSearchSpace> Spaces = new()
    {
        ["ordinary"] = Plain,
        ["types"] = new ExpressionTreeSearchSpace(Limit, Limit, [.. Plain.Symbols, Symbols.If, Symbols.Less]),
        ["grammar"] = new ExpressionTreeSearchSpace(Limit, Limit, grammar: new ExpressionGrammar(Model, Model.ProducesAny(Sin(Model), Model + Model, Variable("x"), Variable("y"), Parameter(Shared)))),
        ["rules"] = Plain with { Rules = [Symbols.Cosine.AtMost(1), Symbols.Cosine.NoNesting(), new OwnRule()] }
    };

    public static TheoryData<string, string> Cases => new MatrixTheoryData<string, string>(Spaces.Keys, ["chain", "left"]);

    private static SingleCandidateMutator<ExpressionTree, ExpressionTreeSearchSpace>[] Mutators =>
    [
        .. SymbolicExpressionMutators.Default, new LocalPerturbationMutator(0.001), new SubtreeInsertionMutator(), new SubtreeInsertionMutator { PointSelection = new First() }, new ChildPromotionMutator(),
        new ChildPromotionMutator { PointSelection = new First() }, new SubtreeMutator { PointSelection = new First() }, new SubtreeMutator { PointSelection = PointSelection.PreferInternalNodes(0.9) }
    ];

    private static SubtreeCrossover[] Crossovers =>
    [
        new(), new() { DestinationSelection = PointSelection.PreferInternalNodes(0.9), DonorSelection = PointSelection.PreferInternalNodes(0.9) },
        new() { DestinationSelection = new First() }
    ];

    [Theory]
    [MemberData(nameof(Cases))]
    public void EveryMutator_Works(string space, string shape)
    {
        var (searchSpace, parent) = (Spaces[space], CreateDeep(shape));
        searchSpace.Contains(parent).ShouldBeTrue();
        var random = RandomNumberGenerator.Create(1);
        // With restrictions, each changed variable needs a check of the whole formula, so changing all of them takes minutes.
        var mutators = Mutators.Where(mutator => !searchSpace.HasPlacementRestrictions || mutator is not LocalPerturbationMutator { TargetSelection: AllLocalPerturbationTargets });
        foreach (var mutator in mutators)
            searchSpace.Contains(mutator.MutateCandidate(parent, random, searchSpace)).ShouldBeTrue(mutator.ToString());
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void EveryCrossover_Works(string space, string shape)
    {
        // Equal formulas of different objects have to be compared down to the last node.
        var (searchSpace, parent, equal) = (Spaces[space], CreateDeep(shape), CreateDeep(shape));
        var random = RandomNumberGenerator.Create(1);
        foreach (var crossover in Crossovers)
            searchSpace.Contains(crossover.CrossParents(new Parents<ExpressionTree>(parent, equal), random, searchSpace)).ShouldBeTrue(crossover.ToString());
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void APlacement_TakesTheWholeFormula(string space, string shape)
    {
        var (searchSpace, tree) = (Spaces[space], CreateDeep(shape));
        var placement = searchSpace.GetRootPlacement();
        placement.Allows(tree).ShouldBeTrue();
        foreach (var leafDepth in new LeafDepth?[] { null, LeafDepth.AtMost(Limit), LeafDepth.Exactly(tree.Depth) })
        {
            var builder = placement.CreateBuilder(leafDepth);
            // Only the chain has all leaves at the same depth.
            var fits = leafDepth?.IsExact != true || shape == "chain";
            builder.TryAttach(builder.Root, tree).ShouldBe(fits);
            if (!fits)
                continue;

            builder.Root.TraversePreOrder().Count().ShouldBe(tree.Length);
            builder.TryBuild(out var built).ShouldBeTrue();
            built.Root.ShouldBeSameAs(tree.Root);
            builder.TryUndo().ShouldBeTrue();
            builder.Pending.ShouldBe([builder.Root]);
        }

        var place = searchSpace.GetPlacement(tree.GetPoint(tree.Length - 1));
        place.TraverseRetainedPoints().Count().ShouldBe(tree.Length - 1);
        place.Allows(Variable("y").Build()).ShouldBeTrue();
        searchSpace.GetRuleViolations(tree).ShouldBeEmpty();
    }

    // Each step asks all ancestors, so this formula is only as deep as a test can wait for. Therefore, the stack is small.
    [Theory]
    [InlineData("ordinary")]
    [InlineData("grammar")]
    public void APartBuiltByHand_CanBeDeep(string space)
    {
        const int count = 2_500;
        var builder = Spaces[space].GetRootPlacement().CreateBuilder();
        ExpressionTree? tree = null;
        var thread = new Thread(Build, SmallStackSize);

        thread.Start();
        thread.Join();

        tree.ShouldNotBeNull().Depth.ShouldBe(count + 1);

        void Build()
        {
            for (var i = 0; i < count; i++)
                builder.TryExpand(builder.Pending[0], Symbols.Sine);
            builder.TryExpand(builder.Pending[0], RandomNumberGenerator.Create(1), ExpansionPreference.Shortest);
            builder.TryBuild(out tree);
        }
    }

    // Each level of these formulas calls a function, whose own formula has many levels too.
    [Theory]
    [InlineData(3, 400, false)]
    [InlineData(8, 400, true)]
    [InlineData(10, 450, false)]
    [InlineData(400, 20, false)]
    public void AFunctionInsideItsOwnArgument_AddsNoDepth(int bodyDepth, int callCount, bool hasTypes)
    {
        var body = Symbols.Define("body", x => Repeat(bodyDepth, x, Sin));
        var first = Symbols.Define("first", (x, _) => x);
        var tree = Apply(first, Variable("x"), Repeat(callCount, Variable("x"), x => Apply(body, x))).Build();
        var searchSpace = new ExpressionTreeSearchSpace(1_000, 1_000, [body, first, Symbols.Variable(["x"]), .. hasTypes ? [Symbols.If] : Array.Empty<Symbol>()]);

        searchSpace.Contains(tree).ShouldBeTrue();
        var placement = searchSpace.GetRootPlacement();
        placement.Allows(tree).ShouldBeTrue();
        var builder = placement.CreateBuilder();
        builder.TryAttach(builder.Root, tree).ShouldBeTrue();
    }

    [Fact]
    public void FunctionsThatCallTooManyOthers_AreAnException()
    {
        var function = Symbols.Define("f", x => Sin(x));
        for (var i = 0; i < 5_000; i++)
        {
            var inner = function;
            function = Symbols.Define($"f{i}", x => Apply(inner, x));
        }

        var tree = Apply(function, Variable("x")).Build();
        var searchSpace = new ExpressionTreeSearchSpace(2, 2, [function, Symbols.Variable(["x"])]);

        ShouldNeedMoreStack(() => searchSpace.GetRootPlacement().Allows(tree)).ShouldContain("is nested too deeply");
        ShouldNeedMoreStack(() => ExpressionCompiler.Compile(tree)).ShouldContain("is nested too deeply");
    }

    // Each function adds all its levels to those of the functions that call it.
    [Theory]
    [InlineData(3, 1_000)]
    [InlineData(6, 1_000)]
    [InlineData(6, 450)]
    public void FewFunctionsWithManyLevels_AreAnException(int functionCount, int levelCount)
    {
        var function = Symbols.Define("f", x => Repeat(levelCount, x, Sin));
        for (var i = 1; i < functionCount; i++)
        {
            var inner = function;
            function = Symbols.Define($"f{i}", x => Repeat(levelCount, Apply(inner, x), Sin));
        }

        var tree = Apply(function, Variable("x")).Build();

        ShouldNeedMoreStack(() => new ExpressionTreeSearchSpace(5, 5, [Symbols.If, Symbols.Variable(["x"]), function]).Contains(tree))
            .ShouldContain("is nested too deeply");
    }

    // The compiler calculates an argument inside the formula of the function, so this needs the stack for 40,000 levels.
    [Fact]
    public void CompilingManyDeepFunctions_IsAnException()
    {
        var function = Symbols.Define("f", x => Repeat(400, x, Sin));
        var tree = Repeat(100, Variable("x"), x => Apply(function, x)).Build();

        ShouldNeedMoreStack(() => ExpressionCompiler.Compile(tree)).ShouldContain("is nested too deeply");
    }

    // The argument no longer belongs to a function, but it is calculated on top of everything that the functions use. Each
    // system needs another amount of stack for it, so this only says that the process goes on.
    [Theory]
    [InlineData(9, 400, 450)]
    [InlineData(35, 100, 480)]
    public void CompilingADeepArgumentOfDeepFunctions_DoesNotEndTheProcess(int callCount, int bodyDepth, int argumentDepth)
    {
        var function = Symbols.Define("f", x => Repeat(bodyDepth, x, Sin));
        var tree = Repeat(callCount, Repeat(argumentDepth, Variable("x"), Sin), x => Apply(function, x)).Build();

        var message = FindStackProblem(() => ExpressionCompiler.Compile(tree), stackSize: 1536 * 1024);

        (message ?? "is nested too deeply").ShouldContain("is nested too deeply");
    }

    [Fact]
    public void CompilingAFormulaThatIsTooDeep_IsAnException()
    {
        var tree = CreateDeep("chain");

        ShouldNeedMoreStack(() => ExpressionCompiler.Compile(tree)).ShouldContain("The formula is nested too deeply");
    }

    // The largest depth at which the search for the types still goes down from the root.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheTypesOfADeepFormula_DoNotEndTheProcess(bool hasFunction)
    {
        var function = Symbols.Define("f", x => x);
        var searchSpace = new ExpressionTreeSearchSpace(600, 600, [Symbols.If, Symbols.Sine, function, Symbols.Variable(["x"])]);
        var chain = Repeat(ExpressionNode.MaximumRecursionDepth - 2, Variable("x"), Sin);
        var tree = (hasFunction ? Apply(function, chain) : Sin(chain)).Build();
        tree.Depth.ShouldBe(ExpressionNode.MaximumRecursionDepth);

        var message = FindStackProblem(() => searchSpace.Contains(tree).ShouldBeTrue(), SmallStackSize);

        (message ?? "is nested too deeply").ShouldContain("is nested too deeply");
    }

    // Numbers and conditions together need another program, which has a recursion of its own.
    [Theory]
    [InlineData(1_000, 1)]
    [InlineData(100, 20)]
    public void CompilingADeepFormulaWithACondition_DoesNotEndTheProcess(int levelCount, int callCount)
    {
        var function = Symbols.Define("f", x => Repeat(levelCount, If(x < Constant(0.0), Constant(2.0), Constant(1.0)), Sin));
        var tree = Repeat(callCount, Variable("x"), x => Apply(function, x)).Build();

        var message = FindStackProblem(() => ExpressionCompiler.Compile(tree), stackSize: 1536 * 1024);

        (message ?? "is nested too deeply").ShouldContain("is nested too deeply");
    }

    // Evaluation reaches more levels, so whoever can evaluate a formula should also see its text.
    [Theory]
    [InlineData("infix")]
    [InlineData("C#")]
    [InlineData("Python")]
    [InlineData("LaTeX")]
    public void TheTextOfADeepFormula_DoesNotEndTheProcess(string language)
    {
        var leaf = Variable("x").Build().Root;
        var tree = ExpressionTree.FromNode(Enumerable.Range(0, 750).Aggregate(leaf, (node, _) => Symbols.Addition.CreateNode(Symbols.Sine.CreateNode(node), leaf)));
        var formatter = language switch
        {
            "C#" => ExpressionFormatters.CSharp,
            "Python" => ExpressionFormatters.Python,
            "LaTeX" => ExpressionFormatters.Latex,
            _ => ExpressionFormatters.Infix
        };
        var text = "";

        FindStackProblem(() => text = formatter.Format(tree), stackSize: 1536 * 1024);

        text.Length.ShouldBeGreaterThan(750 * 10);
    }

    private static string ShouldNeedMoreStack(Action action) => FindStackProblem(action, SmallStackSize).ShouldNotBeNull("there was no exception");

    /// <summary>Runs an action in a thread whose stack has the same size on every system, and returns the message if it is too small.</summary>
    private static string? FindStackProblem(Action action, int stackSize)
    {
        string? message = null;
        var thread = new Thread(Run, stackSize);
        thread.Start();
        thread.Join();
        return message;

        void Run()
        {
            try
            {
                action();
            }
            catch (InsufficientExecutionStackException exception)
            {
                message = exception.Message;
            }
        }
    }

    private static ExpressionDraft Repeat(int count, ExpressionDraft start, Func<ExpressionDraft, ExpressionDraft> apply)
    {
        return Enumerable.Range(0, count).Aggregate(start, (draft, _) => apply(draft));
    }

    private static ExpressionTree CreateDeep(string shape)
    {
        var random = RandomNumberGenerator.Create(0);
        var node = (Variable("x") + Parameter(Shared, 2.0)).Build().Root;
        if (shape == "chain")
            node = Symbols.Variable(["x", "y"]).CreateNode("x");
        var leaf = Symbols.Variable(["x", "y"]).CreateNode("y");
        for (var i = 1; i < (shape == "chain" ? ChainLevelCount : SumLevelCount); i++)
            node = shape == "chain" ? Symbols.Sine.CreateNode(random, node) : Symbols.Addition.CreateNode(random, node, leaf);

        return ExpressionTree.FromNode(node, random);
    }

    private sealed record OwnRule : ExpressionRule
    {
        public override string Description => "no exponential";

        public override bool IsSatisfiedBy(ExpressionTree tree) => tree.TraversePreOrder().All(node => node.Symbol != Symbols.Exponential);

        protected override bool RejectsPartial(ExpressionPlacement placement, ExpressionTreeBuilder.Position root)
        {
            return root.TraversePreOrder().Any(position => position.Symbol == Symbols.Exponential)
                || placement.TraverseRetainedPoints().Any(point => point.Node.Symbol == Symbols.Exponential);
        }
    }

    private sealed record First : IExpressionPointSelector
    {
        public int Select(IRandomNumberGenerator random, IReadOnlyList<ExpressionPoint> candidates, ExpressionPoint? destination) => 0;
    }
}
