# Composite representations: model, design and prototype

Review aid for the prototype on `feat/composite-representations`. Nothing is committed. The prototype lives in `HeuristicLib.Experimental` and its tests; `src/HeuristicLib` is unchanged.

[candidate-representation-spec.md](candidate-representation-spec.md) states the model and the requirements; [representation-design-evaluation.md](representation-design-evaluation.md) compares the first prototype, design A, with alternatives B to G. On 2026-12-06 B and C replaced A's self-adaptation and E added keyed composites. On 2026-12-07 keyed composites were removed again in favour of own records for named components and positional composites for unnamed ones; this document describes the result.

## Accepted model

Accepted on 2026-12-05, for now, to see whether it works out for HeuristicLib. Candidate data comes in three kinds:

1. **Problem variables.** The problem defines and evaluates them. A combination such as a tour plus a packing plan is still the candidate of one problem. It has a composite search space made of components, the problem decomposes it however it wants, and a component can be evaluated with its collaborators, the other components, held fixed (issue #16).
2. **Self-adaptive strategy parameters,** such as mutation step sizes. Operators vary them together with the object parameters, the problem's candidate, but no problem looks at them. They belong to the searched representation: an algorithm searches self-adaptive candidates on a derived problem that evaluates only the object parameters. Run results carry the self-adaptive candidate. Issue #63.
3. **Algorithm bookkeeping,** such as age, birth generation, layer, rank or crowding distance. Algorithm rules set it, no operator varies it, and only algorithm logic reads it. It is kept per population member in the algorithm's search state, never in the candidate, and needs no search space, problem or operator binding. ALPS age and layering belong to issue #17.

**Rule:** no search space exists without a problem that evaluates its candidates.

**Naming:** a piece of a composite candidate is a _component_. `ICandidateComponent` identifies one: it reads the component, replaces it and locates its search space. A component evaluated with fixed collaborators is a `ComponentProblem`. An algorithm searches another representation than the problem's through an `IDecoder` and the `DecodingAlgorithm` wrapper, which binds it to a `DecodedProblem`. Self-adaptation is the decoder that projects a `SelfAdaptiveCandidate<TObject, TStrategy>` onto its `ObjectParameters`; for mutation step sizes it is `StepSizeSelfAdaptation`. These replaced `ISelfAdaptation`, `SelfAdaptiveAlgorithm`, `SelfAdaptiveProblem` and `StepSizes` on 2026-12-06.

## Goal

A problem may define a composite candidate made of components, each with its own search space. Operators written for a component work on the composite unchanged. The problem evaluates the whole candidate, and any component can be evaluated with the other components held fixed. An algorithm may add self-adaptive strategy parameters to the problem's candidate; these are searched on a derived problem that ignores them. Bookkeeping such as age stays with the population member in the algorithm's state. No search space exists without a problem that evaluates its candidates.

## Background

- **Jenetics:** a genotype holds chromosomes of one gene type; values of mixed types come from `Codec.combine`, and a `Problem` is a fitness function plus a codec. A `Phenotype` holds the genotype, its birth generation and its fitness, and age is computed from the generation, never stored in the genotype.
- **Opt4J:** `CompositeGenotype<K, V>` holds genotypes under arbitrary keys and nests. **HeuristicLab 3.3:** `MultiEncoding` with named sub-encodings. **pymoo:** a dict of `Real`, `Integer`, `Choice` and `Binary` variables. **Nevergrad:** `Dict`, `Tuple` and `Instrumentation` containers.
- **Strategy parameters:** DEAP keeps them as an `individual.strategy` attribute; Nevergrad's `mutable_sigma` keeps σ on the parameter while the objective function receives only the value. Beyer and Schwefel (2002) separate object parameters from endogenous strategy parameters, and Eiben, Hinterding and Michalewicz (1999) call parameters self-adaptive when they are encoded in the representation and varied by the operators.
- **Bookkeeping:** MOEA Framework stores rank and crowding distance as solution attributes. Hornby (2006) defines ALPS age as a property of the individual, derived from its parents' ages.
- **Decomposition:** Potter and De Jong (2000) evaluate each subcomponent together with collaborators, the terms issue #16 uses.

## Status quo before the prototype

`HeuristicLib.Experimental` has `CompositeGenotype<T1, T2>` and `CompositeSearchSpace<T1, TS1, T2, TS2>` with three nested composite operators.

- **Arity and naming:** pairs only, positional `Part1`/`Part2`. Nesting doubles the type arguments at every level.
- **Own records:** not supported. A domain record has to be mapped to and from the pair.
- **Component operator binding:** binds to `NoProblem`, whose evaluation throws, through mutable fields on a record search space. A component operator cannot reach the composite problem's data.
- **Operator composition:** one hand-written creator, mutator and crossover per composite type, with a flag that reimplements `ChoosePerItem`. None of it composes with `PipelineMutator`, `ChoosePerItem` or nesting.
- **Contracts:** preflight works through each slot's `ChildExecution`, but the composite search space states no invariants, so validation never checks component operators.
- **Problems:** no per-component evaluation; the traveling thief decomposition spec hand-writes component problems with mutable collaborator properties.
- **Strategy parameters:** the evolution strategy has only the global 1/5 success rule, no per-candidate step sizes.
- **Bookkeeping:** ALPS keeps ages in a parallel `Ages` array that loses alignment with the members when elites are kept (#17).

## Design

### Composite candidates

Components are value strategies. `ICandidateComponent<TCompositeCandidate, TCompositeSearchSpace, TComponent, TComponentSearchSpace>` reads a component (`Get`), replaces it (`With`) and finds its search space inside the composite search space (`SearchSpace`). It is a lens implemented as a stateless record, so configurations holding components stay value-equal and serializable (developer guidelines § 4.8). Every composite mechanism is defined in terms of components, so generic pairs and user records share it.

Rejected:

- **Generic positional products as the mechanism.** Two type arguments per component, positional names, unwieldy nesting, and no domain records. Positional composites of two and three components stay as the convenience for unnamed components.
- **Keyed composites** (E, removed 2026-12-07). Keys of a name and two types are stringly typed: a misspelt or missing key only fails when the run is built, and the candidate type does not say which keys it has. Named components are properties of own records instead.
- **Deriving component search-space types from the runtime execution signature.** Needs `MakeGenericType`/`GetGenericArguments`, which developer guidelines § 3.7 rules out. This is why the space types appear statically in component types.

### Self-adaptive strategy parameters

Self-adaptation is one case of a decoder δ: G → X from the genotypes an algorithm searches to the problem's candidates (spec § 4). `IDecoder` derives the genotype search space from the problem's and decodes a genotype. `DecodingAlgorithm` wraps any `IAlgorithm<TGenotype, TState>` with a decoder and binds it to `DecodedProblem`, the derived problem that decodes a genotype and evaluates the decoded candidate on the problem. `DecodedProblem` holds only the problem and the decoder. The wrapped algorithm's evaluator evaluates genotypes; a `DecodingEvaluator` in that slot, which is opt-in, evaluates the decoded candidates with an evaluator of the problem's candidates instead, so caching, evaluation limits and analyzers see the problem's candidates. Decoders compose (`Then`), and random keys are a second decoder.

`SelfAdaptiveCandidate<TObject, TStrategy>` holds the object parameters and the strategy parameters as two independent components of `SelfAdaptiveSearchSpace`. `StepSizeSelfAdaptation` is the decoder for mutation step sizes: it derives the step-size space, one step size per position or one for all, from the adapted real-vector component, and hands out the components `ObjectParameters`, `StepSizes` and `Adapted`. `Adapted` is a virtual component, a `SelfAdaptivePart`, that views the adapted component with the step sizes as a real-vector self-adaptive candidate, so `LogNormalSelfAdaptiveMutator` lifts onto one component of a composite. The existing `EvolutionStrategy` runs unchanged. The names follow the literature's "self-adaptive" (Eiben, Hinterding and Michalewicz) and "object parameters" (Beyer and Schwefel), and "decoder" (Bean); a self-adaptation differs from the glossary's adaptation, which applies one runtime value for the whole run.

### Bookkeeping

Nothing in the candidate. The prototype's `Aged<T>`, `AgedSearchSpace` and age-typed ALPS selector are removed, and ALPS is back to its state before the prototype. Ordinary fitness-based selection within a layer needs no age; the layers and promotion need it, and they belong to #17.

## Resulting API

### Mixed representation from existing encodings

```csharp
var algorithm = GeneticAlgorithm.Create(
    creator: searchSpace.CombineCreators(new RandomPermutationCreator(), new RandomBoolVectorCreator()),
    crossover: CompositeCrossover.Create(
        new OrderCrossover().On(ThiefSpace.Part1),
        new BitUniformCrossover().On(ThiefSpace.Part2)),
    mutator: ChoosePerItem.Create(            // or CompositeMutator.Create to mutate every component
        new SwapMutator().On(ThiefSpace.Part1),
        new BitFlipMutator().On(ThiefSpace.Part2)));
```

`op.On(component)` lifts an operator on a component to the composite. A lifted mutator or crossover is an ordinary operator, so it composes with `PipelineMutator`, `ChoosePerItem`, `Named`, observation and budgets, and lifts again for nesting.

### Own records, named components and nesting

```csharp
sealed record Plan(Permutation Order, Machine Machine);
sealed record Machine(BoolVector Enabled, RealVector Speeds);

sealed record PlanSpace(PermutationSearchSpace Orders, MachineSpace Machines) : ICompositeSearchSpace<Plan>
{
    public static OrderComponent Order { get; } = new();
    public static MachineComponent Machine { get; } = new();
    public bool Contains(Plan plan) => Order.Contains(this, plan) && Machine.Contains(this, plan);
    public ValueArray<ICandidateInvariant<Plan>> Invariants => [.. Order.Invariants(this), .. Machine.Invariants(this)];
    public Plan Compose(ComponentValues<Plan> components) => new(components.Get(Order), components.Get(Machine));

    public sealed record OrderComponent : ICandidateComponent<Plan, PlanSpace, Permutation, PermutationSearchSpace>
    {
        public Permutation Get(Plan plan) => plan.Order;
        public Plan With(Plan plan, Permutation order) => plan with { Order = order };
        public PermutationSearchSpace SearchSpace(PlanSpace space) => space.Orders;
    }
    // MachineComponent likewise
}

creator: CompositeCreator.Create(
    new RandomPermutationCreator().On(PlanSpace.Order),
    CompositeCreator.Create(
        new RandomBoolVectorCreator().On(MachineSpace.Enabled),
        new UniformDistributedCreator().On(MachineSpace.Speeds)).On(PlanSpace.Machine)),
mutator: new GaussianMutator(1.0, 0.2).On(PlanSpace.Machine.Then(MachineSpace.Speeds)),
```

### Unnamed components by position

```csharp
var searchSpace = new CompositeSearchSpace<Permutation, PermutationSearchSpace, BoolVector, BoolVectorSearchSpace, RealVector, BoundedRealVectorSearchSpace>(
    new PermutationSearchSpace(6), new BoolVectorSearchSpace(4), new BoundedRealVectorSearchSpace(4, 0, 1));
creator: searchSpace.CombineCreators(new RandomPermutationCreator(), new RandomBoolVectorCreator(), new UniformDistributedCreator()),
mutator: searchSpace.CombineMutator(new SwapMutator(), new BitFlipMutator(), new GaussianMutator(0.1, 0.1)),
// in the problem: var (tour, packing, speeds) = candidate;
```

`CompositeCandidate` of two or three components identifies them by position (`Part1` to `Part3`), and its search space holds `SearchSpace1` to `SearchSpace3`. More components nest or, better, get an own record.

Two families of composition: `ComponentMutator`, `ComponentCrossover` and `ComponentCreator` put one operator on one component (`op.On(component)`); `CompositeMutator`, `CompositeCrossover` and `CompositeCreator` put one such operator on each component of the candidate. A composite operator needs exactly one operator for every component of its search space and none for another component, which is checked when its executor is built. `NoChangeMutator` or `SelectFirstParentCrossover` on a component leaves it as it is. `CompositeMutator` mutates the components in turn, as a `PipelineMutator` of them does. The lifted mutator and crossover are operators on the whole candidate, so one component alone is `op.On(component)`, and one random component per candidate is `ChoosePerItem` over lifted operators. A lifted creator is only an entry of `CompositeCreator`. Nested composites get nested composite operators, one per level.

### Problems: decomposition and evaluation in context

A problem over a composite reads its components directly (`var (tour, packing) = candidate;` or `plan.Machine.Speeds`). Component operators bind to `ComponentProblem`, which exposes the component's search space, the composite problem's objective and `CompositeProblem`, so problem-aware component operators reach the composite problem's data. `ComponentProblem.InContext(candidate)` fixes the collaborators and evaluates, which makes it an ordinary problem over the component:

```csharp
var packingProblem = new ComponentProblem<ThiefCandidate, ThiefSpace, BoolVector, BoolVectorSearchSpace>(problem, ThiefSpace.Part2).InContext(start);
packings.RunToCompletion(packingProblem, random);
```

### Self-adaptive strategy parameters

```csharp
// An unchanged ES over self-adaptive candidates; the sphere problem only sees RealVector.
var stepSizes = StepSizeSelfAdaptation.ForVectors();   // or ForVectors(stepSizePerPosition: false)
var es = EvolutionStrategy.Create(
        creator: CompositeCreator.Create(
            new UniformDistributedCreator().On(stepSizes.ObjectParameters),
            new ConstantVectorCreator(1.0).On(stepSizes.StepSizes)),
        mutator: new LogNormalSelfAdaptiveMutator(),
        crossover: CompositeCrossover.Create(
            new SinglePointCrossover().On(stepSizes.ObjectParameters),
            new UniformArithmeticCrossover().On(stepSizes.StepSizes)))
    .Decoded(stepSizes);   // IAlgorithm<RealVector, PopulationState<SelfAdaptiveCandidate<RealVector, RealVector>>>
es.RunToCompletion(new TestFunctionProblem(new SphereFunction(5)), random);

// Step sizes for the real-vector component of a mixed problem, with no own types.
var mixedStepSizes = StepSizeSelfAdaptation.For(MixedSpace.Part2);
mutator: PipelineMutator.Create(
    new SwapMutator().On(mixedStepSizes.ObjectParameters.Then(MixedSpace.Part1)),
    new LogNormalSelfAdaptiveMutator().On(mixedStepSizes.Adapted)),

// A real-vector GA on a permutation problem, and a self-adaptive ES through two composed decoders.
GeneticAlgorithm.Create(...).Decoded(RandomKeys.Instance);
GeneticAlgorithm.Create(..., evaluator: DecodingEvaluator.Create(RandomKeys.Instance, new CachingEvaluator<Permutation>(new ProblemEvaluator<Permutation>()))).Decoded(RandomKeys.Instance);
EvolutionStrategy.Create(...).Decoded(stepSizes.Then(RandomKeys.Instance));
```

The executable versions are in `test/HeuristicLib.Tests.ApiUsageSpecs/Genotypes`: `CompositeRepresentationSpecs.cs`, `SelfAdaptationSpecs.cs` and `DecoderSpecs.cs`. The self-adaptive ES reaches below `1e-4` on Sphere-5 within 150 generations, and its step sizes shrink below `0.1`. With a caching evaluator inside a decoding evaluator, a random-key run of 20 × 10 generations makes at most 24 problem evaluations.

## What the prototype adds and changes

New, all in `HeuristicLib.Experimental`:

- **Components** (`Encodings/Composite/ICandidateComponent.cs`): `ICandidateComponent` with its non-generic base, `NestedComponent` (`Then`) and `ComponentInvariant`, plus the helpers `Invariants(space)` and `Contains(space, composite)`.
- **Problem views:** `ComponentProblem` (composite → component, with `InContext`) and `DecodedProblem` (problem's candidates → genotypes).
- **Lifted operators:** `ComponentMutator`, `ComponentCrossover`, the `On(component)` extensions and the shared `ComponentOperation` helpers (child execution, binding, contract lifting).
- **Composition:** `CompositeMutator`, `CompositeCrossover`, `CompositeCreator` with `ICompositeSearchSpace<TCompositeCandidate>.Compose(ComponentValues)` and `ComponentCreator`.
- **Positional composites:** `CompositeCandidate<T1, T2, T3>` and its `CompositeSearchSpace`, next to the pair.
- **Decoders** (`Algorithms/Decoding`): `IDecoder`, `ComposedDecoder` (`Then`), `DecodedProblem`, the `DecodingAlgorithm` wrapper with its `Decoded(...)` extension, and the opt-in `DecodingEvaluator`. `RandomKeys` (`Encodings/Permutations`).
- **Self-adaptation** (`Algorithms/SelfAdaptation`): `SelfAdaptiveCandidate<TObject, TStrategy>`, `SelfAdaptiveSearchSpace` and `SelfAdaptivePart`. For real vectors (`Encodings/RealVectors`): `StepSizeSelfAdaptation`, `LogNormalSelfAdaptiveMutator` and `ConstantVectorCreator`. `WholeCandidate` (`Encodings/Composite`) lets a real-vector problem be its own adapted component.

Changed in the core library: **`Parameter.ChildSearchSpace`** and the default member `IParameter.ChildSearchSpace` state the search space a slot's children run over, as a `TypedSearchSpace` that carries the candidate type. `SearchConfigurationValidation` checks each child's subtree against it.

Changed: **`CompositeSearchSpace`** is reimplemented on components. It gains the static accessors `Part1`/`Part2`, `Compose` and lifted invariants. The nested creator, mutator and crossover records and the `NoProblem` fields are gone; `CombineCreators`/`CombineMutator`/`CombineCrossover` return the general compositions. `CompositeGenotype` became `CompositeCandidate`, because it is a structure rather than a decoder's genotype, and the search space's properties became `SearchSpace1` and `SearchSpace2`. `DynamicRacingAlgorithm`, the meta-optimization code and their tests follow.

## Sharp edges and limitations

- **A component has no quality of its own.** `ComponentProblem.Evaluate` throws unless it is `InContext`, so a component operator that evaluates, such as a component-level refiner, does not work inside a composite. It is the accepted exception to the rule that a problem evaluates: operators on a component need a problem to bind to before any context exists (decided 2026-12-07).
- **Validation follows only declared search spaces.** `DecodingAlgorithm` declares the genotype space on its `Algorithm` slot with `ChildSearchSpace`, and every lifted operator declares its component's space, so validation checks a component operator against the space it runs over, nested and virtual components included. Lifted operators and the composite operators state no contract of their own. A meta-algorithm that resolves children over another space without declaring it, such as `DynamicRacingAlgorithm`, still skips their operators, as before.
- **Decoded runs evaluate genotypes unless configured otherwise.** Caching and analyzers see the problem's candidates only with a `DecodingEvaluator` in the wrapped algorithm's evaluator slot. Validation does not check the evaluator inside it against the problem's search space, which the genotype space does not determine. Its decoder must equal the decoding algorithm's, which is checked when the executor is built.
- **An invalid `MinimumStepSize` throws during validation.** NaN or positive infinity leave no step-size space to derive, so the derivation throws `InvalidOperationException`. Reporting invalid settings in preflight is #18.
- **Operators written for a concrete problem do not work on a component.** A component operator binds to `ComponentProblem`, so an operator written for `TravelingSalesmanProblem` cannot be lifted onto the tour of a problem that contains a TSP; resolution rejects it with a clear message. A problem-aware component operator binds to `ComponentProblem<…>` and has to cast `CompositeProblem` to reach the data.
- **Each lifted operator builds its own `ComponentProblem` object.** The scope keys executors by problem reference, so an explicitly shared component operator gets one executor per lifting site.
- **`CompositeCrossover` assumes independent components.** It chains its component crossovers with the running child as first parent, which equals crossing every component independently when the components are independent. It requires each component of the search space once but cannot detect overlapping virtual components, which a search space must not list together.
- **`IComponentCreator` is public but not implementable outside the assembly,** because its executor has an internal member. `ComponentCreator<…>` covers every component, so consumers never need to implement it, but the interface shape is a smell (developer guidelines § 3.3).
- **Search states of decoding algorithms are over the genotypes,** for example `PopulationState<SelfAdaptiveCandidate<RealVector, RealVector>>`. That keeps `initialState`, pause and resume working, but pipelining such an algorithm with one over the problem's candidate needs a state mapping.
- **Self-adaptive creation is spelled out.** A's `SelfAdaptiveCreator(creator, initialStepSize)` became `CompositeCreator.Create(creator.On(ObjectParameters), new ConstantVectorCreator(σ₀).On(StepSizes))`. It composes. `EvolutionStrategy.SelfAdaptive(initialStepSize)` spells it out once for the published self-adaptive evolution strategy.
- **A decoder sees the search space but no problem data.** Decoders that need problem data, such as schedule builders, would need operator-like binding.
- **`On(component)` means two things.** On a mutator or crossover it returns an operator; on a creator it returns a `ComponentCreator` binding that only `CompositeCreator` accepts.

## Evaluation against the goal

Probes beyond the specs, run on 2026-12-05:

- **Composition holds up.** Self-adaptation of only the real-valued component of a permutation plus real-vector problem needs no own types: `StepSizeSelfAdaptation.For(MixedSpace.Part2).Adapted` views the real component and the step sizes as a real-vector self-adaptive candidate, so `LogNormalSelfAdaptiveMutator` lifts onto it unchanged. With A it cost about 40 lines of candidate, search space and component records.
- **Configurations stay values.** Lifted operators over nested components compare and hash by value.
- **Gaps found:** validation inside decoding algorithms and problem-aware operators on components; see the sharp edges above and open questions 7 and 8. B's evaluator slot closed the analysis gap of self-adaptive runs, and F closed the validation gap.
- **Not covered:** bookkeeping (kind 3) has no mechanism yet; ALPS age stays with #17.

## Open questions

1. **Where should the mechanism live?** Recommendation: move the component primitives (`ICandidateComponent`, `ComponentInvariant`, `ComponentProblem`, lifted operators, `CompositeCreator`/`CompositeCrossover`) to the core library. The requirements list mixed and composite representations as core, and the primitives touch no existing core contract.
2. ~~Keep the generic pair?~~ Decided 2026-12-07: keep positional composites of two and three components for unnamed components. Named components are properties of own records.
3. **Glossary entries.** Add _component_, _decoder_ and _self-adaptation_, the last contrasted with _adaptation_, once the design is stable (decided 2026-12-07). The reference page "Candidate model" already states the model.
4. ~~Close the evaluator gap for self-adaptation?~~ Decided 2026-12-06 with an evaluator slot on `DecodingAlgorithm`. Replaced 2026-12-07 by the opt-in `DecodingEvaluator`, because the slot put an executor inside a problem.
5. ~~Should validation follow inner executions?~~ Decided 2026-12-06: yes, through `Parameter.ChildSearchSpace`, which returns a `TypedSearchSpace` as `ChildExecution` returns an execution; built in this work. See the evaluation's decision 5.
6. **How does an algorithm find the bookkeeping of selected parents?** Selectors return evaluated candidates without positions, but ALPS derives an offspring's age from its parents. Options: document that selectors return elements of their input and map by reference, let selectors return positions, or choose an age rule that needs no parent ages. All 11 library selectors return elements of their input by reference (`BookkeepingProvenanceProbe`), which favors the first option. To decide in #17.
7. **Problem-aware operators on components.** Either keep the view (component operators bind to `ComponentProblem` and read `CompositeProblem`), or let a composite problem hand out a real problem per component, such as the TSP inside a traveling thief problem, so that operators written for that problem apply unchanged. Recommendation: keep the view until a problem-aware operator needs reuse; the second option adds a problem type to every component.
8. ~~Infer component problems?~~ Done: `problem.Component(component)` infers the type arguments.
