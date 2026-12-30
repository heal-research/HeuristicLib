# Expressions, symbols and binding

[Overview](README.md) · [Data and execution](execution.md) · [Template calls](templates.md)

## Representation

An `ExpressionDraft` is authoring syntax. Resolve it against declarations and an input schema before execution. `ExpressionTree` is an immutable candidate. Cache length, depth and structural hash. Replace only the edited path and affected parameter values. Reuse unchanged subtrees without changing either parent. A macro can remain one genetic node and expand into multiple instructions.

`ExpressionPoint` identifies one occurrence in a particular tree version. Even if siblings reference the same node, the two positions differ. Reacquire points after edits. Extract via a point when a subtree needs surrounding bindings. Reject overlapping simultaneous replacements. A compiler cache, inferred grammar category or training score cannot affect tree equality.

| Concept                                           | Responsibility                                                                                    |
| ------------------------------------------------- | ------------------------------------------------------------------------------------------------- |
| `Symbol`                                          | Immutable declaration, arity, creation, initialization, perturbation policy and semantic identity |
| `Symbol<TNodeValue>`                              | Adds typed data stored at an occurrence. `TNodeValue` implements `IEquatable<TNodeValue>`         |
| `ExpressionNode` and `ExpressionNode<TNodeValue>` | Immutable occurrence, ordered children and optional typed payload                                 |
| `FunctionSymbol`                                  | Child-only operations, including built-ins and compositions                                       |
| `ExternalFunctionSymbol`                          | User-supplied numerical overloads                                                                 |
| `ExpressionPoint`                                 | Context-dependent inspection, extraction and editing                                              |

Remove `OperationSymbol`. Use `Arity` for branch tests and placement for legality. Arity and stored data are independent. A peak function may have one child and a mean and width of its own. A variable may store a string and return a vector. Choose specialized storage internally. Symbols create nodes for explicit and random inputs.

## Fixed and adjustable quantities

```csharp
var x = Variable("x");
var y = Variable("y");
var a = Parameter("a", 1.0);
var offset = Parameter(0.0);
var draft = a * x + a * y + offset + offset + Constant(2.0);
```

This has three adjustable coordinates. Both uses of `a` have one value. Each anonymous offset has its own. The literal is fixed. Ordinary draft reuse is occurrence-based. Initialization and inclusive bounds are separate settings. Allow bounds at creation. Use `WithBounds` to change a declaration. Reject incompatible bounds. Within one draft, every use of a parameter name must state the same type, bounds, start and declaration.

- `Constant(2)` is fixed Int32. `Parameter(2)` is an adjustable integer. Use `2.0` for continuous fitting. Boolean constants are legal.
- A declaration stores policy. A candidate owns the current values. Store anonymous values at their nodes, symbol-local values in their enclosing occurrence and outer shared values at tree scope. Named parameters in a composed symbol are local to each occurrence of its definition. To share across occurrences, pass a shared argument.
- In a crossover, if the part of the recipient that stays uses the shared parameter, its value wins. Otherwise import the donor value. Mutation reuses an existing value or initializes it once. The value disappears with the last use of the parameter. Reject incompatible declarations before committing the edit.
- Fixed values and structural data affect matching. Changing the fitted value of a parameter leaves its declaration and its admissibility intact, subject to bounds. Preserve the difference between independent and shared parameters during formatting, transfer and persistence.

## Authoring and inspection

Use `Symbols.Define` for a composition expressed through other symbols (`FunctionSymbol`). Use `Symbols.Function` for an external calculation supplied by the caller (`ExternalFunctionSymbol`). The library shows two ways to write a function of its own: `Symbols.Sigmoid` emits its instructions from a class in its own file, and `Symbols.Gaussian`, exp(−x²), is one line with `Define`. Both ways are open to functions written outside the library. Such a function derives from `FunctionSymbol` and overrides `Emit`. It can also override its complexity score, which is 1 plus the scores of its inputs by default. Prepare a definition once where possible. Calling a definition again must not register callbacks or mutate a symbol. Use input-first `Call` on the relevant concrete declaration. Keep the typed `ExpressionDraft.Apply<TNodeValue>` entry for custom payloads. Validate arity, types, structural values and declaration resolution. Do not silently choose between ambiguous declarations.

```csharp
var entries = candidate.GetParameters();
ExpressionParameterSelector selected = peak.Parameter("mean").In(f);
var bothBodies = new[] { f.Parameters, g.Parameters };
```

`GetParameters` returns `ValueArray<ExpressionParameter>`. Inspect entries with LINQ. `GetParameter` returns an entry. Preserve the canonical parameter order when copying values, bounds and gradients, including typed vectors and caller buffers. `ExpressionParameterSelector` identifies parameters by declaration and scope. In the example, select only the means of `peak` inside f, or use `bothBodies` to fit all eligible parameters of f and g jointly. Union removes duplicate parameters, including those of nested definitions. Reject contradictory scopes or explicitly empty selections. A valid selector with no matching parameter skips the solve. Omitting selectors includes all eligible parameters, including template-owned values. Structural targeting and numerical selection are independent.

**Migration hazard.** At the base revision, `ExpressionDraft.Constant(double)` creates an evolvable value. Port intended adjustable uses to `Parameter` before changing the meaning of `Constant`. See [migration checks](implementation.md).
