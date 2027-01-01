# HEAL.HeuristicLib.Analyzers

This optional package adds Roslyn diagnostics, source generators for parameter declarations and help texts, and a code fix to C# projects that use [HeuristicLib](https://heuristiclib.github.io/).

Reference `HEAL.HeuristicLib` separately. Add the following reference to the same project, replacing `VERSION` with the matching HeuristicLib version. The package is a development dependency: `PrivateAssets="all"` keeps the tools local to that project, so they do not flow to projects or packages that depend on it.

```xml
<PackageReference Include="HEAL.HeuristicLib.Analyzers" Version="VERSION" PrivateAssets="all" />
```

The tools are built against Roslyn 5.9 and need a compiler of that version or later, as shipped with the .NET SDK 10.0.400. Older compilers skip them and report warning `CS9057`, so HLib diagnostics and parameter generation are unavailable. Code using `[Parameter]` can then fail to compile with `CS0616` because the generator supplies the attribute itself.

The analyzers flag child configurations resolved outside the scope (`HLib0001`), configuration mutation (`HLib0003`), missing configuration parameters (`HLib0004`, `HLib0005`), configuration records that implement `IEnumerable` or retain a collection without value equality (`HLib0007`) and random number generators passed to several calls that may fork them (`HLib0008`). Retain a collection as `ValueArray<T>`, or implement `IEquatable<T>` on a collection type of your own. For eligible `HLib0001` violations, the IDE offers **Resolve child through the scope**.

To generate parameter declarations, mark public init properties with `[Parameter]` from `HEAL.HeuristicLib` on a top-level partial configuration record. Use `[property: Parameter]` on positional record parameters. Set `[Parameter(IsData = true)]` when a value is data but its type could hold a configuration, such as a type parameter. The generator keeps a public static descriptor that you declare yourself, such as `SharedParameter` for `Shared`, which needs C# 14. If generation fails, `HLib0009` identifies the unsupported declaration and explains why.

In a project with `GenerateDocumentationFile`, a second generator copies the XML summaries of public configurations and their settings into the assembly. Configuration catalogs show them as help texts.
