import { type DefaultTheme, defineConfigWithTheme } from "vitepress";

// CI passes the release tag, such as v0.2.0-alpha.1; other builds are labeled dev.
const releaseTag = process.env.RELEASE_TAG;
const version = releaseTag || "dev";
const nugetLink = releaseTag
    ? `https://www.nuget.org/packages/HEAL.HeuristicLib/${releaseTag.replace(/^v/, "")}`
    : "https://www.nuget.org/packages/HEAL.HeuristicLib";

export default defineConfigWithTheme<DefaultTheme.Config & { version: string }>({
    title: "HeuristicLib",
    description: "Heuristic and evolutionary algorithms for modern .NET",
    base: "/",
    sitemap: {
        hostname: "https://heuristiclib.github.io/",
    },
    markdown: {
        theme: {
            light: "light-plus",
            dark: "dark-plus",
        },
        lineNumbers: true,
        tableTabIndex: false,
        config(md) {
            // Keep each value next to its column name when a wide table stacks on a phone.
            md.core.ruler.after("inline", "responsive-tables", (state) => {
                const lookup = state.src.includes("<PageLookup ");
                const anchors = new Map<string, number>();
                const label = (index: number) =>
                    state.tokens[index].children?.map((child) => child.content).join("") ?? "";
                let group = "";
                let headers: string[] = [];
                let column = 0;
                for (const [i, token] of state.tokens.entries()) {
                    if (lookup && token.type === "heading_open") group = label(i + 1);
                    if (token.type === "table_open") headers = [];
                    if (token.type === "tr_open") column = 0;
                    if (token.type === "th_open") {
                        headers.push(label(i + 1));
                        token.attrSet("scope", "col");
                    }
                    if (token.type !== "td_open") continue;
                    // Search results can link directly to a row, even when several algorithms share a setting.
                    if (lookup && column === 0) {
                        const slug = ("entry-" + group + "-" + label(i + 1))
                            .toLowerCase()
                            .replace(/[^a-z0-9]+/g, "-")
                            .replace(/-$/, "");
                        const count = (anchors.get(slug) ?? 0) + 1;
                        anchors.set(slug, count);
                        state.tokens[i - 1].attrSet("id", count === 1 ? slug : slug + "-" + count);
                    }
                    if (headers.length >= 3) token.attrSet("data-column", headers[column]);
                    column++;
                }
            });
            md.renderer.rules.table_open = (tokens, index, options, _env, renderer) =>
                '<div class="doc-table-scroll" tabindex="0">' + renderer.renderToken(tokens, index, options);
            md.renderer.rules.table_close = (tokens, index, options, _env, renderer) =>
                renderer.renderToken(tokens, index, options) + "</div>\n";
        },
    },
    themeConfig: {
        version,
        nav: [
            { text: "Guide", link: "/guide/", activeMatch: "^/guide/" },
            { text: "Examples", link: "/examples/", activeMatch: "^/examples/" },
            { text: "Extend", link: "/extend/", activeMatch: "^/extend/" },
            { text: "Reference", link: "/reference/", activeMatch: "^/reference/" },
            { text: "Contributing", link: "/contributing/", activeMatch: "^/contributing/" },
            { text: "NuGet", link: nugetLink },
        ],
        sidebar: {
            "/guide/": [
                {
                    text: "Getting started",
                    items: [
                        { text: "How HeuristicLib works", link: "/guide/" },
                        { text: "Build your first optimizer", link: "/guide/getting-started" },
                    ],
                },
                {
                    text: "Using HeuristicLib",
                    items: [
                        { text: "From problem to comparison", link: "/guide/using" },
                        { text: "Problems", link: "/guide/fundamentals/problems" },
                        { text: "Search spaces", link: "/guide/fundamentals/search-spaces" },
                        { text: "Objectives and candidates", link: "/guide/fundamentals/objectives" },
                        { text: "Operators", link: "/guide/fundamentals/operators" },
                        { text: "Operator playground", link: "/guide/operator-playground" },
                        { text: "Algorithms", link: "/guide/fundamentals/algorithms" },
                        { text: "Run, stream or pause", link: "/guide/execution/running-algorithms" },
                        { text: "Search states", link: "/guide/execution/search-states" },
                        { text: "Randomness", link: "/guide/execution/randomness" },
                        { text: "Compare runs", link: "/guide/execution/experiments" },
                    ],
                },
                {
                    text: "Advanced concepts",
                    items: [
                        { text: "Change and inspect a search", link: "/guide/advanced" },
                        { text: "Architecture tour", link: "/guide/architecture-tour" },
                        { text: "Configurations and substitution", link: "/guide/fundamentals/configurations" },
                        { text: "Operator composition", link: "/guide/fundamentals/operator-composition" },
                        { text: "Validation and invariants", link: "/guide/fundamentals/invariants-and-validation" },
                        { text: "Analyzers and observations", link: "/guide/execution/observability-and-analysis" },
                    ],
                },
                {
                    text: "Configuration discovery and persistence",
                    items: [
                        { text: "Overview", link: "/guide/configuration/" },
                        { text: "Configuration catalogs", link: "/guide/configuration/catalogs" },
                        { text: "Inspecting configurations", link: "/guide/configuration/descriptions" },
                        { text: "Finding compatible components", link: "/guide/configuration/compatibility" },
                        { text: "Configuration documents", link: "/guide/configuration/documents" },
                        { text: "Constructing configurations", link: "/guide/configuration/construction" },
                        { text: "Saving and loading configurations", link: "/guide/configuration/persistence" },
                        { text: "Loading experiment grids", link: "/guide/configuration/grids" },
                    ],
                },
                {
                    text: "Extending HeuristicLib",
                    items: [{ text: "Choose an extension point", link: "/extend/" }],
                },
                {
                    text: "Algorithm walkthroughs",
                    collapsed: true,
                    items: [
                        { text: "Hill climber", link: "/guide/algorithms/hill-climber" },
                        { text: "Genetic algorithm", link: "/guide/algorithms/genetic-algorithm" },
                        { text: "Offspring selection", link: "/guide/algorithms/offspring-selection" },
                        { text: "Evolution strategy", link: "/guide/algorithms/evolution-strategy" },
                        { text: "CMA-ES", link: "/guide/algorithms/cma-es" },
                        { text: "Particle swarm", link: "/guide/algorithms/particle-swarm" },
                        { text: "NSGA-II", link: "/guide/algorithms/nsga-ii" },
                        { text: "G-SEMO", link: "/guide/algorithms/g-semo" },
                    ],
                },
                {
                    text: "Domains",
                    items: [
                        { text: "Data and machine learning", link: "/guide/domains/data-and-machine-learning" },
                        { text: "Symbolic expressions", link: "/guide/domains/symbolic-expressions" },
                        { text: "Symbolic regression", link: "/guide/domains/symbolic-regression" },
                    ],
                },
                {
                    text: "Interop",
                    items: [
                        { text: "Integrating external applications", link: "/guide/interop/configuration" },
                        { text: "External evaluation", link: "/guide/interop/external-evaluation" },
                        { text: "Python", link: "/guide/interop/python" },
                    ],
                },
            ],
            "/examples/": [
                {
                    text: "Start",
                    items: [
                        { text: "Overview", link: "/examples/" },
                        { text: "Search cookbook", link: "/examples/cookbook" },
                    ],
                },
                {
                    text: "Solve a problem",
                    items: [
                        { text: "Compare algorithms", link: "/examples/compare-algorithms" },
                        { text: "Traveling salesperson", link: "/examples/traveling-salesperson" },
                        { text: "Offspring selection", link: "/examples/offspring-selection" },
                        { text: "Age layers", link: "/examples/age-layers" },
                        { text: "Islands", link: "/examples/islands" },
                        { text: "Symbolic regression", link: "/examples/symbolic-regression" },
                        { text: "Custom problems", link: "/examples/custom-problem" },
                        { text: "Multiobjective optimization", link: "/examples/multi-objective" },
                    ],
                },
                {
                    text: "Experimental",
                    items: [
                        { text: "Evolve step sizes", link: "/examples/self-adaptation" },
                        { text: "Tune settings", link: "/examples/tune-settings" },
                    ],
                },
                {
                    text: "Configuration",
                    items: [{ text: "Build and save a search", link: "/examples/configuration" }],
                },
                {
                    text: "Connect from Python",
                    items: [
                        {
                            text: "Symbolic regression from Python",
                            link: "/examples/python-symbolic-regression",
                        },
                    ],
                },
            ],
            "/extend/": [
                {
                    text: "Start",
                    items: [{ text: "Overview", link: "/extend/" }],
                },
                {
                    text: "Foundations",
                    items: [
                        { text: "How execution works", link: "/extend/how-execution-works" },
                        { text: "Declare parameters", link: "/extend/declaring-parameters" },
                    ],
                },
                {
                    text: "Configuration authoring",
                    items: [
                        { text: "Authoring discoverable configurations", link: "/extend/configuration" },
                        { text: "Advanced configuration authoring", link: "/extend/configuration-advanced" },
                    ],
                },
                {
                    text: "Operators",
                    items: [
                        { text: "Write an operator", link: "/extend/writing-operators" },
                        { text: "Write a composition", link: "/extend/writing-compositions" },
                        { text: "Define an operation", link: "/extend/defining-operations" },
                        { text: "Declare invariants", link: "/extend/declaring-invariants" },
                    ],
                },
                {
                    text: "Algorithms",
                    items: [
                        { text: "Write an algorithm", link: "/extend/writing-algorithms" },
                        { text: "Write a meta-algorithm", link: "/extend/writing-meta-algorithms" },
                    ],
                },
                {
                    text: "Wrappers and analysis",
                    items: [
                        { text: "Write wrappers", link: "/extend/writing-wrappers" },
                        { text: "Observations and clocks", link: "/extend/observations-and-clocks" },
                    ],
                },
            ],
            "/reference/": [
                {
                    text: "Start",
                    items: [{ text: "Overview", link: "/reference/" }],
                },
                {
                    text: "Terms",
                    items: [
                        { text: "Glossary", link: "/reference/glossary" },
                        { text: "Candidate model", link: "/reference/candidate-model" },
                    ],
                },
                {
                    text: "Formats",
                    items: [{ text: "Configuration document format", link: "/reference/configuration-format" }],
                },
                {
                    text: "Catalogs",
                    items: [
                        { text: "Algorithms and defaults", link: "/reference/algorithms" },
                        { text: "Operators by representation", link: "/reference/operators" },
                        { text: "Problems and test functions", link: "/reference/problems" },
                        { text: "Analyzers and traces", link: "/reference/analyzers" },
                    ],
                },
            ],
            "/contributing/": [
                {
                    text: "Start",
                    items: [
                        { text: "Start contributing", link: "/contributing/" },
                        { text: "Writing documentation", link: "/contributing/writing-documentation" },
                        { text: "Compare performance", link: "/contributing/performance-comparison" },
                    ],
                },
                {
                    text: "Principles",
                    items: [
                        { text: "Design goals", link: "/contributing/design-goals" },
                        { text: "Requirements", link: "/contributing/requirements" },
                        { text: "Developer guidelines", link: "/contributing/developer-guidelines" },
                    ],
                },
                {
                    text: "Architecture",
                    items: [
                        { text: "Architecture overview", link: "/contributing/architecture/" },
                        { text: "Layering", link: "/contributing/architecture/layering" },
                        { text: "Execution nodes", link: "/contributing/architecture/execution-nodes" },
                        { text: "Execution resolution", link: "/contributing/architecture/execution-resolution" },
                        { text: "Operator implementation", link: "/contributing/architecture/operator-implementation" },
                        { text: "Analyzers", link: "/contributing/architecture/analyzers" },
                    ],
                },
            ],
        },
        search: {
            provider: "local",
        },
        outline: [2, 3],
        socialLinks: [{ icon: "github", link: "https://github.com/heal-research/HeuristicLib" }],
        footer: {
            message: "Released under the MIT License.",
            copyright: "Heuristic and Evolutionary Algorithms Laboratory",
        },
    },
});
