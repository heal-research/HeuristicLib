using HEAL.HeuristicLib;
using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;

namespace PackageConsumer;

/// <summary>Without the analyzers package, a consumer declares its parameters by hand.</summary>
[Configuration("sample.offset")]
public sealed record Offset(double Amount) : IConfigurationNode<IAdaptation>
{
    public static SettingParameter<Offset, double> AmountParameter { get; } =
        new(nameof(Amount), static owner => owner.Amount, static (owner, value) => owner with { Amount = value });

    public static IReadOnlyList<IParameter> Parameters { get; } = [AmountParameter];

    public IReadOnlyList<IParameter> GetParameters() => Parameters;

    public IAdaptation CreateExecutionNode(ResolutionScope scope) => new AdaptedOffset { Offset = Amount };
}
