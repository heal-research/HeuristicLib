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
    [InlineData("while (true) { try { return evaluator.Evaluate(items, random); /*!*/ } catch (TimeoutException) { flag = false; } }")]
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
    [InlineData("_ = items.ToDictionary(item => mutator.Mutate([item], random), flag ? EqualityComparer<object>.Default : null); /*!*/")]
    [InlineData("_ = items.ToDictionary((item => mutator.Mutate([item], random)), flag ? EqualityComparer<object>.Default : null); /*!*/")]
    [InlineData("_ = items.ToDictionary(new Func<int, object>(item => mutator.Mutate([item], random)), flag ? EqualityComparer<object>.Default : null); /*!*/")]
    [InlineData("_ = items.Select(flag ? (Func<int, object>)(item => mutator.Mutate([item], random)) : item => items).ToArray(); /*!*/")]
    [InlineData("_ = stream.SelectAwait(item => ValueTask.FromResult(mutator.Mutate([item], random))); /*!*/")]
    [InlineData("router.Route(items, random.Fork(1), (choice, batch, own) => mutator.Mutate(batch, random)); /*!*/")]
    [InlineData("Parallel.For(0, 3, i => { mutator.Mutate(items, random); /*!*/ });")]
    [InlineData("BatchExecution.Sequential(items, (item, own) => mutator.Mutate([item], field), random); /*!*/")]
    [InlineData("for (var i = 0; i < 3; i++) cache[i] ??= mutator.Mutate(items, random); /*!*/")]
    [InlineData("foreach (var item in items) { IReadOnlyList<int>? own = null; own ??= mutator.Mutate([item], random); /*!*/ }")]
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

    [Theory]
    [InlineData("try { Action run = () => { creator.Create(1, random); mutator.Mutate(items, random); /*!*/ }; } catch (TimeoutException) { flag = false; }")]
    [InlineData("using var scope = new System.IO.StringWriter(); if (flag) flag = false; if (flag) flag = false; Action run = () => { creator.Create(1, random); mutator.Mutate(items, random); /*!*/ };")]
    [InlineData("try { flag = false; } finally { Action run = () => { creator.Create(1, random); mutator.Mutate(items, random); /*!*/ }; }")]
    [InlineData("try { Local(); } catch (TimeoutException) { flag = false; } void Local() { creator.Create(1, random); mutator.Mutate(items, random); /*!*/ }")]
    public async Task Reports_WhenANestedFunctionIsInsideATryStatement(string body)
    {
        await ShouldReportMarkedLinesAsync(body);
    }

    [Theory]
    [InlineData("var copy = random; creator.Create(1, random); mutator.Mutate(items, copy); /*!*/")]
    [InlineData("var copy = random; var second = copy; creator.Create(1, copy); mutator.Mutate(items, second); /*!*/")]
    [InlineData("foreach (var item in items) { var own = random; mutator.Mutate([item], own); /*!*/ }")]
    [InlineData("_ = items.Select(item => { var own = random; return mutator.Mutate([item], own); /*!*/ }).ToArray();")]
    [InlineData("foreach (var own in new[] { random.Fork(0), random.Fork(1) }) { var copy = own; creator.Create(1, copy); mutator.Mutate(items, own); /*!*/ }")]
    public async Task Reports_WhenACallReceivesACopyOfTheVariable(string body)
    {
        await ShouldReportMarkedLinesAsync(body);
    }

    [Theory]
    [InlineData("var old = random; random = random.Fork(1); creator.Create(1, old); mutator.Mutate(items, random);")]
    [InlineData("var own = random; Action next = () => own = own.Fork(1); creator.Create(1, random); next(); mutator.Mutate(items, own);")]
    [InlineData("var old = field; field = random.Fork(1); creator.Create(1, old); mutator.Mutate(items, field);")]
    [InlineData("foreach (var item in items) { var own = Next; mutator.Mutate([item], own); }")]
    [InlineData("var copy = holder; creator.Create(1, copy.Random); copy.Random = random.Fork(1); mutator.Mutate(items, copy.Random);")]
    [InlineData("var copy = holder; creator.Create(1, copy.Random); Advance(); mutator.Mutate(items, copy.Random); void Advance() => copy.Random = random.Fork(1);")]
    [InlineData("var none = RandomNumberGenerator.NoRandom; creator.Create(1, none); mutator.Mutate(items, none);")]
    public async Task DoesNotReport_ACopyOfAChangingVariableOrOfNoRandom(string body)
    {
        await ShouldReportMarkedLinesAsync(body);
    }

    [Theory]
    [InlineData("Help(random); Help(random); /*!*/ void Help(IRandomNumberGenerator own) => creator.Create(1, own);")]
    [InlineData("Help(random); mutator.Mutate(items, random); /*!*/ void Help(IRandomNumberGenerator own) => creator.Create(1, own);")]
    [InlineData("Help(1, random); Help(true, random); /*!*/ void Help<T>(T item, IRandomNumberGenerator own) => creator.Create(1, own);")]
    [InlineData("Outer(random); Outer(random); /*!*/ void Outer(IRandomNumberGenerator own) { Inner(own); void Inner(IRandomNumberGenerator inner) => creator.Create(1, inner); }")]
    [InlineData("Help(random, 1); Help(random, 1); /*!*/ void Help(IRandomNumberGenerator own, int depth) { creator.Create(1, own); if (depth > 0) Help(own.Fork(1), depth - 1); }")]
    [InlineData("creator.Create(1, random); Step(ref random); /*!*/ void Step(ref IRandomNumberGenerator own) { creator.Create(1, own); own = own.Fork(1); }")]
    [InlineData("CreateWith(random); CreateWith(random); /*!*/")]
    [InlineData("CreatePartially(random); CreatePartially(random); /*!*/")]
    [InlineData("foreach (var item in items) CreateWith(random); /*!*/")]
    [InlineData("creator.Create(1, random); CreateThrough(random); /*!*/")]
    [InlineData("DrawAndCreate(random, random.Fork(1)); DrawAndCreate(random, random);\n creator.Create(1, random); /*!*/")]
    public async Task Reports_WhenAHelperMayForkTheGenerator(string body)
    {
        await ShouldReportMarkedLinesAsync(body);
    }

    [Theory]
    [InlineData("Step(); Step(); void Step()\n => mutator.Mutate(items, random); /*!*/")]
    [InlineData("foreach (var item in items) Step(item); void Step(int item)\n => mutator.Mutate([item], random); /*!*/")]
    [InlineData("_ = items.Select(Step).ToArray(); object Step(int item)\n => mutator.Mutate([item], random); /*!*/")]
    [InlineData("Parallel.Invoke(Step, Step); void Step()\n => mutator.Mutate(items, random); /*!*/")]
    [InlineData("Run(Step, flag ? 1 : 2); Run(Step, flag ? 1 : 2); void Run(Action action, int count) => action(); void Step()\n => mutator.Mutate(items, random); /*!*/")]
    [InlineData("Task.Run(Step); Task.Run(Step); void Step()\n => mutator.Mutate(items, random); /*!*/")]
    [InlineData("Action run = () => { Step(); Step(); }; void Step()\n => mutator.Mutate(items, random); /*!*/")]
    [InlineData("creator.Create(1, random); Step(); void Step()\n => mutator.Mutate(items, random); /*!*/")]
    [InlineData("Step(); Step(); void Step()\n { IReadOnlyList<int>? cached = null; cached ??= mutator.Mutate(items, random); /*!*/ }")]
    public async Task Reports_WhenALocalFunctionUsesTheGeneratorAroundItTwice(string body)
    {
        await ShouldReportMarkedLinesAsync(body);
    }

    [Theory]
    [InlineData("Step(); void Step() => mutator.Mutate(items, random);")]
    [InlineData("if (flag) Step(); else Step(); void Step() => mutator.Mutate(items, random);")]
    [InlineData("Step(0); Step(1); void Step(int index) => mutator.Mutate(items, random.Fork(index));")]
    [InlineData("var own = random; Step(ref own); mutator.Mutate(items, own); void Step(ref IRandomNumberGenerator next) { creator.Create(1, next); next = next.Fork(1); }")]
    [InlineData("creator.Create(1, field); Advance(); mutator.Mutate(items, field); void Advance() => field = random.Fork(1);")]
    [InlineData("var own = random; foreach (var item in items) { mutator.Mutate([item], own); Advance(); } void Advance() => own = own.Fork(1);")]
    [InlineData("IReadOnlyList<int>? cached = null; Fill(); Fill(); void Fill() => cached ??= mutator.Mutate(items, random);")]
    [InlineData("A(random.Fork(0), 2); A(random.Fork(1), 2); void A(IRandomNumberGenerator own, int depth) { if (depth > 0) B(own, depth); } void B(IRandomNumberGenerator own, int depth) { creator.Create(1, own.Fork(1)); A(own.Fork(2), depth - 1); }")]
    [InlineData("DrawAndCreate(random, random.Fork(1)); DrawAndCreate(random, random.Fork(2));")]
    [InlineData("CreateWith(random.Fork(0)); CreateWith(random.Fork(1));")]
    public async Task DoesNotReport_HelpersThatDrawForkOrRunOnce(string body)
    {
        await ShouldReportMarkedLinesAsync(body);
    }

    [Theory]
    [InlineData("Action? changed = null; changed += Step; changed -= Step;")]
    [InlineData("Action run = Step; if (run == Step) run();")]
    [InlineData("Action? changed = null; changed += new Action(Step); changed -= new Action(Step);")]
    [InlineData("(Action First, Action Second) named = (Step, Step);")]
    [InlineData("_ = new Dictionary<string, Action> { [\"a\"] = Step, [\"b\"] = Step };")]
    [InlineData("_ = new Dictionary<string, Action> { { \"a\", Step }, { \"b\", Step } };")]
    public async Task DoesNotReport_ALocalFunctionThatIsOnlyNamed(string body)
    {
        await ShouldReportMarkedLinesAsync($"{body} void Step() => mutator.Mutate(items, random);");
    }

    // The analyzer visits the recursive method itself and also as a helper, and only the visit reports.
    [Fact]
    public async Task Reports_InsideARecursivePrivateMethod()
    {
        await ShouldReportMarkedLinesAsync("""
            return null;
            }

            private void Repeat(IRandomNumberGenerator own, int depth)
            {
                Twice();
                if (depth > 0)
                    Repeat(own.Fork(1), depth - 1);
                void Twice()
                {
                    creator.Create(1, own);
                    creator.Create(1, own); /*!*/
                }
            }

            private static object? Rest()
            {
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

    [Theory]
    [InlineData("var own = random.Fork(0); try { creator.Create(1, own); } finally { if (flag) own = random.Fork(1); } mutator.Mutate(items, own); /*!*/")]
    [InlineData("var own = random.Fork(0); try { creator.Create(1, own); } finally { foreach (var item in items) own = random.Fork(item); } mutator.Mutate(items, own); /*!*/")]
    public async Task Reports_WhenAFinallyBlockMayKeepTheGenerator(string body)
    {
        await ShouldReportMarkedLinesAsync(body);
    }

    [Theory]
    [InlineData("var own = random.Fork(0); try { creator.Create(1, own); } finally { if (flag) own = random.Fork(1); else own = random.Fork(2); } mutator.Mutate(items, own);")]
    [InlineData("var own = random.Fork(0); try { creator.Create(1, own); } finally { try { flag = false; } finally { own = random.Fork(1); } } mutator.Mutate(items, own);")]
    [InlineData("var own = random.Fork(0); try { creator.Create(1, own); } finally { if (flag) throw new TimeoutException(); own = random.Fork(1); } mutator.Mutate(items, own);")]
    public async Task DoesNotReport_WhenEveryWayThroughAFinallyBlockAssignsTheGenerator(string body)
    {
        await ShouldReportMarkedLinesAsync(body);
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
    [InlineData("_ = optional?.Mutate(items, random) ?? mutator.Mutate(items, random);")]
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
    [InlineData("var own = random.Fork(0); try { creator.Create(1, own); } finally { own = random.Fork(1); } mutator.Mutate(items, own);")]
    [InlineData("var own = random.Fork(0); foreach (var item in items) { try { mutator.Mutate([item], own); } finally { own = random.Fork(item); } }")]
    [InlineData("var own = random; _ = items.Select((item, i) => { own = random.Fork(i); return mutator.Mutate([item], own); }).ToArray();")]
    [InlineData("var own = random; foreach (var item in items) { mutator.Mutate([item], own); own = own.Fork(1); }")]
    [InlineData("for (var own = random; items.Count > 3; own = own.Fork(1)) mutator.Mutate(items, own);")]
    [InlineData("Parallel.ForEach(items, (item, _, i) => mutator.Mutate([item], random.Fork(i)));")]
    [InlineData("var a = Task.Run(() => creator.Create(1, random.Fork(0))); var b = Task.Run(() => mutator.Mutate(items, random.Fork(1)));")]
    [InlineData("_ = items.Select((item, i) => mutator.Mutate([item], random.Fork(i))).ToArray();")]
    [InlineData("BatchExecution.Sequential(items, (item, own) => mutator.Mutate([item], own), random);")]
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
    [InlineData("var rs = new[] { random }; creator.Create(1, rs[0]); mutator.Mutate(items, rs[0]);")]
    [InlineData("var copy = field; creator.Create(1, field); mutator.Mutate(items, copy);")]
    [InlineData("IRandomNumberGenerator copy; copy = random; creator.Create(1, random); mutator.Mutate(items, copy);")]
    [InlineData("creator.Create(1, random.Fork(0)); mutator.Mutate(items, random.Fork(0));")]
    [InlineData("creator.Create(1, random); mutator.Mutate(items, random.Fork(0));")]
    [InlineData("var copy = holder; creator.Create(1, copy.Random); mutator.Mutate(items, holder.Random);")]
    [InlineData("Step(ref random); Step(ref random); void Step(ref IRandomNumberGenerator own) => creator.Create(1, own);")]
    [InlineData("creator.Create(1, field); Step(); mutator.Mutate(items, field); void Step() { if (flag) field = field.Fork(1); }")]
    [InlineData("var own = random; Step(); mutator.Mutate(items, own); void Step() { own = own.Fork(1); creator.Create(1, own); }")]
    [InlineData("Next(out var own); var copy = own; creator.Create(1, own); mutator.Mutate(items, copy); void Next(out IRandomNumberGenerator next) => next = random.Fork(1);")]
    [InlineData("Help(random, 2); void Help(IRandomNumberGenerator own, int depth) { creator.Create(1, own); if (depth > 0) Help(own, depth - 1); }")]
    [InlineData("Action run = () => mutator.Mutate(items, random); run(); run();")]
    [InlineData("_ = new Holder { Random = random }; _ = new Holder { Random = random };")]
    [InlineData("Func<IRandomNumberGenerator, object> make = own => creator.Create(1, own); make(random); make(random);")]
    public async Task DoesNotReport_BeyondTheDocumentedLimits(string body)
    {
        await ShouldReportMarkedLinesAsync(body);
    }

    // The first three repeat their draws by mistake. A rule for them would also report the others, whose keys differ or
    // which share their noise on purpose.
    [Theory]
    [InlineData("Help(random); Help(random); void Help(IRandomNumberGenerator own) => creator.Create(1, own.Fork(3));")]
    [InlineData("Help(random); Help(random); void Help(IRandomNumberGenerator own) { own = own.Fork(3); creator.Create(1, own); }")]
    [InlineData("foreach (var item in items) Help(random); void Help(IRandomNumberGenerator own) => creator.Create(1, own.Fork(3));")]
    [InlineData("Help(true, random); Help(false, random); void Help(bool first, IRandomNumberGenerator own) => creator.Create(1, first ? own.Fork(0) : own.Fork(1));")]
    [InlineData("Help(0, random); Help(1, random); void Help(int i, IRandomNumberGenerator own) { var phase = own.Fork(3); creator.Create(1, phase.Fork(i)); }")]
    [InlineData("foreach (var item in items) Noisy(item, random); void Noisy(int item, IRandomNumberGenerator own) => problem.Evaluate([item], own.Fork(3));")]
    public async Task DoesNotReport_HelpersThatForkUnderAFixedKey(string body)
    {
        await ShouldReportMarkedLinesAsync(body);
    }

    // The documented limits in the other direction. A change that lifts one of them should drop its mark.
    [Theory]
    [InlineData("if (flag) creator.Create(1, random); if (!flag) mutator.Mutate(items, random); /*!*/")]
    [InlineData("creator.Create(1, field); AdvanceField(); mutator.Mutate(items, field); /*!*/")]
    [InlineData("_ = items.Select(item => mutator.Mutate([item], random)).First(); /*!*/")]
    [InlineData("object? kept = null; Keep(random); Keep(random); /*!*/ void Keep(IRandomNumberGenerator own) => kept ??= creator.Create(1, own);")]
    [InlineData("creator.Create(1, field); Task.Run(Advance).Wait(); mutator.Mutate(items, field); /*!*/ void Advance() => field = field.Fork(1);")]
    [InlineData("_ = items.Aggregate(0, (sum, item) => sum + item, sum => mutator.Mutate([sum], random)); /*!*/")]
    [InlineData("creator.Create(1, Next); mutator.Mutate(items, Next); /*!*/")]
    [InlineData("try { return creator.Create(1, random); } catch (TimeoutException) { return mutator.Mutate(items, random); /*!*/ }")]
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

    // Code that is being typed often does not compile, and the analyzer still sees it.
    [Theory]
    [InlineData("IRandomNumberGenerator own = own; creator.Create(1, own); mutator.Mutate(items, own); /*!*/")]
    [InlineData("IRandomNumberGenerator a = b; IRandomNumberGenerator b = a; creator.Create(1, a); mutator.Mutate(items, a); /*!*/")]
    public async Task Handles_AVariableThatIsDeclaredInTermsOfItself(string body)
    {
        await ShouldReportMarkedLinesAsync(body, compiles: false);
    }

    // One closing brace too many turns the methods below it into local functions outside the class.
    [Theory]
    [InlineData("CreateWith(random); CreateWith(random); } }")]
    [InlineData("_ = Array.ConvertAll([random], CreateWith); } }")]
    public async Task Handles_AHelperThatAStrayBraceMovesOutOfTheClass(string body)
    {
        await ShouldReportMarkedLinesAsync(body, compiles: false);
    }

    // Copying every use and assignment at every call would double the work with each function.
    [Fact]
    public async Task Handles_LocalFunctionsThatCallEachOtherTwice()
    {
        var functions = Enumerable.Range(0, 40).Select(static i => $"void F{i}() {{ F{i + 1}(); F{i + 1}(); }}");

        await ShouldReportMarkedLinesAsync($"F0();\n{string.Join('\n', functions)}\nvoid F40() {{ mutator.Mutate(items, random); /*!*/ field = field.Fork(1); }}");
    }

    [Fact]
    public async Task Handles_AChainOfHelpersThatIsLongerThanTheCallStack()
    {
        var helpers = Enumerable.Range(0, 1000).Select(static i => $"private void F{i}(IRandomNumberGenerator own) => F{i + 1}(own);");

        await ShouldReportMarkedLinesAsync($$"""
            F0(random);
            F990(random);
            F990(random); /*!*/
            return null;
            }

            {{string.Join('\n', helpers)}}
            private void F1000(IRandomNumberGenerator own) => creator.Create(1, own);

            private static object? Rest()
            {
            """);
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

    private static async Task ShouldReportMarkedLinesAsync(string body, bool compiles = true)
    {
        var lines = Source(body).Split('\n');
        var expected = Enumerable.Range(0, lines.Length).Where(line => lines[line].Contains("/*!*/", StringComparison.Ordinal));

        var diagnostics = await AnalyzeAsync(body, compiles);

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
            private partial object CreatePartially(IRandomNumberGenerator own);
            private partial object CreatePartially(IRandomNumberGenerator own) => creator.Create(1, own);
            private object CreateThrough(IRandomNumberGenerator own) => CreateWith(own);
            private object DrawAndCreate(IRandomNumberGenerator drawn, IRandomNumberGenerator own) => (drawn.NextDouble(), creator.Create(1, own));
        }
        """.ReplaceLineEndings("\n");

    private static async Task<ImmutableArray<Diagnostic>> AnalyzeAsync(string body, bool compiles = true)
    {
        var compilation = CSharpCompilation.Create(
            "GeneratorReuseAnalyzerTest",
            [CSharpSyntaxTree.ParseText(Source(body), new CSharpParseOptions(LanguageVersion.Preview))],
            References,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));

        compilation.GetDiagnostics().Any(static diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).ShouldBe(!compiles);
        var diagnostics = await compilation.WithAnalyzers([new GeneratorReuseAnalyzer()]).GetAnalyzerDiagnosticsAsync(TestContext.Current.CancellationToken);
        diagnostics.ShouldNotContain(static diagnostic => diagnostic.Id == "AD0001");
        return [.. diagnostics.Where(static diagnostic => !diagnostic.IsSuppressed)];
    }
}
