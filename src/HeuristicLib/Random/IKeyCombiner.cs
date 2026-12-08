namespace HEAL.HeuristicLib.Random;

/// <summary>Derives the key of a child random stream from the key of its parent and a child key.</summary>
/// <remarks>
/// The same pair of keys always gives the same result. Different child keys of one parent give different keys, and the
/// order of the two keys matters: combining <c>a</c> with <c>b</c> and <c>b</c> with <c>a</c> gives different keys.
/// </remarks>
public interface IKeyCombiner
{
    ulong Combine(ulong parentKey, ulong childKey);
}
