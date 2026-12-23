# Symbolic expressions

Symbolic expressions are useful when the candidate itself is an interpretable formula. HeuristicLib represents each formula as an immutable tree, supports safe structural edits and can format it for several target languages.

Use these APIs to build, edit and format expression candidates. Read [Symbolic regression](/guide/domains/symbolic-regression) to train expressions from data.

## Create an expression

`ExpressionTree` owns the root node. An edit returns a new tree, so you can keep both the parent and the offspring.

The quickest way to obtain one by hand is the infix parser. During a search, a creator such as `RampedHalfAndHalfTreeCreator` produces them instead.

<<< ../../../test/HeuristicLib.Tests.Docs/Domains/SymbolicExpressionDocumentationSpecs.cs#parse-expression{csharp}

```
length 6   depth 4
```

Length counts nodes and depth counts levels, and both are what an `ExpressionTreeSearchSpace` bounds during a search.

<script setup>
import ExpressionEdit from "../../.vitepress/theme/figures/ExpressionEdit.vue";
</script>

<ExpressionEdit>

The tree has six nodes on four levels. Replace the left child and only that occurrence and its parent change. The multiplication branch is shared with the original tree.

</ExpressionEdit>

## Structure and identity

- `ExpressionNode` represents immutable expression structure and payload. Nodes can be shared between trees or occur more than once in the same tree.
- `ExpressionPoint` identifies one node occurrence and its path within a particular tree. Use a point when selecting a mutation, crossover, or replacement location.
- `ExpressionTree` applies edits and returns a new tree. Unaffected nodes remain structurally shared with the original tree.

Node reference identity therefore does not identify a unique location. Obtain points from `ExpressionTree.RootPoint` and traverse those points when an operation must target a specific occurrence.

## Editing

Use the tree or a tree-bound point for public edits:

<<< ../../../test/HeuristicLib.Tests.Docs/Domains/SymbolicExpressionDocumentationSpecs.cs#edit-expression{csharp}

`ExpressionTree.Replace` accepts either a replacement node or a replacement tree. `ReplaceMany` applies non-overlapping edits in one operation and rebuilds every affected ancestor at most once. `WithVariable` and `WithConstant` provide domain-specific tree edits.

Use points from the tree you are editing. `Replace` checks that a point belongs to the tree, replaces exactly the occurrence it identifies, and reuses every unaffected node.

## Parsing infix expressions

`InfixExpressionParser` reads arithmetic operators, supported functions, variables and numbers. A number is a fixed constant by default. Choose evolvable constants when mutation or [numeric fitting](/guide/domains/symbolic-regression#numeric-parameter-fitting) may change them, or mark single numbers with `fixed(value)` and `param(value)`:

<<< ../../../test/HeuristicLib.Tests.Docs/Domains/SymbolicExpressionDocumentationSpecs.cs#numeric-literals{csharp}

Operators bind as in Python. A power binds tighter than the sign before it, so `-x^2` is `-(x^2)`. The exponent takes a sign of its own and groups to the right, so `2^-x^2` is `2^(-(x^2))`.

Use `TryParse` for expected user-input failures. `Parse` throws `FormatException`. Syntax failures include a one-based line and column without exposing the underlying parser library.

<<< ../../../test/HeuristicLib.Tests.Docs/Domains/SymbolicExpressionDocumentationSpecs.cs#try-parse{csharp}

Supplying an `ExpressionTreeSearchSpace` binds parsed nodes to its symbols and rejects unavailable variables, operations, ambiguous matches, and expressions outside its length or depth limits:

<<< ../../../test/HeuristicLib.Tests.Docs/Domains/SymbolicExpressionDocumentationSpecs.cs#parse-in-search-space{csharp}

### Identifier escaping

Unquoted identifiers start with a letter or underscore and continue with letters, digits, or underscores. Enclose other variable and function names in backticks. Escape a literal backtick by doubling it:

````text
`sensor value`
`moving average`(x0)
`sensor ``A```
````

The infix formatter applies this escaping automatically. Backticks are specific to HeuristicLib's generic infix notation. C#, Python, and LaTeX formatters follow their target language instead.

## Formatting and round trips

`ToInfixString()` writes every number as an ordinary literal, so the text no longer tells fixed from evolvable constants. Choose a constant notation when that distinction must survive a round trip:

<<< ../../../test/HeuristicLib.Tests.Docs/Domains/SymbolicExpressionDocumentationSpecs.cs#round-trip{csharp}

Two less verbose round-trip pairings are available:

- `MarkParameters` with the parser's default `Fixed` interpretation.
- `MarkFixedConstants` with the parser's `Evolvable` interpretation.

The predefined formatter instances are available through `ExpressionFormatters`. Extension methods cover the common exports:

<<< ../../../test/HeuristicLib.Tests.Docs/Domains/SymbolicExpressionDocumentationSpecs.cs#format-expression{csharp}

For `x0 + 2 * sin(x1)` this prints:

```
infix   (x0 + (2 * sin(x1)))
csharp  (x0 + (2.0 * Math.Sin(x1)))
python  (x0 + (2.0 * math.sin(x1)))
latex   (\mathrm{x0} + (2 \cdot \sin\left(\mathrm{x1}\right)))
```

Each formatter targets its own language rather than translating the infix text, so `sin` becomes `Math.Sin` for C# and `math.sin` for Python. The output is fully parenthesized instead of relying on precedence rules, which keeps it correct when pasted into another language.

C#, Python, and LaTeX output describes the final mathematical expression and does not preserve whether a numeric value was evolvable. Those formats are exports, not inputs to `InfixExpressionParser`. Implement `IExpressionFormatter` or derive from `ExpressionFormatter` for another target syntax.

Next, [train a symbolic regression model](/guide/domains/symbolic-regression) using a search space that bounds the trees you just explored.
