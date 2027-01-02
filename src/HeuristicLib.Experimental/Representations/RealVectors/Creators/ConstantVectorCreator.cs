using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.RealVectors;

/// <summary>Creates real vectors of the search space's length whose positions all hold <see cref="Value"/>, such as initial step sizes.</summary>
/// <param name="Value">The value of every position. The expected value lies within the search space bounds.</param>
/// <remarks>A value outside the bounds is not clamped, so the vectors are not members of the search space.</remarks>
public sealed partial record ConstantVectorCreator([property: Parameter] double Value)
    : SingleCandidateCreator<RealVector, BoundedRealVectorSearchSpace>, IOperatorContract<RealVector>
{
    /// <summary>The vectors have the search space's length, and lie within bounds exactly when <see cref="Value"/> does.</summary>
    public bool? Ensures(ICandidateInvariant<RealVector> invariant)
    {
        return invariant switch
        {
            RealVectorLength => true,
            RealVectorBounds bounds => bounds.Minimum.All(minimum => minimum <= Value) && bounds.Maximum.All(maximum => Value <= maximum),
            _ => null
        };
    }

    public override RealVector CreateCandidate(IRandomNumberGenerator random, BoundedRealVectorSearchSpace searchSpace)
    {
        return RealVector.FromOwnedArray([.. Enumerable.Repeat(Value, searchSpace.Length)]);
    }
}
