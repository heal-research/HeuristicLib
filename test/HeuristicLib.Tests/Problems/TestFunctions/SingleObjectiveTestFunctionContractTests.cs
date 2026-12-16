using System.Diagnostics.CodeAnalysis;
using CsCheck;
using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Numerics;
using HEAL.HeuristicLib.Objectives;
using HEAL.HeuristicLib.Problems.TestFunctions;
using HEAL.HeuristicLib.Tests.TestSupport;

namespace HEAL.HeuristicLib.Tests.Problems.TestFunctions;

[SuppressMessage("Usage", "xUnit1015", Justification = "Concrete fixtures supply Names for inherited MemberData.")]
public abstract class SingleObjectiveTestFunctionContractTests<TFunction> where TFunction : ITestFunction
{
    protected sealed record FunctionCase(TFunction Function, RealVector Optimum, double OptimumValue,
        Func<RealVector, double>? MetamorphicValue = null);
    protected abstract IReadOnlyDictionary<string, FunctionCase> Implementations { get; }
    protected virtual IReadOnlyDictionary<(string Fact, string Implementation), string> FactExemptions => new Dictionary<(string, string), string>();

    // Finite members of the advertised closed domain only; NaN/infinities are outside that domain.
    protected static Gen<RealVector> Points(ITestFunction function, bool interior = false)
    {
        return Gen.Double[interior ? 0.01 : 0, interior ? 0.99 : 1].Array[function.Dimension]
            .Select(values => function.Min + RealVector.Create(values) * (function.Max - function.Min));
    }

    [Theory]
    [MemberData("Names")]
    public void KnownOptimum_HasIndependentValue(string name)
    {
        ExemptIfDeclared(nameof(KnownOptimum_HasIndependentValue), name);
        var example = Implementations[name];
        example.Function.Evaluate(example.Optimum).ShouldBe(example.OptimumValue, 1e-10);
    }

    [Theory]
    [MemberData("Names")]
    public void AnalyticalGradient_MatchesCentralDifferences(string name)
    {
        ExemptIfDeclared(nameof(AnalyticalGradient_MatchesCentralDifferences), name);
        var function = Implementations[name].Function.ShouldBeAssignableTo<IGradientTestFunction>();
        Should.NotThrow(() => Points(function, interior: true)
            .Where(point => name != "Ackley" || point.Sum(value => value * value) > 1e-6)
            .Sample(point => TestFunctionAssertions.AssertGradientMatchesFiniteDifferences(function, point, tolerance: 1e-4, epsilon: 1e-6), iter: 50));
    }

    [Theory]
    [MemberData("Names")]
    public void DifferentiableOptimum_HasZeroGradient(string name)
    {
        ExemptIfDeclared(nameof(DifferentiableOptimum_HasZeroGradient), name);
        var example = Implementations[name];
        var function = example.Function.ShouldBeAssignableTo<IGradientTestFunction>();
        TestFunctionAssertions.AssertVectorApproximatelyEqual(RealVector.Create(Enumerable.Repeat(0.0, function.Dimension)),
            function.EvaluateGradient(example.Optimum), 1e-10);
    }

    [Theory]
    [MemberData("Names")]
    public void DomainMembersAndCorners_HaveFiniteValues(string name)
    {
        ExemptIfDeclared(nameof(DomainMembersAndCorners_HaveFiniteValues), name);
        var function = Implementations[name].Function;
        // Keep the sampled box nonempty: a collapsed/reversed advertised interval must not make F4 vacuous.
        (function.Min < function.Max).All().ShouldBeTrue();
        Should.NotThrow(() => Points(function).Sample(point => double.IsFinite(function.Evaluate(point)).ShouldBeTrue(), iter: 50));
        // Every corner, including mixed minima/maxima; dimensions here are 3.
        var domain = new BoundedRealVectorSearchSpace(function.Dimension, function.Min, function.Max);
        for (var mask = 0; mask < 1 << function.Dimension; mask++)
        {
            var point = RealVector.Create(Enumerable.Range(0, function.Dimension).Select(i => (mask & 1 << i) == 0 ? domain.GetMinimum(i) : domain.GetMaximum(i)));
            double.IsFinite(function.Evaluate(point)).ShouldBeTrue();
        }
    }

    [Theory]
    [MemberData("Names")]
    public void DeclaredSymmetry_PreservesValueUnderNegation(string name)
    {
        ExemptIfDeclared(nameof(DeclaredSymmetry_PreservesValueUnderNegation), name);
        var function = Implementations[name].Function;
        Should.NotThrow(() => Points(function).Sample(point => function.Evaluate(point)
            .ShouldBe(function.Evaluate(RealVector.Create(point.Select(value => -value))), 1e-10), iter: 50));
    }

    [Theory]
    [MemberData("Names")]
    public void MetaFunction_ObeysMetamorphicRelation(string name)
    {
        ExemptIfDeclared(nameof(MetaFunction_ObeysMetamorphicRelation), name);
        var example = Implementations[name];
        var expected = example.MetamorphicValue.ShouldNotBeNull();
        Should.NotThrow(() => Points(example.Function).Sample(point => example.Function.Evaluate(point).ShouldBe(expected(point), 1e-9), iter: 50));
    }

    private void ExemptIfDeclared(string fact, string name)
    {
        if (FactExemptions.TryGetValue((fact, name), out var reason))
            Assert.Skip(reason);
    }
}

public sealed class StandardFunctionContractTests : SingleObjectiveTestFunctionContractTests<IGradientTestFunction>
{
    public static TheoryData<string> Names => new() { "Sphere", "Rastrigin", "Griewank", "Ackley", "Rosenbrock" };
    // Closed-form minima: sum of squares (Sphere), cosine terms at zero (Rastrigin/Griewank),
    // -20-e+20+e (Ackley), and (1-x)^2 + 100(y-x^2)^2 at all ones (Rosenbrock).
    protected override IReadOnlyDictionary<string, FunctionCase> Implementations => new Dictionary<string, FunctionCase>
    {
        ["Sphere"] = new(new SphereFunction(3), [0, 0, 0], 0),
        ["Rastrigin"] = new(new RastriginFunction(3), [0, 0, 0], 0),
        ["Griewank"] = new(new GriewankFunction(3), [0, 0, 0], 0),
        ["Ackley"] = new(new AckleyFunction(3), [0, 0, 0], 0),
        ["Rosenbrock"] = new(new RosenbrockFunction(3), [1, 1, 1], 0)
    };

    // Sphere and Rosenbrock from De Jong (1975), An Analysis of the Behavior of a Class of Genetic Adaptive Systems,
    // PhD thesis, University of Michigan; Rastrigin from Mühlenbein, Schomisch and Born (1991), The Parallel Genetic
    // Algorithm as Function Optimizer, Parallel Computing 17; Griewank from Griewank (1981), Generalized Descent for
    // Global Optimization, Journal of Optimization Theory and Applications 34; Ackley from Bäck (1996), Evolutionary
    // Algorithms in Theory and Practice, Oxford University Press.
    [Theory]
    [InlineData("Sphere", -5.12, 5.12)]
    [InlineData("Rastrigin", -5.12, 5.12)]
    [InlineData("Griewank", -600.0, 600.0)]
    [InlineData("Ackley", -32.768, 32.768)]
    [InlineData("Rosenbrock", -2.048, 2.048)]
    public void AdvertisedDomainAndDirection_MatchTheLiterature(string name, double min, double max)
    {
        var function = Implementations[name].Function;

        function.Min.ShouldBe([min]);
        function.Max.ShouldBe([max]);
        function.Objective.ShouldBe(ObjectiveDirection.Minimize);
    }

    protected override IReadOnlyDictionary<(string Fact, string Implementation), string> FactExemptions
    {
        get
        {
            // Not applicable: Ackley's radial norm is not differentiable at zero; Rosenbrock is not even.
            var exemptions = new Dictionary<(string, string), string>
            {
                [(nameof(DifferentiableOptimum_HasZeroGradient), "Ackley")] = "Not applicable: Ackley is not differentiable at its origin.",
                [(nameof(DeclaredSymmetry_PreservesValueUnderNegation), "Rosenbrock")] = "Not applicable: Rosenbrock is not symmetric under negation."
            };
            // Not applicable: these are base functions, without a meta-function relation.
            foreach (var name in new[] { "Sphere", "Rastrigin", "Griewank", "Ackley", "Rosenbrock" })
                exemptions[(nameof(MetaFunction_ObeysMetamorphicRelation), name)] = "Not applicable: this is a base function.";
            return exemptions;
        }
    }
}

public sealed class MetaFunctionContractTests : SingleObjectiveTestFunctionContractTests<ITestFunction>
{
    public static TheoryData<string> Names => new()
    {
        "Shifted.Sphere", "Shifted.Rastrigin", "ShiftedGradient.Sphere", "ShiftedGradient.Rastrigin",
        "Scaled.Sphere", "Scaled.Rastrigin", "ScaledGradient.Sphere", "ScaledGradient.Rastrigin",
        "Rotated.Sphere", "Rotated.Rastrigin", "RotatedGradient.Sphere", "RotatedGradient.Rastrigin"
    };

    protected override IReadOnlyDictionary<string, FunctionCase> Implementations
    {
        get
        {
            var examples = new Dictionary<string, FunctionCase>();
            foreach (var (name, inner) in new (string, IGradientTestFunction)[] { ("Sphere", new SphereFunction(3)), ("Rastrigin", new RastriginFunction(3)) })
            {
                // Base minima are zero at zero. x+s=0 gives the shifted minimum -s; nonsingular
                // scaling and orthogonal rotation retain zero. R is deliberately not symmetric.
                RealVector shift = [1, -2, 0.5];
                RealVector optimum = [-1, 2, -0.5];
                var rotation = new RealMatrix(new double[,] { { 0.8, -0.6, 0 }, { 0.6, 0.8, 0 }, { 0, 0, 1 } });
                examples[$"Shifted.{name}"] = new(new ShiftedTestFunction(shift, inner), optimum, 0, x => inner.Evaluate(x + shift));
                examples[$"ShiftedGradient.{name}"] = new(new ShiftedGradientTestFunction(shift, inner), optimum, 0, x => inner.Evaluate(x + shift));
                examples[$"Scaled.{name}"] = new(new ScaledTestFunction([2, 3, 0.5], 5, inner), [0, 0, 0], 0, x => 5 * inner.Evaluate(x * RealVector.Create(2, 3, 0.5)));
                examples[$"ScaledGradient.{name}"] = new(new ScaledGradientTestFunction([2, 3, 0.5], 5, inner), [0, 0, 0], 0, x => 5 * inner.Evaluate(x * RealVector.Create(2, 3, 0.5)));
                // Identity rotation/unit scaling are asserted separately below; these rows exercise nonidentity instances.
                examples[$"Rotated.{name}"] = new(new RotatedTestFunction(rotation, inner), [0, 0, 0], 0,
                    x => inner.Evaluate(RealVector.Create(0.8 * x[0] - 0.6 * x[1], 0.6 * x[0] + 0.8 * x[1], x[2])));
                examples[$"RotatedGradient.{name}"] = new(new RotatedGradientTestFunction(rotation, inner), [0, 0, 0], 0,
                    x => inner.Evaluate(RealVector.Create(0.8 * x[0] - 0.6 * x[1], 0.6 * x[0] + 0.8 * x[1], x[2])));
            }
            return examples;
        }
    }

    protected override IReadOnlyDictionary<(string Fact, string Implementation), string> FactExemptions
    {
        get
        {
            var exemptions = new Dictionary<(string, string), string>();
            foreach (var name in new[] { "Shifted.Sphere", "Shifted.Rastrigin", "Scaled.Sphere", "Scaled.Rastrigin", "Rotated.Sphere", "Rotated.Rastrigin" })
            {
                // Not applicable: nongradient wrappers deliberately do not implement IGradientTestFunction.
                exemptions[(nameof(AnalyticalGradient_MatchesCentralDifferences), name)] = "Not applicable: this wrapper exposes no gradient.";
                exemptions[(nameof(DifferentiableOptimum_HasZeroGradient), name)] = "Not applicable: this wrapper exposes no gradient.";
            }
            // Not applicable: nonzero translations destroy symmetry about the origin.
            foreach (var name in new[] { "Shifted.Sphere", "Shifted.Rastrigin", "ShiftedGradient.Sphere", "ShiftedGradient.Rastrigin" })
                exemptions[(nameof(DeclaredSymmetry_PreservesValueUnderNegation), name)] = "Not applicable: the translated function is not symmetric about zero.";
            return exemptions;
        }
    }

    [Theory]
    [InlineData("Sphere")]
    [InlineData("Rastrigin")]
    public void IdentityRotationAndUnitScaling_ReduceToBase(string name)
    {
        IGradientTestFunction inner = name == "Sphere" ? new SphereFunction(3) : new RastriginFunction(3);
        var identity = RealMatrix.Identity(3);
        ITestFunction[] functions = [new ScaledTestFunction([1, 1, 1], 1, inner), new ScaledGradientTestFunction([1, 1, 1], 1, inner),
            new RotatedTestFunction(identity, inner), new RotatedGradientTestFunction(identity, inner)];
        Should.NotThrow(() => Points(inner).Sample(point =>
        {
            foreach (var function in functions)
            {
                function.Evaluate(point).ShouldBe(inner.Evaluate(point), 1e-10);
                if (function is IGradientTestFunction gradient)
                    TestFunctionAssertions.AssertVectorApproximatelyEqual(inner.EvaluateGradient(point), gradient.EvaluateGradient(point), 1e-10);
            }
        }, iter: 50));
    }
}
