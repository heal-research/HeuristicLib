# Unit test rework: trial specs, batch 2

Status on 2026-11-20: **prototype implemented and [validated on `dev`](unit-test-rework-plan.md#recheck-on-the-dev-merge).** This trial applies the [unit test rework plan](unit-test-rework-plan.md) to boundary tables, operator role contracts, test functions and algorithms. It follows the plan's section 2 framework and its [step procedure](unit-test-rework-plan.md#51-mutation-testing-with-strykernet). Batch 1 was the vector contract prototype and the `RandomCrossover.Bias` and `RandomExtensions.NextBool` boundary tables.

The [trial decisions](#trial-decisions) affect the later contracts. The table records which answers have been accepted.

## Ground rules

- Test code only. Production code under `src` does not change. A contract that an implementation fails is reported, not fixed; see [failures](#failures-and-exemptions).
- New tests go to `test/HeuristicLib.Tests`. Contract base classes live beside the tests of the code they cover, as `VectorContractTests` does; shared helpers live in `TestSupport`.
- Values follow the plan's section 2: one interior representative per class, b⁻, b and b⁺ at implemented thresholds, the `Boundaries` constants, NaN and the infinities assigned to a class, and a one-line partition comment above each table.
- Property tests use CsCheck generators, with at most the default iteration count; a contract fact runs in under one second per implementation.
- Compare the old and replacement tests in the same Stryker run before deleting replaced tests. Purely additive tests need a scoped Stryker run only where the spec asks for one.
- The [completeness guards](#g-completeness-guard) inspect public role declarations through the existing Roslyn source compilation.

## T1: boundary tables at further owners

Each table replaces the facts of the same rule in the owning test class. Run Stryker on the owning file with both old and new tests present, compare, then delete the old tests if no kill is lost.

| ID   | Owner                                                                                                                | Partition                                                                                                                                                        | Rows to include                                                                                                                                                                                                                  |
| ---- | -------------------------------------------------------------------------------------------------------------------- | ---------------------------------------------------------------------------------------------------------------------------------------------------------------- | -------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| T1.1 | `RandomExtensions.NextInt(low, high, inclusiveHigh)`                                                                 | `high <= low` returns `low`; otherwise `low + floor(draw * range)`, with `range` one larger when inclusive                                                       | `high = low - 1`, `high = low`, `high = low + 1` exclusive and inclusive, the draw 0 and `Boundaries.JustBelowOne`, and `int.MinValue` to `int.MaxValue` to show the `long` range does not overflow                              |
| T1.2 | `RandomExtensions.NextDouble(low, high)` and the remaining `NextBools` threshold fact                                | `high <= low` returns `low`; otherwise the draw scaled into `[low, high)`; `NextBools` applies the `NextBool` partition per element                              | `high` below, equal to and just above `low`; merge `NextBools_UnusualProbabilitiesUseThresholdSemantics` into one row per class, since the full table now belongs to `NextBool_FollowsItsPartition`                              |
| T1.3 | The index checks `ThrowIfNegative` and `ThrowIfGreaterThanOrEqual` in `RealVector` and `IntegerVector` `…At` methods | valid for `0 <= dimension < Count`, `ArgumentOutOfRangeException` otherwise                                                                                      | `-1`, `0`, `Count - 1`, `Count`, for each method that has the check. One theory per vector type with the method as a row is preferred to one per method                                                                          |
| T1.4 | `Permutation.Swap` and `Permutation.Invert` (lines 72–92 of `Permutation.cs`)                                        | valid for indices in `[0, Count)`, with the documented order requirement between `start` and `end`, if any                                                       | `-1`, `0`, `Count - 1`, `Count` for each index argument, and `start = end`, `start = end + 1` if the order is checked                                                                                                            |
| T1.5 | `RealVector.ClampAt(value, min, max, dimension)` and `RealVector.Clamp`                                              | below `min` returns `min`, within `[min, max]` returns the value, above `max` returns `max`; scalar and per-dimension bounds; NaN handling as the code documents | `min⁻`, `min`, `min⁺`, an interior value, `max⁻`, `max`, `max⁺`, NaN, and one row each for scalar and per-dimension bounds. Phase 0 found surviving `<` → `<=` mutants at the bound and uncovered `ValidateBounds` branches here |

If a partition is not documented in XML documentation or the existing test names, derive it from the code, state it in the partition comment, and list it under questions in the report.

## T2: role contracts every implementation inherits

### Design

One abstract generic contract class per operator role. Its facts are theories over the implementations of one encoding. Each encoding derives one class that supplies the search space, a problem, a candidate generator and the list of implementations:

```csharp
public abstract class MutatorContractTests<TCandidate, TSearchSpace, TProblem>
    where TSearchSpace : class, ISearchSpace<TCandidate>
    where TProblem : class, IProblem<TCandidate, TSearchSpace>
{
    protected abstract TSearchSpace SearchSpace { get; }
    protected abstract TProblem Problem { get; }
    protected abstract Gen<TCandidate> Members { get; }          // members of SearchSpace
    protected abstract IReadOnlyDictionary<string, Func<IOperator<Mutation, TCandidate>>> Implementations { get; }

    // Each fact is a [Theory] over the implementation names, supplied by the derived class through MemberData.
}

public sealed class RealVectorMutatorContractTests
    : MutatorContractTests<RealVector, BoundedRealVectorSearchSpace, TestFunctionProblem>
{
    public static TheoryData<string> Names => [.. Mutators.Keys];
    // "Gaussian" => () => new GaussianMutator(0.5, 0.1), "Polynomial" => () => new PolynomialMutator(), ...
}
```

Rows are the implementation names, which are serializable, so xUnit enumerates one test case per implementation and a failure names the operator. Bind the problem and resolve the executor with `ResolutionScope.Create().For<TCandidate, TSearchSpace, TProblem>(problem).Resolve(configuration)`. For selectors, construct the problem with the objective directions the case exercises. The xUnit v3 `MemberData` member must be on the derived class or reachable from it; choose the form that compiles cleanly and state it in the report.

Each implementation is configured with interior parameter values that exercise its work, such as a mutation rate of 0.5. Parameter boundaries belong to the owner's tables, not to the contract.

### Facts

Every fact holds for any implementation of the role. Facts marked "where declared" apply only when the implementation states the property.

| ID  | Role      | Fact                                                                                                                                                                                                          |
| --- | --------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| M1  | Mutator   | A batch of `n` parents gives `n` results, for `n` of 0, 1 and 3.                                                                                                                                              |
| M2  | Mutator   | The same seed gives the same results.                                                                                                                                                                         |
| M3  | Mutator   | Where declared through `IOperatorContract`, every invariant it ensures holds afterwards: `OperatorContractVerification.Verify` over CsCheck-generated members returns no violation.                           |
| M4  | Mutator   | Results are members of the search space. Implementations that do not ensure this by design are exempted with the reason; see [failures](#failures-and-exemptions).                                            |
| M5  | Mutator   | Parents are not changed. Trivial for immutable candidates; keep it only for encodings whose candidates are mutable.                                                                                           |
| C1  | Crossover | Each pair of parents gives one child, for 0, 1 and 3 pairs, through the role's batch method.                                                                                                                  |
| C2  | Crossover | The same seed gives the same children.                                                                                                                                                                        |
| C3  | Crossover | As M3, for the invariants it ensures.                                                                                                                                                                         |
| C4  | Crossover | Children are members of the search space, as M4.                                                                                                                                                              |
| C5  | Crossover | Where declared in the derived class's list of idempotent implementations, two equal parents give that parent. The implementer checks each operator's documentation and code before listing it.                |
| K1  | Creator   | A request for `n` candidates gives `n`, for `n` of 0, 1 and 5.                                                                                                                                                |
| K2  | Creator   | The same seed gives the same candidates.                                                                                                                                                                      |
| K3  | Creator   | Candidates are members of the search space, and M3 holds for the invariants it ensures.                                                                                                                       |
| S1  | Selector  | A request for `count` gives `count` selections, for `count` of 0, 1, the population size and, where allowed, more than the population size. Implementations that reject more than the population document it. |
| S2  | Selector  | Every selection is a member of the population.                                                                                                                                                                |
| S3  | Selector  | The same seed gives the same selections.                                                                                                                                                                      |
| S4  | Selector  | Where declared order-based, a strictly increasing transform of all objective values, such as `x ↦ x³ + x`, leaves the selections unchanged under the same seed. A property test over generated populations.   |
| S5  | Selector  | Where declared order-based, minimizing `f` and maximizing `−f` give the same selections under the same seed.                                                                                                  |

S4 and S5 are metamorphic relations: they need no expected values, and a selector that silently depends on objective magnitudes or on the direction's sign convention fails them. `ProportionalSelector` is value-based by design and is expected not to be declared order-based; confirm against its documentation.

### Instantiations

| Contract  | Encodings and implementations                                                                                                                                                                                                                                                           |
| --------- | --------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| Mutator   | RealVector: `GaussianMutator`, `PolynomialMutator`. IntegerVector: `RoundedNormalMutator`, `UniformMutator`. BoolVector: `BitFlipMutator`, `BitSwapMutator`. Permutation: `InversionMutator`, `SwapMutator`.                                                                            |
| Crossover | RealVector: `UniformArithmeticCrossover`, `SimulatedBinaryCrossover`, `SinglePointCrossover`. IntegerVector: `DiscreteCrossover`, `SinglePointCrossover` and the `Rounded*` crossovers. BoolVector: `BitUniformCrossover`. Permutation: `EdgeRecombinationCrossover`, `OrderCrossover`. |
| Creator   | RealVector: `NormalDistributedCreator`, `UniformDistributedCreator`. IntegerVector: both creators. BoolVector: `RandomBoolVectorCreator`. Permutation: `RandomPermutationCreator`.                                                                                                      |
| Selector  | One instantiation over a single-objective `int` population with all selectors in `Operators/Selectors` that apply to single-objective problems. `ParetoCrowdingTournamentSelector` and `GenderSpecificSelector` are left to the report as questions if they do not fit.                 |

The candidate-agnostic operators in `Operators` such as `NoChangeMutator`, `RandomCrossover` and `SelectFirstParentCrossover` may be added to each encoding's list where they need no child operators. Symbolic expression operators are out of scope for this batch.

The `FixedCardinalityBoolVectorSearchSpace` is a second BoolVector search space. Add it as a second derived class for the mutator and crossover contracts, so that M3 checks `BitSwapMutator`'s cardinality claim and M4 is expected to exempt `BitFlipMutator` there, as `BoolVectorOperatorTests.TheTwoMutators_DisagreeOnCardinality` documents.

### G: completeness guard

A contract only helps if new implementations join it. Each derived contract class has one fact that lists the exported, non-abstract types of the core assembly that implement the role for its candidate type in the `HEAL.HeuristicLib.Encodings.*` namespaces, and asserts that each is either constructed by an entry of `Implementations` or named in an exemption list with a reason. A failure names the missing type.

`OperatorContractGuard` uses the same Roslyn `SourceCompilation` as `RoleContractArityTests`. Each fixture keeps its explicit factories and exemptions. The creator, mutator and crossover guards inspect the encoding namespaces. The selector guard inspects `HEAL.HeuristicLib.Operators` for the declared selection role. A type with a candidate type parameter needs a fixture for the tested candidate or an exemption that explains its applicability limit.

### Failures and exemptions

When an implementation fails a fact, do not change production code and do not weaken the fact. Exempt the implementation from that fact through a per-fact exemption list in the derived class, with a comment giving the observed failure, and report it as a possible production defect. The developer decides whether the code or the contract is wrong.

### Replacement

The contract facts may make per-operator facts redundant, for example seeded-determinism or length checks in the encoding operator test classes. Do not delete them in this batch, except where the step procedure proves the replacement for one operator family chosen by the implementer; record which family and the comparison output.

## T3: test function contracts

`SingleObjectiveTestFunctionHelper` and `ZdtTestHelper` contain the same finite-difference gradient and vector comparison code. Merge them into one helper in `TestSupport`.

`SingleObjectiveTestFunctionContractTests<TFunction>`, instantiated for Sphere, Rastrigin, Griewank, Ackley and Rosenbrock, and for `ShiftedTestFunction`, `ScaledTestFunction` and `RotatedTestFunction` over Sphere and Rastrigin, with their gradient variants where they exist. The derived class supplies the function, its known optimum point and value, and whether it is symmetric under `x ↦ −x`.

| ID  | Fact                                                                                                                                                                                                                                                          |
| --- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| F1  | The optimum point evaluates to the optimum value, from a closed form or literature value stated in a comment, not from the implementation. For the shifted function the optimum moves to `−s`, since `ShiftedTestFunction` evaluates the base at `x + s`.     |
| F2  | The analytical gradient matches central differences at CsCheck-generated points inside `[Min, Max]^d`, for functions that implement `IGradientTestFunction`. Points within `1e-3` of a known non-differentiable point, such as Ackley's origin, are excluded. |
| F3  | The gradient is zero at the optimum, where the function is differentiable there.                                                                                                                                                                              |
| F4  | Evaluation is finite at generated points inside the domain and at its corners.                                                                                                                                                                                |
| F5  | Where declared symmetric, `f(x) = f(−x)` at generated points.                                                                                                                                                                                                 |
| F6  | For the meta-functions, the metamorphic relations of plan step 2.5: shifting by `s` equals evaluating the base at `x + s`, the convention of `ShiftedTestFunction`; an identity rotation and unit scaling reduce to the base function.                        |

`ZdtContractTests<TZdt> where TZdt : Zdt`, instantiated for each ZDT function that derives from `Zdt`:

| ID  | Fact                                                                                                                                                                                                                         |
| --- | ---------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| Z1  | On the Pareto set, where `g = 1`, the objectives satisfy the documented front: `f2 = 1 − √f1` for ZDT1 and ZDT4, `f2 = 1 − f1²` for ZDT2 and ZDT6, and `f2 = 1 − √f1 − f1 sin(10π f1)` for ZDT3. Generate `x1` with CsCheck. |
| Z2  | Both gradients match central differences at generated interior points, as F2.                                                                                                                                                |
| Z3  | Both objectives are finite over the domain.                                                                                                                                                                                  |

Check ZDT5 and ZDT6 against their definitions before listing them; leave ZDT5 out if it does not derive from `Zdt` or is not real-valued. The per-function facts that the contract replaces, such as each `EvaluateGradient_ShouldMatchFiniteDifferences`, are deleted when the step procedure proves it, with Stryker scoped to `Problems/TestFunctions/**`.

## T4: algorithm tests

### Algorithm contract

`IterativeAlgorithmContractTests<TCandidate, TSearchSpace, TProblem, TState>`, an abstract base whose derived classes supply a configured algorithm and a problem. Instantiated for `GeneticAlgorithm`, `EvolutionStrategy` with each `EvolutionStrategyType`, `NSGA2` and `HillClimber`. Configurations are small, such as population 6 and 5 generations on Sphere with dimension 3, or ZDT1 with dimension 5 for NSGA2, so that each fact runs in well under a second.

| ID  | Fact                                                                                                                     |
| --- | ------------------------------------------------------------------------------------------------------------------------ |
| A1  | Two runs with the same seed yield the same sequence of states, compared by candidates and objective vectors.             |
| A2  | `RunToCompletion` returns the same final state as the last state of `RunStreaming` with the same seed.                   |
| A3  | Every candidate of every yielded state is a member of the problem's search space.                                        |
| A4  | Population-based algorithms yield states with the configured population size; check what each algorithm documents first. |

`GeneticAlgorithmSolvingTests.RunToCompletion_ReturnsPopulationWithinProblemSearchSpace` and `RunToCompletion_ReturnsSameFinalStateAsRunStreamingLastState` were compared with A2 to A4 in Stryker, scoped to `Algorithms/Evolutionary/GeneticAlgorithm.cs` and `Algorithms/BaseClasses/**`. Keep both tests. The comparison on `09827092` confirmed that they still catch two mutations in the branch that bypasses mutation.

### Algorithm-specific oracles

| ID  | Algorithm                                              | Fact                                                                                                                                                                                                                                          |
| --- | ------------------------------------------------------ | --------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| A5  | `GeneticAlgorithm` with `Elites` ≥ 1                   | The best objective value never gets worse from one state to the next. With `Elites = 0` the test does not assert it.                                                                                                                          |
| A6  | `EvolutionStrategy`, plus strategy                     | As A5. The comma strategy is not asserted.                                                                                                                                                                                                    |
| A7  | `HillClimber`                                          | Every yielded state is better than the previous one in the configured direction, as its documentation describes; check whether it yields strict improvements only.                                                                            |
| A8  | `GeneticAlgorithm`, `HillClimber`                      | Metamorphic: minimizing `f` and maximizing `−f` with an order-based selector and the same seed visit the same candidates. Use `FuncProblem` or a problem type that allows the direction to be chosen.                                         |
| A9  | `GeneticAlgorithm`, `EvolutionStrategy`, `HillClimber` | Convergence smoke test: on Sphere with dimension 3 and a fixed seed, the best value after a fixed budget is below a threshold. Set the threshold at least a factor of 10 above the observed value and record the observed value in a comment. |
| A10 | `NSGA2`                                                | Convergence smoke test: on ZDT1 with a fixed seed and budget, the mean distance of the final non-dominated set to the front `f2 = 1 − √f1` is below a threshold, set as in A9.                                                                |

A5 to A7 are monotonicity properties: they need no expected values and fail for a broken elitism or replacement. A8 checks that the objective direction is applied consistently through selection, replacement and elitism.

## Validation and reporting

- Build and test sequentially: the Release build, then the core suite. Run the whole solution once at the end with `--max-parallel-test-modules 1`. Run the whitespace and style format checks on the changed files.
- Scoped Stryker runs for T1 and the replacements in T2 to T4, compared using the [JSON reports](unit-test-rework-plan.md#appendix-b-reproducing-the-measurements).
- Record the results in a new subsection "Trial batch 2" of the plan's section 5.5 and add rows to its appendix A, in the style of the existing entries: case counts, line counts, mutants killed by old and new tests, and the suite duration.
- Report every exemption, every undocumented partition derived from code, every contract fact that could not be written as specified, and every possible production defect.

## Trial decisions

B-1 was accepted on 2026-11-20. The other answers remain recommendations from the prototype.

| ID  | Question                                                                                                              | Recommendation                                                                                                                                                     |
| --- | --------------------------------------------------------------------------------------------------------------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------ |
| B-1 | How do contract tests find every implementation of a role?                                                            | Keep explicit fixture lists and exemptions. Use one shared Roslyn test helper to check their completeness, as described in [G](#g-completeness-guard).             |
| B-2 | Is a contract organized per encoding with implementations as theory rows, or as one derived class per implementation? | Per encoding with theory rows. The search space, problem and generators are shared by an encoding's operators, and a new operator then costs one dictionary entry. |
| B-3 | Do contract facts replace per-operator facts across the suite?                                                        | Yes, in the later phase 2 steps, each proven by the step procedure. In this batch only one family per contract is replaced as a trial.                             |
| B-4 | Do implementations that fail a contract fact get exempted or fixed?                                                   | Exempted with a reason during the trial, and each reported for the developer to decide.                                                                            |
