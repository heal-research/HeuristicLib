using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Operators.Crossovers;
using HEAL.HeuristicLib.Random;

namespace HEAL.HeuristicLib.Encodings.IntegerVectors;

public record RoundedAverageCrossover : SingleCandidateCrossover<IntegerVector, IntegerVectorSearchSpace>
{
    public override IntegerVector CrossParents(Parents<IntegerVector> parents, IRandomNumberGenerator random, IntegerVectorSearchSpace searchSpace) =>
        Cross(random, [parents.Parent1, parents.Parent2], searchSpace);

    public static IntegerVector Cross(IRandomNumberGenerator random, IReadOnlyList<IntegerVector> parents, IntegerVectorSearchSpace searchSpace) =>
        Cross(random, parents, searchSpace.Minimum, searchSpace.Maximum);

    public static IntegerVector Cross(IRandomNumberGenerator random, IReadOnlyList<IntegerVector> parents, IntegerVector minimum, IntegerVector maximum)
    {
        ArgumentOutOfRangeException.ThrowIfZero(parents.Count);
        IntegerVectorOperatorValidation.Bounds(parents[0].Count, minimum, maximum);
        int length = parents[0].Count, parentsCount = parents.Count;
        var result = new int[length];
        for (int i = 0; i < length; i++)
        {
            long avg = 0;
            for (int j = 0; j < parentsCount; j++)
                avg += parents[j][i];
            result[i] = RealVector.RoundToIntegerAt(avg / (double)parentsCount, minimum, maximum, i);
        }

        return IntegerVector.FromOwnedArray(result);
    }
}
