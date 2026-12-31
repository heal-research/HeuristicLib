using System.Runtime.CompilerServices;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Problems;

namespace HEAL.HeuristicLib;

/// <summary>Creates problems from a function that evaluates one candidate or a whole batch.</summary>
/// <remarks>
/// Each kind of function can also take the random source and the token of the run. All randomness of an evaluation comes
/// from that source, so that a run can be repeated from its seed. A function that runs long checks the token, because the
/// problem cannot interrupt it.
/// <para>
/// A function of one candidate returns a number, or one value for each objective, such as an array. The problem calls it for
/// up to <c>maxDegreeOfParallelism</c> candidates at once: 1 calls it in order, -1 lets the runtime decide. Every call has a
/// random source of its own, so the results do not depend on that number.
/// </para>
/// <para>
/// A function of a batch returns one objective vector for each candidate, in the same order, and does any parallel work
/// itself.
/// </para>
/// </remarks>
public static class FuncProblem
{
    /// <summary>Creates a problem from a function that returns the objective value of one candidate.</summary>
    /// <inheritdoc cref="FuncProblem" path="/remarks"/>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="maxDegreeOfParallelism"/> is 0 or less than -1.</exception>
    public static FuncProblem<TCandidate, TSearchSpace> Create<TCandidate, TSearchSpace>(
        Func<TCandidate, double> evaluateFunc,
        TSearchSpace encoding, ObjectiveDirections objective, int maxDegreeOfParallelism = 1)
        where TSearchSpace : class, ISearchSpace<TCandidate>
    {
        return new(evaluateFunc, encoding, objective, maxDegreeOfParallelism);
    }

    /// <inheritdoc cref="Create{TCandidate,TSearchSpace}(Func{TCandidate,double},TSearchSpace,ObjectiveDirections,int)"/>
    public static FuncProblem<TCandidate, TSearchSpace> Create<TCandidate, TSearchSpace>(
        Func<TCandidate, IRandomNumberGenerator, double> evaluateFunc,
        TSearchSpace encoding, ObjectiveDirections objective, int maxDegreeOfParallelism = 1)
        where TSearchSpace : class, ISearchSpace<TCandidate>
    {
        return Create<TCandidate, TSearchSpace>(
            (candidate, random, _) => (ObjectiveVector)evaluateFunc(candidate, random), encoding, objective, maxDegreeOfParallelism);
    }

    /// <inheritdoc cref="Create{TCandidate,TSearchSpace}(Func{TCandidate,double},TSearchSpace,ObjectiveDirections,int)"/>
    public static FuncProblem<TCandidate, TSearchSpace> Create<TCandidate, TSearchSpace>(
        Func<TCandidate, IRandomNumberGenerator, CancellationToken, double> evaluateFunc,
        TSearchSpace encoding, ObjectiveDirections objective, int maxDegreeOfParallelism = 1)
        where TSearchSpace : class, ISearchSpace<TCandidate>
    {
        return Create<TCandidate, TSearchSpace>(
            (candidate, random, cancellationToken) => (ObjectiveVector)evaluateFunc(candidate, random, cancellationToken),
            encoding, objective, maxDegreeOfParallelism);
    }

    /// <summary>Creates a problem from a function that returns one value for each objective, such as an array.</summary>
    /// <inheritdoc cref="FuncProblem" path="/remarks"/>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="maxDegreeOfParallelism"/> is 0 or less than -1.</exception>
    public static FuncProblem<TCandidate, TSearchSpace> Create<TCandidate, TSearchSpace>(
        Func<TCandidate, ObjectiveVector> evaluateFunc,
        TSearchSpace encoding, ObjectiveDirections objective, int maxDegreeOfParallelism = 1)
        where TSearchSpace : class, ISearchSpace<TCandidate>
    {
        return new(evaluateFunc, encoding, objective, maxDegreeOfParallelism);
    }

    /// <inheritdoc cref="Create{TCandidate,TSearchSpace}(Func{TCandidate,ObjectiveVector},TSearchSpace,ObjectiveDirections,int)"/>
    public static FuncProblem<TCandidate, TSearchSpace> Create<TCandidate, TSearchSpace>(
        Func<TCandidate, IRandomNumberGenerator, ObjectiveVector> evaluateFunc,
        TSearchSpace encoding, ObjectiveDirections objective, int maxDegreeOfParallelism = 1)
        where TSearchSpace : class, ISearchSpace<TCandidate>
    {
        return Create<TCandidate, TSearchSpace>(
            (candidate, random, _) => evaluateFunc(candidate, random), encoding, objective, maxDegreeOfParallelism);
    }

    /// <inheritdoc cref="Create{TCandidate,TSearchSpace}(Func{TCandidate,ObjectiveVector},TSearchSpace,ObjectiveDirections,int)"/>
    public static FuncProblem<TCandidate, TSearchSpace> Create<TCandidate, TSearchSpace>(
        Func<TCandidate, IRandomNumberGenerator, CancellationToken, ObjectiveVector> evaluateFunc,
        TSearchSpace encoding, ObjectiveDirections objective, int maxDegreeOfParallelism = 1)
        where TSearchSpace : class, ISearchSpace<TCandidate>
    {
        return new(ForEachCandidate(evaluateFunc, maxDegreeOfParallelism), encoding, objective);
    }

    // With explicit type arguments, a lambda such as x => [x[0], x[1]] fits a function of one candidate and one of a batch.
    // The lower priority of the batch functions makes it a function of one candidate, as its reader expects.

    /// <summary>Creates a problem from a function that evaluates all candidates of a batch in one call.</summary>
    /// <inheritdoc cref="FuncProblem" path="/remarks"/>
    [OverloadResolutionPriority(-1)]
    public static FuncProblem<TCandidate, TSearchSpace> Create<TCandidate, TSearchSpace>(
        Func<IReadOnlyList<TCandidate>, IReadOnlyList<ObjectiveVector>> evaluateFunc,
        TSearchSpace encoding, ObjectiveDirections objective)
        where TSearchSpace : class, ISearchSpace<TCandidate>
    {
        return new((candidates, _, _) => evaluateFunc(candidates), encoding, objective);
    }

    /// <summary>Creates a problem from a function that evaluates all candidates of a batch in one call.</summary>
    /// <inheritdoc cref="FuncProblem" path="/remarks"/>
    [OverloadResolutionPriority(-1)]
    public static FuncProblem<TCandidate, TSearchSpace> Create<TCandidate, TSearchSpace>(
        Func<IReadOnlyList<TCandidate>, IRandomNumberGenerator, IReadOnlyList<ObjectiveVector>> evaluateFunc,
        TSearchSpace encoding, ObjectiveDirections objective)
        where TSearchSpace : class, ISearchSpace<TCandidate>
    {
        return new((candidates, random, _) => evaluateFunc(candidates, random), encoding, objective);
    }

    /// <summary>Creates a problem from a function that evaluates all candidates of a batch in one call.</summary>
    /// <inheritdoc cref="FuncProblem" path="/remarks"/>
    [OverloadResolutionPriority(-1)]
    public static FuncProblem<TCandidate, TSearchSpace> Create<TCandidate, TSearchSpace>(
        Func<IReadOnlyList<TCandidate>, IRandomNumberGenerator, CancellationToken, IReadOnlyList<ObjectiveVector>> evaluateFunc,
        TSearchSpace encoding, ObjectiveDirections objective)
        where TSearchSpace : class, ISearchSpace<TCandidate>
    {
        return new(evaluateFunc, encoding, objective);
    }

    // Turns a function of one candidate into the function of a batch that the problem holds.
    internal static Func<IReadOnlyList<TCandidate>, IRandomNumberGenerator, CancellationToken, IReadOnlyList<ObjectiveVector>>
        ForEachCandidate<TCandidate>(
            Func<TCandidate, IRandomNumberGenerator, CancellationToken, ObjectiveVector> evaluateFunc, int maxDegreeOfParallelism)
    {
        BatchExecution.ThrowIfInvalidMaxDegreeOfParallelism(maxDegreeOfParallelism);
        return (candidates, random, cancellationToken) => BatchExecution.Execute(
            candidates,
            (evaluateFunc, cancellationToken),
            static (candidate, itemRandom, state) => state.evaluateFunc(candidate, itemRandom, state.cancellationToken),
            random,
            maxDegreeOfParallelism,
            cancellationToken);
    }
}

/// <summary>A problem defined by a function that evaluates one candidate or a whole batch.</summary>
/// <remarks>
/// <see cref="FuncProblem"/> creates it from every supported kind of function. The function is not called for an empty batch
/// or after a cancellation.
/// <para>
/// The size of a batch varies and is often smaller than the population, for example because elites or a cache already have
/// their values. Runs that execute in parallel on one problem call the function from several threads at once.
/// </para>
/// </remarks>
public class FuncProblem<TCandidate, TSearchSpace> : Problem<FuncProblem<TCandidate, TSearchSpace>, TCandidate, TSearchSpace>
    where TSearchSpace : class, ISearchSpace<TCandidate>
{
    /// <summary>Creates a problem from a function that evaluates all candidates of a batch in one call.</summary>
    public FuncProblem(
        Func<IReadOnlyList<TCandidate>, IRandomNumberGenerator, CancellationToken, IReadOnlyList<ObjectiveVector>> evaluateFunc,
        TSearchSpace searchSpace, ObjectiveDirections objective)
        : base(objective, searchSpace)
    {
        EvaluateFunc = evaluateFunc;
    }

    public FuncProblem(
        Func<TCandidate, ObjectiveVector> evaluateFunc, TSearchSpace searchSpace, ObjectiveDirections objective,
        int maxDegreeOfParallelism = 1)
        : this(
            FuncProblem.ForEachCandidate<TCandidate>((candidate, _, _) => evaluateFunc(candidate), maxDegreeOfParallelism),
            searchSpace, objective)
    {
    }

    public FuncProblem(
        Func<TCandidate, double> evaluateFunc, TSearchSpace searchSpace, ObjectiveDirections objective,
        int maxDegreeOfParallelism = 1)
        : this(
            FuncProblem.ForEachCandidate<TCandidate>((candidate, _, _) => evaluateFunc(candidate), maxDegreeOfParallelism),
            searchSpace, objective)
    {
    }

    public FuncProblem(
        Func<TCandidate, double[]> evaluateFunc, TSearchSpace searchSpace, ObjectiveDirections objective,
        int maxDegreeOfParallelism = 1)
        : this(
            FuncProblem.ForEachCandidate<TCandidate>((candidate, _, _) => evaluateFunc(candidate), maxDegreeOfParallelism),
            searchSpace, objective)
    {
    }

    private Func<IReadOnlyList<TCandidate>, IRandomNumberGenerator, CancellationToken, IReadOnlyList<ObjectiveVector>> EvaluateFunc { get; }

    /// <inheritdoc />
    /// <exception cref="InvalidOperationException">
    /// The function returned another number of objective vectors than candidates, or a vector with another number of values than
    /// the problem has objectives.
    /// </exception>
    public override IReadOnlyList<ObjectiveVector> Evaluate(
        IReadOnlyList<TCandidate> candidates, IRandomNumberGenerator random, CancellationToken cancellationToken = default)
    {
        if (candidates.Count == 0)
            return [];
        cancellationToken.ThrowIfCancellationRequested();

        var vectors = EvaluateFunc(candidates, random, cancellationToken);
        if (vectors.Count != candidates.Count)
            throw new InvalidOperationException(
                $"The function returned {vectors.Count} objective vectors for {candidates.Count} candidates.");
        var objectiveCount = Objective.Directions.Length;
        foreach (var vector in vectors)
        {
            if (vector.Count != objectiveCount)
                throw new InvalidOperationException(
                    $"The function returned an objective vector with {vector.Count} values, but the problem has {objectiveCount} objectives.");
        }

        return vectors;
    }

    /// <summary>Evaluates one candidate as a batch of its own.</summary>
    /// <inheritdoc cref="Evaluate(IReadOnlyList{TCandidate},IRandomNumberGenerator,CancellationToken)" path="/exception"/>
    public ObjectiveVector Evaluate(TCandidate candidate, IRandomNumberGenerator random, CancellationToken cancellationToken = default)
    {
        return Evaluate([candidate], random, cancellationToken)[0];
    }
}
