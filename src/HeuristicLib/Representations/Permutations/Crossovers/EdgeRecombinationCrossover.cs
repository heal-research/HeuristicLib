using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.Permutations;

/// <summary>
/// Builds a child from the union of both parents' edges. It starts at the first city of a randomly chosen parent and
/// moves to the neighbor with the fewest remaining edges, breaking ties uniformly. When the current city has no
/// remaining edge, it continues at a uniformly drawn unvisited city. Parents must have equal lengths; otherwise an
/// <see cref="ArgumentException"/> is thrown before any random draw. Empty and singleton inputs are returned unchanged
/// without random draws.
/// </summary>
/// <remarks>
/// Described as edge recombination by Whitley, Starkweather and Fuquay (1989), Scheduling Problems and Traveling
/// Salesmen: The Genetic Edge Recombination Operator, Proceedings of the Third International Conference on Genetic
/// Algorithms.
/// </remarks>
[Configuration("Permutation.EdgeRecombinationCrossover")]
public record EdgeRecombinationCrossover : SingleCandidateCrossover<Permutation>
{
    public override Permutation CrossParents(Parents<Permutation> parents, IRandomNumberGenerator random) =>
        Cross(parents.Parent1, parents.Parent2, random);

    public static Permutation Cross(Permutation parent1, Permutation parent2, IRandomNumberGenerator random)
    {
        if (parent1.Count != parent2.Count)
            throw new ArgumentException("Both parents must have the same length.", nameof(parent2));
        if (parent1.Count < 2)
            return parent1;

        var length = parent1.Count;
        var result = new int[length];
        var edgeList = new int[length, 4];
        var remainingNumbers = new bool[length];
        Array.Fill(remainingNumbers, true);

        // A city's neighbors in parent1 fill its first two slots, in that order. Its neighbors in parent2 fill the
        // last two, or -1 where parent1 already has that edge. Both passes walk a parent once, cyclically.
        var previous = parent1[length - 1];
        var city = parent1[0];
        for (var index = 0; index < length; index++)
        {
            var next = parent1[index + 1 < length ? index + 1 : 0];
            edgeList[city, 0] = previous;
            edgeList[city, 1] = next;
            previous = city;
            city = next;
        }

        previous = parent2[length - 1];
        city = parent2[0];
        for (var index = 0; index < length; index++)
        {
            var next = parent2[index + 1 < length ? index + 1 : 0];
            edgeList[city, 2] = edgeList[city, 0] != previous && edgeList[city, 1] != previous ? previous : -1;
            edgeList[city, 3] = edgeList[city, 0] != next && edgeList[city, 1] != next ? next : -1;
            previous = city;
            city = next;
        }

        var currentNumber = random.NextBool() ? parent1[0] : parent2[0];
        for (var i = 0; i < length; i++)
        {
            result[i] = currentNumber;
            remainingNumbers[currentNumber] = false;

            for (var j = 0; j < 4; j++)
            {
                // remove all edges to / from currentNumber
                if (edgeList[currentNumber, j] == -1)
                {
                    continue;
                }

                for (var k = 0; k < 4; k++)
                {
                    if (edgeList[edgeList[currentNumber, j], k] == currentNumber)
                    {
                        edgeList[edgeList[currentNumber, j], k] = -1;
                    }
                }
            }

            var minEdgeCount = 5;
            var nextNumber = -1;
            var tieCount = 0;
            for (var j = 0; j < 4; j++)
            {
                // find next number with least edges
                if (edgeList[currentNumber, j] == -1)
                {
                    continue;
                }

                // next number found
                var currentEdgeCount = 0;
                for (var k = 0; k < 4; k++)
                {
                    // count edges of next number
                    if (edgeList[edgeList[currentNumber, j], k] != -1)
                    {
                        currentEdgeCount++;
                    }
                }

                if (currentEdgeCount < minEdgeCount)
                {
                    nextNumber = edgeList[currentNumber, j];
                    minEdgeCount = currentEdgeCount;
                    tieCount = 1;
                }
                else if (currentEdgeCount == minEdgeCount)
                {
                    // Replacing the k-th tied neighbor with probability 1/k keeps each tied neighbor equally likely.
                    tieCount++;
                    if (random.NextInt(tieCount) == 0)
                    {
                        nextNumber = edgeList[currentNumber, j];
                    }
                }
            }

            currentNumber = nextNumber;
            if (currentNumber != -1)
            {
                continue;
            }

            // The current city has no remaining edge, so continue at a uniformly drawn unvisited city.
            var unvisited = length - i - 1;
            if (unvisited == 0)
            {
                break;
            }

            var selected = random.NextInt(unvisited);
            while (selected >= 0)
            {
                currentNumber++;
                if (remainingNumbers[currentNumber])
                {
                    selected--;
                }
            }
        }

        return Permutation.FromOwnedArray(result);
    }
}
