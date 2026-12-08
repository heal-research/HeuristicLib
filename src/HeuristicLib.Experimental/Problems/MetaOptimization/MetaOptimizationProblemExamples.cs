using HEAL.HeuristicLib.Algorithms;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.SearchSpaces;

namespace HEAL.HeuristicLib.Problems.MetaOptimization;

public static class MetaOptimizationProblemExamples
{
    extension<TCandidate, TSearchSpace, TProblem>(TProblem problem)
        where TCandidate : class
        where TSearchSpace : class, ISearchSpace<TCandidate>
        where TProblem : class, IProblem<TCandidate, TSearchSpace>
    {
        public MetaOptimizationProblem<TCandidate, TSearchSpace, TProblem, PopulationState<TCandidate>> GeneticAlgorithmMetaOptimizationProblem(
          IOperator<Creation, TCandidate>[] creators,
          IOperator<Crossover, TCandidate>[] crossovers,
          IOperator<Evaluation, TCandidate>[] evaluators,
          IOperator<Interception<PopulationState<TCandidate>>, TCandidate>[] interceptors,
          IOperator<Mutation, TCandidate>[] mutators,
          (int min, int max) elites,
          IOperator<Selection, TCandidate>[] selectors,
          (int min, int max) populationSize,
          (double min, double max) mutationRate)
        {
            var prototype = new GeneticAlgorithm<TCandidate>
            {
                Creator = creators[0],
                Crossover = crossovers[0],
                Mutator = mutators[0],
            };
            var tunable = prototype.AsTunable()
                .VaryBy("Creator", ParameterRange.OneOf(creators))
                .VaryBy("Crossover", ParameterRange.OneOf(crossovers))
                .VaryBy("Evaluator", ParameterRange.OneOf(evaluators))
                .VaryBy("Interceptor", ParameterRange.OneOf(interceptors))
                .VaryBy("Mutator", ParameterRange.OneOf(mutators))
                .VaryBy("Elites", ParameterRange.Between(elites.min, elites.max))
                .VaryBy("Selector", ParameterRange.OneOf(selectors))
                .VaryBy("PopulationSize", ParameterRange.Between(populationSize.min, populationSize.max))
                .VaryBy("MutationRate", ParameterRange.Between(mutationRate.min, mutationRate.max));
            return new MetaOptimizationProblem<TCandidate, TSearchSpace, TProblem, PopulationState<TCandidate>>(problem, tunable.SearchSpace, tunable.Decode);
        }

        public MetaOptimizationProblem<TCandidate, TSearchSpace, TProblem, PopulationState<TCandidate>> EvolutionStrategyMetaOptimizationProblem(
          IOperator<Creation, TCandidate>[] creators,
          IOperator<Crossover, TCandidate>[] crossovers,
          IOperator<Evaluation, TCandidate>[] evaluators,
          IOperator<Interception<PopulationState<TCandidate>>, TCandidate>[] interceptors,
          IOperator<Mutation, TCandidate>[] mutators,
          EvolutionStrategyType[] strategies,
          IOperator<Selection, TCandidate>[] selectors,
          (int min, int max) populationSize,
          (int min, int max) numberOfChildren)
        {
            var prototype = new EvolutionStrategy<TCandidate>
            {
                Creator = creators[0],
                Mutator = mutators[0],
            };
            var tunable = prototype.AsTunable()
                .VaryBy("Creator", ParameterRange.OneOf(creators))
                .VaryBy("Crossover", ParameterRange.OneOf(crossovers))
                .VaryBy("Evaluator", ParameterRange.OneOf(evaluators))
                .VaryBy("Interceptor", ParameterRange.OneOf(interceptors))
                .VaryBy("Mutator", ParameterRange.OneOf(mutators))
                .VaryBy("Strategy", ParameterRange.OneOf(strategies))
                .VaryBy("Selector", ParameterRange.OneOf(selectors))
                .VaryBy("PopulationSize", ParameterRange.Between(populationSize.min, populationSize.max))
                .VaryBy("NumberOfChildren", ParameterRange.Between(numberOfChildren.min, numberOfChildren.max));
            return new MetaOptimizationProblem<TCandidate, TSearchSpace, TProblem, PopulationState<TCandidate>>(problem, tunable.SearchSpace, tunable.Decode);
        }
    }
}
