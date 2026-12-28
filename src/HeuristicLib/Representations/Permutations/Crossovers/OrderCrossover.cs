using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Numerics;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.Permutations;

/// <summary>
/// Keeps a random segment of the first parent and fills the other positions with the remaining elements in the order of
/// the second parent.
/// </summary>
/// <remarks>
/// Described as order crossover by Eiben and Smith (2003), Introduction to Evolutionary Computing, Springer. Its
/// precursor is the modified crossover of Davis (1985), Applying Adaptive Algorithms to Epistatic Domains, Proceedings
/// of the 9th International Joint Conference on Artificial Intelligence.
/// </remarks>
[Configuration("Permutation.OrderCrossover")]
public record OrderCrossover : SingleCandidateCrossover<Permutation, PermutationSearchSpace>
{
    public override Permutation CrossParents(Parents<Permutation> parents, IRandomNumberGenerator random, PermutationSearchSpace searchSpace)
    {
        var (parent1, parent2) = (parents.Parent1, parents.Parent2);
        return Cross(parent1, parent2, random);
    }

    public static Permutation Cross(Permutation parent1, Permutation parent2, IRandomNumberGenerator rng)
    {
        if (parent1.Count < 2)
            return parent1;

        var (start, end) = GetRandomBreakPoints(parent1.Count, rng);

        return Cross(parent1, parent2, start, end);
    }

    public static Permutation Cross(Permutation parent1, Permutation parent2, int start, int end)
    {
        if (start < 0 || end < 0 || start >= parent1.Count || end >= parent1.Count || start > end)
        {
            throw new ArgumentException("Start and end indices must be within the bounds of the permutation.");
        }

        var offspring = new int[parent1.Count];
        Cross(parent1, parent2, start, end, offspring);
        return Permutation.FromOwnedArray(offspring);
    }

    private static void Cross(Permutation parent1, Permutation parent2, int start, int end, Span<int> offspring)
    {
        Span<bool> contains = StackAllocation.Fits<bool>(offspring.Length)
            ? stackalloc bool[offspring.Length]
            : new bool[offspring.Length];
        contains.Clear();

        // 1. copy segment from parent1
        for (var i = start; i <= end; i++)
        {
            var value = parent1[i];
            offspring[i] = value;
            contains[value] = true;
        }

        // 2. fill the remaining positions from parent2, preserving cyclic order
        var currentIndex = (end + 1) % offspring.Length;
        for (var offset = 1; offset <= parent2.Count; offset++)
        {
            var value = parent2[(end + offset) % parent2.Count];
            if (contains[value])
            {
                continue;
            }

            offspring[currentIndex] = value;
            contains[value] = true;
            currentIndex = (currentIndex + 1) % offspring.Length;
        }
    }

    /// <summary>
    /// Draws the first and last position of a segment of at least two positions, uniformly over all such segments.
    /// </summary>
    public static (int, int) GetRandomBreakPoints(int length, IRandomNumberGenerator rng)
    {
        if (length < 2)
        {
            throw new ArgumentException("Length must be at least 2 to have break points.");
        }

        return rng.NextSegment(length);
    }
}
