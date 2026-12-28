# Extend HeuristicLib

Start with the smallest change that expresses your idea. Put a new scoring rule in a [problem](/guide/fundamentals/problems). To combine existing steps, [compose operators](/guide/fundamentals/operator-composition).

## How a component fits into a run

If you need new behavior, write a configuration that describes it and an executor that performs it. Built-in and custom components go through the same validation and resolution steps.

[See the two layers](/extend/how-execution-works) and follow resolution from the root algorithm to its children.

## Choose an extension point

| You need                                                       | Read                                                       |
| -------------------------------------------------------------- | ---------------------------------------------------------- |
| The model every component builds on                            | [How execution works](/extend/how-execution-works)         |
| A search step the built-in operators do not provide            | [Write an operator](/extend/writing-operators)             |
| A small change that a search lists, draws or scores            | [Write a move](/extend/writing-moves)                      |
| An operator that coordinates child operators                   | [Write a composition](/extend/writing-compositions)        |
| A step that no existing role describes                         | [Define an operation](/extend/defining-operations)         |
| Validation that knows what your search space or operator keeps | [Declare invariants](/extend/declaring-invariants)         |
| A new state transition or control flow                         | [Write an algorithm](/extend/writing-algorithms)           |
| An algorithm that schedules other algorithms                   | [Write a meta-algorithm](/extend/writing-meta-algorithms)  |
| A runtime policy around selected executors                     | [Write wrappers](/extend/writing-wrappers)                 |
| An analyzer over several observation types or a new clock      | [Observations and clocks](/extend/observations-and-clocks) |

Every component with settings or children [declares them as parameters](/extend/declaring-parameters). To let another application discover and build your component, [expose it in a catalog](/extend/configuration). For generic options and custom setting types, see [advanced configuration authoring](/extend/configuration-advanced).

The [contributor architecture](/contributing/architecture/layering) states the rules the library's own components follow.
