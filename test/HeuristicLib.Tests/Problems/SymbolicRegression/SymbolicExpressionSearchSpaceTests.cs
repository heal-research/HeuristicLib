using HEAL.HeuristicLib.Tests.TestSupport.Random;
using static HEAL.HeuristicLib.SymbolicRegression.ExpressionDraft;

namespace HEAL.HeuristicLib.Tests.SymbolicRegression;

public sealed class SymbolicExpressionSearchSpaceTests
{
    [Fact]
    public void Constructor_AddsDefaultEvolvableConstantForCommonAuthoring()
    {
        var searchSpace = new ExpressionTreeSearchSpace(10, 5, Symbols.MinimalOperations, ["x0", "x1"]);

        searchSpace.Symbols.OfType<VariableSymbol>().Single().Variables.ShouldBe(["x0", "x1"]);
        searchSpace.Symbols.OfType<ParameterSymbol<double>>().ShouldHaveSingleItem();
        searchSpace.GetSymbols(2).ShouldBe([Symbols.Addition, Symbols.Subtraction, Symbols.Multiplication, Symbols.Division]);
    }

    [Fact]
    public void Contains_IgnoresEvolvableSamplingGuidanceButChecksFixedConstantIdentity()
    {
        var allowed = Symbols.Parameter(new UniformDoubleDistribution(-1, 1), perturbation: new ResampleInitialNumericPerturbation());
        var searchSpace = new ExpressionTreeSearchSpace(1, 1, [allowed, Symbols.Constant(Math.PI, "pi")]);

        searchSpace.Contains(Parameter(Symbols.Parameter(new UniformDoubleDistribution(100, 200), perturbation: new AdditiveNumericPerturbation(new NormalDoubleDistribution(0, 1))), 100.0).Build()).ShouldBeTrue();
        searchSpace.Contains(Constant(Math.PI).Build()).ShouldBeFalse();
        searchSpace.Contains(Constant(Math.PI, "pi").Build()).ShouldBeTrue();
    }

    [Fact]
    public void Contains_AcceptsExpressionsWithinStructuralLimits()
    {
        var searchSpace = new ExpressionTreeSearchSpace(5, 3, Symbols.MinimalOperations, ["x0", "x1"], [Symbols.Constant(2.0)]);

        searchSpace.Contains(CreateLinearExpression()).ShouldBeTrue();
    }

    [Fact]
    public void Contains_RejectsExpressionsAboveLengthOrDepthLimits()
    {
        var expression = CreateLinearExpression();

        new ExpressionTreeSearchSpace(4, 3, Symbols.MinimalOperations, ["x0", "x1"], [Symbols.Constant(2.0)]).Contains(expression).ShouldBeFalse();
        new ExpressionTreeSearchSpace(5, 2, Symbols.MinimalOperations, ["x0", "x1"], [Symbols.Constant(2.0)]).Contains(expression).ShouldBeFalse();
    }

    [Fact]
    public void Contains_RejectsExpressionsAboveTheMaximumLength()
    {
        new ExpressionTreeSearchSpace(4, 3, Symbols.MinimalOperations, ["x0", "x1"], [Symbols.Constant(2.0)])
            .Contains(CreateLinearExpression()).ShouldBeFalse();
    }

    [Fact]
    public void Contains_RejectsExpressionsAboveTheMaximumDepth()
    {
        new ExpressionTreeSearchSpace(5, 2, Symbols.MinimalOperations, ["x0", "x1"], [Symbols.Constant(2.0)])
            .Contains(CreateLinearExpression()).ShouldBeFalse();
    }

    [Fact]
    public void Contains_RejectsDisallowedOperationsAndVariables()
    {
        var expression = CreateLinearExpression();
        var operations = new ExpressionTreeSearchSpace(5, 3, [Symbols.Multiplication, new VariableSymbol(["x0", "x1"]), Symbols.Constant(2.0)]);
        var variables = new ExpressionTreeSearchSpace(5, 3, Symbols.MinimalOperations, ["x0"], [Symbols.Constant(2.0)]);

        operations.Contains(expression).ShouldBeFalse();
        variables.Contains(expression).ShouldBeFalse();
    }

    [Fact]
    public void Contains_RejectsDisallowedOperations()
    {
        var searchSpace = new ExpressionTreeSearchSpace(5, 3, [Symbols.Multiplication, new VariableSymbol(["x0", "x1"]), Symbols.Constant(2.0)]);

        searchSpace.Contains(CreateLinearExpression()).ShouldBeFalse();
    }

    [Fact]
    public void Contains_RejectsDisallowedVariables()
    {
        var searchSpace = new ExpressionTreeSearchSpace(5, 3, Symbols.MinimalOperations, ["x0"], [Symbols.Constant(2.0)]);

        searchSpace.Contains(CreateLinearExpression()).ShouldBeFalse();
    }

    [Fact]
    public void Contains_AggregatesVariableDomainsAcrossSeparateSymbols()
    {
        var origin = new VariableSymbol(["x0", "x1"]);
        var expression = ExpressionTree.FromNode(origin.CreateNode("x0"));
        var searchSpace = new ExpressionTreeSearchSpace(1, 1,
        [
            new VariableSymbol(["x0"]),
            new VariableSymbol(["x1"])
        ]);

        searchSpace.Contains(expression).ShouldBeTrue();
    }

    [Fact]
    public void Contains_AcceptsVariableOriginsNarrowerThanTheAggregateDomain()
    {
        var origin = new VariableSymbol(["x0"]);
        var expression = ExpressionTree.FromNode(origin.CreateNode("x0"));
        var searchSpace = new ExpressionTreeSearchSpace(1, 1, [new VariableSymbol(["x0", "x1"])]);

        searchSpace.Contains(expression).ShouldBeTrue();
    }

    [Fact]
    public void Contains_IgnoresVariableSelectionWeights()
    {
        var origin = new VariableSymbol(["x0", "x1"], [1.0, 3.0]);
        var expression = ExpressionTree.FromNode(origin.CreateNode("x1"));
        var searchSpace = new ExpressionTreeSearchSpace(1, 1, [new VariableSymbol(["x0", "x1"], [3.0, 1.0])]);

        searchSpace.Contains(expression).ShouldBeTrue();
    }

    [Fact]
    public void Contains_RejectsVariableOriginsThatCanPerturbToDisallowedNames()
    {
        var origin = new VariableSymbol(["x0", "x1"]);
        var expression = ExpressionTree.FromNode(origin.CreateNode("x0"));
        var searchSpace = new ExpressionTreeSearchSpace(1, 1, Array.Empty<FunctionSymbol>(), ["x0"], constants: []);

        searchSpace.Contains(expression).ShouldBeFalse();
    }

    [Fact]
    public void Contains_AcceptsEvolvableConstantsOnlyWhenThatTerminalFamilyIsPresent()
    {
        var evolvable = Parameter(100.0).Build();
        var allowed = new ExpressionTreeSearchSpace(1, 1, [Symbols.Parameter()]);
        var disallowed = new ExpressionTreeSearchSpace(1, 1, [new VariableSymbol(["x0"])]);

        allowed.Contains(evolvable).ShouldBeTrue();
        disallowed.Contains(evolvable).ShouldBeFalse();
        allowed.AllowsVariables.ShouldBeFalse();
        allowed.AllowsParameters.ShouldBeTrue();
    }

    [Fact]
    public void Contains_AcceptsAnAllowedCustomTerminal()
    {
        var symbol = new CustomTerminalSymbol();
        var searchSpace = new ExpressionTreeSearchSpace(1, 1, [symbol]);
        var expression = ExpressionTree.FromNode(symbol.CreateNode(1));

        searchSpace.Contains(expression).ShouldBeTrue();
    }

    [Fact]
    public void Constructor_ExposesTerminalFamilyCapabilities()
    {
        var constants = new ExpressionTreeSearchSpace(1, 1, [Symbols.Parameter()]);
        var variables = new ExpressionTreeSearchSpace(1, 1, [new VariableSymbol(["x0"])]);

        constants.AllowsVariables.ShouldBeFalse();
        constants.AllowsParameters.ShouldBeTrue();
        variables.AllowsVariables.ShouldBeTrue();
        variables.AllowsParameters.ShouldBeFalse();
    }

    [Fact]
    public void Constructor_RequiresAtLeastOneTerminalSymbol()
    {
        Should.Throw<ArgumentException>(() => new ExpressionTreeSearchSpace(1, 1, [Symbols.Addition]));
    }

    [Fact]
    public void WeightedSymbols_UseTheSearchSpaceSelectionWeights()
    {
        var searchSpace = new ExpressionTreeSearchSpace(1, 1,
        [
            (Symbols.Constant(1.0), 1.0),
            (Symbols.Constant(2.0), 3.0)
        ]);

        var symbol = searchSpace.SelectSymbol(0, new SequenceRandomNumberGenerator(0.9));
        symbol.ShouldBe(Symbols.Constant(2.0));
    }

    [Fact]
    public void SelectSymbol_ChoosesOnlyFromTheRequestedArityRange()
    {
        var searchSpace = new ExpressionTreeSearchSpace(10, 5,
        [
            (Symbols.Addition, 100.0),
            (new VariableSymbol(["x0"]), 1.0),
            (Symbols.Constant(2.0), 3.0),
            (Symbols.Negation, 6.0)
        ]);

        var symbol = searchSpace.SelectSymbol(0, 1, new SequenceRandomNumberGenerator(0.9));

        symbol.ShouldBe(Symbols.Negation);
    }

    [Fact]
    public void SelectSymbol_RejectsAnArityRangeWithoutCandidates()
    {
        var searchSpace = new ExpressionTreeSearchSpace(10, 5, Symbols.MinimalOperations, ["x0"]);

        Should.Throw<ArgumentException>(() =>
            searchSpace.SelectSymbol(3, 4, new SequenceRandomNumberGenerator(0.5)));
    }

    [Fact]
    public void Equality_UsesOnlyCanonicalConfigurationValues()
    {
        var first = new ExpressionTreeSearchSpace(10, 5, Symbols.MinimalOperations, ["x0", "x1"]);
        var second = new ExpressionTreeSearchSpace(10, 5, Symbols.MinimalOperations, ["x0", "x1"]);

        first.ShouldBe(second);
        first.GetHashCode().ShouldBe(second.GetHashCode());
    }

    [Fact]
    public void Equality_IncludesSymbolSelectionWeights()
    {
        Symbol[] symbols = [Symbols.Addition, new VariableSymbol(["x0"])];
        var first = new ExpressionTreeSearchSpace(10, 5, symbols, [1.0, 2.0]);
        var second = new ExpressionTreeSearchSpace(10, 5, symbols, [1.0, 3.0]);

        first.ShouldNotBe(second);
    }

    [Fact]
    public void Constructor_RetainsDuplicateSymbolEntries()
    {
        var searchSpace = new ExpressionTreeSearchSpace(10, 5, [Symbols.Addition, Symbols.Addition, new VariableSymbol(["x0"])]);

        searchSpace.Symbols.ShouldBe([Symbols.Addition, Symbols.Addition, new VariableSymbol(["x0"])]);
        searchSpace.GetSymbols(2).ShouldBe([Symbols.Addition, Symbols.Addition]);
    }

    [Fact]
    public void Reweighting_RebuildsTheDerivedAritySamplers()
    {
        Symbol[] symbols = [Symbols.Addition, Symbols.Multiplication, new VariableSymbol(["x0"])];
        var searchSpace = new ExpressionTreeSearchSpace(10, 5, symbols, [1.0, 0.0, 0.0]);

        var reweighted = searchSpace with { SelectionWeights = [0.0, 1.0, 0.0] };

        // Both the per-arity and the precomputed arity-range samplers slice the weights, so both must be rebuilt.
        searchSpace.SelectSymbol(2, new SequenceRandomNumberGenerator()).ShouldBe(Symbols.Addition);
        reweighted.SelectSymbol(2, new SequenceRandomNumberGenerator()).ShouldBe(Symbols.Multiplication);
        searchSpace.SelectSymbol(0, 2, new SequenceRandomNumberGenerator()).ShouldBe(Symbols.Addition);
        reweighted.SelectSymbol(0, 2, new SequenceRandomNumberGenerator()).ShouldBe(Symbols.Multiplication);

        reweighted.Symbols.ShouldBe(searchSpace.Symbols);
        reweighted.SelectionWeights.ShouldBe([0.0, 1.0, 0.0]);
        reweighted.ShouldNotBe(searchSpace);
        reweighted.ShouldBe(new ExpressionTreeSearchSpace(10, 5, symbols, [0.0, 1.0, 0.0]));
    }

    [Fact]
    public void Reweighting_KeepsTheSymbolCountFixed()
    {
        var searchSpace = new ExpressionTreeSearchSpace(10, 5, [Symbols.Addition, new VariableSymbol(["x0"])], [1.0, 2.0]);

        Should.Throw<ArgumentException>(() => { _ = searchSpace with { SelectionWeights = [1.0] }; });
        (searchSpace with { SelectionWeights = [] }).SelectionWeights.ShouldBeEmpty();
    }

    [Fact]
    public void ChangingALimit_LeavesTheDerivedSamplersIntact()
    {
        var searchSpace = new ExpressionTreeSearchSpace(10, 5, [Symbols.Addition, Symbols.Multiplication, new VariableSymbol(["x0"])], [1.0, 0.0, 0.0]);

        var deeper = searchSpace with { MaximumDepth = 8 };

        deeper.MaximumDepth.ShouldBe(8);
        deeper.MaximumLength.ShouldBe(10);
        deeper.SelectionWeights.ShouldBe([1.0, 0.0, 0.0]);
        deeper.SelectSymbol(2, new SequenceRandomNumberGenerator()).ShouldBe(Symbols.Addition);
        deeper.ShouldNotBe(searchSpace);
        Should.Throw<ArgumentOutOfRangeException>(() => { _ = searchSpace with { MaximumDepth = 0 }; });
        Should.Throw<ArgumentOutOfRangeException>(() => { _ = searchSpace with { MaximumLength = 0 }; });
    }

    [Fact]
    public void Constructor_KeepsAnEmptyListOfConstantsEmpty()
    {
        var searchSpace = new ExpressionTreeSearchSpace(10, 5, Symbols.MinimalOperations, ["x0"], constants: []);

        searchSpace.AllowsParameters.ShouldBeFalse();
        searchSpace.TerminalSymbols.ShouldBe([Symbols.Variable(["x0"])]);
    }

    [Fact]
    public void Constructor_RejectsSymbolsInTheWrongList()
    {
        Should.Throw<ArgumentException>(() => new ExpressionTreeSearchSpace(10, 5, [Symbols.Parameter()], ["x0"])).ParamName.ShouldBe("operations");
        Should.Throw<ArgumentException>(() => new ExpressionTreeSearchSpace(10, 5, [Symbols.Addition], ["x0"], [Symbols.Negation])).ParamName.ShouldBe("constants");
    }

    [Fact]
    public void Constructor_RejectsTwoDeclarationsOfOneParameterName()
    {
        var unbounded = Symbols.Parameter("k", 1.0);

        Should.Throw<ArgumentException>(() => new ExpressionTreeSearchSpace(1, 1, [unbounded, Symbols.Parameter("k", 1.0, minimum: 0.0)])).Message.ShouldContain("'k'");
        Should.Throw<ArgumentException>(() => new ExpressionTreeSearchSpace(1, 1, [unbounded, Symbols.Parameter("k", 1)])).Message.ShouldContain("'k'");
        new ExpressionTreeSearchSpace(1, 1, [unbounded, Symbols.Parameter("k", 1.0)]).Symbols.Count.ShouldBe(2);
    }

    [Fact]
    public void Contains_ChecksTheTypeTheBoundsAndTheNameOfAParameter()
    {
        var searchSpace = new ExpressionTreeSearchSpace(1, 1, [Symbols.Parameter(1.0, minimum: 0.0), Symbols.Parameter("k", 1.0, maximum: 5.0)]);

        searchSpace.Contains(Parameter(7.0, minimum: 0.0).Build()).ShouldBeTrue();
        searchSpace.Contains(Parameter(7.0).Build()).ShouldBeFalse();
        searchSpace.Contains(Parameter(7, minimum: 0).Build()).ShouldBeFalse();
        searchSpace.Contains(Parameter(Symbols.Parameter("k", 1.0, maximum: 5.0), 4.0).Build()).ShouldBeTrue();
        searchSpace.Contains(Parameter(Symbols.Parameter("k", 1.0, maximum: 6.0)).Build()).ShouldBeFalse();
        searchSpace.Contains(Parameter(Symbols.Parameter("m", 1.0, maximum: 5.0)).Build()).ShouldBeFalse();
    }

    private static ExpressionTree CreateLinearExpression() =>
        (Variable("x0") + Constant(2.0) * Variable("x1")).Build();

    private sealed record CustomTerminalSymbol() : Symbol<int>("terminal", 0)
    {
        protected override int CreateValue(IRandomNumberGenerator random) => 0;

        protected override void Emit(ExpressionNode<int> node, IExpressionEmitter emitter) => emitter.EmitConstant(node.Value);
    }

    [Fact]
    public void AllowsParameters_CountsThoseInsideADefinedFunction()
    {
        var scaled = Symbols.Define("scaled", x => x * ExpressionDraft.Parameter(1.0));
        var twice = Symbols.Define("twice", x => x + x);

        new ExpressionTreeSearchSpace(5, 3, [scaled], ["x"], constants: []).AllowsParameters.ShouldBeTrue();
        new ExpressionTreeSearchSpace(5, 3, [twice], ["x"], constants: []).AllowsParameters.ShouldBeFalse();
    }

    [Fact]
    public void Constructor_NamesTheDifferenceBetweenTwoDeclarationsOfAName()
    {
        Should.Throw<ArgumentException>(() => new ExpressionTreeSearchSpace(5, 3, [Symbols.Parameter("k", 1.0), Symbols.Parameter("k", 2.0)]))
            .Message.ShouldStartWith("The declarations of the parameter 'k' differ in their start: 1 and 2.");
    }
}
