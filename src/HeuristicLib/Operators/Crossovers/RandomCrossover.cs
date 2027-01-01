using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib;

/// <summary>
/// Returns one of the two parents unchanged, chosen at random for each parent group.
/// </summary>
[Configuration("RandomCrossover")]
public partial record RandomCrossover<TCandidate> : SingleCandidateCrossover<TCandidate>, IOperatorContract<TCandidate>
{
    /// <summary>
    /// Probability of choosing the first parent, normally in <c>[0,1]</c>. The default of <c>0.5</c> picks either
    /// parent equally often.
    /// </summary>
    /// <remarks>
    /// The value is used as a threshold rather than a validated ratio: at most zero, and <c>NaN</c>, always takes the
    /// second parent, while at least one always takes the first.
    /// </remarks>
    [Parameter]
    public double Bias { get; init; } = 0.5;

    /// <summary>Keeps every invariant, because it returns one of the parents.</summary>
    public bool? Ensures(ICandidateInvariant<TCandidate> invariant) => true;

    public override TCandidate CrossParents(Parents<TCandidate> parents, IRandomNumberGenerator random) => random.NextDouble() < Bias ? parents.Parent1 : parents.Parent2;
}

public static class RandomCrossover
{
    public static RandomCrossover<TCandidate> For<TCandidate>(IProblem<TCandidate, ISearchSpace<TCandidate>> problem, double bias = 0.5) => new() { Bias = bias };
}
