using System.Numerics.Tensors;
using HEAL.HeuristicLib.Operators;
using static HEAL.HeuristicLib.SymbolicRegression.ExpressionDraft;

namespace HEAL.HeuristicLib.Tests.SymbolicRegression;

public sealed class TypedSearchSpaceTests
{
    private static readonly ExpressionType Number = new();
    private static readonly ExpressionType Integer = new(DType.Int32);

    [Fact]
    public void AMissingDescription_IsAnErrorThatSaysWhatToPass()
    {
        Should.Throw<ArgumentException>(() => new ExpressionTreeSearchSpace()).Message.ShouldContain("Pass 'symbols', 'inputs' or both.");
        Should.Throw<ArgumentException>(() => new ExpressionTreeSearchSpace(symbols: [Symbols.Variable(["x", "z"])], inputs: new([new("x")])))
            .Message.ShouldContain("'z'");
        Should.Throw<ArgumentException>(() => new ExpressionTreeSearchSpace(symbols: [Symbols.Variable(["name"])], inputs: new([new("name", DType.String)])))
            .Message.ShouldContain("'name'");
        Should.Throw<ArgumentException>(() => new ExpressionTreeSearchSpace(inputs: new([new("x"), new("name", DType.String)]))).Message.ShouldContain("'name'");
    }

    [Theory]
    [InlineData("x", "")]
    [InlineData("n", "")]
    [InlineData("x, v", "mean, std, min, max")]
    [InlineData("m", "mean, std, min, max")]
    [InlineData("b", "if, and, or, not")]
    [InlineData("flags", "if, and, or, not, any, all")]
    [InlineData("x, v, flags", "mean, std, min, max, if, and, or, not, any, all")]
    public void WithoutSymbols_TheColumnsDecide(string columns, string expectedFunctions)
    {
        ColumnSchema[] all = [new("x"), new("n", DType.Int32), new("v", DType.Float64, [3]), new("m", DType.Float64, [2, 3]), new("b", DType.Boolean), new("flags", DType.Boolean, [2])];
        string[] names = columns.Split(", ");
        var inputs = new DataSchema([.. names.Select(name => all.Single(column => column.Name == name))]);

        var space = new ExpressionTreeSearchSpace(inputs: inputs);

        FunctionSymbol[] functions = [.. expectedFunctions.Split(", ", StringSplitOptions.RemoveEmptyEntries).Select(name => Symbols.FindBuiltIn(name)!)];
        space.Symbols.ShouldBe([.. Symbols.DefaultOperations, .. functions, Symbols.Variable(names), Symbols.Parameter()]);
        (space.MaximumLength, space.MaximumDepth, space.Inputs).ShouldBe((25, 8, inputs));
    }

    [Fact]
    public void RequiredResults_HoldTogether()
    {
        var space = new ExpressionTreeSearchSpace(symbols: [Symbols.Variable(["x"])]);

        space.RequiredResult.ShouldBeNull();
        space.ForResult(Number).RequiredResult.ShouldBe(Number);
        space.ForResult(Number).ForResult(Number).ShouldBe(space.ForResult(Number));
        // Each integer is also an allowed number.
        space.ForResult(Number).ForResult(Integer).RequiredResult.ShouldBe(Integer);
        space.ForResult(Integer).ForResult(Number).RequiredResult.ShouldBe(Integer);
        Should.Throw<ArgumentException>(() => space.ForResult(Number).ForResult(new ExpressionType(DType.Boolean))).Message.ShouldContain("Boolean");
        Should.Throw<ArgumentException>(() => space.ForResult(Number).ForResult(new ExpressionType(DType.Float64, [1])));
        Should.Throw<ArgumentException>(() => space.ForResult(new ExpressionType(DType.String)));
    }

    // Everything calculates with every number, or else a formula must be checked.
    public static TheoryData<bool, ExpressionTreeSearchSpace> Restrictions { get; } = new()
    {
        { false, Create([Symbols.Variable(["x"])]) },
        { false, Create([.. Symbols.NumericOperations, Symbols.Variable(["x", "n"]), Symbols.Parameter(), Symbols.Parameter(1), Symbols.Constant(2)]) },
        { false, Create([.. Symbols.NumericOperations, Symbols.Variable(["x", "n"])]).ForResult(Number) },
        { false, Create([Symbols.Function("double", x => 2.0 * x), Symbols.Define("next", x => x + Constant(1.0)), Symbols.Variable(["x"])]) },
        { true, Create([Symbols.Variable(["x", "n"])]).ForResult(Integer) },
        { true, Create([Symbols.Division, Symbols.Variable(["n"])]).ForResult(Integer) },
        { true, Create([Symbols.Variable(["x", "b"])]) },
        { true, Create([Symbols.Variable(["x", "v"])]) },
        { true, Create([Symbols.Greater, Symbols.Variable(["x"])]) },
        { true, Create([Symbols.Variable(["x"]), Symbols.Constant(true)]) },
        { true, Create([Symbols.Mean, Symbols.Variable(["x"])]) },
        { true, Create([Symbols.Element, Symbols.Variable(["x"])]) },
        { true, Create([Symbols.Function("count", (int n) => 2 * n), Symbols.Variable(["x"])]) }
    };

    [Theory]
    [MemberData(nameof(Restrictions))]
    public void OnlyOrdinaryNumbers_HaveNoRestrictions(bool expected, ExpressionTreeSearchSpace space)
    {
        space.HasPlacementRestrictions.ShouldBe(expected);
        (space with { MaximumLength = 5 }).HasPlacementRestrictions.ShouldBe(expected);
    }

    [Theory]
    [InlineData("x + mean(v)", true)]
    [InlineData("n", true)]
    [InlineData("v", false)]
    [InlineData("mean(x)", false)]
    [InlineData("v + w", false)]
    [InlineData("b", false)]
    [InlineData("x + b", false)]
    [InlineData("v[1]", true)]
    [InlineData("v[^2]", true)]
    [InlineData("v[2]", false)]
    [InlineData("v[^3]", false)]
    [InlineData("mean(v[0..2])", true)]
    [InlineData("mean(v[1..3])", false)]
    [InlineData("mean(v[2..])", false)]
    public void AFormula_BelongsOnlyIfItCalculatesTheResult(string formula, bool expected)
    {
        var space = Create([Symbols.Mean, Symbols.Addition, Symbols.Element, Symbols.Segment, Symbols.Variable(["x", "n", "b", "v", "w"])]);

        space.ForResult(Number).Contains(InfixExpressionParser.Parse(formula)).ShouldBe(expected);
    }

    // Each level doubles the instructions of the level below, so 19 levels give 2^19 variables, about as many additions, and 18 give half as many.
    [Theory]
    [InlineData(20, true)]
    [InlineData(21, false)]
    public void AFormulaWithTooManyInstructions_DoesNotBelong(int depth, bool expected)
    {
        var twice = Symbols.Define("twice", x => x + x);
        var space = new ExpressionTreeSearchSpace(30, 30, [twice, Symbols.Variable(["x"])]);
        var formula = Variable("x");
        for (var i = 1; i < depth; i++)
            formula = Apply(twice, formula);
        var expression = formula.Build();

        space.HasPlacementRestrictions.ShouldBeFalse();
        space.Contains(expression).ShouldBe(expected);
        if (!expected)
        {
            Should.Throw<InvalidOperationException>(() => expression.Compile());
            GrowTreeCreator.Create(RandomNumberGenerator.Create(1), space with { MaximumLength = 21 }).Depth.ShouldBeLessThan(21);
            return;
        }

        expression.Compile(optimize: false).Length.ShouldBe((1 << 20) - 1);
    }

    // A symbol of the user can read any column, also one that no variable names.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AnOwnTerminal_ReadsAColumnWithoutAVariable(bool hasInputs)
    {
        double[] x = [1.0, 2.0, 3.0, 5.0];
        double[] z = [4.0, -1.0, 0.5, 2.0];
        var data = new RegressionData(new DataFrame([new Series<double>("x", x), new Series<double>("z", z)]), new Series<double>("y", x.Zip(z, (a, b) => a + b).ToArray()));
        var space = new ExpressionTreeSearchSpace(
            7, 3, [Symbols.Addition, new ColumnSymbol("z"), Symbols.Variable(["x"])], hasInputs ? data.Inputs.Schema : null);
        var problem = new SymbolicRegressionProblem(data, space);
        var random = RandomNumberGenerator.Create(3);

        var formulas = Enumerable.Range(0, 50).Select(_ => GrowTreeCreator.Create(random, problem.SearchSpace)).ToArray();

        space.HasPlacementRestrictions.ShouldBeFalse();
        formulas.ShouldAllBe(formula => problem.SearchSpace.Contains(formula));
        formulas.Min(formula => problem.Evaluate(formula)[0]).ShouldBe(0.0);
    }

    [Fact]
    public void AnOwnTerminal_ReadsAnArrayWithoutAVariable()
    {
        var data = new RegressionData(
            new DataFrame([new Series<double>("x", [1.0, 2.0]), Series.FromRows("v", [[3.0, 5.0], [4.0, 8.0]])]), new Series<double>("y", [6.0, 10.0]));
        var space = new ExpressionTreeSearchSpace(3, 2, [Symbols.Addition, new ColumnElementSymbol("v", 2), Symbols.Variable(["x"])], data.Inputs.Schema);
        var problem = new SymbolicRegressionProblem(data, space);
        var random = RandomNumberGenerator.Create(3);

        var formulas = Enumerable.Range(0, 100).Select(_ => GrowTreeCreator.Create(random, problem.SearchSpace)).ToArray();

        formulas.Min(formula => problem.Evaluate(formula)[0]).ShouldBe(0.0);
        // Without the inputs, the column would be one number per row.
        new ExpressionTreeSearchSpace(3, 2, [Symbols.Addition, new ColumnElementSymbol("v", 2), Symbols.Variable(["x"])])
            .Contains(formulas.First(formula => problem.Evaluate(formula)[0] <= 0.0)).ShouldBeFalse();
    }

    // Without the check, the search would only fail at its first formula with the column.
    [Theory]
    [InlineData(true, "Column 'z' is missing.")]
    [InlineData(false, "Column 'z' must have a Float64 array of shape [2] per row")]
    public void TheTrainingData_NeedAllInputs(bool isMissing, string expectedMessage)
    {
        var inputs = new DataSchema([new("x"), new("z", DType.Float64, [2])]);
        var space = new ExpressionTreeSearchSpace(3, 2, [Symbols.Addition, new ColumnElementSymbol("z", 2), Symbols.Variable(["x"])], inputs);
        var x = new Series<double>("x", [1.0, 2.0]);
        var data = new RegressionData(new DataFrame(isMissing ? [x] : [x, new Series<double>("z", [1.0, 2.0])]), new Series<double>("y", [1.0, 2.0]));

        Should.Throw<ArgumentException>(() => new SymbolicRegressionProblem(data, space)).Message.ShouldContain(expectedMessage);
        // The rule is the same if nothing reads the column.
        Should.Throw<ArgumentException>(() => new SymbolicRegressionProblem(data, new ExpressionTreeSearchSpace(symbols: [Symbols.Variable(["x"])], inputs: inputs)))
            .Message.ShouldContain(expectedMessage);
    }

    [Fact]
    public void ATerminalWithData_IsAskedForTheRequiredType()
    {
        var space = Create([new WantedTruthSymbol()]).ForResult(new ExpressionType(DType.Boolean));

        space.ShouldFit(GrowTreeCreator.Create(RandomNumberGenerator.Create(1), space));
    }

    // A stack overflow would end the process, so the types of a deep formula are found without recursion.
    [Fact]
    public void ADeepFormula_IsCheckedWithALittleStack()
    {
        var first = Symbols.Define("first", (x, _) => x);
        var space = new ExpressionTreeSearchSpace(
            int.MaxValue, int.MaxValue, [Symbols.Negation, first, Symbols.Variable(["x", "isHot"])],
            new DataSchema([new("x"), new("isHot", DType.Boolean)]));
        var (x, isHot) = (Variable("x"), Variable("isHot"));
        // The last one does not use the part that cannot calculate, but every part must be able to.
        ExpressionTree[] formulas = [.. new[] { x, isHot, first.Call(x, Negate(isHot)) }.Select(start => Nest(start.Build()))];
        bool[] results = [];
        var thread = new Thread(() => results = [.. formulas.Select(space.Contains)], maxStackSize: 1024 * 1024);

        thread.Start();
        thread.Join();

        results.ShouldBe([true, false, false]);

        static ExpressionTree Nest(ExpressionTree start)
        {
            return new ExpressionTree(Enumerable.Range(0, 2_500).Aggregate(start.Root, (node, _) => Symbols.Negation.CreateNode(node)));
        }
    }

    // Another place can be long, so also a shorter formula can need too many instructions.
    [Fact]
    public void AShrunkFormula_IsCheckedToo()
    {
        var twice = Symbols.Define("twice", x => x + x);
        var parent = Apply(Symbols.Subtraction, Nest(twice, Variable("x"), 17), Apply(Symbols.Negation, Variable("x"))).Build();
        var space = new ExpressionTreeSearchSpace(40, 30, [twice, Symbols.Subtraction, Symbols.Negation, new LongTerminalSymbol(900_000), Symbols.Variable(["x"], [0.0])]);
        space.Contains(parent).ShouldBeTrue();
        var random = RandomNumberGenerator.Create(33);

        for (var i = 0; i < 50; i++)
            space.Contains(ShrinkSubtreeMutator.Mutate(parent, random, space)).ShouldBeTrue();
    }

    // No number of drawn values proves that the next one fits as well.
    [Fact]
    public void ASymbolWithARareType_IsCheckedEachTime()
    {
        var space = Create([Symbols.Addition, new RareTruthSymbol(1000), Symbols.Variable(["x"])]).ForResult(Number);
        var random = RandomNumberGenerator.Create(23);

        space.HasPlacementRestrictions.ShouldBeTrue();
        for (var i = 0; i < 3000; i++)
            space.ShouldFit(GrowTreeCreator.Create(random, space));
    }

    [Fact]
    public void ASymbolWithData_AlwaysKnowsTheTypes()
    {
        var space = new ExpressionTreeSearchSpace(2, 2, [new DigitSymbol(), Symbols.Variable(["x"])]);
        var random = RandomNumberGenerator.Create(4);

        var digits = Enumerable.Range(0, 100).SelectMany(_ => GrowTreeCreator.Create(random, space).TraversePreOrder())
            .OfType<ExpressionNode<int>>().Select(node => node.Value).ToArray();
        var formula = new ExpressionTree(new DigitSymbol().CreateNode(5, Variable("x").Build().Root));

        digits.Distinct().Count().ShouldBe(9);
        digits.ShouldNotContain(0);
        LocalPerturbationMutator.Mutate(formula, random, [formula.RootPoint], space).ShouldBe(new ExpressionTree(new DigitSymbol().CreateNode(6, Variable("x").Build().Root)));
    }

    // Everything here needs a type that the table of types can only find in the right order or cannot hold at all.
    public static TheoryData<string, ExpressionTreeSearchSpace> PossibleSpaces { get; } = new()
    {
        { "long columns", CreateWithVectors([101, 201, 301, 401, 501, 601, 701], [Symbols.Segment, Symbols.Mean], Number) },
        { "long conditions", CreateWithVectors([101, 211, 307, 401, 503, 601], [Symbols.Segment, Symbols.Greater, Symbols.Any, Symbols.Parameter()], new ExpressionType(DType.Boolean)) },
        { "one fixed length", CreateWithVectors([1000], [Symbols.Segment, ArrayFunctions.TakeLength(437)], Number) },
        { "one fixed length inside a function", CreateWithVectors([1000], [Symbols.Segment, Symbols.Define("inner", x => ArrayFunctions.TakeLength(437).Call(x))], Number) },
        { "integers as numbers", CreateWithVectors([1000], [Symbols.Segment], new ExpressionType(DType.Float64, [987]), DType.Int32) },
        { "many shapes", CreateWithVectors([.. Enumerable.Range(2, 256)], [], Number, extra: new ColumnSchema("x")) },
        {
            "rows of a matrix",
            new ExpressionTreeSearchSpace(
                4, 4, [Symbols.Segment, Symbols.Element, ArrayFunctions.TakeLength(10), Symbols.Variable(["m"])], new([new("m", DType.Float64, [300, 10])])).ForResult(Number)
        }
    };

    [Theory]
    [MemberData(nameof(PossibleSpaces))]
    public void APossibleSpace_IsNeverReportedAsImpossible(string name, ExpressionTreeSearchSpace space)
    {
        var random = RandomNumberGenerator.Create(1);

        SearchConfigurationValidation.Validate(new GrowTreeCreator(), space).IsValid.ShouldBeTrue(name);
        for (var i = 0; i < 20; i++)
            space.ShouldFit(GrowTreeCreator.Create(random, space));
    }

    // The table lists what was drawn, which proves nothing about other values.
    [Fact]
    public void DrawnValues_ProveNothing()
    {
        var space = Create([new RareTruthSymbol(100_000), Symbols.Variable(["x"])]).ForResult(new ExpressionType(DType.Boolean));

        SearchConfigurationValidation.Validate(new GrowTreeCreator(), space).IsValid.ShouldBeTrue();
        Should.Throw<RetryableOperationException>(() => GrowTreeCreator.Create(RandomNumberGenerator.Create(1), space))
            .Message.ShouldBe("No formula that returns Boolean was found in 100 attempts, with a length of at most 9 and a depth of at most 4.");
    }

    [Fact]
    public void AFormulaWithTooManyElementsInARow_DoesNotBelong()
    {
        var inputs = new DataSchema([new("x", DType.Float64, [32768, 1]), new("y", DType.Float64, [32768]), new("s", DType.Float64, [1000, 1]), new("t", DType.Float64, [1000])]);
        var space = new ExpressionTreeSearchSpace(9, 4, [Symbols.Mean, Symbols.Addition, Symbols.Variable(["x", "y", "s", "t"])], inputs);
        var (large, small) = (Mean(Variable("x") + Variable("y")).Build(), Mean(Variable("s") + Variable("t")).Build());

        Should.Throw<InvalidOperationException>(() => large.Compile(inputs));
        space.Contains(large).ShouldBeFalse();
        space.ShouldFit(small);
    }

    // Every formula of the search space is one number, but the calculation inside is not.
    [Fact]
    public void AFunctionWithoutInputs_CanNeedTooManyElementsInARow()
    {
        var space = new ExpressionTreeSearchSpace(
            5, 5, [new MeanSumSymbol("x", "y"), new MeanSumSymbol("y", "y"), Symbols.Parameter()],
            new([new("x", DType.Float64, [32768, 1]), new("y", DType.Float64, [32768])]));
        var (large, small) = (Apply(new MeanSumSymbol("x", "y")).Build(), Apply(new MeanSumSymbol("y", "y")).Build());

        Should.Throw<InvalidOperationException>(() => large.Compile(space.Inputs!));
        space.HasPlacementRestrictions.ShouldBeFalse();
        space.Contains(large).ShouldBeFalse();
        space.ShouldFit(small);
    }

    // Between the symbols, there are only numbers. Inside, integers become much longer arrays than other numbers.
    [Theory]
    [InlineData("x", "n")]
    [InlineData("n", "x")]
    public void AFunctionWithVersions_CanNeedTooManyElementsForOneTypeOnly(string first, string second)
    {
        var make = Symbols.Function("make", (Expansion<double>)((_, result) => result.Clear()), ArrayShapeRule.From([]).To([2]))
            .Overload((Expansion<int>)((_, result) => result.Clear()), ArrayShapeRule.From([]).To([1 << 30]));
        var function = Symbols.Define("f", x => Mean(Apply(make, x) + Apply(make, x)));
        var space = new ExpressionTreeSearchSpace(2, 2, [function, Symbols.Variable([first, second])], new([new("x"), new("n", DType.Int32)]));

        Should.Throw<InvalidOperationException>(() => function.Call(Variable("n")).Build().Compile(space.Inputs!));
        space.HasPlacementRestrictions.ShouldBeFalse();
        space.Contains(function.Call(Variable("n")).Build()).ShouldBeFalse();
        space.ShouldFit(function.Call(Variable("x")).Build());
    }

    private delegate void Expansion<T>(ReadOnlySpan<T> x, TensorSpan<double> result);

    // The compiler adds a conversion of the result, and leaves out one that changes nothing.
    [Fact]
    public void Conversions_CountAsInstructions()
    {
        var twice = Symbols.Define("twice", x => x + x);
        var twiceConverted = Symbols.Define("twiceConverted", x => ToFloat64(x) + ToFloat64(x));
        var space = Create([twice, twiceConverted, Symbols.Negation, Symbols.Variable(["x", "n"])]) with { MaximumLength = 30, MaximumDepth = 30 };

        var tooLong = Apply(Symbols.Negation, Nest(twice, Variable("n"), 19)).Build();
        var fitting = Nest(twiceConverted, Variable("x"), 19).Build();

        Should.Throw<InvalidOperationException>(() => ExpressionCompiler.CompileForRegression(tooLong, space.Inputs));
        space.ForResult(Number).Contains(tooLong).ShouldBeFalse();
        // A regression accepts integers, and then converts them.
        space.ForResult(new ExpressionType(DType.Int32)).Contains(tooLong).ShouldBeFalse();
        fitting.Compile(space.Inputs!, optimize: false).Length.ShouldBe((1 << 20) - 1);
        space.ForResult(Number).Contains(fitting).ShouldBeTrue();
    }

    [Fact]
    public void AFunctionWithManyInstructions_CountsAlsoIfItRepeatsNothing()
    {
        var space = new ExpressionTreeSearchSpace(25, 25, [new LongSumSymbol(60_000), Symbols.Variable(["x"])]);

        var tooLong = Nest(new LongSumSymbol(60_000), Variable("x"), 10).Build();
        var fitting = Nest(new LongSumSymbol(60_000), Variable("x"), 8).Build();

        Should.Throw<InvalidOperationException>(() => tooLong.Compile());
        space.Contains(tooLong).ShouldBeFalse();
        space.Contains(fitting).ShouldBeTrue();
    }

    // With two types of numbers, 21 inputs have more than two million combinations.
    [Fact]
    public void AFunctionWithManyInputs_IsClassifiedQuickly()
    {
        var counter = new CallCounter();
        var space = new ExpressionTreeSearchSpace(43, 4, [new WideSymbol(21, counter), Symbols.Variable(["x", "n"])], new([new("x"), new("n", DType.Int32)]));

        var formula = GrowTreeCreator.Create(RandomNumberGenerator.Create(1), space);

        space.Contains(formula).ShouldBeTrue();
        counter.Count.ShouldBeLessThan(500_000);
    }

    private static ExpressionDraft Nest(FunctionSymbol function, ExpressionDraft formula, int count)
    {
        for (var i = 0; i < count; i++)
            formula = Apply(function, formula);

        return formula;
    }

    private static ExpressionTreeSearchSpace CreateWithVectors(int[] lengths, Symbol[] symbols, ExpressionType result, DType dType = DType.Float64, ColumnSchema? extra = null)
    {
        var columns = lengths.Select(length => new ColumnSchema($"v{length}", dType, [length])).ToList();
        if (extra is not null)
            columns.Add(extra);

        return new ExpressionTreeSearchSpace(9, 4, [.. symbols, Symbols.Variable([.. columns.Select(column => column.Name)])], new(columns)).ForResult(result);
    }

    private sealed class CallCounter
    {
        internal int Count { get; set; }
    }

    private sealed record WideSymbol : FunctionSymbol
    {
        private readonly CallCounter counter;

        internal WideSymbol(int arity, CallCounter counter)
            : base("wide", arity)
        {
            this.counter = counter;
        }

        protected override void Emit(IExpressionEmitter emitter)
        {
            counter.Count++;
            emitter.EmitChild(0);
            for (var i = 1; i < Arity; i++)
            {
                emitter.EmitChild(i);
                emitter.EmitOperation(Operation.Add);
            }
        }
    }

    [Fact]
    public void Equality_CoversTheInputsAndTheResult()
    {
        Symbol[] symbols = [Symbols.Variable(["x"])];
        var space = new ExpressionTreeSearchSpace(symbols: symbols, inputs: new([new("x")]));

        space.ShouldBe(new ExpressionTreeSearchSpace(symbols: symbols, inputs: new([new("x")])));
        space.ShouldNotBe(new ExpressionTreeSearchSpace(symbols: symbols));
        space.ShouldNotBe(new ExpressionTreeSearchSpace(symbols: symbols, inputs: new([new("x", DType.Int32)])));
        space.ShouldNotBe(space.ForResult(Number));
        space.ForResult(Number).ShouldBe(space.ForResult(Number));
        space.ForResult(Number).GetHashCode().ShouldBe(space.ForResult(Number).GetHashCode());
    }

    // Random symbols without regard to types, so that most formulas have a mistake somewhere.
    [Fact]
    public void TheSearchAndTheCompiler_AgreeAboutEveryFormula()
    {
        var random = RandomNumberGenerator.Create(11);
        var (validCount, invalidCount) = (0, 0);
        for (var run = 0; run < 400; run++)
        {
            var space = TypedSearchSpaces.Create(random, hasLargeArrays: run % 4 == 0);
            var inference = new TypeInference(space.Types.VariableTypes);
            for (var i = 0; i < 40; i++)
            {
                var expression = ExpressionTree.FromNode(CreateNode(space, maximumDepth: 4), random);
                var isValid = inference.TryInfer(expression.Root, out var value);
                var text = expression.ToInfixString();
                try
                {
                    var compiled = expression.Compile(space.Inputs!, optimize: false);
                    isValid.ShouldBeTrue(text);
                    value.Type.ShouldBe(compiled.ResultType, text);
                    // The compiler folds constants even without other optimizations.
                    value.InstructionCount.ShouldBeGreaterThanOrEqualTo(compiled.Length, text);
                    if (compiled.TypedProgram is TypedProgram program)
                        value.BufferLength.ShouldBeGreaterThanOrEqualTo(Math.Max(program.LengthPerRow.Doubles, Math.Max(program.LengthPerRow.Integers, program.LengthPerRow.Booleans)), text);
                    validCount++;
                }
                catch (InvalidOperationException)
                {
                    isValid.ShouldBeFalse(text);
                    invalidCount++;
                }
            }
        }

        validCount.ShouldBeGreaterThan(2000);
        invalidCount.ShouldBeGreaterThan(2000);

        ExpressionNode CreateNode(ExpressionTreeSearchSpace space, int maximumDepth)
        {
            var symbol = space.SelectSymbol(0, maximumDepth == 1 ? 0 : 4, random);
            return symbol.CreateNode(random, [.. Enumerable.Range(0, symbol.Arity).Select(_ => CreateNode(space, maximumDepth - 1))]);
        }
    }

    private static ExpressionTreeSearchSpace Create(Symbol[] symbols)
    {
        return new ExpressionTreeSearchSpace(9, 4, symbols, new([new("x"), new("n", DType.Int32), new("b", DType.Boolean), new("v", DType.Float64, [2]), new("w", DType.Float64, [3])]));
    }
}
