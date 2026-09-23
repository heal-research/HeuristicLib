using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Random;

namespace HEAL.HeuristicLib.Encodings.RealVectors;

internal static class NonUniformMutation
{
    internal static void ValidateProgress(int currentIteration, int maximumIterations, double iterationDependency)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumIterations);
        ArgumentOutOfRangeException.ThrowIfNegative(currentIteration);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(currentIteration, maximumIterations);
        RealVectorOperatorValidation.Nonnegative(iterationDependency, nameof(iterationDependency));
    }

    internal static RealVector MutateValidated(RealVector candidate, IRandomNumberGenerator random, RealVector minimum, RealVector maximum, int iteration, int maximumIterations, double dependency, bool allPositions)
    {
        if (candidate.Count == 0 || iteration == maximumIterations)
            return candidate;
        var exponent = Math.Pow(1.0 - (double)iteration / maximumIterations, dependency);
        var result = candidate.ToArray();
        if (allPositions)
        {
            for (var i = 0; i < result.Length; i++)
            {
                var towardMaximum = random.NextBool();
                var fraction = 1 - Math.Pow(random.NextDouble(), exponent);
                result[i] = Move(candidate[i], i, towardMaximum, fraction, minimum, maximum);
            }
        }
        else
        {
            var index = random.NextInt(candidate.Count);
            var fraction = 1 - Math.Pow(random.NextDouble(), exponent);
            result[index] = Move(candidate[index], index, random.NextBool(), fraction, minimum, maximum);
        }

        return RealVector.FromOwnedArray(result);
    }

    internal static IReadOnlyList<RealVector> MutateBatch(IReadOnlyList<RealVector> parents, IRandomNumberGenerator random,
        BoundedRealVectorSearchSpace searchSpace, int iteration, int maximumIterations, double dependency, bool allPositions, ExecutionConcurrency concurrency)
    {
        if (parents.Count == 0)
            return [];
        RealVectorOperatorValidation.FiniteBounds(parents[0].Count, searchSpace.Minimum, searchSpace.Maximum);
        return BatchExecution.Execute(parents,
            (searchSpace, iteration, maximumIterations, dependency, allPositions),
            static (parent, itemRandom, state) => MutateValidated(parent, itemRandom,
                state.searchSpace.Minimum, state.searchSpace.Maximum, state.iteration, state.maximumIterations, state.dependency, state.allPositions),
            random, concurrency);
    }

    private static double Move(double value, int index, bool towardMaximum, double fraction, RealVector minimum, RealVector maximum)
    {
        var bound = towardMaximum ? maximum[maximum.Count == 1 ? 0 : index] : minimum[minimum.Count == 1 ? 0 : index];
        return Math.Clamp((1 - fraction) * value + fraction * bound, Math.Min(value, bound), Math.Max(value, bound));
    }
}
