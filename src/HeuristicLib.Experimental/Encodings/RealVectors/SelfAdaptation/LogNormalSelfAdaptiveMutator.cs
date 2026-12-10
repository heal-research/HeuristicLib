using HEAL.HeuristicLib.Algorithms;
using HEAL.HeuristicLib.Encodings.Composite;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Operators.Mutators;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.Random;
using HEAL.HeuristicLib.SearchSpaces;
using SelfAdaptiveVector = HEAL.HeuristicLib.Algorithms.SelfAdaptiveCandidate<HEAL.HeuristicLib.Encodings.RealVectors.RealVector, HEAL.HeuristicLib.Encodings.RealVectors.RealVector>;
using SelfAdaptiveVectorSpace = HEAL.HeuristicLib.Algorithms.SelfAdaptiveSearchSpace<HEAL.HeuristicLib.Encodings.RealVectors.RealVector, HEAL.HeuristicLib.Encodings.RealVectors.BoundedRealVectorSearchSpace, HEAL.HeuristicLib.Encodings.RealVectors.RealVector, HEAL.HeuristicLib.Encodings.RealVectors.BoundedRealVectorSearchSpace>;

namespace HEAL.HeuristicLib.Encodings.RealVectors;

/// <summary>
/// Mutates the step sizes log-normally and then adds normal noise with the mutated step sizes to every position of the
/// object parameters, clamping both to their search spaces.
/// </summary>
/// <remarks>
/// With one step size per position the step sizes are multiplied by <c>exp(τ₀·N(0,1) + τ·Nᵢ(0,1))</c> with
/// <c>τ₀ = 1/√(2n)</c> and <c>τ = 1/√(2√n)</c>; with one step size for all positions by <c>exp(τ₀·N(0,1))</c> with
/// <c>τ₀ = 1/√n</c> (Schwefel, 1981, Numerical Optimization of Computer Models, Wiley; Beyer and Schwefel, 2002,
/// Evolution Strategies: A Comprehensive Introduction, Natural Computing 1(1)). Place it on
/// <see cref="StepSizeSelfAdaptation{TCandidate, TSearchSpace}.Adapted"/> to adapt one component of a composite.
/// </remarks>
public sealed record LogNormalSelfAdaptiveMutator : Mutator<SelfAdaptiveVector, SelfAdaptiveVectorSpace>, IOperatorContract<SelfAdaptiveVector>
{
    /// <summary>Both the object parameters and the step sizes keep their length and are clamped to their bounds.</summary>
    public bool? Ensures(ICandidateInvariant<SelfAdaptiveVector> invariant)
    {
        return invariant is ComponentInvariant<SelfAdaptiveVector, SelfAdaptiveVectorSpace, RealVector, BoundedRealVectorSearchSpace> { Invariant: RealVectorLength or RealVectorBounds } ? true : null;
    }

    protected override void Validate(ValidationContext context)
    {
        base.Validate(context);
        if (context.SearchSpace is SelfAdaptiveVectorSpace searchSpace)
        {
            var length = searchSpace.ObjectParameterSpace.Length;
            var stepSizeCount = searchSpace.StrategyParameterSpace.Length;
            context.Require(stepSizeCount == 1 || stepSizeCount == length, $"needs one step size, or one per position, but the search space has {stepSizeCount} step sizes for {length} positions");
        }
    }

    protected override IMutationExecutor<SelfAdaptiveVector> CreateExecutor<TSearchState>(
        ResolutionScope<SelfAdaptiveVector, SelfAdaptiveVectorSpace, IProblem<SelfAdaptiveVector, SelfAdaptiveVectorSpace>, TSearchState> scope)
    {
        return new Executor(scope.SearchSpace, scope.CancellationToken);
    }

    /// <summary>
    /// Determines whether <paramref name="candidate"/> has one step size, or one per position of its object parameters,
    /// as <see cref="Mutate"/> requires.
    /// </summary>
    public static bool HasValidStepSizeCount(SelfAdaptiveVector candidate)
    {
        var (objectParameters, stepSizes) = candidate;
        return stepSizes.Count == 1 || stepSizes.Count == objectParameters.Count;
    }

    /// <exception cref="ArgumentException">
    /// <paramref name="candidate"/> has neither one step size nor one per position of its object parameters; see
    /// <see cref="HasValidStepSizeCount"/>.
    /// </exception>
    public static SelfAdaptiveVector Mutate(SelfAdaptiveVector candidate, IRandomNumberGenerator random, SelfAdaptiveVectorSpace searchSpace)
    {
        if (!HasValidStepSizeCount(candidate))
        {
            throw new ArgumentException("A self-adaptive candidate needs one step size, or one per position of its object parameters.", nameof(candidate));
        }

        var (objectParameters, stepSizes) = candidate;
        var length = objectParameters.Count;
        if (length == 0)
        {
            return candidate;
        }

        // The draws are taken in order: the global one, one per step size, then one per position.
        var global = random.NextNormal();
        double[] mutatedStepSizes;
        if (stepSizes.Count == 1)
        {
            mutatedStepSizes = [stepSizes[0] * Math.Exp(global / Math.Sqrt(length))];
        }
        else
        {
            var globalRate = 1 / Math.Sqrt(2.0 * length);
            var localRate = 1 / Math.Sqrt(2 * Math.Sqrt(length));
            mutatedStepSizes = [.. stepSizes.Select(stepSize => stepSize * Math.Exp((globalRate * global) + (localRate * random.NextNormal())))];
        }

        var stepSizeSpace = searchSpace.StrategyParameterSpace;
        var clampedStepSizes = RealVector.Clamp(RealVector.FromOwnedArray(mutatedStepSizes), stepSizeSpace.Minimum, stepSizeSpace.Maximum);

        double[] mutatedObjectParameters = [.. objectParameters.Select((value, position) => value + random.NextNormal(sigma: clampedStepSizes[clampedStepSizes.Count == 1 ? 0 : position]))];

        var objectParameterSpace = searchSpace.ObjectParameterSpace;
        return new SelfAdaptiveVector(RealVector.Clamp(RealVector.FromOwnedArray(mutatedObjectParameters), objectParameterSpace.Minimum, objectParameterSpace.Maximum), clampedStepSizes);
    }

    private sealed class Executor(SelfAdaptiveVectorSpace searchSpace, CancellationToken cancellationToken) : MutationExecutor<SelfAdaptiveVector>
    {
        public override IReadOnlyList<SelfAdaptiveVector> Mutate(IReadOnlyList<SelfAdaptiveVector> parents, IRandomNumberGenerator random)
        {
            return BatchExecution.Execute(parents, searchSpace, static (parent, itemRandom, space) => LogNormalSelfAdaptiveMutator.Mutate(parent, itemRandom, space),
                random, ExecutionConcurrency.Sequential(), cancellationToken);
        }
    }
}
