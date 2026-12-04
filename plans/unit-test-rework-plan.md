# Unit test rework plan

Status on 2026-11-20: **Phase 0, the vector prototype and [trial batch 2](unit-test-rework-trial-specs.md) are implemented and [validated on `dev`](#recheck-on-the-dev-merge).** The developer accepted the recommendations in [Decisions](#6-decisions) on 2026-11-13, with D-T5 revised: reflection is generally avoided in tests but not categorically prohibited. The developer then asked for the [phase 0 recommendations](#decisions-raised-by-phase-0) to be built as a prototype first, with discussion later; only decisions that affect the whole system need settling up front. The audit below was measured on `8e22bee2` of the `unit-test-rework` branch.

## Goal

Reduce the number of unit tests and improve boundary coverage. Remove tests that exercise language features or duplicate a check already owned elsewhere. Merge inputs that exercise the same rule and preserve the boundary cases that distinguish different outcomes.

Measure the net change in discovered cases and test lines. Use [mutation testing](#51-mutation-testing-with-strykernet) to check that consolidations preserve coverage of the documented rules. Add a case when it covers a missing boundary that can expose a plausible defect.

### Non-goals

- The split into core, Experimental, scenario, API usage and documentation suites is settled ([test suite guide](../test/README.md), [backlog](developer-backlog.md) "revisit whether core and experimental unit tests should remain separate projects"). This plan does not reopen it.
- No production API changes. A step that seems to need one stops and returns to discussion.
- No public API is deleted because its tests are deleted. Tests are removed when they duplicate other tests or test the language, never because the member looks unused.
- Tests of code that a later accepted plan step removes are left alone, apart from changes needed to keep them compiling.
- The API usage specs and the documentation suite keep their purpose. They are audited only for reflection use in [step 3.4](#step-34-review-reflection-in-tests).

## 1. Test suite audit and findings

### 1.1 Baseline

Measured on `8e22bee2`. Files and lines count tracked `.cs` files. Discovered cases come from the xUnit v3 runner with theory pre-enumeration, see [appendix B](#appendix-b-reproducing-the-measurements). Times are from one local run of each suite's test executable.

| Project               |   Files |      Lines |  `[Fact]` | `[Theory]` | `[InlineData]` rows | Discovered cases |      Time |
| --------------------- | ------: | ---------: | --------: | ---------: | ------------------: | ---------------: | --------: |
| `Tests`               |     235 |     40,156 |     1,861 |        190 |                 678 |            2,812 |    16.1 s |
| `Tests.Experimental`  |      35 |      6,055 |       192 |         23 |                  58 |              256 |     0.7 s |
| `Tests.ApiUsageSpecs` |      31 |      6,892 |       212 |          4 |                   8 |              220 |     0.7 s |
| `Tests.Scenarios`     |      14 |      1,527 |        25 |          1 |                   2 |               27 |     9.1 s |
| `Tests.Docs`          |       5 |        912 |        19 |          0 |                   0 |               25 |     0.4 s |
| **Total**             | **320** | **55,542** | **2,309** |    **218** |             **746** |        **3,340** | **~27 s** |

Production code for comparison: 716 tracked `.cs` files and about 47,600 lines in `src`, of which the core assembly has 442 files and 31,773 lines and Experimental 265 files and about 14,700 lines.

Observations:

1. **The core suite is larger than the code it tests.** Core tests have 1.26 lines per core production line. Experimental tests have 0.41, so the imbalance is specific to the core suite.
2. **91.4 % of test methods are facts** (2,309 of 2,527). Facts are fine for single rules; the problem is families of facts with the same arrange/act/assert shape, listed in [1.2](#12-low-signal-areas).
3. **Runtime is not the problem.** The whole solution test run takes about half a minute. The cost is reading, reviewing and migrating tests when contracts change: the core simplification plan migrated dozens of tests by name in each phase. The rework optimises for maintenance and diagnostic value, not speed.
4. **The task brief's numbers are slightly stale.** It quoted 3,435 cases, 326 files and 38 `ResolutionScopeTests`; `8e22bee2` simplified resolution and left 16 cases in that class. Use the table above.

### 1.2 Low-signal areas

Categories:

- **L1, language and BCL behaviour.** The test passes as long as C# and the base class library work: `HashSet` and `Dictionary` lookup given correct `Equals`/`GetHashCode`, `GetHashCode` stability on an immutable instance, `this[Index]` forwarding to `ImmutableArray`, getter round trips of `init` properties.
- **L2, one implementation tested per caller type.** The behaviour lives in one shared member but is re-tested through each type that inherits or wraps it.
- **L3, redundant partition members.** Several rows or facts from the same equivalence class, while the decisive boundary values are missing.
- **L4, copied oracle.** The expected value is computed with the same formula the implementation uses, so a wrong formula passes.
- **L5, kitchen-sink tests.** One test checks several unrelated rules through a hand-rolled `Check` helper. Its failure does not name the broken rule.

| Area                                          | Location                                                                        |   Cases |  Lines | Category | Evidence                                                                                                                                                                                                                                                                                                                                                  |
| --------------------------------------------- | ------------------------------------------------------------------------------- | ------: | -----: | -------- | --------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| Vector broadcasting                           | `RealVectorTests`, `IntegerVectorTests`, `BoolVectorTests`, `VectorTests`       |      39 |   ~600 | L2       | All four classes call the static `Vector.AreBroadcastable`, `BroadcastLength` and `AreBroadcastableTo` of the non-generic `Vector` base (`src/HeuristicLib/Encodings/Vectors/Vector.cs`, about 50 lines). 17 + 9 + 9 + 4 tests cover one implementation.                                                                                                  |
| Vector equality and hashing                   | the four vector classes, `ValueArrayTests`                                      |      69 | ~1,100 | L1, L2   | `Equals`, `==`, `GetHashCode` delegate to `Vector<T>.HasSameElements` and `GetElementsHashCode`. Each class repeats reflexive, null, same elements, different length, different elements, transitive, hash equal, hash stable, `HashSet` contains, `HashSet` count, `Dictionary` key.                                                                     |
| Vector construction and indexing              | same                                                                            |      29 |   ~450 | L1, L2   | `Create` copies, `FromOwnedArray` takes ownership, `Count`/indexer/enumeration and `^1` indexing all live in `Vector<T>`; each is repeated per subclass.                                                                                                                                                                                                  |
| Implicit conversions and `ToString`           | same                                                                            |      16 |   ~200 | L1       | Conversion operators are one-line constructors.                                                                                                                                                                                                                                                                                                           |
| Composite configuration equality              | 9 `*ConfigurationEqualityTests` files under `Operators`                         |      95 |  1,497 | L2       | Each role re-tests that a composite's children compare by ordered structural equality: `WithSeparatelyBuiltEqualChildCollections_IsEqual`, `WithReorderedChild*_IsNotEqual`, `WithDifferentChildCount_IsNotEqual`, `WithDifferentConcurrency_IsNotEqual` and so on. The children are `ValueArray<T>`, whose equality `ValueArrayTests` already covers.    |
| Getter round trips of unconventional settings | `CrossoverParameterSemanticsTests`, `MutationParameterValidationTests`, similar |     ~30 |   ~300 | L1       | `new RandomCrossover<int> { Bias = value }.Bias.ShouldBe(value)` passes for any auto-property. The behavioural half of these tests, that the value is interpreted at run time, is the part with signal.                                                                                                                                                   |
| Rate partitions                               | `MutatorSelectionTests`, `AlpsMutationCompositionTests`                         | 18 + 17 |   ~250 | L3       | `MutationRate_MatchesExplicitAppliedAtRate_WithTheSameSeed` runs a complete GA or NSGA-II per row for 0.0, 0.35, 0.5, −0.25, NaN, −∞, 1.0, 1.5 and +∞. 0.35 and 0.5 share a class, −0.25 shares one with −∞, 1.5 with +∞, while the values next to 0 and 1 are absent. The rate rule itself is owned by `AppliedAtRate`, tested in `RoutedOperatorTests`. |
| Missing exact thresholds                      | `CrossoverParameterSemanticsTests`, `MutationParameterValidationTests`          |     n/a |    n/a | L3       | The class summary documents "a threshold at most zero … never applies, and a threshold of at least one always applies", but the rows use −0.1 and 1.1. The boundaries 0 and 1 and their neighbours, which decide `<` against `<=`, are untested.                                                                                                          |
| Test function oracles                         | `AckleyFunctionTests`, `Zdt1Tests`, `Zdt3Tests`, `Zdt4Tests`, `Zdt6Tests`       |       5 |    ~60 | L4       | `Evaluate_ShouldReturnExpectedValue_ForKnownPoint` re-implements the Ackley and ZDT formulas with `Math.Sqrt`, `Math.Cos` and `Math.Exp`. The finite-difference gradient checks in the same files are independent oracles and keep their value.                                                                                                           |
| Kitchen-sink tests                            | `OperatorOwnershipTests`, `OperatorLifecycleTests`                              |      14 |   ~600 | L5       | `OperatorOwnershipTests.PublicApi` checks names, stateless overrides, evaluation results, wrapper identity, shared private fields, optional resolution and `TryResolve` through one private `Check(bool, string)` helper.                                                                                                                                 |
| Weak assertions                               | spread                                                                          |      29 |    n/a | —        | Tests whose only assertions are `ShouldNotBeNull`, `ShouldBeOfType`, `ShouldBeAssignableTo`, `ShouldNotBeEmpty` or `Should.NotThrow`. Each needs review: some are compile-shape checks that belong in API usage specs, some are missing their real assertion.                                                                                             |

Together the L1 and L2 rows account for roughly 280 cases and 4,000 lines that exercise about a dozen shared implementations.

### 1.3 High-signal areas to keep and copy

These patterns are the model for new tests. The rework must not dilute them.

- **Differential oracles.** `MutationRate_MatchesExplicitAppliedAtRate_WithTheSameSeed` compares an algorithm setting with the explicit operator composition under one seed. `CountingAndBudgets_DoNotChangeASeededRun` proves that observation does not perturb a run. Both detect defects that no hand-chosen expected value would.
- **Complete expected graphs.** `Substitution_EqualsTheGraphWrittenByHand`, `Budget_EqualsTheGraphWrittenByHand` and `Counting_EqualsTheGraphWrittenByHandAndKeepsTheReceiversType` compare a whole substituted configuration with one written out by hand. One assertion covers placement, order and types.
- **Independent numeric oracles.** The finite-difference gradient checks for test functions, and the automatic differentiation verification theories in `ExpressionAdapterVerificationTests`.
- **Documented special-value semantics.** `WeightsFollowTheDocumentedUnusualValueSemantics` in `ChoosePerInvocationTests` and the `UsesNeverAndAlwaysSemantics` theories assign NaN and the infinities to explicit classes.
- **Diagnostic contracts.** Substitution and resolution errors are asserted by the routes and slots their messages name, as in `ShouldNameTheRoutes`.
- **Equivalence classes over operations.** `OperationBindingTests` runs each binding rule once per operation kind, 9 operations by 8 rules. The rows are distinct classes, not redundant points; only their readability needs work ([step 3.3](#step-33-make-operation-tables-readable)).

### 1.4 Execution tests are less coupled than assumed

The brief describes the 51 `SubstitutionTests` and the resolution tests as coupled to internal graph walkers. Measurement does not support that framing:

- The execution tests use public API: `Substitute`, `Substitution.Of`, `ResolutionScope`, `Sharing`, budgets and runs. The internal types that tests reach through `InternalsVisibleTo` are numeric internals such as `DifferentiableExpressionCompiler`, `OperationCatalog`, `LevenbergMarquardt` and `NumericParameterFitter`, which are legitimately unit-tested algorithms.
- Reference identity is part of the documented contract. A scope reuses an operator or algorithm executor for the same configuration and problem references. `Sharing` and `Substitution.Of(target, replace)` select by configuration reference ([execution resolution](../docs/contributing/architecture/execution-resolution.md)). The 19 `ShouldBeSameAs`/`ReferenceEquals` assertions in `SubstitutionTests`, such as `Substitution_CopiesOnlyThePathToWhatChanged`, therefore pin observable behaviour: a copied evaluator would silently stop sharing its executor for the same problem.
- 64 distinct test names are cited as decision evidence across 5 files under `plans/`, 60 of them in the core simplification plan. None is a vector, collection or configuration equality test, so phase 1 touches no cited test.

The execution area (376 cases, 6,451 lines in `Execution`) still benefits from consolidation, but by rule, not by deletion of identity checks. [Phase 3](#phase-3-execution-tests-by-documented-rule-and-language-boilerplate) handles it that way.

### 1.5 Rule conflicts found

- **Reflection in tests.** Seven test files use `System.Reflection` beyond `typeof` and `IsAssignableTo`: `RoleContractArityTests`, `SymbolicExpressionTests`, `BoundRoleResolutionTests`, `OperatorCompatibilityTests`, `OperatorStaticMethodGuidelineTests`, `OperatorTopologyTests` and `NoviceFrictionSpecs`. Reflection is generally avoided in logic and tests but not categorically prohibited ([D-T5](#6-decisions)). The backlog item "Authoring rules not yet enforced" said "Use reflection for compiled API shape", which made reflection the default; it now prefers compile-time checks and Roslyn.
- **Namespaces do not follow folders.** `Encodings/**` tests use `HEAL.HeuristicLib.Tests.Genotypes`, `Execution/**` uses `…ExecutionInfrastructure`. A step may move the files of a folder it reworks to the folder namespace ([P0-8](#decisions-raised-by-phase-0)). Moving `Encodings/**` to `HEAL.HeuristicLib.Tests.Encodings` breaks one reference in the core test project, `OperatorStaticMethodGuidelineTests.cs` line 94, which names `Encodings.IntegerVectors.NormalDistributedCreator` relative to the namespace and needs the full name. The other suites are separate assemblies and are not affected.

## 2. Boundary value and equivalence partitioning framework

Every new or reworked test of a parameter, threshold, length or numeric input follows this procedure. It is written for doubles and integers; collections use the structural rules in 2.4.

### 2.1 Partition the input domain by documented rule

Let the documented behaviour of an input $x \in D$ be a set of rules $R_1, \dots, R_k$. The equivalence classes $P_1, \dots, P_k$ partition $D$ so that every $x \in P_i$ is governed by rule $R_i$. Write the partition down before choosing values, in the theory's data or in a one-line comment above it:

```
// rate: never for NaN or rate <= 0; Bernoulli(rate) for 0 < rate < 1; always for rate >= 1
```

If the documentation does not say which class an input belongs to, the test cannot be written yet. Ask, or document the behaviour first. Special values are never left to "whatever the implementation does".

### 2.2 Select values

A test table **T** for an ordered domain must contain:

1. **One representative per class.** Exactly one interior value of each class, unless another value of that class witnesses a different rule, for instance a different random draw.
2. **Boundaries and their neighbours.** For every boundary $b$ between two classes, the values $b^-$, $b$ and $b^+$, where $b^\pm$ is the adjacent representable value: `Math.BitDecrement(b)` and `Math.BitIncrement(b)` for doubles, $b \pm 1$ for integers. A closed interval $[min, max]$ therefore gives the six points

   $$\{\, min - \varepsilon,\ min,\ min + \varepsilon,\ max - \varepsilon,\ max,\ max + \varepsilon \,\}$$

   with $\varepsilon$ the adjacent-value step. A fixed offset such as `1e-9` is not a boundary neighbour: it cannot distinguish `<` from `<=` near $b$ and it hides rounding defects.

3. **IEEE special values for every `double` input** without a documented exclusion: `NaN`, `+∞`, `−∞`. Add `-0.0` when the sign of zero can matter (division, `Math.Sign`, `Math.Atan2`, formatting), and `double.MaxValue` or `double.Epsilon` when overflow or underflow is plausible in the arithmetic. Each special value is assigned to a class in the partition comment.
4. **Integer extremes** where arithmetic on the input could overflow: `int.MaxValue`, `int.MinValue`.

The table must not contain:

5. **A second interior value of the same class** without a distinct rule. 0.35 next to 0.5 adds nothing.
6. **Several out-of-range values of the same class.** −0.25 next to −∞ adds nothing once $min - \varepsilon$ is present; −∞ stays because it is an IEEE special value.

### 2.3 Test the rule where it is owned

The complete table belongs to the unit that implements the rule. A composition that forwards the input, such as an algorithm's `MutationRate` that becomes `AppliedAtRate`, gets one row per class to prove the forwarding, not the full boundary table. The full table is cheap at the owner and expensive, slow and repetitive at every caller.

### 2.4 Structural boundaries for collections and lengths

- Lengths 0, 1 and 2. 1 is the broadcast scalar; 2 is the first length where order and pairs matter.
- The length rule's own boundaries: equal lengths, one side scalar, both scalar, mismatched non-scalar lengths, and empty against scalar.
- Ordering: reordered elements where order is contractual, duplicates where uniqueness is contractual (permutations).
- Ownership: mutation of the source after construction, for copying and owning factories, tested once on the shared base.

### 2.5 Randomness inside a class

When the rule is probabilistic, the interior class has its own boundary: the comparison of the draw against the parameter. Use a stub generator (`SequenceRandomNumberGenerator`) and test the draw equal to the parameter and the draw just below it. Statistical frequency checks belong to the owner's tests only and need a seeded generator, a stated tolerance and enough samples that the false-failure rate is negligible.

### 2.6 Shared constants and data

`InlineData` arguments must be constants, so `Math.BitDecrement(1.0)` cannot appear in them. Add `TestSupport/Boundaries.cs` to the core and Experimental unit projects:

```csharp
public static class Boundaries
{
    public const double JustAboveZero = double.Epsilon;          // Math.BitIncrement(0.0)
    public const double JustBelowZero = -double.Epsilon;
    public const double JustBelowOne = 0.99999999999999989;      // Math.BitDecrement(1.0)
    public const double JustAboveOne = 1.0000000000000002;       // Math.BitIncrement(1.0)
}
```

One test in the same folder asserts that each constant equals the `Math.BitIncrement` or `Math.BitDecrement` it stands for. Tables for intervals other than $[0, 1]$ use `TheoryData` built with `Math.BitIncrement`.

### 2.7 Worked example: mutation rate

Rule (owned by `AppliedAtRate`): never mutate for NaN or $rate \le 0$; mutate with probability $rate$ for $0 < rate < 1$; always mutate for $rate \ge 1$.

| Value           | Class     | Why it is in the table                                             |
| --------------- | --------- | ------------------------------------------------------------------ |
| `NaN`           | never     | IEEE special                                                       |
| `−∞`            | never     | IEEE special                                                       |
| `JustBelowZero` | never     | $min - \varepsilon$                                                |
| `0.0`           | never     | $min$, decides `<=` against `<`                                    |
| `JustAboveZero` | Bernoulli | $min + \varepsilon$                                                |
| `0.5`           | Bernoulli | the one interior representative, with draws 0.5 and just below 0.5 |
| `JustBelowOne`  | Bernoulli | $max - \varepsilon$                                                |
| `1.0`           | always    | $max$                                                              |
| `JustAboveOne`  | always    | $max + \varepsilon$                                                |
| `+∞`            | always    | IEEE special                                                       |

`RoutedOperatorTests` gets this table. `MutatorSelectionTests` and `AlpsMutationCompositionTests` keep their differential oracle with one row per class, NaN, 0.0, 0.5 and 1.0, for each algorithm: 8 complete runs instead of 18 in core, with stronger coverage at the owner.

## 3. Rework steps

Each step is one reviewable commit or a short series. Each step records its before and after numbers in [appendix A](#appendix-a-progress-record): discovered cases, test lines and the mutation score of the production files it targets.

### Phase 0: baseline and guardrails

Nothing is deleted before this phase is done.

Steps 0.1 to 0.4 ran as spikes on 2026-11-13. [Phase 0 results](#55-phase-0-results) records what they showed and the decisions they raise. Step 0.1 measured `Encodings/Vectors` and the four vector types; the other targets are measured at the start of the step that reworks them.

#### Step 0.1: mutation testing spike

Install Stryker.NET as a local tool and run it on the production files that phases 1 and 2 target: `Encodings/Vectors`, `Encodings/{Real,Integer,Bool}Vectors`, `Encodings/Permutations`, `Collections/ValueArray.cs`, the composite operator bases, and the crossover and mutator families. Record the per-file mutation score and the list of surviving mutants. See [5.1](#51-mutation-testing-with-strykernet) for the commands and the main risk, which is test-runner compatibility.

#### Step 0.2: property testing spike

Add CsCheck to `HeuristicLib.Tests` only, port one equality property and one permutation invariant, and confirm that seeds are reported on failure and that a fixed seed reproduces the run under `dotnet test`. See [5.2](#52-property-based-testing-with-cscheck).

#### Step 0.3: shared boundary constants

Add `TestSupport/Boundaries.cs` and its self-check, [2.6](#26-shared-constants-and-data).

#### Step 0.4: citation map

List the 64 test names cited in `plans/` ([appendix B](#appendix-b-reproducing-the-measurements)). When a step renames, merges or deletes a cited test, it adds a row to [appendix C](#appendix-c-renamed-and-merged-tests) here. Historical plans are not edited.

### Phase 1: vector and collection consolidation

#### Step 1.1: broadcasting once on `Vector`

Move the broadcasting coverage into `VectorTests` as two theories over lengths, one for `AreBroadcastable`/`AreBroadcastableTo` and one for `BroadcastLength`/`TryGetBroadcastLength`, with rows from [2.4](#24-structural-boundaries-for-collections-and-lengths): (0, 0), (0, 1), (1, 1), (1, n), (n, n), (n, m) with n ≠ m, both argument orders, the empty `others` span, and a scalar preceding mismatched lengths. Delete the 35 broadcasting tests in the three vector classes after checking that each calls `Vector`'s static members and not a type-specific overload.

Arithmetic, logic and comparison operators that broadcast stay in the type tests with one broadcasting row each, because each operator has its own loop.

#### Step 1.2: one vector contract, four instantiations

Replace the per-type equality, hashing, construction, ownership, indexing and enumeration facts with one abstract generic contract class beside `VectorTests` in `Encodings/Vectors` ([P0-7](#decisions-raised-by-phase-0)), instantiated per vector type. The prototype is `VectorContractTests.cs`; the sketch below shows its shape:

```csharp
public abstract class VectorContract<TVector, TElement>
    where TVector : Vector<TElement>, IEquatable<TVector>
{
    protected abstract TVector Create(params TElement[] elements);
    protected abstract TVector FromOwnedArray(TElement[] elements);
    protected abstract Gen<TElement[]> Elements { get; }      // valid element arrays, including empty
    protected abstract TElement Different(TElement element);   // a value unequal to element

    [Fact] public void Equality_IsReflexiveSymmetricAndHashConsistent() { /* property over Elements */ }
    [Fact] public void Equality_DistinguishesLengthAndEachPosition() { /* property: change one index, drop one element */ }
    [Fact] public void Operators_AgreeWithEquals() { /* == and != including null on either side */ }
    [Fact] public void Create_Copies_FromOwnedArray_TakesOwnership() { }
    [Fact] public void Indexing_AndEnumeration_FollowElementOrder() { /* includes one ^1 row */ }
}

public sealed class RealVectorContract : VectorContract<RealVector, double> { /* factories, NaN and -0.0 in Elements */ }
public sealed class IntegerVectorContract : VectorContract<IntegerVector, int> { }
public sealed class BoolVectorContract : VectorContract<BoolVector, bool> { }
public sealed class PermutationContract : VectorContract<Permutation, int> { /* Elements generates permutations */ }
```

xUnit discovers the base facts once per concrete class, so each type still reports its own failures. The equality properties must not re-implement element comparison with `SequenceEqual`, which is what `HasSameElements` does; they assert reflexivity, symmetry, equality with an independently built copy, inequality after changing one position or the length, and equal hashes for equal values.

Delete without replacement: `HashSet_ContainsEquivalent*`, `HashSet_AddEquivalent*`, `Dictionary_CanUseEquivalent*AsKey`, `GetHashCode_SameInstance_IsStable`, `Equals_IsTransitive` with three identical literals, and `ValueArrayTests.UsableAsDictionaryKey`. The BCL collections are correct when `Equals` and `GetHashCode` are; the hash-consistency property covers that.

Keep in the type tests what differs per type: `RealVector` NaN and `-0.0` equality semantics (one documented row), clamping, rounding and integer conversions with [boundary tables](#22-select-values), arithmetic with `NaN` and the infinities, `Permutation` validation as one partition theory (duplicate, negative, `n`, missing value, empty, valid), and the random permutation transformations.

`BoolVector` logic becomes one truth-table theory per operator family: `And`, `Or`, `Xor` over the four element pairs, plus one scalar broadcasting row and one mismatch row each. That replaces 15 facts.

Seven named permutation inputs now test both constructors, both `Create` overloads and `FromOwnedArray`. The table
caught all 12 mutations caught by the old construction cases. The shared vector contract now exercises pattern-based
iteration and `IEnumerable<T>` enumeration. The only reset-test mutation that it did not catch was a permutation
validation change caught directly by the new construction table. See `StrykerOutput/2026-11-30.07-50-18`.

The permutation search-space theories verify membership around empty, singleton and longer spaces, and retain the
integer conversion bounds at all three lengths. They caught the same mutation as the older facts in
`StrykerOutput/2026-11-30.15-28-01`. After removal, the replacement theories still caught that mutation and the
configured suite caught all four search-space mutations. See `StrykerOutput/2026-11-30.15-32-17`.

Integer and bounded real search-space cases now exercise scalar and per-position bounds independently. They
verify inclusive values, incompatible bound and candidate lengths, and nonfinite candidates in a finite real
space. The new rows caught all 31 mutations caught by the 23 superseded facts and eight more. The integer
conversion and reversed-bounds tests stay. Both sets reached the five real membership mutations that timed out
in `StrykerOutput/2026-11-30.15-37-28`. After removal, `StrykerOutput/2026-11-30.15-42-36` again recorded
55 detected mutations, one survivor and five timeouts. Two real membership mutations changed from detected to
timeout or vice versa. Both replacement membership theories caught the conjunction mutation in the first run.
The Release solution passed 4,012 tests with 53 skips, and solution whitespace verification passed.

Bool-vector search-space theories exercise membership and the published invariants on the same candidates.
They cover empty vectors, all-set and all-clear endpoints, and length mismatches even when cardinality matches.
The 19 rows caught all six mutations caught by the ten older facts, plus two more in the invariants, in
`StrykerOutput/2026-11-30.15-47-48`. Removing the negative-length check survived, and two minimum-cardinality
implication mutations were uncovered. Constructor tests now verify the invalid argument name, and a theory checks
implication to a smaller, equal and larger minimum. The Release core suite passed 3,447 tests with 52 skips.
After cleanup, `StrykerOutput/2026-11-30.15-51-44` recorded all 19 runnable mutations as detected, including
the three from the diagnostic and implication gaps.

The bounded real-vector membership cases now check the published length and bounds invariants on the same
candidates. The bounds implication theory covers both sides independently, including mixed scalar and
per-position requirements. The new cases caught all nine mutations from the two older invariant facts and
four more in the invariant implementations. A one-sided creator override passes the configuration check.
Sampling rejects an override that places even one coordinate outside the space. The pre-removal comparison in
`StrykerOutput/2026-11-30.15-55-56` also recorded five creator mutations detected by the new cases and eight
timeouts in bounded real-vector membership.

The post-removal run (`StrykerOutput/2026-11-30.15-59-54`) retained all 25 detected mutations from the original
scope, with the same eight membership timeouts. Adding the sampling extensions exposed four survivors.
Two required every coordinate to be invalid before rejecting a bound. Two discarded a configured bound
when sampling. The test cases now make exactly one coordinate invalid and use scripted draws to check the
result of either valid one-sided override. They caught all four survivors in
`StrykerOutput/2026-11-30.16-04-02`, which detected all 22 runnable sampling and creator mutations.
The Release solution passed 4,032 tests with 53 skips, and solution whitespace verification passed.

#### Step 1.3: `ValueArray`

`ValueArray<T>` is the primitive behind configuration equality and the rule that records hold no `IEnumerable`. Keep its structural cases (default against empty, nested arrays, null elements, a record holding a `ValueArray`, snapshot against no-copy conversions) and move its equality facts onto the same properties as step 1.2.

#### Step 1.4: composite configuration equality

Replace the 95 facts in the nine `*ConfigurationEqualityTests` files with:

1. One theory in `Operators/CompositeConfigurationEqualityTests.cs` over a `TheoryData` of composite factories, one entry per role and composite kind. Each row checks: separately built equal composites are equal with equal hashes; reordered children, a different child and a different child count are unequal; the children are snapshotted from a mutable source. Per-role coverage stays, written once.
2. Weight equality once per generic choice type, plus the role-specific facts for concurrency settings, the child selector of a selection-based composite and iteration counts.
3. Delete the `Exposes*` getter checks; the equality rows already read the children.

If the developer wants the "no `IEnumerable` in records" rule enforced rather than sampled, that is an analyzer and a separate decision, [D-T6](#6-decisions).

**Phase 1 estimate:** about 300 cases and 3,600 lines become about 130 cases and 1,400 lines. The mutation score of the targeted files must not fall.

The first part of step 1.4 replaces 14 facts for mutation, refinement, interception and termination with six theory
rows. The theory checks snapshotting and ordered child equality. The same Stryker 5.1.0 run found both sets killed
the same two mutants. The full suite killed 12 of the 14 tested mutants, with no timeouts or runtime errors.
The report is in the core test project's ignored `StrykerOutput/2026-11-29.23-57-26` directory.

The second part extends step 1.4 to creation, crossover, evaluation, selection and replacement. It replaces 22
facts with nine rows, leaving 15 rows across all nine roles. The 22 facts and the nine replacement rows caught
the same two mutants in one Stryker 5.1.0 run. The full suite killed 13 of the 15 tested mutants, with no timeouts
or runtime errors. The report is in `StrykerOutput/2026-11-30.00-07-12` in the core test project.

The weighted-choice snapshot tests now check equal weights and hashes, reordered weights, and omitted versus
explicit uniform weights once for each generic choice type. This removed nine facts across the routing and
role-specific suites. The combined routing and equality reductions removed 19 cases and 123 lines of test code.

### Phase 2: operator and algorithm parameter compression

#### Step 2.1: inventory documented parameter semantics

For each operator family under `Operators`, `Encodings/*/Crossovers`, `Encodings/*/Mutators`, `Encodings/*/Creators` and the selectors, list each numeric setting with its documented classes, taken from XML documentation and the existing class summaries of the parameter-semantics tests. Settings without documented classes are listed as questions for the developer, not guessed.

The threshold classes below follow [developer guidelines § 6.3](../docs/contributing/developer-guidelines.md#63-apply-the-documented-unusual-numeric-semantics)
wherever the setting is documented as a threshold. A deterministic draw immediately below or equal to an interior
rate distinguishes the strict comparison at the threshold.

| Owner and setting                                                                                                        | Documented classes                                                                                                                                                                                                                                                                                                                                                                                                                                                                                         |
| ------------------------------------------------------------------------------------------------------------------------ | ---------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| `RandomCrossover.Bias`                                                                                                   | Threshold chooses the first parent.                                                                                                                                                                                                                                                                                                                                                                                                                                                                        |
| `RoundedUniformArithmeticCrossover.Positions`                                                                            | A count or fraction selects the blended positions. `NextPositions` owns the count and fraction classes.                                                                                                                                                                                                                                                                                                                                                                                                    |
| Integer-vector `UniformMutator.Positions`, `GaussianMutator.Positions`                                                   | A count or fraction selects the mutated positions. `NextPositions` owns the count and fraction classes.                                                                                                                                                                                                                                                                                                                                                                                                    |
| `RandomBoolVectorCreator.SetProbability`, `BitFlipMutator.Positions`                                                     | Per-element probability, and a count or fraction of flipped positions. Unset positions target one flip on average.                                                                                                                                                                                                                                                                                                                                                                                         |
| `SubtreeCrossover.InternalNodeProbability`                                                                               | A non-null threshold prefers internal or terminal nodes. Null samples uniformly among all eligible nodes.                                                                                                                                                                                                                                                                                                                                                                                                  |
| `BalancedTreeCreator.Irregularity`, `EachLocalPerturbationTarget.Probability`                                            | Threshold allows an early terminal or selects a perturbation target, respectively.                                                                                                                                                                                                                                                                                                                                                                                                                         |
| `SelfAdaptiveSimulatedBinaryCrossover.ProbVar`, `.ProbExch`, `.ProbBin`                                                  | Independent thresholds gate a variable, exchange for the call, and the swap at a crossed variable, respectively.                                                                                                                                                                                                                                                                                                                                                                                           |
| `ChoosePerItem.Weights`, `ChoosePerBatch.Weights`, and `AppliedAtRate`                                                   | Empty weights select uniformly. Positive finite weights are relative. NaN and nonpositive weights are ineligible. Positive infinities take precedence. No eligible weight falls back to uniform. `AppliedAtRate` defines a common pair of weights for the operation and its pass-through choice. [Weighted alternatives](../docs/guide/fundamentals/operator-composition.md#weighted-alternatives), [Conditional application](../docs/guide/fundamentals/operator-composition.md#conditional-application). |
| `RoundedUniformArithmeticCrossover.Alpha`, real-vector `UniformArithmeticCrossover.Alpha`                                | Zero and one pick the second and first parent. Interior finite values interpolate. Exterior finite values extrapolate and the result is clamped.                                                                                                                                                                                                                                                                                                                                                           |
| `RoundedBlendAlphaCrossover.Alpha`, `RoundedBlendAlphaBetaCrossover.Alpha` and `.Beta`                                   | Zero adds no extension on the relevant side. Positive finite values extend the sample interval. Negative finite values narrow it. The asymmetric form extends the better side by alpha and the worse side by beta. The nonfinite XML remarks need a decision, below.                                                                                                                                                                                                                                       |
| `SimulatedBinaryCrossover.Contiguity`, `SelfAdaptiveSimulatedBinaryCrossover.Eta`                                        | Distribution indices with smaller values producing wider spread. XML describes expansion below zero and degeneration for nonfinite values. The self-adaptive form clamps to bounds.                                                                                                                                                                                                                                                                                                                        |
| `RoundedNormalMutator.Sigma`, both `NormalDistributedCreator.Sigmas`                                                     | Normal deviation mirrors the sample for negative values and uses IEEE arithmetic for nonfinite values. Rounded results use the bounded integer conversion rule. The corresponding creator `Means` set the normal sample centers.                                                                                                                                                                                                                                                                           |
| Real-vector `UniformDistributedCreator.Minimum` and `.Maximum`                                                           | Null takes the corresponding search-space bound. Ordered bounds sample the interval, and a collapsed or reversed interval returns its low end. The latter rule is per coordinate.                                                                                                                                                                                                                                                                                                                          |
| `FullTreeCreator.Depth`, `GrowTreeCreator.MaximumDepth`, `RampedHalfAndHalfTreeCreator.MinimumDepth` and `.MaximumDepth` | Explicit depths must be positive and feasible. The ramp also requires its minimum to precede or equal its maximum. Null uses the search-space maximum or deepest feasible full tree, as appropriate.                                                                                                                                                                                                                                                                                                       |
| `BalancedTreeCreator.RequestedLengthDistribution`, `ProbabilisticTreeCreator.RequestedLengthDistribution`                | A supplied distribution chooses the requested tree length. Null samples uniformly from the search-space length range.                                                                                                                                                                                                                                                                                                                                                                                      |
| `EliteSelector.Elites`, `ElitismReplacer.Elites`                                                                         | Nonpositive takes no elites. The request count caps the number taken.                                                                                                                                                                                                                                                                                                                                                                                                                                      |
| `DistinctParentPairsSelector.MaxAttempts`                                                                                | The limit bounds attempts for complete mate pairs. Remaining places use equal-vector pairs from the last attempt. [Specialized wrappers](../docs/guide/fundamentals/operator-composition.md#specialized-wrappers).                                                                                                                                                                                                                                                                                         |

#### Settings outside their intended range

The open contract questions recorded here earlier are answered by [D-T9](#6-decisions): a setting value never
throws. A finite value outside the intended range runs the ordinary formula, infinities follow IEEE arithmetic,
results are clamped to the bounds wherever the operator already clamps, and `NaN` disables the setting's effect.
A zero parental distance or a zero delta adds nothing for any setting, so `0 · ∞` never produces `NaN`.

[D-T12](#6-decisions) refines this into three tiers. Intended values run as documented. Unintended values with an
arguable behaviour get that behaviour: `IteratedRefiner.Iterations` of zero or less returns the candidates
unchanged, `CachingEvaluator.SizeLimit` below zero caches nothing, and `DistinctParentPairsSelector.MaxAttempts` of
zero or less selects once without retrying. Values for which no behaviour can be determined still throw:
`Retry.MaximumAttempts` and `RepeatingEvaluator.Repetitions` below one, a nonpositive `ExecutionConcurrency` limit,
experiment repetitions or trace interval, tree creator depths and lengths outside the search space, negative fitter
iterations and ZDT dimensions below the benchmark's minimum.

The migration added these settings after the inventory above. The developer accepted these outcomes on
2026-12-04, and each owner now has its boundary table. `Positions` settings forward to `NextPositions` and get one row per class.

| Owner and setting                                                                                                                                                            | Current behaviour                                                                                                                     | Proposed outcome                                                                                                                                                                                                                                                                                                                                                     |
| ---------------------------------------------------------------------------------------------------------------------------------------------------------------------------- | ------------------------------------------------------------------------------------------------------------------------------------- | -------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| Real-vector `BlendAlphaCrossover.Alpha`, `BlendAlphaBetaCrossover.Alpha` and `.Beta`; `RoundedBlendAlphaCrossover.Alpha`, `RoundedBlendAlphaBetaCrossover.Alpha` and `.Beta` | The real-vector forms throw for negative and non-finite values and for an overflowing interval. The rounded forms run the arithmetic. | Positive values extend the interval. Negative values narrow it, and an inverted interval is sampled between its swapped ends. Positive infinity extends that side to the bound. Negative infinity flips the side to the opposite bound. `NaN` adds no extension. An overflowing interval is cut at the bounds.                                                       |
| `UniformArithmeticCrossover.Alpha`, `RoundedUniformArithmeticCrossover.Alpha`                                                                                                | Finite values outside `[0, 1]` extrapolate and clamp. Infinities and `NaN` can produce `NaN`.                                         | Finite values are unchanged. Infinities move the child to the bound on the extrapolated side; equal parents stay unchanged. `NaN` keeps the first parent, as at an unselected position.                                                                                                                                                                              |
| `BreederGeneticAlgorithmMutator.SearchIntervalFactor`                                                                                                                        | Throws for negative and non-finite values.                                                                                            | Negative values mirror the step, which has a random sign anyway. Infinities move a selected position with a nonzero delta to a bound. `NaN` returns the parent without drawing, like zero.                                                                                                                                                                           |
| `NonUniformMutator.IterationDependency`                                                                                                                                      | Throws for negative and non-finite values.                                                                                            | Negative values enlarge later steps. Positive infinity allows a step only in the first iteration. `NaN` acts as zero: the step size does not depend on the iteration.                                                                                                                                                                                                |
| `NonUniformMutator.MaximumIterations`                                                                                                                                        | Throws for zero and negative values.                                                                                                  | Zero or less means the schedule is complete: parents return unchanged without drawing. Later iterations keep the end of the schedule, where HeuristicLab throws (D-T12).                                                                                                                                                                                             |
| `GaussianMutator.MutationStrength`                                                                                                                                           | Negative values mirror. `NaN` produces `NaN` positions.                                                                               | Negative values mirror, as before. Infinities move a selected position to the bound on the side of its normal sample. `NaN` leaves the positions unchanged.                                                                                                                                                                                                          |
| `PolynomialMutator.Eta`, `SimulatedBinaryCrossover.Contiguity`, `SelfAdaptiveSimulatedBinaryCrossover.Eta`                                                                   | Run the arithmetic; `NaN` and the singularity at `-1` are untested.                                                                   | Values below `-1` continue the formulas. At `-1` the SBX spread is zero or infinite by the draw, and the polynomial distribution is one, so the parent stays; beside `-1` the step is ill-conditioned but stays finite. Infinite results are clamped where the operator clamps; plain SBX stays unclamped as documented. Positive infinity and `NaN` mean no spread. |
| `NPointCrossover.NumberOfPoints`                                                                                                                                             | Throws for zero, negative and above the parent length.                                                                                | A count clamped to `[0, length]`, as `Positions` counts: zero or less copies the first parent without drawing, and above the length cuts at every position.                                                                                                                                                                                                          |
| `TournamentSelector.TournamentSize`, `ParetoCrowdingTournamentSelector.TournamentSize`                                                                                       | Zero returns null entries; negative values throw from an array allocation.                                                            | Sizes below one act as one: a uniform random pick. Participants are drawn one at a time, so a huge size allocates nothing.                                                                                                                                                                                                                                           |
| `GeneralizedRankSelector.Pressure`                                                                                                                                           | Runs the arithmetic.                                                                                                                  | Larger values favour better ranks. Zero and both infinities always pick the best, and a pressure just above zero saturates at the worst rank. `NaN` acts as one. One is uniform over all ranks: the scale uses the population size plus one, which fixes the HeuristicLab port's unreachable worst rank (D-T12).                                                     |

#### Step 2.2: boundary tables at the owner

Rewrite the parameter theories with [2.2](#22-select-values) tables. For `CrossoverParameterSemanticsTests` and `MutationParameterValidationTests` this adds 0.0, 1.0 and their neighbours, removes duplicated out-of-range rows, and merges each `*_PreserveUnconventionalValues` getter round trip into the behavioural theory of the same setting, keeping only "construction does not throw".

The threshold cases for rounded uniform arithmetic crossover, uniform mutation and Gaussian mutation now cover zero,
one, their immediate neighbours, NaN, infinities and equality with an interior draw. Since the operator migration, these
settings are `Positions` values, and `RandomExtensionsTests` holds the count and fraction table of `NextPositions`. The
existing crossover bias table still covers `Bias`.

The 23 added cases caught all 14 mutants caught by the 20 replaced cases, plus 10 more. The targeted Stryker 5.1.0 run
killed 31 of 32 tested mutants in the full suite, with no timeouts or runtime errors. The report is in
`StrykerOutput/2026-11-30.00-15-50` in the core test project.

The only survivor changed the uniform mutator's default `AtLeastOnce` to false. A separate zero-probability case
now checks that the default samples one position. The migration replaced `AtLeastOnce` with a default `Positions` of
one. The focused follow-up caught that mutation and is recorded in
`StrykerOutput/2026-11-30.00-20-14`.

The rounded normal mutators now check finite and nonfinite sigma using a fixed sample through each configured
mutator, and confirm that empty candidates use no random draws. The new cases caught all nine mutations caught
by the old sigma cases. Using a different sigma at each position also caught both mutations that otherwise
forced use of the first sigma. Both mutators now catch all 15 compiled mutations in the scoped comparison.
The reports are `StrykerOutput/2026-11-30.03-39-13` and `StrykerOutput/2026-11-30.03-43-28`.

Normal creator tests now use scripted draws through both vector creators. They cover a scalar mean with
distinct deviations, a scalar deviation with distinct means, and the different real and integer conversion
results. The integer cases include midpoint ties away from zero. Incompatible parameter lengths fail before
sampling, and length zero produces empty vectors without drawing. The Release solution passed 4,105 tests with
53 skips. The scoped mutation run in `StrykerOutput/2026-11-30.21-54-45` detected all 17 exercised mutations, nine
of them directly through the new cases. One guard in the shared file's uniform sampler was uncovered.

The expression-tree crossover, balanced creator and local perturbation exercise the threshold and its adjacent
values with scripted draws. Subtree crossover also checks the two independent category draws. Of 74 mutations
caught by the old cases, the replacement theories catch 71 and the retained donor traversal case catches the
other three. The new theories catch 15 additional mutations. The report is `StrykerOutput/2026-11-30.03-49-08`.

Subtree crossover cases now separate length-only and depth-only donor rejection and accept a donor at
both exact limits. They also cover category fallback and the choice between two terminals in the preferred
category. The limit cases caught all 22 mutations detected by the older depth-only fact. The full comparison
retained all 50 earlier detections and caught nine more in `StrykerOutput/2026-11-30.18-01-55`. The survivor
removes the no-donor fallback. For a structurally valid recipient, a donor terminal always fits the
destination's remaining length and depth. The post-removal run retained all 59 detections
(`StrykerOutput/2026-11-30.18-05-08`). The Release solution passed 4,100 tests with 53 skips, and solution
whitespace verification passed.

Local perturbation tests now exercise the default one-target policy with two eligible points and an ineligible
node in the same tree. Scripted draws cover the selection boundary and verify that the policy consumes one draw.
The explicit all-target constructor preserves tree identity on equal replacements, and the probability table
exercises the public per-point constructor. The run in `StrykerOutput/2026-11-30.17-57-26` retained all seven
prior detections. The Release solution passed 4,094 tests with 53 skips, and solution whitespace verification passed.

The subtree mutation tests check length and depth limits independently at the selected point, plus a case that
grows when both limits allow it. The shrink tests check operation-only selection at the two-operation draw boundary.
The new cases caught all four mutations detected by three older facts in
`StrykerOutput/2026-11-30.17-39-22`. The tests for sharing unaffected nodes and leaving a terminal tree unchanged
still exercise those distinct behaviors. The same four mutations were detected after removing the older facts in
`StrykerOutput/2026-11-30.17-43-03`. The Release solution passed 4,091 tests with 53 skips.

Node replacement cases now verify arity and child identity in order for unary, binary and three-child
operations. Terminal replacement cases exercise the new symbol's initializer for two original terminal types.
The cases caught both tested mutations, including the three-child arity guard, versus one mutation caught
by the seven older facts. See `StrykerOutput/2026-11-30.17-48-28`. A nested selection also checks that the sibling
subtree remains shared and the replacement retains both operands. The post-removal run
`StrykerOutput/2026-11-30.17-52-01` detected the same two mutations. The Release solution passed 4,090 tests with
53 skips, and solution whitespace verification passed.

The Full, Grow and ramped tree creator tests now cover the first valid depth, the feasible maximum, and
the default depth. Grow uses scripted draws to reach the cap. The ramp tests check the depth sequence,
a single-depth ramp, an odd population, and the shorter tree produced by Grow. The new cases caught all
52 mutations caught by eight older depth facts and 11 more in `StrykerOutput/2026-11-30.16-09-24`. The
comparison exposed five gaps in ramp validation. The final cases check invalid counts, distinct range
diagnostics, separate length and depth limits, and the minimum for the terminal-only fallback.
The follow-up in `StrykerOutput/2026-11-30.16-56-57` retained all 84 previously detected mutations and
caught all five ramp survivors. Three Full creator mutations timed out. The Release solution passed
4,047 tests with 53 skips.

Full and Grow subtree tests now check which argument is reported for nonpositive and oversized budgets,
and distinguish Full's infeasible-length diagnostic before sampling. A scripted Full case allocates six
nodes across the binary root and its two children. Grow tests cover the first length at which a binary
root fits. The scoped run retained all 56 prior detections and caught eight more, with 11 survivors and
the same three Full timeouts. See `StrykerOutput/2026-11-30.17-19-40`. The Release solution passed 4,059 tests
with 53 skips, and solution whitespace verification passed.

The sibling cases now cover both possible placements of the larger Full subtree and a Grow case in which the
first child leaves most of its budget unused. They verify the next scripted draw after creation, so different
allocation decisions cannot consume extra draws unnoticed. The comparison in
`StrykerOutput/2026-11-30.17-25-29` retained all 64 prior detections and caught five more, with six survivors
and three timeouts. The Release solution passed 4,061 tests with 53 skips.

The Balanced and Probabilistic creator cases use a unary grammar to verify the inclusive default length
range and configured samples independently of arity overshoot. They check invalid distribution samples
and requests that fit the search space but exceed the subtree budget. The comparison in
`StrykerOutput/2026-11-30.17-30-10` found all 47 detections from the superseded cases and 43 more in the
new cases. Follow-up tests check Balanced's last shallow position when deeper growth is possible,
and Probabilistic's root arity under a tight budget and depth tracking past the first expansion.
The final run retained all 116 prior detections and caught all seven survivors, with no timeouts.
The only uncovered mutations were in private arity helpers called after the public creation paths rule out
an empty arity range. See `StrykerOutput/2026-11-30.17-34-46`. The Release solution passed 4,087 tests with
53 skips, and solution whitespace verification passed.

The finite crossover tables check exact blend endpoints, clamped extrapolation, and the relative spread of
simulated binary crossover. Nonfinite integer cases still check that every result is within bounds. The finite
tables caught all 11 mutations caught by the old blend and contiguity cases, plus 47 more. The report is
`StrykerOutput/2026-11-30.03-56-40`.

The bool-vector creator and bit-flip mutator use scripted draws to check the threshold independently for each
position. The tests also check the creator default, length-dependent mutation default and empty mutation without
a draw. They caught all six mutations caught by the two old smoke cases and eight more. The report is
`StrykerOutput/2026-11-30.07-37-12`.

The self-adaptive crossover cases distinguish the variable threshold, swap threshold and whole-call exchange
threshold using exact offspring. Four whole-call rows expose a discrepancy with the documented strict threshold.
With NaN or a draw equal to the configured `ProbExch`, the current implementation enables exchange. Those rows
are skipped with the observed failure reasons. The variable and swap thresholds pass their complete tables.

The elite selector and elitism replacer use exact ordered results at zero, at the requested count and beyond it.
They also cover a request larger than the available elite population and the selector's actual child request.
The two theories caught all 14 mutations caught by the seven older facts. The self-adaptive crossover tests
caught 50 mutations. The report is `StrykerOutput/2026-11-30.07-42-39`.

The mate-selection tests cover the first successful retry and fallback to equal-objective pairs from the last
attempt. They caught 14 mutations beyond those caught by the first-attempt success case. The new polynomial
mutation cases caught seven additional mutations. The older single fixed-coordinate test stays because it alone
caught the decrementing loop mutation. The report is `StrykerOutput/2026-11-30.07-46-20`.

Gaussian and polynomial mutation of an empty candidate now check reference preservation and supply no random draws.
The replacement caught four of the five mutations caught by the getter-focused cases. The fifth removes the Gaussian
constructor body and is caught by the retained adaptation tests. The `2026-11-30.07-50-18` comparison had five
timeouts, three in permutation validation and two in Gaussian arithmetic. The old and new permutation tests all
covered the timed-out validation mutations.

The numeric reduction removed 20 cases across empty-candidate mutation, random ranges, uniform distribution,
mutation-rate forwarding and crossover cardinality. The empty-candidate tests now use one row per fixture.
Nonempty sigma rows still cover zero, both signs, NaN and infinities. The random range tables retain equality,
adjacent bounds and full-range overflow checks. Noncollapsed double ranges now verify that they consume exactly
one draw, even when the expected sample equals the lower bound. The distribution wrapper retains an equal-bound
case, while `NextDouble` owns the detailed range cases.

The original numeric rows and their replacements caught the same 28 distinct mutations in
`StrykerOutput/2026-12-02.09-34-44`. That is 31 detections across the two compared groups, with three shared.
Three mutations timed out. Each was reached by retained tests.
The genetic algorithm now checks positive infinity against an equivalent explicitly configured mutation path.
The simulated binary crossover retains the cardinality check at the distribution singularity. Its finite spread
table continues to check the arithmetic result. The final rerun preserved all 28 detections from the replaced
numeric rows and matched all 15 prior genetic algorithm kills and 26 prior simulated binary crossover kills.
Seven mutations previously caught by retained tests timed out on the final run. See
`StrykerOutput/2026-12-02.09-38-28`.

#### Step 2.3: forwarding tests get one row per class

Apply [2.3](#23-test-the-rule-where-it-is-owned) to `MutatorSelectionTests`, `AlpsMutationCompositionTests` and any other algorithm-level theory that repeats an operator's table, as in the [worked example](#27-worked-example-mutation-rate).

GA, NSGA-II and ALPS now compare seeded runs at NaN, zero, one-half and one. Their observation cases still check both
a regular mutator and the shared no-change mutator at zero. The 18 retained rows catch the same mutations as the 51
original rows, with 18 kills in GA and NSGA-II and 12 in ALPS. Both sets covered the three mutations that timed out
after removing the generation limit. The Stryker reports are in the core and Experimental test projects under
`StrykerOutput/2026-11-30.00-25-14` and `StrykerOutput/2026-11-30.00-26-29`, respectively.

The router tests now cover the immediate neighbours of zero and one, plus equality with the threshold. One row is
skipped to retain the expected behavior for a known precision discrepancy. With a rate immediately below one and
a draw one representable value below that rate, scaling rounds the draw to the first cumulative weight and
`WeightedRouter` selects the null choice.

The mutation and crossover wrappers now use six cases in place of ten. Each wrapper checks zero, one and a
mixed batch with draws immediately below and exactly at the interior threshold. The six cases detected 39
mutations, 31 beyond those detected by the older rows. The direct router test still detects the older rows'
remaining NaN mutation. The comparison ran 60 mutations with no survivors or timeouts in
`StrykerOutput/2026-12-02.08-56-56`.

The direct router tests removed ten repeated cases. The reference overload owns the endpoint, adjacent-value,
NaN and infinity cases. The Boolean overload keeps a mixed batch that checks its true and false routes.
The same mutation report shows that retained tests caught all 60 detected mutations even when the comparison
excludes all nine rows of the reference overload's endpoint theory, seven of which remain.
The count-based routing case also verifies that a choice with no assigned items never receives an empty batch.
It checks the actual input positions through the returned results after routing to two of three choices.
The strengthened case directly caught the empty-choice mutation. The final rerun preserved all 60 earlier
detections and caught all nine tested `ChoosePerInvocation` mutations. The report is
`StrykerOutput/2026-12-02.09-25-30`.

#### Step 2.4: fact families become theories

Convert families of facts with one shape into a theory, where the cases differ only in data: comparison operators of `IntegerVector`, `Floor`/`Ceil`/`Round` conversions of `RealVector`, `Zdt1Tests` to `Zdt6Tests` constructor dimension checks, and similar families found by the inventory. Readable case names come from `TheoryData` with named rows or a `ToString` on the row record, so a failing row names the rule.

Four theories replace 13 facts for integer comparisons, real-vector rounding and ZDT constructor dimensions. Their
14 rows retain the original checks and add the lowest accepted real-valued ZDT dimension. The initial Stryker comparison
identified one less-than indexing mutation caught by the old case and by a retained broadcasting case. The adjusted
comparison row caught that mutation directly, and the follow-up verified that the new integer comparison table caught
all 26 mutations caught by the old facts plus two more. The core project's reports are in
`StrykerOutput/2026-11-30.03-12-34` and `StrykerOutput/2026-11-30.03-16-03`.

#### Step 2.5: test function oracles

Replace copied formulas with, in order of preference:

1. **Closed forms and literature values**, with the source in a comment. For example, Ackley at $(1, 1)$ is $20\,(1 - e^{-0.2})$, because both cosine terms equal one; the test states that expression or its decimal value, not the implementation's sum. Global optima: value 0 at the origin for Sphere, Rastrigin, Griewank and Ackley, and at $(1, \dots, 1)$ for Rosenbrock.
2. **Invariants as properties**: symmetry $f(x) = f(-x)$ for Sphere, Rastrigin, Griewank and Ackley; invariance under coordinate permutation for the symmetric functions; non-negativity; on the ZDT Pareto set ($x_2 = \dots = x_n = 0$, so $g = 1$) the documented front, $f_2 = 1 - \sqrt{f_1}$ for ZDT1 and ZDT4, $f_2 = 1 - f_1^2$ for ZDT2 and $f_2 = 1 - \sqrt{f_1} - f_1 \sin(10 \pi f_1)$ for ZDT3; the bounds of each coordinate's domain as boundary rows.
3. **Metamorphic relations** for the meta-functions: shifting by $s$ equals evaluating the base at $x + s$, the convention of `ShiftedTestFunction`; scaling and an identity rotation reduce to the base function.

The finite-difference gradient checks stay as they are.

The Ackley unit-coordinate test and the real-valued ZDT origin and off-front tests now use fixed values derived
from the published definitions. The reference cases caught the same 80 mutants as the old formula-based tests.
The core project's Stryker report is in `StrykerOutput/2026-11-30.03-23-15`.

ZDT5 now shares the Pareto-front and finite-objective tests in `ZdtContractTests.cs`. Its binary fixture
checks all 31 leading block counts along the front, the combinations of clear and set encoding blocks, and
generated domain members. Its reference objectives and encoding-length checks stay in that fixture. The
gradient theory runs for the five real-valued functions. The new ZDT5 cases retained all 32 detections from the
old fixture and caught one more in `StrykerOutput/2026-12-01.15-11-50`. After removing the old fixture, the
largest aligned constructor input caught the final arithmetic mutation. The follow-up detected all 34 scoped
mutations in `StrykerOutput/2026-12-01.15-15-43`. The Release solution passed 4,110 tests with 53 skips, and
solution whitespace verification passed.

#### Step 2.6: algorithm tests

Keep one seeded determinism test and one smoke convergence test per algorithm. Merge facts that run the same algorithm with interior variations of one setting under [2.2](#22-select-values). Do not move tests between suites.

Two GA theories now cover the generation limit and its interaction with the internal terminator. They retain
both stop orders, the triggering state, and the nonpositive and single-generation boundaries. The seven rows
caught all 19 mutations caught by the eight older cases, plus two more. The full report is in
`StrykerOutput/2026-11-30.03-29-08` in the core test project.

The HillClimber theory checks termination after failing to improve both a supplied and a created solution.
It caught the same 11 mutations as the two original facts. Existing NSGA-II contract tests caught all eight
mutations from the original multi-objective smoke test and one more. A generation-limit theory now verifies
objective count, yielded states and evaluation counts at negative, zero, one and multiple generations. It caps
enumeration so a missing generation limit fails promptly. The comparison before adding that theory is in
`StrykerOutput/2026-11-30.07-55-42`. One HillClimber and one NSGA-II mutation timed out in that run.
The follow-up `StrykerOutput/2026-11-30.15-22-28` recorded eight mutations caught by the generation-limit
theory, with no NSGA-II timeouts.

**Phase 2 estimate:** case counts in the parameter files stay roughly flat because boundary rows replace redundant rows; algorithm-level runs fall by about half where tables move to the owner; fact-to-theory conversion removes about 1,000 lines.

### Phase 3: execution tests by documented rule, and language boilerplate

#### Step 3.1: rule matrix for execution, analysis and meta-algorithm tests

For every test in `Execution`, `Analysis`, `Algorithms/MetaAlgorithms` and the operator inspection, topology and compatibility tests, record the documented rule it pins: a paragraph of [execution nodes](../docs/contributing/architecture/execution-nodes.md), [execution resolution](../docs/contributing/architecture/execution-resolution.md) or [analyzers](../docs/contributing/architecture/analyzers.md), or a decision in an accepted plan. Keep the matrix in [appendix D](#appendix-d-execution-rule-matrix) of this plan, not in code. Then:

- **Several tests per rule through different fixtures**: merge into one theory over the fixtures, for example the budget tests over `Counted` and `Timed`.
- **A rule with no test**: add the missing test.
- **A test with no rule**: either the rule is real and undocumented, which goes to the developer to document or drop, or the test pins incidental behaviour and is deleted.

Reference-identity assertions stay where identity is the documented contract ([1.4](#14-execution-tests-are-less-coupled-than-assumed)). Graph-shape assertions that a complete "written by hand" comparison in the same class already covers are removed.

This step is mostly classification; its count reduction is unknown until the matrix exists and is not estimated here.

The external termination tests use a continuing inner algorithm, verify that the caller receives the triggering
state before the terminator checks it, and bound enumeration when checking iteration and cancellation limits. The
new tests caught all five mutations caught by the old tests and five more. The report is
`StrykerOutput/2026-11-30.03-56-40`. Substitution now checks both call forms and both reference-matching forms
through two theories. Trace retention likewise checks shared and distinct policies through one theory.

The operation binding fixture checks successful calls, failed calls and declared candidate work through `Counted`
and `Timed`. Its 25 rows replace 38 per-role facts, including duration and invocation checks for refinement. They
caught all 17 mutations caught by the older facts and one more. The scope, timer-failure and nested-wrapper cases
remain in `OperatorInspectionTests`. The comparison is in `StrykerOutput/2026-11-30.06-58-19`.

Batch execution cases compare each result with the random fork for its position. Five theory rows caught all
18 mutations caught by the three older facts and seven more. A separate case checks the count overloads that
pass state into each operation. Five batch mutations timed out during the comparison. The two timed-out mutations
that reached the three older facts also reached the replacement rows. The report is in
`StrykerOutput/2026-11-30.15-22-28`. The follow-up after removing the three older facts retained all 42
detected batch mutations. The state-carrying count case detected 10 of those, and four batch mutations timed
out. The follow-up is in `StrykerOutput/2026-11-30.15-28-01`.

Release validation after the replacement passed 3,925 tests across the five test projects, with 49 skips.
Solution whitespace verification and the documentation build also passed.

The follow-up Release solution run passed 3,996 tests across the five test projects, with 53 skips.
The four added skips record the `ProbExch` boundary failures in [step 2.2](#step-22-boundary-tables-at-the-owner).
Solution whitespace verification passed after the follow-up.

The evaluator count budget theory covers invocation and candidate limits that stop after one or two produced
states. Its four rows caught all seven mutations caught by the four superseded facts. The comparison scoped
to `OperatorCountBudgetAlgorithm.cs` and `AfterOperatorCountTerminator.cs` ran 12 mutations with no timeouts or
survivors. The report is `StrykerOutput/2026-12-01.15-24-12`.
The core Release suite passed 3,533 tests with 52 skips after the replacement.

Three role-specific theories replace the nine creator, crossover and mutator budget facts. Each role keeps one case
for calls, candidate work and duration with the original limit and expected stopping state. The fixture shrank from
778 to 644 lines. All 35 mutations detected by the original facts were detected by the replacements. The scoped
comparison found 47 kills, six survivors and three uncovered mutations across the budget implementations, GA,
`Counted` and `Timed`. The report is `StrykerOutput/2026-12-01.15-52-50`.

The duration-budget boundary theory replaces seven facts with four rows and removes 134 lines from the fixture.
For each budget, a two-second measurement stops at a two-second limit. A limit one tick higher allows the second
state, which crosses it. Both cases verify that the budget stops before the inner terminator does. The four rows
retained all 31 previous mutation kills and caught three more, including a strict comparison at the limit in both
budget implementations. The report is `StrykerOutput/2026-12-02.08-49-52`.

The elapsed-time terminator now checks a negative limit and a reading one tick before the positive limit.
The Release solution run passed 4,111 tests with 53 skips after the budget, elapsed-time and reflection updates.

[Appendix D](#appendix-d-execution-rule-matrix) references all 48 fixture files in scope.
The developer confirmed retry after a failed result lookup and concurrent lookup during executor construction.
Concurrent recursive group expansion is covered by the existing `SubstitutionGroup.Expand` API contract.

#### Step 3.2: split kitchen-sink tests

Split `OperatorOwnershipTests.PublicApi` and the other tests that use the private `Check` and `Reject` helpers in `OperatorOwnershipTests` and `OperatorLifecycleTests` into one fact or theory row per rule, with Shouldly assertions. Case count rises; each failure names its rule.

The ownership and lifecycle suites now name each rule directly. Scope and timing variants use theories. Their
checks cover executor identity, separate private state, failure propagation, cleanup and nested timing, with the
sources recorded in [appendix D](#appendix-d-execution-rule-matrix).

#### Step 3.3: make operation tables readable

Replace the integer operation index in `OperationBindingTests` with named `TheoryData` rows, so a failure reports the operation by name. No rows are added or removed.

`OperationBindingTests` now uses named operation cases for the shared, candidate-work and scalar tables. All 63
cases still run, including the cases outside those tables.

#### Step 3.4: review reflection in tests

Use the files in the original [audit](#15-rule-conflicts-found) to find remaining reflection checks. `RoleContractArityTests` already uses Roslyn on `dev`. Prefer a compile-time check such as `TerminalSymbol symbol = terminalNode.Symbol;`, ordinary type checks such as `typeof` and `IsAssignableTo`, or Roslyn source analysis. Use an analyzer when the rule should hold for user code too. Where reflection remains justified under the developer guidelines, document the reason and preserve the check.

The bound-role suite calls both `TryResolve` overloads directly for all nine roles. Symbolic expression shape and
configuration setters use Roslyn symbols. The novice usage spec supplies a bound mutator through the algorithm
factory. The remaining reflection in the audited files checks exact compiled declarations, discovers types for
assembly-wide rules, or provides assembly references to the Roslyn consumer compilation. The topology matrix now
includes refiners alongside the other eight roles.

The novice specs use the exact closed Cycle type and rely on the compiler for the arity of explicitly typed
genetic algorithms. The Experimental namespace guard records why it enumerates the assembly's compiled exports.

#### Step 3.5: remaining language boilerplate

Search the remaining suites with the patterns in [Writing tests](../test/README.md#writing-tests) and delete L1 tests that phases 1 and 2 did not reach. A `ToString` test stays only when the format is documented or parsed back.

The ValueArray dictionary lookup caught one mutation, which 925 other cases also caught. The suite retains its
direct checks for independent arrays, element order and hash agreement. The display assertions for ValueArray,
BoolVector and RealVector were removed after checking for a documented or parsed format. The ValueArray comparison
is recorded in `StrykerOutput/2026-11-30.03-43-28`.

The reduction pass removed 22 cases and 171 lines across four vector fixtures. It removed conversion checks
that assigned an already converted vector or repeated a directly tested conversion. It also removed repeated
construction, enumeration and membership checks. The Boolean summaries share four rows for empty, all-false,
mixed and all-true vectors. The broadcasting tables keep both sides of the scalar and empty boundaries, a
mismatch after scalar expansion and the negative target length.

The earlier per-test report found no exclusive kills for the removed construction, conversion, membership
and enumeration cases. The follow-up on `Vector.cs` and `BoolVector.cs` retained all 73 previous non-string
kills and recorded 74 kills in total, one survivor and one runtime error. The reports are
`StrykerOutput/2026-12-01.15-59-33` and `StrykerOutput/2026-12-01.16-21-02`.

**Phase 3 estimate:** reflection reviewed in 7 files and kept only with a stated reason; 14 kitchen-sink tests split into roughly 40 rule-named cases; other counts are set by the rule matrix.

### Phase 4: adopt the guidelines

The repository guidance is in [Writing tests](../test/README.md#writing-tests), linked from `AGENTS.md`.
The guide incorporates the boundary and mutation comparisons used on this branch.

## 4. Agent and contributor guidelines

[Writing tests](../test/README.md#writing-tests) is the current guide for the core and Experimental suites.

When auditing existing cases, search for `HashSet_`, `Dictionary_`, `UsableAsDictionaryKey`,
`GetHashCode_SameInstance`, `Equals_SameReference`, `IndexFromEnd`, `FromEndIndex`, `_Exposes`,
`PreserveUnconventionalValues`, `ImplicitConversion_` and private `Check(` helpers.

## 5. Tooling and verification

### 5.1 Mutation testing with Stryker.NET

**Purpose.** Mutation score measures whether tests fail when the code is wrong, which is the definition of signal used here. Coverage measures only whether code ran; `coverlet.collector` is already referenced and stays the tool for the separate [coverage baseline](developer-backlog.md) item.

**Setup.** A local tool manifest, `dotnet-tools.json` at the repository root where the .NET 10 SDK creates it, pins `dotnet-stryker` 5.1.0. `test/HeuristicLib.Tests/stryker-config.json` sets the project to mutate, the `mtp` test runner, per-test coverage, the progress, HTML and JSON reporters, and ignores the `string` mutator ([P0-4](#decisions-raised-by-phase-0)). Stryker runs from that folder and writes to `StrykerOutput/`, which `.gitignore` now excludes.

**Test runner.** Resolved in step 0.1: Stryker.NET 5.1 runs the Microsoft.Testing.Platform and xUnit v3 suites with `--test-runner mtp`, including per-test coverage. No VSTest fallback is needed.

**Scoped runs.** Whole-solution mutation runs are slow and are not part of the normal loop. Each rework step runs Stryker on the production files its tests own:

```powershell
dotnet tool restore
cd test/HeuristicLib.Tests
dotnet stryker --mutate "**/Encodings/Vectors/Vector.cs" --mutate "**/Encodings/RealVectors/RealVector.cs"
```

For changes on a branch, `--since:main` limits mutation to files changed since `main`.

**Procedure per rework step.**

1. Add the replacement tests beside the tests they replace.
2. Run the scoped command once on the step's targeted files with `--disable-bail` so Stryker records failures from both test sets.
3. Compare the mutants killed by the old and replacement tests using the Stryker JSON report. Check that both test lists match the report and that every mutant killed by the old tests is also killed by the replacements. Keep the old test or add the missing case when only the old test kills a mutant. [Appendix B](#appendix-b-reproducing-the-measurements) describes the comparison.
4. Delete the replaced tests and run the focused suite. Record the numbers in appendix A.
5. Look at the survivors in Stryker's HTML report and add tests for the real gaps. Equivalent mutants are not recorded ([P0-3](#decisions-raised-by-phase-0)).
6. After deleting, run Stryker again and check that no mutant the step's targeted files had killed survives.

Whole-suite before and after scores do not show whether the owning unit tests carry signal. In the pilot, every killed `Vector.cs` mutant was also killed by integration classes such as `TraceCompositionTests` and `OperatorCountBudgetAlgorithmTests`, so deleting the vector tests would hardly have moved the score.

**Thresholds.** No CI gate at first. After phase 1, set `thresholds.break` for the reworked files to their measured score, so a later change that lowers it fails a manual or scheduled run. Whether that run belongs in CI follows the backlog's "Expensive-test execution policy" item.

### 5.2 Property-based testing with CsCheck

**Why CsCheck.** It is a C# library with explicit generator combinators (`Gen.Int[0, 10]`, `Gen.Double.Array[0, 8]`, `Gen.Select`, `Gen.OneOfConst`, `Gen.Frequency`), shrinking, and a printed seed that reproduces a failure. FsCheck derives generators for arbitrary types through reflection, which the [test guide](../test/README.md#writing-tests) avoid where an explicit alternative exists, and its C# ergonomics are weaker.

**Where properties replace or strengthen examples.**

| Target                           | Property                                                                                                            |
| -------------------------------- | ------------------------------------------------------------------------------------------------------------------- |
| Vector and `ValueArray` equality | reflexive, symmetric, equal to an independent copy, unequal after one change, equal values have equal hashes        |
| Vector arithmetic                | integer addition and multiplication commute elementwise; a scalar operand equals its repetition to the other length |
| Clamping and rounding            | the result lies within the bounds; clamping is idempotent; NaN handling follows its documented class                |
| Permutations                     | `Swap`, `Invert` and the random transformations keep a valid permutation and the source unchanged                   |
| Crossovers and mutators          | for any seed and parents within a bounded search space, offspring stay within the bounds and keep the length        |
| Pareto comparison                | dominance is irreflexive, antisymmetric and transitive                                                              |
| Crowding distance                | boundary points of each objective get infinite distance                                                             |
| Running statistics               | streaming mean and variance agree with a two-pass computation within a tolerance                                    |
| Expression formatting            | parsing a formatted expression gives an equal expression                                                            |
| Test functions                   | the invariants in step 2.5                                                                                          |

**Generators include the special values explicitly.** For doubles, mix finite ranges with `Gen.OneOfConst(double.NaN, double.PositiveInfinity, double.NegativeInfinity, 0.0, -0.0, double.Epsilon)` through `Gen.Frequency`, so the boundary classes are sampled every run.

**Determinism and budget.** Unit-suite properties keep CsCheck's default iteration count or lower, so the core suite stays within its current time. Step 0.2 confirms how seeds and iteration counts are set for a run, and the failure output is pasted into the property as a fixed seed when a regression is fixed. Properties stay examples of rules: each one names the rule it checks.

**Dependency.** Keep CsCheck 5.0.1 in `HeuristicLib.Tests` for generated inputs, shrinking and seed replay. Use explicit theory rows for known boundaries. Add the package to Experimental when a test there needs it.

### 5.3 Measurements recorded per step

- Discovered cases per suite, from the runner listing in [appendix B](#appendix-b-reproducing-the-measurements).
- Test lines per suite.
- Mutation score and survivor count of the step's targeted production files.
- Wall time of the core suite, to confirm property tests do not slow the inner loop.

### 5.4 Validation per step

Follow the repository order: focused `--filter-class` runs while editing, then the complete `HeuristicLib.Tests` project, then `HeuristicLib.Tests.Experimental` for Experimental changes, and the formatting checks from `AGENTS.md`. Steps that touch `TestSupport` used by other suites run the whole solution test command.

### 5.5 Phase 0 results

Measured on 2026-11-13 on `8e22bee2` plus the uncommitted pilot files. Nothing was deleted.

**Stryker.NET 5.1.0.**

- Runs with `--test-runner mtp` and captures per-test coverage for all 2,811 core tests.
- Cost: `Vector.cs` alone took 2.0 minutes for 36 mutants; `Vector.cs` and the four vector types took 2.7 minutes for 519 mutants. Each run also builds the mutants of the whole project, and 1,255 of them fail to compile whatever the `--mutate` filter says. A whole-core run is not measured; the rough estimate is 20 to 40 minutes.
- Scores with all tests present:

  | File               | Mutants tested | Killed by any test | Killed by its owner test classes |
  | ------------------ | -------------: | -----------------: | -------------------------------: |
  | `Vector.cs`        |             36 |                 35 |                               35 |
  | `BoolVector.cs`    |             43 |                 42 |                               42 |
  | `IntegerVector.cs` |            165 |                107 |                              106 |
  | `Permutation.cs`   |             39 |                 27 |                               26 |
  | `RealVector.cs`    |            309 |                167 |                              159 |

  Before the pilot, `Vector.cs` had 33 of 36 killed.

- The survivors fall into three groups:
  1. **Boundary gaps for phase 2.** Removing the index checks `ThrowIfNegative(dimension)` and `ThrowIfGreaterThanOrEqual(dimension, Count)` in the `RealVector` and `IntegerVector` `…At` methods, and the index checks of `Permutation.Swap` and `Invert`, fails no test; no test passes an index equal to `Count`. Clamping and rounding conditions survive `<` against `<=` swaps at a value equal to a bound, and the branches of `ValidateBounds` that reject mismatched bound lengths have no coverage. These are the gaps the [boundary framework](#2-boundary-value-and-equivalence-partitioning-framework) predicts.
  2. **Equivalent mutants.** Removing `hash.Add(element)` leaves a constant hash, which is still consistent with equality, and some `<`/`<=` swaps return the same value at equality. They are left as survivors.
  3. **Exception message strings** that no test asserts.

**Pilot of steps 1.1 and 1.2.** `VectorContractTests<TVector, TElement>` in `Encodings/Vectors/VectorContractTests.cs` (211 lines) covers the four vector types with CsCheck properties: equality consistent with hashing, every position and the length distinguish vectors, operators agree with `Equals` including null, `Create` copies and `FromOwnedArray` shares, and indexing and enumeration follow element order. Three new theories in `VectorTests` replace the broadcasting facts with the length table from [2.4](#24-structural-boundaries-for-collections-and-lengths). Together they add 50 cases that would replace 116 old cases.

In one Stryker run with both present, the new cases kill every mutant the 116 old cases kill except 3, and kill 4 that the old cases miss:

- The 3: `BroadcastLength_ScalarAndEmptyVector_ReturnsZero` in the `Bool`, `Integer` and `RealVector` test classes is named like a broadcasting test but runs the operator loops of `And` and `Add` with an empty vector, killing `i < length` → `i <= length`. These stay as operator rows, as step 1.1 expected. The comparison found them without reading the tests.
- The 4: the `AreBroadcastableTo(0, …)` boundary row kills `length < 0` → `length <= 0`, and asserting the error message kills the message and throw mutants of `BroadcastLength`.

Generic test code cannot call a type's user-defined `==`, so the contract needs two one-line forwarding members per vector type.

**CsCheck 5.0.1.** The package states it uses no reflection. `Check.Equality` checks that `Equals`, `IEquatable<T>` and `GetHashCode` agree on generated values, but not how well hashes spread, so the constant-hash mutant survives it. `Gen.Double.Special` mixes NaN, the infinities, the extremes, epsilon and small integers into generated doubles. A failing property reports its seed and shrunk value in the xUnit output, for example `Set seed: "9rdPhCdE5FX3" or -e CsCheck_Seed=9rdPhCdE5FX3 to reproduce`, and setting `CsCheck_Seed` reproduces it under `dotnet test`. With the pilot, the core suite runs 2,867 cases in 16.3 seconds, as before. Version 5.0.1 was published on 2026-11-03 and targets .NET 10 and 11 only.

**Boundaries.** `TestSupport/Boundaries.cs` and its self-check pass. `JustBelowZero` is `-double.Epsilon`, which is what `Math.BitDecrement(0.0)` returns.

**Citation map.** 64 test names in `ExecutorResolutionTests`, `DynamicRacingResolutionTests`, `DynamicAnalysisTests`, `ResolutionScopeTests` and 35 other classes; the count in [1.4](#14-execution-tests-are-less-coupled-than-assumed) is corrected.

#### Decisions raised by phase 0

Built as recommended for the prototype on 2026-11-13. On 2026-11-14 the developer accepted P0-1, P0-2, P0-4, P0-5 and P0-8, the last as an option rather than a rule, and dropped P0-3. P0-6, P0-7 and P0-9 affect only the vector prototype and stay open to later discussion.

| ID   | Question                                                                                                                                                | Decision                                                                                                                                                                                                                                                                                                                |
| ---- | ------------------------------------------------------------------------------------------------------------------------------------------------------- | ----------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| P0-1 | Should replacements be proven by comparing the `killedBy` sets of old and new tests in one Stryker run, instead of before and after whole-suite scores? | Accepted on 2026-11-14. The pilot shows it makes sense: the whole-suite score could not see the owning tests, and the comparison found the 3 old tests that cover operator loops.                                                                                                                                       |
| P0-2 | Should the comparison be a checked-in tool?                                                                                                             | Revised on 2026-11-20. Keep `MutationCompare.cs` and generated Stryker reports local. Record the procedure and results in this plan.                                                                                                                                                                                    |
| P0-3 | Should equivalent mutants be recorded?                                                                                                                  | No, decided on 2026-11-14. The proof in P0-1 does not depend on survivors, and no score threshold reads them, so a list of equivalents would guard nothing. The prototype's list and the tool's survivor output are removed; Stryker's HTML report shows survivors. Reconsider only if a score threshold is introduced. |
| P0-4 | Should string mutations, which change exception messages, be tested?                                                                                    | No, accepted on 2026-11-14: `ignore-mutations: ["string"]`. Messages that are diagnostic contracts keep their deliberate tests.                                                                                                                                                                                         |
| P0-5 | Where do the tool manifest and Stryker configuration live, and which CsCheck version is pinned?                                                         | Accepted on 2026-11-14: root `dotnet-tools.json`; `stryker-config.json` beside `HeuristicLib.Tests.csproj`; CsCheck 5.0.1 in the core test project, added to Experimental when it first needs it.                                                                                                                       |
| P0-6 | Is a whole-core mutation baseline needed now?                                                                                                           | No. Measure per step.                                                                                                                                                                                                                                                                                                   |
| P0-7 | Where does the vector contract base live?                                                                                                               | Beside `VectorTests` in `Encodings/Vectors`.                                                                                                                                                                                                                                                                            |
| P0-8 | Do test files move to folder namespaces?                                                                                                                | Accepted on 2026-11-14 as optional: a step may move the files of a folder it reworks to the folder namespace, fixing the references that break, or leave them. Mixing namespaces within one folder is avoided.                                                                                                          |
| P0-9 | Should the first phase 1 commit delete the old cases the pilot replaces, keeping the operator rows?                                                     | Yes. 112 cases deleted, the 3 `BroadcastLength_ScalarAndEmptyVector_ReturnsZero` operator rows kept. The earlier count of 113 used a slightly different name pattern.                                                                                                                                                   |

#### Prototype of steps 1.1 and 1.2 for the vector types

The 112 replaced cases are deleted from `RealVectorTests`, `IntegerVectorTests`, `BoolVectorTests`, `PermutationTests` and `VectorTests`. A second Stryker run with the configuration file confirms the result: every mutant of `Vector.cs`, `RealVector.cs`, `IntegerVector.cs`, `BoolVector.cs` and `Permutation.cs` that the pilot run killed, apart from string mutations, is still killed. The core suite runs 2,755 cases in 16.3 seconds.

Remaining work for these two steps: `ValueArrayTests` (step 1.3) and the type-specific consolidation listed in step 1.2, such as the `BoolVector` truth tables.

#### Boundary framework trial on RandomCrossover.Bias

On 2026-11-14, the trial replaced the five rows of `Bias_UsesNeverAndAlwaysSemantics` with the eleven rows of `Bias_FollowsItsPartition`, following section 2. The prediction held: the old theory does not kill the `<` → `<=` mutant in `CrossParents`; the new theory does. The report marks that mutant as `Killed`, with three cases of `Bias_FollowsItsPartition` in its `killedBy` list and no other tests. The literal `0.49999999999999994` was verified equal to `Math.BitDecrement(0.5)`.

With both theories present, Stryker tested four mutants of `RandomCrossover.cs` and killed all four. The old theory killed three and the new theory killed four. `MutationCompare` exited 0; its full output was:

```text
Old tests: 5, new tests: 11

File                                      Tested  Killed  By old  By new
RandomCrossover.cs                             4       4       3       4

Killed only by the old tests: 0

Killed only by the new tests: 1
  RandomCrossover.cs:31 Equality mutation: public override TCandidate CrossParents(Parents<TCandidate> parents, IRandomNumberGener... -> random.NextDouble() <= Bias
```

The old-only list is empty; the new-only list contains the `<` → `<=` mutant above. The old theory was deleted. A second scoped Stryker run killed the same four mutants after deletion, with no survivors. The Release build passed, and the class passed all 31 cases in 1.338 seconds after deletion (36 cases in 1.341 seconds with both theories present). The core suite passed all 2,761 cases in 15.827 seconds. The requested C# whitespace and style checks passed with workspace-loading warnings.

#### Boundary table for RandomExtensions.NextBool

On 2026-11-14, the same eleven-row table replaced the five rows of `NextBool_UnusualProbabilitiesUseThresholdSemantics` with `NextBool_FollowsItsPartition` in `RandomExtensionsTests`. `NextBool` is the threshold that seven operators and the algorithms' mutation rates use, so its table is the owner's table for all of them under [2.3](#23-test-the-rule-where-it-is-owned). With both theories present, Stryker on `RandomExtensions.cs` gave:

```text
Old tests: 5, new tests: 11

File                                      Tested  Killed  By old  By new
RandomExtensions.cs                           75      60       1       2

Killed only by the old tests: 0

Killed only by the new tests: 1
  RandomExtensions.cs:18 Equality mutation: public bool NextBool(double probability = 0.5) => random.NextDouble() < probability; -> random.NextDouble() <= probability
```

The old theory was deleted. The core suite passed all 2,767 cases in 16.4 seconds. The remaining survivors in `RandomExtensions.cs` belong to `NextInt`, `NextDouble` and the normal draws and are taken up by [trial batch 2](unit-test-rework-trial-specs.md#t1-boundary-tables-at-further-owners).

#### Trial batch 2

On 2026-11-14, earlier runs implemented the [trial specs](unit-test-rework-trial-specs.md) through T1 and T2, including the mutator, crossover, creator and selector completeness guards, and took the permitted complexity cut. The T4/T3 continuation below completes the remaining trial. No production code changed.

**Boundary comparisons.** With old and replacement tests together, `MutationCompare` gave:

| Comparison                                      | Old cases | New cases | Killed by old → new | Old-only | New-only | Exit |
| ----------------------------------------------- | --------- | --------- | ------------------- | -------- | -------- | ---- |
| Random ranges and bool forwarding               | 5         | 30        | 12 → 21             | 0        | 9        | 0    |
| Real-vector clamp                               | 7         | 33        | 42 → 100            | 0        | 58       | 0    |
| Permutation swap and inversion                  | 2         | 16        | 11 → 19             | 1        | 9        | 1    |
| Permutation swap alone                          | 1         | 16        | 7 → 19              | 0        | 12       | 0    |
| BitSwap membership → fixed-cardinality contract | 1         | 9         | 15 → 15             | 0        | 0        | 0    |

The inversion comparison found `end - start + 1` → `end + start`. Its old partial-range oracle stays; an additional `(1, 2)` boundary row was added. The clamp table kills both bound-equality mutants through its unchanged-instance assertion. After deletion, a second boundary run preserved all previously killed or timed-out mutants: integer vector 112/159 → 112/159, permutation 32/38 → 32/38, real vector 238/296 → 239/296, random extensions 60/75 → 60/75. Denominators include no-coverage and runtime-error mutants, as `MutationCompare` does. Stryker reported extension-method compile errors and one targeted runtime-error mutant; these limit the measurement. Reports remain in ignored `StrykerOutput/` (`22-12-20`, `22-16-27`, `22-20-32`).

**Deleted tests.** From `RandomExtensionsTests`: `NextInt_CollapsedRangeReturnsLowWithoutDrawing` (2 cases), `NextDouble_CollapsedRangeReturnsLowWithoutDrawing` (2), `NextBools_UnusualProbabilitiesUseThresholdSemantics` (1). From `RealVectorTests`: `Clamp_NoValueNeedsClamping_ReturnsSameInstance`, `Clamp_ScalarBounds_ClampsValues`, `Clamp_VectorBounds_ClampsValues`, `Clamp_MinLengthMismatch_Throws`, `Clamp_MaxLengthMismatch_Throws`, `Clamp_InstanceMethod_DelegatesToStaticBehavior`, `ClampAt_UsesDimensionBounds`. From `PermutationTests`: `Swap_WhenIndicesDiffer_SwapsThemWithoutChangingOriginal`. From `BitSwapMutatorTests`: `MutateCandidate_KeepsTheResultInTheSearchSpace`. Other operator facts stay.

**Mutator contract.** M1-M4 cover all specified mutators through resolved batch executors in five fixtures. M5 is omitted for these immutable candidates. Five completeness guards enumerate exported encoding implementations, with a reason comment for reflection. Concrete fixtures supply static `Names` over their dictionaries; inherited `MemberData("Names")` resolves correctly in xUnit v3. A narrow xUnit1015 suppression on the abstract base handles the analyzer's inability to see derived members. CsCheck generation is wrapped in `Should.NotThrow`, with 20 or 50 iterations (default 100). The 49 cases passed with four skips in 0.903 seconds.

**Failures and exemptions.** Two `NextInt` rows retain the specified expectations but are skipped: `int.MinValue` to `int.MaxValue` at `JustBelowOne` returns −1 for both inclusive modes, instead of 2,147,483,646 exclusive or 2,147,483,647 inclusive. The offset narrows before adding the lower bound: a possible production defect.

The fixed-cardinality fixture separately exempts `BitFlip` from M1, M2, M3 and M4. All four initially failed with `InvalidOperationException`: the operator requires `BoolVectorSearchSpace` and cannot resolve over `FixedCardinalityBoolVectorSearchSpace`. M4 also has the documented cardinality disclaimer. The unconstrained fixture's guard exempts `BitSwapMutator`, whose required space is the fixed-cardinality type; the other fixture covers it. These are applicability limits, not observed mutation defects. Thus the spec's expectation that only M4 needs exemption cannot be implemented through the required executor path. No adapter was added.

**Code-derived partitions for documentation review.** `NextInt` range arithmetic and inclusivity; `NextDouble` affine scaling and NaN/infinity behavior; vector index validation; permutation index limits, inclusive inversion and `end >= start`; clamp NaN handling, unchanged-instance identity, nullable bounds, bound lengths, scalar dimension limits and bound ordering. Existing names describe collapsed ranges and ordinary clamping, but not these complete partitions. `NextBools` uses forwarding representatives of the existing `NextBool` table.

**B-1 to B-4 recommendations.** Keep explicit lists plus guards, with applicability exemptions (B-1). Per-encoding rows work and name operators in failures, with the static-data analyzer limitation above (B-2). Replace only after comparison; specialized inversion oracles can carry extra signal (B-3). Keep reasoned per-fact skips, distinguishing production defects from unsupported run signatures (B-4). These remain trial recommendations, not accepted decisions.

The BitSwap post-deletion run (`22-23-31`) again killed 24/27 mutants, with no killed mutant lost. After comparison, the clamp table's scalar and per-dimension modes were exposed as separate rows and two infinite-bound rows were added; they preserve the same assertions.

Core cases: 2,767 → 2,930 (2,924 passed, 6 explicit skips); duration 15.256 → 15.703 seconds. T1 contributes 128 rows and removes 13 cases; the mutator contract contributes 49 cases and replaces one. Targeted boundary files grow from 1,394 to 1,568 lines; the BitSwap file plus the new contract files grow from 91 to 285. The Release build passes with no warnings in the trial files and 56 pre-existing warnings elsewhere. Whole-solution whitespace verification passes with workspace-loading warnings. Whole-solution style verification also passes with workspace-loading warnings; there are no whitespace/style failures to separate from the trial. Prettier and LF checks pass. The required final whole-solution run passed 3,458 cases (3,452 passed, 6 explicit skips, no failures) in 45.243 seconds; the core module took 19.351 seconds in that run. Twelve inspected pre-existing work files match the original checkout checkpoint; plan content outside this subsection and appendix A is preserved. All changes remain uncommitted.

**T2 continuation: crossover, creator and selector.** Added `CrossoverContractTests` and `CrossoverContractImplementations` (242 lines), `CreatorContractTests` and `CreatorContractImplementations` (161), and `SelectorContractTests` and `SelectorContractImplementations` (195), under their role folders. C1-C5 cover five search-space fixtures, including fixed cardinality; K1-K3 cover the four encodings; S1-S5 cover all eleven selectors, including GenderSpecific and ParetoCrowdingTournament on single-objective populations. The crossover guard also found the self-adaptive SBX implementation, which was added. SelectFirstParent supplies an applicable fixed-cardinality crossover. Each fixture inherits name rows and a guard; the same narrow xUnit1015 suppression as the mutator base handles derived static data. CsCheck sampling uses 20 or 50 iterations inside `Should.NotThrow`. Focused runs took 0.940 s (90 cases, 7 skips), 0.909 s (22 cases, no skips) and 0.976 s (56 cases, 8 skips), including runner overhead; individual facts stayed below one second.

Core suite progression: 2,930 cases / 15.723 s before this continuation; 3,020 / 15.048 s after crossover; 3,042 / 16.029 s after creator; 3,098 / 15.692 s after selector (3,077 passed, 21 skipped including the six prior skips). All runs passed after declaring exemptions. No existing tests or helpers were deleted or changed in this continuation. No Stryker runs or comparisons were needed for these additive contracts; the preceding batch's comparisons and deletions above remain unchanged.

**Continuation exemptions and observed failures.** Each failed fact has its own reasoned `FactExemptions` entry and `Assert.Skip(reason)`; declaration-only facts also skip explicitly.

| Implementation / fixture                  | Facts              | Observed failure or applicability reason                                                                                                                                                                  | Classification                                                                                  |
| ----------------------------------------- | ------------------ | --------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- | ----------------------------------------------------------------------------------------------- |
| SimulatedBinary / bounded real vectors    | C4                 | Generated parents inside `[-1,1]^4` produced children outside it. XML remarks explicitly require a separate clamp.                                                                                        | Not applicable by documented design.                                                            |
| BitUniform / fixed-cardinality BoolVector | C1, C2, C3, C4, C5 | Each failed at resolution with `InvalidOperationException`: `BoolVectorSearchSpace` is not a base of `FixedCardinalityBoolVectorSearchSpace`. C4 also disclaims cardinality in its contract.              | Not applicable to the run signature; not a crossover defect.                                    |
| EdgeRecombination / permutation           | C5                 | Not declared idempotent: code chooses a random tour start and either orientation, so equal tours need not produce the same vector. No failing C5 claim was made.                                          | Not applicable by design.                                                                       |
| Proportional / single objective           | S4, S5             | Not declared order-based: weights depend on objective magnitudes. Confirmed from `Select` and its existing tests; no XML description of this classification was found.                                    | Not applicable by design.                                                                       |
| LinearRank / single objective             | S1, S2, S3, S4, S5 | Each generated fact threw; a direct two-member reproduction with objectives `[1,2]`, count 2 and seed 42 throws `ArgumentOutOfRangeException` at `list[index]`. The one-based index reaches `list.Count`. | Fixed on 2026-12-04: the index is zero-based and `LinearRankSelectorTests` pins each rank edge. |
| DistinctParentPairs / single objective    | S2                 | For count 1 the result is `[null]`, which is not a population member; the final slot is also unfilled for other odd counts.                                                                               | Fixed by the operator migration; the contract passes.                                           |

Best and Worst have an additional S1 applicability limit: requests above population size are omitted because their `Take(count)` truncates at population size rather than rejecting the request. Counts 0, 1 and population size are still asserted. Neither has a whole-fact exemption. There are no creator or completeness-guard exemptions in this continuation.

**Code-derived properties for review.** C5 declarations come from `CrossParents`/`Cross`: weighted blends collapse for equal parents, position-copying preserves them, Order preserves the original permutation, while EdgeRecombination preserves tour edges rather than vector identity. UniformArithmetic uses an interior weight of 0.5 so equal-parent arithmetic is exact. Selector order classifications come from comparisons/ranks, objective-independent random draws, and the configured children of Elite, GenderSpecific and DistinctParentPairs. Proportional uses magnitudes. On one objective Pareto fronts give ranks, including ties; this does not assert order invariance for multi-objective crowding distances. Best/Worst's upper count limit comes from code, not documentation. Generated objective values are finite integers in `[-10,10]`, including ties, with distinct candidate IDs; `x³+x` is exact over this domain and preserves ties. This finite generator is a domain choice for the metamorphic relations, not a newly documented restriction on production selectors.

**Spec differences and remaining scope.** The selector guard inspects exported types in `HEAL.HeuristicLib.Operators` with a declared `IOperator<Selection, …>` role and closes their candidate parameter; an encoding-namespace guard would be vacuous for `int`. It does not depend on selector names or generate test configurations. C5 omits EdgeRecombination by declaration; C1-C5 on fixed-cardinality BitUniform cannot run through the required resolved executor. All other changes from unconditional facts are the exemptions above. At that continuation's complexity cut, T3 and T4 remained unwritten. The developer subsequently corrected F1/F6 to the library's `x+s` convention and optimum `-s`; the T4/T3 continuation below implements that corrected spec.

**B-1 to B-4 after the continuation.** Keep explicit factories plus reflection guards (B-1); guards need to follow the role's actual namespace and generic shape, as selectors demonstrate. Keep per-encoding name rows (B-2), with separate fixtures when the required search-space signature differs. Keep replacement conditional on mutation comparison (B-3); these additive tests supply no new replacement evidence. Keep per-fact exemptions with observed failures (B-4), distinguishing unsupported signatures and documented exclusions from the two selector defects. No algorithm contracts were trialled, so this run adds no algorithm-specific evidence for these decisions. Recommendations remain provisional.

Final continuation validation: Release build passed with the same 56 pre-existing warnings and none in the new files. Whole-solution whitespace and style checks passed with workspace-loading warnings and no reported formatting failures. Prettier `--write` and LF verification passed. The required whole-solution test run passed 3,626 cases (3,605 passed, 21 explicit skips, no failures) in 26.752 s; its core module took 14.511 s. Pre-existing tracked changes and the inspected untracked tests/spec/tool configurations match the original automatic checkpoint, normalizing line endings for the comparison. The plan was restored from that checkpoint after an encoding error during the update; its changes are confined to this subsection and appendix A. All work remains uncommitted.

**T4 continuation: algorithm contracts and oracles.** Added `IterativeAlgorithmContractTests.cs` and `AlgorithmOracleTests.cs`. A1-A4 cover GA, both ES strategies, NSGA2 and HillClimber through explicit name rows, without reflection. A5-A8 cover elitism, strict HillClimber improvements in both local-search modes, and direction reversal through `FuncProblem`. A9 uses GA, plus ES and HillClimber on three-dimensional Sphere; A10 independently filters the final NSGA2 population for nondominated ZDT1 points and measures vertical distance to the documented front (an upper bound on Euclidean distance). All selectors used have passing role contracts. Core: 3,098 cases / 16.225 s before; 3,128 / 17.548 s with both old and new tests (3,104 passed, 24 skips).

A4 exemptions: both ES modes produced 8 members after an initial 6 with `PopulationSize = 6`, `NumberOfChildren = 8`. Each fact is explicitly skipped as a possible production defect: replacement uses the offspring count. No documentation declaring initialization-only population size was found. HillClimber A4 is explicitly skipped as not applicable because it has no population-size setting. No other algorithm fact is exempted. ES/GA population sizing and HillClimber's strict rejection of ties were checked in code because no detailed narrative contract was found.

Seed 42 convergence observations and thresholds: GA 0.00001162507013279418 / 0.0002 (16 members, 100 generations); plus ES 4.5189648387907464e-13 / 1e-11 (16 initial members, 24 children, 100 generations); HillClimber 0.01567986241676898 / 0.2 (100-state cap, strength 1, one 128-member neighborhood batch); NSGA2 mean vertical distance 0.007730871648902497 / 0.1 (24 members, 60 generations, dimension 5). Every threshold exceeds ten times its observation. A9 does not claim comma-strategy convergence or monotonicity. Smaller HillClimber batches repeated the same forked draws across neighborhood batches: increasing `MaxNeighbors` from 32 to 256 did not change the first-improvement result 13.37497440854557 at strength 1. This is a possible production issue in neighborhood random-stream handling, inferred from `TryFindImprovement` and `BatchExecution`; the smoke test uses one batch. Individual passing algorithm facts take well under one second.

T4 mutation comparison (`StrykerOutput/2026-11-14.22-49-20`): 35/48 mutants killed overall (72.92%); the two old GA candidates killed 15, A2-A4 killed 15, with two old-only and two new-only kills. `MutationCompare.cs` returned 1. Both `GeneticAlgorithmSolvingTests.Complete_ReturnsPopulationWithinProblemSearchSpace` and `GeneticAlgorithmSolvingTests.Complete_ReturnsSameFinalStateAsStreamLastState` are retained: each kills the old-only mutants that force the mutation router's null branch to invoke `Mutate`. The new contract uses mutation rate 1, whereas those tests cover the null route at 0.5. No T4 test was deleted, and no post-deletion run is needed. Surviving mutants were inspected: type-support validation, the post-terminal exit, optional refinement and factory/default forwarding remain outside A2-A4's replacement claim; they are existing gaps rather than grounds for deleting old tests.

**T3 continuation: function contracts.** Added `SingleObjectiveTestFunctionContractTests.cs`, `ZDT/ZdtContractTests.cs` and a shared `TestSupport/TestFunctionAssertions.cs`, initially beside both old helpers and all old gradient facts. Explicit name rows cover the five standard functions, all three wrappers over Sphere and Rastrigin, and their gradient variants (17 single-objective cases), plus ZDT1, ZDT2, ZDT3, ZDT4 and ZDT6. ZDT5 is binary encoded and does not derive from `Zdt`; its existing tests remain. F1-F6 and Z1-Z3 are written, including every mixed domain corner, generated interior gradients, all declared symmetries, nonidentity transformations, and separate identity-rotation/unit-scaling checks. The corrected shift convention is `x+s`, with optimum `-s`.

Focused single-objective/meta tests: 104 cases, 81 passed, 23 applicability skips / 0.959 s. ZDT: 15 passed / 0.820 s. Core before deletion: 3,247 cases, 3,200 passed and 47 skips / 15.989 s. Release build: 56 pre-existing warnings, none in the new files.

T3 applicability exemptions (no observed failing claim and no possible production defect): F2 and F3 for the six nongradient wrapper instances (`Shifted`, `Scaled`, `Rotated`, each over Sphere/Rastrigin), because they expose no gradient; F3 for Ackley, because the radial norm is not differentiable at zero; F5 for Rosenbrock and the four shifted instances, because they are not symmetric about zero; F6 for the five base functions, because they are not meta-functions. Each row skips through `FactExemptions` and `Assert.Skip(reason)`. There are no ZDT exemptions. F2 excludes the Euclidean radius 1e-3 around Ackley's origin and uses central differences with step 1e-6 and absolute tolerance 1e-4 over 50 generated interior points.

Code-derived properties: meta-functions retain the base Min/Max even when their input transform reaches outside the base domain; F4 checks that advertised finite box. ZDT4 advertises the inherited [0,1] box, although its XML comment identifies the standard [-5,5] range for coordinates 2..n. ZDT6's real-valued inheritance and its g=1 set (trailing coordinates zero) were checked against its definition. The ZDT3 test asserts the specified g=1 curve relation, including portions dominated by other points on that curve; it does not claim that every generated parameter is nondominated. The closed-form zero minima and Rosenbrock's all-ones minimizer are independent oracles, not values read from production evaluation.

T3 replacement comparison (`StrykerOutput/2026-11-14.22-55-01`): the 13 old gradient facts killed 329 mutants; the new F2/Z2 rows killed 333, including four additional ZDT3 arithmetic mutants. No old-only kills; `MutationCompare.cs` returned 0. Overall 383/399 eligible mutants were killed (95.99%). Deleted exactly these facts:

- `SphereFunctionTests.EvaluateGradient_ShouldMatchFiniteDifferences`
- `RastriginFunctionTests.EvaluateGradient_ShouldMatchFiniteDifferences`
- `GriewankFunctionTests.EvaluateGradient_ShouldMatchFiniteDifferences`
- `AckleyFunctionTests.EvaluateGradient_ShouldMatchFiniteDifferences_AwayFromOrigin`
- `RosenbrockFunctionTests.EvaluateGradient_ShouldMatchFiniteDifferences`
- `ShiftedGradientTestFunctionTests.EvaluateGradient_ShouldMatchFiniteDifferences`
- `ScaledGradientTestFunctionTests.EvaluateGradient_ShouldMatchFiniteDifferences`
- `RotatedGradientTestFunctionTests.EvaluateGradient_ShouldMatchFiniteDifferences`
- `Zdt1Tests.EvaluateGradient_ShouldMatchFiniteDifferences`
- `Zdt2Tests.EvaluateGradient_ShouldMatchFiniteDifferences`
- `Zdt3Tests.EvaluateGradient_ShouldMatchFiniteDifferences`
- `Zdt4Tests.EvaluateGradient_ShouldMatchFiniteDifferences`
- `Zdt6Tests.EvaluateGradient_ShouldMatchFiniteDifferences`

Removed `SingleObjectiveTestFunctionHelper.cs` and `ZdtTestHelper.cs`; `CompositionTests.Decorators_ShouldComposeCorrectly` now uses `TestSupport/TestFunctionAssertions`. Other facts in all 13 classes remain. Core after deletion: 3,234 cases, 3,187 passed and 47 explicit skips / 17.117 s. Survivor review added a nonempty-domain assertion to F4 so a wrong Min cannot collapse or reverse the generated box. Remaining uncovered rules concern combined-function metadata and invalid dimensions, outside these valid-domain contracts; no replacement claim rests on them.

**B-1 to B-4 after T3/T4.** B-1: retain explicit factories and guards for operator roles; the explicit bounded function/algorithm lists in this spec need no reflection. B-2: name rows remain useful, with separate fixtures for incompatible problem/state signatures (population Sphere, population ZDT, single-solution Sphere); function rows share their numerical oracles. B-3: keep deletion conditional on mutation comparison. The function gradient replacement succeeded; the GA replacement failed because its configuration did not exercise the null mutation route, so both old facts stay. B-4: retain per-fact explicit skips and distinguish nonapplicability from production failures; ES population sizing is a new possible defect, while Ackley's nondifferentiability and wrappers without gradient APIs are exclusions. No production fix is included.

**Spec differences.** All T3/T4 fact IDs are represented. A4 on ES remains exempt pending a decision on population size versus offspring count. A4 does not apply to HillClimber. A9's ES smoke uses the plus strategy (A1-A4 still instantiate both). A10 uses vertical rather than nearest Euclidean distance, a conservative upper bound that is cheap and independently computable. HillClimber is capped with the existing termination wrapper through `IAlgorithm`, because that wrapper does not implement `IIterativeAlgorithm`. Functions are grouped as standard/meta name rows, and ZDT functions as real-valued name rows, instead of one empty class per function. F6 additionally checks nonidentity transformations; identity rotation and unit scaling are separate rows. No reflection, test-only production hooks, source changes or new warnings were introduced.

T3 post-deletion mutation run (`StrykerOutput/2026-11-14.22-58-34`): 389/399 killed (97.49%), zero previously killed mutants lost. F4's nonempty interval assertion killed six additional wrong-bound mutants. No per-function gradient fact or helper was restored. All original T1/T2 skipped rows and exemptions remain intact. T4 adds 284 test lines; the affected T3 tests/helpers total 754 → 853 lines (+99), including the new contracts/helper and the deletions above.

Final T4/T3 validation: Release build passed with 56 pre-existing warnings and none in the new files. Whole-solution whitespace and style verification passed; both emitted workspace-loading warnings, with no pre-existing formatting failures reported. Prettier `--write` and UTF-8/LF verification passed. The single final whole-solution run passed 3,762 cases (3,715 passed, 47 explicit skips, no failures) in 34.063 s; its core module took 19.863 s. Changes are confined to tests and this subsection/appendix A; prior work and all skips are preserved. No commit, staging, stash or branch switch was performed.

File inventory for this continuation: added `Algorithms/IterativeAlgorithmContractTests.cs`, `Algorithms/AlgorithmOracleTests.cs`, `Problems/TestFunctions/SingleObjectiveTestFunctionContractTests.cs`, `Problems/TestFunctions/ZDT/ZdtContractTests.cs` and `TestSupport/TestFunctionAssertions.cs` under `test/HeuristicLib.Tests`. Changed the 13 test files named in the deletion list plus `Problems/TestFunctions/MetaFunctions/CompositionTests.cs`; removed the two old helper files named above. Updated only section 5.5 and appendix A of this plan. No existing GA test file changed.

#### Recheck on the dev merge

The rework now sits on `09827092`. The algorithm tests use `RunStreaming` and `RunToCompletion`. Operator tests resolve executors from a scope bound to the problem, including the objective directions used by selector cases. The Evolution Strategy fixture links the same `ScaleAdaptation` to the strategy and the Gaussian mutator to reproduce the original trial setup.

The GA comparison (`StrykerOutput/2026-11-20.14-51-59`) found 15 mutants caught by the two retained tests and 15 caught by A2 to A4. Two mutants at the branch that bypasses mutation were caught only by the retained tests, and two in the iterative base were caught only by the new tests. Keep `RunToCompletion_ReturnsPopulationWithinProblemSearchSpace` and `RunToCompletion_ReturnsSameFinalStateAsRunStreamingLastState`.

A second run compared the deleted and replacement tests side by side in a temporary checkout of the same commit. Stryker selected the vector and function fixtures, with 769 cases in total, and ran with `--disable-bail`. Only the five vector files and `Problems/TestFunctions/**` were mutation targets.

| Comparison                                    | Old cases | Replacement cases | Mutants caught by old | Mutants caught by replacements | Caught only by old |
| --------------------------------------------- | --------- | ----------------- | --------------------- | ------------------------------ | ------------------ |
| Vector tests on the five vector files         | 120       | 148               | 105                   | 247                            | 0                  |
| Gradient tests on `Problems/TestFunctions/**` | 13        | 22                | 329                   | 333                            | 0                  |

The replacement gradient tests also caught the same four additional ZDT3 mutants as the original trial. No deleted test needed restoring based on the comparison. Two vector mutants crashed the test host and three timed out during the run. The counts in the table use the recorded `killedBy` test IDs.

The post-removal run (`StrykerOutput/dev-09827092-after-removals`) selected 481 current cases, including the full test-function fixture namespace. It retained every kill and timeout from the side-by-side run when matched by mutant ID and source location. The vector files had the same 451 kills, three timeouts and two test-host errors. The broader test-function selection caught 383 mutants and retained all 350 kills from the side-by-side run.

On 2026-11-20, the developer accepted a shared test helper for the operator completeness guards. `OperatorContractGuard` uses the existing Roslyn `SourceCompilation` to find public implementations of each declared role. Fixtures keep their explicit factories and exemptions. An operator that declares a candidate type parameter needs a fixture for the tested candidate or an exemption that explains its applicability limit.

The guard fixtures passed with their full lists. In the temporary checkout, removing one factory per role produced four failures naming the missing `NormalDistributedCreator`, `AlphaBetaBlendCrossover` (now `UniformArithmeticCrossover`), `GaussianMutator` and `BestSelector<TCandidate>`. The final whole-solution Release run passed 3,867 cases, with 48 skips and zero failures.

## 6. Decisions

The developer accepted D-T1 to D-T8 on 2026-11-13. D-T5 was revised from the recommendation to remove all reflection from tests.

| ID    | Question                                                                                                                                                   | Decision                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                          | Needed by |
| ----- | ---------------------------------------------------------------------------------------------------------------------------------------------------------- | --------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- | --------- |
| D-T1  | Should the framework in section 2 and the rules in section 4 become repository guidance in `test/README.md`, referenced from `AGENTS.md`?                  | Yes, after phase 1 has tried them on real tests, so the text reflects what worked.                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                | Phase 4   |
| D-T2  | Should `CsCheck` be added to the core and Experimental unit test projects?                                                                                 | Yes, after the step 0.2 spike.                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                    | Step 1.2  |
| D-T3  | Should Stryker.NET be added as a local tool with scoped manual runs, without a CI gate at first?                                                           | Yes, provided step 0.1 shows it runs on Microsoft.Testing.Platform or the VSTest fallback.                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                        | Phase 1   |
| D-T4  | Should vector contracts use a shared abstract generic test class in `TestSupport`, or only property tests per type?                                        | The abstract class with properties inside, as sketched in step 1.2. It keeps per-type reporting while writing each rule once.                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                     | Step 1.2  |
| D-T5  | How should tests treat reflection, and should the backlog sentence "Use reflection for compiled API shape" change?                                         | Reflection is generally avoided but not categorically prohibited. Step 3.4 replaces it where a simpler alternative exists and keeps it with a stated reason otherwise. The backlog sentence now prefers compile-time checks and Roslyn.                                                                                                                                                                                                                                                                                                                                                                                                                                                                                           | Step 3.4  |
| D-T6  | Is the cross-role equality theory of step 1.4 enough, or should an analyzer also enforce that configuration records hold collections only as `ValueArray`? | The theory now; the analyzer as a separate backlog item if the rule is broken again.                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                              | Step 1.4  |
| D-T7  | When a cited test is renamed or merged, is a mapping row in appendix C enough, leaving historical plans unchanged?                                         | Yes. Plans record decisions as taken.                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                             | Phase 1   |
| D-T8  | Which execution rules without documentation, found in step 3.1, should be documented rather than have their tests deleted?                                 | Decided per rule from the matrix, with the developer; no blanket answer.                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                          | Step 3.1  |
| D-T9  | How should operator settings behave outside their intended range?                                                                                          | Never throw for a setting value. Finite values run the ordinary formula, infinities follow IEEE, results clamp where the operator clamps, and `NaN` disables the setting's effect. Accepted 2026-12-04.                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                           | Step 2.2  |
| D-T10 | Should `WeightedRouter.AtRate` be an exact `draw < rate` threshold?                                                                                        | Yes. The weighted sampler sums weights as given unless the sum overflows or is below `2^-969`, where a draw times it could become subnormal, so `[rate, 1 - rate]` is exact for `AtRate` and `AppliedAtRate`. Accepted 2026-12-04.                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                | Step 2.3  |
| D-T11 | Is the exception wrapping of concurrent batches part of the contract?                                                                                      | Yes. Concurrent batches follow TPL and throw an `AggregateException` with the item failures; sequential batches throw the original exception. Accepted 2026-12-04.                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                | Step 3.1  |
| D-T12 | Which setting values outside the intended range should still throw?                                                                                        | Three tiers. Intended values run as documented, unintended values with an arguable behaviour get that behaviour, and values for which no behaviour can be determined throw. Rank selection with pressure one is uniform over all ranks, and the nonuniform mutator returns the parent after its schedule. Accepted 2026-12-04.                                                                                                                                                                                                                                                                                                                                                                                                    | Step 2.2  |
| D-T13 | Where do the shared real and integer vector bounds checks and blend arithmetic belong?                                                                     | With their owners, and both operator validation helper classes are removed. The search spaces reject `NaN` and inverted bounds at existing coordinates and offer that rule publicly as `AreValidBounds` and `ThrowIfInvalidBounds`. `BoundedRealVectorSearchSpace` adds `AreValidFiniteBounds` and `ThrowIfInvalidFiniteBounds` for operators that need finite bounds. Each pair shares one private rule, so exceptions are not needed for branching. The blend ends move to `BlendAlphaBetaCrossover` and the weighted average to `UniformArithmeticCrossover`. Range sampling in the random layer stays within finite bounds whose width overflows, and the blend crossover keeps one draw per coordinate. Accepted 2026-12-04. | Step 2.2  |

## 7. Expected outcome

Estimates, to be replaced by measurements in appendix A:

| Phase | Cases                                                | Test lines        | Signal change                                                                                                 |
| ----- | ---------------------------------------------------- | ----------------- | ------------------------------------------------------------------------------------------------------------- |
| 1     | −170                                                 | −2,200            | Shared behaviour tested once; equality checked by properties over generated values, including NaN and `-0.0`. |
| 2     | about −30 net; boundary rows added                   | −1,000            | Exact thresholds and neighbours covered for every documented setting; independent oracles for test functions. |
| 3     | set by the rule matrix; +25 from kitchen-sink splits | set by the matrix | Every execution test maps to a documented rule; remaining reflection has a stated reason.                     |

Success criteria:

- The mutation score of every targeted production file is at least its phase 0 baseline.
- Test lines per killed mutant fall for the targeted files.
- Every theory over a numeric setting has a partition comment and follows section 2.
- Every remaining use of `System.Reflection` in tests, beyond `typeof`, `IsAssignableTo` and exception messages, carries a comment giving its reason.

### Completion audit

The vector, collection, operator and function rework and the contributor guidance are in place. The mutation
comparisons recorded per step show which removals preserved coverage. Phase 0 recorded a per-file baseline for
five vector files. For the other targeted files, the staged before-and-after comparisons in each step are the
available baseline.

The five-file rerun used Stryker 5.1.0 with string mutations enabled, as in phase 0. The number of eligible
mutations matched for every file. Report `StrykerOutput/2026-12-01.15-59-33` records the results.

| File               | Phase 0 killed | Current killed | Eligible mutations |
| ------------------ | -------------: | -------------: | -----------------: |
| `Vector.cs`        |             35 |             33 |                 36 |
| `BoolVector.cs`    |             42 |             42 |                 43 |
| `IntegerVector.cs` |            107 |            111 |                165 |
| `Permutation.cs`   |             27 |             32 |                 39 |
| `RealVector.cs`    |            167 |            236 |                309 |
| Total              |            378 |            454 |                592 |

The two fewer kills in `Vector.cs` are display-string mutations. Step 3.5 deliberately removed format assertions
for undocumented output. The other survivor removes each element from the hash calculation. A constant hash
still satisfies the equality contract. Six timeouts and two runtime errors in the new report are excluded from
the kill counts.

The direct vector fixtures and their shared contract use 1,914 C# lines today, compared with 2,809 tracked lines
at `8e22bee2`. Dividing by the respective whole-suite kills gives 4.22 and 7.43 lines per kill. The phase 0
kill counts included the uncommitted pilot tests. The historical line count includes tracked files only.

The [parameter inventory](#step-21-inventory-documented-parameter-semantics) still has undecided numeric inputs
for blends, binary crossover, mutation and selectors. [Step 2.2](#step-22-boundary-tables-at-the-owner) also records
skipped exchange threshold cases, and [step 2.3](#step-23-forwarding-tests-get-one-row-per-class) records a skipped
routing precision case. The [algorithm trial](#trial-batch-2) records the Evolution Strategy population size exemption.

[Appendix D](#appendix-d-execution-rule-matrix) covers all 48 fixtures. It individually cites 69 tests across
run lifecycle, result lookup, batch, concurrency, Cycle, Pipeline and external termination,
[92 across substitution and scope resolution](#individual-substitution-and-scope-resolution-tests),
[16 across compatibility and typed resolution](#individual-compatibility-and-typed-resolution-tests),
[179 across observation and analysis](#individual-observation-and-analysis-tests),
[54 across operator ownership, lifecycle and binding](#individual-operator-ownership-lifecycle-and-binding-tests),
[54 across roles, topology and contracts](#individual-role-topology-and-contract-tests) and
[74 across budgets and deferred resolution](#individual-budget-and-deferred-resolution-tests). Of the last 182, 13
are also named in the rule tables.

The method-level pass removed nine tests that repeated a surviving test or only exercised fixture code, renamed
four whose names disagreed with their assertions, and added budget tests for a failing child, a budget placed before
the analysis and the random number draws of the mutation rate's extremes. Two findings were rejected:
`OperatorCountBudgetAlgorithmTests.OperatorBudget_KeepsAnalysisObservationsOnTheCountedOperator` tests a candidate
budget rather than a duration budget and was strengthened instead, and the empty child list really is handled
differently by `MultiOperator`, the routers and the combining terminators, which the documentation now states.

The substitution suite verifies unchanged predicate exceptions and repeated application across separate calls.
Problem binding verifies recovery after preflight rejects a declared child, and observation verifies that a failed
evaluation publishes nothing and a later successful call is observed through the same executor.
Every theory over a numeric setting now states its partition, and every remaining reflection use in the tests states
why metadata is needed. `LayerDependencyTests.MainAssembly_DoesNotReferenceExperimental` duplicated
`AssemblyDependencyTests.Main_DoesNotReferenceExperimental` and was removed.
Candidate-count budgets now exercise zero and negative limits before the selected crossover does any work.

## Appendix A: progress record

| Step                                          | Date       | Cases before → after                                                                | Lines before → after                             | Targeted files                                                                                                                                                                                                         | Mutation score before → after                                                                                                                               |
| --------------------------------------------- | ---------- | ----------------------------------------------------------------------------------- | ------------------------------------------------ | ---------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- | ----------------------------------------------------------------------------------------------------------------------------------------------------------- |
| baseline                                      | 2026-11-13 | 3,340                                                                               | 55,542                                           | —                                                                                                                                                                                                                      | not measured                                                                                                                                                |
| phase 0 pilot                                 | 2026-11-13 | core 2,816 → 2,867, nothing deleted                                                 | +296                                             | `Vector.cs` and the four vector types                                                                                                                                                                                  | `Vector.cs` 33/36 → 35/36                                                                                                                                   |
| steps 1.1–1.2, vector types (prototype)       | 2026-11-13 | core 2,867 → 2,755                                                                  | core 40,156 → 39,269 (−887 against the baseline) | `Vector.cs` and the four vector types                                                                                                                                                                                  | no kill lost; `Vector.cs` 35/36                                                                                                                             |
| boundary trial, `RandomCrossover.Bias`        | 2026-11-14 | core 2,755 → 2,761                                                                  | test file 102 → 110 (+8)                         | `RandomCrossover.cs`                                                                                                                                                                                                   | old 3/4 → new 4/4; no kill lost                                                                                                                             |
| boundary trial, `RandomExtensions.NextBool`   | 2026-11-14 | core 2,761 → 2,767                                                                  | test file +6                                     | `RandomExtensions.cs`                                                                                                                                                                                                  | `NextBool` old 1 → new 2; no kill lost                                                                                                                      |
| trial batch 2, T1 boundaries                  | 2026-11-14 | core 2,767 → 2,882                                                                  | targeted test files 1,394 → 1,568 (+174)         | `RandomExtensions.cs`, `RealVector.cs`, `IntegerVector.cs`, `Permutation.cs`                                                                                                                                           | random old 12 → new 21; clamp 42 → 100; swap 7 → 19; no kill lost                                                                                           |
| trial batch 2, T2 mutator/G                   | 2026-11-14 | core 2,882 → 2,930                                                                  | BitSwap tests plus contracts 91 → 285 (+194)     | `BitSwapMutator.cs`                                                                                                                                                                                                    | membership old 15 → new 15; 24/27 overall before and after; no kill lost                                                                                    |
| trial batch 2, T2 crossover/G                 | 2026-11-14 | core 2,930 → 3,020                                                                  | +242                                             | encoding crossover role contracts                                                                                                                                                                                      | additive; no deletion or mutation comparison                                                                                                                |
| trial batch 2, T2 creator/G                   | 2026-11-14 | core 3,020 → 3,042                                                                  | +161                                             | encoding creator role contracts                                                                                                                                                                                        | additive; no deletion or mutation comparison                                                                                                                |
| trial batch 2, T2 selector/G                  | 2026-11-14 | core 3,042 → 3,098                                                                  | +195                                             | single-objective selector role contracts                                                                                                                                                                               | additive; no deletion or mutation comparison                                                                                                                |
| trial batch 2, T4 algorithms                  | 2026-11-14 | core 3,098 → 3,128                                                                  | +284                                             | GA, both ES modes, NSGA2, HillClimber; GA/base mutation scope                                                                                                                                                          | 35/48 overall; old 15, new 15, 2 old-only; retained both GA facts                                                                                           |
| trial batch 2, T3 functions                   | 2026-11-14 | core 3,128 → 3,234 (3,247 before deletion)                                          | affected tests/helpers 754 → 853 (+99)           | `Problems/TestFunctions/**`                                                                                                                                                                                            | old 329 → new 333; 0 old-only; post-deletion 383/399 → 389/399; no kill lost                                                                                |
| Bool-vector operator thresholds               | 2026-11-30 | 2 smoke cases → 15 boundary and default cases                                       | `BoolVectorOperatorTests.cs` 80 → 126            | `RandomBoolVectorCreator.cs`, `BitFlipMutator.cs`, `RandomExtensions.cs`                                                                                                                                               | 6 → 14 detected mutations, none lost                                                                                                                        |
| Elite-count boundaries                        | 2026-11-30 | 7 facts → 18 theory rows                                                            | two test files 154 → 105                         | `BestSelector.cs`, `EliteSelector.cs`, `ElitismReplacer.cs`                                                                                                                                                            | 14 → 14 detected mutations, none lost                                                                                                                       |
| Mate-selection attempt limit                  | 2026-11-30 | 1 case → 5 cases                                                                    | `SelectorCompositionTests.cs` 71 → 131           | `DistinctParentPairsSelector.cs`                                                                                                                                                                                       | 11 → 25 detected mutations, none lost                                                                                                                       |
| Polynomial mutation settings                  | 2026-11-30 | 3 facts → 6 cases                                                                   | `PolynomialMutatorTests.cs` 50 → 57              | `PolynomialMutator.cs`                                                                                                                                                                                                 | 28 → 35 detected mutations, one from the retained fixed-coordinate fact                                                                                     |
| Permutation validation and vector enumeration | 2026-11-30 | 14 old cases → 7 construction rows, with enumeration added to the existing contract | two test files 500 → 444                         | `Permutation.cs`, `Vector.cs`                                                                                                                                                                                          | All old construction mutations and reset coverage retained across the new table and vector contract                                                         |
| Permutation search-space boundaries           | 2026-11-30 | 8 facts → 10 theory rows                                                            | `PermutationSearchSpaceTests.cs` 86 → 36         | `PermutationSearchSpace.cs`                                                                                                                                                                                            | The replacement rows caught the single mutation caught by the older facts                                                                                   |
| Integer and real search-space bounds          | 2026-11-30 | 23 facts → 39 theory rows                                                           | two test files 386 → 154                         | `IntegerVectorSearchSpace.cs`, `BoundedRealVectorSearchSpace.cs`, `Vector.cs`                                                                                                                                          | 31 → 39 detected mutations, none lost in the comparison                                                                                                     |
| Migrated operator consolidation               | 2026-12-04 | core → 3,771 after merging the operator fixtures added by `main`                    | −176 test lines net                              | the migrated crossover, mutator and selector tests; `LinearRank` index fix                                                                                                                                             | No killed mutant lost; the added cases restored three that the merged tests had caught                                                                      |
| Unusual setting values (D-T9 to D-T11)        | 2026-12-04 | core 3,771 → 3,888, skips 44 → 39                                                   | test sources 60,750 → 61,158 (+408)              | `RealVectorOperatorValidation.cs`, the blend, arithmetic and SBX crossovers, the BGA, nonuniform, Gaussian and polynomial mutators, `NPointCrossover.cs`, the tournament and rank selectors, `WeightedIndexSampler.cs` | 81.53 % on the 11 changed files (392 killed, 23 timeouts, 71 survived, 23 uncovered); no baseline run, survivors are mostly in untouched or equivalent code |

## Appendix B: reproducing the measurements

Discovered cases per suite, after a Release build:

```powershell
& "test/HeuristicLib.Tests/bin/Release/net10.0/HEAL.HeuristicLib.Tests.exe" -list tests -preEnumerateTheories
```

Count the lines that start with `HEAL.`. Without `-preEnumerateTheories` the runner lists one entry per theory instead of one per row.

Tracked test lines:

```bash
git ls-files test/HeuristicLib.Tests | grep '\.cs$' | xargs cat | wc -l
```

Comparing old and replacement tests in a Stryker report:

1. Match the fully qualified names of the old and replacement tests against `testFiles` in `mutation-report.json` and collect their IDs. Verify that each list has the expected test names and count.
2. For each mutant, check whether its `killedBy` IDs intersect each test list. Record mutants killed only by the old tests and mutants killed only by the replacements.
3. For each old-only kill, preserve the test that caught it or add a replacement case that catches it. Record the counts and any timeouts or test-host errors with the results.

Test names cited in plans: write the method names from the listing above to a file and search `plans/*.md` for whole-word matches, for example `grep -ohwF -f names.txt plans/*.md | sort -u`.

## Appendix C: renamed and merged tests

| Old test                                                                                 | New test or theory row                                                                                                                                      | Cited in           |
| ---------------------------------------------------------------------------------------- | ----------------------------------------------------------------------------------------------------------------------------------------------------------- | ------------------ |
| `OperatorOwnershipTests.PublicApi`                                                       | Named configuration, stateless domain result, optional resolution, successful `TryResolve` and consumer-defined operation cases in `OperatorOwnershipTests` | § 1.2 and step 3.2 |
| `OperationBindingTests.CandidateMetricRejectionPrecedesPrivateDataConstruction`          | `OperationBindingTests.CandidateCounting_RejectsAnOperationWithoutCandidateWorkBeforeConstructingIt`                                                        | appendix D         |
| `RoleResolutionTests.StatefulLeaf_ChildObservationKeepsStateAndCreatesItOnce`            | `RoleResolutionTests.StatefulLeaf_ChildScopeObservationBuildsItsOwnStateAndKeepsTheParents`                                                                 | appendix D         |
| `RoleResolutionTests.StatefulLeaf_CreatesStateOnFirstBuildAndEachOwningStateKeepsItsOwn` | `RoleResolutionTests.StatefulLeaf_EachScopeBuildsItsOwnPrivateFields`                                                                                       | appendix D         |
| `OperatorOwnershipTests.PreparationFailure_RejectsFurtherResolutionInTheSameScope`       | `OperatorOwnershipTests.ConstructionFailure_RejectsFurtherResolutionInTheSameScope`                                                                         | appendix D         |
| `TopologyResolutionTests.StateCreationFailure_EndsTheScopeTreeAndDoesNotResolveChildren` | `TopologyResolutionTests.StateCreationFailure_EndsTheScopeTreeAndIsRetriedInANewScope`                                                                      | appendix D         |

## Appendix D: execution rule matrix

### Operator resolution and lifecycle

| Rule and source                                                                                                                                                                                                                                                                                                                                                                                                                 | Tests                                                                                                                                                                                                                         | Action                                                                                                                                                             |
| ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- | ----------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------ |
| Naming preserves the child executor and gives the wrapper a separate selectable configuration. [Execution resolution](../docs/contributing/architecture/execution-resolution.md#substitution-and-ordering)                                                                                                                                                                                                                      | `OperatorOwnershipTests` named-configuration and stateless mutation cases                                                                                                                                                     | Keep executor, state and configuration identity checks.                                                                                                            |
| Scope caches key by configuration and problem reference. Compatible typed views reuse the executor and unshared child scopes keep independent entries. [Results and construction](../docs/contributing/architecture/execution-resolution.md#results-and-construction).                                                                                                                                                          | `OperatorOwnershipTests`, `ExecutorResolutionTests`, `ResolutionScopeTests` and `ConfigurationSharingTests` cache, typed view and scope independence cases.                                                                   | Keep equal records separate and check both parent/child resolution orders.                                                                                         |
| A newly resolved composite retains its resolved children. Deferred construction resolves through the retained scope. [Construction hooks](../docs/contributing/architecture/execution-nodes.md#construction-hooks), [Wrapping and multi operators](../docs/contributing/architecture/operator-implementation.md#wrapping-and-multi-operators).                                                                                  | `RebindingInAChildScope_KeepsTheEarlierExecutorsChild`, `CompositeResolvedInAChildScope_UsesTheScopesExistingChildExecutor`, `ExecutorResolutionTests` child binding and deferred dependency cases.                           | Keep identity and invocation results.                                                                                                                              |
| Construction rejects recursive requests. A failed construction propagates and ends the scope tree. [Failures and lifetime](../docs/contributing/architecture/execution-resolution.md#adaptation-failures-and-lifetime), [ResolutionScope](../src/HeuristicLib/Execution/ResolutionScope.cs).                                                                                                                                    | `OperatorOwnershipTests`, `ExecutorResolutionTests` and `ResolutionScopeTests` recursive construction, preparation failure, propagation and new-root cases.                                                                   | Keep operator-to-operator and operator-to-node cycles, including recursion across sibling scopes. Keep the case where an enclosing build catches a nested failure. |
| Executors live with their owning scopes. [Execution node ownership](../docs/contributing/architecture/execution-nodes.md#ownership), [Failures and lifetime](../docs/contributing/architecture/execution-resolution.md#adaptation-failures-and-lifetime).                                                                                                                                                                       | `EachScope_ConstructsPrivateStateForAConsumerDefinedRole`, `LiveRootAndSource_DoNotRetainDiscardedChildExecutors`, `ExecutorResolutionTests.Lifetimes` weak-reference cases and `Cycle_DiscardedExecutorReleasesItsObserver`. | Keep cases with a live root, a retained deferred executor and different discarded children.                                                                        |
| Consumer-defined roles use the same resolution and recommendation contracts. [Developer guidelines § 3.3 and § 8.11](../docs/contributing/developer-guidelines.md)                                                                                                                                                                                                                                                              | `OperatorOwnershipTests` consumer-defined operation, optional resolution and successful `TryResolve` cases                                                                                                                    | Keep the typed calls and fresh recommendation semantics.                                                                                                           |
| Invocation wrappers preserve domain results and candidate work according to the operation. [Developer guidelines § 4.19](../docs/contributing/developer-guidelines.md), [Results and construction](../docs/contributing/architecture/execution-resolution.md#results-and-construction)                                                                                                                                          | `OperationBindingTests`, `StatelessEvaluation_ReturnsTheObjectiveVectorFromTheDomainMethod`, `WrappedInterception_ReturnsTheExactStateAndReportsNoCandidateWork`                                                              | Name operation cases. Keep all candidate-work checks.                                                                                                              |
| Wrappers use ordinary `try`/`finally`. [Operation-parameterized operators](../docs/contributing/architecture/execution-resolution.md#operation-parameterized-operators).                                                                                                                                                                                                                                                        | `OperatorLifecycleTests` success, failure, cancellation, aggregate failure and nested invocation cases. `OperatorInspectionTests` nested timing cases.                                                                        | Keep exception identity, throw site, exact call order and cleanup.                                                                                                 |
| Timing includes failed calls and honors the configured wrapper order. Counters and durations can accumulate in a result shared by executors of one run. [Inspection and budgets](../docs/contributing/architecture/execution-resolution.md#inspection-and-budgets), [Substitution and ordering](../docs/contributing/architecture/execution-resolution.md#substitution-and-ordering).                                           | `OperatorLifecycleTests` duration, timestamp failure and timing order cases. `OperatorInspectionTests` run isolation, operation and timer failures, and nested timing.                                                        | Keep entry and cleanup failure cases, both wrapper orders and independent run accumulators.                                                                        |
| A shared node is built in a private child scope of the nearest sharing owner. A new sharing declaration is valid until a scope at or below that owner starts resolving the configuration. Repeating an existing declaration is idempotent. [Shared configurations](../docs/contributing/architecture/execution-resolution.md#shared-configurations), [ResolutionScope.Share](../src/HeuristicLib/Execution/ResolutionScope.cs). | `ResolutionScopeTests` explicit sharing cases, `ConfigurationSharingTests` nearest owner and composite slots, `DeferredAlgorithmResolutionTests` attempts to share during or after resolution.                                | Keep late declaration before first use, rejection after first use, and children shared only by their own declarations.                                             |

### Operator contracts and compatibility

| Rule and source                                                                                                                                                                                                                                                                                                                     | Tests                                                                                                                                 | Action                                                                                                                                   |
| ----------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- | ------------------------------------------------------------------------------------------------------------------------------------- | ---------------------------------------------------------------------------------------------------------------------------------------- |
| An operator configuration names its operation and candidate. Its executor is constructed for the run's search space, problem and state. [Arities](../docs/contributing/architecture/operator-implementation.md#arities), [Inputs and executors](../docs/contributing/architecture/operator-implementation.md#inputs-and-executors). | `OperatorTopologyTests` role arity and state variance, `RoleContractArityTests`, `BoundRoleResolutionTests`.                          | Check the exact compiled variance and use typed calls for successful and rejected bindings.                                              |
| A configuration declares its child slots, and each executor retains the children it resolved. [Wrapping and multi operators](../docs/contributing/architecture/operator-implementation.md#wrapping-and-multi-operators).                                                                                                            | `OperatorTopologyTests` declared members, `TopologyResolutionTests` state and child construction, `MixedOperatorResolutionTests`.     | Check public configuration slots, private executor dependencies, child order, and repeated references within each scope.                 |
| Run signature and declared child compatibility are checked before construction. [Types are checked before anything is built](../docs/extend/how-execution-works.md#types-are-checked-before-anything-is-built), [Results and construction](../docs/contributing/architecture/execution-resolution.md#results-and-construction).     | `OperatorCompatibilityTests`, `ExecutionSupportTests`, `ProblemBindingTests`, `RoleResolutionTests`, and `TypedResolutionScopeTests`. | Keep compile-time compatibility distinct from runtime preflight. Preserve the failure reasons, child mapping and compatible scope reuse. |
| Typed boundaries restrict the operation and candidate. Each candidate configuration exposes a single construction hook. [Arities](../docs/contributing/architecture/operator-implementation.md#arities), [Construction hooks](../docs/contributing/architecture/execution-nodes.md#construction-hooks).                             | `OperatorContractCompilationTests` allowed and rejected operator, algorithm, substitution and construction hook declarations.         | Keep compile-time checks with a valid control for each declaration.                                                                      |

### Substitution and configuration

| Rule and source                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                | Tests                                                                                                                                                                              | Action                                                                                                                             |
| ---------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- | ---------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- | ---------------------------------------------------------------------------------------------------------------------------------- |
| Substitutions use the declared configuration graph and select by reference, type, predicate or a supplied comparer. [Substitution with `Substitute`](../docs/guide/fundamentals/configurations.md#rewriting-a-graph-with-substitute).                                                                                                                                                                                                                                                                                                          | `SubstitutionTests` target, declared parameter, and type selection cases.                                                                                                          | Verify default and explicit reference matching on two value-equal configurations. Keep the value-comparer case.                    |
| A substitution copies only affected paths, preserves shared references, and applies one list in order. [What `Substitute` guarantees](../docs/guide/fundamentals/configurations.md#what-substitute-guarantees).                                                                                                                                                                                                                                                                                                                                | `SubstitutionTests` graph, ordering, slot and sharing cases.                                                                                                                       | Exercise selection of introduced wrappers in one call and separate calls. Keep reference checks for unchanged siblings and copies. |
| Expansion returns the same depth-first substitution instances in application order. One call applies a repeated substitution once at its last position. Recursive containment fails, including on concurrent first expansion. [Substitution and ordering](../docs/contributing/architecture/execution-resolution.md#substitution-and-ordering), [SubstitutionGroup.Expand](../src/HeuristicLib/Execution/SubstitutionGroup.cs).                                                                                                                | `SimpleAnalysisTests` single and grouped expansion, including concurrent expansion of mutually containing groups, and `SubstitutionTests` ordered and repeated substitution cases. | Keep both orders of application and the cyclic group checks, including overlapped entry through different groups.                  |
| Role-based selection reaches declared children, including children of composites and deferred algorithms. Applying mutation at a rate routes candidates between the configured source and the no-change alternative. [Select by type or predicate](../docs/guide/fundamentals/configurations.md#select-by-type-or-predicate), [Conditional application](../docs/guide/fundamentals/operator-composition.md#conditional-application), [Deferred construction](../docs/contributing/architecture/execution-resolution.md#deferred-construction). | `MutatorSelectionTests` role selection, implicit rate parity, per-source counts and paused invocation isolation.                                                                   | Keep the two algorithm callers, the seeded comparison against explicit placement and zero source calls at nonmutating rates.       |

### Runs, results and deferred algorithms

| Rule and source                                                                                                                                                                                                                                                                                                                                                                                                                                                                                  | Tests                                                                                                                                                                                                                                                                                                                                                                             | Action                                                                                                           |
| ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------ | --------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- | ---------------------------------------------------------------------------------------------------------------- |
| An explicit run starts when the first stream is requested. One active stream owns the iterator. Disposal and ordinary cancellation pause it, and resuming reuses the same executor and iterator. [Pause and resume an explicit run](../docs/guide/execution/running-algorithms.md#pause-and-resume-an-explicit-run).                                                                                                                                                                             | `AlgorithmRunTests` methods `Stream_ResolvesOnceBeforeEnumerationAndKeepsTheExecutorsOnResume`, `Cancellation_PausesAndAllowsResume`, `PausedRun_ContinuesTheSameExecution`, `CompetingStream_IsRejectedWithoutFailingTheActiveExecution`.                                                                                                                                        | Keep early disposal, cancellation by each token, and requests for a second stream before and during enumeration. |
| Completion and failure dispose the iterator. Execution failures and terminal cancellation end the run, and the terminal outcome controls what happens when cleanup also fails. [Pause and resume an explicit run](../docs/guide/execution/running-algorithms.md#pause-and-resume-an-explicit-run).                                                                                                                                                                                               | `AlgorithmRunTests` methods `AlgorithmFailure_IsTerminal`, `ResolutionFailure_IsTerminal`, `CompletedRun_ReturnsAnEmptyStream`, `IteratorFailure_IsTerminalAndDisposesOnce`, `CompletionDisposalFailure_IsTerminalAndPreservesTheException`, `TerminalCancellation_DisposesOnceAndRemainsCanceled`.                                                                               | Keep setup, iteration, completion and terminal cancellation outcomes.                                            |
| One root table owns lazily constructed results. Sharing an analyzer leaves the run-owned result available to collectors and callers. [Shared configurations](../docs/contributing/architecture/execution-resolution.md#shared-configurations).                                                                                                                                                                                                                                                   | `RunResultsTests` methods `AnAnalyzerHasOneResultPerRun_CreatedAtItsFirstLookup`, `SharingAnAnalyzer_DoesNotNarrowItsRunResult`, `ConcurrentLookupsAcrossChildScopesPublishOneResult`, `AnalyzersMatchByReference`, `ACounterHeldByAWiderType_StillCountsForTheRun`.                                                                                                              | Keep identity and concurrent first publication checks.                                                           |
| Failed resolution ends the scope tree. Published results remain readable, and a first result lookup still works after resolution fails. A recursive result request raises `InvalidOperationException`. [Adaptation, failures and lifetime](../docs/contributing/architecture/execution-resolution.md#adaptation-failures-and-lifetime), [RunResults.Result](../src/HeuristicLib/Execution/Results/RunResults.cs), [ResolutionScope.RunResult](../src/HeuristicLib/Execution/ResolutionScope.cs). | `RunResultsTests` methods `AnAnalyzerBuildingOnItself_IsRejected`, `ResultsStayReadableAfterAConstructionFailure`, `AConfigurationReadingItsOwnResult_IsAnErrorInsteadOfAStackOverflow`, `AResultOfAFailedRun_StaysReadableEvenIfNeverBuilt`.                                                                                                                                     | Keep result lookup after failed resolution and recursive access checks.                                          |
| A failed result lookup propagates the exception and publishes no result for that configuration. A later lookup in the same run can retry creation. [Adaptation, failures and lifetime](../docs/contributing/architecture/execution-resolution.md#adaptation-failures-and-lifetime), [RunResults.Result](../src/HeuristicLib/Execution/Results/RunResults.cs).                                                                                                                                    | `RunResultsTests.FailedResultCreationPublishesNothingAndCanRetry`.                                                                                                                                                                                                                                                                                                                | Verify the original exception, continued use of the scope, successful retry and cached result.                   |
| A caller can look up a result while another thread builds an executor in the same scope tree, including when construction looks up the same result. [Adaptation, failures and lifetime](../docs/contributing/architecture/execution-resolution.md#adaptation-failures-and-lifetime), [RunResults](../src/HeuristicLib/Execution/Results/RunResults.cs).                                                                                                                                          | `RunResultsTests.ConcurrentLookupAndConfigurationConstruction_ReturnTheSameResult`.                                                                                                                                                                                                                                                                                               | Verify that both calls complete and return the same result instance.                                             |
| Elapsed time measures iterator advancement, including failed and canceled calls. It excludes paused intervals and direct scope calls. [Clocks](../docs/contributing/architecture/analyzers.md#clocks).                                                                                                                                                                                                                                                                                           | `RunResultsTests` methods `Elapsed_CountsOnlyCallsAdvancingTheRunIterator`, `DirectScopeExecution_LeavesElapsedAndElapsedClockAtZero`, `Elapsed_PauseAndCancellationExcludeTimeBeforeResume`, `Elapsed_StaysLiveDuringAnAwaitAndStopsAfterFailureOrTerminalCancellation`, `ElapsedClock_ReadsTheTimeOfEachObservation`.                                                           | Keep live reads during an await, pause and both cancellation paths.                                              |
| Cycle forwards state and resolves fresh children on each turn. Sharing retains the same child and private dependencies inside the declaring scope. [Deferred construction](../docs/contributing/architecture/execution-resolution.md#deferred-construction), [Sharing executors](../docs/guide/fundamentals/configurations.md#sharing-executors).                                                                                                                                                | `CycleAlgorithmTests` methods `CycleAlgorithm_RunStreaming_RepeatsStagesAndPassesStateAcrossCycles`, `CycleAlgorithm_SharingItsAlgorithm_KeepsOneExecutorWithPrivateChildren`, `CycleAlgorithm_RequestedForANarrowerProblem_UsesTheExecutorOfItsScope`. `ConfigurationSharingTests` across Cycle turns and `DeferredAlgorithmResolutionTests` Cycle sharing and activation cases. | Keep ownership, independent runs, state forwarding and cache retention while an inner budget restarts.           |
| Pipeline forwards each stage's output to the next. Each stage has a fresh child scope and the same run results. [Deferred construction](../docs/contributing/architecture/execution-resolution.md#deferred-construction).                                                                                                                                                                                                                                                                        | `PipelineAlgorithmTests` methods `PipelineAlgorithm_RunStreaming_PassesEachStageResultToNextStage`, `PipelineAlgorithm_RunScopedAnalyzer_ObservesInnerStages`, `PipelineAlgorithm_CreatesEachStageWithPrivateDependencies`. `Pipeline_StagesAreFreshAndDoNotPublishStateToTheirParent` and `PausedDeferredStream_KeepsItsObservationContextForLaterActivations`.                  | Keep private dependencies, cross-stage state and shared result tests.                                            |
| Cycle and Pipeline resolve a child only when its activation starts. [Deferred construction](../docs/contributing/architecture/execution-resolution.md#deferred-construction).                                                                                                                                                                                                                                                                                                                    | `CycleAlgorithmTests.CycleAlgorithm_ChecksCancellationBeforeCreatingAChildExecution`, `PipelineAlgorithmTests.PipelineAlgorithm_ChecksCancellationBeforeCreatingAStageExecution` and `PausedDeferredStream_KeepsItsObservationContextForLaterActivations`.                                                                                                                        | Keep the cancellation check before each kind of activation and verify pause/resume through both compositions.    |
| Cycle and Pipeline require at least one configured stage at construction and retain a snapshot of their stage lists. Cycle also rejects an empty stage list at resolution. [CycleAlgorithm](../src/HeuristicLib/Algorithms/Composition/CycleAlgorithm.cs), [PipelineAlgorithm](../src/HeuristicLib/Algorithms/Composition/PipelineAlgorithm.cs).                                                                                                                                                 | `CycleAlgorithmTests` methods `CycleAlgorithm_RequiresAtLeastOneAlgorithm`, `CycleAlgorithm_WithoutAlgorithms_IsReportedWhenBuilt`. `PipelineAlgorithmTests` methods `PipelineAlgorithm_RequiresAtLeastOneAlgorithm`, `PipelineAlgorithm_SnapshotsAlgorithms`.                                                                                                                    | Keep constructor rejection, Cycle resolution rejection after rewriting, and the snapshot of caller-owned data.   |
| A nonpositive cycle limit yields no cycles. The limit counts whole cycles even if a stage or a cycle produces no state. [CycleAlgorithm.MaximumCycles and its executor](../src/HeuristicLib/Algorithms/Composition/CycleAlgorithm.cs).                                                                                                                                                                                                                                                           | `CycleAlgorithmTests` methods `CycleAlgorithm_WithNonpositiveMaximumCycles_RunsNoCycles`, `CycleAlgorithm_RetriesCyclesWithoutProgressUntilMaximumCycles`, `CycleAlgorithm_ContinuesWhenALaterChildProducesProgress`.                                                                                                                                                             | Keep zero and negative limits and distinguish an empty turn from all turns being empty.                          |
| Independent analyzers can collect from the same boundary within a run. Their results span all Cycle turns. [Analyzer architecture](../docs/contributing/architecture/analyzers.md).                                                                                                                                                                                                                                                                                                              | `CycleAlgorithmAnalysisTests.SeveralAnalyzers_ObserveTheSameOperatorIndependently`.                                                                                                                                                                                                                                                                                               | Keep the independent result checks across repeated calls.                                                        |

### Batch execution and concurrency

| Rule and source                                                                                                                                                                                                                                                                                                                                                                                                                      | Tests                                                                                                                                                                                                                                                                                                                  | Action                                                                                                      |
| ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------ | ---------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- | ----------------------------------------------------------------------------------------------------------- |
| Sequential execution completes inputs in order. Concurrent execution can overlap work up to its configured limit, including a limit of one. [Control concurrency](../docs/guide/execution/experiments.md#control-concurrency).                                                                                                                                                                                                       | `BatchExecutionTests` methods `Sequential_ProcessesInputsInOrder`, `Concurrent_DoesNotExceedMaximumConcurrency`, `Concurrent_RunsOperationsConcurrently`. `ExecutionConcurrencyTests.Factories_PreserveSchedulingKindAndLimit`.                                                                                        | Keep the distinction between the limit and its scheduling category and verify execution separately.         |
| Each batch item has a fork keyed by its position. The batch keeps its result order across degrees of parallelism. Empty inputs produce empty results without invoking the operation. [Parallel work](../docs/guide/execution/randomness.md#parallel-work), [Developer guidelines § 4.15](../docs/contributing/developer-guidelines.md#§-4-15-keep-single-candidate-batching-explicit-and-deterministic).                             | `BatchExecutionTests` methods `Concurrent_PreservesOutputOrder`, `CountOverloads_UseTheForkForEachBatchPosition`, `StateCarryingOverloads_PreserveOutputOrder`, `StateCarryingCountOverloads_ApplyTheSameStateToEachFork`, `StateCarryingOverloads_UseTheForkForEachBatchPosition`, `EmptyInputs_ProduceEmptyOutputs`. | Compare each result with an explicit fork from the batch index and verify that empty inputs invoke nothing. |
| The concurrent factory requires a positive limit. Single-candidate evaluators and single-solution problems default to sequential execution. [ExecutionConcurrency](../src/HeuristicLib/Execution/Concurrency/ExecutionConcurrency.cs), [SingleCandidateEvaluator](../src/HeuristicLib/Operators/Evaluators/BaseClasses/SingleCandidateEvaluator.cs), [SingleSolutionProblem](../src/HeuristicLib/Problems/SingleSolutionProblem.cs). | `ExecutionConcurrencyTests.Concurrent_RequiresPositiveMaximumConcurrency`. `ExecutionConcurrencyDefaultTests` methods `SingleCandidateEvaluator_DefaultsToSequentialExecution`, `SingleSolutionProblem_DefaultsToSequentialExecution`.                                                                                 | Keep invalid limits separate from the scheduling behavior and the callers’ defaults.                        |
| Sequential batches throw the failing item's original exception and stop there. Concurrent batches follow TPL and throw an `AggregateException` with the item failures (D-T11). [BatchExecution](../src/HeuristicLib/Execution/Concurrency/BatchExecution.cs).                                                                                                                                                                        | `BatchExecutionTests.Parallel_WrapsItemFailuresInAnAggregateException`, `BatchExecutionTests.Sequential_ThrowsTheFirstFailureUnwrapped`.                                                                                                                                                                               | Covered. The contract is documented on `BatchExecution` and `ExecutionConcurrency`.                         |
| Cache misses evaluate outside the shared store and publish results safely. [A concurrent cache wrapper](../docs/extend/writing-compositions.md#a-concurrent-cache-wrapper).                                                                                                                                                                                                                                                          | `CacheConcurrencyTests.ConcurrentCacheMissesEvaluateOutsideTheSharedStoreAndPublishSafely`.                                                                                                                                                                                                                            | Keep the rendezvous that requires simultaneous evaluations and the following cache hit.                     |

### Budget accounting and termination

| Rule and source                                                                                                                                                                                                                                                                                                                                                                                                                                                               | Tests                                                                                                                                                                                                                                                                                                                                                                                                                                | Action                                                                                                                                |
| ----------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------ | ------------------------------------------------------------------------------------------------------------------------------------- |
| An external terminator checks each state after the inner algorithm yields it, including the state that meets the stopping condition. Run cancellation interrupts the stream, whereas a cancellation terminator stops after the state it checks. [Terminator ownership](../docs/guide/fundamentals/operators.md#terminator-ownership).                                                                                                                                         | `StateTerminatedAlgorithmTests` methods `RunStreaming_YieldsTheTriggeringStateBeforeCheckingIt`, `WithMaxIterations_YieldsThroughTheFirstStateThatMeetsTheLimit`, `RunStreaming_WithCanceledRunToken_InterruptsBeforeProducingState`, `RunStreaming_WithCanceledTerminatorToken_YieldsProducedStateThenStops`. `CycleAlgorithmTests.CycleAlgorithm_WithInnerGeneticAlgorithmBudgetAndExternalEarlyStopping_YieldsPartialThirdCycle`. | Check the exact observation order and use a continuing inner algorithm for stopping behavior.                                         |
| The budget stops after yielding the state that reaches or crosses its limit. A zero or negative budget stops after the first produced state. [Budgets on operator work](../docs/guide/fundamentals/operator-composition.md#budgets-on-operator-work).                                                                                                                                                                                                                         | `OperatorCountBudgetAlgorithmTests` evaluator count and duration crossing-state and nonpositive cases, `Budget_StopsAtTheFirstStateAfterItsLimit`.                                                                                                                                                                                                                                                                                   | Keep invocation and candidate limits that stop after one or two produced states, exact duration limits, and earlier completion.       |
| A budget owns a counter or duration for each construction, and charges only the work of its copied algorithm. [Inspection and budgets](../docs/contributing/architecture/execution-resolution.md#inspection-and-budgets).                                                                                                                                                                                                                                                     | `SubstitutedBudgetTests` inside/around Cycle, sharing, separate requests and nested budgets. `DeferredAlgorithmResolutionTests` budget rebinding cases.                                                                                                                                                                                                                                                                              | Keep per-scope ownership, additive accounting and nested cases. Keep the hand-written graph comparison for explicit placement parity. |
| Invocation counts include successful calls. Candidate counts read the operation's reported work. Timing includes failed calls and uses the run's time provider. [Inspection and budgets](../docs/contributing/architecture/execution-resolution.md#inspection-and-budgets).                                                                                                                                                                                                   | `OperatorCountBudgetAlgorithmTests` per-role and combined budgets, `SubstitutedBudgetTests` failed attempts and unsupported candidate work. `RunResultsTests` methods `TimedOperatorAndAlgorithm_MeasureWithTheRunsTimeProvider`, `DurationBudgets_StopByTheRunsTimeProvider`.                                                                                                                                                       | Keep success and failure outcomes, combined operation counts, and the unsupported-work error.                                         |
| A budget excludes observer time when the timer wraps the operator inside observation. It includes the observer's time in the opposite placement. [Budgets on operator work](../docs/guide/fundamentals/operator-composition.md#budgets-on-operator-work).                                                                                                                                                                                                                     | `ADurationBudget_WrapsTheOperatorRatherThanTheAnalyzerObservingIt`, `ADurationBudget_DoesNotHideTheOperatorFromAnAnalyzer`, `OperatorBudget_RebindingKeepsClockBeforeTraceAndExcludesObservationDuration`.                                                                                                                                                                                                                           | Keep the manual clock and observable results through both placements.                                                                 |
| An external terminator uses a separate random stream forked per yielded state. [Streams that algorithms pass to operators](../docs/guide/execution/randomness.md#streams-that-algorithms-pass-to-operators).                                                                                                                                                                                                                                                                  | `StateTerminatedAlgorithmTests.RunStreaming_GivesTheTerminatorAStreamPerStateApartFromTheIterationStreams`.                                                                                                                                                                                                                                                                                                                          | Keep the independent stream comparison.                                                                                               |
| An elapsed-time terminator starts measuring when its executor is built, checks a nonpositive limit on the first state and stops at the exact limit. External termination builds the terminator before the wrapped algorithm so the time includes wrapped construction. [AfterElapsedTimeTerminator](../src/HeuristicLib/Operators/Terminators/AfterElapsedTimeTerminator.cs), [StateTerminatedAlgorithm](../src/HeuristicLib/Algorithms/Control/StateTerminatedAlgorithm.cs). | `StateTerminatedAlgorithmTests` methods `AfterElapsedTimeTerminator_UsesElapsedTimeFromExecutionCreation`, `AfterElapsedTimeTerminator_StopsOnFirstCheck_WhenMaximumElapsedTimeIsNotPositive`, `Binding_ResolvesTerminatorBeforeWrappedAlgorithm`. `RunResultsTests.AfterElapsedTimeTerminator_StopsByTheRunsTimeProvider`.                                                                                                          | Keep zero and negative limits, the reading just below and exactly at a positive limit, and the construction order.                    |

### Analysis

| Rule and source                                                                                                                                                                                                                                                                                                                                  | Tests                                                                                                                                                                                                                                                        | Action                                                                                                            |
| ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------ | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------ | ----------------------------------------------------------------------------------------------------------------- |
| Operator observations publish a successful call's original domain data and snapshot its batches. Sources distinguish operations and match their observed configuration by reference. [Observation boundaries](../docs/contributing/architecture/analyzers.md#observation-boundaries).                                                            | `ObservationResolutionTests` per-role and external-operation cases, `ObservationModuleTests` typed and method group callbacks, `TraceCompositionTests` domain-value cases.                                                                                   | Keep checks for each distinct payload and the mutable-batch snapshot.                                             |
| Iteration observations publish after interception and keep previous states and per-call iteration numbers. Call observations publish start and outcome even for empty streams. [Observation boundaries](../docs/contributing/architecture/analyzers.md#observation-boundaries).                                                                  | `AlgorithmObservationTests`, `AlgorithmCallTests`, `ObservationModuleTests` iteration numbering, `AlgorithmObservation_NumbersEachCallAndPreservesThePausedInvocationContext`.                                                                               | Keep the empty call, pause/resume and separate counter meanings.                                                  |
| Attached analysis and explicit substitution place the same collectors. A supplied collector must be reachable before lookup unless a declared delegate may place it. [Analyzer architecture](../docs/contributing/architecture/analyzers.md), [Substituting for one run](../docs/guide/fundamentals/configurations.md#substituting-for-one-run). | `AnalyzerPlacementTests`, `AttachedAndExplicitPlacementTests`, `SubstitutedAnalysisTests` placement and ordering cases.                                                                                                                                      | Keep both construction paths, mismatched target diagnostics and the declared-delegate case.                       |
| Clocks read root-owned state. Equal clocks identify one trace axis, and shared clock placements update once before dependent observations. [Clocks](../docs/contributing/architecture/analyzers.md#clocks).                                                                                                                                      | `TraceCompositionTests` clock readings, `OperatorCountClockTests` candidate work, `SimpleAnalysisTests` clock equality and shared placement, `TraceAnalyzer_CombinesContextualRetainedAndPulledCoordinates`, `ASharedClock_TicksOnceBeforeBothObservations`. | Keep both placement orders, axis lookup through an equal clock, independent runs and live reading.                |
| Trace functions, retention and accumulated state belong to each run. Retention describes which entries to keep after computing the value. [Trace analyzers](../docs/contributing/architecture/analyzers.md#trace-analyzers), [Accumulating analyzers](../docs/contributing/architecture/analyzers.md#accumulating-analyzers).                    | `TraceCompositionTests` retention and result isolation, `AggregateAnalyzerTests`, `AccumulatorConcurrencyTests`, `TraceAnalyzer_SnapshotRemainsStableWhileTheRunContinues`.                                                                                  | Keep independent runs, concurrent updates, retained snapshots and per-result retention modes.                     |
| Best-so-far selects evaluator boundaries and compares objective directions consistently across the run. [Best so far](../docs/contributing/architecture/analyzers.md#best-so-far), [Objective comparison and publication](../docs/contributing/architecture/analyzers.md#objective-comparison-and-publication).                                  | `BestSoFarTests`, `SimpleAnalysisTests` and `AnalysisUsabilityTests` selection, evaluation count and snapshot cases, `BestSoFarEvaluations_DrivesATerminatorThroughBothPlacementPaths`.                                                                      | Keep objective directions, evaluator leaf selection and the separate terminator reading the same candidate count. |

### Individual substitution and scope resolution tests

The test names below are grouped by the rule their assertions exercise.

#### Declared properties and traversal

- Declared parameter metadata determines whether traversal enters a slot. Settings read and vary data without turning it into a child or a delegate boundary. [Declared parameters](../docs/guide/fundamentals/configurations.md#declared-parameters), [Parameter contract](../src/HeuristicLib/Execution/Parameters.cs).
  - `Parameter_ChildrenAreWhatTheDeclaredTypeSays`
  - `Parameter_ANodeInASettingIsNotEntered`
  - `Parameter_ADelegateIsReportedAsABoundary`
  - `Parameter_ForAListOfConfigurations_NamesTheParameterToUse`
  - `Parameter_ForAListOfConfigurations_NamesTheParameterForData`
  - `SettingParameter_ANodeItHoldsIsNotEntered`
  - `SettingParameter_ADelegateItHoldsIsNotReportedAsABoundary`
  - `SettingParameter_ReadsAndVariesItsValue`

- Traversal reaches declared children. A missing reference reports an error, including when a delegate hides the target. [What `Substitute` guarantees](../docs/guide/fundamentals/configurations.md#what-substitute-guarantees).
  - `ChildrenAConsumerDoesNotDeclare_StayOutOfReach`
  - `TargetBehindADelegate_IsAnErrorNamingTheDelegate`

#### Selection, ordering and copies

- Selection by reference, comparer, type or predicate applies to the matching nodes. An unmatched predicate returns the original receiver and a thrown predicate exception propagates. [Select by reference](../docs/guide/fundamentals/configurations.md#select-by-reference), [Select by type or predicate](../docs/guide/fundamentals/configurations.md#select-by-type-or-predicate), [Substitution and ordering](../docs/contributing/architecture/execution-resolution.md#substitution-and-ordering).
  - `Predicate_SelectingNothingReturnsTheSameInstance`
  - `Predicate_PropagatesTheOriginalException`
  - `Type_SelectsEveryNodeOfThatType`
  - `Target_MatchesOnlyTheRequestedReference`
  - `Target_WithAComparerSelectsEveryNodeItConsidersEqual`
  - `Target_WithAComparerReportsAnErrorWhenNothingIsEqual`
  - `ValueEqualNodes_AreSeparateNodes`

- A call deduplicates substitution instances by their last position. It matches changed parents using input identity and gives the replacement function the changed copy. Later substitutions can match introduced wrappers. Across calls, each substitution applies afresh to the current graph. [What `Substitute` guarantees](../docs/guide/fundamentals/configurations.md#what-substitute-guarantees).
  - `Type_SelectsAWrapperIntroducedByAnEarlierSubstitution`
  - `Predicate_SeesTheNodeAsTheCallReceivedIt_AndTheReplacementSeesSubstitutedChildren`
  - `LaterSubstitutionOnTheSameNode_SitsCloserToIt`
  - `ASubstitutionInstance_AppliesAgainInASeparateCall`
  - `SubstitutionListedTwice_AppliesOnceAtItsLastPosition`
  - `ANodeReplacedCompletely_LeavesNothingForALaterSubstitutionInTheCallToMatch`
  - `Routes_OneCallResolvesEveryTargetAgainstTheSameInput`
  - `Routes_AncestorsFirstBuildsTheGraphOfOneCall`
  - `ACopyStaysItselfForMatchingAcrossSeveralSubstitutionsOfTheCall`

- A rewrite copies changed paths, preserves sharing, and visits each node once without entering its own replacement. A no-op keeps the input instance. [What `Substitute` guarantees](../docs/guide/fundamentals/configurations.md#what-substitute-guarantees).
  - `Substitution_EqualsTheGraphWrittenByHand`
  - `Substitution_CopiesOnlyThePathToWhatChanged`
  - `AReferenceInTwoSlots_StaysOneReference`
  - `ASubstitutionDoesNotEnterItsOwnReplacement`
  - `AReplacementReturningItsInput_ChangesNothing`
  - `AReplacementAlreadyInTheGraph_IsNotEntered`

- Separate calls match current references. References removed with their path produce a diagnostic, and references retained in the current graph still match. [What `Substitute` guarantees](../docs/guide/fundamentals/configurations.md#what-substitute-guarantees).
  - `ReferenceOfASibling_StillMatchesAfterAnEarlierCall`
  - `ReferenceOfTheSameWrappedNode_StillMatchesAfterAnEarlierCall`
  - `ReferenceInsideAWrappedNode_StillMatchesAfterAnEarlierCall`
  - `ReferenceOfAnAncestor_IsAnErrorNamingTheRoutes`
  - `ReferenceOfASlotContainingTheFirstTarget_IsAnErrorNamingTheRoutes`
  - `ReferenceOfAReplacedNode_IsAnErrorNamingTheRoutes`
  - `Routes_NamingTheTargetFromTheCurrentConfiguration`

- The receiver and declared slots retain their types. A slot for a different operation retains the original or the corresponding rewritten copy. [Substitution with `Substitute`](../docs/guide/fundamentals/configurations.md#rewriting-a-graph-with-substitute), [What `Substitute` guarantees](../docs/guide/fundamentals/configurations.md#what-substitute-guarantees).
  - `AConcretelyTypedSlot_ThatCannotHoldTheReplacement_IsAnErrorNamingTheSlot`
  - `AConcretelyTypedSlot_ThatCanHoldTheReplacement_KeepsItsType`
  - `AReceiverTypedConcretely_CannotHoldAWrapper_WhileOneTypedByTheInterfaceCan`
  - `ASlotTypedForAnotherOperation_KeepsItsReference`
  - `ASlotTypedForAnotherOperation_HoldsTheCopyTheWrapperInTheMatchingSlotHolds`

- A sharing entry follows a copy or outright replacement and keeps naming the inner configuration of a wrapper. An entry alone creates no placement. Traversal preserves this distinction when a reference appears in several places. [Sharing executors](../docs/guide/fundamentals/configurations.md#sharing-executors).
  - `ASharingEntry_KeepsNamingTheOriginalWhileTheReplacementContainsIt`
  - `ASharingEntry_FollowsACompleteReplacement`
  - `ASharingEntry_FollowsACopyOfItsConfiguration`
  - `ATargetOnlyASharingEntryNames_IsNotAPlacement`
  - `ATargetBelowASharingEntryOnly_IsNotAPlacement`
  - `ATargetASharingEntryVisitsFirst_IsStillAPlacementWhereASlotHoldsIt`
  - `ASharingEntryFollowingAReplacement_SearchesRepeatedReferencesOnce`

#### Scope ownership, lifetime and faults

- A scope reuses one execution node per configuration binding. Its children keep separate private state unless sharing is declared. Composite and deferred children resolve through the scope of their owner. [Results and construction](../docs/contributing/architecture/execution-resolution.md#results-and-construction), [Construction hooks](../docs/contributing/architecture/execution-nodes.md#construction-hooks).
  - `RepeatedResolutionInOneScope_SharesPrivateFieldsByReference`
  - `ChildSelections_DoNotHoistOrChangeWhenParentLaterSelects`
  - `NewScope_ConstructsPrivateFieldsAndSharesTheDataOfTheConfiguration`
  - `ChildFirstCollision_TheCompositeInTheChildUsesTheChildsLeafDirectly`
  - `ChildScopesBuildTheirOwnPrivateStateAndShareItWithinThemselves`
  - `DeferredDependency_ResolvesInTheScopeThatBuiltItsOwner`
  - `UnwrappedChild_ConstructsIndependentPrivateData`
  - `SiblingContexts_ConstructIndependentData`
  - `SiblingContexts_StayIndependentAfterRootResolution`
  - `AParent_NeverSeesStateItsChildCreated`
  - `ChildResolvingTheParentsWrapper_ReconstructsTheWrappedExecution`
  - `WithinOneScope_EveryUseOfAReferenceSharesOneExecutor`
  - `AlgorithmWrappers_ResolveInTheScopeOfWhatTheyWrap`
  - `CompositeOperator_ChildSlotsShareOneExecutorInTheirScope`
  - `Configuration_RequestedThroughCompatibleProblemTypes_ReusesItsExecutor`

- The nearest sharing declaration owns the executor. Sharing is fixed at resolution and builds the executor in a dedicated child scope. Only explicitly shared dependencies reuse their executors. [Shared configurations](../docs/contributing/architecture/execution-resolution.md#shared-configurations), [ResolutionScope.Share](../src/HeuristicLib/Execution/ResolutionScope.cs).
  - `SharingOnceTheScopeHasChildScopes_WorksUntilAScopeBelowResolvedTheConfiguration`
  - `SharingAConfigurationTheScopeHasResolved_IsAnError`
  - `AConfigurationSharingItselfWhileBuilding_IsAnError`
  - `ASharedConfiguration_IsBuiltOnceInAChildScopeOfItsOwn`
  - `SharedConfigurations_ShareAChildOnlyWhenItIsSharedToo`
  - `NestedSharing_TheNearestSharingPointWins`

- Each Cycle turn resolves fresh child executors unless a sharing declaration applies. Shared executors keep their state and private dependencies through turns, including when the graph carries observation or budget wrappers. Independent runs construct independent executors. [Deferred construction](../docs/contributing/architecture/execution-resolution.md#deferred-construction), [Sharing executors](../docs/guide/fundamentals/configurations.md#sharing-executors).
  - `WithoutSharing_EveryTurnConstructsItsOwnExecutor`
  - `SharedConfiguration_IsConstructedOnceAndKeepsItsPrivateFieldsAcrossTurns`
  - `EveryRun_GetsItsOwnSharedExecutor`
  - `SharedCache_SurvivesTurnsWhileTheInnerBudgetRestarts`
  - `SharingAChildAlgorithm_KeepsOnlyThatChildAcrossTurns`
  - `CycleSharing_ReachesTheSlotsOfACompositeOperatorInEveryTurn`
  - `AdviceAboveTheSharingPoint_ReachesInsideTheSharedExecutor`

- A live wrapper, state or retained deferred execution keeps only the data its lifetime requires. Discarded child scopes and their executors can be collected. [Ownership](../docs/contributing/architecture/execution-nodes.md#ownership), [Adaptation, failures and lifetime](../docs/contributing/architecture/execution-resolution.md#adaptation-failures-and-lifetime).
  - `LongLivedWrapper_DoesNotRetainDiscardedExecutorData`
  - `LongLivedState_DoesNotRetainDiscardedChildScopesOrWrappers`
  - `DeferredExecutionRetainsItsScopeButNotTheDataOfDiscardedChildScopes`

- Recursive construction fails across the tree. A failure during construction ends the tree, including a failure caught by an outer construction hook. A new root can construct its own state. `TryResolve` propagates a construction failure. [Adaptation, failures and lifetime](../docs/contributing/architecture/execution-resolution.md#adaptation-failures-and-lifetime), [ResolutionScope](../src/HeuristicLib/Execution/ResolutionScope.cs).
  - `ConstructionFault_EndsTheScopeTreeAndIsRetriedInANewScope`
  - `FailedDependency_LeavesNoBuiltChildReachable`
  - `BuildFailure_RetryInANewScopeReconstructsPrivateData`
  - `TryResolve_PropagatesConstructionFailuresOfEveryType`
  - `FreshSiblingDomain_CannotEvadeActiveSourceDetection`
  - `RecursiveConstruction_FailsAcrossContexts`
  - `RecursionDuringConstruction_IsDiagnosed`
  - `AFailureWhileBuildingASharedConfiguration_EndsTheScopeTree`
  - `ACaughtNestedConstructionFailure_StillFailsTheEnclosingResolution`

- Observation follows a successful operation. A throwing callback leaves the completed work in place and the existing executor can be called again. [Observation boundaries](../docs/contributing/architecture/analyzers.md#observation-boundaries).
  - `ObserverFailure_DoesNotRepeatConstructionOrRollbackOperation`

### Individual compatibility and typed resolution tests

#### Compilation and preflight

- The compiler checks whether a problem fits the algorithm's declared signature and whether the candidate type fits the operator slot. Runtime preflight checks the operator's narrower execution signature. [Contract](../docs/extend/how-execution-works.md#types-are-checked-before-anything-is-built).
  `AlgorithmProblemCompatibility`, `AlgorithmOperatorCompatibility`, `AlgorithmOperatorValidation`.

- Preflight runs before construction and on cached bindings. A rejection leaves the scope usable; complete problem and state signatures identify the mismatch. [Contract](../docs/contributing/architecture/execution-resolution.md#results-and-construction).
  `EveryResolve_PreflightsItsDeclaredSignatureEvenWhenThePairAlreadyExists`,
  `EveryResolve_PreflightsDeclaredChildrenBeforeAnythingIsBuilt`,
  `ProblemBoundOperatorBridge_ReportsTheCompleteRunSignature`,
  `StateBoundOperatorBridge_ReportsTheCompleteRunSignature`,
  `ProblemBoundAlgorithmBridge_ReportsTheCompleteRunSignature`.

- Typed views retain the scope and the requested search state. Role entry points resolve the matching executor, and selectors use the objective of their bound problem. [Contract](../docs/contributing/architecture/execution-resolution.md#operation-parameterized-operators).
  `AFourArgumentScope_HeldAsAThreeArgumentScope_ChecksItsOwnSearchState`,
  `AFourArgumentScope_ResolvesAllSevenCandidateRoles`, `ASelectorUsesTheObjectiveOfItsBoundProblem`.

- Problem-bound entries follow configuration and problem references. Sharing covers the configuration across problem views, and results remain at the root after a failure. [Contract](../docs/contributing/architecture/execution-resolution.md#shared-configurations).
  `ViewsOfOneScope_ReuseOnlyTheSameConfigurationAndProblemReferences`,
  `SharedConfigurations_RetainOneExecutorPerProblemAcrossChildActivations`,
  `FreshActivations_KeepBindingsPrivateWhileProblemFreeConfigurationsSpanProblemViews`,
  `ShareGuard_IsConfigurationWideAcrossProblemViewsAndChildScopes`,
  `ResultsBelongToTheRootAcrossProblemViewsAndRemainReadableAfterFailure`.

### Individual observation and analysis tests

#### Operation observations

- Operator observations carry the original source, bound problem and operation-specific data. They snapshot batches while preserving the operator's return value. A failed operation does not publish an observation. [Contract](../docs/contributing/architecture/analyzers.md#observation-boundaries).
  `MutatorObservation_PreservesSourceAndResult`, `CrossoverObservation_PreservesSourceAndResult`,
  `EvaluatorObservation_PreservesSourceAndResult`, `EvaluatorObservation_RecordsOnlySuccessfulCalls`,
  `InterceptorObservation_PreservesSourceAndStates`, `CreatorObservation_PreservesSourceAndResult`,
  `CreatorObservation_KeepsTheBatchWhenTheCreatorReusesItsList`, `SelectorObservation_PreservesSourceAndResult`,
  `RefinerObservation_PreservesSourceAndResult`, `ReplacerObservation_PreservesSourceAndResult`,
  `TerminatorObservation_PreservesStateAndDecision`, `ExternalOperationObservation_PreservesSourceAndResult`,
  `AMutatorObservation_CapturesTheCallWithTheRunsSearchSpaceAndProblem`,
  `AnEvaluatorObservation_ReportsTheConfigurationItWrapsAndComposesWithABudget`,
  `AnInterceptorObservation_ReadsTheStatesAtTheInterceptorsSearchState`, `AnObservation_AcceptsMethodGroups`.

- An observation wrapper retains the underlying run requirements. Preflight names the incompatible operator and its closed signature. [Contract](../docs/contributing/architecture/analyzers.md#observation-boundaries).
  `AnObservationWrittenForANarrowerProblem_IsReportedWhenTheGraphIsResolved`,
  `AMismatch_NamesGenericTypesWithTheirTypeArguments`.

#### Algorithm calls and iterations

- Iteration observations report yielded states after interception, carry the previous state and restart their numbering per call. Pausing an invocation preserves its observation context. [Contract](../docs/contributing/architecture/analyzers.md#observation-boundaries).
  `AlgorithmObservation_NumbersEachCallAndPreservesThePausedInvocationContext`,
  `AnAlgorithmObservation_NumbersIterationsPerCallAndCarriesTheStateItFollowed`,
  `AlgorithmObservation_ObservesOncePerYieldedIteration`, `AlgorithmObservation_ObservesStateAfterInterception`,
  `AlgorithmObservation_CarriesThePreviousStateAndTheProblem`, `AlgorithmAnalyzer_RecordsOneEntryPerGeneration`,
  `AlgorithmAnalyzers_ShareOneSourceWithoutConflict`, `AlgorithmAndInterceptorSources_CanBeUsedInTheSameRun`,
  `AlgorithmObservation_UsesTheConfiguredSourceInstance`.

- Call observations publish start and terminal outcome, including an empty stream or a startup failure. Pausing an explicit run leaves the invocation open. Early disposal and cancellation report a stopped call. [Contract](../src/HeuristicLib/Inspection/Algorithms/AlgorithmCallObservation.cs).
  `ACall_ReportsItsStartAndCompletion`, `ACallThatFails_ReportsFailed`, `ACanceledCall_ReportsStopped`,
  `ACallWhoseCallerStopsEarly_ReportsStopped`, `APausedRun_ReportsNoEndUntilItResumesAndCompletes`,
  `ACallWhoseStreamFailsToStart_ReportsFailed`, `ACallStoppedEarly_ReportsStoppedBeforeItsDisposalFails`.

- Call counters count starts, iteration counters count yielded states, and a Cycle turn can be observed through the inner algorithm's call boundary. [Contract](../docs/guide/execution/observability-and-analysis.md#cycles-and-turns).
  `CallAndIterationCounters_CountStartedCallsAndYieldedStates`,
  `CycleTurns_AreRecordedThroughBothPaths_IncludingATurnYieldingNothing`,
  `TurnNumbers_ComeFromACounterOfTheInnerCalls`,
  `IterationClock_ContinuesAcrossTheCyclesTurnsWhileEachTurnRestartsTheIteration`.

#### Placement and run ownership

- Placement follows the declared graph. Unheld collectors fail lookup or run creation; reachable delegates can place a collector. A placed result is readable before execution, and a node with no placement can also be read. [Contract](../docs/contributing/architecture/analyzers.md).
  `ATargetTheGraphDoesNotHold_IsAnErrorNamingTheCurrentConfiguration`,
  `ReadingADefinitionNeverAttached_IsAnError`,
  `ReadingADefinitionWhoseAttachedConfigurationWasDiscarded_IsAnError`,
  `AnAbsentCountingTargetFailsAtCreateRun_AndAnUnplacedCounterReadsZero`,
  `AnAttachedDefinition_IsReadableBeforeTheRunReachesIt`, `ADefinitionThatNeedsNoPlacement_IsReadable`,
  `ADelegateInTheGraph_MayHaveAttachedTheDefinition`, `AnUnplacedAggregateIsRejected`,
  `CreateRunRejectsUnheldAnalyzersAndUsesTheSubstitutedGraphForValidation`.

- Attached and explicitly substituted placements produce equivalent behavior. Boundaries remain selectable by type and reference, wrappers remain observable, and order controls which wrapper is closest to the source. [Contract](../docs/contributing/architecture/analyzers.md#placement-budgets-and-persistence).
  `Substitute_TakesAnalyzersAndSubstitutionsInOneCall`,
  `CallbackCachesItsSubstitutionAndRecordsThroughBothPlacementPaths`, `Trace_EqualsTheGraphWrittenByHand`,
  `Timing_EqualsTheGraphWrittenByHand`, `CreateRun_RecordsWhatSubstitutingItsPlacementsRecords`,
  `CreateRunAnalyzers_DoNotBecomePartOfTheOriginalConfiguration`,
  `Tracing_RecordsTheSameEntriesThroughBothPaths`, `AnExternalOperation_IsTracedThroughBothPaths`,
  `AnObservedWrapper_ObservesTheChildItWraps`, `CountingEveryAlgorithmByType_CountsWrappersLikeEveryOtherNode`,
  `AlgorithmWrapperSelectedByType_CountsTheResolutionsOfEveryAlgorithm`,
  `CreateRun_LaterEntriesAndLaterCallsSitCloser`,
  `AnAnalyzerOnTheReceiversOwnIterations_NeedsAnInterfaceTypedReceiver`.

- An analyzer result belongs to one run and remains readable across pauses or failure. Fresh and shared executors contribute within their declared placement, including in deferred turns. [Contract](../docs/contributing/architecture/analyzers.md).
  `ResolutionFailure_LeavesCollectedDataAvailable`,
  `EarlyStreamDisposal_PreservesTheRunsTraceWhileAnotherRunHasItsOwn`,
  `Cancellation_PausesTheRunAndPreservesCollectedSamples`, `AnalyzerReuse_CollectsEachRunIndependently`,
  `SeparateCompositions_CollectIndependently`, `Trace_RecordsEveryCallAcrossFreshExecutorsAndPerRun`,
  `TraceOnOneCaller_SeesOnlyThatCallersCallsOfTheSharedConfiguration`,
  `TraceInsideACycleChild_ContinuesAcrossTurns`,
  `ConstructionFailureInALaterTurn_EndsTheRunAndLeavesResultsReadable`, `TheCallsOfInnerAlgorithms_AreRecorded`,
  `Trace_RecordsEveryCallOfASharedConfiguration`, `OneConfiguration_GivesIndependentResultsPerRun`,
  `SharedExecution_KeepsOneExecutorAndOneTraceThroughBothPaths`.

- Repeated substitution instances apply once per call, and group expansion preserves order and instances. Cyclic groups reject expansion, including under concurrent access. [Contract](../docs/contributing/architecture/execution-resolution.md#substitution-and-ordering).
  `AnAnalyzerRepeatedInOneCall_IsPlacedOnce_AndAnotherCallPlacesItAgain`,
  `AttachingCountingTwice_FollowsTheSubstitutionsThatWereWritten`,
  `Substitutions_AreTheSameInstancesUnderConcurrentFirstReads`,
  `NestedGroupsExpandInPlaceAndDeduplicateAtTheLastPosition`,
  `RecursiveGroupsFailAndConcurrentReadsShareOneExpansion`,
  `MutuallyContainingGroups_ConcurrentFirstExpansionFailsWithoutDeadlock`,
  `ASingleSubstitution_ExpandsToItself`, `GroupsContainingEachOtherFail`.

#### Accounting and clocks

- The selected operation boundary determines the work counted. Invocation counts include successful calls, timing includes failed calls and the recorded work can drive termination. Budget placement derives its targets from the held graph. [Contract](../docs/guide/execution/observability-and-analysis.md#count-time-and-observe-an-operator).
  `Analyzers_DoNotChangeASeededRun`, `CountingAndObservationUnderARetry_SeeTheSuccessfulCalls`, `ACounter_ReachesASeparateTerminator`,
  `AnExternalOperation_IsCountedAndTraced`, `AnExternalOperation_IsCountedWithTheNewCounter`,
  `CountingAnAlgorithmBoundary_CountsStatesOrStartedCalls`, `OneCall_CountsAnOperatorAndTheReceiversBoundary`,
  `CountingAnInnerAlgorithmBoundary_SpansItsTurns`, `SourceCountingAndTiming_EqualTheirExplicitWrapperGraphs`,
  `CountersAndDurations_PlaceNothing`, `BudgetTargetsComeFromTheBudgetedConfiguration`,
  `CachedEvaluatorCountsOnlyMissesAndIncludesItsOwnCall`,
  `CountCandidates_CountsTheCandidateWorkOfAnExternalBatchOperation`,
  `CountingCandidates_RejectsAnOperationWithoutCandidateWorkWhenCreated`,
  `CountedCandidates_RejectsAnOperationWithoutCandidateWorkBeforeBuildingIt`,
  `Count_CountsAnOperationWithoutCandidateWork`,
  `CountingAndTiming_AreEqualThroughBothPaths_IncludingFailedCalls`,
  `CountingObservationAndRetry_ComposeInTheSameOrderThroughBothPaths`,
  `SeparateTermination_ReadsTheCountIndependentOfConstructionOrder`.

- Clocks read root results. Equal clocks share a trace axis. Ordering determines whether the reading includes the currently observed call, and shared clocks update once before dependent observations. [Contract](../docs/contributing/architecture/analyzers.md#clocks).
  `TypedClock_MixedAndVariantRequestsShareTheRootsReading`, `SharedCandidateClock_CountsEachBatchOnce`,
  `CandidateClock_CountsEachRunOnItsOwn`,
  `CustomObservingClock_IsPlacedByTheCaller_AndTraceAloneLeavesItAtZero`,
  `TwoTracesSharingACounter_TickItOnceBeforeBothObservations`,
  `TwoTracesSharingACustomClockThatObserves_TickItOnceBeforeBothObservations`,
  `TwoTracesSharingAClockInSeparateCalls_TickItOnce`, `ANewCounterAsAClock_ReadsWhatTheTargetOfTheTraceImplies`,
  `TwoTracesReadOneCounter_BeforeOrAfterTheCallAccordingToPlacementOrder`, `SharedClock_IsInstalledOnce`,
  `CounterClocksOfOneNodeAreEqualAndReadTheSameTraceAxis`, `ClocksOfDifferentCountersIdentifySeparateColumns`,
  `AnEqualElapsedClockReadsTraceAndBestSoFarColumns`,
  `DurationClockReadsTheRootAccumulatorThroughANarrowerShare`, `CreateRunPlacesSharedClocksBeforeBothTraces`,
  `ASharedClock_TicksOnceBeforeBothObservations`, `DurationClock_RecordsTheCompletedCallsDuration`,
  `TraceAnalyzer_CombinesContextualRetainedAndPulledCoordinates`.

- Concurrent accounting preserves the total of increments and durations for each run result. [Contract](../docs/contributing/architecture/execution-resolution.md#inspection-and-budgets).
  `CountAccumulator_ConcurrentSignedAdditionsKeepTheExactTotal`,
  `DurationAccumulator_ConcurrentAdditionsKeepTheExactTotal`, `Counted_ConcurrentEvaluationsKeepTheExactTotal`,
  `Timed_ConcurrentEvaluationsKeepTheExactTotal`.

#### Trace values, retention and accumulated state

- A trace reads typed observation data through its value function. Source identity combines configuration reference and observation type. One trace can collect from distinct sources and independent traces can share a source. [Contract](../docs/contributing/architecture/analyzers.md#trace-analyzers).
  `ObjectiveVectorRanking_ComposesForAnAlgorithmSource`, `CustomFunction_ComposesForAnAlgorithmSource`,
  `CustomFunction_ComposesForACrossoverSource`, `ValueTrace_ReceivesTheTypedCrossoverObservation`,
  `OffspringTraces_RecordCrossoverAndMutationOffspring`,
  `TracePopulationCandidates_IsAShortcutForTheSameComposition`, `ValueTrace_ComposesForAnEvaluatorSource`,
  `CustomFunction_ComposesForAMutatorSource`, `ValueTrace_ComposesForAnInterceptorSource`,
  `InterceptorObservation_CarriesTheStateBeforeAndAfterTheTransformation`,
  `SeveralTracesAtOneSource_AllObserveTheSameOperator`,
  `CustomAnalyzer_ObservesABoundaryTheLibraryDoesNotCover`, `Observing_PassesEachObservationToTheCallback`,
  `OneTrace_CanObserveSeveralEvaluators`, `OneTrace_ObservesASourceOnceWhenGivenItTwice`,
  `TracesOfEachOperationOfOneConfiguration_ObserveTheirOwnCalls`,
  `Analyzer_CanUseDifferentCallbacksForTheSameOperatorRole`,
  `TracePopulationCandidates_AtOneSource_StaysTwoIndependentAnalyzers`,
  `TraceAnalyzer_RejectsAnEmptySourceList`.

- Each trace owns its retention state. Policies decide after value computation and preserve the coordinates of the kept entry. Unknown decisions fail at collection. [Contract](../docs/contributing/architecture/analyzers.md#trace-analyzers).
  `Retention_KeepsEveryObservationByDefault`, `EveryNthRetention_CountsFiringsRatherThanEntries`,
  `OnChangeRetention_SkipsRepeatsOfTheLastRecordedValue`,
  `LatestOnlyRetention_KeepsOneEntryCarryingTheMomentOfItsOwnObservation`,
  `EachTraceCountsRetentionIndependently`, `RetentionOnChange_HandlesNullAndUsesTypedEquality`,
  `RetentionOnChange_CanBeGivenAComparer`, `ARetentionReturningAnUnknownDecision_FailsWhereItIsUsed`.

- Trace updates serialize, and live reads, snapshots and projections stay coherent. Projections may use only the selected clock columns. [Contract](../docs/contributing/architecture/analyzers.md#objective-comparison-and-publication).
  `TraceAnalyzer_IsReadableWhileTheRunStreams`, `TraceAnalyzer_SnapshotRemainsStableWhileTheRunContinues`,
  `TraceAnalyzer_ByIterationPublishesAStableProjection`,
  `OneRunsTrace_SerializesItsFunctionAcrossConcurrentScopes`, `TraceEnumeration_KeepsItsOriginalSnapshot`,
  `UnselectedClocks_AreUnavailable`, `TraceProjection_RejectsAnUnselectedClockWithTheSameMessage`.

- Aggregate state belongs to one run and serializes recorder updates. Repeated boundaries are recorded once, while distinct references remain separate sources. [Contract](../docs/contributing/architecture/analyzers.md#accumulating-analyzers).
  `AttachedAndExplicitPlacementProduceEqualIndependentState`, `RepeatedSourcesObserveTheBoundaryOnce`,
  `Aggregate_MergesDistinctValueEqualSources`, `AnEmptySourceListIsRejected`,
  `ConcurrentRecordersSerializeUpdatesToOneResult`.

#### Best-so-far selection and publication

- Default best-so-far observation chooses compatible leaf evaluators in the declared graph. A named explicit selection can override it. [Contract](../docs/contributing/architecture/analyzers.md#best-so-far).
  `DefaultSelection_ObservesAnAlreadyCountedEvaluatorOnce`, `NamedWrappedEvaluator_OverridesDefaultSelection`,
  `DefaultSelection_IncludesEvaluatorsInsideRefiners`,
  `DefaultSelection_IgnoresEvaluatorsInSettingsAndDelegates`,
  `DefaultSelection_IgnoresDescendantsOfAnotherCandidateType`,
  `DefaultSelectionChecksDescendantsBeyondDirectChildren`.

- The best-so-far result compares with the run's objective or supplied comparer and checks direction compatibility. It retains improvements, keeps snapshots and evaluation counts, and supports independent and concurrent use. [Contract](../docs/contributing/architecture/analyzers.md#best-so-far).
  `ACallWithOtherObjectiveDirections_Throws`, `EqualDirectionsOfAnotherObject_ContinueTheRunningBest`,
  `BestSoFar_RecordsOnlyImprovements`, `Ranking_TakesItsOrderingFromTheRun`,
  `BestSoFar_RetainsEveryImprovementAndItsOriginalCandidate`, `CurveSpansCycleTurnsAndHonorsItsComparer`,
  `AnEmptyEvaluationBeforeTheFirstCandidateRecordsNothing`,
  `ConcurrentBestSoFarRecorders_PreserveTheRunningBest`, `BestSoFarEnumeration_KeepsItsOriginalSnapshot`,
  `BestSoFarLatestOnly_KeepsTheLatestObservationAndItsCoordinates`,
  `BestSoFarEvaluations_DrivesATerminatorThroughBothPlacementPaths`,
  `IndependentRuns_KeepTheirOwnBestSoFarAndRetentionThroughBothPaths`.

### Individual operator ownership, lifecycle and binding tests

Covers `OperatorOwnershipTests`, `OperatorLifecycleTests`, `OperationBindingTests`, `OperatorInspectionTests` and
`MixedOperatorResolutionTests`. A † marks a test that the rule tables above also cite.

#### Names and resolution entry points

- A named wrapper forwards its child's executor and remains a separate selectable configuration. [Contract](../docs/contributing/architecture/execution-resolution.md#substitution-and-ordering).
  `NamedConfigurations_ResolveToTheChildExecutor`, `NamedConfiguration_HasItsOwnSelectableName`.

- A stateless base's executor returns its domain method's result. `ResolveOptional` returns null for an absent operator, and a successful `TryResolve` returns the executor without a reason. [Contract](../docs/contributing/architecture/operator-implementation.md#inputs-and-executors), [ResolutionScope](../src/HeuristicLib/Execution/ResolutionScope.cs).
  `StatelessEvaluation_ReturnsTheObjectiveVectorFromTheDomainMethod` †, `ResolveOptional_ReturnsNullForAnAbsentOperator`,
  `TryResolve_InfersTheExecutorAndReturnsNoRejectionOnSuccess`.

- A consumer-defined operation resolves through the generic topologies and names. A recommendation returns a fresh configuration on each call. [Contract](../docs/contributing/developer-guidelines.md#§-3-3-treat-consumer-provided-types-as-first-class).
  `ConsumerDefinedOperation_ResolvesThroughAGenericTopologyAndName`,
  `ConsumerDefinedOperation_RecommendationReturnsFreshConfigurations`.

#### Executor identity across operations, views and scopes

- A configuration has one construction hook, so its operations and compatible state views share one executor in a scope. Typed and untyped requests reach the same executor in either order. [Contract](../docs/contributing/architecture/execution-resolution.md#operation-parameterized-operators).
  `DifferentOperationsAndCompatibleStateViews_ShareOneExecutor`, `TerminationViews_ShareTheExecutorBuiltFirst`,
  `InterceptionViews_ResolveTheStateNamedByTheOperation`,
  `WrappersForDifferentOperationsAndStateViews_ShareTheUnderlyingExecutor`,
  `TypedAndUntypedResolutionShareTheExecutorOfTheirScopeInEitherOrder`.

- A scope keys executors by configuration reference and problem reference. Equal configurations, child and sibling scopes, other roots and consumer-defined roles construct their own private state. [Contract](../docs/contributing/architecture/execution-resolution.md#results-and-construction).
  `IndependentRoots_CreateIndependentExecutorState`, `ChildAndParentScopes_BuildIndependentPrivateState`,
  `EqualConfigurations_UseIndependentExecutorsWithinOneScope`, `SiblingScopes_BuildIndependentPrivateState`,
  `EachScope_ConstructsPrivateStateForAConsumerDefinedRole` †,
  `DifferentCandidatesOnDifferentProblems_ConstructTheirOwnExecutors`.

- An executor keeps the children it resolved. A composite uses the child executor its scope already holds, and a wrapper binds once per executor around it. [Contract](../docs/contributing/architecture/operator-implementation.md#wrapping-and-multi-operators).
  `RebindingInAChildScope_KeepsTheEarlierExecutorsChild` †,
  `CompositeResolvedInAChildScope_UsesTheScopesExistingChildExecutor` †,
  `MixedChildrenUseTheSameAncestryAndWrappersInBothDirections`,
  `InvocationWrappersBindOncePerExecutorAndRetainTheirOwnChildWrappers`.

- Discarded child scopes and their executors can be collected while the root and the configuration stay alive. [Contract](../docs/contributing/architecture/execution-nodes.md#ownership).
  `LiveRootAndSource_DoNotRetainDiscardedChildExecutors` †.

#### Construction failures and executor checks

- A failure in a construction hook ends the scope tree, and a new root can resolve again. A configuration that requests itself during its construction, through another operation or a configuration node, fails as recursive construction. [Contract](../docs/contributing/architecture/execution-resolution.md#adaptation-failures-and-lifetime), [ResolutionScope](../src/HeuristicLib/Execution/ResolutionScope.cs).
  `ConstructionFailure_RejectsFurtherResolutionInTheSameScope`, `NewRoot_CanResolveAfterAnEarlierRootFailed`,
  `RecursiveConstruction_IsRejectedWhenTheOperationChanges`,
  `RecursiveConstruction_IsRejectedAcrossOperatorAndConfigurationNode`.

- Resolution checks the built executor against the requested operation and rejects one that does not serve it. [Contract](../docs/contributing/architecture/execution-resolution.md#operation-parameterized-operators).
  `AnOperationTheHooksExecutorDoesNotServe_IsRejected`.

- A wrapper rejects a child it cannot serve before the child is constructed. [Contract](../docs/contributing/developer-guidelines.md#§-4-7-validate-complete-configurations-when-building).
  `CandidateCounting_RejectsAnOperationWithoutCandidateWorkBeforeConstructingIt`.

#### Invocation wrappers

- Wrappers use ordinary `try`/`finally`. An entry failure skips the child and cleanup. A child failure, cancellation or aggregate failure propagates as the same instance from its original throw site after cleanup. Nested calls keep separate invocation data. [Contract](../docs/contributing/architecture/execution-resolution.md#operation-parameterized-operators), [Contract](../docs/contributing/architecture/execution-nodes.md#ownership).
  `SuccessfulInvocation_RunsTheChildAndCleanupOnce`, `ChildFailure_PropagatesTheOriginalExceptionAndRunsCleanupOnce`,
  `EntryFailure_InvokesNeitherTheChildNorCleanup`, `AggregateChildFailure_PropagatesWithoutFlattening`,
  `NestedInvocations_KeepSeparateInvocationData`, `EveryOperationReportsFaultAndCleansUpOnce`.

- Every operation's invocation returns the domain result and reports its candidate work: input count for evaluation, returned count for producing operations and none for termination and interception. Asking an operation without candidate work for it throws. [Contract](../docs/contributing/developer-guidelines.md#§-4-19-keep-role-execution-contracts-role-specific).
  `EveryOperationPreservesItsDomainCallAndReportsDeclaredWork`,
  `WrappedInterception_ReturnsTheExactStateAndReportsNoCandidateWork` †,
  `OperationsWithoutCandidateWorkReportNoneAndThrowWhenAskedForIt`.

- A wrapper can proceed several times, on another executor of the same operation or with another random number generator. Retry repeats with the same child and generator. [Contract](../docs/extend/writing-wrappers.md#wrap-every-operation), [Contract](../docs/guide/fundamentals/operator-composition.md#adaptable-parameters).
  `EveryOperationRetriesItsNamedCallWithoutReconstructingTheChild`,
  `EveryOperationSupportsAnInvocationWrapperThatInvokesItsChildTwice`,
  `EveryOperationExposesTheCallsRandomAndProceedsWithAnotherRandom`,
  `EveryOperationProceedsWithAnotherExecutorOfTheSameOperation`.

#### Counting and timing

- Counting updates after a successful call. Timing records in `finally` with the run's time provider, including failed and canceled calls. A timer failure while recording replaces the operation's failure, and a failure starting the timer skips the operation. [Contract](../docs/contributing/architecture/execution-resolution.md#inspection-and-budgets).
  `Inspection_CountsAndTimesSuccessfulCallsOnTheSameExecutor`,
  `Inspection_TimesFailedCallsAndLeavesTheInvocationCountAtZero`, `Inspection_CountsEachOperationsDeclaredCandidateWork`,
  `Duration_AccumulatesElapsedTimeAcrossSuccessFailureAndCancellation`,
  `TimestampFailure_PropagatesAndOnlyRunsTheChildIfEntrySucceeded`, `TimedMutator_PropagatesTheOperationOrTimerFailure`,
  `TimedMutator_WhenStartingTheTimerFails_DoesNotCallTheOperationOrFinishTheTimer`.

- Nested timers pass the same call to one child call, and each duration includes the wrappers inside it, also on failure. Wrapper order decides whether timing includes an observer. [Contract](../docs/extend/writing-wrappers.md#keep-ordering-explicit).
  `NestedTimedMutators_ForwardTheSameInvocationDataAndInvokeTheChildMutatorOnce`,
  `NestedTimedMutators_RecordEveryDurationWhenTheChildMutatorThrows`,
  `Timing_IncludesTheObserverOnlyWhenItIsInsideTheTimedBoundary`.

- Without sharing, a counter or duration resolves to one root result per run. New executors in child scopes add to it, and another run has its own. [Contract](../docs/guide/fundamentals/configurations.md#sharing-executors).
  `CountingMutator_NewExecutorsShareOnlyTheCounterOfTheirRun`, `TimedMutator_NewExecutorsShareOnlyTheDurationOfTheirRun`.

### Individual role, topology and contract tests

Covers `OperatorTopologyTests`, `RoleContractArityTests`, `OperatorContractCompilationTests`, `BoundRoleResolutionTests`,
`RoleResolutionTests`, `ExecutionSupportTests` and `TopologyResolutionTests`.

#### Contract shape

- The operator configuration contract names the operation, then the candidate, and has one construction hook generic in the run types. Each of the nine role executors names only its candidate or search state. [Contract](../docs/contributing/architecture/operator-implementation.md#arities), [Contract](../docs/contributing/developer-guidelines.md#§-4-4-expose-one-construction-hook).
  `OperatorConfigurationContract_OmitsRunTypes`,
  `EveryRole_SharesTheConfigurationContractAndDeclaresItsExecution`,
  `TheSharedConsumingContractNamesOperationThenCandidateAndBuildsInOneHook`,
  `ItsExecution_OmitsTheBoundSearchSpaceAndProblem`.

- `TSearchState` is contravariant on the termination executor and invariant on the interception executor. [Contract](../docs/contributing/developer-guidelines.md#§-8-3-use-variance-only-when-substitution-is-meaningful).
  `SearchStateAwareRoleContracts_DeclareExpectedSearchStateVariance`.

- A generic type or method that names an operation lists it first. [Contract](../docs/contributing/developer-guidelines.md#§-8-7-keep-operator-parameter-groups-in-a-common-order).
  `PublicOperationParametersComeFirstInTypesAndMethods`.

- The algorithm contract has two forms: one names the candidate, the other also the search state it returns. [IAlgorithm](../src/HeuristicLib/Algorithms/IAlgorithm.cs).
  `TheAlgorithmContract_NamesTheCandidateAndWhatItReturns`.

- Configurations expose their child slots and retain collections as `ValueArray<T>`. Executors keep resolved children private. [Contract](../docs/contributing/developer-guidelines.md#§-4-11-expose-configuration-and-hide-execution-machinery), [Contract](../docs/contributing/developer-guidelines.md#§-5-4-choose-collection-types-by-ownership-and-meaning).
  `OperatorConfigurations_RetainedChildOperatorsArePubliclyInspectable`,
  `OperatorExecutions_DoNotPubliclyExposeChildMachinery`, `OperatorConfigurations_RetainCollectionsAsValueArray`.

- The compiler accepts an operator only for its own operation and candidate, and a configuration of several operations implements one construction hook per candidate. [Contract](../docs/contributing/architecture/execution-resolution.md#operation-parameterized-operators).
  `CandidateOperationAlgorithmAndSubstitutionBoundariesAreCheckedByTheCompiler`,
  `TheCompilerAllowsOneConstructionHookPerCandidate`.

#### Run-signature preflight

- An operator accepts its declared search space and problem or narrower ones. Other runs fail before construction, and `TryResolve` reports them with a reason naming the declared type. Typed and untyped forms agree. [Contract](../docs/guide/fundamentals/invariants-and-validation.md#the-other-question-was-it-written-for-this-run-at-all), [Contract](../docs/contributing/architecture/execution-resolution.md#adaptation-failures-and-lifetime).
  `ABoundOperator_ResolvesOverItsOwnSearchSpaceAndProblem`, `ABoundOperator_IsReportedOverAWiderProblem`,
  `TheTypedForm_AgreesWithTheUntypedForm`, `BoundLeaf_IncompatibleProblemFailsBeforeCreatingState`.

- An algorithm is checked against the requested search state and its bound problem before its hook runs. The reason names every held operator that does not fit. [Contract](../docs/contributing/architecture/execution-resolution.md#algorithms-and-consumer-defined-roles).
  `AlgorithmBridge_IncompatibleSearchStateFailsBeforeCreatingState`,
  `BoundAlgorithm_IncompatibleProblemFailsBeforeCreatingState`, `AlgorithmMismatch_NamesEveryOperatorThatDoesNotFit`.

- `Supports` follows declared children. A child is asked about its owner's execution unless its parameter states another, and everything below that parameter uses the stated one. Unset optional slots, reference-list entries, settings and undeclared children are not asked. [Contract](../docs/extend/declaring-invariants.md#a-composition-answers-for-what-it-resolves).
  `AnUnsetOptionalSlot_IsSupported`, `ADeclaredChild_IsAskedAboutTheExecutionOfItsOwner`,
  `ACompositionWritesNoCodeToAnswerForItsChildren`, `ChildExecution_IsTheOwnersUnlessTheParameterStatesAnother`,
  `AForwardedChild_IsAskedAboutTheExecutionItsParameterStates`, `AForwardReachesEverythingBelowIt`,
  `AReferenceListEntry_IsNotAsked`, `APredefinedCandidateThatIsAConfiguration_IsNotAChild`,
  `ASettingThatIsAConfiguration_IsNotAsked`, `AnUndeclaredChild_IsNotAsked`.

- Validation reports a mismatch at the path of the declared child, against the execution its parameter states. A failed resolution names the failing child slot or the types the operator is written for. [Contract](../docs/guide/fundamentals/invariants-and-validation.md#what-the-walk-covers).
  `Validation_ReportsAForwardedChildAgainstTheExecutionItsParameterStates`,
  `Validation_DoesNotReportAForwardedChildThatSupportsItsExecution`, `AResolveFailingOnAChild_NamesTheChild`,
  `AResolveFailingOnTheOperatorItself_NamesWhatItIsWrittenFor`.

- A fixed-signature parent passes its declared problem type to its children. A child written for a narrower problem is rejected before construction, and a matching or wider child resolves. [Contract](../docs/contributing/architecture/execution-resolution.md#results-and-construction).
  `AFixedSignatureParent_RejectsASubclassOnlyChildBeforeConstruction`,
  `AFixedSignatureParent_ResolvesAndRunsWithAMatchingSubclassChild`,
  `AFixedSignatureParent_ResolvesAChildWrittenForAWiderProblem`.

#### Executor reuse and construction failures

- A scope builds an executor once at every authoring arity. Compatible problem contracts and search states reuse it, and child scopes and new roots build their own. [Contract](../docs/contributing/architecture/execution-resolution.md#results-and-construction).
  `StatefulLeaf_ChildScopeObservationBuildsItsOwnStateAndKeepsTheParents`,
  `StatefulLeaf_EachScopeBuildsItsOwnPrivateFields`,
  `StatefulLeaf_CompatibleProblemContractsShareTheExecutorOfTheirScope`,
  `InputFreeTerminator_CompatibleSearchStatesShareTheCounterOfTheirScope`,
  `AlgorithmBridge_BuildsOncePerScopeThroughTheRequestedRunTypes`.

- A scope that has built a configuration rejects a request for incompatible run types instead of building a second executor. [Contract](../docs/contributing/architecture/execution-resolution.md#shared-configurations).
  `ATwoStateAlgorithm_IsBuiltForOneOfItsStatesInAScope`.

- A construction failure ends the scope tree, including its child scopes. A new root builds fresh private data. [Contract](../docs/contributing/architecture/execution-resolution.md#adaptation-failures-and-lifetime).
  `StatefulLeaf_StateCreationFaultEndsTheScopeTreeAndIsRetriedInANewScope`,
  `StateCreationFailure_EndsTheScopeTreeAndIsRetriedInANewScope`,
  `ConstructionFailureIsRetriedInANewScopeWithFreshPrivateData`.

#### Composite topology

- A wrapping or multi operator resolves its children on every construction and keeps them. Rebinding in a child scope builds a new composite while the earlier one keeps its children. A composite uses the leaf its scope already built, and independent roots share nothing. [Contract](../docs/contributing/architecture/operator-implementation.md#wrapping-and-multi-operators).
  `ConcreteComposite_RebindsItsChildWithoutResettingState`, `CompositeTargetWrapperWrapsTheOneExecutorOfItsScope`,
  `DescendantObservation_RebindsChildrenAndPreservesBothStates`,
  `CompositeInAChildScope_UsesTheLeafThatScopeAlreadyBuilt`,
  `IndependentRoots_CreateIndependentCompositeAndChildState`.

- A composite validates its configuration before it resolves children. [Contract](../docs/contributing/developer-guidelines.md#§-4-7-validate-complete-configurations-when-building).
  `ConcreteComposite_ValidatesBeforeResolvingChildren`.

- A multi operator keeps its child order, repeated references share one child executor, and an empty child list reaches its executor; routers reject one when built. [Contract](../docs/contributing/architecture/operator-implementation.md#wrapping-and-multi-operators), [MultiOperator](../src/HeuristicLib/Operators/Composition/MultiOperator.cs).
  `MultiFactory_PreservesChildOrder`, `MultiFactory_RepeatedReferencesShareOneChildExecutor`,
  `MultiFactory_PassesAnEmptyChildCollectionToItsConstructor`.

### Individual budget and deferred resolution tests

Covers `DeferredAlgorithmResolutionTests`, `SubstitutedBudgetTests`, `OperatorCountBudgetAlgorithmTests` and
`MutatorSelectionTests`. A † marks a test that the rule tables above also cite.

#### Deferred construction and sharing

- Cycle resolves fresh children for each turn unless sharing applies. The sharing scope owns the executor, so a direct request there receives it, while equal but distinct configurations and other owners build their own. A shared executor keeps its children and graph. Each turn forks the random number generator by its index. [Contract](../docs/contributing/architecture/execution-resolution.md#deferred-construction), [Contract](../docs/guide/fundamentals/configurations.md#sharing-executors), [Contract](../docs/extend/writing-meta-algorithms.md#preserve-run-behavior).
  `Cycle_RepeatedChildrenRespectSharingAcrossInvocations`, `Cycle_SharingBelongsToTheScopeAndUsesReferenceIdentity`,
  `CycleSiblingsKeepSeparateChildrenWhenTheyAreShared`,
  `Cycle_SharedActivationsUseTheScopesExecutorAndOtherActivationsTheirOwn`,
  `Cycle_SharedExecutorsKeepTheirChildrenAndTheObservationOfTheirGraph`.

- Sharing fails for a configuration that the scope is building or has already resolved. [Contract](../docs/contributing/developer-guidelines.md#§-4-3-resolve-declared-children-through-the-resolution-scope).
  `Algorithm_SharingItselfWhileBuilding_IsAnError`, `Cycle_SharingAnAlgorithmTheScopeHasAlreadyBuilt_IsAnError`.

- Pipeline stages and terminators keep private state per scope. A paused deferred stream keeps its executors and observation while another scope resolves an observed copy. A discarded executor releases its observer. [Contract](../docs/contributing/architecture/execution-resolution.md#deferred-construction), [Contract](../docs/contributing/architecture/execution-resolution.md#adaptation-failures-and-lifetime).
  `Pipeline_StagesAreFreshAndDoNotPublishStateToTheirParent` †,
  `PausedDeferredStream_KeepsItsObservationContextForLaterActivations` †, `Cycle_DiscardedExecutorReleasesItsObserver` †,
  `StateTermination_EachScopeHasItsOwnLimitAndContextualChecks`.

- Each budget construction owns its counter or duration. A paused budget keeps its usage, while a sibling scope, a nested budget or a direct run of the original algorithm counts separately. An algorithm duration budget measures each call of its executor separately. [Contract](../docs/contributing/architecture/execution-resolution.md#inspection-and-budgets).
  `OperatorBudget_PrivateUsageSurvivesPauseButNotResolutionInASiblingScope`,
  `Budget_CountsOnlyTheCallsOfTheAlgorithmItHolds`, `NestedCountAndDurationBudgets_KeepBothDeclarationsAcrossRebinding`,
  `AlgorithmDuration_PausedInvocationKeepsItsOwnDurationAcrossRebinding`,
  `OperatorBudget_RebindingKeepsClockBeforeTraceAndExcludesObservationDuration` †.

#### Budget configurations and placement

- A budget or counting shortcut equals the graph written by hand and keeps the receiver's type. Counters compare by reference, and copies keep the same counter. Time-based configurations declare only their data and compare by value. [Contract](../docs/guide/fundamentals/operator-composition.md#budgets-on-operator-work), [Contract](../docs/guide/fundamentals/configurations.md#the-configuration-graph).
  `Budget_EqualsTheGraphWrittenByHand`, `Counting_EqualsTheGraphWrittenByHandAndKeepsTheReceiversType`,
  `Counters_AreDifferentButCopiesKeepTheSameOne`, `ConcretelyTypedTarget_CanBeWrapped`,
  `TimeBasedConfigurations_DeclareOnlyTheirDataAndCompareEqual`.

- A placement adds the work of several operators to one budget. Each `Counting` or `Timing` places one wrapper, which counts calls or candidate work. [Contract](../docs/guide/fundamentals/operator-composition.md#budgets-on-operator-work).
  `CombinedInvocationBudgetCountsMutationAndCrossoverOncePerCallAcrossIndependentRuns`,
  `CombinedCandidateBudgetSumsWorkFromDifferentOperations`,
  `CombinedDurationBudgetSumsMutationAndCrossoverWithConstructorParity`,
  `GeneralDurationBudgetAndSingleSelection_StopAtTheirOwnMeasuredWork`.

- A budget restarts each time it is built, such as in every Cycle turn, and a budget around the Cycle spans the turns. Budgets with distinct targets coexist in one scope, a shared operator receives each requester's budget wrapper, and a direct request for the original is not counted. [Contract](../docs/contributing/architecture/execution-resolution.md#inspection-and-budgets).
  `BudgetAroundAInsideTheCycle_RestartsEachTurn`, `BudgetAroundTheCycle_CountsEveryCallBeneathIt`,
  `BudgetsInsideAndAroundTheCycle_CountIndependently`, `TwoBudgetsWithDistinctTargets_ResolveInOneScopeInEitherOrder`,
  `NestedBudgetsWithDistinctTargets_EachStopAtTheirOwnCount`, `SharedOperator_StillReceivesEachRequestersBudget`,
  `Budget_DoesNotReachADirectRequestForTheOriginalAlgorithm`.

- A sharing entry follows a budget's substitution. A target inside a shared cache gives its caller a private copy, and a budget around the sharing node reaches inside. [Contract](../docs/guide/fundamentals/configurations.md#sharing-executors).
  `BudgetInsideASharedCache_GivesItsCallerAPrivateCopy`,
  `BudgetAroundTheSharingNode_ReachesInsideTheSharedCache`.

- Counting one operation of a multi-operation configuration keeps one executor, including across shared turns. [Contract](../docs/contributing/architecture/execution-resolution.md#operation-parameterized-operators).
  `MultiOperationOperator_KeepsOneExecutorWhenOneOperationIsCounted`,
  `MultiOperationOperator_KeepsOneExecutorAcrossTurnsUnderSharing`.

- A counter or duration outside a budget is one result per run. It spans fresh executors, is readable before the run and after a failure, and copied configurations count separately in their runs. [Contract](../docs/guide/fundamentals/configurations.md#sharing-executors), [Contract](../docs/contributing/architecture/execution-nodes.md#ownership).
  `Counter_SpansTheRunAcrossFreshExecutors`, `Counter_IsPerRun`, `Counter_StaysReadableAfterAFailedRun`,
  `Counter_CopiedConfigurationsCountSeparatelyInTheirRuns`, `ReadingABudgetsCounterBeforeTheRun_LeavesTheBudgetWorking`,
  `DurationAccountingAndTheTerminator_UseOneExactlyMeasuredResultPerRun`.

- Counting and invocation budgets count successful calls, and a duration budget times failed calls. A candidate budget counts candidate work and fails when built for an operation without any. [Contract](../docs/guide/fundamentals/operator-composition.md#budgets-on-operator-work).
  `Counting_DoesNotCountFailedAttempts`, `InvocationBudgetOnAFailingChild_CountsOnlySuccessfulCalls`,
  `DurationBudgetOnAFailingChild_TimesTheFailedCall`, `CandidateBudget_CountsCandidateWork`,
  `CandidateCounting_OfAnOperationWithoutCandidateWork_FailsWhenBuilt`.

- Targets after a budget are named from the current configuration. A reference the budget's copy still holds matches, and a wrapper whose child an earlier call changed is an error naming the routes. [Contract](../docs/guide/fundamentals/configurations.md#what-substitute-guarantees).
  `Counting_AfterABudget_FindsAHookThatIsStillInTheCopy`,
  `Counting_OfAWrapperWhoseChildAnEarlierCallChanged_IsAnErrorAndTheRoutesWork`.

- Counting and budgets that do not stop leave a seeded run unchanged, including an adaptive mutator. [Contract](../docs/guide/fundamentals/operator-composition.md#budgets-on-operator-work).
  `CountingAndBudgets_DoNotChangeASeededRun`, `AdaptiveMutator_KeepsItsStrengthControlThroughCounting`.

- A budget placed after the analysis times the operator but not the observer, one placed before it includes the observer's time, and the analysis still observes every call. [Contract](../docs/guide/fundamentals/operator-composition.md#budgets-on-operator-work).
  `ADurationBudget_WrapsTheOperatorRatherThanTheAnalyzerObservingIt` †,
  `ADurationBudget_DoesNotHideTheOperatorFromAnAnalyzer` †, `OperatorBudget_KeepsAnalysisObservationsOnTheCountedOperator`,
  `ADurationBudgetAppliedBeforeTheAnalysis_IncludesTheObserversTime`.

#### Budget stopping and terminators

- A budget is checked after each yielded state and stops after the state that reaches or crosses its limit. A nonpositive limit stops after the first state, and an inner algorithm can complete first. [Contract](../docs/guide/fundamentals/operator-composition.md#budgets-on-operator-work).
  `Budget_StopsAtTheFirstStateAfterItsLimit` †, `EvaluatorBudget_YieldsThroughTheStateReachingTheLimit`,
  `DurationBudget_YieldsThroughTheStateReachingTheLimit`,
  `WithMaxAlgorithmDuration_CompletesNormally_WhenInnerAlgorithmCompletesFirst`, `CreatorBudget_StopsAtTheInitialState`,
  `CrossoverBudget_StopsAtTheStateReachingTheLimit`, `MutatorBudget_StopsAtTheStateReachingTheLimit`,
  `RunStreaming_WithNonpositiveBudget_StopsAfterFirstState`.

- A count or duration terminator reads the run result of the node it holds, wherever that node is placed. It stops at the maximum, and a nonpositive maximum is terminal at once. [Contract](../docs/guide/execution/observability-and-analysis.md#share-accounting-with-a-terminator), [AfterOperatorCountTerminator](../src/HeuristicLib/Operators/Terminators/AfterOperatorCountTerminator.cs).
  `AfterOperatorCountTerminator_CanUseSharedCounterAcrossObservedOperators`,
  `AfterOperatorCountTerminator_IsImmediatelyTerminal_WhenMaximumCountIsNotPositive`,
  `AfterOperatorDurationTerminator_IsTerminalAtMaximumDuration`,
  `AfterOperatorDurationTerminator_IsImmediatelyTerminal_WhenMaximumDurationIsNotPositive`.

#### Mutation selection and routing

- Type selection reaches the mutators of a composite and of the algorithms a Cycle holds. Children are selected before the composite. [Contract](../docs/guide/fundamentals/configurations.md#select-by-type-or-predicate).
  `RoleSelection_CountsTheConfiguredCompositeAndEachOfItsChildren`,
  `RoleSelection_ReachesTheMutatorsOfTheAlgorithmsACycleHolds`.

- An algorithm routes each offspring to its mutator at the mutation rate, with the same results as `AppliedAtRate` under one seed. Only the configured mutator is a source, observers count only routed offspring, nonmutating rates never call it, and neither extreme draws a random number. [Contract](../docs/contributing/architecture/operator-implementation.md#wrapping-and-multi-operators).
  `MutationRate_MatchesExplicitAppliedAtRate_WithTheSameSeed`,
  `MutationRate_OnlyOffersConfiguredSources_AndCountersSeeOnlyRoutedCandidates`,
  `NonMutatingRates_DoNotObserveTheConfiguredSource_EvenWhenItIsTheSharedNoChangeMutator`,
  `MutationRate_DrawsFromTheRandomNumberGeneratorOnlyBetweenItsExtremes`.

- A paused algorithm keeps its executors while another scope resolves an observed copy. [Contract](../docs/contributing/architecture/operator-implementation.md#wrapping-and-multi-operators).
  `PausedAlgorithm_KeepsItsMutator_WhenAnotherContextAddsASourceObserver`.
