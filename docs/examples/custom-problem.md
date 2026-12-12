# Custom problem for production planning

Decide how many stools, chairs, tables and shelves a workshop should build this week. Maximize profit within the available cutting and assembly hours.

Follow one plan from its [integer vector](#choose-a-candidate-representation) through [constraint handling](#handle-infeasible-candidates) to the [machine loads](#what-it-finds).

Use a [.NET 10 console project](/guide/getting-started#create-the-project) with the core package. Save the three files below in the project directory. Replace the generated `Program.cs` with the file in [Configure and run](#configure-and-run).

## The domain

Four products. Each earns a profit per unit and consumes hours on a cutting machine and an assembly bench. Both machines have a weekly capacity, and no product runs more than 25 units in one batch.

| Product | Profit | Cutting hours | Assembly hours |
| ------- | -----: | ------------: | -------------: |
| stool   |     10 |             1 |              2 |
| chair   |     18 |             2 |              3 |
| table   |     40 |             4 |              5 |
| shelf   |     14 |             2 |              1 |

Cutting has 160 hours available, assembly has 140.

Keep the domain data in its own type. The problem stays readable and the same data can be reused by tests, reports and a second problem formulation later.

<ExampleFile name="ProductionPlan.cs">

<<< ../../test/HeuristicLib.Tests.Docs/Examples/CustomProblem/ProductionPlan.cs#custom-problem-plan{csharp}

</ExampleFile>

## Choose a candidate representation

A plan is one quantity per product, so a candidate is an `IntegerVector` of length four with each position bounded between `0` and the maximum batch size. `IntegerVectorSearchSpace` expresses exactly that, and the existing integer operators work with it without any extra code.

The machine capacities are deliberately **not** part of the search space. A search space describes structural validity, the shape an answer must have. Capacity is a property of this week's schedule and belongs to the problem, which is what lets you reuse the same representation when capacity changes.

## Write the problem

Derive from `SingleSolutionProblem<TSelf, TCandidate, TSearchSpace>` and implement one method. The base class handles batching several candidates for you.

The first type argument is the problem's own type. That is the [curiously recurring pattern](https://en.wikipedia.org/wiki/Curiously_recurring_template_pattern): it lets the base class name the derived type in members that return or accept the problem, so a factory hands back a `ProductMixProblem` rather than something you have to cast. You write the class name twice and get nothing else to think about.

<ExampleFile name="ProductMixProblem.cs">

<<< ../../test/HeuristicLib.Tests.Docs/Examples/CustomProblem/ProductMixProblem.cs#custom-problem-problem-imports{csharp}

<<< ../../test/HeuristicLib.Tests.Docs/Examples/CustomProblem/ProductMixProblem.cs#custom-problem-problem{csharp}

</ExampleFile>

Three things are worth pointing at.

The constructor passes `SingleObjective.Maximize` because more profit is better. Nothing else in the configuration has to know the direction. Selectors and analyzers read it from the problem.

`Evaluate` returns an `ObjectiveVector`, and a single `double` converts to one implicitly. A multiobjective problem returns several values from the same method.

The `random` parameter exists for problems whose evaluation is itself stochastic, such as a simulation. This one ignores it. If you do use it, draw from that generator rather than a static `Random` so that runs stay reproducible.

## Handle infeasible candidates

Crossover and mutation will produce plans that exceed capacity. You have three options, and the choice matters more than most operator settings.

**Penalize** infeasibility in the objective, as above. Every hour over capacity costs 100. No product earns more than 40, and each needs at least one hour of both cutting and assembly, so removing any unit from a plan over capacity raises its score. The penalty does not put every infeasible plan below every feasible one. A plan one hour over capacity still outscores a feasible plan that builds little. That gradient is the point: a plan four hours over capacity scores better than one forty hours over, so selection can walk back toward the feasible region instead of treating every violation as equally dead.

**Repair** the candidate inside a custom operator, so infeasible plans never reach evaluation. This preserves the whole population but biases the search toward whatever the repair rule happens to produce.

**Reject** by returning a constant worst value. Simple, and usually the weakest choice, because it flattens the landscape and the search gets no signal about which direction leads back to feasibility.

Penalizing has one consequence you must handle at the end: a penalized candidate is still in the final population, so filter before reporting.

## Configure and run

::: tip Project layout
Put `ProductionPlan` and `ProductMixProblem` in their own files. If you keep everything in `Program.cs`, move all `using` directives to the top of the file and put the top-level statements below before the two type declarations, because C# does not allow top-level statements after a type.
:::

<ExampleFile name="Program.cs">

<<< ../../test/HeuristicLib.Tests.Docs/Examples/CustomProblem/CustomProblemDocumentationSpecs.cs#custom-problem-program-imports{csharp}

<<< ../../test/HeuristicLib.Tests.Docs/Examples/CustomProblem/CustomProblemDocumentationSpecs.cs#custom-problem-program{csharp}

</ExampleFile>

The reporting step filters to feasible plans and reads the profit from the domain object rather than from `ObjectiveVector`, because the objective value carries the penalty and the profit does not. Selecting on the penalized value while reporting the true value is the pattern to copy.

## What it finds

```
Profit: 1270

  stool    0
  chair    0
  table   23
  shelf   25

  cutting   142 / 160 hours
  assembly  140 / 140 hours
```

<CapacityBars>

The winning plan leaves 18 cutting hours unused. Move a slider to test another plan or select **Data** to see how many hours each product uses. The vertical marks show the capacity limits.

</CapacityBars>

The plan drops stools and chairs entirely. Both consume assembly time that a table or a shelf turns into more profit, and assembly is the binding constraint at 140 of 140 hours while cutting still has 18 hours spare. Identifying the bottleneck is usually more valuable to the person who asked than the profit number itself.

This instance is small enough to check by exhaustive search, and `1270` is the true optimum. Eight of the seeds 0 to 9 reach it. The other two stop at `1258`, a local optimum that builds one table less and one stool and one chair more. Ten runs are still a small sample: over 500 seeds only about four in ten reach `1270`. That ratio is worth knowing before you trust a single run, and it is why the [experiments API](/guide/execution/experiments) exists.

## Adapting this

The shape carries over to most custom problems. Put domain data in its own type, pick the representation that makes invalid answers hardest to express, derive from `SingleSolutionProblem`, and decide deliberately how infeasible candidates are treated.

Two changes are worth trying on this example. Give each product a setup cost that applies only when its quantity is above zero, which makes the objective discontinuous and much harder for a smooth search. Or replace the penalty with a repair operator that scales a plan down until it fits, and compare how the two formulations behave across seeds.

Continue with [Problems](/guide/fundamentals/problems) for the full problem contract, [Writing operators](/extend/writing-operators) to build that repair operator, or [Multiobjective optimization](/examples/multi-objective) to optimize profit and machine load at the same time.
