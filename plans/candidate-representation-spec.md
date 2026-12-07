# Candidate representations: model and specification

This document states what composite representations, strategy parameters and bookkeeping are, what laws they obey and what HeuristicLib must support. It judges designs and does not prescribe one; [composite-representations.md](composite-representations.md) holds the baseline prototype and [representation-design-evaluation.md](representation-design-evaluation.md) the comparison of designs. Issues #16, #63 and #17 hold the accepted decisions.

## 1. Basic model

A **problem** `P = (X, f, d)` has a search space `X`, an evaluation `f : X → ℝᵐ` and objective directions `d`. A search space is a set of candidate values `X ⊆ T` of a candidate type `T`, described by `Contains` and by **invariants**, predicates every member satisfies.

An **operator** is a randomized map: a creator `Ω → Xⁿ`, a mutator `X × Ω → X`, a crossover `X × X × Ω → X`. An operator is **valid for** `X` when it maps members of `X` to members of `X` (closure). Operator contracts approximate closure: an operator ensures some invariants of its output and requires some of its input, and validation compares them with the space's invariants.

An **algorithm** searches by applying operators and evaluations. Its search state holds evaluated candidates and whatever else it keeps per member or per run.

**Rule:** every search space is the domain of a problem: the user's problem, or a problem derived from it (§3.3, §4.1). A space nothing evaluates is not a search space.

## 2. Composite candidates

### 2.1 Products and components

A **composite** candidate type is isomorphic to a product `T ≅ T₁ × … × Tₖ`: a record, a tuple, a keyed map. Its search space is the product of the component spaces, `X = X₁ × … × Xₖ`, possibly restricted by cross-component constraints (§2.4).

A **component** `ℓᵢ` identifies one factor through three functions: `get : T → Tᵢ`, `set : T × Tᵢ → T` and `space : 𝒳 → 𝒳ᵢ`, which finds the component's search space in the composite's. In functional programming such a pair `(get, set)` is a **lens** (Foster et al. 2007). A component is well behaved when it obeys the lens laws:

| Law    | Statement                                                                                  | Meaning                                                |
| ------ | ------------------------------------------------------------------------------------------ | ------------------------------------------------------ |
| GetSet | `set(t, get(t)) = t`                                                                       | writing back what was read changes nothing             |
| SetGet | `get(set(t, v)) = v`                                                                       | a written value is read back                           |
| SetSet | `set(set(t, v), w) = set(t, w)`                                                            | a later write replaces an earlier one                  |
| Space  | `t ∈ X ⇒ get(t) ∈ space(X)`, and for a product `X`: `t ∈ X ∧ v ∈ space(X) ⇒ set(t, v) ∈ X` | the component's values are exactly its space's members |

Components **compose**: `ℓ ; ℓ'` reaches a component of a component, and composition preserves the laws.

A component need not be a field. A **virtual component** reads and writes values spread over the candidate, such as "the real-valued part together with the step sizes" of a self-adaptive candidate over a mixed problem (§4.3). The laws are the only requirement.

### 2.2 Independence and completeness

Two components are **independent** when writing one never changes the other: `get₁(set₂(t, v)) = get₁(t)`, and their writes commute. Fields of one record are independent; a virtual component and the fields it covers are not.

A set of components is **complete** when the candidate is determined by its components: a **compose** function `compose : T₁ × … × Tₖ → T` exists with `getᵢ(compose(v₁ … vₖ)) = vᵢ`. A complete set of independent components is exactly an isomorphism with the product.

### 2.3 Operators on composites

**Lifting** turns an operator on a component into an operator on the composite:

- mutator: `lift_ℓ(m)(t) = set(t, m(get(t)))`;
- crossover: `lift_ℓ(x)(a, b) = set(a, x(get(a), get(b)))`, so every other component comes from the first parent;
- creator: a creator per component of a complete set, combined with `compose`. A lone component cannot lift a creator because nothing creates the rest.

Consequences of the laws:

1. **Functoriality.** `lift_ℓ(m₂ ∘ m₁) = lift_ℓ(m₂) ∘ lift_ℓ(m₁)` (SetGet, SetSet) and `lift_{ℓ;ℓ'}(m) = lift_ℓ(lift_ℓ'(m))`. Lifting nests, and pipelines of lifted operators mean what they say.
2. **Commutation.** Lifted operators on independent components commute, so the order of a pipeline over different components does not matter.
3. **Product crossover.** Chaining lifted crossovers on a complete set of independent components, each with the previous child as first parent, yields `compose(x₁(a₁, b₁), …, xₖ(aₖ, bₖ))`: every component is the crossover of the parents' components. On dependent components the result depends on the order.
4. **Contracts lift.** An invariant `I` of `Xᵢ` lifts to `{t | I(get(t))}` of `X`. A lifted operator ensures the lifted invariants its child ensures and preserves the invariants of every component independent of its own. Closure of the composite follows from closure of each component's operators.

### 2.4 Cross-component constraints

A composite space may relate components: the number of step sizes must be 1 or the dimension of the object vector, a packing may have to fit the tour. Such a constraint is not an invariant of any single component, so lifted operators cannot ensure it and contract checks of components miss it.

Two remedies:

- **Fix the dependency at construction.** When the constraint depends only on the problem, not on the candidate, derive the component space from it: step sizes of length 1 or `n` form an ordinary component space once `n` is known. The dependent product becomes a plain product.
- **Operate on a component that covers both sides.** A virtual component spanning the related values, or an operator on the whole composite, can ensure the constraint. Coupled operators are of this kind (§4.2).

## 3. Problems over composites

### 3.1 Free decomposition

A problem over a composite reads its components however it needs: `f(t)` may use every component, combine them nonlinearly or ignore some. Supporting this needs nothing beyond typed access to components.

### 3.2 Separability

`f` is **separable** over a decomposition when `f(t) = ⊕ᵢ gᵢ(getᵢ(t))` for some component evaluations `gᵢ` and a monotone combination `⊕`. Only then does a component have a quality of its own. In general it does not: the quality of a tour in a traveling thief problem depends on the packing.

### 3.3 Restriction in context

Fixing the other components, the **collaborators**, by a context candidate `c` turns the composite problem into a problem over one component: `f|c,ℓ(v) = f(set_ℓ(c, v))`, with search space `space_ℓ(X)`. This is how cooperative coevolution evaluates a subcomponent (Potter and De Jong 2000). It is exact but needs a context.

**Context is per candidate, binding is per run.** An operator that evaluates a component, such as a local search on the tour, needs the restriction in the context of the candidate it is varying. HeuristicLib binds executors to one problem object when a run is constructed. A lifted operator therefore cannot hand its child an exact problem for each candidate; exact component-level evaluation inside variation is an operator on the composite. A restriction with a fixed context, as in coevolution, is an ordinary problem.

### 3.4 Auxiliary problems

A composite problem may contain problems of its components: a traveling thief problem contains a traveling salesman problem over the tour and a knapsack problem over the packing. An **auxiliary problem** `gᵢ` over `Xᵢ` has its own data and objective. It is not a restriction of `f`, but problem-aware operators written for it, such as a 2-opt using the distance matrix, are sound on the component: they use the auxiliary problem's data and, where they evaluate, its objective as a surrogate. For separable `f`, auxiliary problems are exact.

## 4. Representation maps

### 4.1 Algorithm candidates and problem candidates

An algorithm may search a different representation than the problem's. A **representation map** `δ : G → X` maps the algorithm's candidates, from search space `G`, to the problem's candidates. The algorithm searches the **derived problem** `f ∘ δ` on `G`, the pullback of `f` along `δ`. In evolutionary-algorithm terms, `G` holds genotypes and `δ` is the genotype–phenotype map or decoder. Examples:

| Representation          | `G`                                                 | `δ`                          |
| ----------------------- | --------------------------------------------------- | ---------------------------- |
| Self-adaptation         | object parameters with strategy parameters, `X × S` | projection to `X`            |
| Random keys (Bean 1994) | `[0, 1]ⁿ`                                           | sort order, a permutation    |
| Binary coding of reals  | bit vectors                                         | fixed-point decoding         |
| Grammatical evolution   | integer vectors                                     | derivation through a grammar |

Requirements that follow:

- `G` derives from `X`: the map knows how to build the algorithm's space from the problem's (`n` keys for permutations of length `n`, step sizes for an `n`-dimensional vector).
- States and results are over `G`, because that is what the algorithm searches. The problem's answer is `δ(g)`.
- **Evaluation belongs to `X`.** Everything that is about the problem's candidates (counting, limiting, caching and analysis of evaluations) should see `δ(g)`. Caching by `g` is wrong for many-to-one maps: candidates differing only in step sizes, or keys with one sort order, are the same problem candidate.
- Maps compose: `δ₁ ∘ δ₂`, such as a self-adaptive evolution strategy over random keys for a permutation problem.
- `δ` may need problem data (schedule builders in scheduling). A map that is a value strategy cannot hold run data; a map that needs the problem receives it like an operator does.

### 4.2 Self-adaptation

**Strategy parameters**, such as step sizes, are varied by operators together with the **object parameters**, the problem's candidate, but are never evaluated (Beyer and Schwefel 2002). Self-adaptation is the representation map whose `δ` is the projection onto the object parameters, which is the `get` of a component. Because `δ` is a component:

- operators on `X` lift onto the object parameters (crossover of the object vector);
- strategy parameters, given a component space of their own (§2.4), take lifted operators as well, such as intermediate recombination of step sizes;
- **coupled** variation, which mutates step sizes and then the object vector with them, works on the whole self-adaptive candidate, or on a virtual component covering both.

### 4.3 Self-adaptation of one component

For a composite problem, strategy parameters may serve one component only, such as step sizes for the real-valued part of a permutation and real-vector problem. The virtual component "real-valued object parameters with the step sizes" views each self-adaptive candidate as a real-vector self-adaptive candidate, so real-vector self-adaptive operators lift onto it unchanged.

## 5. Bookkeeping

**Bookkeeping** is what an algorithm keeps per population member and no operator varies: age, birth generation, layer, rank, crowding distance, lineage. It is not searched, not evaluated and not constrained, so it has no search space and no problem, and it lives in the algorithm's search state. Two sorts:

- **Derived** bookkeeping is a function of the current population and its objective vectors, such as rank and crowding distance. It needs no per-member storage beyond caching and no provenance.
- **Inherited** bookkeeping follows from the parents' bookkeeping, such as age (Hornby 2006: an offspring's age is one more than its oldest parent's) or lineage. It needs **provenance**: which members produced each offspring. The algorithm has provenance when it pairs parents and maps offspring positionally; it loses it when a selector returns candidates without their positions. #17 decides how.

## 6. Classification

| Kind                    | Varied by operators | Evaluated by the problem | Has a search space | Lives in                                         |
| ----------------------- | ------------------- | ------------------------ | ------------------ | ------------------------------------------------ |
| Problem variables       | yes                 | yes                      | yes, `X`           | the problem's candidate                          |
| Strategy parameters     | yes                 | no                       | yes, part of `G`   | the algorithm's candidate, projected away by `δ` |
| Indirect representation | yes                 | through `δ`              | yes, `G`           | the algorithm's candidate, decoded by `δ`        |
| Bookkeeping             | no                  | no                       | no                 | the algorithm's search state, per member         |

The deciding questions are whether operators vary a value and whether the problem evaluates it. A value varied but not evaluated belongs to the algorithm's candidate and is removed by `δ`; a value neither varied nor evaluated is bookkeeping.

## 7. Requirements

Each requirement has acceptance scenarios that a design must run as executable specs.

| #   | Requirement                                                                                                                                                                                | Scenarios      |
| --- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------ | -------------- |
| R1  | Composite candidates of any product-shaped type: own records, a generic pair, an n-ary composite without own types. Components are values (equality, hashing, serialization).              | S1, S2, S12    |
| R2  | A composite search space is the product of its components' spaces; `Contains` and invariants follow from the components. Cross-component constraints are stated by the composite.          | S1, S2         |
| R3  | Operators lift along components and stay ordinary operators: they compose with pipelines, per-item choice, naming, observation and budgets, and they nest. Lifted contracts are validated. | S1, S2, S11    |
| R4  | Creation from a creator per component, given a complete decomposition.                                                                                                                     | S1, S2         |
| R5  | Componentwise crossover over independent components.                                                                                                                                       | S1, S2         |
| R6  | A problem evaluates a composite however it wants, with no extra protocol.                                                                                                                  | S1, S2         |
| R7  | A restriction in context is an ordinary problem over the component, created without spelling out type arguments.                                                                           | S3             |
| R8  | A problem-aware operator reaches the composite problem's data, and an operator written for an auxiliary problem works on its component.                                                    | S4             |
| R9  | An algorithm searches through a representation map: search space derived, results over `G`, evaluation, caching and analysis over `X`, maps compose.                                       | S5, S7, S8, S9 |
| R10 | Self-adaptation is a representation map with a projection; coupled operators, lifted object-parameter and strategy-parameter operators.                                                    | S5, S6, S10    |
| R11 | Bookkeeping stays in the algorithm's search state; derived bookkeeping needs no provenance, inherited bookkeeping does.                                                                    | #17            |
| R12 | Validation reaches operators on components and inside derived executions.                                                                                                                  | S11            |
| R13 | `src/HeuristicLib` changes as little as possible; new contracts touch no existing one.                                                                                                     | all            |
| R14 | Ceremony: a composite of own records costs little more than the records; no type arguments where inference can find them.                                                                  | S2, S3, S6     |

### Scenarios

- **S1 Mixed pair.** A genetic algorithm on a traveling thief problem over a permutation and a bit vector, with each component's own creator, crossover and mutator.
- **S2 Own nested records.** A plan of a job order and a machine record of enabled machines and speeds, with operators lifted through two levels.
- **S3 Coevolution step.** Optimize the packing with the tour fixed by a context candidate, with a stock genetic algorithm on bit vectors.
- **S4 Auxiliary problem.** A mutator written for `TravelingSalesmanProblem` mutates the tour of a problem that contains a TSP.
- **S5 Self-adaptive evolution strategy.** An unchanged evolution strategy with step-size self-adaptation on a real-vector test function.
- **S6 Self-adaptation of one component.** Step-size self-adaptation of the real-valued part of a permutation and real-vector problem, reusing the real-vector self-adaptive operators.
- **S7 Evaluation over `X`.** `BestSoFar` over the problem's candidate type, and caching by the problem's candidate, for a run through a representation map.
- **S8 Indirect representation.** A real-vector genetic algorithm on a traveling salesman problem through random keys.
- **S9 Composed maps.** A self-adaptive evolution strategy over random keys on a traveling salesman problem.
- **S10 Strategy recombination.** Intermediate recombination of step sizes, lifted onto the strategy parameters.
- **S11 Validation.** An operator that leaves its component's space is reported, also inside a run through a representation map over a composite problem.
- **S12 Laws.** Components obey GetSet, SetGet and SetSet; components of one record are independent; lifted configurations compare by value.

## 8. Rejected models

- **Bookkeeping in the candidate** (`Aged<T>` with its own search space): needs a search space no problem evaluates, and operators must carry values they do not vary.
- **Untyped composites as the only mechanism** (a dictionary of `object` values, as in pymoo or Opt4J): loses the static compatibility between candidates, search spaces and operators that the requirements ask for where practical. A typed n-ary composite on top of components is a different matter (R1).
- **Component search-space types from runtime execution signatures:** needs reflection over generic arguments (developer guidelines § 3.7).
- **Delegates as components** (`get`/`set` lambdas): configurations would lose value equality and serialization (developer guidelines § 4.8).

## References

- Bean, J. C. (1994). Genetic algorithms and random keys for sequencing and optimization. ORSA Journal on Computing 6(2), 154–160.
- Beyer, H.-G. and Schwefel, H.-P. (2002). Evolution strategies: a comprehensive introduction. Natural Computing 1(1), 3–52.
- Foster, J. N., Greenwald, M. B., Moore, J. T., Pierce, B. C. and Schmitt, A. (2007). Combinators for bidirectional tree transformations. ACM TOPLAS 29(3).
- Hornby, G. S. (2006). ALPS: the age-layered population structure for reducing the problem of premature convergence. GECCO 2006, 815–822.
- Potter, M. A. and De Jong, K. A. (2000). Cooperative coevolution: an architecture for evolving coadapted subcomponents. Evolutionary Computation 8(1), 1–29.
