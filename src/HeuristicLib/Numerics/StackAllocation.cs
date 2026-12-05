using System.Runtime.CompilerServices;

namespace HEAL.HeuristicLib.Numerics;

/// <summary>
/// Decides whether a temporary buffer is small enough to allocate on the stack.
/// </summary>
/// <remarks>
/// Callers stack-allocate a buffer only when <see cref="Fits{T}"/> holds and use a heap array otherwise, so large
/// inputs cannot exhaust the stack.
/// </remarks>
internal static class StackAllocation
{
    /// <summary>The largest buffer, in bytes, that callers allocate on the stack.</summary>
    public const int MaximumBytes = 1024;

    /// <summary>Whether a buffer of <paramref name="length"/> elements of <typeparamref name="T"/> fits the stack budget.</summary>
    public static bool Fits<T>(int length) where T : unmanaged =>
        length <= MaximumBytes / Unsafe.SizeOf<T>();
}
