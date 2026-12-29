using System.Buffers;
using System.Numerics;
using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Numerics;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.Permutations;

/// <summary>
/// Builds a child from the union of both parents' edges. It starts at the first city of a randomly chosen parent and
/// moves to the neighbor with the fewest remaining edges, breaking ties uniformly. When the current city has no
/// remaining edge, it continues at a uniformly drawn unvisited city. Parents must have equal lengths. Empty and
/// singleton inputs are returned unchanged without random draws.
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
        var p1 = parent1.AsSpan();
        var p2 = parent2.AsSpan();
        var result = new int[length];
        var edgeSlots = length * 4;
        var wordCount = (length + 63) >> 6;

        var rentedEdges = StackAllocation.Fits<int>(edgeSlots) ? null : ArrayPool<int>.Shared.Rent(edgeSlots);
        var rentedCounts = StackAllocation.Fits<byte>(length) ? null : ArrayPool<byte>.Shared.Rent(length);
        var rentedBits = StackAllocation.Fits<ulong>(wordCount) ? null : ArrayPool<ulong>.Shared.Rent(wordCount);
        try
        {
            Span<int> edgeList = rentedEdges is not null ? rentedEdges.AsSpan(0, edgeSlots) : stackalloc int[edgeSlots];
            Span<byte> edgeCounts = rentedCounts is not null ? rentedCounts.AsSpan(0, length) : stackalloc byte[length];
            Span<ulong> unvisitedBits = rentedBits is not null ? rentedBits.AsSpan(0, wordCount) : stackalloc ulong[wordCount];

            unvisitedBits.Fill(ulong.MaxValue);
            var tailBits = length & 63;
            if (tailBits != 0)
                unvisitedBits[wordCount - 1] = (1UL << tailBits) - 1UL;

            // A city's neighbors in parent1 fill its first two slots, in that order. Its neighbors in parent2 fill the
            // last two, or -1 where parent1 already has that edge. Both passes walk a parent once, cyclically.
            var previous = p1[length - 1];
            var city = p1[0];
            for (var index = 0; index < length; index++)
            {
                var next = p1[index + 1 < length ? index + 1 : 0];
                var baseIdx = city << 2;
                edgeList[baseIdx] = previous;
                edgeList[baseIdx + 1] = next;
                previous = city;
                city = next;
            }

            previous = p2[length - 1];
            city = p2[0];
            for (var index = 0; index < length; index++)
            {
                var next = p2[index + 1 < length ? index + 1 : 0];
                var baseIdx = city << 2;
                var e0 = edgeList[baseIdx];
                var e1 = edgeList[baseIdx + 1];
                byte count = 2;
                if (e0 != previous && e1 != previous)
                {
                    edgeList[baseIdx + 2] = previous;
                    count++;
                }
                else
                {
                    edgeList[baseIdx + 2] = -1;
                }

                if (e0 != next && e1 != next)
                {
                    edgeList[baseIdx + 3] = next;
                    count++;
                }
                else
                {
                    edgeList[baseIdx + 3] = -1;
                }

                edgeCounts[city] = count;
                previous = city;
                city = next;
            }

            var currentNumber = random.NextBool() ? p1[0] : p2[0];
            for (var i = 0; i < length; i++)
            {
                result[i] = currentNumber;
                unvisitedBits[currentNumber >> 6] &= ~(1UL << (currentNumber & 63));

                var curBase = currentNumber << 2;
                for (var j = 0; j < 4; j++)
                {
                    var neighbor = edgeList[curBase + j];
                    if (neighbor == -1)
                        continue;

                    var neighborBase = neighbor << 2;
                    for (var k = 0; k < 4; k++)
                    {
                        if (edgeList[neighborBase + k] == currentNumber)
                        {
                            edgeList[neighborBase + k] = -1;
                            edgeCounts[neighbor]--;
                        }
                    }
                }

                var minEdgeCount = 5;
                var nextNumber = -1;
                var tieCount = 0;
                for (var j = 0; j < 4; j++)
                {
                    var neighbor = edgeList[curBase + j];
                    if (neighbor == -1)
                        continue;

                    int currentEdgeCount = edgeCounts[neighbor];
                    if (currentEdgeCount < minEdgeCount)
                    {
                        nextNumber = neighbor;
                        minEdgeCount = currentEdgeCount;
                        tieCount = 1;
                    }
                    else if (currentEdgeCount == minEdgeCount)
                    {
                        // Replacing the k-th tied neighbor with probability 1/k keeps each tied neighbor equally likely.
                        tieCount++;
                        if (random.NextInt(tieCount) == 0)
                        {
                            nextNumber = neighbor;
                        }
                    }
                }

                currentNumber = nextNumber;
                if (currentNumber != -1)
                    continue;

                // The current city has no remaining edge, so continue at a uniformly drawn unvisited city.
                var unvisited = length - i - 1;
                if (unvisited == 0)
                    break;

                var selected = random.NextInt(unvisited);
                for (var w = 0; w < wordCount; w++)
                {
                    var bits = unvisitedBits[w];
                    var pop = BitOperations.PopCount(bits);
                    if (selected >= pop)
                    {
                        selected -= pop;
                        continue;
                    }

                    while (selected-- > 0)
                        bits &= bits - 1;
                    currentNumber = (w << 6) + BitOperations.TrailingZeroCount(bits);
                    break;
                }
            }

            return Permutation.FromRearrangedArray(result);
        }
        finally
        {
            if (rentedEdges is not null)
                ArrayPool<int>.Shared.Return(rentedEdges);
            if (rentedCounts is not null)
                ArrayPool<byte>.Shared.Return(rentedCounts);
            if (rentedBits is not null)
                ArrayPool<ulong>.Shared.Return(rentedBits);
        }
    }
}
