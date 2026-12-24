namespace HEAL.HeuristicLib.Evolutionary;

/// <summary>
/// A problem's candidate in an <see cref="AlpsGeneticAlgorithm{TCandidate}"/>, together with the generation its genetic
/// material entered the population.
/// </summary>
/// <param name="Candidate">The problem's candidate, which the problem evaluates.</param>
/// <param name="BirthGeneration">
/// The generation that created the candidate at random. An offspring blends the birth generations of its parents, so its
/// genetic material is as old as theirs. No problem evaluates it and no operator changes it.
/// </param>
/// <remarks>
/// The birth generation is inherited bookkeeping that travels with the candidate, so it follows the candidate through
/// selection with no extra mechanism. The age of a candidate in a state is <see cref="AlpsState{TCandidate}.GetAge"/>,
/// the generations from its birth generation to the state's.
/// </remarks>
public sealed record AgedCandidate<TCandidate>(TCandidate Candidate, double BirthGeneration);
