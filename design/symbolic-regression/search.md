# Search spaces, grammars and variation

[Overview](README.md) · [Templates](templates.md) · [Constraints](constraints.md)

## Specify the language once

```csharp
var inputs = data.Inputs.Schema;
var space = new ExpressionTreeSearchSpace(
    inputs: inputs, maximumLength: 25, maximumDepth: 8,
    symbols: [..Symbols.Defaults(inputs), Symbols.Sine]);

var stricter = space with { MaximumLength = 15 };
```

Here the input schema is known, so the collection spread can expand the defaults immediately. The [estimator](regression.md#estimator-integration) binds its inputs later, during fitting.

An omitted catalogue with known inputs selects the complete data-dependent defaults. An explicit catalogue contains exactly the given declarations, including terminals. A list of only addition and multiplication cannot terminate a tree. The schema describes available columns. It does not silently introduce terminals. Retain the single `symbols` argument. No `FromSymbols` alias or competing lists of operations and additions. If a grammar is given and symbols are not, the space uses exactly the symbols of the grammar.

| Columns in the schema | `Symbols.Defaults(inputs)`                                     |
| --------------------- | -------------------------------------------------------------- |
| Always                | `DefaultOperations`, one group of all variables, one parameter |
| Numeric arrays        | also `Mean`, `Std`, `Min`, `Max`                               |
| Boolean               | also `If`, `And`, `Or`, `Not`                                  |
| Boolean arrays        | also `Any`, `All`                                              |
| Text or dates         | an error that names the columns                                |

Add `Symbols.Element` and `Symbols.Segment` explicitly. A vector of 64 values has 2,080 segments, which makes the search much larger. Without `inputs`, every variable is one `Float64` per row. With `inputs`, the training data must have all these columns with the same types, also those that no symbol reads.

Order matters for deterministic sampling. Keep symbol selection weights separate from weights inside a variable group. Changing sampling weights must not invalidate an admitted tree. With a grammar, only its productions have weights. Weights on symbols or inside a variable group are then an error. Unrestricted membership retains aggregate coverage of operations, inputs and constant kinds. Rebuild dependent samplers when weights change. Reconstruct the catalogue when changing symbols unless dependent weights and indexes can be reconciled safely.

One `ExpressionTreeSearchSpace` owns the hard limits and optional `Grammar`, `Dimensions` and `Rules`. Its ordinary root must be internally well typed. `ForResult` intersects a consumer's result requirement with existing restrictions. It may apply an allowed promotion and must preserve the required shape. Reject proven contradictions. Never weaken a requirement that was already present.

## Types that fit together

An author only writes what a symbol emits. The library finds from this which types a symbol accepts and returns. The compiler uses the same rules, so a formula of the space compiles. Every part of a formula must be able to calculate, also if its value is not used. One rare exception is a function of a user whose arrays only become too large for a mixture of integers and other numbers.

- **Ordinary spaces** contain only single numbers and functions that accept all of them. `HasPlacementRestrictions` is `false` and operators keep their fast path. An own symbol that stores data at its node makes a space restricted, because its types can depend on the data. The same holds for `Element` and `Segment`.
- **Data that fit.** `Symbol<T>` has `TryCreateValue` and `TryPerturbValue`. They receive the types of the children and the type that the place needs. The built-in element and segment choose their positions with these two methods, and calculate with `EmitElement` and `EmitSegment` of `IExpressionEmitter`. A symbol outside the library can do the same.
- **Limits.** Arrays can have very many types. Random choices look at 256 types, up to 64 lengths for each dimension and 4,096 combinations for each function. A function with more combinations keeps every type of result that was found, and a mixture of the rest. The limits do not decide what is valid. `Contains` accepts formulas with other types too. It estimates instructions and memory upwards, so it can reject a formula that would just fit.
- **Impossible spaces** are reported before the run, but only if the library knows all types. Otherwise the creator reports during the run that it found no formula. That is the case with symbols that store data, and with thousands of combinations of array types.

- **Categories.** A category is a type like the others, so a space with a category column is a restricted one. A parameter by category is a function of the column and stays one node, however many categories there are. It accepts every column whose categories it knows. Mutation changes all of its numbers together.
- **Shared numbers.** With `sharesParameters`, all places with the same function in a formula have the same numbers. This works for every function, with and without categories. The numbers then belong to the formula, as with a named parameter.

## First restricted example

```csharp
var model = new Nonterminal("model");
var input = new Nonterminal("input");
var grammar = new ExpressionGrammar(model, [
    model.Produces(model + model),
    model.Produces(Log(input)),
    model.Produces(input, weight: 3),
    ..input.ProducesAny(Variable("x"), Variable("y"))
]);
```

The last line spreads two alternatives into the production list. The language permits `log(x) + y` and rejects `log(x + y)`. A grammar constrains actual structure. It cannot grant an operation missing from the symbol catalogue.

- Scope ordinal nonterminal names to a grammar. A nonterminal may occur in an authored pattern. Ordinary expression construction must reject unresolved categories.
- Keep authored productions and weights. Normalize nested patterns to private categories. Compute alias closure and **all** matching categories bottom-up. Expose only public matches. Match fixed values and declarations independently of adjustable values. Keep derivations outside candidate nodes.
- Diagnose undefined references, unproductive starts and unsupported alias cycles. Productive recursion must consume real nodes. Check declaration compatibility and budgets when binding.
- Preserve correlations. If the alternatives are `pair(A,B)` and `pair(C,D)`, choosing A rules out D. Independently unioning the permitted children would admit invalid candidates.
- A place has a type and a category. One table holds complete rows with the result and all children for both together. It keeps 256 types for each category and 4,096 combinations for each step. In the builder, nothing beyond these limits fits. `Contains` and `Allows` still accept the finished formula.
- The constructor of the grammar reports all its mistakes together. The space reports symbols that do not fit. `space.FindProblems()` also lists mistakes in rules and limits that no formula can meet. Creators report the same before a run, also those from outside the library.

## Single rules

```csharp
var ruled = space with
{
    Rules =
    [
        Symbols.Logarithm.OnlyOver("pressure", "speed"),
        Symbols.Power.OnlyOver(ExpressionRule.AnyConstant, argument: 1),
        Symbols.Exponential.NoNesting(),
        ExpressionRule.AnyOf(Symbols.Sine, Symbols.Cosine).AtMost(2),
        ExpressionRule.RequireVariable("pressure")
    ]
};
```

- All rules must hold, together with a grammar if there is one. `GetRuleViolations(tree)` names the broken rules and the places.
- A rule speaks about the formula as written. An occurrence counts at each of its places. A rule for a group counts the group together. Variables are selected by their names, whatever group they come from, because the space also recognizes them by name.
- An own rule derives from `ExpressionRule` and overrides `IsSatisfiedBy`. Three more methods are optional. `RejectsPartial` stops a formula early that can no longer follow the rule. `FindViolations` names the places. `FindMistake` reports a rule that makes no sense in a space, such as one with a misspelled column. The built-in rules use the same four methods.
- While a formula grows, rules are a safe estimate. What they reject is impossible, but a creator can still reach a dead end and then tries again.

## Three different lifetimes

| Handle                           | Lives for                                | Answers                            |
| -------------------------------- | ---------------------------------------- | ---------------------------------- |
| `ExpressionPoint`                | One complete tree version                | Which occurrence is this?          |
| `ExpressionPlacement`            | One immutable destination context        | Which replacements are legal here? |
| `ExpressionTreeBuilder.Position` | While attached to a construction attempt | What is assigned or possible next? |

1. Start with `GetRootPlacement()` or derive placement from a destination. Exclude the outgoing occurrence by path. Retain context from ancestors, siblings, other bodies and parameter scopes.
2. Combine top-down requirements with bottom-up matches. Reserve minimum completion costs for pending branches at the remaining depth. Keep dtype, shape, structural choices, grammar alternatives and dimensions correlated.
3. Explicit expansion supplies a symbol and any required typed data. Draw no randomness. Keep every compatible alternative. Random expansion chooses one viable authored alternative by relative weight and adds one actual node. It first decides for the ancestors that are still open, from the top. If several categories fit, each has the same chance. Do not multiply weights by the number of internal derivations.
4. Expose live read-only pending positions, allowed symbols, names, projected minimum length and traversal. Allowed symbols respect types, grammar, length and depth within the limits above, and leave out what a rule rejects at once. A later step can still fail, because nobody knows before which data a symbol draws and how much the whole formula has to calculate. Reading a value cannot sample it. Restrict a draw to eligible choices before applying preferences. A preference can narrow a legal set, never enlarge it.
5. Reject partial choices only on demonstrated impossibility. Failure leaves state unchanged. Undo reverses a whole successful expansion or insertion, including changed sibling constraints. Refresh position queries after each edit. The creator owns bounded backtracking. With `tryContinue`, a random expansion tries one alternative after another until the caller can go on, and takes each failed one back itself.
6. Reconcile scoped bindings and validate the completed result exactly. Joint edits require a joint check. Partial viability is no guarantee of completion.

### Editing in context

```csharp
var placement = problem.SearchSpace.GetPlacement(destination);
if (placement.TryReplace(donor, out var child)) {
    // The complete replacement is legal in the recipient.
    return child;
}
return parent;
```

In the example grammar the placement inside `Log` can accept a variable but cannot accept a sum. The same donor may be legal at the root. When a node keeps its children, its allowed replacements depend on the actual children. This is a different query from filling an empty builder position.

## Operators

Grow and Full create subtrees and can serve the ordinary creator role. Full requires equal leaf depth and ramps over feasible depths. Target length is a preference within hard budgets. Ramped half-and-half schedules creation across a population. Custom creators use the builder without knowing grammar internals.

Crossover chooses a destination first, then an eligible donor occurrence. It returns the unchanged first parent if nothing fits. Node replacement checks the retained children. `ShrinkSubtreeMutator` leaves a terminal, `ChildPromotionMutator` one of the children. `SubtreeInsertionMutator` puts the selected part exactly once below a new operation. All three try another place if nothing fits at the chosen one, shrink only in restricted spaces. The last two do not belong to the default mutators. `space.TryRepair(tree, out repaired)` changes a formula from elsewhere until it belongs to the space. It is bounded and structural, and the result can mean something else. No operator repairs or retries on its own.

An operator from outside the library can create the same formulas as the built-in ones. `placement.TryReplaceNode` exchanges a node and keeps its children, and insertion uses `tryContinue`. An internal call in an operator is only a faster way to a result that public members reach as well.

`ISubtreeCreator`, `IExpressionPointSelector` and `IExpressionPointPreference` are configurations, so the usual validation checks their settings wherever an operator declares them as a parameter. `SubtreeMutator` has its creator checked without the search space, because a part can be possible where a whole formula is not. `FullTreeCreator` and the ramp report a run in which `GetCandidateFullDepths` has no depth for them. They would certainly fail, also if the space does not know all its types.

### Preferred places

```csharp
new SubtreeCrossover
{
    DestinationSelection = PointSelection.PreferInternalNodes(0.9),
    DonorSelection = PointSelection.Prefer(own).ThenSelectWith(PointSelection.PreferInternalNodes(0.9))
}
```

`SubtreeMutator`, `SubtreeInsertionMutator` and `ChildPromotionMutator` have a `PointSelection`. All take an `IExpressionPointSelector` and choose uniformly by default. An `IExpressionPointPreference` gives each candidate a number, and those with the highest one stay for the next preference. Only allowed places are candidates, so a preference can narrow the choice and never enlarge it. The uniform choice and `PreferInternalNodes` need no list of candidates.

### Ordinary searches

Detect unrestricted placements early and avoid enumerating alternatives, materializing filtered lists or switching operator types in ordinary GP.
