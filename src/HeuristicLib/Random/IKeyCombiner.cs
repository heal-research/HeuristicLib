namespace HEAL.HeuristicLib.Random;

/// <summary>Derives the key of a child random stream from the key of its parent and a child key.</summary>
/// <remarks>
/// The same pair of keys always gives the same result. Different child keys of one parent give different keys. The two
/// keys play different parts, so small keys such as indices do not give the same key when they are swapped.
/// </remarks>
public interface IKeyCombiner
{
    ulong Combine(ulong parentKey, ulong childKey);
}
