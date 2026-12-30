# Writing documentation

This site is built with VitePress from the `docs` folder. Run `npm run docs:dev` to see a change while you write.

## Choose the section

| Section      | Readers                                | Holds                                |
| ------------ | -------------------------------------- | ------------------------------------ |
| Guide        | Users who configure and run algorithms | Concepts and tasks, in reading order |
| Examples     | Users who want a complete program      | One task from start to result        |
| Extend       | Users who write their own components   | Authoring contracts and walkthroughs |
| Reference    | Anyone looking something up            | The glossary and catalogs            |
| Contributing | People who change the library          | Rules, architecture and workflow     |

A page belongs to one section. Link to a page in another section rather than repeating it. Features of the Experimental package get no page. Describe them in the XML remarks of their code.

## Write the text

- Describe how the library works today. Do not write that it "now" works some way, and leave design history to the issues.
- Use the terms of the [glossary](/reference/glossary). Add a term only for a concept HeuristicLib is built on, not for a namespace or for a particular algorithm, representation or problem.
- Keep sentences short. Use no semicolons except between the sources of one citation. Split the sentence instead.
- Start a page with what the reader can do with it, in one or two sentences.
- Cite the literature a page describes, as [developer guidelines](/contributing/developer-guidelines) § 9.10 states.
- Give each guide page a clear next step. [Getting started](/guide/) takes a reader to a first run. [Using HeuristicLib](/guide/using) covers everyday choices from representation to comparison. [Advanced concepts](/guide/advanced) explains how to change or measure an existing search. Point readers to [Extend](/extend/) when they need to implement a component.

## Show code that runs

C# code on a page comes from `test/HeuristicLib.Tests.Docs`. Mark the shown part with a named region and import it:

```md
<<< ../../test/HeuristicLib.Tests.Docs/Extending/AlgorithmAuthoringDocumentationSpecs.cs#iterative-algorithm-type{csharp}
```

The suite compiles and runs that code, and the build fails when a path or region is missing. A fenced code block is not checked, so keep those to short excerpts.

- Keep test attributes and assertions outside the region.
- Give methods a block body, as [developer guidelines](/contributing/developer-guidelines) § 10.3 states.
- Declare parameters with `[Parameter]`. Where the generator does not support a property, put the declarations in a second part of a `partial record` and show them in a collapsed `::: details` block.
- When a page quotes output, the spec asserts the same text.
- Output that differs between processors, such as a tree that genetic programming finds, is shown as an example. The spec asserts its properties instead, such as an error below a bound, and compares computed numbers with a tolerance.

Python code comes from the scripts in `python-samples/Documentation`. Mark a region with `# region name` and `# endregion`. The tests in `python-samples/tests` run each script from the repository root, where the pages tell readers to run it. They check only that it runs, so do not quote exact Python output on a page.

### Offer a runnable file

Wrap the code blocks that form one complete source file in `<ExampleFile name="Program.cs">` and `</ExampleFile>`. Leave a blank line between the tags and the Markdown. The download joins the C# blocks in reading order. A name ending in `.py` selects Python blocks. Explanations and console output stay on the page.

When several programs share a setup, wrap those blocks in a `div` with a unique ID. Pass that ID as `setup-id` on each `ExampleFile` and give the download a descriptive `title`. The [cookbook](/examples/cookbook) uses this pattern so each recipe runs on its own.

Use one wrapper per file, as in [Custom problems](/examples/custom-problem). Keep optional variants outside the wrapper. Try the downloaded files in a clean project to catch missing imports, setup hidden in the test fixture or references to a test's cancellation token.

## Add a figure

A chart reads its data from `docs/.vitepress/figure-data`. A documentation spec computes that data and calls `FigureData.Write`, which writes the file on every run. When a change to the library alters a documented run, the file changes in your working tree. Commit it with the change, together with any output or caption the page quotes from that run, so the pull request review sees it.

Each standard line or scatter chart has a settings file in `docs/.vitepress/figures` that imports its data and says how to draw it. The page imports the settings file and passes it to a component, with the caption as content:

```md
<script setup>
import convergence from "../.vitepress/figures/getting-started-convergence";
</script>

<LineChart v-bind="convergence">Caption text.</LineChart>
```

Every chart offers its data as a table, so a reader who cannot see the chart can still read it.

The charts `LineChart`, `ScatterChart`, `TourPanels` and `ExperimentGrid` take a settings file. `ExpressionFit` reads its data file itself, and `CapacityBars` draws the numbers its page quotes. The guide also uses interactive diagrams. `ConfigurationExecutors` switches between illustrative runs. `SubstitutionGraph` and `CycleSharing` follow the change and sharing examples in `ConfigurationDocumentationSpecs`. `ObservationFlow` follows a batch through the best-so-far analyzer, and `AnalyzerPlacement` shows how the mixed analyzer in `ObservabilityDocumentationSpecs` installs two wrappers.

### Match the figure to the question

- To explain an ordered sequence, give `ConceptFlow` a `steps` array of title and description pairs. It stacks the steps on narrow screens.
- To compare runs, show the individual results and label the summary statistic. [Compare algorithms](/examples/compare-algorithms) switches between the outcome distribution and mean work per run.
- To explain a policy, keep the input fixed and let the reader change one choice. [Trace retention](/guide/execution/observability-and-analysis#traces-and-retention) uses the same seven observations for every policy. Mark illustrative numbers as examples so readers can distinguish them from measured output.

Use `HlFigure` for a caption, enlargement and optional table. Give a diagram a text alternative, make its controls keyboard accessible and explain the takeaway in the caption. The home replay and example gallery read the same test-generated data as the walkthroughs. All live in `docs/.vitepress/theme/figures` and draw with the `--hl-fig-*` color tokens of `figures.css`, which have light and dark values.

Check size at the widest article width. Keep labels near 13–15 CSS pixels, with fine 1–1.5 pixel outlines and connectors. For an SVG, cap its width so the view box cannot scale the labels above body text. Use `--hl-fig-label` and `--hl-fig-stroke` for labels and lines at natural scale. In configuration diagrams, use the brand color for settings, `--hl-fig-execution` for live state and `--hl-fig-edit` for changes. Pair each color with a label or shape.

Use `hl-choices` for groups of buttons and expose the selection with `aria-pressed`. At phone width, stack the steps if labels would become too small. Check both color themes. Select a step with the keyboard, open **Enlarge**, zoom in and press Escape. The same step should still be selected.

## Keep the catalogs complete

The [operator](/reference/operators), [algorithm](/reference/algorithms) and [problem](/reference/problems) catalogs list every public type of the core package. `ReferenceCatalogDocumentationSpecs` fails when a type is missing or a row of the operator or problem catalog names a type that does not exist. Add a row when you add an operator, an algorithm, a problem or a test function.

## Check the change

```console
dotnet test --project test/HeuristicLib.Tests.Docs/HeuristicLib.Tests.Docs.csproj --configuration Release --no-restore
npm run docs:build
npx --no-install prettier --check docs
```
