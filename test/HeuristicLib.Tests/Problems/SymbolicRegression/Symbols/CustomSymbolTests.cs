using System.Globalization;
using HEAL.HeuristicLib.Tests.TestSupport;
using HEAL.HeuristicLib.Tests.TestSupport.Random;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using static HEAL.HeuristicLib.SymbolicRegression.ExpressionDraft;

namespace HEAL.HeuristicLib.Tests.SymbolicRegression;

/// <summary>Checks the extension point for symbols that store a value of their own.</summary>
public sealed class CustomSymbolTests
{
    private static readonly ShiftSymbol Shift = new(Limit: 3);

    [Fact]
    public void EveryWayToCreateAnOccurrence_ChecksTheValue()
    {
        var child = Variable("x").Build().Root;

        Shift.IsValidValue(3).ShouldBeTrue();
        Shift.IsValidValue(4).ShouldBeFalse();
        Should.Throw<ArgumentException>(() => Shift.ThrowIfInvalidValue(4)).Message.ShouldContain("shift");
        Should.Throw<ArgumentException>(() => Shift.CreateNode(4, child));
        Should.Throw<ArgumentException>(() => Apply(Shift, 4, Variable("x")));
        Should.Throw<ArgumentException>(() => new ShiftSymbol(Limit: 0).CreateNode(new SequenceRandomNumberGenerator(), child));
        Should.Throw<ArgumentException>(() => Shift.CreateNode(3));
    }

    [Fact]
    public void AnOccurrence_StoresItsValueEvaluatesAndCompares()
    {
        var expression = Apply(Shift, 2, Variable("x")).Build();

        expression.Root.ShouldBeAssignableTo<ExpressionNode<int>>().Value.ShouldBe(2);
        expression.EvaluateRow(("x", 5.0)).ShouldBe(7.0);
        expression.ToInfixString().ShouldBe("shift(2, x)");
        expression.ShouldBe(Apply(Shift, 2, Variable("x")).Build());
        expression.ShouldNotBe(Apply(Shift, 3, Variable("x")).Build());
    }

    // The stored integer becomes a double beside x, so the formula needs no plan for integers. A fit leaves it as it is.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AStoredInteger_CalculatesWithDoublesAndWithIntegers(bool optimize)
    {
        var numbers = (Parameter("p", 1.0) * Apply(Shift, 2, Variable("x"))).Build();
        var integers = Apply(Shift, 2, Variable("n")).Build();
        var table = new DataFrame([new Series<double>("x", [1.0, 4.0]), new Series<int>("n", [1, 4])]);
        var data = new RegressionData(table, new Series<double>("y", [6.0, 12.0])); // 2 * (x + 2)

        numbers.Compile(optimize).TypedProgram.ShouldBeNull();
        numbers.Compile(optimize).Evaluate<double>(table).GetValues().ToArray().ShouldBe([3.0, 6.0]);
        integers.Compile(table, optimize).Evaluate<int>(table).GetValues().ToArray().ShouldBe([3, 6]);
        NumericParameterFitter.Fit(numbers, data, 20, TestContext.Current.CancellationToken)
            .GetParameter<double>("p").Value.ShouldBe(2.0, 1e-8);
    }

    [Fact]
    public void AMutation_ChangesTheValueUnlessTheResultIsInvalid()
    {
        var parent = Apply(Shift, 2, Constant(1.0)).Build();

        var changed = LocalPerturbationMutator.Mutate(parent, new SequenceRandomNumberGenerator(), LocalPerturbationTargets.All);
        var unchanged = LocalPerturbationMutator.Mutate(changed, new SequenceRandomNumberGenerator(), LocalPerturbationTargets.All);

        changed.Root.ShouldBeAssignableTo<ExpressionNode<int>>().Value.ShouldBe(3);
        changed.Root.GetChild(0).ShouldBeSameAs(parent.Root.GetChild(0));
        unchanged.ShouldBeSameAs(changed);
    }

    // An enum does not compare through IEquatable, so it needs a record around it.
    [Fact]
    public void AnEnumInARecord_IsStoredComparedAndWritten()
    {
        var symbol = new RoundingSymbol();
        var expression = Apply(symbol, new Rounding(MidpointRounding.ToZero), Constant(2.0)).Build();

        expression.ShouldBe(Apply(symbol, new Rounding(MidpointRounding.ToZero), Constant(2.0)).Build());
        expression.ShouldNotBe(Apply(symbol, new Rounding(MidpointRounding.ToEven), Constant(2.0)).Build());
        expression.ToInfixString().ShouldBe("roundTo(to zero, 2)");
    }

    [Fact]
    public void AStoredNumber_KeepsTheSignOfZeroAndIsWrittenIndependentlyOfTheCulture()
    {
        var symbol = new NumberSymbol();
        var previousCulture = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-AT");

            Apply(symbol, 0.5).Build().ToInfixString().ShouldBe("number(0.5)");
            Apply(symbol, 0.0).Build().ShouldNotBe(Apply(symbol, -0.0).Build());
            Apply(symbol, double.NaN).Build().ShouldBe(Apply(symbol, double.NaN).Build());
        }
        finally
        {
            CultureInfo.CurrentCulture = previousCulture;
        }
    }

    [Theory]
    [InlineData("string")]
    [InlineData("double")]
    [InlineData("(int, string)")]
    [InlineData("int[]", "CS0311")]
    [InlineData("System.Collections.Generic.List<int>", "CS0311")]
    [InlineData("System.DayOfWeek", "CS0315")]
    public void AStoredValue_MustImplementIEquatable(string type, params string[] expectedErrors)
    {
        var token = TestContext.Current.CancellationToken;
        var source = $"class Probe {{ HEAL.HeuristicLib.SymbolicRegression.Symbol<{type}> symbol; }}";
        var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
            .Append(typeof(Symbol).Assembly.Location)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Select(path => MetadataReference.CreateFromFile(path));
        var options = new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary);
        var syntax = CSharpSyntaxTree.ParseText(source, cancellationToken: token);
        var compilation = CSharpCompilation.Create("Probe", [syntax], references, options);

        var errors = compilation.GetDiagnostics(token).Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error);

        errors.Select(error => error.Id).ShouldBe(expectedErrors);
    }

    private readonly record struct Rounding(MidpointRounding Mode)
    {
        public override string ToString() => Mode == MidpointRounding.ToZero ? "to zero" : "other";
    }

    private sealed record RoundingSymbol() : Symbol<Rounding>("roundTo", 1)
    {
        protected override Rounding CreateValue(IRandomNumberGenerator random) => default;

        protected override void Emit(ExpressionNode<Rounding> node, IExpressionEmitter emitter) => emitter.EmitChild(0);
    }

    private sealed record NumberSymbol() : Symbol<double>("number", 0)
    {
        protected override double CreateValue(IRandomNumberGenerator random) => 0.0;

        protected override void Emit(ExpressionNode<double> node, IExpressionEmitter emitter) => emitter.EmitConstant(node.Value);
    }

    private sealed record ShiftSymbol(int Limit) : Symbol<int>("shift", 1)
    {
        public override bool SupportsLocalPerturbation => true;

        protected override bool AllowsValue(int value) => value <= Limit;

        protected override int CreateValue(IRandomNumberGenerator random) => 1;

        protected override bool TryPerturbValue(int value, IRandomNumberGenerator random, out int perturbed)
        {
            perturbed = value + 1;
            return true;
        }

        protected override void Emit(ExpressionNode<int> node, IExpressionEmitter emitter)
        {
            emitter.EmitChild(0);
            emitter.EmitConstant(node.Value);
            emitter.EmitOperation(Operation.Add);
        }
    }
}
