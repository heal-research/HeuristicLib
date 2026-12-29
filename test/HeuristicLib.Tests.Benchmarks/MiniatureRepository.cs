namespace HEAL.HeuristicLib.Tests.Benchmarks;

// A temporary Git repository with one library file and a benchmark program without packages, so that it builds quickly.
// The program is called like the real one and takes the time and the result of every workload from the library.
public sealed class MiniatureRepository : IDisposable
{
    public const string Library = "src/Library.cs";

    private static readonly string[] identity = ["-c", "user.name=test", "-c", "user.email=test@example.org", "-c", "commit.gpgsign=false"];

    public MiniatureRepository()
    {
        Builds.Git(Root, "init", "--quiet");
        Write(".gitignore", "bin/\nobj/\nartifacts/\n");
        Write(Library, LibraryWith(nanoseconds: 100));
        Write($"{Builds.Project}/HeuristicLib.Benchmarks.csproj", """
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup>
                <OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings>
              </PropertyGroup>
              <ItemGroup><Compile Include="../../src/*.cs" /></ItemGroup>
            </Project>
            """);
        Write($"{Builds.Project}/Program.cs", """
            var types = typeof(Library).Assembly.GetTypes().Where(type => type.Name.EndsWith("Workload"));
            string[] workloads = [.. types.Select(type => (string)type.GetField("Name")!.GetValue(null)!)];
            if (args[0] == "list")
            {
                Console.WriteLine(string.Join(Environment.NewLine, workloads));
                return 0;
            }
            using var process = System.Diagnostics.Process.GetCurrentProcess();
            var cores = OperatingSystem.IsWindows() ? process.ProcessorAffinity : 0;
            var delay = Environment.GetEnvironmentVariable("DOTNET_TC_CallCountingDelayMs");
            var results = new { Exact = $"{Library.Result} on {cores} with {delay}", Rounded = Library.Result };
            var measurement = new { Library.Nanoseconds, Bytes = 8, Results = results };
            Console.WriteLine(System.Text.Json.JsonSerializer.Serialize(measurement));
            return Library.Nanoseconds < 0 ? 1 : 0;
            """);
        WriteWorkload("First", "\"VectorBenchmarks.Add\"");
        Commit();
    }

    public string Root { get; } = Directory.CreateTempSubdirectory("hlib-benchmark-tests-").FullName;

    public static string LibraryWith(int nanoseconds, string result = "a", string members = "")
    {
        return $$"""
            public static class Library
            {
                public static int Nanoseconds => {{nanoseconds}};
                public static string Result => "{{result}}";
                {{members}}
            }
            """;
    }

    public void WriteWorkload(string file, string name)
    {
        Write($"{Builds.Project}/Workloads/{file}.cs", $"public static class {file}Workload {{ public static string Name = {name}; }}");
    }

    public void Write(string file, string text)
    {
        var path = Path.Combine(Root, file);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
    }

    public string Commit()
    {
        Builds.Git(Root, "add", "--all");
        Builds.Git(Root, [.. identity, "commit", "--quiet", "--message", "state"]);
        return Builds.Git(Root, "rev-parse", "HEAD");
    }

    public void Dispose()
    {
        // Git writes its objects read-only.
        foreach (var file in Directory.EnumerateFiles(Root, "*", SearchOption.AllDirectories))
            File.SetAttributes(file, FileAttributes.Normal);
        Directory.Delete(Root, recursive: true);
    }
}
