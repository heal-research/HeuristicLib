# Unit test rework plan

Status on 2026-11-20: **Phase 0, the vector prototype and [trial batch 2](unit-test-rework-trial-specs.md) are implemented and [validated on `dev`](#recheck-on-the-dev-merge).** The developer accepted the recommendations in [Decisions](#6-decisions) on 2026-11-13, with D-T5 revised: reflection is generally avoided in tests but not categorically prohibited. The developer then asked for the [phase 0 recommendations](#decisions-raised-by-phase-0) to be built as a prototype first, with discussion later; only decisions that affect the whole system need settling up front. The audit below was measured on `8e22bee2` of the `unit-test-rework` branch.

## Goal

Raise the signal of the unit suites per line of test code. A test has signal when a plausible defect in the code it owns makes it fail, and when its failure names the broken rule. The rework removes tests that cannot fail for a plausible defect, merges tests that fail for the same defect, and adds the boundary cases that decide documented rules but are missing today.

Test count is not the target. Some steps add cases. Progress is measured by the [mutation score](#51-mutation-testing-with-strykernet) of the production files a step touches, which must not fall, and by test lines per killed mutant, which should fall.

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

#### Step 1.3: `ValueArray`

`ValueArray<T>` is the primitive behind configuration equality and the rule that records hold no `IEnumerable`. Keep its structural cases (default against empty, nested arrays, null elements, a record holding a `ValueArray`, snapshot against no-copy conversions) and move its equality facts onto the same properties as step 1.2.

#### Step 1.4: composite configuration equality

Replace the 95 facts in the nine `*ConfigurationEqualityTests` files with:

1. One theory in `Operators/CompositeConfigurationEqualityTests.cs` over a `TheoryData` of composite factories, one entry per role and composite kind. Each row checks: separately built equal composites are equal with equal hashes; reordered children, a different child and a different child count are unequal; the children are snapshotted from a mutable source. Per-role coverage stays, written once.
2. The role-specific facts that are not about the child collection: omitted weights against explicit uniform weights, concurrency settings, the child selector of a selection-based composite, iteration counts.
3. Delete the `Exposes*` getter checks; the equality rows already read the children.

If the developer wants the "no `IEnumerable` in records" rule enforced rather than sampled, that is an analyzer and a separate decision, [D-T6](#6-decisions).

**Phase 1 estimate:** about 300 cases and 3,600 lines become about 130 cases and 1,400 lines. The mutation score of the targeted files must not fall.

The first part of step 1.4 replaces 14 facts for mutation, refinement, interception and termination with six theory
rows. The theory checks snapshotting and ordered child equality. The same Stryker 5.1.0 run found both sets killed
the same two mutants. The full suite killed 12 of the 14 tested mutants, with no timeouts or runtime errors.
The report is in the core test project's ignored `StrykerOutput/2026-11-29.23-57-26` directory.

### Phase 2: operator and algorithm parameter compression

#### Step 2.1: inventory documented parameter semantics

For each operator family under `Operators`, `Encodings/*/Crossovers`, `Encodings/*/Mutators`, `Encodings/*/Creators` and the selectors, list each numeric setting with its documented classes, taken from XML documentation and the existing class summaries of the parameter-semantics tests. Settings without documented classes are listed as questions for the developer, not guessed.

#### Step 2.2: boundary tables at the owner

Rewrite the parameter theories with [2.2](#22-select-values) tables. For `CrossoverParameterSemanticsTests` and `MutationParameterValidationTests` this adds 0.0, 1.0 and their neighbours, removes duplicated out-of-range rows, and merges each `*_PreserveUnconventionalValues` getter round trip into the behavioural theory of the same setting, keeping only "construction does not throw".

#### Step 2.3: forwarding tests get one row per class

Apply [2.3](#23-test-the-rule-where-it-is-owned) to `MutatorSelectionTests`, `AlpsMutationCompositionTests` and any other algorithm-level theory that repeats an operator's table, as in the [worked example](#27-worked-example-mutation-rate).

#### Step 2.4: fact families become theories

Convert families of facts with one shape into a theory, where the cases differ only in data: comparison operators of `IntegerVector`, `Floor`/`Ceil`/`Round` conversions of `RealVector`, `Zdt1Tests` to `Zdt6Tests` constructor dimension checks, and similar families found by the inventory. Readable case names come from `TheoryData` with named rows or a `ToString` on the row record, so a failing row names the rule.

#### Step 2.5: test function oracles

Replace copied formulas with, in order of preference:

1. **Closed forms and literature values**, with the source in a comment. For example, Ackley at $(1, 1)$ is $20\,(1 - e^{-0.2})$, because both cosine terms equal one; the test states that expression or its decimal value, not the implementation's sum. Global optima: value 0 at the origin for Sphere, Rastrigin, Griewank and Ackley, and at $(1, \dots, 1)$ for Rosenbrock.
2. **Invariants as properties**: symmetry $f(x) = f(-x)$ for Sphere, Rastrigin, Griewank and Ackley; invariance under coordinate permutation for the symmetric functions; non-negativity; on the ZDT Pareto set ($x_2 = \dots = x_n = 0$, so $g = 1$) the documented front, $f_2 = 1 - \sqrt{f_1}$ for ZDT1 and ZDT4, $f_2 = 1 - f_1^2$ for ZDT2 and $f_2 = 1 - \sqrt{f_1} - f_1 \sin(10 \pi f_1)$ for ZDT3; the bounds of each coordinate's domain as boundary rows.
3. **Metamorphic relations** for the meta-functions: shifting by $s$ equals evaluating the base at $x + s$, the convention of `ShiftedTestFunction`; scaling and an identity rotation reduce to the base function.

The finite-difference gradient checks stay as they are.

#### Step 2.6: algorithm tests

Keep one seeded determinism test and one smoke convergence test per algorithm. Merge facts that run the same algorithm with interior variations of one setting under [2.2](#22-select-values). Do not move tests between suites.

**Phase 2 estimate:** case counts in the parameter files stay roughly flat because boundary rows replace redundant rows; algorithm-level runs fall by about half where tables move to the owner; fact-to-theory conversion removes about 1,000 lines.

### Phase 3: execution tests by documented rule, and language boilerplate

#### Step 3.1: rule matrix for execution, analysis and meta-algorithm tests

For every test in `Execution`, `Analysis`, `Algorithms/MetaAlgorithms` and the operator inspection, topology and compatibility tests, record the documented rule it pins: a paragraph of [execution nodes](../docs/contributing/architecture/execution-nodes.md), [execution resolution](../docs/contributing/architecture/execution-resolution.md) or [analyzers](../docs/contributing/architecture/analyzers.md), or a decision in an accepted plan. Keep the matrix in [appendix D](#appendix-d-execution-rule-matrix) of this plan, not in code. Then:

- **Several tests per rule through different fixtures**: merge into one theory over the fixtures, for example the budget tests over `Counted` and `Timed`.
- **A rule with no test**: add the missing test.
- **A test with no rule**: either the rule is real and undocumented, which goes to the developer to document or drop, or the test pins incidental behaviour and is deleted.

Reference-identity assertions stay where identity is the documented contract ([1.4](#14-execution-tests-are-less-coupled-than-assumed)). Graph-shape assertions that a complete "written by hand" comparison in the same class already covers are removed.

This step is mostly classification; its count reduction is unknown until the matrix exists and is not estimated here.

#### Step 3.2: split kitchen-sink tests

Split `OperatorOwnershipTests.PublicApi` and the other tests that use the private `Check` and `Reject` helpers in `OperatorOwnershipTests` and `OperatorLifecycleTests` into one fact or theory row per rule, with Shouldly assertions. Case count rises; each failure names its rule.

#### Step 3.3: make operation tables readable

Replace the integer operation index in `OperationBindingTests` with named `TheoryData` rows, so a failure reports the operation by name. No rows are added or removed.

#### Step 3.4: review reflection in tests

Use the files in the original [audit](#15-rule-conflicts-found) to find remaining reflection checks. `RoleContractArityTests` already uses Roslyn on `dev`. Prefer a compile-time check such as `TerminalSymbol symbol = terminalNode.Symbol;`, ordinary type checks such as `typeof` and `IsAssignableTo`, or Roslyn source analysis. Use an analyzer when the rule should hold for user code too. Where reflection remains justified under the developer guidelines, document the reason and preserve the check.

#### Step 3.5: remaining language boilerplate

Search the remaining suites with the patterns in [4.2](#42-checklist-before-adding-a-test) and delete L1 tests that phases 1 and 2 did not reach. A `ToString` test stays only when the format is documented or parsed back.

**Phase 3 estimate:** reflection reviewed in 7 files and kept only with a stated reason; 14 kitchen-sink tests split into roughly 40 rule-named cases; other counts are set by the rule matrix.

### Phase 4: adopt the guidelines

After acceptance of [D-T1](#6-decisions), move [section 4](#4-agent-and-contributor-guidelines) into `test/README.md` under a new "Writing tests" heading, and add one row to the guidance table in `AGENTS.md`:

```markdown
| Writing or reworking tests, choosing test values | [Test suite guide § Writing tests](test/README.md#writing-tests) |
```

`CLAUDE.md` imports `AGENTS.md` and needs no change.

## 4. Agent and contributor guidelines

These rules are written to be moved into `test/README.md`. They apply to unit tests in `HeuristicLib.Tests` and `HeuristicLib.Tests.Experimental`; API usage specs and documentation examples keep their own guidance.

### 4.1 Rules

1. **Test a behaviour where it is implemented, once.** A member inherited from a base type, or forwarded to a BCL type, is tested in the base type's tests. Derived types are tested only for what they override or add.
2. **Do not test C# or the BCL.** No tests that `HashSet` or `Dictionary` find an equal key, that `GetHashCode` is stable on an immutable instance, that an `init` property returns what was set, that `^1` indexing works on a forwarding indexer, or that record-generated equality works. Hand-written `Equals` and `GetHashCode` get one contract, preferably a property.
3. **Write the partition before the values.** Name the classes, their boundaries and the special values per [section 2](#2-boundary-value-and-equivalence-partitioning-framework). One interior value per class. Boundaries with both neighbours. NaN and both infinities for every `double` input. Use `Boundaries` constants.
4. **Give the full boundary table only to the owner of the rule.** Callers that forward the input get one row per class.
5. **Choose an independent oracle.** In order: a closed form or literature value with its source; an invariant or metamorphic relation; a differential comparison against an independent route, such as an explicit composition or finite differences. Never compute the expected value with the implementation's formula.
6. **Assert observable behaviour.** Prefer run results, counters, diagnostics and seeded determinism. Assert reference identity only where identity is documented, as for configuration references in resolution, sharing and substitution.
7. **One rule per test, named after the rule.** No hand-rolled `Check` helpers that bundle unrelated rules. Use Shouldly. A failure message must identify the rule without reading the test body.
8. **Use a theory when cases share arrange, act and assert,** and differ only in data. Give rows readable names. Use a fact for a single case.
9. **Every new test must be able to fail.** Before adding it, name the plausible defect it catches, such as `<` written as `<=`, a dropped NaN branch or a swapped argument. If no plausible defect makes it fail, do not add it. For changes to the files under [mutation testing](#51-mutation-testing-with-strykernet), run Stryker on the changed files and do not leave new survivors without a reason.
10. **Avoid reflection.** Prefer compile-time checks, `typeof` and `IsAssignableTo`, or Roslyn. Use reflection only where those cannot express the check clearly, and state the reason in a comment.
11. **No tests of behaviour that a later accepted plan step removes.**
12. **Use deterministic randomness.** Stub generators for rule boundaries, fixed seeds for runs, and reproducible seeds for property tests.
13. **Report rules, not counts.** Plans and reviews say which rules are newly covered, not how many tests were added.

### 4.2 Checklist before adding a test

- Does a test of the owning type already cover this? Search the base type's tests first.
- Is the expected value computed independently of the implementation?
- Which plausible defect makes this test fail?
- Does the table contain a second interior value of a class, or miss a boundary neighbour or a special value?
- Would this test still pass if the production member were an auto-property, a forwarding call or record-generated code? Then it tests the language.

Search patterns for existing boilerplate: `HashSet_`, `Dictionary_`, `UsableAsDictionaryKey`, `GetHashCode_SameInstance`, `Equals_SameReference`, `IndexFromEnd`, `FromEndIndex`, `_Exposes`, `PreserveUnconventionalValues`, `ImplicitConversion_`, and private `Check(` helpers. `using System.Reflection` in a test file is a prompt to look for a simpler alternative, not boilerplate.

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

**Why CsCheck.** It is a C# library with explicit generator combinators (`Gen.Int[0, 10]`, `Gen.Double.Array[0, 8]`, `Gen.Select`, `Gen.OneOfConst`, `Gen.Frequency`), shrinking, and a printed seed that reproduces a failure. FsCheck derives generators for arbitrary types through reflection, which the [rules](#41-rules) avoid where an explicit alternative exists, and its C# ergonomics are weaker.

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

| Implementation / fixture                  | Facts              | Observed failure or applicability reason                                                                                                                                                                  | Classification                                               |
| ----------------------------------------- | ------------------ | --------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- | ------------------------------------------------------------ |
| SimulatedBinary / bounded real vectors    | C4                 | Generated parents inside `[-1,1]^4` produced children outside it. XML remarks explicitly require a separate clamp.                                                                                        | Not applicable by documented design.                         |
| BitUniform / fixed-cardinality BoolVector | C1, C2, C3, C4, C5 | Each failed at resolution with `InvalidOperationException`: `BoolVectorSearchSpace` is not a base of `FixedCardinalityBoolVectorSearchSpace`. C4 also disclaims cardinality in its contract.              | Not applicable to the run signature; not a crossover defect. |
| EdgeRecombination / permutation           | C5                 | Not declared idempotent: code chooses a random tour start and either orientation, so equal tours need not produce the same vector. No failing C5 claim was made.                                          | Not applicable by design.                                    |
| Proportional / single objective           | S4, S5             | Not declared order-based: weights depend on objective magnitudes. Confirmed from `Select` and its existing tests; no XML description of this classification was found.                                    | Not applicable by design.                                    |
| LinearRank / single objective             | S1, S2, S3, S4, S5 | Each generated fact threw; a direct two-member reproduction with objectives `[1,2]`, count 2 and seed 42 throws `ArgumentOutOfRangeException` at `list[index]`. The one-based index reaches `list.Count`. | Possible production defect.                                  |
| NoSameMates / single objective            | S2                 | For count 1 the result is `[null]`, which is not a population member; the final slot is also unfilled for other odd counts.                                                                               | Possible production defect.                                  |

Best and Worst have an additional S1 applicability limit: requests above population size are omitted because their `Take(count)` truncates at population size rather than rejecting the request. Counts 0, 1 and population size are still asserted. Neither has a whole-fact exemption. There are no creator or completeness-guard exemptions in this continuation.

**Code-derived properties for review.** C5 declarations come from `CrossParents`/`Cross`: weighted blends collapse for equal parents, position-copying preserves them, Order preserves the original permutation, while EdgeRecombination preserves tour edges rather than vector identity. AlphaBetaBlend uses an interior weight of 0.5 so equal-parent arithmetic is exact. Selector order classifications come from comparisons/ranks, objective-independent random draws, and the configured children of Elite, GenderSpecific and NoSameMates. Proportional uses magnitudes. On one objective Pareto fronts give ranks, including ties; this does not assert order invariance for multi-objective crowding distances. Best/Worst's upper count limit comes from code, not documentation. Generated objective values are finite integers in `[-10,10]`, including ties, with distinct candidate IDs; `x³+x` is exact over this domain and preserves ties. This finite generator is a domain choice for the metamorphic relations, not a newly documented restriction on production selectors.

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

The guard fixtures passed with their full lists. In the temporary checkout, removing one factory per role produced four failures naming the missing `NormalDistributedCreator`, `AlphaBetaBlendCrossover`, `GaussianMutator` and `BestSelector<TCandidate>`. The final whole-solution Release run passed 3,867 cases, with 48 skips and zero failures.

## 6. Decisions

The developer accepted these decisions on 2026-11-13. D-T5 was revised from the recommendation to remove all reflection from tests.

| ID   | Question                                                                                                                                                   | Decision                                                                                                                                                                                                                                | Needed by |
| ---- | ---------------------------------------------------------------------------------------------------------------------------------------------------------- | --------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- | --------- |
| D-T1 | Should the framework in section 2 and the rules in section 4 become repository guidance in `test/README.md`, referenced from `AGENTS.md`?                  | Yes, after phase 1 has tried them on real tests, so the text reflects what worked.                                                                                                                                                      | Phase 4   |
| D-T2 | Should `CsCheck` be added to the core and Experimental unit test projects?                                                                                 | Yes, after the step 0.2 spike.                                                                                                                                                                                                          | Step 1.2  |
| D-T3 | Should Stryker.NET be added as a local tool with scoped manual runs, without a CI gate at first?                                                           | Yes, provided step 0.1 shows it runs on Microsoft.Testing.Platform or the VSTest fallback.                                                                                                                                              | Phase 1   |
| D-T4 | Should vector contracts use a shared abstract generic test class in `TestSupport`, or only property tests per type?                                        | The abstract class with properties inside, as sketched in step 1.2. It keeps per-type reporting while writing each rule once.                                                                                                           | Step 1.2  |
| D-T5 | How should tests treat reflection, and should the backlog sentence "Use reflection for compiled API shape" change?                                         | Reflection is generally avoided but not categorically prohibited. Step 3.4 replaces it where a simpler alternative exists and keeps it with a stated reason otherwise. The backlog sentence now prefers compile-time checks and Roslyn. | Step 3.4  |
| D-T6 | Is the cross-role equality theory of step 1.4 enough, or should an analyzer also enforce that configuration records hold collections only as `ValueArray`? | The theory now; the analyzer as a separate backlog item if the rule is broken again.                                                                                                                                                    | Step 1.4  |
| D-T7 | When a cited test is renamed or merged, is a mapping row in appendix C enough, leaving historical plans unchanged?                                         | Yes. Plans record decisions as taken.                                                                                                                                                                                                   | Phase 1   |
| D-T8 | Which execution rules without documentation, found in step 3.1, should be documented rather than have their tests deleted?                                 | Decided per rule from the matrix, with the developer; no blanket answer.                                                                                                                                                                | Step 3.1  |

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

## Appendix A: progress record

| Step                                        | Date       | Cases before → after                       | Lines before → after                             | Targeted files                                                               | Mutation score before → after                                                |
| ------------------------------------------- | ---------- | ------------------------------------------ | ------------------------------------------------ | ---------------------------------------------------------------------------- | ---------------------------------------------------------------------------- |
| baseline                                    | 2026-11-13 | 3,340                                      | 55,542                                           | —                                                                            | not measured                                                                 |
| phase 0 pilot                               | 2026-11-13 | core 2,816 → 2,867, nothing deleted        | +296                                             | `Vector.cs` and the four vector types                                        | `Vector.cs` 33/36 → 35/36                                                    |
| steps 1.1–1.2, vector types (prototype)     | 2026-11-13 | core 2,867 → 2,755                         | core 40,156 → 39,269 (−887 against the baseline) | `Vector.cs` and the four vector types                                        | no kill lost; `Vector.cs` 35/36                                              |
| boundary trial, `RandomCrossover.Bias`      | 2026-11-14 | core 2,755 → 2,761                         | test file 102 → 110 (+8)                         | `RandomCrossover.cs`                                                         | old 3/4 → new 4/4; no kill lost                                              |
| boundary trial, `RandomExtensions.NextBool` | 2026-11-14 | core 2,761 → 2,767                         | test file +6                                     | `RandomExtensions.cs`                                                        | `NextBool` old 1 → new 2; no kill lost                                       |
| trial batch 2, T1 boundaries                | 2026-11-14 | core 2,767 → 2,882                         | targeted test files 1,394 → 1,568 (+174)         | `RandomExtensions.cs`, `RealVector.cs`, `IntegerVector.cs`, `Permutation.cs` | random old 12 → new 21; clamp 42 → 100; swap 7 → 19; no kill lost            |
| trial batch 2, T2 mutator/G                 | 2026-11-14 | core 2,882 → 2,930                         | BitSwap tests plus contracts 91 → 285 (+194)     | `BitSwapMutator.cs`                                                          | membership old 15 → new 15; 24/27 overall before and after; no kill lost     |
| trial batch 2, T2 crossover/G               | 2026-11-14 | core 2,930 → 3,020                         | +242                                             | encoding crossover role contracts                                            | additive; no deletion or mutation comparison                                 |
| trial batch 2, T2 creator/G                 | 2026-11-14 | core 3,020 → 3,042                         | +161                                             | encoding creator role contracts                                              | additive; no deletion or mutation comparison                                 |
| trial batch 2, T2 selector/G                | 2026-11-14 | core 3,042 → 3,098                         | +195                                             | single-objective selector role contracts                                     | additive; no deletion or mutation comparison                                 |
| trial batch 2, T4 algorithms                | 2026-11-14 | core 3,098 → 3,128                         | +284                                             | GA, both ES modes, NSGA2, HillClimber; GA/base mutation scope                | 35/48 overall; old 15, new 15, 2 old-only; retained both GA facts            |
| trial batch 2, T3 functions                 | 2026-11-14 | core 3,128 → 3,234 (3,247 before deletion) | affected tests/helpers 754 → 853 (+99)           | `Problems/TestFunctions/**`                                                  | old 329 → new 333; 0 old-only; post-deletion 383/399 → 389/399; no kill lost |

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

| Old test | New test or theory row | Cited in |
| -------- | ---------------------- | -------- |

## Appendix D: execution rule matrix

Filled in by step 3.1.

| Rule and source | Tests | Action |
| --------------- | ----- | ------ |
