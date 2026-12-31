using HEAL.HeuristicLib.Composition;
using HEAL.HeuristicLib.Evolutionary;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.RealVectors;

namespace HEAL.HeuristicLib.Tests.Docs.Fundamentals;

/// <summary>
/// Keeps the overview table of the operator composition page true: every mark has a composition here that compiles, and
/// every composition here has a mark.
/// </summary>
public sealed class CompositionOverviewDocumentationSpecs
{
    private const string Supported = "✓";
    private const string NamesASecondOperator = "(✓)";

    private static readonly IOperator<Creation, RealVector> Creator = new UniformDistributedCreator();
    private static readonly IOperator<Crossover, RealVector> Crossover = new DiscreteCrossover();
    private static readonly IOperator<Mutation, RealVector> Mutator = new GaussianMutator(1.0, 0.1);
    private static readonly IOperator<Refinement, RealVector> Refiner = Mutator.AsRefiner();
    private static readonly IOperator<Evaluation, RealVector> Evaluator = new ProblemEvaluator<RealVector>();
    private static readonly IOperator<Selection, RealVector> Selector = new RandomSelector<RealVector>();
    private static readonly IOperator<Replacement, RealVector> Replacer = Selector.AsReplacer(previousPopulationCompetes: true);
    private static readonly IOperator<Interception<PopulationState<RealVector>>, RealVector> Interceptor = new NoChangeOperator<Interception<PopulationState<RealVector>>, RealVector>();
    private static readonly IOperator<Termination, RealVector> Terminator = new NeverTerminator<RealVector>();

    private static readonly ITrigger EveryTenth = Trigger.EveryNthIteration(10);
    private static readonly ICandidateCondition<RealVector> Condition = new OutsideSearchSpaceCondition<RealVector>();

    // The second list holds the compositions that name another operator. Conversions are listed by the role they start from.
    private static readonly Dictionary<string, (Entry[] Alone, Entry[] WithAnother)> Compositions = new()
    {
        ["ChoosePerItemOperator"] = (
            [
                Of(Creator, ChoosePerItemOperator.Create(Creator, Creator)),
                Of(Crossover, ChoosePerItemOperator.Create(Crossover, Crossover)),
                Of(Mutator, ChoosePerItemOperator.Create(Mutator, Mutator)),
                Of(Refiner, ChoosePerItemOperator.Create(Refiner, Refiner)),
                Of(Evaluator, ChoosePerItemOperator.Create(Evaluator, Evaluator))
            ], []),
        ["ChoosePerInvocationOperator"] = (ForEveryRole(new ChoosePerInvocation()), []),
        ["CycleWith"] = (ForEveryRole(new Cycle()), []),
        ["AppliedAtRate"] = (
            [
                Of(Crossover, Crossover.AppliedAtRate(0.5)),
                Of(Mutator, Mutator.AppliedAtRate(0.5)),
                Of(Refiner, Refiner.AppliedAtRate(0.5)),
                Of(Interceptor, Interceptor.AppliedAtRate(0.5))
            ], []),
        ["AppliedWhen"] = (
            [
                Of(Crossover, Crossover.AppliedWhen(EveryTenth)),
                Of(Mutator, Mutator.AppliedWhen(EveryTenth)),
                Of(Refiner, Refiner.AppliedWhen(EveryTenth)),
                Of(Interceptor, Interceptor.AppliedWhen(EveryTenth)),
                Of(Terminator, Terminator.AppliedWhen(EveryTenth))
            ],
            [
                Of(Creator, Creator.AppliedWhen(EveryTenth, otherwise: Creator)),
                Of(Evaluator, Evaluator.AppliedWhen(EveryTenth, otherwise: Evaluator)),
                Of(Selector, Selector.AppliedWhen(EveryTenth, otherwise: Selector)),
                Of(Replacer, Replacer.AppliedWhen(EveryTenth, otherwise: Replacer))
            ]),
        ["AppliedIf"] = (
            [Of(Mutator, Mutator.AppliedIf(Condition)), Of(Refiner, Refiner.AppliedIf(Condition))],
            [Of(Evaluator, Evaluator.AppliedIf(Condition, otherwise: Evaluator))]),
        ["Then"] = ([Of(Mutator, Mutator.Then(Mutator)), Of(Refiner, Refiner.Then(Refiner)), Of(Interceptor, Interceptor.Then(Interceptor))], []),
        ["AsIterated"] = ([Of(Mutator, Mutator.AsIterated(2)), Of(Refiner, Refiner.AsIterated(2)), Of(Interceptor, Interceptor.AsIterated(2))], []),
        ["TransformWith(mutator)"] = (
            [
                Of(Creator, Creator.TransformWith(Mutator)), Of(Crossover, Crossover.TransformWith(Mutator)),
                Of(Mutator, Mutator.TransformWith(Mutator)), Of(Refiner, Refiner.TransformWith(Mutator))
            ], []),
        ["TransformWith(refiner)"] = (
            [
                Of(Creator, Creator.TransformWith(Refiner)), Of(Crossover, Crossover.TransformWith(Refiner)),
                Of(Mutator, Mutator.TransformWith(Refiner)), Of(Refiner, Refiner.TransformWith(Refiner))
            ], []),
        ["BestOf"] = ([Of(Creator, Creator.BestOf(2)), Of(Crossover, Crossover.BestOf(2)), Of(Mutator, Mutator.BestOf(2)), Of(Refiner, Refiner.BestOf(2))], []),
        ["CheckedForImprovement"] = ([Of(Mutator, Mutator.CheckedForImprovement()), Of(Refiner, Refiner.CheckedForImprovement())], []),
        ["AsMutator"] = (
            [Converted(Creator, Creator.AsMutator()), Converted(Refiner, Refiner.AsMutator())],
            [Converted(Crossover, Crossover.AsMutator(Creator))]),
        ["AsRefiner"] = ([Converted(Mutator, Mutator.AsRefiner())], []),
        ["AsReplacer"] = ([Converted(Selector, Selector.AsReplacer(previousPopulationCompetes: false))], []),
        ["Retry"] = (ForEveryRole(new Retried()), []),
        ["Named"] = (ForEveryRole(new WithName()), []),
        ["Counted"] = (ForEveryRole(new CountedAndTimed()), [])
    };

    [Fact]
    public void TheOverviewTableMarksWhatEachRoleSupports()
    {
        var (roles, rows) = ReadTable();

        roles.ShouldBe(["Creator", "Crossover", "Mutator", "Refiner", "Evaluator", "Selector", "Replacer", "Interceptor", "Terminator"]);
        rows.Keys.ShouldBe(Compositions.Keys, ignoreOrder: true);
        foreach (var (helper, (alone, withAnother)) in Compositions)
        {
            rows[helper].ShouldBe(roles.Select(role => Mark(role, alone, withAnother)), helper);
        }
    }

    private static string Mark(string role, Entry[] alone, Entry[] withAnother)
    {
        if (alone.Contains(new Entry(role)))
            return Supported;
        return withAnother.Contains(new Entry(role)) ? NamesASecondOperator : "";
    }

    private static (string[] Roles, Dictionary<string, string[]> Rows) ReadTable()
    {
        var path = Path.Combine(FigureData.RepositoryRoot(), "docs", "guide", "fundamentals", "operator-composition.md");
        var table = File.ReadLines(path)
            .SkipWhile(line => !line.Contains("hl-role-matrix"))
            .TakeWhile(line => line != "</div>")
            .Where(line => line.StartsWith('|'))
            .Select(line => line.Split('|')[1..^1].Select(cell => cell.Trim()).ToArray())
            .ToArray();
        // The second line separates the header. The first code span of a row names its helper.
        return (table[0][1..], table[2..].ToDictionary(cells => cells[0].Split('`')[1], cells => cells[1..]));
    }

    // Both arguments have the same operation, so a composition that changes the role does not compile.
    private static Entry Of<TOperation>(IOperator<TOperation, RealVector> source, IOperator<TOperation, RealVector> composition)
        where TOperation : IOperation<TOperation>
    {
        return Converted(source, composition);
    }

    private static Entry Converted(IOperator source, IOperator composition)
    {
        composition.ShouldNotBe(source);
        var role = source switch
        {
            IOperator<Creation, RealVector> => "Creator",
            IOperator<Crossover, RealVector> => "Crossover",
            IOperator<Mutation, RealVector> => "Mutator",
            IOperator<Refinement, RealVector> => "Refiner",
            IOperator<Evaluation, RealVector> => "Evaluator",
            IOperator<Selection, RealVector> => "Selector",
            IOperator<Replacement, RealVector> => "Replacer",
            IOperator<Interception<PopulationState<RealVector>>, RealVector> => "Interceptor",
            IOperator<Termination, RealVector> => "Terminator",
            _ => throw new InvalidOperationException($"{source} has no role in the table.")
        };
        return new Entry(role);
    }

    private static Entry[] ForEveryRole(IComposition composition)
    {
        return
        [
            Of(Creator, composition.Apply(Creator)),
            Of(Crossover, composition.Apply(Crossover)),
            Of(Mutator, composition.Apply(Mutator)),
            Of(Refiner, composition.Apply(Refiner)),
            Of(Evaluator, composition.Apply(Evaluator)),
            Of(Selector, composition.Apply(Selector)),
            Of(Replacer, composition.Apply(Replacer)),
            Of(Interceptor, composition.Apply(Interceptor)),
            Of(Terminator, composition.Apply(Terminator))
        ];
    }

    private sealed record Entry(string Role);

    // A composition without a constraint on the operation, which the compiler checks here once for all roles.
    private interface IComposition
    {
        IOperator<TOperation, RealVector> Apply<TOperation>(IOperator<TOperation, RealVector> source) where TOperation : IOperation<TOperation>;
    }

    private sealed class ChoosePerInvocation : IComposition
    {
        public IOperator<TOperation, RealVector> Apply<TOperation>(IOperator<TOperation, RealVector> source) where TOperation : IOperation<TOperation> =>
            ChoosePerInvocationOperator.Create(source, source);
    }

    private sealed class Cycle : IComposition
    {
        public IOperator<TOperation, RealVector> Apply<TOperation>(IOperator<TOperation, RealVector> source) where TOperation : IOperation<TOperation> =>
            source.CycleWith(source);
    }

    private sealed class Retried : IComposition
    {
        public IOperator<TOperation, RealVector> Apply<TOperation>(IOperator<TOperation, RealVector> source) where TOperation : IOperation<TOperation> =>
            source.Retry(3);
    }

    private sealed class WithName : IComposition
    {
        public IOperator<TOperation, RealVector> Apply<TOperation>(IOperator<TOperation, RealVector> source) where TOperation : IOperation<TOperation> =>
            source.Named("name");
    }

    private sealed class CountedAndTimed : IComposition
    {
        public IOperator<TOperation, RealVector> Apply<TOperation>(IOperator<TOperation, RealVector> source) where TOperation : IOperation<TOperation> =>
            source.Counted(new Counter()).Timed(new Duration());
    }
}
