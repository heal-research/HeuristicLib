using System.Buffers;
using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Numerics;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.Permutations;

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
[Configuration("Permutation.CyclicCrossover")]
public record CyclicCrossover : SingleCandidateCrossover<Permutation>
{
    public override Permutation CrossParents(Parents<Permutation> parents, IRandomNumberGenerator random) =>
        Cross(parents.Parent1, parents.Parent2, random);

    public static Permutation Cross(Permutation parent1, Permutation parent2, IRandomNumberGenerator random)
    {
        if (parent1.Count != parent2.Count)
            throw new ArgumentException("Both parents must have the same length.", nameof(parent2));
        if (parent1.Count < 2)
            return parent1;

        var p1 = parent1.AsSpan();
        var p2 = parent2.AsSpan();
        var length = p1.Length;
        var result = new int[length];

        var rentedInv1 = StackAllocation.Fits<int>(length) ? null : ArrayPool<int>.Shared.Rent(length);
        var rentedVisited = StackAllocation.Fits<bool>(length) ? null : ArrayPool<bool>.Shared.Rent(length);
        try
        {
            Span<int> inverse1 = rentedInv1 is not null ? rentedInv1.AsSpan(0, length) : stackalloc int[length];
            Span<bool> visited = rentedVisited is not null ? rentedVisited.AsSpan(0, length) : stackalloc bool[length];
            visited.Clear();

            for (var i = 0; i < length; i++)
                inverse1[p1[i]] = i;

            var takeFirst = random.NextDouble() >= 0.5;
            for (var start = 0; start < length; start++)
            {
                if (visited[start])
                    continue;

                var index = start;
                if (takeFirst)
                {
                    do
                    {
                        result[index] = p1[index];
                        visited[index] = true;
                        index = inverse1[p2[index]];
                    } while (!visited[index]);
                }
                else
                {
                    do
                    {
                        var val = p2[index];
                        result[index] = val;
                        visited[index] = true;
                        index = inverse1[val];
                    } while (!visited[index]);
                }

                takeFirst = !takeFirst;
            }

            return Permutation.FromRearrangedArray(result);
        }
        finally
        {
            if (rentedInv1 is not null)
                ArrayPool<int>.Shared.Return(rentedInv1);
            if (rentedVisited is not null)
                ArrayPool<bool>.Shared.Return(rentedVisited);
        }
    }
}
