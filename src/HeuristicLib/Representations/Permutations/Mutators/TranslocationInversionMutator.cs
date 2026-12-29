using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.Permutations;

/// <summary>
/// Reverses an inclusive random segment and moves it to a sampled position in the remaining sequence, including its end.
/// Inputs shorter than two are returned unchanged.
/// </summary>
/// <remarks>
/// Described by Fogel (1993), Applying Evolutionary Programming to Selected Traveling
/// Salesman Problems, Cybernetics and Systems 24(1).
/// </remarks>
[Configuration("Permutation.TranslocationInversionMutator")]
public record TranslocationInversionMutator : SingleCandidateMutator<Permutation>
{
    public override Permutation MutateCandidate(Permutation parent, IRandomNumberGenerator random) => Mutate(parent, random);

    public static Permutation Mutate(Permutation candidate, IRandomNumberGenerator random)
    {
        if (candidate.Count < 2)
            return candidate;

        var (start, end) = random.NextSegment(candidate.Count);
        var segmentLength = end - start + 1;
        var remainder = candidate.Count - segmentLength;
        var destination = remainder == 0 ? 0 : random.NextInt(remainder + 1);

        var source = candidate.AsSpan();
        var result = new int[source.Length];
        var dest = result.AsSpan();
        if (destination < start)
        {
            source[..destination].CopyTo(dest);
            source.Slice(start, segmentLength).CopyTo(dest.Slice(destination, segmentLength));
            source[destination..start].CopyTo(dest.Slice(destination + segmentLength));
            source[(end + 1)..].CopyTo(dest.Slice(end + 1));
        }
        else if (destination > start)
        {
            source[..start].CopyTo(dest);
            var shiftedLength = destination - start;
            source.Slice(end + 1, shiftedLength).CopyTo(dest.Slice(start, shiftedLength));
            source.Slice(start, segmentLength).CopyTo(dest.Slice(destination, segmentLength));
            source[(destination + segmentLength)..].CopyTo(dest.Slice(destination + segmentLength));
        }
        else
        {
            source.CopyTo(dest);
        }

        dest.Slice(destination, segmentLength).Reverse();
        return Permutation.FromRearrangedArray(result);
    }
}
