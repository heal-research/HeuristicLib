using System.Runtime.InteropServices;
using HEAL.HeuristicLib.RealVectors;

namespace HEAL.HeuristicLib.Tests.FaultyImage;

/// <summary>What goes wrong at an evaluation.</summary>
public enum Fault
{
    None,

    /// <summary>The operator code throws.</summary>
    Exception,

    /// <summary>The program ends without a word.</summary>
    Crash,

    /// <summary>The program needs more memory than any limit allows.</summary>
    Memory,

    /// <summary>An evaluation never returns and ignores the cancellation.</summary>
    Hang
}

/// <param name="Fault">What goes wrong.</param>
/// <param name="AtEvaluation">The evaluation at which it goes wrong, counted from 1.</param>
/// <param name="MillisecondsPerEvaluation">How long each evaluation takes, to slow down a run.</param>
public sealed record FaultData(Fault Fault, int AtEvaluation = 1, int MillisecondsPerEvaluation = 0);

/// <summary>Sums the squares of a vector and fails as its data says.</summary>
public sealed class FaultyProblem(FaultData data)
    : RealVectorProblem<FaultyProblem>(SingleObjective.Minimize, new BoundedRealVectorSearchSpace(2, -1, 1))
{
    private const int ExitCode = 7;

    private int evaluations;

    public override ObjectiveVector Evaluate(RealVector candidate, IRandomNumberGenerator random, CancellationToken cancellationToken = default)
    {
        if (data.MillisecondsPerEvaluation > 0)
            Thread.Sleep(data.MillisecondsPerEvaluation);
        if (Interlocked.Increment(ref evaluations) == data.AtEvaluation)
            Fail();
        return new ObjectiveVector(candidate.Sum(value => value * value));
    }

    private void Fail()
    {
        switch (data.Fault)
        {
            case Fault.None:
                break;
            case Fault.Exception:
                throw new InvalidOperationException("The evaluation failed on purpose.");
            case Fault.Crash:
                Console.Error.WriteLine("The program ends on purpose.");
                Environment.Exit(ExitCode);
                break;
            case Fault.Memory:
                FillMemory();
                break;
            case Fault.Hang:
                Thread.Sleep(Timeout.Infinite);
                break;
        }
    }

    // Writes to every page, because the system assigns memory only when it is used. Unmanaged memory ignores the limits of .NET itself.
    private static void FillMemory()
    {
        const int Block = 64 * 1024 * 1024;
        // Far more than any limit, so that a missing limit does not take the whole computer.
        const long Most = 16L * 1024 * 1024 * 1024;
        for (var filled = 0L; filled < Most; filled += Block)
        {
            var memory = Marshal.AllocHGlobal(Block);
            for (var offset = 0; offset < Block; offset += Environment.SystemPageSize)
                Marshal.WriteByte(memory, offset, 1);
        }
    }
}
