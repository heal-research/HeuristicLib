using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.Tests.Consumer;

/// <summary>A generated leaf. Its one setting reaches the constructor.</summary>
[Configuration("Consumer.AnnotatedOffset")]
public sealed partial record AnnotatedOffset : IConfigurationNode<IAdaptation>
{
    public AnnotatedOffset(double offset)
    {
        Offset = offset;
    }

    [Parameter]
    public double Offset { get; init; }

    public IAdaptation CreateExecutionNode(ResolutionScope scope) => new AdaptedOffset { Offset = Offset };
}

/// <summary>A leaf whose property replaces null with a default, which only its own descriptor can state.</summary>
[Configuration("Consumer.AnnotatedLabel")]
public sealed partial record AnnotatedLabel : IConfigurationNode
{
    [Parameter]
    public string Text { get; init => field = value ?? "none"; } = "first";

    public static Parameter<AnnotatedLabel, string> TextParameter { get; } =
        new(nameof(Text), static label => label.Text, static (label, value) => label with { Text = value }) { IsNullable = true };
}

/// <summary>Reads its parameters in a static initializer, before the generated descriptor exists.</summary>
public sealed partial record EagerLabel : IConfigurationNode
{
    [Parameter]
    public int Size { get; init; }

    [Parameter]
    public string Text { get; init; } = "";

    public static Parameter<EagerLabel, string> TextParameter { get; } =
        new(nameof(Text), static label => label.Text, static (label, value) => label with { Text = value });

    public static int Count { get; } = CountParameters();

    private static int CountParameters() => Parameters.Count;
}

/// <summary>A generated composite with an interface slot and a concrete slot, which can hold the same offset.</summary>
/// <remarks>It covers constructor arguments, required members, initializer defaults and nullable settings.</remarks>
[Configuration("Consumer.AnnotatedChain")]
public sealed partial record AnnotatedChain : IConfigurationNode<IAdaptation>
{
    public AnnotatedChain(IConfigurationNode<IAdaptation> first, int rounds)
    {
        First = first;
        Rounds = rounds;
    }

    [Parameter]
    public IConfigurationNode<IAdaptation> First { get; init; }

    /// <summary>How often the second adaptation follows the first.</summary>
    [Parameter]
    public int Rounds { get; init; }

    [Parameter]
    public required AnnotatedOffset Second { get; init; }

    /// <summary>The share of the chained change added to the base value.</summary>
    [Parameter]
    public required double Weight { get; init; }

    [Parameter]
    public bool Enabled { get; init; } = true;

    /// <summary>The largest result, or none when null.</summary>
    [Parameter]
    public double? Limit { get; init; } = 100.0;

    /// <summary>The decimal digits to round the result to, or none when null.</summary>
    [Parameter]
    public int? Digits { get; init; }

    public IAdaptation CreateExecutionNode(ResolutionScope scope)
    {
        throw new NotSupportedException("Only its construction is under test.");
    }
}
