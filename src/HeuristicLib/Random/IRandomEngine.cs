namespace HEAL.HeuristicLib.Random;

/// <summary>
/// Produces the raw random bits that a <see cref="RandomNumberGenerator"/> turns into values.
/// </summary>
/// <remarks>
/// An engine only supplies bits. The generator derives every value from them, so all engines construct doubles,
/// integers and other values the same way. How closely the draws approach independent uniform bits depends on the
/// engine.
/// </remarks>
public interface IRandomEngine
{
    /// <summary>Draws the next 64 random bits.</summary>
    ulong NextUInt64();
}
