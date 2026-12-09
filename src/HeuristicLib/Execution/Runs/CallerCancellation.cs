namespace HEAL.HeuristicLib.Execution;

// A caller tells its own cancellation from others by the exception's token, while executors throw with the run's token.
internal static class CallerCancellation
{
    /// <summary>Throws a cancellation again with the caller's canceled token, keeping it as the inner exception.</summary>
    /// <remarks>Returns if the exception is no cancellation, neither token is canceled or the exception already carries it.</remarks>
    public static void ThrowWithCallerToken(Exception exception, CancellationToken first, CancellationToken second = default)
    {
        var token = first.IsCancellationRequested ? first : second;
        if (exception is OperationCanceledException canceled && token.IsCancellationRequested && canceled.CancellationToken != token)
            throw new OperationCanceledException(canceled.Message, canceled, token);
    }
}
