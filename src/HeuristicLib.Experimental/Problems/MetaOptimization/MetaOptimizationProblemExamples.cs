using HEAL.HeuristicLib.Algorithms;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.SearchSpaces;

namespace HEAL.HeuristicLib.Problems.MetaOptimization;

public static class MetaOptimizationProblemExamples
{
    public static MetaOptimizationProblem<TCandidate, TSearchSpace, TProblem, PopulationState<TCandidate>> GeneticAlgorithmMetaOptimizationProblem<TCandidate, TSearchSpace, TProblem>(
      this TProblem problem,
      IOperator<Creation, TCandidate>[] creators,
      IOperator<Crossover, TCandidate>[] crossovers,
      IOperator<Evaluation, TCandidate>[] evaluators,
      IOperator<Interception<PopulationState<TCandidate>>, TCandidate>[] interceptors,
      IOperator<Mutation, TCandidate>[] mutators,
      (int min, int max) elites,
      IOperator<Selection, TCandidate>[] selectors,
      (int min, int max) populationSize,
      (double min, double max) mutationRate)
        where TSearchSpace : class, ISearchSpace<TCandidate> where TProblem : class, IProblem<TCandidate, TSearchSpace> where TCandidate : class
    {
        var prototype = new GeneticAlgorithm<TCandidate>
        {
            Creator = creators[0],
            Crossover = crossovers[0],
            Mutator = mutators[0],
        };
        var space = TuningSpace.For(prototype)
            .Tune("Creator", creators)
            .Tune("Crossover", crossovers)
            .Tune("Evaluator", evaluators)
            .Tune("Interceptor", interceptors)
            .Tune("Mutator", mutators)
            .Tune("Elites", elites.min, elites.max)
            .Tune("Selector", selectors)
            .Tune("PopulationSize", populationSize.min, populationSize.max)
            .Tune("MutationRate", mutationRate.min, mutationRate.max);
        return new MetaOptimizationProblem<TCandidate, TSearchSpace, TProblem, PopulationState<TCandidate>>(problem, space.SearchSpace, space.Decode);
    }

    public static MetaOptimizationProblem<TCandidate, TSearchSpace, TProblem, PopulationState<TCandidate>> EvolutionStrategyMetaOptimizationProblem<TCandidate, TSearchSpace, TProblem>(
      this TProblem problem,
      IOperator<Creation, TCandidate>[] creators,
      IOperator<Crossover, TCandidate>[] crossovers,
      IOperator<Evaluation, TCandidate>[] evaluators,
      IOperator<Interception<PopulationState<TCandidate>>, TCandidate>[] interceptors,
      IOperator<Mutation, TCandidate>[] mutators,
      EvolutionStrategyType[] strategies,
      IOperator<Selection, TCandidate>[] selectors,
      (int min, int max) populationSize,
      (int min, int max) numberOfChildren)
        where TSearchSpace : class, ISearchSpace<TCandidate> where TProblem : class, IProblem<TCandidate, TSearchSpace> where TCandidate : class
    {
        var prototype = new EvolutionStrategy<TCandidate>
        {
            Creator = creators[0],
            Mutator = mutators[0],
        };
        var space = TuningSpace.For(prototype)
            .Tune("Creator", creators)
            .Tune("Crossover", crossovers)
            .Tune("Evaluator", evaluators)
            .Tune("Interceptor", interceptors)
            .Tune("Mutator", mutators)
            .Tune("Strategy", strategies)
            .Tune("Selector", selectors)
            .Tune("PopulationSize", populationSize.min, populationSize.max)
            .Tune("NumberOfChildren", numberOfChildren.min, numberOfChildren.max);
        return new MetaOptimizationProblem<TCandidate, TSearchSpace, TProblem, PopulationState<TCandidate>>(problem, space.SearchSpace, space.Decode);
    }
}
