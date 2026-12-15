namespace HEAL.HeuristicLib.Tests.TestSupport;

/// <summary>
/// Runs an action on a thread with a small stack, so a stack allocation that grows with the input overflows for
/// inputs far below the default stack size.
/// </summary>
/// <remarks>
/// A stack overflow terminates the test process instead of failing the test, so a regression shows as an aborted run.
/// </remarks>
public static class ConstrainedStack
{
    public const int Size = 256 * 1024;

    public static void Run(Action action)
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                action();
            }
            catch (Exception exception)
            {
                failure = exception;
            }
        }, Size);

        thread.Start();
        thread.Join();
        failure.ShouldBeNull();
    }
}
