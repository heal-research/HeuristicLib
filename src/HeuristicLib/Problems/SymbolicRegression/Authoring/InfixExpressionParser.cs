using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Runtime.CompilerServices;
using Parlot;
using Parlot.Fluent;
using static HEAL.HeuristicLib.SymbolicRegression.ExpressionDraft;

namespace HEAL.HeuristicLib.SymbolicRegression;

public enum NumericLiteralInterpretation
{
    /// <summary>Creates constants from unmarked numeric literals.</summary>
    Fixed,

    /// <summary>Creates unnamed parameters from unmarked numeric literals.</summary>
    Evolvable
}

/// <summary>
/// Parses mathematical infix notation into immutable symbolic expressions.
/// </summary>
/// <remarks>
/// Numeric literals use the requested <see cref="NumericLiteralInterpretation"/>. The explicit
/// <c>fixed(value)</c> and <c>param(value)</c> forms override that interpretation. All uses of <c>param(name, value)</c>
/// share one value, so they must state the same one. <c>fixed(name, value)</c> is a constant with a display name. Within
/// these forms, <c>int(value)</c> is an integer and <c>fixed(true)</c> a truth value.
/// The functions of <see cref="Symbols"/> except <see cref="Symbols.Gaussian"/> can be read by name, as in
/// <c>floorDivide(x, y)</c>. Any other function needs a search space that contains it. The values of the parameters
/// inside a function made by <c>Symbols.Define</c> follow its arguments, as in
/// <c>scaled(x, param(slope, 0.5))</c>. A value with a marker must state the name and type of its parameter.
/// Identifiers containing punctuation, whitespace, or reserved names can be enclosed in backticks;
/// a backtick within a quoted identifier is escaped by doubling it. A quoted function name always means a function of the
/// search space that is not built in, also if it equals the name of a built-in one.
/// Powers follow Python's precedence: <c>-x^2</c> means <c>-(x^2)</c>, <c>x^y^z</c> means <c>x^(y^z)</c>, and an exponent
/// may carry a sign, so <c>2^-x^2</c> means <c>2^(-(x^2))</c>.
/// Elements and segments of arrays look as in C#: <c>x[3]</c>, <c>x[^1]</c>, <c>x[10..20]</c> and <c>x[10..]</c>.
/// Parsing with a search space binds variables, constants, and operations to the
/// matching symbols from that search space.
/// </remarks>
public static class InfixExpressionParser
{
    private static readonly Parser<SyntaxNode> Parser = CreateParser();

    public static ExpressionDraft ParseDraft(string text, NumericLiteralInterpretation numericLiterals = NumericLiteralInterpretation.Fixed)
    {
        if (TryParseDraft(text, symbols: null, out var draft, out var failure, numericLiterals))
            return draft;

        throw new FormatException(failure);
    }

    public static bool TryParseDraft(string text, [NotNullWhen(true)] out ExpressionDraft? draft, NumericLiteralInterpretation numericLiterals = NumericLiteralInterpretation.Fixed)
    {
        return TryParseDraft(text, symbols: null, out draft, out _, numericLiterals);
    }

    public static ExpressionTree Parse(string text, NumericLiteralInterpretation numericLiterals = NumericLiteralInterpretation.Fixed)
    {
        if (TryParse(text, searchSpace: null, out var expression, out var failure, numericLiterals))
            return expression;

        throw new FormatException(failure);
    }

    public static ExpressionTree Parse(string text, ExpressionTreeSearchSpace searchSpace, NumericLiteralInterpretation numericLiterals = NumericLiteralInterpretation.Fixed)
    {
        if (TryParse(text, searchSpace, out var expression, out var failure, numericLiterals))
            return expression;

        throw new FormatException(failure);
    }

    public static bool TryParse(string text, [NotNullWhen(true)] out ExpressionTree? expression, NumericLiteralInterpretation numericLiterals = NumericLiteralInterpretation.Fixed)
    {
        return TryParse(text, searchSpace: null, out expression, out _, numericLiterals);
    }

    public static bool TryParse(string text, ExpressionTreeSearchSpace searchSpace, [NotNullWhen(true)] out ExpressionTree? expression, NumericLiteralInterpretation numericLiterals = NumericLiteralInterpretation.Fixed)
    {
        return TryParse(text, searchSpace, out expression, out _, numericLiterals);
    }

    private static void ValidateNumericLiteralInterpretation(NumericLiteralInterpretation numericLiterals)
    {
        if (numericLiterals < NumericLiteralInterpretation.Fixed || numericLiterals > NumericLiteralInterpretation.Evolvable)
            throw new ArgumentOutOfRangeException(nameof(numericLiterals));
    }

    private static Parser<SyntaxNode> CreateParser()
    {
        var expression = Deferred<SyntaxNode>();
        var openParenthesis = Terms.Char('(');
        var closeParenthesis = Terms.Char(')');
        var comma = Terms.Char(',');

        var number = Terms.Number<double>(NumberOptions.Float).Then<SyntaxNode>(static value => new NumberSyntax(value));
        var identifier = Terms.Identifier().Then(static value => new ParsedName(value.ToString(), WasQuoted: false));
        var escapedBacktick = Literals.Text("``").Then(static _ => "`");
        var quotedCharacter = escapedBacktick.Or(
            Literals.Pattern(static character => character != '`', 1, 1).Then(static value => value.ToString()));
        var quotedIdentifier = Terms.Char('`')
            .SkipAnd(ZeroOrMany(quotedCharacter))
            .AndSkip(Literals.Char('`'))
            .Then(static characters => new ParsedName(string.Concat(characters), WasQuoted: true));
        var name = identifier.Or(quotedIdentifier);

        var arguments = Separated(comma, expression);
        var function = name
            .And(openParenthesis.SkipAnd(arguments).AndSkip(closeParenthesis))
            .Then<SyntaxNode>(static value => new FunctionSyntax(value.Item1.Value, value.Item1.WasQuoted, value.Item2.ToValueArray()));
        var group = Between(openParenthesis, expression, closeParenthesis);
        var variable = name.Then<SyntaxNode>(static value => new IdentifierSyntax(value.Value, value.WasQuoted));
        var primary = function.Or(number).Or(group).Or(variable);

        var position = Optional(Terms.Char('^')).And(Terms.Number<int>(NumberOptions.None))
            .Then(static value => new Index(value.Item2, value.Item1.HasValue));
        var segment = Optional(position).AndSkip(Terms.Text("..")).And(Optional(position))
            .Then<Func<SyntaxNode, SyntaxNode>>(static value =>
            {
                var range = new Range(value.Item1.HasValue ? value.Item1.Value : Index.Start, value.Item2.HasValue ? value.Item2.Value : Index.End);
                return array => new SegmentSyntax(array, range);
            });
        var element = position.Then<Func<SyntaxNode, SyntaxNode>>(static value => array => new ElementSyntax(array, value));
        var selection = primary
            .And(ZeroOrMany(Between(Terms.Char('['), segment.Or(element), Terms.Char(']'))))
            .Then(static value => value.Item2.Aggregate(value.Item1, static (array, select) => select(array)));

        // The exponent is a signed power, which makes the operator right associative and lets a sign follow it.
        var unary = Deferred<SyntaxNode>();
        var power = selection
            .And(Optional(Terms.Char('^').SkipAnd(unary)))
            .Then<SyntaxNode>(static value => value.Item2.HasValue ? new BinarySyntax(BinaryOperator.Power, value.Item1, value.Item2.Value) : value.Item1);
        unary.Parser = power.Unary(
            (Terms.Char('+'), static value => value),
            (Terms.Char('-'), static value => new UnarySyntax(value)));
        var multiplicative = unary.LeftAssociative(
            (Terms.Char('*'), static (left, right) => new BinarySyntax(BinaryOperator.Multiply, left, right)),
            (Terms.Char('/'), static (left, right) => new BinarySyntax(BinaryOperator.Divide, left, right)));
        var additive = multiplicative.LeftAssociative(
            (Terms.Char('+'), static (left, right) => new BinarySyntax(BinaryOperator.Add, left, right)),
            (Terms.Char('-'), static (left, right) => new BinarySyntax(BinaryOperator.Subtract, left, right)));

        expression.Parser = additive;
        // A separate end check reports a trailing error after the parsed expression, not at the start of the input.
        return expression
            .ElseError("Expected an expression.")
            .AndSkip(Always().Eof().ElseError("Unexpected token."));
    }

    private static SyntaxNode ParseSyntax(string text) => Parser.Parse(text)!;

    private static bool TryParse(string text, ExpressionTreeSearchSpace? searchSpace, [NotNullWhen(true)] out ExpressionTree? expression, out string failure, NumericLiteralInterpretation numericLiterals)
    {
        if (!TryParseDraft(text, searchSpace?.Symbols, out var draft, out failure, numericLiterals))
        {
            expression = null;
            return false;
        }

        try
        {
            expression = searchSpace is null ? draft.Build() : draft.Build(searchSpace);
            if (searchSpace is not null && !searchSpace.Contains(expression))
            {
                expression = null;
                failure = "The infix expression exceeds the supplied search-space constraints.";
                return false;
            }

            return true;
        }
        catch (InvalidOperationException exception)
        {
            expression = null;
            failure = $"The infix expression could not be bound: {exception.Message}";
            return false;
        }
    }

    private static bool TryParseDraft(string text, IReadOnlyList<Symbol>? symbols, [NotNullWhen(true)] out ExpressionDraft? draft, out string failure, NumericLiteralInterpretation numericLiterals)
    {
        ValidateNumericLiteralInterpretation(numericLiterals);
        try
        {
            draft = Bind(ParseSyntax(text), symbols, numericLiterals);
            failure = string.Empty;
            return true;
        }
        catch (ParseException exception)
        {
            draft = null;
            failure = $"Invalid infix expression at line {exception.Position.Line}, column {exception.Position.Column}: {exception.Message}";
            return false;
        }
        catch (InvalidOperationException exception)
        {
            draft = null;
            failure = $"The infix expression could not be bound: {exception.Message}";
            return false;
        }
    }

    private static ExpressionDraft Bind(SyntaxNode syntax, IReadOnlyList<Symbol>? symbols, NumericLiteralInterpretation numericLiterals)
    {
        // The parser reads a sum of any length in a loop, but the result is nested as deeply as the sum is long.
        if (!RuntimeHelpers.TryEnsureSufficientExecutionStack())
            throw new InvalidOperationException("The expression is nested too deeply.");

        return syntax switch
        {
            NumberSyntax number => BindNumericLiteral(number.Value, numericLiterals),
            IdentifierSyntax identifier => BindIdentifier(identifier, symbols, numericLiterals),
            UnarySyntax unary when TryGetSignedNumber(unary, out var value) => BindNumericLiteral(value, numericLiterals),
            UnarySyntax unary => Negate(Bind(unary.Operand, symbols, numericLiterals)),
            BinarySyntax binary => BindBinary(binary, symbols, numericLiterals),
            FunctionSyntax function => BindFunction(function, symbols, numericLiterals),
            ElementSyntax element when Symbols.Element.IsValidValue(element.Position) => Bind(element.Array, symbols, numericLiterals)[element.Position],
            ElementSyntax => throw new InvalidOperationException("The position ^0 lies behind the last element. The last one is ^1."),
            SegmentSyntax segment when Symbols.Segment.IsValidValue(segment.Positions) => Bind(segment.Array, symbols, numericLiterals)[segment.Positions],
            SegmentSyntax segment => throw new InvalidOperationException($"The segment [{segment.Positions}] has no element."),
            _ => throw new InvalidOperationException($"Unsupported infix syntax node '{syntax.GetType().Name}'.")
        };
    }

    private static ExpressionDraft BindNumericLiteral(double value, NumericLiteralInterpretation interpretation) =>
        interpretation switch
        {
            NumericLiteralInterpretation.Fixed => Constant(value),
            NumericLiteralInterpretation.Evolvable => CreateParameter(name: null, new NumberLiteral(value, IsInteger: false)),
            _ => throw new ArgumentOutOfRangeException(nameof(interpretation))
        };

    private static ExpressionDraft BindIdentifier(IdentifierSyntax identifier, IReadOnlyList<Symbol>? symbols, NumericLiteralInterpretation numericLiterals)
    {
        if (!identifier.WasQuoted && TryGetSpecialNumber(identifier.Name, out var value))
            return BindNumericLiteral(value, numericLiterals);

        ThrowIfBlank(identifier.Name);
        if (symbols is null)
            return Variable(identifier.Name);

        var fixedConstants = symbols
            .OfType<ConstantSymbol>()
            .Where(symbol => string.Equals(symbol.Name, identifier.Name, StringComparison.Ordinal))
            .ToArray();
        var variableSymbols = symbols
            .OfType<VariableSymbol>()
            .Where(symbol => symbol.Variables.Contains(identifier.Name, StringComparer.Ordinal))
            .ToArray();

        if (fixedConstants.Length + variableSymbols.Length > 1)
            throw new InvalidOperationException($"Identifier '{identifier.Name}' is ambiguous in the supplied search space.");
        if (fixedConstants.Length == 1)
            return new ConstantDraft(fixedConstants[0]);
        if (variableSymbols.Length == 1)
            return Variable(identifier.Name, variableSymbols[0]);

        return Variable(identifier.Name);
    }

    private static ExpressionDraft BindBinary(BinarySyntax binary, IReadOnlyList<Symbol>? symbols, NumericLiteralInterpretation numericLiterals)
    {
        var left = Bind(binary.Left, symbols, numericLiterals);
        var right = Bind(binary.Right, symbols, numericLiterals);
        return binary.Operator switch
        {
            BinaryOperator.Add => Add(left, right),
            BinaryOperator.Subtract => Subtract(left, right),
            BinaryOperator.Multiply => Multiply(left, right),
            BinaryOperator.Divide => Divide(left, right),
            BinaryOperator.Power => Power(left, right),
            _ => throw new InvalidOperationException($"Unsupported binary operator '{binary.Operator}'.")
        };
    }

    private static ExpressionDraft BindFunction(FunctionSyntax function, IReadOnlyList<Symbol>? symbols, NumericLiteralInterpretation numericLiterals)
    {
        if (!function.WasQuoted && function.Name.Equals("fixed", StringComparison.OrdinalIgnoreCase))
            return BindFixedValue(function);
        if (!function.WasQuoted && function.Name.Equals("param", StringComparison.OrdinalIgnoreCase))
            return BindParameter(function);

        if (!function.WasQuoted && Symbols.FindBuiltIn(function.Name) is FunctionSymbol builtIn)
        {
            if (function.Arguments.Count != builtIn.Arity)
                throw new InvalidOperationException($"The built-in function '{function.Name}' does not take {function.Arguments.Count} arguments. Write the name of a function of your own in backticks.");

            return Apply(builtIn, [.. function.Arguments.Select(argument => Bind(argument, symbols, numericLiterals))]);
        }

        var functions = symbols?
            .OfType<FunctionSymbol>()
            .Where(symbol => !Symbols.IsBuiltIn(symbol))
            .Where(symbol => string.Equals(symbol.Name, function.Name, StringComparison.Ordinal))
            .Where(symbol => function.Arguments.Count == symbol.Arity || function.Arguments.Count == symbol.Arity + symbol.LocalParameters.Count)
            .ToArray() ?? [];
        if (functions.Length > 1)
            throw new InvalidOperationException($"Function '{function.Name}' with arity {function.Arguments.Count} is ambiguous in the supplied search space.");

        if (functions.Length == 0)
        {
            throw new InvalidOperationException(symbols is null
                ? $"Unknown function '{function.Name}'."
                : $"Function '{function.Name}' with arity {function.Arguments.Count} is not available in the supplied search space.");
        }

        var symbol = functions[0];
        var children = function.Arguments.Take(symbol.Arity).Select(argument => Bind(argument, symbols, numericLiterals)).ToValueArray();
        return new FunctionDraft(symbol, children, BindLocalValues(symbol, function.Arguments.Skip(symbol.Arity)));
    }

    private static ExpressionDraft BindFixedValue(FunctionSyntax function)
    {
        var (name, value) = SplitName(function);
        if (value is IdentifierSyntax { WasQuoted: false } identifier && bool.TryParse(identifier.Name, out var flag))
            return Constant(flag, name);
        if (!TryGetLiteral(value, out var literal))
            throw new InvalidOperationException($"Function '{function.Name}' requires a numeric literal or a truth value, optionally after a name.");

        return literal.IsInteger ? Constant((int)literal.Value, name) : Constant(literal.Value, name);
    }

    private static ExpressionDraft BindParameter(FunctionSyntax function)
    {
        var (name, literal) = ReadParameter(function);
        return CreateParameter(name, literal);
    }

    private static (string? Name, NumberLiteral Literal) ReadParameter(FunctionSyntax function)
    {
        var (name, value) = SplitName(function);
        return TryGetLiteral(value, out var literal)
            ? (name, literal)
            : throw new InvalidOperationException($"Function '{function.Name}' requires a numeric literal, optionally after a name.");
    }

    /// <summary>Returns the arguments of <c>marker(value)</c> or <c>marker(name, value)</c>.</summary>
    private static (string? Name, SyntaxNode Value) SplitName(FunctionSyntax marker)
    {
        if (marker.Arguments.Count == 1)
            return (null, marker.Arguments[0]);
        if (marker.Arguments.Count != 2 || marker.Arguments[0] is not IdentifierSyntax name)
            throw new InvalidOperationException($"Function '{marker.Name}' requires a value, or a name and a value.");

        ThrowIfBlank(name.Name);
        return (name.Name, marker.Arguments[1]);
    }

    private static void ThrowIfBlank(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new InvalidOperationException("A name must not be blank.");
    }

    private static ExpressionDraft CreateParameter(string? name, NumberLiteral literal)
    {
        if (!double.IsFinite(literal.Value))
            throw new InvalidOperationException($"The value {literal.Value.ToString(CultureInfo.InvariantCulture)} of a parameter must be finite.");

        return (name, literal.IsInteger) switch
        {
            (null, false) => Parameter(literal.Value),
            (null, true) => Parameter((int)literal.Value),
            (_, false) => Parameter(name, literal.Value),
            (_, true) => Parameter(name, (int)literal.Value)
        };
    }

    // The values may be marked, or bare numbers as in a text without markers.
    private static ValueArray<double> BindLocalValues(FunctionSymbol symbol, IEnumerable<SyntaxNode> values)
    {
        return values.Zip(symbol.LocalParameters, (syntax, parameter) => ReadLocalValue(symbol, syntax, parameter.Declaration)).ToValueArray();
    }

    private static double ReadLocalValue(FunctionSymbol symbol, SyntaxNode syntax, ParameterSymbol declaration)
    {
        NumberLiteral literal;
        bool isExpected;
        if (syntax is FunctionSyntax { WasQuoted: false } marker && marker.Name.Equals("param", StringComparison.OrdinalIgnoreCase))
        {
            (var name, literal) = ReadParameter(marker);
            isExpected = string.Equals(name, declaration.ParameterName, StringComparison.Ordinal) && literal.IsInteger == declaration.IsInteger;
        }
        else
        {
            isExpected = TryGetLiteral(syntax, out literal) && (!literal.IsInteger || declaration.IsInteger);
        }

        if (!isExpected)
        {
            var value = declaration.IsInteger ? "int(value)" : "value";
            var expected = declaration.ParameterName is null ? $"param({value})" : $"param({declaration.ParameterName}, {value})";
            throw new InvalidOperationException($"The arguments of function '{symbol.Name}' after the first {symbol.Arity} are the values of its parameters. Write this one as {expected} or as a bare number.");
        }

        if (!declaration.IsValidNumber(literal.Value))
            throw new InvalidOperationException($"{declaration.Description} of function '{symbol.Name}' cannot start at {literal.Value.ToString(CultureInfo.InvariantCulture)}. {declaration.ValidValues}");

        return declaration.ToStoredNumber(literal.Value);
    }

    private static bool TryGetLiteral(SyntaxNode syntax, out NumberLiteral literal)
    {
        var number = syntax;
        var isInteger = false;
        if (syntax is FunctionSyntax { WasQuoted: false, Arguments: [var argument] } marker
            && marker.Name.Equals("int", StringComparison.OrdinalIgnoreCase))
        {
            number = argument;
            isInteger = true;
        }

        if (!TryGetSignedNumber(number, out var value) || (isInteger && (!double.IsInteger(value) || value < int.MinValue || value > int.MaxValue)))
        {
            literal = default;
            return false;
        }

        literal = new NumberLiteral(value, isInteger);
        return true;
    }

    private static bool TryGetSignedNumber(SyntaxNode syntax, out double value)
    {
        switch (syntax)
        {
            case NumberSyntax number:
                value = number.Value;
                return true;
            case UnarySyntax { Operand: NumberSyntax number }:
                value = -number.Value;
                return true;
            case IdentifierSyntax { WasQuoted: false } identifier when TryGetSpecialNumber(identifier.Name, out value):
                return true;
            case UnarySyntax { Operand: IdentifierSyntax { WasQuoted: false } identifier } when TryGetSpecialNumber(identifier.Name, out value):
                value = -value;
                return true;
            default:
                value = default;
                return false;
        }
    }

    private static bool TryGetSpecialNumber(string text, out double value)
    {
        if (text.Equals("nan", StringComparison.OrdinalIgnoreCase))
        {
            value = double.NaN;
            return true;
        }

        if (text.Equals("infinity", StringComparison.OrdinalIgnoreCase))
        {
            value = double.PositiveInfinity;
            return true;
        }

        value = default;
        return false;
    }

    private readonly record struct NumberLiteral(double Value, bool IsInteger);
    private readonly record struct ParsedName(string Value, bool WasQuoted);
    private abstract record SyntaxNode;
    private sealed record NumberSyntax(double Value) : SyntaxNode;
    private sealed record IdentifierSyntax(string Name, bool WasQuoted) : SyntaxNode;
    private sealed record UnarySyntax(SyntaxNode Operand) : SyntaxNode;
    private sealed record BinarySyntax(BinaryOperator Operator, SyntaxNode Left, SyntaxNode Right) : SyntaxNode;
    private sealed record FunctionSyntax(string Name, bool WasQuoted, ValueArray<SyntaxNode> Arguments) : SyntaxNode;

    private sealed record ElementSyntax(SyntaxNode Array, Index Position) : SyntaxNode;
    private sealed record SegmentSyntax(SyntaxNode Array, Range Positions) : SyntaxNode;

    private enum BinaryOperator
    {
        Add,
        Subtract,
        Multiply,
        Divide,
        Power
    }
}
