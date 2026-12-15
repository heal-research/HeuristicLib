using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Operators.Creators;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.Random;
using HEAL.HeuristicLib.SearchSpaces;

namespace HEAL.HeuristicLib.Encodings.Permutations;

/// <summary>Cycles through predefined permutations, or samples them uniformly with replacement.</summary>
/// <remarks>The cursor belongs to the execution. Independent runs start at the first permutation.</remarks>
public sealed record PredefinedPermutationCreator : Creator<Permutation>
{
    public ValueArray<Permutation> PredefinedPermutations { get; init; } = [];
    public bool WithRandom { get; init; }

    public PredefinedPermutationCreator(IReadOnlyList<Permutation> predefinedPermutations)
    {
        PredefinedPermutations = predefinedPermutations.ToValueArray();
    }

    public static Parameter<PredefinedPermutationCreator, ValueArray<Permutation>> PredefinedPermutationsParameter { get; } =
        new(nameof(PredefinedPermutations), static creator => creator.PredefinedPermutations, static (creator, value) => creator with { PredefinedPermutations = value });
    public static Parameter<PredefinedPermutationCreator, bool> WithRandomParameter { get; } =
        new(nameof(WithRandom), static creator => creator.WithRandom, static (creator, value) => creator with { WithRandom = value });
    public static IReadOnlyList<IParameter> Parameters { get; } = [PredefinedPermutationsParameter, WithRandomParameter];
    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    protected override void Validate(ValidationContext context)
    {
        base.Validate(context);
        context.Require(PredefinedPermutations.Count > 0, PredefinedPermutationsParameter, "must contain at least one permutation");
        if (context.SearchSpace is ISearchSpace<Permutation> searchSpace)
            foreach (var permutation in PredefinedPermutations)
                context.Require(searchSpace.Contains(permutation), PredefinedPermutationsParameter, "must contain only permutations in the search space");
    }

    protected override ICreationExecutor<Permutation> CreateExecutor<TSearchState>(
        ResolutionScope<Permutation, ISearchSpace<Permutation>, IProblem<Permutation, ISearchSpace<Permutation>>, TSearchState> scope) =>
        new Executor(PredefinedPermutations, WithRandom);

    private sealed class Executor(ValueArray<Permutation> permutations, bool withRandom) : CreationExecutor<Permutation>
    {
        private int index;
        public override IReadOnlyList<Permutation> Create(int count, IRandomNumberGenerator random)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(count);
            var result = new Permutation[count];
            for (var i = 0; i < count; i++)
            {
                result[i] = permutations[withRandom ? random.NextInt(permutations.Count) : index];
                if (!withRandom)
                    index = (index + 1) % permutations.Count;
            }
            return result;
        }
    }
}
