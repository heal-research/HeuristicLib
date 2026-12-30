using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.Permutations;

/// <summary>
/// Chooses available parental values at each position, then assigns unused values to randomly chosen remaining positions.
/// Parents must have equal lengths. Empty and singleton inputs are returned unchanged without random draws.
/// </summary>
/// <remarks>
/// Described as a permutation reproduction scheme by Tate and Smith (1995), A Genetic Approach to the Quadratic
/// Assignment Problem, Computers &amp; Operations Research 22(1).
/// </remarks>
[Configuration("Permutation.UniformLikeCrossover")]
public record UniformLikeCrossover : SingleCandidateCrossover<Permutation>
{
    public override Permutation CrossParents(Parents<Permutation> parents, IRandomNumberGenerator random) =>
        Cross(parents.Parent1, parents.Parent2, random);

    public static Permutation Cross(Permutation parent1, Permutation parent2, IRandomNumberGenerator random)
    {
        if (parent1.Count < 2)
            return parent1;

        var result = new int[parent1.Count];
        var used = new bool[result.Length];
        var gaps = new List<int>();
        for (var i = 0; i < result.Length; i++)
        {
            var first = parent1[i];
            var second = parent2[i];
            if (first == second)
                result[i] = first;
            else if (!used[first] && !used[second])
                result[i] = random.NextBool() ? first : second;
            else if (!used[first])
                result[i] = first;
            else if (!used[second])
                result[i] = second;
            else
            {
                gaps.Add(i);
                continue;
            }
            used[result[i]] = true;
        }
        for (var value = 0; value < used.Length; value++)
        {
            if (used[value])
                continue;
            var gap = random.NextInt(gaps.Count);
            result[gaps[gap]] = value;
            gaps.RemoveAt(gap);
        }
        return Permutation.FromOwnedArray(result);
    }
}
