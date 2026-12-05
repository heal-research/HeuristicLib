namespace HEAL.HeuristicLib.Random;

/// <summary>
/// Produces the raw random bits that a <see cref="RandomNumberGenerator"/> turns into values.
/// </summary>
/// <remarks>
/// An engine only supplies uniformly distributed bits. The generator derives every value from them, so all engines
/// construct doubles, integers and other values the same way.
/// </remarks>
public interface IRandomEngine
{
    /// <summary>Draws 64 uniformly distributed random bits.</summary>
    ulong NextUInt64();
}
