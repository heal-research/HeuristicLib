# AGENTS.md

Contributor contract for coding agents. `CLAUDE.md` imports this file. `AGENTS.md`, the developer guidelines and the glossary take precedence over any skill or tool default.

## Guidance

Read the guidance relevant to the task. The developer guidelines are long, so read only the sections the change touches: § 4 configurations and executors, § 5 immutability and collections, § 6 validation and numerics, § 7 performance and determinism, § 8 public API, § 9 XML documentation and source organization, § 10 code style.

| Task                                                | Guidance                                                                                                                                                |
| --------------------------------------------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------- |
| Implementation and public API conventions           | [Developer guidelines](docs/contributing/developer-guidelines.md)                                                                                       |
| Capability boundaries and architectural tradeoffs   | [Requirements](docs/contributing/requirements.md), [design goals](docs/contributing/design-goals.md) and developer guidelines §§ 1–3                    |
| Naming and domain language                          | [Glossary](docs/reference/glossary.md); prefer canonical terms unless a local context defines a narrower meaning                                        |
| Adding or moving types and dependencies             | [Layering](docs/contributing/architecture/layering.md)                                                                                                  |
| Scoped state, resolution, sharing or wrappers       | [Execution nodes](docs/contributing/architecture/execution-nodes.md) and [execution resolution](docs/contributing/architecture/execution-resolution.md) |
| Authoring or changing operators                     | [Operator implementation](docs/contributing/architecture/operator-implementation.md)                                                                    |
| Analyzers, observations and result ownership        | [Analyzer architecture](docs/contributing/architecture/analyzers.md)                                                                                    |
| Test placement, API usage specs and suite selection | [Test suite guide](test/README.md)                                                                                                                      |
| Writing or reworking tests, choosing test values    | [Writing tests](test/README.md#writing-tests)                                                                                                           |
| Writing or changing documentation pages             | [Writing documentation](docs/contributing/writing-documentation.md)                                                                                     |
| Performance risks, benchmarks and their workloads   | [Compare performance](docs/contributing/performance-comparison.md) and developer guidelines § 7                                                         |

## Work tracking

Planned work, design repairs and their decisions live in GitHub Issues. Take scope from the assigned issue, its parent, dependencies and decisions, not from the branch name, and check related open and closed issues before revisiting a design.

An issue does not by itself approve implementation. Use sub-issues only for deliverables that are reviewed or completed separately. An implementation issue closes when its completion criteria are met on its integration branch; an investigation issue closes once its decision and follow-up issues are recorded.

Every public GitHub change and every push needs explicit approval. Draft issue text in chat first: concise, concrete, ending with a short completion outcome.

## Architecture checkpoint

Discuss architectural changes with the developer and obtain explicit acceptance before implementing them. A change is architectural when it:

- adds, removes or reshapes a public or shared type, interface, base class, generic parameter, role or child slot;
- moves a responsibility, dependency, or state ownership or lifetime across types, layers or packages;
- changes a contract, or how execution, resolution or substitution work;
- introduces a new pattern, wrapper, adapter, registry or execution mechanism.

A developer request that specifies the change is that acceptance, and so is a decision recorded on the issue you are asked to implement. While a decision is open, continue with the parts of the task that do not depend on it.

Routine changes that follow established patterns may proceed. Before editing code, state in one line whether the change is routine or architectural.

Before proposing a design, inspect the relevant code and guidance and try to express the scenario with existing mechanisms (developer guidelines § 2.5). Present it as § 2.1 describes, with unresolved risks, assumptions and a recommendation. Ask only about requirements and tradeoffs, recommend an answer to each question, and challenge weak designs, including the developer's own. Record accepted decisions on the owning issue; they need no repeated approval.

A general implementation or refactoring request does not approve an agent-invented redesign; list unrequested architectural improvements as suggestions in the final reply. Return to the discussion when implementation deviates from the accepted design or starts to need workarounds, flags, casts, parallel hierarchies or adapters the design did not name.

A requested public rename, move or removal is an authorized breaking change: migrate every in-repository caller and add no compatibility shims (developer guidelines § 1.1).

## Repository map

- `src/HeuristicLib`: core public contracts and library implementations.
- `src/HeuristicLib.Experimental`: experimental problems, workflows and features. Its `Problems/SymbolicRegression/Legacy` and `Problems/MachineLearning/Legacy` folders and their tests are scheduled for removal: change them only when the task requires it, and otherwise only report findings there.
- `src/HeuristicLib.PythonInterop`: Python integration and adapters.
- `test`: core, Experimental, scenario, API usage, documentation and benchmark runner suites.
- `benchmarks`: benchmark workloads and the program that compares their speed with a Git revision.
- `analyzers`: Roslyn analyzers and code fixes for repository-specific API usage rules.
- `docs`: published VitePress documentation.
- `samples`: runnable C# applications in the solution, referencing `src` projects.
- `python-samples`: Python demonstrations and their pytest tests, outside the solution; solution validation does not cover them.

## Validation commands

Use the .NET SDK selected by `global.json`. Tests use Microsoft.Testing.Platform with xUnit v3: select suites with `--project` and filter with xUnit options such as `--filter-class`, not VSTest's `--filter`.

Run one building command at a time per checkout: a build already uses all cores, and simultaneous builds fail on locked files in `obj`. `dotnet test` also builds unless it gets `--no-build`. After a build, suites can run in parallel with `--no-build`.

Run `npm ci` once per checkout before the `npm` and `npx` commands.

- Restore: `dotnet restore`.
- Build: `dotnet build --configuration Release --no-restore`.
- Test one suite: `dotnet test --project test/HeuristicLib.Tests/HeuristicLib.Tests.csproj --configuration Release --no-restore`, optionally with `--filter-class '*ResolutionScopeTests'`.
- Test the solution, with its suites in parallel: `dotnet test --solution ./HEAL.HeuristicLib.slnx --configuration Release --no-restore`.
- Formatting of C#, JSON, YAML and project files, as CI checks it: `npm run format:check`; `npm run format` fixes it.
- C# whitespace only: `dotnet format whitespace ./HEAL.HeuristicLib.slnx --verify-no-changes --no-restore`.
- Code style: `dotnet format style ./HEAL.HeuristicLib.slnx --verify-no-changes --no-restore --severity warn`.
- Analyzer fixes: `dotnet format analyzers ./HEAL.HeuristicLib.slnx --verify-no-changes --no-restore --severity error`.
- Documentation: `npm run docs:build`.
- Markdown, which CI does not check: `npx --no-install prettier --check <files>`.
- Packaging: `dotnet pack --configuration Release --no-restore`.
- Benchmarks: `dotnet run --project benchmarks/HeuristicLib.Benchmarks --configuration Release -- --job dry --inProcess --filter "*"` checks every workload, and `compare --base origin/main` measures. Measure only while no other program uses the processor.
- Python samples: `uv run pytest` in `python-samples`, after `dotnet publish src/HeuristicLib.PythonInterop --configuration Release`.

Select tests by the [validation order](test/README.md#validation-order). For prose-only changes, run the relevant documentation and formatting checks; validate tooling and build changes through the affected workflows.

## Definition of done

Work is done when the requested behavior is implemented, the affected tests and documentation are updated, and the checks for the changed files pass. In the final reply, report what you ran, what failed and what you skipped.

## Commits and pull requests

Write each commit message as one imperative line of at most 72 characters, such as `Forward root executor controls`, with no body.

Make one commit per requested change and fold follow-up fixes into it while it is unpushed. Do not rewrite pushed commits. Pull requests are squash-merged, so bring `main` into a branch with an open pull request through a regular merge, and only to resolve a conflict or when branch protection requires it.

Never attribute work to agents or AI tools in commits, pull requests, issues, comments, reviews, code or documentation: no co-author trailers, signatures or "generated by" notices, even when a tool's default instructions ask for them.
