namespace HEAL.HeuristicLib.Configuration;

/// <summary>Matches exact CLR signatures for configuration discovery without constructing configurations.</summary>
internal static class GenericBinding
{
    internal static Type Bind(Type configuration, Type slot, params (Type Pattern, Type Actual)[] inputs)
    {
        var arguments = Infer(configuration, slot, inputs);
        return Close(configuration, slot, arguments);
    }

    internal static Type Close(Type configuration, Type slot, Type[] arguments)
    {
        if (!configuration.ContainsGenericParameters)
            return configuration;

        var missing = arguments.Where(argument => argument.ContainsGenericParameters).ToArray();
        if (missing.Length > 0)
            throw new InvalidOperationException($"Missing type arguments for {configuration} in {slot}: {string.Join<Type>(", ", missing)}.");

        try
        {
            return configuration.MakeGenericType(arguments);
        }
        catch (ArgumentException error)
        {
            throw new InvalidOperationException($"Generic constraints on {configuration} reject {string.Join<Type>(", ", arguments)}.", error);
        }
    }

    internal static Type[] Infer(Type configuration, Type slot, params (Type Pattern, Type Actual)[] inputs)
    {
        var arguments = InferSlot(configuration, slot, out var ambiguous, inputs);
        if (ambiguous)
            throw new InvalidOperationException($"Ambiguous binding for {configuration} in {slot}. Multiple contracts match.");
        return arguments ?? throw new InvalidOperationException($"{configuration} is incompatible with slot {slot}.");
    }

    internal static Type[]? InferSlot(Type configuration, Type slot, out bool ambiguous, params (Type Pattern, Type Actual)[] inputs)
    {
        ambiguous = false;
        var parameters = configuration.GetGenericArguments();
        var matches = new List<Type[]>();
        foreach (var contract in Contracts(configuration))
        {
            Type[] arguments = [.. parameters];
            if (Match(contract, slot, arguments))
                matches.Add(arguments);
        }
        if (matches.Count == 0)
            return null;

        foreach (var (pattern, actual) in inputs)
        {
            // A selected child can supply its concrete type or its declared interface.
            IEnumerable<Type> contracts = pattern.IsInterface ? Contracts(actual) : [actual];
            var alternatives = new List<Type[]>();
            foreach (var match in matches)
            {
                foreach (var contract in contracts)
                {
                    Type[] arguments = [.. match];
                    if (Match(pattern, contract, arguments))
                        alternatives.Add(arguments);
                }
            }
            if (alternatives.Count == 0)
                throw new InvalidOperationException($"{actual} conflicts with {pattern} for {configuration} in {slot}.");
            matches = alternatives;
        }

        ambiguous = matches.Count > 1;
        return ambiguous ? null : matches[0];

        bool Match(Type pattern, Type actual, Type[] arguments)
        {
            // A draft slot may still have an unknown candidate or search state.
            if (pattern == actual || actual.IsGenericParameter)
                return true;
            if (pattern.IsGenericParameter)
            {
                var index = Array.IndexOf(parameters, pattern);
                if (index < 0 || (arguments[index] != pattern && arguments[index] != actual))
                    return false;
                arguments[index] = actual;
                return true;
            }
            if (!pattern.IsGenericType || !actual.IsGenericType || pattern.GetGenericTypeDefinition() != actual.GetGenericTypeDefinition())
                return false;
            foreach (var (child, argument) in pattern.GetGenericArguments().Zip(actual.GetGenericArguments()))
            {
                if (!Match(child, argument, arguments))
                    return false;
            }
            return true;
        }
    }

    private static IEnumerable<Type> Contracts(Type type)
    {
        for (var current = type; current != null; current = current.BaseType)
            yield return current;
        foreach (var contract in type.GetInterfaces())
            yield return contract;
    }
}
