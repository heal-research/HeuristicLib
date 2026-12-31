using HEAL.HeuristicLib.Analyzers.Diagnostics;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;

namespace HEAL.HeuristicLib.Tests.Operators;

/// <summary>Each call in a snippet that must be reported is marked with a trailing <c>/*!*/</c> on its line.</summary>
public class GeneratorReuseAnalyzerTests
{
    private static readonly ImmutableArray<MetadataReference> References =
    [
        .. ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
            .Append(typeof(Crossover<>).Assembly.Location)
            .Select(static path => MetadataReference.CreateFromFile(path))
    ];

    [Theory]
    [InlineData("creator.Create(1, random); mutator.Mutate(items, random); /*!*/")]
    [InlineData("var children = mutator.Mutate(creator.Create(1, random), random); /*!*/")]
    [InlineData("evaluator.Evaluate(items, random); problem.Evaluate(items, random); /*!*/")]
    [InlineData("_ = algorithm.RunStreamingAsync(random); evaluator.Evaluate(items, random); /*!*/")]
    [InlineData("_ = first.IsTerminalState(state, random) || second.IsTerminalState(state, random); /*!*/")]
    [InlineData("var drawn = random.NextDouble(); creator.Create(1, random); drawn += random.NextDouble(); mutator.Mutate(items, random); /*!*/")]
    [InlineData("if (flag) creator.Create(1, random); mutator.Mutate(items, random); /*!*/")]
    [InlineData("var fork = random.Fork(1); creator.Create(1, fork); mutator.Mutate(items, fork); /*!*/")]
    [InlineData("creator.Create(1, random); mutator.Mutate(items, flag ? random : random.Fork(1)); /*!*/")]
    [InlineData("evaluator.Evaluate(items, random); BatchExecution.Sequential(2, item => item.NextDouble(), random); /*!*/")]
    [InlineData("evaluator.Evaluate(items, random); ConcurrentTasks.Execute(items, (item, own, _) => Task.FromResult(own.NextDouble()), random, new System.Threading.SemaphoreSlim(2)); /*!*/")]
    [InlineData("configuration.Mutate(items, random); configuration.Mutate(items, random); /*!*/")]
    [InlineData("nested.Mutate(items, random); nested.Mutate(items, random); /*!*/")]
    [InlineData("Parallel.Invoke(() => creator.Create(1, random), () => mutator.Mutate(items, random)); /*!*/")]
    [InlineData("var a = Task.Run(() => creator.Create(1, random)); var b = Task.Run(() => mutator.Mutate(items, random)); /*!*/")]
    [InlineData("router.Route(items, random, (choice, batch, own) => batch); router.Route(items, random, (choice, batch, own) => batch); /*!*/")]
    [InlineData("invocation.Proceed(null, random); invocation.Proceed(random: random); /*!*/")]
    [InlineData("mutator.MutateOne(1, random); mutator.MutateOne(1, random); /*!*/")]
    [InlineData("problem.EvaluateOne(1, random); problem.EvaluateOne(1, random); /*!*/")]
    [InlineData("invocation.ProceedWith(random); invocation.ProceedWith(random); /*!*/")]
    [InlineData("adaptation.Adapt(random); adaptation.Adapt(random); /*!*/")]
    [InlineData("switch (items.Count) { case 0: creator.Create(1, random); goto case 1; case 1: mutator.Mutate(items, random); /*!*/ break; }")]
    [InlineData("_ = first.IsTerminalState(state, random) switch { true => creator.Create(1, random), /*!*/ false => null };")]
    public async Task Reports_WhenASecondCallReceivesTheSameGenerator(string body)
    {
        await ShouldReportMarkedLinesAsync(body);
    }

    [Theory]
    [InlineData("for (var i = 0; i < 3; i++) mutator.Mutate(items, random); /*!*/")]
    [InlineData("foreach (var item in items) mutator.Mutate([item], random); /*!*/")]
    [InlineData("while (flag) flag = first.IsTerminalState(state, random); /*!*/")]
    [InlineData("var fork = random.Fork(1); do { evaluator.Evaluate(items, fork); /*!*/ } while (flag);")]
    [InlineData("_ = items.Select(item => mutator.Mutate([item], random)).ToArray(); /*!*/")]
    [InlineData("_ = (from item in items select mutator.Mutate([item], random)).ToArray(); /*!*/")]
    [InlineData("_ = items.AsParallel().Select(item => mutator.Mutate([item], random)).ToArray(); /*!*/")]
    [InlineData("_ = Task.WhenAll(items.Select(async item => { await Task.Yield(); return mutator.Mutate([item], random); /*!*/ }));")]
    [InlineData("var tasks = new List<Task>(); foreach (var item in items) tasks.Add(Task.Run(() => mutator.Mutate([item], random))); /*!*/")]
    [InlineData("_ = Parallel.ForEachAsync(items, (item, _) => { mutator.Mutate([item], random); /*!*/ return ValueTask.CompletedTask; });")]
    [InlineData("var own = random; foreach (var item in items) { mutator.Mutate([item], own); /*!*/ if (flag) own = own.Fork(1); }")]
    [InlineData("foreach (var item in items) { if (item == 0) { mutator.Mutate([item], random); /*!*/ continue; } return null; }")]
    [InlineData("_ = System.Collections.Immutable.ImmutableArray.Create(first, second).All(terminator => terminator.IsTerminalState(state, random)); /*!*/")]
    [InlineData("items.ToList().ForEach(item => mutator.Mutate([item], random)); /*!*/")]
    [InlineData("_ = stream.SelectAwait(item => ValueTask.FromResult(mutator.Mutate([item], random))); /*!*/")]
    [InlineData("router.Route(items, random.Fork(1), (choice, batch, own) => mutator.Mutate(batch, random)); /*!*/")]
    [InlineData("Parallel.For(0, 3, i => { mutator.Mutate(items, random); /*!*/ });")]
    [InlineData("BatchExecution.Sequential(items, (item, own) => mutator.Mutate([item], field), random); /*!*/")]
    [InlineData("ConcurrentTasks.Execute(items, (item, own, _) => Task.FromResult(mutator.Mutate([item], field)), random, new System.Threading.SemaphoreSlim(2)); /*!*/")]
    public async Task Reports_WhenARepeatedCallReceivesAGeneratorFromOutside(string body)
    {
        await ShouldReportMarkedLinesAsync(body);
    }

    [Fact]
    public async Task Reports_WhenALocalFunctionOrAnonymousFunctionReusesAGenerator()
    {
        await ShouldReportMarkedLinesAsync("""
            void Local(IRandomNumberGenerator own)
            {
                creator.Create(1, own);
                mutator.Mutate(items, own); /*!*/
            }
            Action first = () => creator.Create(1, random);
            Action second = () => mutator.Mutate(items, random); /*!*/
            Func<IRandomNumberGenerator, object> third = own => mutator.Mutate(creator.Create(1, own), own); /*!*/
            """);
    }

    // The compiler converts the result of the branches to the interface, not each branch.
    [Theory]
    [InlineData("flag ? concrete : other")]
    [InlineData("maybe ?? concrete")]
    [InlineData("items.Count switch { 0 => other, _ => concrete }")]
    public async Task Reports_WhenABranchReadsAGeneratorOfAConcreteType(string argument)
    {
        await ShouldReportMarkedLinesAsync($"MyGenerator concrete = new(), other = new(); MyGenerator? maybe = flag ? new() : null; creator.Create(1, concrete); mutator.Mutate(items, {argument}); /*!*/");
    }

    [Fact]
    public async Task TreatsThisAndBaseAsTheSameInstance()
    {
        await ShouldReportMarkedLinesAsync("""
            return null;
            }

            private class Base { protected IRandomNumberGenerator shared = RandomNumberGenerator.Create(1); }

            private sealed class Derived(ICreationExecutor<int> creator, IRandomNumberGenerator random) : Base
            {
                public void Reuse()
                {
                    creator.Create(1, base.shared);
                    creator.Create(1, this.shared); /*!*/
                }

                public void Replace()
                {
                    creator.Create(1, base.shared);
                    this.shared = random.Fork(1);
                    creator.Create(1, base.shared);
                }
            }

            private static object? Rest()
            {
            """);
    }

    [Fact]
    public async Task Reports_WhenCallsShareAFieldOrAProperty()
    {
        await ShouldReportMarkedLinesAsync("""
            creator.Create(1, field);
            mutator.Mutate(items, this.field); /*!*/
            creator.Create(1, holder.Random);
            mutator.Mutate(items, holder.Random); /*!*/
            """);
    }

    [Fact]
    public async Task Reports_OverridableStepsOfAnExecutorButNotItsHelpers()
    {
        await ShouldReportMarkedLinesAsync("""
            return null;
            }

            private abstract class Steps : IExecutor
            {
                protected abstract void Step(IRandomNumberGenerator random);
                private void Help(IRandomNumberGenerator random) => random.NextDouble();

                public void Run(IRandomNumberGenerator random, IRandomNumberGenerator other)
                {
                    Step(random);
                    Step(random); /*!*/
                    Help(other);
                    Help(other);
                }
            }

            private static object? Rest()
            {
            """);
    }

    [Theory]
    [InlineData("creator.Create(1, random);")]
    [InlineData("creator.Create(1, random.Fork(0)); mutator.Mutate(items, random.Fork(1));")]
    [InlineData("var drawn = random.NextDouble() + random.NextInt(0, 3); items.Shuffle(random); new NormalDoubleDistribution(0, 1).Sample(random); creator.Create(1, random);")]
    [InlineData("Draw(random); Draw(random); static double Draw(IRandomNumberGenerator own) => own.NextDouble();")]
    [InlineData("TournamentSelector.Select(population, SingleObjective.Minimize, 1, random, 2); TournamentSelector.Select(population, SingleObjective.Minimize, 1, random, 2);")]
    [InlineData("creator.Create(1, RandomNumberGenerator.NoRandom); mutator.Mutate(items, RandomNumberGenerator.NoRandom);")]
    [InlineData("creator.Create(1, holder.Random); mutator.Mutate(items, otherHolder.Random);")]
    [InlineData("NestedMutator.Draw(random); NestedMutator.Draw(random);")]
    public async Task DoesNotReport_DrawsForksAndSingleCalls(string body)
    {
        await ShouldReportMarkedLinesAsync(body);
    }

    [Theory]
    [InlineData("if (flag) creator.Create(1, random); else mutator.Mutate(items, random);")]
    [InlineData("if (flag) return creator.Create(1, random); return mutator.Mutate(items, random);")]
    [InlineData("_ = flag ? creator.Create(1, random) : mutator.Mutate(items, random);")]
    [InlineData("_ = items.Count switch { 0 => creator.Create(1, random), 1 => mutator.Mutate(items, random), _ => items };")]
    [InlineData("foreach (var item in items) { if (item > 0) return mutator.Mutate(items, random); }")]
    [InlineData("Func<object> chosen = flag ? () => creator.Create(1, random) : () => mutator.Mutate(items, random);")]
    [InlineData("switch (items.Count) { case 0: creator.Create(1, random); break; case 1: mutator.Mutate(items, random); break; default: evaluator.Evaluate(items, random); break; }")]
    [InlineData("_ = state switch { PopulationState<int> { Population.EvaluatedCandidates.Count: > 1 } => creator.Create(1, random), PopulationState<int> => mutator.Mutate(items, random), _ => items };")]
    [InlineData("if (optional is null) creator.Create(1, random); else optional.Mutate(items, random);")]
    [InlineData("mutator.Mutate(items, items.Count switch { 0 => random, 1 => random.Fork(1), _ => random });")]
    [InlineData("mutator.Mutate(items, flag ? random : items.Count > 3 ? random.Fork(1) : random);")]
    public async Task DoesNotReport_CallsInSeparateBranches(string body)
    {
        await ShouldReportMarkedLinesAsync(body);
    }

    [Theory]
    [InlineData("for (var i = 0; i < 3; i++) mutator.Mutate(items, random.Fork(i));")]
    [InlineData("for (var i = 0; i < 3; i++) { var own = random.Fork(i); mutator.Mutate(items, own); }")]
    [InlineData("foreach (var own in new[] { random.Fork(0), random.Fork(1) }) mutator.Mutate(items, own);")]
    [InlineData("var own = random.Fork(0); creator.Create(1, own); own = random.Fork(1); mutator.Mutate(items, own);")]
    [InlineData("var own = random.Fork(0); creator.Create(1, own); (own, _) = (random.Fork(1), 1); mutator.Mutate(items, own);")]
    [InlineData("var own = random.Fork(0); creator.Create(1, own); Next(out own); mutator.Mutate(items, own); void Next(out IRandomNumberGenerator next) => next = random.Fork(1);")]
    [InlineData("var own = random; creator.Create(1, own); _ = new Maker(out own); mutator.Mutate(items, own);")]
    [InlineData("creator.Create(1, holder.Random); holder = otherHolder; mutator.Mutate(items, holder.Random);")]
    [InlineData("for (var i = 0; i < 3; i++) { var (own, _) = (random.Fork(i), 1); mutator.Mutate(items, own); }")]
    [InlineData("for (var i = 0; i < 3; i++) { Next(i, out var own); mutator.Mutate(items, own); } void Next(int i, out IRandomNumberGenerator next) => next = random.Fork(i);")]
    [InlineData("for (var i = 0; i < 3; i++) { if (random.Fork(i) is IRandomNumberGenerator own) mutator.Mutate(items, own); }")]
    [InlineData("for (var i = 0; i < 3; i++) { if (random.Fork(i) is { } own) mutator.Mutate(items, own); }")]
    [InlineData("var own = random; _ = items.Select((item, i) => { own = random.Fork(i); return mutator.Mutate([item], own); }).ToArray();")]
    [InlineData("var own = random; foreach (var item in items) { mutator.Mutate([item], own); own = own.Fork(1); }")]
    [InlineData("for (var own = random; items.Count > 3; own = own.Fork(1)) mutator.Mutate(items, own);")]
    [InlineData("Parallel.ForEach(items, (item, _, i) => mutator.Mutate([item], random.Fork(i)));")]
    [InlineData("var a = Task.Run(() => creator.Create(1, random.Fork(0))); var b = Task.Run(() => mutator.Mutate(items, random.Fork(1)));")]
    [InlineData("_ = items.Select((item, i) => mutator.Mutate([item], random.Fork(i))).ToArray();")]
    [InlineData("BatchExecution.Sequential(items, (item, own) => mutator.Mutate([item], own), random);")]
    [InlineData("ConcurrentTasks.Execute(items, (item, own, _) => Task.FromResult(mutator.Mutate([item], own)), random, new System.Threading.SemaphoreSlim(2));")]
    public async Task DoesNotReport_AFreshGeneratorForEachCall(string body)
    {
        await ShouldReportMarkedLinesAsync(body);
    }

    [Theory]
    [InlineData("IReadOnlyList<int>? cached = null; foreach (var item in items) cached ??= mutator.Mutate(items, random);")]
    [InlineData("IReadOnlyList<int>? cached = null; _ = items.Select(item => cached ??= mutator.Mutate(items, random)).ToArray();")]
    [InlineData("Action run = () => { IReadOnlyList<int>? cached = null; foreach (var item in items) cached ??= mutator.Mutate(items, random); };")]
    public async Task DoesNotReport_ACallThatRunsOnce(string body)
    {
        await ShouldReportMarkedLinesAsync(body);
    }

    [Theory]
    [InlineData("cached ??= creator.Create(1, random); cached ??= mutator.Mutate(items, random); /*!*/")]
    [InlineData("cached ??= items.Select(item => mutator.Mutate([item], random)[0]).ToArray(); /*!*/")]
    public async Task Reports_AReuseWithinACoalescingAssignment(string calls)
    {
        await ShouldReportMarkedLinesAsync($"IReadOnlyList<int>? cached = null; {calls}");
    }

    // These methods draw from the generator they receive, and only the batch methods fork it.
    [Fact]
    public async Task DoesNotReport_TheSingleCandidateMethodsOfAnOperator()
    {
        await ShouldReportMarkedLinesAsync("foreach (var item in items) single.MutateCandidate(item, random); single.MutateCandidate(1, random);");
        await ShouldReportMarkedLinesAsync("foreach (var item in items) derived.MutateCandidate(item, random); derived.MutateCandidate(1, random);");
        await ShouldReportMarkedLinesAsync("single.Mutate(items, random); single.Mutate(items, random); /*!*/");
    }

    // Two runs with one generator replay each other, which the randomness guide documents.
    [Fact]
    public async Task DoesNotReport_ReplayedRuns()
    {
        await ShouldReportMarkedLinesAsync("runnable.CreateRun(runProblem, random); runnable.CreateRun(runProblem, random);");
    }

    // The documented limits. A change that lifts one of them should move its snippet to the reported cases.
    [Theory]
    [InlineData("CreateWith(random); CreateWith(random);")]
    [InlineData("Step(); Step(); void Step() => mutator.Mutate(items, random);")]
    [InlineData("Action run = () => mutator.Mutate(items, random); run(); run();")]
    [InlineData("_ = new Holder { Random = random }; _ = new Holder { Random = random };")]
    [InlineData("var copy = random; creator.Create(1, random); mutator.Mutate(items, copy);")]
    [InlineData("foreach (var item in items) { var own = random; mutator.Mutate([item], own); }")]
    [InlineData("var rs = new[] { random }; creator.Create(1, rs[0]); mutator.Mutate(items, rs[0]);")]
    [InlineData("creator.Create(1, random.Fork(0)); mutator.Mutate(items, random.Fork(0));")]
    [InlineData("creator.Create(1, random); mutator.Mutate(items, random.Fork(0));")]
    [InlineData("while (true) { try { return evaluator.Evaluate(items, random); } catch (TimeoutException) { flag = false; } }")]
    [InlineData("_ = items.ToDictionary(item => mutator.Mutate([item], random), flag ? EqualityComparer<object>.Default : null);")]
    [InlineData("for (var i = 0; i < 3; i++) cache[i] ??= mutator.Mutate(items, random);")]
    public async Task DoesNotReport_BeyondTheDocumentedLimits(string body)
    {
        await ShouldReportMarkedLinesAsync(body);
    }

    // The documented limits in the other direction. A change that lifts one of them should drop its mark.
    [Theory]
    [InlineData("if (flag) creator.Create(1, random); if (!flag) mutator.Mutate(items, random); /*!*/")]
    [InlineData("_ = optional?.Mutate(items, random) ?? mutator.Mutate(items, random); /*!*/")]
    [InlineData("creator.Create(1, field); AdvanceField(); mutator.Mutate(items, field); /*!*/")]
    [InlineData("var own = random; creator.Create(1, own); Advance(); mutator.Mutate(items, own); /*!*/ void Advance() => own = own.Fork(1);")]
    [InlineData("var own = random.Fork(0); try { creator.Create(1, own); } finally { own = random.Fork(1); } mutator.Mutate(items, own); /*!*/")]
    [InlineData("var none = RandomNumberGenerator.NoRandom; creator.Create(1, none); mutator.Mutate(items, none); /*!*/")]
    [InlineData("creator.Create(1, Next); mutator.Mutate(items, Next); /*!*/")]
    [InlineData("_ = items.Select(item => mutator.Mutate([item], random)).First(); /*!*/")]
    [InlineData("_ = items.Aggregate(0, (sum, item) => sum + item, sum => mutator.Mutate([sum], random)); /*!*/")]
    public async Task Reports_CorrectCodeBeyondTheDocumentedLimits(string body)
    {
        await ShouldReportMarkedLinesAsync(body);
    }

    [Fact]
    public async Task Handles_AnExpressionThatNestsDeeperThanTheCallStack()
    {
        var text = string.Join(" + ", Enumerable.Repeat("holder.ToString()", 4000));

        await ShouldReportMarkedLinesAsync($"creator.Create(1, random);\nmutator.Mutate(items, random); /*!*/\nreturn {text};");
    }

    [Fact]
    public async Task Message_NamesTheGeneratorAndTheEarlierCall()
    {
        var diagnostics = await AnalyzeAsync("creator.Create(1, random);\nmutator.Mutate(items, random: random);");

        var diagnostic = diagnostics.ShouldHaveSingleItem();
        var earlier = diagnostic.AdditionalLocations.ShouldHaveSingleItem().GetLineSpan().StartLinePosition.Line;
        diagnostic.GetMessage().ShouldStartWith($"'random' was already passed to 'Create' in line {earlier + 1},");
        diagnostic.Severity.ShouldBe(DiagnosticSeverity.Warning);
    }

    [Fact]
    public async Task Message_NamesTheRepeatedCall()
    {
        var diagnostics = await AnalyzeAsync("foreach (var item in items) mutator.Mutate([item], random);");

        var diagnostic = diagnostics.ShouldHaveSingleItem();
        diagnostic.AdditionalLocations.ShouldBeEmpty();
        diagnostic.GetMessage().ShouldStartWith("'random' is passed to 'Mutate' again in every repetition,");
        diagnostic.Severity.ShouldBe(DiagnosticSeverity.Warning);
    }

    [Fact]
    public async Task Pragma_SuppressesADeliberateReuse()
    {
        await ShouldReportMarkedLinesAsync("""
            creator.Create(1, random);
            #pragma warning disable HLib0008 // Both creators must start from the same candidates.
            creator.Create(1, random);
            #pragma warning restore HLib0008
            """);
    }

    private static async Task ShouldReportMarkedLinesAsync(string body)
    {
        var lines = Source(body).Split('\n');
        var expected = Enumerable.Range(0, lines.Length).Where(line => lines[line].Contains("/*!*/", StringComparison.Ordinal));

        var diagnostics = await AnalyzeAsync(body);

        diagnostics.Select(diagnostic => diagnostic.Location.GetLineSpan().StartLinePosition.Line).Order().ShouldBe(expected);
    }

    private static string Source(string body) => $$"""
        using System;
        using System.Collections.Generic;
        using System.Linq;
        using System.Threading.Tasks;
        using HEAL.HeuristicLib;
        using HEAL.HeuristicLib.Evolutionary;
        using HEAL.HeuristicLib.Execution;
        using HEAL.HeuristicLib.Operators;

        file sealed class Holder { public required IRandomNumberGenerator Random { get; set; } }

        file sealed class Maker { public Maker(out IRandomNumberGenerator random) => random = RandomNumberGenerator.Create(1); }

        file abstract class NestedMutator : IMutationExecutor<int>
        {
            public abstract IReadOnlyList<int> Mutate(IReadOnlyList<int> parents, IRandomNumberGenerator random);
        }

        file abstract class Adaptation : IExecutionNode { public abstract void Adapt(IRandomNumberGenerator random); }

        file abstract record DerivedMutator : SingleCandidateMutator<int>
        {
            public override int MutateCandidate(int parent, IRandomNumberGenerator random) => parent + random.NextInt(0, 3);
        }

        file sealed class MyGenerator : IRandomNumberGenerator
        {
            public double NextDouble() => 0;
            public ulong NextUInt64() => 0;
            public IRandomNumberGenerator Fork(ulong forkKey) => new MyGenerator();
        }

        file static class Extensions
        {
            extension(IMutationExecutor<int> executor)
            {
                public void MutateOne(int item, IRandomNumberGenerator random) => executor.Mutate([item], random);
            }

            extension(NestedMutator)
            {
                public static double Draw(IRandomNumberGenerator random) => random.NextDouble();
            }

            public static void EvaluateOne(this IProblem<int, ISearchSpace<int>> problem, int item, IRandomNumberGenerator random) => problem.Evaluate([item], random);
            public static void ProceedWith(this IInvocation<int> invocation, IRandomNumberGenerator random) => invocation.Proceed(null, random);
        }

        file partial class Probe(ICreationExecutor<int> creator, IMutationExecutor<int> mutator, IMutationExecutor<int>? optional, NestedMutator nested,
            IEvaluationExecutor<int> evaluator, ITerminationExecutor<ISearchState> first, ITerminationExecutor<ISearchState> second,
            IAlgorithmExecutor<PopulationState<int>> algorithm, IProblem<int, ISearchSpace<int>> problem, StatelessMutator<int> configuration, SingleCandidateMutator<int> single,
            IAlgorithm<int, PopulationState<int>> runnable, FuncProblem<int, ISearchSpace<int>> runProblem, DerivedMutator derived, Adaptation adaptation,
            WeightedRouter<int> router, IInvocation<int> invocation, IAsyncEnumerable<int> stream)
        {
            private readonly IReadOnlyList<int>?[] cache = new IReadOnlyList<int>?[3];
            private IRandomNumberGenerator field = RandomNumberGenerator.Create(1);
            private IRandomNumberGenerator Next => field = field.Fork(1);

            public object? Call(IReadOnlyList<int> items, IReadOnlyList<EvaluatedCandidate<int>> population, ISearchState state,
                bool flag, Holder holder, Holder otherHolder, IRandomNumberGenerator random)
            {
        {{body}}
                return null;
            }

            private void AdvanceField() => field = field.Fork(1);
            private object CreateWith(IRandomNumberGenerator own) => creator.Create(1, own);
        }
        """.ReplaceLineEndings("\n");

    private static async Task<ImmutableArray<Diagnostic>> AnalyzeAsync(string body)
    {
        var compilation = CSharpCompilation.Create(
            "GeneratorReuseAnalyzerTest",
            [CSharpSyntaxTree.ParseText(Source(body), new CSharpParseOptions(LanguageVersion.Preview))],
            References,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));

        compilation.GetDiagnostics().Any(static diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).ShouldBeFalse();
        var diagnostics = await compilation.WithAnalyzers([new GeneratorReuseAnalyzer()]).GetAnalyzerDiagnosticsAsync(TestContext.Current.CancellationToken);
        diagnostics.ShouldNotContain(static diagnostic => diagnostic.Id == "AD0001");
        return [.. diagnostics.Where(static diagnostic => !diagnostic.IsSuppressed)];
    }
}
