using HEAL.HeuristicLib.Algorithms;
using HEAL.HeuristicLib.Encodings.Composite;
using HEAL.HeuristicLib.Encodings.Permutations;
using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.SearchSpaces;
using Mixed = HEAL.HeuristicLib.Encodings.Composite.CompositeCandidate<HEAL.HeuristicLib.Encodings.Permutations.Permutation, HEAL.HeuristicLib.Encodings.RealVectors.RealVector>;
using MixedSpace = HEAL.HeuristicLib.Encodings.Composite.CompositeSearchSpace<HEAL.HeuristicLib.Encodings.Permutations.Permutation, HEAL.HeuristicLib.Encodings.Permutations.PermutationSearchSpace, HEAL.HeuristicLib.Encodings.RealVectors.RealVector, HEAL.HeuristicLib.Encodings.RealVectors.BoundedRealVectorSearchSpace>;

namespace HEAL.HeuristicLib.Tests.ApiUsageSpecs.Genotypes.RepresentationDesigns;

// S12: the components of every design obey the lens laws, and components of one candidate are independent unless one
// covers the other.
public sealed class ComponentLawSpecs
{
    private static readonly Mixed Candidate = new([0, 1, 2], [0.5, -0.5]);
    private static readonly Permutation OtherOrder = [2, 1, 0];
    private static readonly Permutation ThirdOrder = [1, 0, 2];
    private static readonly RealVector OtherPoint = [1.0, 1.0];

    [Fact]
    public void PairComponents_AreLawfulAndIndependent()
    {
        ShouldBeLawful(MixedSpace.Part1, Candidate, OtherOrder, ThirdOrder);
        ShouldBeLawful(MixedSpace.Part2, Candidate, OtherPoint, [2.0, 2.0]);
        ShouldBeIndependent(MixedSpace.Part1, MixedSpace.Part2, Candidate, OtherOrder, OtherPoint);
    }

    [Fact]
    public void NestedComponents_AreLawful()
    {
        var stepSizes = StepSizeSelfAdaptation.For(MixedSpace.Part2);
        var selfAdaptive = new SelfAdaptiveCandidate<Mixed, RealVector>(Candidate, [1.0, 1.0]);

        ShouldBeLawful(stepSizes.ObjectParameters.Then(MixedSpace.Part1), selfAdaptive, OtherOrder, ThirdOrder);
        ShouldBeIndependent(stepSizes.ObjectParameters.Then(MixedSpace.Part1), stepSizes.StepSizes, selfAdaptive, OtherOrder, [3.0, 3.0]);
    }

    // A virtual component is lawful and independent of the rest, but it overlaps the components it spans.
    [Fact]
    public void SelfAdaptivePart_IsLawfulAndOverlapsOnlyWhatItSpans()
    {
        var stepSizes = StepSizeSelfAdaptation.For(MixedSpace.Part2);
        var selfAdaptive = new SelfAdaptiveCandidate<Mixed, RealVector>(Candidate, [1.0, 1.0]);
        var value = new SelfAdaptiveCandidate<RealVector, RealVector>(OtherPoint, [0.1, 0.1]);

        ShouldBeLawful(stepSizes.Adapted, selfAdaptive, value, new SelfAdaptiveCandidate<RealVector, RealVector>([2.0, 2.0], [0.2, 0.2]));
        ShouldBeIndependent(stepSizes.Adapted, stepSizes.ObjectParameters.Then(MixedSpace.Part1), selfAdaptive, value, OtherOrder);
        stepSizes.StepSizes.Get(stepSizes.Adapted.With(selfAdaptive, value)).ShouldNotBe(stepSizes.StepSizes.Get(selfAdaptive));
    }

    [Fact]
    public void SelfAdaptiveComponents_AreLawfulAndIndependent()
    {
        var stepSizes = StepSizeSelfAdaptation.ForVectors(stepSizePerPosition: false);
        var candidate = new SelfAdaptiveCandidate<RealVector, RealVector>([0.5, -0.5], [1.0]);

        ShouldBeLawful(stepSizes.ObjectParameters, candidate, OtherPoint, [2.0, 2.0]);
        ShouldBeLawful(stepSizes.StepSizes, candidate, [0.1], [0.2]);
        ShouldBeIndependent(stepSizes.ObjectParameters, stepSizes.StepSizes, candidate, OtherPoint, [0.1]);
    }

    private static void ShouldBeLawful<TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace>(
        ICandidateComponent<TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace> component, TCompositeCandidate composite, TComponent value, TComponent otherValue)
        where TCompositeSearchSpace : class, ISearchSpace<TCompositeCandidate>
        where TComponentSearchSpace : class, ISearchSpace<TComponent>
    {
        component.With(composite, component.Get(composite)).ShouldBe(composite, "GetSet");
        component.Get(component.With(composite, value)).ShouldBe(value, "SetGet");
        component.With(component.With(composite, value), otherValue).ShouldBe(component.With(composite, otherValue), "SetSet");
    }

    private static void ShouldBeIndependent<TCompositeCandidate, TCompositeSearchSpace, TFirst, TFirstSearchSpace, TSecond, TSecondSearchSpace>(
        ICandidateComponent<TCompositeCandidate, TCompositeSearchSpace, TFirst, TFirstSearchSpace> first, ICandidateComponent<TCompositeCandidate, TCompositeSearchSpace, TSecond, TSecondSearchSpace> second,
        TCompositeCandidate composite, TFirst firstValue, TSecond secondValue)
        where TCompositeSearchSpace : class, ISearchSpace<TCompositeCandidate>
        where TFirstSearchSpace : class, ISearchSpace<TFirst>
        where TSecondSearchSpace : class, ISearchSpace<TSecond>
    {
        first.Get(second.With(composite, secondValue)).ShouldBe(first.Get(composite), "writing the second leaves the first");
        second.Get(first.With(composite, firstValue)).ShouldBe(second.Get(composite), "writing the first leaves the second");
        first.With(second.With(composite, secondValue), firstValue).ShouldBe(second.With(first.With(composite, firstValue), secondValue), "writes commute");
    }
}
