using HEAL.HeuristicLib.Tests.TestSupport.Random;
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
        expression.EvaluateSingleRow(("x", 5.0)).ShouldBe(7.0);
        expression.ToInfixString().ShouldBe("shift(2, x)");
        expression.ShouldBe(Apply(Shift, 2, Variable("x")).Build());
        expression.ShouldNotBe(Apply(Shift, 3, Variable("x")).Build());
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
