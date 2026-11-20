using System.Diagnostics.CodeAnalysis;
using CsCheck;
using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Problems.TestFunctions;
using HEAL.HeuristicLib.Tests.TestSupport;

namespace HEAL.HeuristicLib.Tests.Problems.TestFunctions.ZDT;

[SuppressMessage("Usage", "xUnit1015", Justification = "Concrete fixtures supply Names for inherited MemberData.")]
public abstract class ZdtContractTests<TZdt> where TZdt : Zdt
{
    protected abstract IReadOnlyDictionary<string, TZdt> Implementations { get; }
    protected abstract double FrontValue(string name, double f1);
    protected virtual IReadOnlyDictionary<(string Fact, string Implementation), string> FactExemptions => new Dictionary<(string, string), string>();

    // Front x1 is in [0,1]; explicit endpoints plus generated interior points. Other coordinates are zero (g=1).
    [Theory]
    [MemberData("Names")]
    public void ParetoSet_ObeysIndependentFront(string name)
    {
        ExemptIfDeclared(nameof(ParetoSet_ObeysIndependentFront), name);
        var function = Implementations[name];
        void AssertFront(double x1)
        {
            var point = new double[function.Dimension];
            point[0] = x1;
            var value = function.Evaluate(RealVector.Create(point));
            value.Count.ShouldBe(2);
            value[1].ShouldBe(FrontValue(name, value[0]), 1e-10);
        }
        AssertFront(0);
        AssertFront(1);
        Should.NotThrow(() => Gen.Double[0, 1].Sample(AssertFront, iter: 50));
    }

    [Theory]
    [MemberData("Names")]
    public void BothGradients_MatchCentralDifferences(string name)
    {
        ExemptIfDeclared(nameof(BothGradients_MatchCentralDifferences), name);
        var function = Implementations[name];
        // Strict interior avoids sqrt(f1)'s endpoint and ZDT6's mean(x2..n)=0 singularity.
        Should.NotThrow(() => Gen.Double[0.01, 0.99].Array[function.Dimension].Sample(values =>
            TestFunctionAssertions.AssertGradientMatchesFiniteDifferences(function, RealVector.Create(values), tolerance: 1e-4, epsilon: 1e-6), iter: 50));
    }

    [Theory]
    [MemberData("Names")]
    public void DomainMembersAndCorners_HaveFiniteObjectives(string name)
    {
        ExemptIfDeclared(nameof(DomainMembersAndCorners_HaveFiniteObjectives), name);
        var function = Implementations[name];
        // Finite closed-domain members; NaN and infinities are outside [Min,Max].
        void AssertFinite(RealVector point)
        {
            var values = function.Evaluate(point);
            values.Count.ShouldBe(2);
            values.All(double.IsFinite).ShouldBeTrue();
        }
        Should.NotThrow(() => Gen.Double[function.Min, function.Max].Array[function.Dimension]
            .Sample(values => AssertFinite(RealVector.Create(values)), iter: 50));
        for (var mask = 0; mask < 1 << function.Dimension; mask++)
            AssertFinite(RealVector.Create(Enumerable.Range(0, function.Dimension).Select(i => (mask & 1 << i) == 0 ? function.Min : function.Max)));
    }

    private void ExemptIfDeclared(string fact, string name)
    {
        if (FactExemptions.TryGetValue((fact, name), out var reason))
            Assert.Skip(reason);
    }
}

public sealed class RealZdtContractTests : ZdtContractTests<Zdt>
{
    // ZDT5 is a BoolVector problem, not a Zdt subclass; ZDT6 is real-valued and does derive from Zdt.
    public static TheoryData<string> Names => new() { "ZDT1", "ZDT2", "ZDT3", "ZDT4", "ZDT6" };
    protected override IReadOnlyDictionary<string, Zdt> Implementations => new Dictionary<string, Zdt>
    {
        ["ZDT1"] = new Zdt1(4),
        ["ZDT2"] = new Zdt2(4),
        ["ZDT3"] = new Zdt3(4),
        ["ZDT4"] = new Zdt4(4),
        ["ZDT6"] = new Zdt6(4)
    };

    // The front definitions in trial spec Z1, independently of each implementation's G/H decomposition.
    protected override double FrontValue(string name, double f1) => name switch
    {
        "ZDT1" or "ZDT4" => 1 - Math.Sqrt(f1),
        "ZDT2" or "ZDT6" => 1 - f1 * f1,
        "ZDT3" => 1 - Math.Sqrt(f1) - f1 * Math.Sin(10 * Math.PI * f1),
        _ => throw new ArgumentOutOfRangeException(nameof(name))
    };
}
