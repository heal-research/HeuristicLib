using System.Diagnostics;
using System.Runtime.InteropServices;

namespace HEAL.HeuristicLib.Benchmarks;

/// <summary>
/// Automatic pinning for processors with fast and slow cores. Windows can move a program without a window to the slow cores
/// after a few seconds, even at high priority, which looks like a sudden slowdown.
/// </summary>
public static class FastCores
{
    public static string Pin(bool required)
    {
        if (OperatingSystem.IsWindows() && Windows() is long mask)
        {
            using var process = Process.GetCurrentProcess();
            var allowed = (long)process.ProcessorAffinity & mask;
            if (allowed == 0)
                throw new UsageException("No fast cores are available to this process.");
            process.ProcessorAffinity = (nint)allowed;
            return $"0x{allowed:X}";
        }
        if (required)
            throw new UsageException("--fast-cores requires a supported Windows hybrid CPU.");
        return "inherited";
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
        {
            // Logical indices repeat across processor groups and cannot share one affinity mask.
            if (BitConverter.ToInt32(buffer, offset + 4) != 0 || BitConverter.ToUInt16(buffer, offset + 12) != 0)
                return null;
            cores.Add((buffer[offset + 14], buffer[offset + 18]));
        }
        if (cores.Count == 0)
            return null;
        var highest = cores.Max(core => core.Class);
        var fastest = cores.Where(core => core.Class == highest).Select(core => core.Core).ToArray();
        return fastest.Length == cores.Count ? null : fastest.Aggregate(0L, (all, core) => all | (1L << core));
    }

    [DllImport("kernel32.dll")]
    private static extern bool GetSystemCpuSetInformation(byte[] information, uint length, out uint returned, nint process, uint flags);
}
