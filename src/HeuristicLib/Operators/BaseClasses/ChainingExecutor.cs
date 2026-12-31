using HEAL.HeuristicLib.Execution;

namespace HEAL.HeuristicLib.Operators;

/// <summary>Base for a chainable operation's executor, which runs steps in order, each on the result of the one before.</summary>
/// <remarks>
/// A chainable operation's <see cref="IChainableOperation{TSelf}.Chain{TCandidate, TSearchState}"/> returns a sealed class
/// that derives from this base and implements the operation's executor interface. Its named method, such as Mutate, passes
/// its input to <see cref="Run{TValue}"/>.
/// </remarks>
/// <param name="steps">
/// The steps in order. Every step implements <typeparamref name="TExecutor"/>. The list is kept and not copied, because
/// one that repeats a step can be very long.
/// </param>
/// <param name="cancellationToken">Checked before every step.</param>
public abstract class ChainingExecutor<TExecutor>(IReadOnlyList<IExecutor> steps, CancellationToken cancellationToken)
    where TExecutor : class, IExecutor
{
    /// <summary>Runs every step on the result of the one before, with its own random stream, forked by its position.</summary>
    protected TValue Run<TValue>(TValue input, IRandomNumberGenerator random, Func<TExecutor, TValue, IRandomNumberGenerator, TValue> call)
    {
        var current = input;
        for (var i = 0; i < steps.Count; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            current = call((TExecutor)steps[i], current, random.Fork(i));
        }

        return current;
    }
}
