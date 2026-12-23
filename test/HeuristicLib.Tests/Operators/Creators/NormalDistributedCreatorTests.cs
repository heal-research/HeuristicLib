using HEAL.HeuristicLib.Encodings.IntegerVectors;
using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Tests.TestSupport.Random;
using IntegerNormalCreator = HEAL.HeuristicLib.Encodings.IntegerVectors.NormalDistributedCreator;
using RealNormalCreator = HEAL.HeuristicLib.Encodings.RealVectors.NormalDistributedCreator;

namespace HEAL.HeuristicLib.Tests.Operators.Creators;

public sealed class NormalDistributedCreatorTests
{
    [Fact]
    public void CreateCandidate_AppliesTheDeviationForEachCoordinate()
    {
        // The scripted normal draw is positive and about 1.665 standard deviations from the mean.
        const double standardNormalSample = 1.6651092223153954;
        var means = new RealVector(5.0);
        var sigmas = new RealVector(-2.0, 0.0, 2.0, double.NaN, double.NegativeInfinity, double.PositiveInfinity);
        var realSpace = new BoundedRealVectorSearchSpace(6, 0.0, 10.0);
        var integerSpace = new IntegerVectorSearchSpace(6, 0, 10);

        var real = new RealNormalCreator(means, sigmas).CreateCandidate(CreateRandom(6), realSpace);
        var integer = new IntegerNormalCreator(means, sigmas).CreateCandidate(CreateRandom(6), integerSpace);

        real.Count.ShouldBe(6);
        real[0].ShouldBe(5.0 - 2.0 * standardNormalSample, tolerance: 1e-12);
        real[1].ShouldBe(5.0);
        real[2].ShouldBe(5.0 + 2.0 * standardNormalSample, tolerance: 1e-12);
        double.IsNaN(real[3]).ShouldBeTrue();
        real[4].ShouldBe(0.0);
        real[5].ShouldBe(10.0);
        integer.ShouldBe([2, 5, 8, 0, 0, 10]);
    }

    [Fact]
    public void Create_BroadcastsAScalarDeviationAndUsesTheCorrespondingMean()
    {
        // Zero deviation isolates the means. Integer midpoints round to the even integer.
        var means = new RealVector(-5.5, -2.5, 2.5, 12.5);
        var sigmas = new RealVector(0.0);

        var real = RealNormalCreator.Create(CreateRandom(4), 4, means, sigmas, minimum: -4.0, maximum: 10.0);
        var integer = IntegerNormalCreator.Create(CreateRandom(4), 4, means, sigmas, minimum: -4, maximum: 10);

        real.ShouldBe([-4.0, -2.5, 2.5, 10.0]);
        integer.ShouldBe([-4, -2, 2, 10]);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void CreateCandidate_RejectsAnIncompatibleParameterLengthBeforeSampling(bool incompatibleMeans)
    {
        var scalar = new RealVector(1.0);
        var wrongLength = new RealVector(1.0, 2.0);
        var means = incompatibleMeans ? wrongLength : scalar;
        var sigmas = incompatibleMeans ? scalar : wrongLength;
        var random = new SequenceRandomNumberGenerator();

        Should.Throw<ArgumentException>(() => new RealNormalCreator(means, sigmas)
            .CreateCandidate(random, new BoundedRealVectorSearchSpace(3, 0.0, 10.0)));
        Should.Throw<ArgumentException>(() => new IntegerNormalCreator(means, sigmas)
            .CreateCandidate(random, new IntegerVectorSearchSpace(3, 0, 10)));
    }

    [Fact]
    public void CreateCandidate_ProducesAnEmptyVectorWithoutSamplingAtLengthZero()
    {
        var means = new RealVector(5.0);
        var sigmas = new RealVector(2.0);
        var random = new SequenceRandomNumberGenerator();

        new RealNormalCreator(means, sigmas)
            .CreateCandidate(random, new BoundedRealVectorSearchSpace(0, 0.0, 10.0)).ShouldBeEmpty();
        new IntegerNormalCreator(means, sigmas)
            .CreateCandidate(random, new IntegerVectorSearchSpace(0, 0, 10)).ShouldBeEmpty();
    }

    private static SequenceRandomNumberGenerator CreateRandom(int length)
    {
        return new(Enumerable.Range(0, length).SelectMany(_ => new[] { 0.75, 0.5 }).ToArray());
    }
}
