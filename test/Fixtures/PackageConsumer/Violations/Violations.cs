using HEAL.HeuristicLib;
using HEAL.HeuristicLib.Execution;

namespace PackageConsumer;

public sealed class Node : IExecutionNode;

public sealed class Leaf : IConfigurationNode<Node>
{
    public Node CreateExecutionNode(ResolutionScope scope) => new();
}

/// <summary>Each line that ends with a rule ID must report that rule, and no other line may report anything.</summary>
public sealed class Wrapper(Leaf child) : IConfigurationNode<Node>
{
    private int calls;

    public int Builds { get; set; }
    public int Shift { get; set; }

    public static explicit operator Leaf(Wrapper wrapper) => wrapper.Child;

    public Leaf Child { get; } = child;

    public Node CreateExecutionNode(ResolutionScope scope)
    {
        (
            Builds, // HLib0003
            (Shift, _) // HLib0003
        ) = (1, (2, 3));
        (Builds) = 1; // HLib0003
        Shift >>>= 1; // HLib0003
        this!.Builds++; // HLib0003
        ((Wrapper)this).Shift = 2; // HLib0003
        Interlocked.Increment(ref calls); // HLib0003
        _ = Volatile.Read(ref calls);

        _ = new Wrapper(Child) { Builds = 1, Shift = 2 };
        _ = ((Leaf)this).CreateExecutionNode(scope); // HLib0001
        return Child.CreateExecutionNode(scope); // HLib0001
    }

    public Node Rebuild(ResolutionScope scope) => this!.CreateExecutionNode(scope);
}

public sealed record Schedule(
    ValueArray<int> Rounds,
    IReadOnlyList<int> Sizes // HLib0007
) : IConfigurationNode
{
    public static IReadOnlyList<IParameter> Parameters { get; } =
    [
        new SettingParameter<Schedule, ValueArray<int>>(nameof(Rounds),
            static owner => owner.Rounds, static (owner, value) => owner with { Rounds = value }),
        new SettingParameter<Schedule, IReadOnlyList<int>>(nameof(Sizes),
            static owner => owner.Sizes, static (owner, value) => owner with { Sizes = value })
    ];

    public IReadOnlyList<IParameter> GetParameters() => Parameters;
}

public sealed class Steps(IMutationExecutor<int> mutator)
{
    public void Run(IReadOnlyList<int> parents, IRandomNumberGenerator random)
    {
        mutator.Mutate(parents, random.Fork("First"));
        mutator.Mutate(parents, random);
        mutator.Mutate(parents, random); // HLib0008
    }
}
