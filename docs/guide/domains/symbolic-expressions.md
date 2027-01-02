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

- `ExpressionNode` represents immutable expression structure and the data of one occurrence, such as a variable name. Nodes can be shared between trees or occur more than once in the same tree.
- `ExpressionPoint` identifies one node occurrence and its path within a particular tree. Use a point when selecting a mutation, crossover, or replacement location.
- `ExpressionTree` holds the root node and the values of [shared parameters](#fixed-and-adjustable-numbers). It applies edits and returns a new tree. Unaffected nodes remain structurally shared with the original tree.

Node reference identity therefore does not identify a unique location. Obtain points from `ExpressionTree.RootPoint` and traverse those points when an operation must target a specific occurrence.

## Fixed and adjustable numbers

A formula written in C# is an `ExpressionDraft`. It says for each number whether a search may change it:

- `Constant(2.0)` is fixed.
- `Parameter(0.0)` is adjustable. Mutation and [numeric fitting](/guide/domains/symbolic-regression#numeric-parameter-fitting) may change it. Every use of the draft has its own value, starting at 0.
- `Parameter("a", 1.0)` is adjustable and shared. All uses of the name in the formula have one value. Write the parameter once and reuse the variable. If you repeat it, every use must state the same type, bounds, start and declaration.

<<< ../../../test/HeuristicLib.Tests.Docs/Domains/SymbolicExpressionDocumentationSpecs.cs#write-draft{csharp}

This expression has three adjustable numbers: the shared `a` and two independent offsets.

```
(((((param(a, 1) * x) + (param(a, 1) * y)) + param(0)) + param(0)) + fixed(2))
```

These parameters belong to an expression. They are unrelated to the [parameters of a configuration](/reference/glossary#parameter), such as the population size of an algorithm.

`GetParameters` lists the adjustable numbers from the root to the leaves, a shared number once. Change them by name or all together. Each edit returns a new expression:

<<< ../../../test/HeuristicLib.Tests.Docs/Domains/SymbolicExpressionDocumentationSpecs.cs#change-parameters{csharp}

A number written without a decimal point is an integer, so `Parameter(2)` differs from `Parameter(2.0)`. Mutation moves an integer by one, and numeric fitting leaves it unchanged. Two integers can give an integer, and truth values take part in a calculation only after a conversion. See the [rules for types](/guide/domains/symbolic-regression#vectors-integers-and-boolean-values).

Give a parameter bounds with `minimum` and `maximum`. Both are inclusive. A start or an edit outside the bounds is an error, and mutation and fitting never leave them.

### Elements and segments

If a variable holds an array in each row, square brackets select a part of it, with the positions of C#:

<<< ../../../test/HeuristicLib.Tests.Docs/Domains/TypedSearchDocumentationSpecs.cs#select-elements{csharp}

`x[3]` is one element and `x[^1]` the last one. `x[1..4]` is a segment with the elements 1, 2 and 3. The first position is 0. For an array with several dimensions, the position counts along the first one, so `image[3]` is a row of a matrix and `image[3][0]` one number.

A position outside the array and a segment without elements are errors when the expression is compiled. NumPy would shorten the segment instead. Numeric fitting never changes a position. During a search, mutation moves a segment or changes one of its ends.

### Compose a function

`Symbols.Define` builds a function from other symbols, and the function stays one node of an expression. The bell curve exp(−x²) takes one line:

<<< ../../../test/HeuristicLib.Tests.Docs/Domains/SymbolicExpressionDocumentationSpecs.cs#define-gaussian{csharp}

`Symbols.Gaussian` is this function and no more than that. Like your own functions, it is used by a search and read from text only if the search space contains it. The [built-in functions](/guide/domains/symbolic-regression#functions) can be read without a search space, also those that the library composes in the same way, such as `Clip`.

A formula can have parameters. Every occurrence of the function has its own values for them:

<<< ../../../test/HeuristicLib.Tests.Docs/Domains/SymbolicExpressionDocumentationSpecs.cs#define-function{csharp}

With `sharesParameters`, all occurrences in an expression have the same values. The parameters then belong to the expression and carry the name of the function:

<<< ../../../test/HeuristicLib.Tests.Docs/Domains/CategoryDocumentationSpecs.cs#shared-function{csharp}

Every parameter of such a function needs a name, and no other function can call it. To share a single value, pass a named parameter as an argument instead.

The formula cannot read variables. Pass them as arguments.

An argument that the formula uses several times is computed several times. Nested calls of such a function multiply, so compiling an expression fails if they need more than 1,048,576 instructions.

### Write a function yourself

Derive from `FunctionSymbol` to write the instructions or to choose the complexity score. `Emit` puts the operands of an operation before the operation, and exactly one value must remain:

<<< ../../../test/HeuristicLib.Tests.Docs/Domains/SymbolicExpressionDocumentationSpecs.cs#custom-function{csharp}

Use it like a composed function, in a formula as well as in a search space:

<<< ../../../test/HeuristicLib.Tests.Docs/Domains/SymbolicExpressionDocumentationSpecs.cs#call-custom-function{csharp}

Fitting needs nothing else, because the library knows the derivative of every instruction that has one. A [search over arrays](/guide/domains/symbolic-regression#search-over-arrays-and-boolean-values) finds the types that the function takes and returns from its instructions. The functions in `Symbols` use the same members. Prefer `Symbols.Define` if a formula is enough.

`EmitSwitch` chooses a value by the [category](/guide/domains/symbolic-regression#categories) of the row. Emit the category first and then the values:

<<< ../../../test/HeuristicLib.Tests.Docs/Domains/CategoryDocumentationSpecs.cs#own-switch{csharp}

<<< ../../../test/HeuristicLib.Tests.Docs/Domains/CategoryDocumentationSpecs.cs#call-own-switch{csharp}

Derive from `Symbol<TNodeValue>` instead if every occurrence stores a value of its own, such as the position of an element. Override `TryCreateValue` and `TryPerturbValue` with the types of the inputs if these types decide which values are possible.

### Use a C# method

`Symbols.Function` turns a C# method into a function if neither a formula nor instructions can express it:

<<< ../../../test/HeuristicLib.Tests.Docs/Domains/ExternalFunctionDocumentationSpecs.cs#function-numbers{csharp}

Inputs and results are `double`, `int` or `bool`. The version whose types match exactly is used. Otherwise an `Int32` input becomes a `Float64` if exactly one version then fits. The method works for each element of an array, and shapes expand as in the [built-in functions](/guide/domains/symbolic-regression#vectors-integers-and-boolean-values).

A method can also calculate many rows in one call. This is faster, and it is the only way to calculate with whole arrays:

<<< ../../../test/HeuristicLib.Tests.Docs/Domains/ExternalFunctionDocumentationSpecs.cs#function-arrays{csharp}

<<< ../../../test/HeuristicLib.Tests.Docs/Domains/ExternalFunctionDocumentationSpecs.cs#function-dot{csharp}

`ArrayShapeRule` states the shapes of one row. A name such as `n` stands for any length and must have the same length everywhere in one call, and `[]` is a single number. The inputs must fit the rule and never expand. In the method, an array has one more dimension than in the rule: the first one counts the rows.

The library cannot check what the method does, so it relies on these rules:

- The same input always gives the same result, also if several threads call the method at once.
- Each row is calculated only from this row. The method receives blocks of any number of rows, in any order.
- The method fills the whole result and does not keep a span after it returns.

Many vectorized methods of .NET, such as `TensorPrimitives.Exp`, break the first two rules in the last digits, which can depend on the memory address and on the numbers in the neighboring rows. A search with such a method can end with another formula for the same seed. The built-in functions, such as `Symbols.Exponential`, always give the same digits.

The most common mistake is to forget the first dimension. `Tensor.Dot(x, y)` adds up the products of all rows, so every row gets the same wrong number, which also depends on the size of the block. To find such a mistake, calculate all rows at once and each row alone. Both must agree except for the last digits:

<<< ../../../test/HeuristicLib.Tests.Docs/Domains/ExternalFunctionDocumentationSpecs.cs#function-check{csharp}

An exception of the method leaves `Evaluate` unchanged and ends a search. Return `NaN` if a formula should only score badly.

[Fitting](/guide/domains/symbolic-regression#numeric-parameter-fitting) needs a derivative if a fitted parameter influences the input of the method. `a * wave(x)` can be fitted without one, and `wave(a * x)` stays unfitted:

<<< ../../../test/HeuristicLib.Tests.Docs/Domains/ExternalFunctionDocumentationSpecs.cs#function-derivative{csharp}

`backward` calculates many elements at once. It receives the inputs, the result and `upstream`, the derivative of the output by each element of the result. It fills one more span for each `double` input with `upstream` times the derivative of the method by this input. The library adds up the contributions if an input is used more than once.

## Editing

Use the tree or a tree-bound point for public edits:

<<< ../../../test/HeuristicLib.Tests.Docs/Domains/SymbolicExpressionDocumentationSpecs.cs#edit-expression{csharp}

`ExpressionTree.Replace` accepts another tree or a point of one. A replacement brings the values of its shared parameters. If a part that stays uses the same name, the value of the edited tree wins. Two different declarations of one name are an error. `ExpressionPoint.ToExpression` extracts an occurrence with the values it uses. `ReplaceMany` applies non-overlapping edits in one operation and rebuilds every affected ancestor at most once. `WithVariable` and `WithConstant` provide domain-specific tree edits.

Use points from the tree you are editing. `Replace` checks that a point belongs to the tree, replaces exactly the occurrence it identifies, and reuses every unaffected node.

## Parsing infix expressions

`InfixExpressionParser` reads arithmetic operators, variables, numbers and every [built-in function](/guide/domains/symbolic-regression#functions) by its name, as in `where(less(x, 0), floorDivide(x, 2), x)`. [Elements and segments](#elements-and-segments) are written as in C#, for example `mean(spectrum[10..20])`. Upper and lower case mean the same. A function of your own with such a name needs backticks. A number is a fixed constant by default. Choose the `Evolvable` interpretation to read numbers as adjustable parameters, or mark single numbers with `fixed(value)` and `param(value)`:

<<< ../../../test/HeuristicLib.Tests.Docs/Domains/SymbolicExpressionDocumentationSpecs.cs#numeric-literals{csharp}

Write `param(name, value)` for a shared parameter and repeat it at every use. A constant with a display name is `fixed(name, value)`. An integer is `int(value)` inside either marker. The values inside a composed function follow its arguments, as in `peak(x, param(mean, 0), param(width, 1))`.

Operators bind as in Python. A power binds tighter than the sign before it, so `-x^2` is `-(x^2)`. The exponent takes a sign of its own and groups to the right, so `2^-x^2` is `2^(-(x^2))`.

Use `TryParse` for expected user-input failures. `Parse` throws `FormatException`. Syntax failures include a one-based line and column without exposing the underlying parser library.

<<< ../../../test/HeuristicLib.Tests.Docs/Domains/SymbolicExpressionDocumentationSpecs.cs#try-parse{csharp}

Supplying an `ExpressionTreeSearchSpace` binds parsed nodes to its symbols and rejects unavailable variables, operations, ambiguous matches, and expressions that do not belong to it because of their length, depth, types or [structure](/guide/domains/symbolic-regression#restrict-the-structure):

<<< ../../../test/HeuristicLib.Tests.Docs/Domains/SymbolicExpressionDocumentationSpecs.cs#parse-in-search-space{csharp}

### Identifier escaping

Unquoted identifiers start with an ASCII letter or underscore and continue with ASCII letters, digits, or underscores. Enclose other variable and function names in backticks. A function name in backticks always means a function of your own, so `` `sin`(x0) `` differs from the built-in `sin(x0)`. Escape a literal backtick by doubling it:

````text
`sensor value`
`moving average`(x0)
`sensor ``A```
````

The infix formatter applies this escaping automatically. Backticks are specific to HeuristicLib's generic infix notation. C#, Python, and LaTeX formatters follow their target language instead.

## Formatting and round trips

`ToInfixString()` writes every number as an ordinary literal, so the text no longer tells which numbers are fixed, adjustable or shared. Choose a constant notation when that distinction must survive a round trip:

<<< ../../../test/HeuristicLib.Tests.Docs/Domains/SymbolicExpressionDocumentationSpecs.cs#round-trip{csharp}

The bounds of a parameter are not part of the text. Parse with the search space to restore them. If the space declares several unnamed parameters of the same number type, the text is rejected as ambiguous.

Two less verbose pairings restore the same expression if all its numbers are floating-point numbers and the unmarked ones have no name:

- `MarkParameters` with the parser's default `Fixed` interpretation. It loses the display names of constants.
- `MarkFixedConstants` with the parser's `Evolvable` interpretation. It loses the names of parameters, so shared ones become independent.

The predefined formatter instances are available through `ExpressionFormatters`. Extension methods cover the common exports:

<<< ../../../test/HeuristicLib.Tests.Docs/Domains/SymbolicExpressionDocumentationSpecs.cs#format-expression{csharp}

For `x0 + 2 * sin(x1)` this prints:

```
infix   (x0 + (2 * sin(x1)))
csharp  (x0 + (2.0 * Math.Sin(x1)))
python  (x0 + (2.0 * math.sin(x1)))
latex   (\mathrm{x0} + (2 \cdot \sin\left(\mathrm{x1}\right)))
```

Each formatter targets its own language rather than translating the infix text, so `sin` becomes `Math.Sin` for C# and `math.sin` for Python. The last element `x[^1]` becomes `x[-1]` in Python. C# and Python read a category as text and throw if the formula has no value for it. They know no schema, so a `Switch` with `otherwise` also accepts a category that the training data does not have. The output is fully parenthesized instead of relying on precedence rules, which keeps it correct when pasted into another language.

C#, Python, and LaTeX output describes the final mathematical expression and does not preserve whether a number was adjustable. Those formats are exports, not inputs to `InfixExpressionParser`. Implement `IExpressionFormatter` or derive from `ExpressionFormatter` for another target syntax.

Next, [train a symbolic regression model](/guide/domains/symbolic-regression) using a search space that bounds the trees you just explored.
