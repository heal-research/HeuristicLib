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
            var space = prototype.AsParameterSpace()
                .VaryBy("Creator", ParameterDomain.OneOf(creators))
                .VaryBy("Crossover", ParameterDomain.OneOf(crossovers))
                .VaryBy("Evaluator", ParameterDomain.OneOf(evaluators))
                .VaryBy("Interceptor", ParameterDomain.OneOf(interceptors))
                .VaryBy("Mutator", ParameterDomain.OneOf(mutators))
                .VaryBy("Elites", ParameterDomain.Between(elites.min, elites.max))
                .VaryBy("Selector", ParameterDomain.OneOf(selectors))
                .VaryBy("PopulationSize", ParameterDomain.Between(populationSize.min, populationSize.max))
                .VaryBy("MutationRate", ParameterDomain.Between(mutationRate.min, mutationRate.max));
            return new MetaOptimizationProblem<TCandidate, TSearchSpace, TProblem, PopulationState<TCandidate>>(problem, space.SearchSpace, space.Decode);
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
            var space = prototype.AsParameterSpace()
                .VaryBy("Creator", ParameterDomain.OneOf(creators))
                .VaryBy("Crossover", ParameterDomain.OneOf(crossovers))
                .VaryBy("Evaluator", ParameterDomain.OneOf(evaluators))
                .VaryBy("Interceptor", ParameterDomain.OneOf(interceptors))
                .VaryBy("Mutator", ParameterDomain.OneOf(mutators))
                .VaryBy("Strategy", ParameterDomain.OneOf(strategies))
                .VaryBy("Selector", ParameterDomain.OneOf(selectors))
                .VaryBy("PopulationSize", ParameterDomain.Between(populationSize.min, populationSize.max))
                .VaryBy("NumberOfChildren", ParameterDomain.Between(numberOfChildren.min, numberOfChildren.max));
            return new MetaOptimizationProblem<TCandidate, TSearchSpace, TProblem, PopulationState<TCandidate>>(problem, space.SearchSpace, space.Decode);
        }
    }
}
