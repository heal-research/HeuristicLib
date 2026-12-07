# Candidate model

Look up what a problem, a search space and an operator are, and which kinds of data a candidate or an algorithm carries. This page states the model behind HeuristicLib as definitions and the laws they obey. The [glossary](/reference/glossary) names the terms, and the [guide](/guide/) shows them at work.

## Problems, search spaces and operators

A **problem** `P = (X, f, d)` has a search space `X`, an evaluation `f : X → ℝᵐ` and objective directions `d`. A **search space** is a set of candidate values `X ⊆ T` of a candidate type `T`. It is described by its membership test and by **invariants**, predicates that every member satisfies.

An **operator** is a randomized map over candidates:

| Role      | Map                      |
| --------- | ------------------------ |
| Creator   | `Ω → Xⁿ`                 |
| Mutator   | `X × Ω → X`              |
| Crossover | `X × X × Ω → X`          |
| Evaluator | `Xⁿ × Ω → (ℝᵐ)ⁿ`, by `f` |

`Ω` stands for the random number generator. An operator is **valid for** `X` when it maps members of `X` to members of `X`. This property is called closure.

Closure cannot be checked in general, so operators declare a **contract** that approximates it. An operator ensures some invariants of its output and requires some invariants of its input. Validation compares the contract with the invariants the search space states. See [Validation and invariants](/guide/fundamentals/invariants-and-validation) for the check and [Declaring invariants](/extend/declaring-invariants) for the declarations.

An **algorithm** searches by applying operators and evaluations. Its search state holds evaluated candidates and whatever else it keeps per member or per run.

Every search space is the domain of a problem: the user's problem, or a problem derived from it. A space that nothing evaluates is not a search space.

## Composite candidates

### Components

A **composite** candidate type is isomorphic to a product `T ≅ T₁ × … × Tₖ`, such as a record, a tuple or a keyed map. Its search space is the product of the component spaces `X = X₁ × … × Xₖ`, possibly restricted by constraints across components.

A **component** `ℓ` identifies one factor by three functions. `get : T → Tᵢ` reads it, `set : T × Tᵢ → T` replaces it, and `space : 𝒳 → 𝒳ᵢ` finds its search space in the composite's search space. A pair of `get` and `set` is called a **lens** (Foster et al., 2007). A component is well behaved when it obeys these laws:

| Law    | Statement                                                                                  | Meaning                                                 |
| ------ | ------------------------------------------------------------------------------------------ | ------------------------------------------------------- |
| GetSet | `set(t, get(t)) = t`                                                                       | Writing back what was read changes nothing.             |
| SetGet | `get(set(t, v)) = v`                                                                       | A written value is read back.                           |
| SetSet | `set(set(t, v), w) = set(t, w)`                                                            | A later write replaces an earlier one.                  |
| Space  | `t ∈ X ⇒ get(t) ∈ space(X)`, and for a product `X`: `t ∈ X ∧ v ∈ space(X) ⇒ set(t, v) ∈ X` | The component's values are exactly its space's members. |

Components compose. `ℓ ; ℓ'` reaches a component of a component, and composition keeps the laws.

A component need not be a field. A **virtual component** reads and writes values spread over the candidate. An example is the real-valued part of a candidate together with the step sizes that mutate it. The laws are the only requirement.

### Independence and completeness

Two components are **independent** when writing one never changes the other: `get₁(set₂(t, v)) = get₁(t)`, and their writes commute. The fields of one record are independent. A virtual component and the fields it covers are not.

A set of components is **complete** when its components determine the candidate: candidates with equal components are equal. A complete set of independent components is an isomorphism with the product. Writing each component in turn reaches every tuple of component values, so a function `compose : T₁ × … × Tₖ → T` exists with `getᵢ(compose(v₁, …, vₖ)) = vᵢ`. Dependent components may determine a candidate while some tuples belong to no candidate.

### Operators on composite candidates

**Lifting** turns an operator on a component into an operator on the composite candidate:

- A mutator becomes `lift_ℓ(m)(t) = set(t, m(get(t)))`.
- A crossover becomes `lift_ℓ(x)(a, b) = set(a, x(get(a), get(b)))`. Every other component comes from the first parent.
- Creators combine. A creator for each component of a complete set creates the parts, and `compose` assembles them. One component cannot lift a creator, because nothing creates the rest.

The laws have these consequences:

1. **Lifting composes.** `lift_ℓ(m₂ ∘ m₁) = lift_ℓ(m₂) ∘ lift_ℓ(m₁)`, and `lift_{ℓ;ℓ'}(m) = lift_ℓ(lift_ℓ'(m))`. A pipeline of lifted operators means what it says.
2. **Independent operators commute.** Lifted deterministic operators on independent components give the same result in any order. Randomized ones do when each draws its own random numbers. When they share one stream, the order changes which numbers each draws, but not the distribution of the result.
3. **Crossovers combine.** Crossing with the lifted crossovers of a complete set of independent components in turn, each result being the next first parent, gives `compose(x₁(a₁, b₁), …, xₖ(aₖ, bₖ))`. Every component is the crossover of the parents' components. On dependent components the result depends on the order.
4. **Contracts lift.** An invariant `I` of `Xᵢ` lifts to the invariant `{t | I(get(t))}` of `X`. A lifted operator ensures the lifted invariants its own operator ensures. It keeps the invariants of every component independent of its own. When the operators of every component are valid, the composite operator is valid.

### Constraints across components

A composite search space may relate its components. The number of step sizes must be one or the length of the vector they mutate, and a packing may have to fit a tour. Such a constraint is no invariant of a single component, so a lifted operator cannot ensure it.

There are two remedies. When the constraint depends only on the problem, derive the component's search space from the problem. Step sizes of a known length form an ordinary component space, and the constraint disappears. Otherwise, operate on a component that covers both sides of the constraint, or on the whole candidate.

## Problems over composite candidates

A problem reads the components of its candidates however it needs. Its evaluation may combine them nonlinearly or ignore some of them.

An evaluation is **separable** over a set of components when `f(t) = ⊕ᵢ gᵢ(getᵢ(t))` for some evaluations `gᵢ` and a monotone combination `⊕`. Only then does a component have a quality of its own. In general it has none. The length of a tour in a traveling thief problem matters only together with the packing.

Fixing the other components, the **collaborators**, by a **context** candidate `c` turns the problem into a problem over one component: `f|c,ℓ(v) = f(set_ℓ(c, v))`, with search space `{v ∈ space_ℓ(X) | set_ℓ(c, v) ∈ X}`. That is `space_ℓ(X)` when `X` is a product. Constraints across components may exclude some values of the component's space. Cooperative coevolution evaluates a subcomponent this way (Potter and De Jong, 2000). The restriction is exact, but it needs a context. An operator that evaluates one component needs the context of the candidate it varies.

A composite problem may also contain problems of its components, such as the traveling salesman problem inside a traveling thief problem. Such an **auxiliary problem** has its own data and objective. It is not a restriction of `f`, but operators written for it work on the component and may use its objective as a surrogate. For a separable evaluation, auxiliary problems are exact.

## Representation maps

An algorithm may search another representation than the problem's. A **representation map**, also called a **decoder**, `δ : G → X` maps the algorithm's candidates in the search space `G` to the problem's candidates. The algorithm searches the **derived problem** `f ∘ δ` over `G`. In evolutionary computation, the candidates in `G` are **genotypes** and `δ` is the genotype–phenotype map.

| Representation                | `G`                                                 | `δ`                          |
| ----------------------------- | --------------------------------------------------- | ---------------------------- |
| Self-adaptation               | Object parameters with strategy parameters, `X × S` | Projection to `X`            |
| Random keys (Bean, 1994)      | `[0, 1]ⁿ`                                           | Sort order, a permutation    |
| Binary coding of real numbers | Bit vectors                                         | Fixed-point decoding         |
| Grammatical evolution         | Integer vectors                                     | Derivation through a grammar |

These rules follow:

- `G` derives from `X`. The map builds the algorithm's search space from the problem's, such as `n` keys for permutations of length `n`.
- Search states and results are over `G`, because the algorithm searches `G`. The problem's answer is `δ(g)`.
- Evaluation belongs to `X`. Counting, limiting, caching and analyzing evaluations concern `δ(g)`. Caching by `g` misses repeats when many genotypes map to one candidate, such as key vectors with one sort order.
- Maps compose. `δ₁ ∘ δ₂` serves, for example, a self-adaptive evolution strategy over random keys for a permutation problem.

## Strategy parameters and self-adaptation

**Strategy parameters**, such as mutation step sizes, are varied by operators together with the **object parameters**, the problem's candidate. The problem never evaluates them (Beyer and Schwefel, 2002). **Self-adaptation** is the representation map that projects a candidate with strategy parameters onto its object parameters. That projection is the `get` of a component, so:

- operators on `X` lift onto the object parameters,
- strategy parameters with a component space of their own take lifted operators as well, such as intermediate recombination of step sizes,
- **coupled** variation, which mutates the step sizes and then the object parameters with them, works on the whole candidate or on a virtual component that covers both.

For a composite problem, strategy parameters may serve one component only. A virtual component of that component's object parameters and their strategy parameters views each candidate as a self-adaptive candidate of that component.

Self-adaptation differs from [adaptation](/reference/glossary#adaptation). A self-adapted parameter belongs to each candidate and is selected through the candidate's quality. An adapted parameter belongs to the run and is changed by feedback, such as the success rule of `EvolutionStrategy<T>.MutationStrengthAdaptation` (Eiben, Hinterding and Michalewicz, 1999).

## Bookkeeping

**Bookkeeping** is what an algorithm keeps per population member and no operator varies, such as age, birth generation, rank, crowding distance or lineage. It is neither searched, nor evaluated, nor constrained. It has no search space and no problem, and it lives in the algorithm's search state. It comes in two sorts:

- **Derived** bookkeeping is a function of the current population and its objective vectors, such as rank and crowding distance.
- **Inherited** bookkeeping follows from the parents' bookkeeping, such as age, where an offspring's age is one more than its oldest parent's (Hornby, 2006). It needs **provenance**, the knowledge which members produced each offspring.

## Classification

Two questions decide where a value belongs: whether operators vary it, and whether the problem evaluates it.

| Kind                    | Varied by operators | Evaluated by the problem | Has a search space | Lives in                                         |
| ----------------------- | ------------------- | ------------------------ | ------------------ | ------------------------------------------------ |
| Problem variables       | Yes                 | Yes                      | Yes, `X`           | The problem's candidate                          |
| Strategy parameters     | Yes                 | No                       | Yes, part of `G`   | The algorithm's candidate, projected away by `δ` |
| Indirect representation | Yes                 | Through `δ`              | Yes, `G`           | The algorithm's candidate, decoded by `δ`        |
| Bookkeeping             | No                  | No                       | No                 | The algorithm's search state, per member         |

## References

- Bean, J. C. (1994). Genetic algorithms and random keys for sequencing and optimization. ORSA Journal on Computing 6(2).
- Beyer, H.-G. and Schwefel, H.-P. (2002). Evolution strategies: A comprehensive introduction. Natural Computing 1(1).
- Eiben, A. E., Hinterding, R. and Michalewicz, Z. (1999). Parameter control in evolutionary algorithms. IEEE Transactions on Evolutionary Computation 3(2).
- Foster, J. N., Greenwald, M. B., Moore, J. T., Pierce, B. C. and Schmitt, A. (2007). Combinators for bidirectional tree transformations: A linguistic approach to the view-update problem. ACM Transactions on Programming Languages and Systems 29(3).
- Hornby, G. S. (2006). ALPS: The age-layered population structure for reducing the problem of premature convergence. Proceedings of the Genetic and Evolutionary Computation Conference.
- Potter, M. A. and De Jong, K. A. (2000). Cooperative coevolution: An architecture for evolving coadapted subcomponents. Evolutionary Computation 8(1).
