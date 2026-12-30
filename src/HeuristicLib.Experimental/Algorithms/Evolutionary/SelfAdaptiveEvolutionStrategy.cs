using HEAL.HeuristicLib.CompositeCandidates;
using HEAL.HeuristicLib.Decoding;
using HEAL.HeuristicLib.RealVectors;

namespace HEAL.HeuristicLib.Evolutionary;

/// <summary>The self-adaptive evolution strategy for real-vector problems.</summary>
public static class SelfAdaptiveEvolutionStrategy
{
    extension(EvolutionStrategy)
    {
        /// <summary>
        /// Creates the self-adaptive evolution strategy: every candidate carries its own mutation step sizes, which are
        /// mutated before the candidate and are inherited when it is selected.
        /// </summary>
        /// <remarks>
        /// It follows the self-adaptive evolution strategy of Bäck and Schwefel (1993), An Overview of Evolutionary
        /// Algorithms for Parameter Optimization, Evolutionary Computation 1(1), and of Beyer and Schwefel (2002),
        /// Evolution Strategies: A Comprehensive Introduction, Natural Computing 1(1): a comma strategy with log-normal
        /// mutation of the step sizes by <see cref="LogNormalSelfAdaptiveMutator"/>, discrete recombination of the object
        /// parameters and intermediate recombination of the step sizes. Recombination takes two parents chosen at random,
        /// where both sources recombine the step sizes of all μ parents. The population sizes default to those of
        /// <see cref="EvolutionStrategy{TCandidate}"/>, a (15, 100) strategy.
        /// <para>
        /// It is an <see cref="EvolutionStrategy{TCandidate}"/> over self-adaptive candidates, decoded with
        /// <see cref="StepSizeSelfAdaptation"/>, so the problem sees only the object parameters. Search states and
        /// results hold the self-adaptive candidates with their step sizes, while <paramref name="evaluator"/> evaluates the
        /// problem's candidates, so analyzers of either observe the run. Validation reports an initial step size the step
        /// sizes' search space does not contain.
        /// </para>
        /// </remarks>
        /// <param name="initialStepSize">
        /// The step size of every position when a candidate is created, on the scale of the problem's search space. Selection
        /// grows one that is too small, which costs generations. One many times wider than the bounds clamps every child to a corner of the
        /// search space, which can leave selection nothing to choose.
        /// </param>
        /// <param name="stepSizePerPosition">Whether every position has its own step size, rather than one for all.</param>
        /// <param name="evaluator">
        /// The evaluator of the object parameters, or <see langword="null"/> for the problem's own evaluation. It must accept
        /// every problem over a <see cref="BoundedRealVectorSearchSpace"/>, so one that needs a more specific problem, such as
        /// a <see cref="DecodingEvaluator"/>, is rejected.
        /// </param>
        /// <param name="populationSize">The number of parents, μ.</param>
        /// <param name="numberOfOffspring">The number of offspring per generation, λ, as a count or a multiple of <paramref name="populationSize"/>, or <see langword="null"/> for <see cref="EvolutionStrategyDefaults.NumberOfOffspring"/>.</param>
        /// <param name="strategy">Whether parents compete with their children, which the comma strategy avoids so that outdated step sizes die out.</param>
        /// <param name="maximumGenerations">The generation limit, or <see langword="null"/> for no limit.</param>
        /// <param name="reevaluation">When to reevaluate the parents while retaining their step sizes.
        /// Plus selection uses their refreshed scores. With the default comma strategy and random parent selection,
        /// reevaluation costs evaluations without affecting selection.</param>
        public static DecodingAlgorithm<RealVector, BoundedRealVectorSearchSpace, IProblem<RealVector, BoundedRealVectorSearchSpace>, SelfAdaptiveCandidate<RealVector, RealVector>, SelfAdaptiveSearchSpace<RealVector, BoundedRealVectorSearchSpace, RealVector, BoundedRealVectorSearchSpace>, PopulationState<SelfAdaptiveCandidate<RealVector, RealVector>>> SelfAdaptive(
            double initialStepSize,
            bool stepSizePerPosition = true,
            IOperator<Evaluation, RealVector>? evaluator = null,
            int populationSize = 15,
            CountOrFraction? numberOfOffspring = null,
            EvolutionStrategyType strategy = EvolutionStrategyType.Comma,
            int? maximumGenerations = EvolutionStrategyDefaults.MaximumGenerations,
            ITrigger? reevaluation = null)
        {
            var stepSizes = StepSizeSelfAdaptation.ForVectors(stepSizePerPosition);
            return EvolutionStrategy.Create(
                    creator: CompositeCreator.Create(
                        new UniformDistributedCreator().On(stepSizes.ObjectParameters),
                        new ConstantVectorCreator(initialStepSize).On(stepSizes.StepSizes)),
                    mutator: new LogNormalSelfAdaptiveMutator(),
                    crossover: CompositeCrossover.Create(
                        new DiscreteCrossover().On(stepSizes.ObjectParameters),
                        new UniformArithmeticCrossover().On(stepSizes.StepSizes)),
                    evaluator: DecodingEvaluator.For(stepSizes, evaluator ?? EvolutionStrategyDefaults.Evaluator<RealVector>()),
                    populationSize: populationSize,
                    numberOfOffspring: numberOfOffspring,
                    strategy: strategy,
                    maximumGenerations: maximumGenerations,
                    reevaluation: reevaluation)
                .Decoded(stepSizes);
        }
    }
}
