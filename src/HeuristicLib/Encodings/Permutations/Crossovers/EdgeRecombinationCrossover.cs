using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Operators.Crossovers;
using HEAL.HeuristicLib.Random;

namespace HEAL.HeuristicLib.Encodings.Permutations;

/// <summary>
/// Builds a child from the union of both parents' edges. It starts at the first city of a randomly chosen parent and
/// moves to the neighbor with the fewest remaining edges, breaking ties uniformly. When the current city has no
/// remaining edge, it continues at a uniformly drawn unvisited city. Inputs shorter than two are returned unchanged.
/// </summary>
/// <remarks>
/// Described as edge recombination by Whitley, Starkweather and Fuquay (1989), Scheduling Problems and Traveling
/// Salesmen: The Genetic Edge Recombination Operator, Proceedings of the Third International Conference on Genetic
/// Algorithms.
/// </remarks>
public record EdgeRecombinationCrossover : SingleCandidateCrossover<Permutation>
{
    public override Permutation CrossParents(Parents<Permutation> parents, IRandomNumberGenerator random) =>
        Cross(parents.Parent1, parents.Parent2, random);

    public static Permutation Cross(Permutation parent1, Permutation parent2, IRandomNumberGenerator random)
    {
        if (parent1.Count < 2)
            return parent1;

        var length = parent1.Count;
        if (length < 2)
            return parent1;

        var result = new int[length];
        var edgeList = new int[length, 4];
        var remainingNumbers = new bool[length];
        int index;

        for (var i = 0; i < length; i++)
        {
            // generate edge list for every number
            remainingNumbers[i] = true;

            index = 0;
            while (index < length && parent1[index] != i)
            {
                // search edges in parent1
                index++;
            }

            edgeList[i, 0] = parent1[(index - 1 + length) % length];
            edgeList[i, 1] = parent1[(index + 1) % length];
            index = 0;
            while (index < length && parent2[index] != i)
            {
                // search edges in parent2
                index++;
            }

            var currentEdge = parent2[(index - 1 + length) % length];
            edgeList[i, 2] = edgeList[i, 0] != currentEdge && edgeList[i, 1] != currentEdge ? currentEdge : -1; // new edge found ?

            currentEdge = parent2[(index + 1) % length];
            edgeList[i, 3] = edgeList[i, 0] != currentEdge && edgeList[i, 1] != currentEdge ? currentEdge : -1; // new edge found ?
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
