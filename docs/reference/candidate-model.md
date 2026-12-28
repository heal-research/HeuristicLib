# Candidate model

Decide whether a value belongs to the candidate, its search strategy or the surrounding state. A tour affects the score, a step size affects the next move and an age can determine replacement.

The types for composite candidates and self-adaptation are in the Experimental package, whose API may change between prereleases.

## Three kinds of data

Two questions tell the data of a run apart. Do operators change the value? Does the problem evaluate it?

| Kind                | Example                                          | Changed by operators | Evaluated by the problem | Lives in                                                      |
| ------------------- | ------------------------------------------------ | -------------------- | ------------------------ | ------------------------------------------------------------- |
| Problem variables   | The tour and the packing of a traveling thief    | Yes                  | Yes                      | The problem's candidate                                       |
| Strategy parameters | The mutation step sizes of an evolution strategy | Yes                  | No                       | The algorithm's candidate, beside the problem's               |
| Bookkeeping         | The age of a population member                   | No                   | No                       | The algorithm's search state, or its candidate when inherited |

For examples, see [composite search spaces](/guide/fundamentals/search-spaces#composite-search-spaces), [self-adaptation](/guide/fundamentals/algorithms#self-adaptation) and [age layers](/guide/fundamentals/algorithms#age-layers).

## Problems, search spaces and operators

A problem has a search space, an evaluation and a direction for each objective. A search space says which values are candidates. It answers whether a value belongs to it, and it states **invariants**, properties that every member has, such as the length or the bounds of a vector.

Operators create, change and evaluate candidates. A creator makes new candidates, a mutator changes one, a crossover combines parents and an evaluator returns objective vectors. An operator should keep candidates inside the search space. That cannot be checked in general, so an operator declares a **contract**. The contract states what the operator ensures about its results and what it requires of its inputs. Validation compares it with the invariants of the search space. See [Validation and invariants](/guide/fundamentals/invariants-and-validation) for the check and [Declaring invariants](/extend/declaring-invariants) for the declarations.

An algorithm applies operators and evaluations. Its search state holds the evaluated candidates and whatever else it keeps per member or per run.

## Candidates made of parts

### Components

A traveling thief candidate is a tour and a packing. A candidate like this is **composite**, and its parts are its **components**. Its search space combines one search space per component and may add rules that relate them.

A component can be read and replaced, and it has its own search space inside the composite's search space. The usual component is a property of a record, such as the tour of a thief candidate. Such a pair of reading and replacing is known as a lens (Foster et al., 2007). A component behaves well when:

- reading it after a write returns the written value,
- writing back what was read changes nothing,
- a second write replaces the first, and
- its values are exactly the members of its search space.

A component can itself be composite. The engine of a car candidate is one component and has components of its own, such as its power. An operator can work on the whole engine or on its power alone.

A component need not be one property. A **virtual component** reads and writes values in several places. An example is the real-valued part of a candidate together with the step sizes that mutate it.

The candidate need not be a composite either. The first two positions of a plain vector can be a component, with the bounds of these positions as its search space.

### Operators on components

A **composite operator** works on the whole candidate. It has one **slot** for every component, and each slot holds an operator for the type of that component:

- A composite mutator mutates every component.
- A composite crossover crosses every component of the two parents.
- A composite creator creates every component and assembles the candidate.

`On` puts an operator in the slot of a component, as in `new SwapMutator().On(tour)`. A slot alone is not an operator, because it does not say what happens to the other components.

Each operator gets its own component of the original parents, so the order of the slots changes only the random numbers each one draws. That is the difference to a pipeline, where several mutators change the same candidate in turn and each one continues with the result of the one before.

Every component the search space lists needs exactly one slot. When you add a component to that list, validation rejects such a composite operator until you fill the slot of the new component. Adding a property to a record alone is not enough.

### Set only some slots

A mutator or crossover may work on some components only. Then state where the others come from:

| Call                       | The other components                                |
| -------------------------- | --------------------------------------------------- |
| `KeepOthers()`             | stay as they are, for a mutator                     |
| `OthersFromFirstParent()`  | come from the first parent                          |
| `OthersFromSecondParent()` | come from the second parent                         |
| `OthersFromRandomParent()` | all come from one parent, chosen at random          |
| `Others(op)`               | come from the result of `op` on the whole candidate |

`new SwapMutator().On(tour).KeepOthers()` changes the tour of a thief candidate and leaves the packing alone. To mutate one randomly chosen component per candidate, choose among such mutators with `ChoosePerItemOperator`.

The search space of a plain vector lists no components. A mutator or crossover on some of its positions therefore always needs one of these calls, which validation checks.

An operator that sets only some slots also accepts a component you add later. It keeps or copies the new component without telling you.

The calls without an argument work for any candidate type, because returning a parent needs no knowledge of it. A creator has no parents, so a composite creator always needs every slot.

### Independent components

The operator of each component draws its own random numbers. Two components with the same operator therefore still get independent values.

Combining works when each operator reads and writes only its own component and the components are **independent**: writing one never changes another. The properties of one record are independent. A virtual component and the properties it covers are not.

Validation checks an operator on a component against the search space of that component. When the operators of every component keep their values inside their search spaces, the composite operator keeps every component valid. The whole candidate is valid too, unless the composite search space has a rule across components.

[Execution resolution](/contributing/architecture/execution-resolution#operators-on-components) explains how a composite operator builds the operators in its slots.

### Rules across components

A composite search space may relate its components. The number of step sizes must be one or the length of the vector they mutate, and a packing may have to fit the tour. An operator on one component cannot keep such a rule, because it sees only its own component.

There are two ways out. When the rule depends only on the problem, derive the component's search space from the problem. Step sizes of a known length form an ordinary search space, and the rule disappears. Otherwise, use an operator on a component that covers both sides of the rule, or on the whole candidate.

## Evaluating one component

The problem evaluates whole candidates and may combine their components in any way. So in general a component has no quality of its own. The length of a thief's tour matters only together with the packing. A component has a quality of its own only when the evaluation adds up separate scores of the components, or combines them in another monotone way. Such an evaluation is **separable**.

To evaluate one component anyway, fix all other components, its **collaborators**, with a **context** candidate. A value of the component is then evaluated as the context candidate with that component replaced. This makes an ordinary problem over the component, the way cooperative coevolution evaluates a subcomponent (Potter and De Jong, 2000). Its search space is the component's, except for values that break a rule across components. Without a context, no value of the component can be evaluated.

A composite problem may also contain a problem of one component, such as the traveling salesman problem inside the traveling thief problem. Such an **auxiliary problem** has its own data and objective. Operators written for it work on the component and may use its objective as a guide. It agrees with the composite problem only when the evaluation is separable.

## Searching another representation

An algorithm may search other values than the problem's candidates. A **decoder** maps each candidate of the algorithm, a **genotype**, to a candidate of the problem. The algorithm then searches a derived problem: decode a genotype, then evaluate the decoded candidate.

| Representation           | The algorithm searches                   | The decoder returns             |
| ------------------------ | ---------------------------------------- | ------------------------------- |
| Random keys (Bean, 1994) | Real vectors with values from 0 to 1     | The permutation that sorts them |
| Self-adaptation          | A candidate with its strategy parameters | The candidate alone             |
| Binary coding            | Bit vectors                              | Real numbers                    |
| Grammatical evolution    | Integer vectors                          | A derivation through a grammar  |

`DecodedBy` turns a problem into the derived one, which any algorithm for the genotypes can search:

<<< ../../test/HeuristicLib.Tests.Docs/Reference/CandidateModelDocumentationSpecs.cs#decoded-problem{csharp}

This has four consequences:

- The decoder derives the algorithm's search space from the problem's, such as `n` keys for permutations of length `n`.
- Search states and results hold genotypes. `Decode` returns the problem's candidate.
- Many genotypes may decode to one candidate, such as key vectors with the same sort order. Caching by genotype misses those repeats, so cache by the decoded candidate.
- Decoding chains, because a decoded problem can be decoded again. A self-adaptive evolution strategy can search random keys for a permutation problem.

A `DecodingEvaluator` evaluates the decoded candidates with an evaluator of your choice. With a cache, the problem evaluates each permutation once:

<<< ../../test/HeuristicLib.Tests.Docs/Reference/CandidateModelDocumentationSpecs.cs#decoding-evaluator{csharp}

`algorithm.Decoded(decoder)` attaches the decoder to the algorithm instead, which then runs on the original problem. Use it to vary the decoder in a [parameter grid](/reference/glossary#parameter-grid).

To write a decoder, implement `IDecoder` as a record with two methods. `DeriveSearchSpace` returns the search space of the genotypes and `Decode` returns the candidate. A decoder that needs problem data, such as the durations of a schedule, names the problem type as its last type argument and receives the problem in `Decode`.

## Strategy parameters and self-adaptation

**Strategy parameters**, such as mutation step sizes, are changed by operators together with the **object parameters**, the problem's candidate. The problem never evaluates them (Beyer and Schwefel, 2002). A self-adaptive candidate holds both as two components, and its decoder returns the object parameters. So:

- operators for the problem's candidates work on the object parameters,
- operators for the type of the strategy parameters work on those, such as averaging the step sizes of two parents, and
- a mutator that first changes the step sizes and then mutates the object parameters with them works on the whole self-adaptive candidate.

In a composite problem the strategy parameters may belong to one component only, such as step sizes for the real-valued part of a mixed candidate. A virtual component then pairs that part with the strategy parameters, so the self-adaptive mutator for the part's type works on it.

Self-adaptation differs from [adaptation](/reference/glossary#adaptation). A self-adapted parameter belongs to each candidate and survives when its candidate is selected. An adapted parameter belongs to the run and changes by feedback, such as the success rule of `EvolutionStrategy<T>.MutationStrengthAdaptation` (Eiben et al., 1999). The step size and covariance matrix of [`CMAEvolutionStrategy`](/guide/fundamentals/algorithms#cma-es) are adapted too. They belong to the run and live in its search state.

## Bookkeeping

**Bookkeeping** is what an algorithm keeps per population member and no operator changes, such as age, birth generation, rank, crowding distance or lineage. Nothing searches, evaluates or constrains it. It comes in two sorts, which live in different places:

- **Derived** bookkeeping follows from the current population and its objective vectors, such as rank and crowding distance. It changes whenever the population does, so it lives in the algorithm's search state or is computed when needed.
- **Inherited** bookkeeping follows from the parents' bookkeeping, such as the birth generation, where an offspring's genetic material is as old as its oldest parent's (Hornby, 2006). It needs **provenance**, the knowledge of which members produced each offspring. So it travels with the candidate, in a record of the algorithm that pairs it with the problem's candidate. It then follows a member through selection and crossover with no extra mechanism. The algorithm sets it, and the problem's operators never see it.

`AlpsGeneticAlgorithm<T>` holds `AgedCandidate<T>` records, which pair the problem's candidate with its birth generation. Its selector works on the aged candidates, so each parent brings its birth generation along. Every other operator works on the problem's candidates, and the terminator and interceptor read the whole search state. A candidate's age is the generation of the search state minus its birth generation, so it grows by one every generation while the candidate stays the same.

## References

- Bean, J. C. (1994). [Genetic algorithms and random keys for sequencing and optimization](https://doi.org/10.1287/ijoc.6.2.154). ORSA Journal on Computing 6(2), 154–160.
- Beyer, H.-G. and Schwefel, H.-P. (2002). [Evolution strategies: A comprehensive introduction](https://doi.org/10.1023/A:1015059928466). Natural Computing 1(1), 3–52.
- Eiben, A. E., Hinterding, R. and Michalewicz, Z. (1999). [Parameter control in evolutionary algorithms](https://doi.org/10.1109/4235.771166). IEEE Transactions on Evolutionary Computation 3(2), 124–141.
- Foster, J. N., Greenwald, M. B., Moore, J. T., Pierce, B. C. and Schmitt, A. (2007). [Combinators for bidirectional tree transformations: A linguistic approach to the view-update problem](https://doi.org/10.1145/1232420.1232424). ACM Transactions on Programming Languages and Systems 29(3), article 17.
- Hornby, G. S. (2006). [ALPS: The age-layered population structure for reducing the problem of premature convergence](https://doi.org/10.1145/1143997.1144142). Proceedings of the 8th Annual Conference on Genetic and Evolutionary Computation, 815–822.
- Potter, M. A. and De Jong, K. A. (2000). [Cooperative coevolution: An architecture for evolving coadapted subcomponents](https://doi.org/10.1162/106365600568086). Evolutionary Computation 8(1), 1–29.
