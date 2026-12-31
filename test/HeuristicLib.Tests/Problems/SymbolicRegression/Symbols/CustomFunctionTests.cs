using HEAL.HeuristicLib.Tests.TestSupport;

using static HEAL.HeuristicLib.SymbolicRegression.ExpressionDraft;

namespace HEAL.HeuristicLib.Tests.SymbolicRegression;

/// <summary>Checks functions that derive from <see cref="FunctionSymbol"/> and write their instructions themselves.</summary>
public sealed class CustomFunctionTests
{
    private static readonly ExpressionDraft X = Variable("x");

    [Fact]
    public void AFunction_NeedsANameAndNoNegativeArity()
    {
        Should.Throw<ArgumentException>(() => new SumSymbol(" ", 1)).ParamName.ShouldBe("name");
        Should.Throw<ArgumentOutOfRangeException>(() => new SumSymbol("total", -1)).ParamName.ShouldBe("arity");
    }

    // arity: a terminal for 0; one and two children have nodes of their own; a list of children from 3 on
    [Theory]
    [InlineData(0, "total()", 0.0, 1.0)]
    [InlineData(1, "total(x)", 5.0, 3.0)]
    [InlineData(2, "total(x, x)", 10.0, 5.0)]
    [InlineData(3, "total(x, x, x)", 15.0, 7.0)]
    public void AFunction_IsWrittenComputedAndScoredForEveryArity(int arity, string text, double value, double score)
    {
        var symbol = new SumSymbol("total", arity);
        var expression = symbol.Call([.. Enumerable.Repeat(X, arity)]).Build();

        expression.Length.ShouldBe(1 + arity);
        expression.ToInfixString().ShouldBe(text);
        expression.EvaluateRow(("x", 5.0)).ShouldBe(value);
        ExpressionMetrics.Complexity.Evaluate(expression).ShouldBe(score); // 1 plus 2 for every variable
    }

    [Fact]
    public void Functions_AreEqualIfTheirTypesNamesAndSettingsAre()
    {
        new SumSymbol("total", 2).ShouldBe(new SumSymbol("total", 2));
        new SumSymbol("total", 2).ShouldNotBe(new SumSymbol("total", 3));
        new SumSymbol("total", 2).ShouldNotBe(new SumSymbol("other", 2));
        new SumSymbol("sigmoid", 1).ShouldNotBe(Symbols.Sigmoid);
        new SumSymbol("total", 1).ShouldNotBe(Symbols.Define("total", x => x));
        new SumSymbol("total", 1).Call(X).Build().ShouldBe(new SumSymbol("total", 1).Call(X).Build());
    }

    // Like a composed function, it needs a search space, and backticks tell it from a built-in function of the same name.
    [Theory]
    [InlineData("total", "total(x)")]
    [InlineData("sigmoid", "`sigmoid`(x)")]
    [InlineData("moving average", "`moving average`(x)")]
    public void Text_IsReadWithTheSearchSpace(string name, string text)
    {
        var symbol = new SumSymbol(name, 1);
        var space = new ExpressionTreeSearchSpace(5, 3, [symbol, Symbols.Sigmoid, Symbols.Variable(["x"])]);
        var expression = symbol.Call(X).Build(space);

        expression.ToInfixString().ShouldBe(text);
        InfixExpressionParser.Parse(text, space).ShouldBe(expression);
        InfixExpressionParser.TryParse(text, out _).ShouldBeFalse();
        InfixExpressionParser.Parse("sigmoid(x)", space).Root.Symbol.ShouldBe(Symbols.Sigmoid);
    }

    [Fact]
    public void AFunction_WorksWithinAComposedOne()
    {
        var function = Symbols.Define("shifted", x => new SumSymbol("total", 2).Call(x, Parameter("shift", 3.0)));

        function.Call(X).Build().EvaluateRow(("x", 5.0)).ShouldBe(8.0);
    }

    [Fact]
    public void Derivatives_AreThoseOfTheBuiltInFunction()
    {
        double[] x = [-1.0, 0.0, 2.0];

        var own = Differentiate(new LogisticSymbol().Call(Parameter(0.5) * X).Build());
        var builtIn = Differentiate(Sigmoid(Parameter(0.5) * X).Build());

        own.ShouldBe(builtIn);
        // At zero, the logistic function of 0.5 * x changes with the factor by x / 4, which is zero.
        own[1].ShouldBe(0.0);
        // y = 1 / (1 + 1 / e) at x = 2, and the derivative is x * y * (1 - y).
        var y = 1.0 / (1.0 + Math.Exp(-1.0));
        own[2].ShouldBe(2.0 * y * (1.0 - y), tolerance: 1e-15);

        double[] Differentiate(ExpressionTree expression)
        {
            using var execution = expression.CompileForFitting().Program.CreateExecution([x], x.Length);
            var derivatives = new double[x.Length];
            execution.EvaluateWithJacobian([0.5], new double[x.Length], derivatives);
            return derivatives;
        }
    }

    // Creation, crossover, mutation, fitting and both objectives treat the copy like the original.
    [Fact]
    public void ASearch_TakesTheSamePathWithACopyOfABuiltInFunction()
    {
        var logistic = new LogisticSymbol();

        var own = Search(logistic);

        own.Count(candidate => candidate.Text.Contains("logistic", StringComparison.Ordinal)).ShouldBeGreaterThan(0);
        own.Select(candidate => candidate with { Text = candidate.Text.Replace("logistic", "sigmoid", StringComparison.Ordinal) }).ShouldBe(Search(Symbols.Sigmoid));

        static List<(string Text, ObjectiveVector Objectives)> Search(FunctionSymbol function)
        {
            double[] x = [.. Enumerable.Range(0, 40).Select(row => (row - 20) / 5.0)];
            var data = new RegressionData(
                new DataFrame([Series<double>.FromOwnedArray("x", x)]),
                Series<double>.FromOwnedArray("y", [.. x.Select(value => 3.0 * Math.Tanh(value) + value)]));
            var problem = new SymbolicRegressionProblem(data, Metrics.MSE, ExpressionMetrics.Complexity,
                new ExpressionTreeSearchSpace(15, 6, [Symbols.Addition, Symbols.Multiplication, function, Symbols.Variable(["x"]), Symbols.Parameter()]));
            var algorithm = new GeneticAlgorithm<ExpressionTree>
            {
                PopulationSize = 40,
                MaximumGenerations = 5,
                Creator = new ProbabilisticTreeCreator(),
                Crossover = new SubtreeCrossover(),
                Mutator = ChoosePerItemOperator.Create(new NodeReplacementMutator(), new SubtreeMutator(), new ShrinkSubtreeMutator()),
                MutationRate = 0.5,
                Selector = new RandomSelector<ExpressionTree>(),
                Refiner = new NumericParameterFittingRefiner()
            };
            return
            [
                .. algorithm.RunToCompletion(problem, RandomNumberGenerator.Create(7)).Population.EvaluatedCandidates
                    .Select(candidate => (candidate.Candidate.ToInfixString(), candidate.ObjectiveVector))
            ];
        }
    }

    private sealed record SumSymbol : FunctionSymbol
    {
        internal SumSymbol(string name, int arity)
            : base(name, arity)
        {
        }

        protected override void Emit(IExpressionEmitter emitter)
        {
            emitter.EmitConstant(0.0);
            for (var i = 0; i < Arity; i++)
            {
                emitter.EmitChild(i);
                emitter.EmitOperation(Operation.Add);
            }
        }
    }

    private sealed record LogisticSymbol() : FunctionSymbol("logistic", arity: 1)
    {
        public override double ScoreComplexity(ReadOnlySpan<ComplexityInput> inputs) => Math.Pow(2.0, inputs[0].Score);

        protected override void Emit(IExpressionEmitter emitter)
        {
            emitter.EmitConstant(1.0);
            emitter.EmitConstant(1.0);
            emitter.EmitChild(0);
            emitter.EmitOperation(Operation.Negate);
            emitter.EmitOperation(Operation.Exp);
            emitter.EmitOperation(Operation.Add);
            emitter.EmitOperation(Operation.Divide);
        }
    }
}
