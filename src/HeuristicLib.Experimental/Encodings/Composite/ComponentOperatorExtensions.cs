using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.SearchSpaces;

namespace HEAL.HeuristicLib.Encodings.Composite;

/// <summary>Lifts an operator on a component to an operator on the composite candidates containing it.</summary>
public static class ComponentOperatorExtensions
{
    extension<TComponent>(IOperator<Mutation, TComponent> mutator)
    {
        /// <summary>Returns a mutator of composite candidates that mutates <paramref name="component"/> with this mutator.</summary>
        public ComponentMutator<TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace> On<TCompositeCandidate, TCompositeSearchSpace, TComponentSearchSpace>(ICandidateComponent<TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace> component)
            where TCompositeSearchSpace : class, ISearchSpace<TCompositeCandidate>
            where TComponentSearchSpace : class, ISearchSpace<TComponent>
        {
            return new(component, mutator);
        }
    }

    extension<TComponent>(IOperator<Crossover, TComponent> crossover)
    {
        /// <summary>Returns a crossover of composite candidates that crosses <paramref name="component"/> with this crossover.</summary>
        public ComponentCrossover<TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace> On<TCompositeCandidate, TCompositeSearchSpace, TComponentSearchSpace>(ICandidateComponent<TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace> component)
            where TCompositeSearchSpace : class, ISearchSpace<TCompositeCandidate>
            where TComponentSearchSpace : class, ISearchSpace<TComponent>
        {
            return new(component, crossover);
        }
    }
}
