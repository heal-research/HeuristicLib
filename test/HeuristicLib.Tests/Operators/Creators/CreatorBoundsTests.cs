using HEAL.HeuristicLib.Encodings.IntegerVectors;
using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Tests.TestSupport.Random;
using IntegerNormalCreator = HEAL.HeuristicLib.Encodings.IntegerVectors.NormalDistributedCreator;
using IntegerUniformCreator = HEAL.HeuristicLib.Encodings.IntegerVectors.UniformDistributedCreator;
using RealNormalCreator = HEAL.HeuristicLib.Encodings.RealVectors.NormalDistributedCreator;

namespace HEAL.HeuristicLib.Tests.Operators.Creators;

// The static methods that take bounds directly follow the rule of the search space constructors.
public sealed class CreatorBoundsTests
{
    [Fact]
    public void IntegerCreators_RejectReversedBoundsBeforeSampling()
    {
        var random = new SequenceRandomNumberGenerator();

        Should.Throw<ArgumentException>(() => IntegerUniformCreator.Create(random, 2, [0, 5], [9, 4])).ParamName.ShouldBe("minimum");
        Should.Throw<ArgumentException>(() => IntegerUniformCreator.Create(random, 2, 5, 4)).ParamName.ShouldBe("minimum");
        Should.Throw<ArgumentException>(() => IntegerNormalCreator.Create(random, 2, [0.0], [1.0], [0, 5], [9, 4])).ParamName.ShouldBe("minimum");
    }

    [Fact]
    public void IntegerCreators_AcceptEqualBounds()
    {
        IntegerUniformCreator.Create(new SequenceRandomNumberGenerator(0.5), 1, 5, 5).ShouldBe([5]);
        IntegerNormalCreator.Create(new SequenceRandomNumberGenerator(0.75, 0.5), 1, [0.0], [1.0], [5], [5]).ShouldBe([5]);
    }

    // bounds: rejected when a minimum exceeds its maximum or a bound is NaN; infinite bounds leave that side open
    [Theory]
    [InlineData(5.0, 4.0, "minimum")]
    [InlineData(double.NaN, 4.0, "minimum")]
    [InlineData(5.0, double.NaN, "maximum")]
    public void RealNormalCreator_RejectsInvalidBoundsBeforeSampling(double minimum, double maximum, string invalidBound)
    {
        var random = new SequenceRandomNumberGenerator();

        Should.Throw<ArgumentException>(() => RealNormalCreator.Create(random, 1, [0.0], [1.0], [minimum], [maximum]))
            .ParamName.ShouldBe(invalidBound);
    }

    [Fact]
    public void RealNormalCreator_AcceptsInfiniteBounds()
    {
        RealNormalCreator.Create(new SequenceRandomNumberGenerator(0.75, 0.5), 1, [100.0], [0.0], [double.NegativeInfinity], [double.PositiveInfinity])
            .ShouldBe([100.0]);
    }
}
