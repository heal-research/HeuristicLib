using System.Diagnostics;
using System.Runtime.InteropServices;

namespace HEAL.HeuristicLib.Benchmarks;

/// <summary>
/// Processors with fast and slow cores need pinning. Windows moves a program without a window to the slow cores after about
/// three seconds, even at high priority, which looks like a sudden slowdown.
/// </summary>
public static class FastCores
{
    /// <summary>The fast cores as an affinity mask, or null when all cores are equal or the system is not Windows.</summary>
    public static long? Mask { get; } = OperatingSystem.IsWindows() ? Windows() : null;

    /// <summary>Restricts this process, and those it starts from now on, to the fast cores.</summary>
    public static void Use()
    {
        if (OperatingSystem.IsWindows() && Mask is long mask)
            Process.GetCurrentProcess().ProcessorAffinity = (nint)mask;
    }

    private static long? Windows()
    {
        _ = GetSystemCpuSetInformation([], 0, out var length, 0, 0);
        var buffer = new byte[length];
        if (!GetSystemCpuSetInformation(buffer, length, out length, 0, 0))
            return null;
        // SYSTEM_CPU_SET_INFORMATION: size at 0, logical processor at 14, efficiency class at 18. A higher class is faster.
        var cores = new List<(int Core, int Class)>();
        for (var offset = 0; offset < length; offset += BitConverter.ToInt32(buffer, offset))
            cores.Add((buffer[offset + 14], buffer[offset + 18]));
        var fastest = cores.Where(core => core.Class == cores.Max(other => other.Class)).Select(core => core.Core).ToArray();
        return fastest.Length == cores.Count ? null : fastest.Aggregate(0L, (mask, core) => mask | (1L << core));
    }

    [DllImport("kernel32.dll")]
    private static extern bool GetSystemCpuSetInformation(byte[] information, uint length, out uint returned, nint process, uint flags);
}
