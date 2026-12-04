using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Tests.TestSupport.Random;

namespace HEAL.HeuristicLib.Tests.Operators.Mutators;

public class PolynomialMutatorTests
{
    [Fact]
    public void Configuration_IsPubliclyInspectable()
    {
        var mutator = new PolynomialMutator { Eta = 30, Positions = 2 };

        mutator.Eta.ShouldBe(30);
        mutator.Positions.ShouldBe(2);
        new PolynomialMutator().Positions.ShouldBeNull();
    }

    [Fact]
    public void Mutate_KeepsASubnormalValueForAZeroDisplacementOverAnOverflowingWidth()
    {
        // A sample of 0.5 yields a displacement of exactly zero.
        PolynomialMutator.Mutate([double.Epsilon], new SequenceRandomNumberGenerator(0.5), [-double.MaxValue], [double.MaxValue], 20, 1.0)
            .ShouldBe(new RealVector(double.Epsilon));
    }

    [Fact]
    public void Mutate_WorksInHalfUnitsWhenTheWidthOfFiniteBoundsOverflows()
    {
        // At the lower bound with Eta = 0, a sample of 0.95 moves 0.9 of the width 2 * double.MaxValue up: to 0.8 * MaxValue.
        var result = PolynomialMutator.Mutate([-double.MaxValue], new SequenceRandomNumberGenerator(0.95), [-double.MaxValue], [double.MaxValue], 0, 1.0)[0];

        (result / (0.8 * double.MaxValue)).ShouldBe(1.0, 1e-12);
    }

    [Fact]
    public void Mutate_FixedVariable_DoesNotMutate()
    {
        var parent = RealVector.Create(1.0);
        var bounds = RealVector.Create(1.0);

        var result = PolynomialMutator.Mutate(
            parent,
            RandomNumberGenerator.Create(42),
            bounds,
            bounds,
            20,
            1.0);

        result.ShouldBe(parent);
    }

    [Fact]
    public void Mutate_DefaultSelectsEachPositionWithItsDefaultProbability()
    {
        // Two positions select each with probability min(0.5, 1 / 2). The first draw skips position 0, the second
        // selects position 1 and the third is its polynomial sample, which moves it to the lower bound.
        var parent = RealVector.Create(0.5, 0.5);
        var random = new SequenceRandomNumberGenerator(0.9, 0.1, 0.0);

        var result = PolynomialMutator.Mutate(parent, random, minimum: 0, maximum: 1, eta: 20);

        result.ShouldBe(RealVector.Create(0.5, 0));
    }

    [Fact]
    public void Mutate_CountChangesExactlyThatManyPositions()
    {
        var parent = RealVector.Create(0.5, 0.5);
        var random = new SequenceRandomNumberGenerator(0.0, 0.0);

        var result = PolynomialMutator.Mutate(parent, random, minimum: 0, maximum: 1, eta: 20, positions: 1);

        result.ShouldBe(RealVector.Create(0, 0.5));
    }

    [Fact]
    public void Mutate_NoPositionsReturnsTheParentWithoutRandomness()
    {
        var parent = RealVector.Create(0.5, 0.5);

        PolynomialMutator.Mutate(parent, new SequenceRandomNumberGenerator(), minimum: 0, maximum: 1, eta: 20, positions: 0)
            .ShouldBe(parent);
        PolynomialMutator.Mutate(parent, new SequenceRandomNumberGenerator(), minimum: 0, maximum: 1, eta: 20, positions: 0.0)
            .ShouldBe(parent);
    }

    [Fact]
    public void Mutate_ChangesNothingForNegativePositionsWithoutRandomness()
    {
        var parent = RealVector.Create(0.5);

        PolynomialMutator.Mutate(parent, new SequenceRandomNumberGenerator(), minimum: 0, maximum: 1, eta: 20, positions: -1).ShouldBe(parent);
        PolynomialMutator.Mutate(parent, new SequenceRandomNumberGenerator(), minimum: 0, maximum: 1, eta: 20, positions: -0.5).ShouldBe(parent);
    }
}
