# Structure templates and multiple results

[Overview](README.md) · [Search](search.md) · [Fitting](regression.md)

## One stored body per learned function

A structure template fixes the surrounding mathematics. An `EvolvableExpression` declares a function the search must discover. Its name, ordered formal inputs and result type identify the declaration within this formula. Search limits and production weights are separate. Increasing a length budget must not invalidate an existing lookup or a still-legal seed.

```csharp
var f = new EvolvableExpression("f", ["u"]);
var g = new EvolvableExpression("g", ["u"]);
var formula = f.Call(Variable("before")) - f.Call(Variable("after"))
            + g.Call(Variable("p"));

var fSpace = new ExpressionTreeSearchSpace(
    inputs: f.Inputs, maximumLength: 7, maximumDepth: 4, grammar: polynomial);
var gSpace = new ExpressionTreeSearchSpace(
    inputs: g.Inputs, maximumLength: 5, maximumDepth: 4);
var space = ExpressionTreeSearchSpace.ForTemplate(
    formula, [(f, fSpace), (g, gSpace)], maximumLength: 9);

var seed = space.BuildTemplate([(f, fTree), (g, gTree)]);
```

Here `polynomial` names formal input `u`. The outer columns are `before`, `after` and `p`. Binding substitutes arguments simultaneously in declaration order. Both calls to `f` read the same learned formula and numerical bindings. The two functions remain independent even if they reuse one immutable search space.

| Stored lengths | Joint length | Admission assuming all other checks pass |
| -------------- | ------------ | ---------------------------------------- |
| f = 7, g = 1   | 9            | Legal                                    |
| f = 1, g = 7   | 9            | Exceeds g's local limit                  |
| f = 5, g = 4   | 10           | Exceeds the joint limit by one           |
| f = 5, g = 5   | 11           | Exceeds the joint limit                  |

## Bind, initialize and edit

- Accept an ordinary expression draft directly in `ForTemplate`. Require exactly one compatible local space per declaration. Check name, arity, argument and result contracts. Reject missing, duplicate, extra and conflicting assignments. Bind body inputs by name and exact type. Use the same defaults as ordinary declarations. Make constant functions possible through an empty formal schema.
- Discover functions in deterministic first-use order across outputs. Keep the template root internal. Store one ordinary tree per distinct function under it. A joint ceiling defaults to one plus the sum of local lengths and one plus the greatest local depth. A stricter explicit ceiling intersects with these limits. Fixed scaffold and expanded instruction cost are accounted separately.
- A local grammar controls that body alone. Validate fixed calls against the outer schema, including reductions on vector inputs. Apply joint rules across stored bodies. Keep behavioral checks in the coordinates where they are declared.
- `BuildTemplate` retains supplied values. `TryCreateTemplate` completes partial starts with an explicit creator and randomness. Seed complete candidates with ordinary population mechanisms. Preserve inactive bodies genetically while skipping unnecessary prediction and fitting work.
- Select a distinct function uniformly by default, then a point within it. Cross corresponding declarations and retain other material from parent one. Always check the assembled result.

## Inspect a candidate

The fixed template root counts once. The stored length is one plus the sum of distinct body lengths. Stored depth is one plus the greatest body depth. Repeated calls and the fixed surrounding formula do not add stored children.

Inspect the full tree through `RootPoint`. Traversal follows the stored structure, with the fixed root first and one body per declaration in first-use order. The root is internal to template construction. It cannot be selected as an editable point or donated as a library fragment. To work with one ordinary expression, use `candidate.GetExpression(f)` and traverse its own points. The resulting tree uses formal input u even when f is called with several different arguments.

Use `Target = f` to mutate f while preserving the joint context. Use `On(component)` only when an operation can run independently on a projection and the result can be checked after reassembly.

## Sharing, evaluation and outputs

Finite calls such as `g.Call(f.Call(x))` and repeated composition are legal. Inline during compilation and check expanded size before allocation. Each invocation gets its actual inputs. Reverse differentiation adds contributions into the same original binding. Recursion and learned functions freely calling other learned definitions are deferred.

An ordinary reused draft creates distinct occurrences. `Named(name)` identifies an intermediate for inspection. `Shared(name)` explicitly binds one definition, including its local parameters, across uses. Sharing has mathematical meaning even if evaluation still inlines the definition.

A vector result is one value per observation. Several named results form a system of equations. Only a template root can declare multiple results. Use ordered `TemplateOutput` declarations with unique names. Select the output by its declared name for any operation expecting a single result. Never fall back to the first result. On a fitted multi-target model use `ForTarget(name)`. Output selection preserves all shared dependencies.

Bind one candidate across all outputs, check an edit in every affected context and keep a single canonical parameter order. `CompileOutputs` prepares joint evaluation. Return a frame for named batches and pack positional results by observation in declaration order. Keep the ordinary single-output compilation and evaluation path independent.

For fixed-count multi-gene GP, use several learned bodies in a weighted sum and fit the linear coefficients jointly. Compare ordinary algorithms on that space. No new encoding, problem family or dedicated genetic operators are needed.
