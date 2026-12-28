# Examples

Choose a task by its output. Each example includes runnable code and shows how to interpret the result.

Already have a working optimizer? The [search cookbook](./cookbook) shows how to record improvements, resume a run and compare settings.

<script setup>
import ExampleGallery from "../.vitepress/theme/ExampleGallery.vue";
</script>

<span id="traveling-salesperson"></span>
<span id="multiobjective-optimization"></span>

<ExampleGallery />

## Build and save a search

[Choose operators from a catalog](/examples/configuration), run a genetic algorithm on the Sphere problem and reopen the saved configuration.

## Compare search strategies {#solve-a-problem}

### Compare algorithms

[Compare a genetic algorithm with a hill climber](/examples/compare-algorithms) on a smooth and a multimodal function, at the same evaluation budget over twenty seeds. The example shows how to judge which algorithm suits a problem.

### Offspring selection

[Keep only offspring that improve on their parents](/examples/offspring-selection) and record how many attempts each generation takes.

### Age layers

[Separate candidates by age](/examples/age-layers) to give newcomers time to improve.

### Islands

[Evolve several populations](/examples/islands) that exchange good candidates, and follow each of them.

## Model a problem

### Fit an expression in C# {#symbolic-regression}

[Learn a linear equation from samples](/examples/symbolic-regression) with genetic programming. Compare the result with the [noisy quadratic fit](/guide/domains/symbolic-regression#running-a-search) shown above.

<span id="go-further"></span>

### Custom problems {#model-your-own-problem}

[Build a problem type from scratch](/examples/custom-problem) for a production planning task with domain data, integer decisions and capacity constraints. Read this one when the built-in problems stop matching your work.

## Experimental package

- [Evolve step sizes](./self-adaptation) for variables with different sensitivities.
- [Tune settings](./tune-settings) by running one search inside another.

## Connect from Python

### Symbolic regression from Python

[Fit an expression from Python](/examples/python-symbolic-regression) through pythonnet. The example configures a run, counts evaluated batches and checks the best expression against five target values.

To define a new problem or write a reusable component, read [Problems](/guide/fundamentals/problems) and [Extend HeuristicLib](/extend/).
