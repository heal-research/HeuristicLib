using System.Diagnostics;
using System.Runtime.InteropServices;

namespace HEAL.HeuristicLib.Benchmarks;

/// <summary>
/// The optional pinning for processors with fast and slow cores. Windows can move a program without a window to the slow cores
/// after a few seconds, even at high priority, which looks like a sudden slowdown.
/// </summary>
public static class FastCores
{
    private static readonly long? mask = OperatingSystem.IsWindows() ? Windows() : null;

    /// <summary>Whether this is Windows on a processor whose cores differ.</summary>
    public static bool Exist => mask is not null;

    /// <summary>Restricts this process, and those it starts from now on, to the fast cores.</summary>
    public static void Use()
    {
        if (OperatingSystem.IsWindows() && mask is long fast)
            Process.GetCurrentProcess().ProcessorAffinity = (nint)fast;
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
        return fastest.Length == cores.Count ? null : fastest.Aggregate(0L, (all, core) => all | (1L << core));
    }

    [DllImport("kernel32.dll")]
    private static extern bool GetSystemCpuSetInformation(byte[] information, uint length, out uint returned, nint process, uint flags);
}
