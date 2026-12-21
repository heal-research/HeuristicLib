namespace HEAL.HeuristicLib.Configuration;

/// <summary>Describes the values a parameter accepts without requiring the declaring assembly.</summary>
public abstract record ParameterShape
{
    private ParameterShape() { }

    public sealed record Boolean : ParameterShape;
    public sealed record Integer : ParameterShape;
    public sealed record Real : ParameterShape;
    public sealed record Decimal : ParameterShape;
    public sealed record Text : ParameterShape;

    /// <summary>A configuration slot. The catalog's slot queries find the candidates that fit it.</summary>
    public sealed record Configuration : ParameterShape;

    /// <summary>Named alternatives, each with its own value shape.</summary>
    public sealed record Choice(ValueMap<string, ParameterShape> Alternatives) : ParameterShape;

    /// <summary>One of the listed names.</summary>
    public sealed record Enumeration(ValueArray<string> Choices) : ParameterShape;

    public sealed record Sequence(ParameterShape Element) : ParameterShape;
    public sealed record Object(ValueMap<string, ParameterShape> Fields) : ParameterShape;

    /// <summary>The available metadata does not determine the shape.</summary>
    public sealed record Unknown : ParameterShape;

    /// <summary>A value supplied at runtime by the host.</summary>
    public sealed record Runtime : ParameterShape;
}
