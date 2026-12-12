using System.Diagnostics.CodeAnalysis;
using CsCheck;
using HEAL.HeuristicLib.Encodings.BoolVectors;
using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Objectives;
using HEAL.HeuristicLib.Problems.TestFunctions;
using HEAL.HeuristicLib.Tests.TestSupport;
using HEAL.HeuristicLib.Tests.TestSupport.Mocks;

namespace HEAL.HeuristicLib.Tests.Problems.TestFunctions.ZDT;

[SuppressMessage("Usage", "xUnit1015", Justification = "Concrete fixtures supply Names for inherited MemberData.")]
public abstract class ZdtContractTests<TZdt>
{
    protected abstract IReadOnlyDictionary<string, TZdt> Implementations { get; }
    protected abstract double FrontValue(string name, double f1);
    protected abstract void CheckParetoSet(TZdt function, Action<IReadOnlyList<double>> check);
    protected abstract void CheckDomainMembersAndCorners(TZdt function, Action<IReadOnlyList<double>> check);

    [Theory]
    [MemberData("Names")]
    public void ParetoSet_ObeysIndependentFront(string name)
    {
        CheckParetoSet(Implementations[name], values =>
        {
            values.Count.ShouldBe(2);
            values[1].ShouldBe(FrontValue(name, values[0]), 1e-10);
        });
    }

    [Theory]
    [MemberData("Names")]
    public void DomainMembersAndCorners_HaveFiniteObjectives(string name)
    {
        CheckDomainMembersAndCorners(Implementations[name], values =>
        {
            values.Count.ShouldBe(2);
            values.All(double.IsFinite).ShouldBeTrue();
        });
    }
}

public sealed class RealZdtContractTests : ZdtContractTests<Zdt>
{
    private static readonly Dictionary<string, Func<int, Zdt>> Factories = new()
    {
        ["ZDT1"] = dimension => new Zdt1(dimension),
        ["ZDT2"] = dimension => new Zdt2(dimension),
        ["ZDT3"] = dimension => new Zdt3(dimension),
        ["ZDT4"] = dimension => new Zdt4(dimension),
        ["ZDT6"] = dimension => new Zdt6(dimension),
    };

    public static TheoryData<string> Names => new(Factories.Keys);

    protected override IReadOnlyDictionary<string, Zdt> Implementations =>
        Factories.ToDictionary(entry => entry.Key, entry => entry.Value(4));

    [Theory]
    [MemberData(nameof(Names))]
    public void BothGradients_MatchCentralDifferences(string name)
    {
        var function = Implementations[name];
        // Strict interior avoids sqrt(f1)'s endpoint and ZDT6's mean(x2..n)=0 singularity.
        Should.NotThrow(() => Points(function, 0.01, 0.99).Sample(point =>
            TestFunctionAssertions.AssertGradientMatchesFiniteDifferences(function, point, tolerance: 1e-4, epsilon: 1e-6), iter: 50));
    }

    // Front x1 is in [0,1]. Other coordinates are zero (g=1).
    protected override void CheckParetoSet(Zdt function, Action<IReadOnlyList<double>> check)
    {
        void CheckAt(double x1)
        {
            var point = new double[function.Dimension];
            point[0] = x1;
            check(function.Evaluate(RealVector.Create(point)));
        }

        CheckAt(0);
        CheckAt(1);
        Should.NotThrow(() => Gen.Double[0, 1].Sample(CheckAt, iter: 50));
    }

    protected override void CheckDomainMembersAndCorners(Zdt function, Action<IReadOnlyList<double>> check)
    {
        Should.NotThrow(() => Points(function, 0, 1).Sample(point => check(function.Evaluate(point)), iter: 50));
        var domain = new BoundedRealVectorSearchSpace(function.Dimension, function.Min, function.Max);
        for (var mask = 0; mask < 1 << function.Dimension; mask++)
            check(function.Evaluate(RealVector.Create(Enumerable.Range(0, function.Dimension)
                .Select(i => (mask & 1 << i) == 0 ? domain.GetMinimum(i) : domain.GetMaximum(i)))));
    }

    // Points of the advertised domain, with each variable between the given fractions of its range.
    private static Gen<RealVector> Points(Zdt function, double low, double high)
    {
        return Gen.Double[low, high].Array[function.Dimension]
            .Select(values => function.Min + RealVector.Create(values) * (function.Max - function.Min));
    }

    [Theory]
    [MemberData(nameof(Names))]
    public void Constructor_RequiresAtLeastTwoDimensions(string name)
    {
        var create = Factories[name];

        Should.Throw<ArgumentOutOfRangeException>(() => create(1));
        create(2).Dimension.ShouldBe(2);
    }

    // Definition 4 of Zitzler, Deb and Thiele (2000) bounds x1 to [0, 1] in every problem and x2..xn to the given range,
    // and minimizes both objectives.
    [Theory]
    [InlineData("ZDT1", 0.0, 1.0)]
    [InlineData("ZDT2", 0.0, 1.0)]
    [InlineData("ZDT3", 0.0, 1.0)]
    [InlineData("ZDT4", -5.0, 5.0)]
    [InlineData("ZDT6", 0.0, 1.0)]
    public void AdvertisedDomainAndDirections_MatchTheLiterature(string name, double tailMin, double tailMax)
    {
        var function = Implementations[name];
        BoundedRealVectorSearchSpace[] domains =
        [
            new(function.Dimension, function.Min, function.Max),
            function.AsProblem().SearchSpace,
            new MultiObjectiveTestFunctionProblem(function).SearchSpace
        ];

        foreach (var domain in domains)
        {
            Enumerable.Range(0, domain.Length).Select(domain.GetMinimum).ShouldBe([0.0, tailMin, tailMin, tailMin]);
            Enumerable.Range(0, domain.Length).Select(domain.GetMaximum).ShouldBe([1.0, tailMax, tailMax, tailMax]);
        }

        function.Objective.Directions.ShouldBe([ObjectiveDirection.Minimize, ObjectiveDirection.Minimize]);
    }

    // Objectives come from Definition 4 of Zitzler, Deb and Thiele (2000).
    // https://tik-old.ee.ethz.ch/file/d10a59998d53d21498f8159015e080eb/ZDT1999a.pdf
    [Theory]
    [InlineData("ZDT1", 0.0, 1.0)]
    [InlineData("ZDT2", 0.0, 1.0)]
    [InlineData("ZDT3", 0.0, 1.0)]
    [InlineData("ZDT4", 0.0, 1.0)]
    [InlineData("ZDT6", 1.0, 0.0)]
    public void Evaluate_AtTheOriginMatchesTheReferenceObjectives(string name, double first, double second)
    {
        var function = Factories[name](4);
        RealVector origin = [0.0, 0.0, 0.0, 0.0];

        var result = function.Evaluate(origin);

        result[0].ShouldBe(first, 1e-12);
        result[1].ShouldBe(second, 1e-12);
    }

    // At this point sin(10πx₁) = 1 for ZDT3, cos(4πxᵢ) = 1 for ZDT4's tail, and sin⁶(6πx₁) = 1 for ZDT6.
    [Theory]
    [InlineData("ZDT1", 0.25, 4.3273960600441426)]
    [InlineData("ZDT2", 0.25, 5.4886363636363636)]
    [InlineData("ZDT3", 0.25, 4.0773960600441426)]
    [InlineData("ZDT4", 0.25, 1.0885621722338524)]
    [InlineData("ZDT6", 0.6321205588285577, 8.5214322048453532)]
    public void Evaluate_AtAnOffFrontPointMatchesTheReferenceObjectives(string name, double first, double second)
    {
        var function = Factories[name](4);
        RealVector point = [0.25, 0.5, 0.5, 0.5];

        var result = function.Evaluate(point);

        result[0].ShouldBe(first, 1e-12);
        result[1].ShouldBe(second, 1e-12);
    }

    // The published Pareto-front definitions, independently of each implementation's G/H decomposition.
    protected override double FrontValue(string name, double f1)
    {
        return name switch
        {
            "ZDT1" or "ZDT4" => 1 - Math.Sqrt(f1),
            "ZDT2" or "ZDT6" => 1 - f1 * f1,
            "ZDT3" => 1 - Math.Sqrt(f1) - f1 * Math.Sin(10 * Math.PI * f1),
            _ => throw new ArgumentOutOfRangeException(nameof(name))
        };
    }
}

public sealed class BinaryZdtContractTests : ZdtContractTests<Zdt5>
{
    protected override IReadOnlyDictionary<string, Zdt5> Implementations { get; } =
        new Dictionary<string, Zdt5> { ["ZDT5"] = new(40) };

    public static TheoryData<string> Names => new() { "ZDT5" };

    // Rejected: the first 30-bit block alone, and one dimension either side of the valid 35.
    [Theory]
    [InlineData(30)]
    [InlineData(34)]
    [InlineData(36)]
    public void Constructor_RejectsDimensionsOutsideTheEncoding(int dimension)
    {
        Should.Throw<ArgumentOutOfRangeException>(() => new Zdt5(dimension));
    }

    // Both endpoints satisfy the block layout. Construction does not allocate a candidate.
    [Theory]
    [InlineData(35)]
    [InlineData(int.MaxValue - 2)]
    public void Constructor_AcceptsAlignedLengthsAtBothEnds(int dimension)
    {
        new Zdt5(dimension).SearchSpace.Length.ShouldBe(dimension);
    }

    // Definition 4 gives a leading 30-bit block followed by five-bit blocks.
    // The four points include both extremes and distinguish four set bits from a full tail block.
    [Theory]
    [InlineData(0, new[] { 0 }, 1.0, 2.0)]
    [InlineData(30, new[] { 5 }, 31.0, 1.0 / 31.0)]
    [InlineData(3, new[] { 5, 2 }, 4.0, 1.25)]
    [InlineData(1, new[] { 5, 4 }, 2.0, 3.5)]
    public void Evaluate_AtReferenceEncodingsMatchesTheReferenceObjectives(
        int headOnes, int[] tailOnes, double first, double second)
    {
        var point = CreatePoint(headOnes, tailOnes);
        var result = new Zdt5(point.Count).Evaluate(point, DummyRandomNumberGenerator.Instance, TestContext.Current.CancellationToken);

        result.Count.ShouldBe(2);
        result[0].ShouldBe(first, 1e-12);
        result[1].ShouldBe(second, 1e-12);
    }

    // Each of the two tail blocks contributes one when all five of its bits are set.
    protected override double FrontValue(string name, double f1) => 2.0 / f1;

    protected override void CheckParetoSet(Zdt5 function, Action<IReadOnlyList<double>> check)
    {
        for (var headOnes = 0; headOnes <= 30; headOnes++)
            check(function.Evaluate(CreatePoint(headOnes, 5, 5), DummyRandomNumberGenerator.Instance));
    }

    protected override void CheckDomainMembersAndCorners(Zdt5 function, Action<IReadOnlyList<double>> check)
    {
        Should.NotThrow(() => Gen.Bool.Array[40].Sample(
            bits => check(function.Evaluate(BoolVector.Create(bits), DummyRandomNumberGenerator.Instance)), iter: 50));
        // Check the eight combinations of entirely clear and entirely set encoding blocks.
        foreach (var head in new[] { 0, 30 })
            foreach (var firstTail in new[] { 0, 5 })
                foreach (var secondTail in new[] { 0, 5 })
                    check(function.Evaluate(CreatePoint(head, firstTail, secondTail), DummyRandomNumberGenerator.Instance));
    }

    private static BoolVector CreatePoint(int headOnes, params int[] tailOnes)
    {
        return BoolVector.Create(Enumerable.Range(0, 30).Select(i => i < headOnes)
            .Concat(tailOnes.SelectMany(ones => Enumerable.Range(0, 5).Select(i => i < ones))));
    }
}
