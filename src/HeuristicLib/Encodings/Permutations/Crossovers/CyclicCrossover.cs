using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Operators.Crossovers;
using HEAL.HeuristicLib.Random;

namespace HEAL.HeuristicLib.Encodings.Permutations;

/// <summary>
/// Alternates the parent supplying each cycle, starting at position zero. The first parent is chosen by one random draw.
/// Parents must have equal lengths. Empty and singleton inputs are returned unchanged without random draws.
/// </summary>
/// <remarks>
/// Described as cycle crossover by Eiben and Smith (2003), Introduction to Evolutionary Computing, Springer. It derives
/// from the cycle crossover of Oliver, Smith and Holland (1987), A Study of Permutation Crossover Operators on the
/// Traveling Salesman Problem, Genetic Algorithms and Their Applications: Proceedings of the Second International
/// Conference on Genetic Algorithms, which chooses the parent of each cycle at random.
/// </remarks>
public record CyclicCrossover : SingleCandidateCrossover<Permutation>
{
    public override Permutation CrossParents(Parents<Permutation> parents, IRandomNumberGenerator random) =>
        Cross(parents.Parent1, parents.Parent2, random);

    public static Permutation Cross(Permutation parent1, Permutation parent2, IRandomNumberGenerator random)
    {
        if (parent1.Count < 2)
            return parent1;

        var inverse1 = parent1.Inverse();
        var inverse2 = parent2.Inverse();
        var result = new int[parent1.Count];
        var visited = new bool[result.Length];
        var takeFirst = random.NextDouble() >= 0.5;
        for (var start = 0; start < result.Length; start++)
        {
            if (visited[start])
                continue;
            var index = start;
            do
            {
                result[index] = takeFirst ? parent1[index] : parent2[index];
                visited[index] = true;
                index = takeFirst ? inverse2[result[index]] : inverse1[result[index]];
            } while (!visited[index]);
            takeFirst = !takeFirst;
        }
        return Permutation.FromOwnedArray(result);
    }
}
